// URLs da API. Todo endpoint novo entra aqui E no outro arquivo de environment, com a mesma chave.
// SPA servida pela própria API (wwwroot, com fallback para o index.html): mesma origem, URL relativa.
const baseUrl = '/api';

export const environment = {
    production: true,
    urlApi: `${baseUrl}/`,

    Auth: {
        login: `${baseUrl}/Auth/Login`,
        alterarSenha: `${baseUrl}/Auth/AlterarSenha`,
        configuracaoLogin: `${baseUrl}/Auth/ConfiguracaoLogin`,
        cadastrar: `${baseUrl}/Auth/Cadastrar`,
        loginGoogle: `${baseUrl}/Auth/LoginGoogle`,
        cadastrarGoogle: `${baseUrl}/Auth/CadastrarGoogle`,
        testeGratis: `${baseUrl}/Auth/TesteGratis`,
        confirmarEmail: `${baseUrl}/Auth/ConfirmarEmail`,
        reenviarCodigo: `${baseUrl}/Auth/ReenviarCodigo`,
        corrigirEmail: `${baseUrl}/Auth/CorrigirEmail`,
        esqueciSenha: `${baseUrl}/Auth/EsqueciSenha`,
        redefinirSenha: `${baseUrl}/Auth/RedefinirSenha`,
        solicitarCodigoDefinirSenha: `${baseUrl}/Auth/SolicitarCodigoDefinirSenha`,
        definirSenha: `${baseUrl}/Auth/DefinirSenha`,
        // Plano 24: plano e módulos liberados do Assinante logado (recarregados a cada entrada no app).
        modulos: `${baseUrl}/Auth/Modulos`,
    },

    Assinante: {
        listar: `${baseUrl}/Assinante/Listar`,
        obter: `${baseUrl}/Assinante/Obter`,
        criar: `${baseUrl}/Assinante/Criar`,
        atualizar: `${baseUrl}/Assinante/Atualizar`,
        inativar: `${baseUrl}/Assinante/Inativar`,
        ativar: `${baseUrl}/Assinante/Ativar`,
        redefinirAcesso: `${baseUrl}/Assinante/RedefinirAcesso`,
        alterarPlano: `${baseUrl}/Assinante/AlterarPlano`,
        cancelarAssinatura: `${baseUrl}/Assinante/CancelarAssinatura`,
        conferirAssinatura: `${baseUrl}/Assinante/ConferirAssinatura`,
    },

    // Planos e módulos liberados (plano 24; só o Admin).
    Plano: {
        listar: `${baseUrl}/Plano/Listar`,
        obter: `${baseUrl}/Plano/Obter`,
        criar: `${baseUrl}/Plano/Criar`,
        atualizar: `${baseUrl}/Plano/Atualizar`,
        inativar: `${baseUrl}/Plano/Inativar`,
        ativar: `${baseUrl}/Plano/Ativar`,
        excluir: `${baseUrl}/Plano/Excluir`,
        opcoes: `${baseUrl}/Plano/Opcoes`,
        modulos: `${baseUrl}/Plano/Modulos`,
        // Plano 26: vitrine pública (anônima, a única chave de Plano sem login), usada no /sign-up.
        vitrine: `${baseUrl}/Plano/Vitrine`,
    },

    // Plano 27: upgrade da conta Gratuito (só a role Fotografo): planos Individuais da oferta, módulos com cadeado e a troca.
    UpgradePlano: {
        planos: `${baseUrl}/UpgradePlano/Planos`,
        modulos: `${baseUrl}/UpgradePlano/Modulos`,
        trocar: `${baseUrl}/UpgradePlano/Trocar`,
    },

    Membro: {
        listar: `${baseUrl}/Membro/Listar`,
        obter: `${baseUrl}/Membro/Obter`,
        criar: `${baseUrl}/Membro/Criar`,
        atualizar: `${baseUrl}/Membro/Atualizar`,
        inativar: `${baseUrl}/Membro/Inativar`,
        ativar: `${baseUrl}/Membro/Ativar`,
        opcoes: `${baseUrl}/Membro/Opcoes`,
    },

    Organizador: {
        listar: `${baseUrl}/Organizador/Listar`,
        obter: `${baseUrl}/Organizador/Obter`,
        criar: `${baseUrl}/Organizador/Criar`,
        atualizar: `${baseUrl}/Organizador/Atualizar`,
        inativar: `${baseUrl}/Organizador/Inativar`,
        ativar: `${baseUrl}/Organizador/Ativar`,
        opcoes: `${baseUrl}/Organizador/Opcoes`,
    },

    TipoEvento: {
        listar: `${baseUrl}/TipoEvento/Listar`,
        obter: `${baseUrl}/TipoEvento/Obter`,
        criar: `${baseUrl}/TipoEvento/Criar`,
        atualizar: `${baseUrl}/TipoEvento/Atualizar`,
        inativar: `${baseUrl}/TipoEvento/Inativar`,
        ativar: `${baseUrl}/TipoEvento/Ativar`,
        opcoes: `${baseUrl}/TipoEvento/Opcoes`,
    },

    PendenciaModelo: {
        listar: `${baseUrl}/PendenciaModelo/Listar`,
        obter: `${baseUrl}/PendenciaModelo/Obter`,
        criar: `${baseUrl}/PendenciaModelo/Criar`,
        atualizar: `${baseUrl}/PendenciaModelo/Atualizar`,
        inativar: `${baseUrl}/PendenciaModelo/Inativar`,
        ativar: `${baseUrl}/PendenciaModelo/Ativar`,
    },

    // Eventos em que um coordenador escalou o Fotógrafo (plano 20, Parte B; só leitura, só perfil Fotografo).
    Escala: {
        listar: `${baseUrl}/Escala/Listar`,
        obter: `${baseUrl}/Escala/Obter`,
        arquivo: `${baseUrl}/Escala/Arquivo`,
    },
    // Eventos de outras equipes em que o coordenador foi escalado (plano 23; só o perfil Assinante, somente leitura).
    EscalaCoordenador: {
        listar: `${baseUrl}/EscalaCoordenador/Listar`,
        obter: `${baseUrl}/EscalaCoordenador/Obter`,
        arquivo: `${baseUrl}/EscalaCoordenador/Arquivo`,
    },
    // Agenda pessoal do Fotógrafo (plano 20; só o perfil Fotografo).
    EventoPessoal: {
        agenda: `${baseUrl}/EventoPessoal/Agenda`,
        obter: `${baseUrl}/EventoPessoal/Obter`,
        criar: `${baseUrl}/EventoPessoal/Criar`,
        atualizar: `${baseUrl}/EventoPessoal/Atualizar`,
        excluir: `${baseUrl}/EventoPessoal/Excluir`,
    },
    // Candidaturas da equipe (plano 25): grupos (só o Assinante, módulo Candidaturas) e vagas (Fotografo e Assinante, sem módulo).
    Grupo: {
        listar: `${baseUrl}/Grupo/Listar`,
        obter: `${baseUrl}/Grupo/Obter`,
        criar: `${baseUrl}/Grupo/Criar`,
        atualizar: `${baseUrl}/Grupo/Atualizar`,
        inativar: `${baseUrl}/Grupo/Inativar`,
        ativar: `${baseUrl}/Grupo/Ativar`,
        opcoes: `${baseUrl}/Grupo/Opcoes`,
    },

    Vaga: {
        listar: `${baseUrl}/Vaga/Listar`,
        obter: `${baseUrl}/Vaga/Obter`,
        arquivo: `${baseUrl}/Vaga/Arquivo`,
        candidatar: `${baseUrl}/Vaga/Candidatar`,
        desistir: `${baseUrl}/Vaga/Desistir`,
    },

    Evento: {
        listar: `${baseUrl}/Evento/Listar`,
        obter: `${baseUrl}/Evento/Obter`,
        criar: `${baseUrl}/Evento/Criar`,
        atualizar: `${baseUrl}/Evento/Atualizar`,
        excluir: `${baseUrl}/Evento/Excluir`,
        membros: `${baseUrl}/Evento/Membros`,
        opcoesEscala: `${baseUrl}/Evento/OpcoesEscala`,
        adicionarMembro: `${baseUrl}/Evento/AdicionarMembro`,
        atualizarMembro: `${baseUrl}/Evento/AtualizarMembro`,
        removerMembro: `${baseUrl}/Evento/RemoverMembro`,
        dia: `${baseUrl}/Evento/Dia`,
        agenda: `${baseUrl}/Evento/Agenda`,
        cidades: `${baseUrl}/Evento/Cidades`,
        enviarArquivo: `${baseUrl}/Evento/EnviarArquivo`,
        baixarArquivo: `${baseUrl}/Evento/BaixarArquivo`,
        excluirArquivo: `${baseUrl}/Evento/ExcluirArquivo`,
        link: `${baseUrl}/Evento/Link`,
        atualizarLink: `${baseUrl}/Evento/AtualizarLink`,
        regerarCodigoLink: `${baseUrl}/Evento/RegerarCodigoLink`,
        regerarLink: `${baseUrl}/Evento/RegerarLink`,
        pendencias: `${baseUrl}/Evento/Pendencias`,
        listarPendencias: `${baseUrl}/Evento/ListarPendencias`,
        contarPendencias: `${baseUrl}/Evento/ContarPendencias`,
        adicionarPendencia: `${baseUrl}/Evento/AdicionarPendencia`,
        atualizarPendencia: `${baseUrl}/Evento/AtualizarPendencia`,
        atualizarStatus: `${baseUrl}/Evento/AtualizarStatus`,
        atualizarStatusPendencia: `${baseUrl}/Evento/AtualizarStatusPendencia`,
        excluirPendencia: `${baseUrl}/Evento/ExcluirPendencia`,
        aplicarChecklist: `${baseUrl}/Evento/AplicarChecklist`,
        candidatura: `${baseUrl}/Evento/Candidatura`,
        atualizarCandidatura: `${baseUrl}/Evento/AtualizarCandidatura`,
        candidatos: `${baseUrl}/Evento/Candidatos`,
        aprovarCandidato: `${baseUrl}/Evento/AprovarCandidato`,
        recusarCandidato: `${baseUrl}/Evento/RecusarCandidato`,
    },

    LinkPublico: {
        acessar: `${baseUrl}/LinkPublico/Acessar`,
        evento: `${baseUrl}/LinkPublico/Evento`,
        arquivo: `${baseUrl}/LinkPublico/Arquivo`,
    },

    Aviso: {
        listar: `${baseUrl}/Aviso/Listar`,
    },
    Dashboard: {
        resumo: `${baseUrl}/Dashboard/Resumo`,
        financeiro: `${baseUrl}/Dashboard/Financeiro`,
    },
    // Uso das contas (plano 29; só o Admin): cartões e gráfico semanal, lista paginada e ficha com a linha do tempo.
    Atividade: {
        resumo: `${baseUrl}/Atividade/Resumo`,
        listar: `${baseUrl}/Atividade/Listar`,
        obter: `${baseUrl}/Atividade/Obter`,
    },
    // Conexão com o Asaas (plano 31; só o Admin).
    Asaas: {
        status: `${baseUrl}/Asaas/Status`,
        avisos: `${baseUrl}/Asaas/Avisos`,
    },
    // Assinatura da própria conta (planos 32 e 33; só o Assinante).
    Assinatura: {
        situacao: `${baseUrl}/Assinatura/Situacao`,
        assinar: `${baseUrl}/Assinatura/Assinar`,
        conferir: `${baseUrl}/Assinatura/Conferir`,
        cancelar: `${baseUrl}/Assinatura/Cancelar`,
        trocarCartao: `${baseUrl}/Assinatura/TrocarCartao`,
        fatura: `${baseUrl}/Assinatura/Fatura`,
        voltarAAssinar: `${baseUrl}/Assinatura/VoltarAAssinar`,
        historico: `${baseUrl}/Assinatura/Historico`,
    },
    // Financeiro do coordenador (plano 22; só o Assinante).
    Lancamento: {
        listar: `${baseUrl}/Lancamento/Listar`,
        resumo: `${baseUrl}/Lancamento/Resumo`,
        obter: `${baseUrl}/Lancamento/Obter`,
        criar: `${baseUrl}/Lancamento/Criar`,
        atualizar: `${baseUrl}/Lancamento/Atualizar`,
        excluir: `${baseUrl}/Lancamento/Excluir`,
    },
    GastoFixo: {
        listar: `${baseUrl}/GastoFixo/Listar`,
        resumo: `${baseUrl}/GastoFixo/Resumo`,
        obter: `${baseUrl}/GastoFixo/Obter`,
        criar: `${baseUrl}/GastoFixo/Criar`,
        atualizar: `${baseUrl}/GastoFixo/Atualizar`,
        inativar: `${baseUrl}/GastoFixo/Inativar`,
        ativar: `${baseUrl}/GastoFixo/Ativar`,
        excluir: `${baseUrl}/GastoFixo/Excluir`,
        gerarLancamentos: `${baseUrl}/GastoFixo/GerarLancamentos`,
    },
    Local: {
        buscar: `${baseUrl}/Local/Buscar`,
    },
    Chat: {
        status: `${baseUrl}/Chat/Status`,
        enviar: `${baseUrl}/Chat/Enviar`,
    },
};
