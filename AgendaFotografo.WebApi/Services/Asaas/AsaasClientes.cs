using AgendaFotografo.CrossCutting.Services.Asaas;
using AgendaFotografo.CrossCutting.Services.Asaas.Models;
using AgendaFotografo.Domain.Entities;
using AgendaFotografo.Domain.Interfaces;
using AgendaFotografo.Infra.Data.Context;
using AgendaFotografo.WebApi.Helpers;
using AgendaFotografo.WebApi.Models.Assinatura;
using AgendaFotografo.WebApi.Services.Assinantes;
using AgendaFotografo.WebApi.Validators.Assinatura;
using Microsoft.EntityFrameworkCore;

namespace AgendaFotografo.WebApi.Services.Asaas;

/// <summary>Resultado de levar a ficha salva pelo Admin ao Asaas. <c>Atualizado</c> também vale para "não havia o que fazer".</summary>
public enum ResultadoFichaAsaas
{
    Atualizado,
    Falhou,
    ClienteInexistente
}

/// <summary>Endereço digitado ao assinar (plano 33), já normalizado. Só existe durante a requisição: nunca gravar nem logar.</summary>
public class EnderecoAsaas
{
    public required string Cep { get; init; }
    public required string Endereco { get; init; }
    public required string Numero { get; init; }
    public string Complemento { get; init; } = string.Empty;
    public required string Bairro { get; init; }
}

/// <summary>Telefone (só dígitos) e endereço opcionais a repassar ao cliente do Asaas. Nunca gravar nem logar.</summary>
public class ContatoAsaas
{
    public string? Telefone { get; init; }
    public EnderecoAsaas? Endereco { get; init; }
}

/// <summary>
/// Cadastro da conta como cliente no Asaas (plano 32). Ponto único para obter o código: o código só vale no ambiente em que foi gravado (quem
/// só lê a coluna confere o ambiente). Tudo que chama o Asaas roda dentro da trava da conta e <b>nenhuma transação do banco fica aberta durante chamada ao Asaas</b>.
/// Log só com <c>AssinanteId</c>, operação, tipo do erro e código HTTP: nunca nome, documento, e-mail, telefone ou corpo. A mensagem de uma
/// <see cref="AsaasException"/> pode trazer a <c>description</c> do Asaas: não passar a exceção ao log.
/// </summary>
public class AsaasClientes(
    EfDbContext db,
    IUnitOfWork unitOfWork,
    AssinanteCadastro cadastro,
    AsaasClient asaasClient,
    AsaasSettings settings,
    AsaasTravas travas,
    ILogger<AsaasClientes> logger)
{
    public const string MsgIndisponivel = "O pagamento não está disponível no momento.";
    public const string MsgSemCobranca = "Seu plano não tem cobrança.";
    public const string MsgFaltaDocumento = "Informe o CPF ou CNPJ para continuar.";
    public const string MsgDocumentoDiferente = "Sua conta já tem CPF/CNPJ. Para corrigir, fale com o suporte.";
    public const string MsgEmPreparo = "Seu cadastro já está sendo preparado. Tente de novo em instantes.";
    public const string MsgFalha = "Não foi possível preparar o pagamento agora. Tente de novo em alguns minutos.";

    private sealed record Conta(
        string Nome, string Email, string? Telefone, string? Documento, string? Cliente, int? Ambiente, decimal PlanoValor);

    /// <summary>
    /// Garante que a conta tem um cliente no Asaas, no ambiente em uso, e devolve o código. <b>Quem chama já está com a trava da conta</b>.
    /// <paramref name="documentoInformado"/> só é gravado se a conta não tiver documento; telefone e endereço de <paramref name="contato"/>
    /// são opcionais e só repassados ao Asaas. Qualquer falha interrompe: erro de regra = <c>Exception</c> com o texto pronto; erro do Asaas
    /// = <see cref="AsaasException"/>.
    /// </summary>
    public async Task<string> GarantirDentroDaTravaAsync(Guid assinanteId, string? documentoInformado, ContatoAsaas? contato,
        CancellationToken cancellationToken)
    {
        if (settings.Ambiente is not { } ambiente) throw new Exception(MsgIndisponivel);

        // 1. Conta e plano lidos já dentro da trava
        var conta = await LerContaAsync(assinanteId, cancellationToken);
        if (conta.PlanoValor <= 0) throw new Exception(MsgSemCobranca);

        // 2. Documento (transação curta, encerrada antes de chamar o Asaas)
        var documento = await ResolverDocumentoAsync(assinanteId, conta.Documento, documentoInformado, cancellationToken);
        var dados = MontarDados(assinanteId, conta, documento, contato);

        // Códigos que o Asaas já disse não existirem: a busca não pode voltar a adotá-los, mesmo que os devolva sem "deleted"
        var inexistentes = new HashSet<string>(StringComparer.Ordinal);

        // 3. Já tem código neste ambiente: só atualiza
        if (conta.Cliente is { Length: > 0 } && conta.Ambiente == (int)ambiente)
        {
            if (await TentarAtualizarAsync(assinanteId, conta.Cliente, dados, cancellationToken)) return conta.Cliente;
            inexistentes.Add(conta.Cliente);
        }

        // 4. Sem código (ou excluído no Asaas): procura antes de criar
        var codigo = await BuscarEAtualizarAsync(assinanteId, dados, inexistentes, cancellationToken);

        // 5. Não achou: cria uma vez
        codigo ??= await CriarAsync(assinanteId, dados, inexistentes);

        // 6. Grava. Se falhar, o próximo clique recupera o cliente pela busca
        await GravarCodigoAsync(assinanteId, codigo, ambiente);
        return codigo;
    }

    /// <summary>
    /// Leva ao Asaas os dados da ficha salva pelo Admin, já depois do commit. Nunca cria cliente e nunca lança exceção: <c>Falhou</c> = não foi
    /// atualizado (a tela avisa), com um resultado próprio quando o cliente não existe mais no Asaas (salvar de novo não resolve). Sem pagamento
    /// ligado ou sem código do ambiente em uso, não há o que fazer (<see cref="ResultadoFichaAsaas.Atualizado"/>).
    /// </summary>
    public async Task<ResultadoFichaAsaas> AtualizarAsync(Guid assinanteId)
    {
        try
        {
            if (settings.Ambiente is not { } ambiente) return ResultadoFichaAsaas.Atualizado;

            // Sem o cancelamento da requisição: a ficha já foi gravada (cada chamada tem o próprio limite de tempo)
            using var trava = await travas.EntrarAsync(assinanteId, CancellationToken.None);
            if (trava is null)
            {
                logger.LogWarning("Asaas não atualizado: trava ocupada. AssinanteId={AssinanteId}", assinanteId);
                return ResultadoFichaAsaas.Falhou;
            }

            var conta = await LerContaAsync(assinanteId, CancellationToken.None);
            if (string.IsNullOrEmpty(conta.Cliente) || conta.Ambiente != (int)ambiente) return ResultadoFichaAsaas.Atualizado;

            await asaasClient.AtualizarClienteAsync(conta.Cliente, MontarDados(assinanteId, conta, conta.Documento), CancellationToken.None);
            return ResultadoFichaAsaas.Atualizado;
        }
        catch (AsaasException ex)
        {
            Registrar(assinanteId, "AtualizarFicha", ex);
            return ex.Tipo == AsaasTipoErro.NaoEncontrado ? ResultadoFichaAsaas.ClienteInexistente : ResultadoFichaAsaas.Falhou;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Falha ao atualizar o cliente do Asaas pela ficha. AssinanteId={AssinanteId}", assinanteId);
            return ResultadoFichaAsaas.Falhou;
        }
    }

    private async Task<Conta> LerContaAsync(Guid assinanteId, CancellationToken cancellationToken) =>
        await db.Assinantes.AsNoTracking().Where(a => a.Id == assinanteId)
            .Select(a => new Conta(a.ASS_NOME, a.ASS_EMAIL, a.ASS_TELEFONE, a.ASS_CPF_CNPJ, a.ASS_ASAAS_CLIENTE, a.ASS_ASAAS_AMBIENTE,
                a.Plano != null ? a.Plano.PLA_VALOR : 0m))
            .FirstOrDefaultAsync(cancellationToken)
        ?? throw new Exception(MsgFalha);

    private async Task<string> ResolverDocumentoAsync(Guid assinanteId, string? atual, string? informado, CancellationToken cancellationToken)
    {
        var digitos = AssinanteCadastro.SomenteDigitosOuNulo(informado);
        if (!string.IsNullOrWhiteSpace(atual))
        {
            // Documento gravado não é trocado por aqui (ele também liga a conta às equipes)
            if (!string.IsNullOrWhiteSpace(informado) && digitos != AssinanteCadastro.SomenteDigitosOuNulo(atual))
                throw new Exception(MsgDocumentoDiferente);
            return atual;
        }

        if (string.IsNullOrWhiteSpace(informado)) throw new Exception(MsgFaltaDocumento);
        var erro = ValidationHelper.ValidateModel(new AssinarModel { ASS_CPF_CNPJ = informado }, new AssinarValidator());
        if (erro is not null) throw new Exception(erro);

        int linhas;
        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            await cadastro.GarantirCpfCnpjUnicoAsync(digitos, assinanteId, cancellationToken);

            // Grava só se ainda estiver vazio, num único comando: o Admin pode ter preenchido o documento nesse meio tempo.
            // ExecuteUpdate não passa pelo AuditableEntitiesInterceptor: o UpdatedAt vai junto
            var agora = DateTime.Now;
            linhas = await db.Assinantes
                .Where(a => a.Id == assinanteId && (a.ASS_CPF_CNPJ == null || a.ASS_CPF_CNPJ == ""))
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.ASS_CPF_CNPJ, digitos).SetProperty(a => a.UpdatedAt, agora),
                    cancellationToken);

            await unitOfWork.CommitAsync(cancellationToken);
        }
        catch
        {
            await unitOfWork.RollbackAsync(CancellationToken.None);
            throw;
        }

        db.ChangeTracker.Clear();
        if (linhas == 0)
        {
            // Lido depois do commit: dentro da transação o MySQL (REPEATABLE READ) ainda mostraria o documento vazio
            var gravado = (await LerContaAsync(assinanteId, cancellationToken)).Documento;
            if (string.IsNullOrWhiteSpace(gravado)) throw new Exception(MsgFalha);
            if (AssinanteCadastro.SomenteDigitosOuNulo(gravado) != digitos) throw new Exception(MsgDocumentoDiferente);
        }

        return digitos!;
    }

    private static readonly HashSet<string> Ddds =
    [
        "11", "12", "13", "14", "15", "16", "17", "18", "19", "21", "22", "24", "27", "28", "31", "32", "33", "34", "35", "37", "38",
        "41", "42", "43", "44", "45", "46", "47", "48", "49", "51", "53", "54", "55", "61", "62", "63", "64", "65", "66", "67", "68", "69",
        "71", "73", "74", "75", "77", "79", "81", "82", "83", "84", "85", "86", "87", "88", "89",
        "91", "92", "93", "94", "95", "96", "97", "98", "99"
    ];

    /// <summary>
    /// Telefone que o Asaas pode aceitar, só dígitos: DDD existente e celular de 11 dígitos começando em 9 ou fixo de 10 começando em 2 a 5.
    /// Senão, nulo: a conta conta como sem telefone, e a tela pede outro (o da conta não é alterado).
    /// </summary>
    public static string? TelefoneComDdd(string? telefone) =>
        AssinanteCadastro.SomenteDigitosOuNulo(telefone) is { Length: 10 or 11 } digitos
            && Ddds.Contains(digitos[..2])
            && (digitos.Length == 11 ? digitos[2] == '9' : digitos[2] is >= '2' and <= '5')
            ? digitos
            : null;

    private static AsaasClienteDados MontarDados(Guid assinanteId, Conta conta, string? documento, ContatoAsaas? contato = null)
    {
        // O telefone da conta vale; o digitado só quando a conta não tem
        var telefone = TelefoneComDdd(conta.Telefone) ?? TelefoneComDdd(contato?.Telefone);
        var endereco = contato?.Endereco;
        return new AsaasClienteDados
        {
            Name = conta.Nome,
            CpfCnpj = string.IsNullOrWhiteSpace(documento) ? null : documento,
            Email = conta.Email,
            MobilePhone = telefone is { Length: 11 } ? telefone : null,
            Phone = telefone is { Length: 10 } ? telefone : null,
            ExternalReference = assinanteId.ToString(),
            PostalCode = endereco?.Cep,
            Address = endereco?.Endereco,
            AddressNumber = endereco?.Numero,
            Complement = endereco?.Complemento,
            Province = endereco?.Bairro
        };
    }

    /// <summary>Falso = o cliente não existe mais (404 ou excluído). Qualquer outra falha sobe.</summary>
    private async Task<bool> TentarAtualizarAsync(
        Guid assinanteId, string codigo, AsaasClienteDados dados, CancellationToken cancellationToken)
    {
        try
        {
            await asaasClient.AtualizarClienteAsync(codigo, dados, cancellationToken);
            return true;
        }
        catch (AsaasException ex)
        {
            Registrar(assinanteId, "Atualizar", ex);
            if (ex.Tipo == AsaasTipoErro.NaoEncontrado) return false;
            throw;
        }
    }

    /// <summary>Clientes não excluídos cuja referência é idêntica ao Id da conta.</summary>
    private async Task<List<string>> BuscarCodigosAsync(Guid assinanteId, string referencia, CancellationToken cancellationToken)
    {
        var codigos = (await asaasClient.BuscarClientesAsync(referencia, cancellationToken))
            .Where(c => !c.Deleted && !string.IsNullOrWhiteSpace(c.Id) && c.Id.Length <= 50
                && string.Equals(c.ExternalReference, referencia, StringComparison.Ordinal))
            .Select(c => c.Id!)
            .ToList();
        if (codigos.Count > 1)
            logger.LogWarning("Mais de um cliente no Asaas para a conta. AssinanteId={AssinanteId} Quantidade={Quantidade}",
                assinanteId, codigos.Count);
        return codigos;
    }

    private async Task<string?> BuscarEAtualizarAsync(
        Guid assinanteId, AsaasClienteDados dados, HashSet<string> inexistentes, CancellationToken cancellationToken)
    {
        foreach (var codigo in await BuscarCodigosAsync(assinanteId, dados.ExternalReference, cancellationToken))
        {
            if (inexistentes.Contains(codigo)) continue;
            if (await TentarAtualizarAsync(assinanteId, codigo, dados, cancellationToken))
                return codigo;
            inexistentes.Add(codigo);
        }

        return null;
    }

    /// <summary>
    /// Cria uma única vez, sem o cancelamento da requisição (fechar a aba não interrompe). Com resultado incerto, só busca de novo: nunca
    /// repete a criação.
    /// </summary>
    private async Task<string> CriarAsync(Guid assinanteId, AsaasClienteDados dados, HashSet<string> inexistentes)
    {
        try
        {
            return await asaasClient.CriarClienteAsync(dados, CancellationToken.None);
        }
        catch (AsaasException ex) when (ex.Tipo == AsaasTipoErro.SemResposta)
        {
            Registrar(assinanteId, "Criar", ex);
            var codigos = await BuscarCodigosAsync(assinanteId, dados.ExternalReference, CancellationToken.None);
            return codigos.FirstOrDefault(c => !inexistentes.Contains(c)) ?? throw new Exception(MsgFalha);
        }
    }

    private async Task GravarCodigoAsync(Guid assinanteId, string codigo, AmbienteAsaas ambiente)
    {
        // Relê do banco (o contexto pode ter a conta de antes da chamada ao Asaas) e altera só as duas colunas
        db.ChangeTracker.Clear();
        var assinante = await db.Assinantes.FirstAsync(a => a.Id == assinanteId, CancellationToken.None);
        assinante.ASS_ASAAS_CLIENTE = codigo;
        assinante.ASS_ASAAS_AMBIENTE = (int)ambiente;
        await unitOfWork.SaveChangesAsync(CancellationToken.None);
    }

    private void Registrar(Guid assinanteId, string operacao, AsaasException ex) =>
        logger.LogWarning(
            "Falha no cliente do Asaas. AssinanteId={AssinanteId} Operacao={Operacao} Tipo={Tipo} Codigo={Codigo} CodigoConsulta={CodigoConsulta}",
            assinanteId, operacao, ex.Tipo, ex.CodigoHttp, ex.CodigoConsulta);
}
