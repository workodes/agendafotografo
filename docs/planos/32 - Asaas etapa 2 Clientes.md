# 32 - Asaas etapa 2 Clientes

- Data: 22/12/2026
- Commit de partida: b78fb11
- Status: Pronto: construído (back-end e front-end), revisado (aprovado) e testado no Sandbox (cinco rodadas, a última em 25/12/2026)
- **Pré-condição da construção**: plano 31 e desenho do Asaas commitados, com a árvore do git limpa.

## 1. Plano (engenheiro)

### Objetivo
Cada conta com plano pago passa a ter um único cadastro de cliente no Asaas, criado só quando a pessoa pede para continuar com a
assinatura. Se faltar CPF/CNPJ, a tela pede antes. Quando o Admin altera a ficha, o Asaas é atualizado. Nada é cobrado nesta etapa.

### Referência no projeto
- Desenho: `docs/superpowers/specs/2026-12-22-pagamento-asaas-design.md`, "Etapa 2: Clientes".
- Asaas: `AgendaFotografo.CrossCutting/Services/Asaas/AsaasClient.cs` (`EnviarAsync`), `AsaasException.cs`, `AsaasSettings.cs`.
- Entidade e map: `AgendaFotografo.Domain/Entities/Assinante.cs`, `AgendaFotografo.Infra.Data/Mapping/AssinanteMap.cs`.
- Regras da conta: `Services/Assinantes/AssinanteCadastro.cs` (`SomenteDigitosOuNulo`, `GarantirCpfCnpjUnicoAsync`) e
  `CpfCnpjPolicy.CpfOuCnpjValido`.
- Controller do assinante: `UpgradePlanoController.cs` (`no-store`, plano lido do banco) e `AssinanteEscopo` (tenant).
- SPA: `modules/admin/pagamentos/` (carregando e erro), `modules/admin/assinantes/assinante-details/` (máscara e validação do
  CPF/CNPJ), `utils/mensagem-erro.ts`, `utils/moeda.ts`.
- Documentação do Asaas: [Criando um cliente](https://docs.asaas.com/docs/criando-um-cliente.md),
  [Criar](https://docs.asaas.com/reference/criar-novo-cliente.md),
  [Atualizar](https://docs.asaas.com/reference/atualizar-cliente-existente.md),
  [Listar](https://docs.asaas.com/reference/listar-clientes.md).

### Passo 0: mapeamento
Não se aplica (os `CLAUDE.md` existem).

### Decisões deste plano
| Assunto | Decisão |
|---|---|
| Quem pode | Só role `Assinante`, com plano de `PLA_VALOR > 0`. Conta Gratuito e plano de valor 0 nunca viram cliente no Asaas |
| Quando cria | Só no clique em "Continuar". Nunca no cadastro, no upgrade ou na troca de plano |
| CPF/CNPJ | A conta só preenche se estiver **vazio**. Trocar um documento existente continua só com o Admin |
| Sandbox e produção | O ambiente é gravado junto do código. Código de outro ambiente é tratado como inexistente |
| Clique duplo | Uma trava por conta, em memória (há uma só instância da API) |
| Atualização | Direto no salvar do Admin, depois do commit. Sem fila nem serviço em segundo plano |

**Por que não deixar a própria conta trocar o documento:** `ASS_CPF_CNPJ` também decide quais eventos de outras equipes a conta vê.
- Ao preencher, a conta passa a ver na hora os eventos e as vagas dos coordenadores que têm esse documento na equipe. A tela avisa.
- Se pudesse trocar, bastaria testar documentos para ver a agenda de várias pessoas, e a conta perderia os próprios vínculos.
- Continua o risco já aceito no plano 23: o documento não é provado. Aqui ele só pode ser informado uma vez.
- O site já exige CPF/CNPJ. A falta deve aparecer só em contas criadas pelo Admin ou anteriores a essa regra.

### Back-end
Cada etapa termina com `dotnet build` sem erros.

**Etapa 1: colunas e migration**
- `Assinante`, as duas anuláveis e gravadas só pelo servidor:
  - `ASS_ASAAS_CLIENTE`, texto até 50: código `cus_...`.
  - `ASS_ASAAS_AMBIENTE`, inteiro: 1 Sandbox, 2 Produção. Na entidade é `int?`, porque o Domain não referencia o CrossCutting.
- Índice **único** em (`ASS_ASAAS_AMBIENTE`, `ASS_ASAAS_CLIENTE`). O MySQL aceita vários nulos.
- Migration `AsaasCliente`: só as duas colunas e o índice. É criada, nunca aplicada à mão: a API aplica ao iniciar.
- As colunas não entram em nenhuma resposta da API.

**Etapa 2: chamadas de cliente no `AsaasClient`**
- Três operações, todas por `EnviarAsync`:
  - buscar por `externalReference`;
  - criar (`POST customers`);
  - atualizar (`PUT customers/{id}`).
- Campos enviados: `name`, `cpfCnpj`, `email`, `mobilePhone`, `externalReference` (Id do assinante) e `notificationDisabled: true`.
- `mobilePhone` só vai com 11 dígitos. O sistema aceita telefone fixo (10 dígitos), que o Asaas pode recusar como celular.
- 15 s por chamada, sem repetição automática, com `ResponseContentRead`, para o limite valer também na leitura do corpo
  (achado 2 da revisão do plano 31).
- Ler a `description` do erro 400 (achado 1 da mesma revisão).
- Novo `AsaasTipoErro.NaoEncontrado` para 404. Resposta 2xx sem `id` ou ilegível conta como `SemResposta`.
- A busca usa **só** `externalReference`: CPF/CNPJ e e-mail nunca vão no endereço, que pode aparecer em log.

**Etapa 3: serviço `AsaasClientes`** (`WebApi/Services/Asaas/`) e trava por conta (singleton)

*Garantir o cliente*, tudo dentro da trava da conta:
1. Reler a conta e o plano no banco.
2. Se faltar documento, validar o informado, conferir se é único e gravar, numa transação curta encerrada **antes** de chamar o Asaas.
3. Se há código do ambiente atual, atualizar o cliente e terminar.
   - 404 ou cliente excluído: seguir como se não houvesse código.
   - Outra falha: manter o código, registrar no log e terminar com sucesso. A próxima vez atualiza de novo.
4. Sem código: buscar por `externalReference`. Só aceitar item com referência **idêntica** ao Id e `deleted` falso. Havendo mais de
   um, usar o primeiro e registrar a quantidade. Atualizar os dados do cliente encontrado.
5. Não achou: criar **uma vez**. Se o resultado for incerto (tempo esgotado, rede, 5xx, corpo ilegível), buscar mais uma vez. Se ainda
   não achar, responder "tente de novo": o próximo clique começa pela busca.
6. Gravar código e ambiente. Se a gravação falhar, o próximo clique recupera o cliente pela busca.

*Regras do serviço*
- Nenhuma transação do banco fica aberta durante a chamada ao Asaas.
- Depois que a criação começa, fechar a aba não a interrompe: usar um cancelamento próprio, e não o da requisição.
- Quem espera a trava por mais de 10 s recebe mensagem para tentar de novo.
- Log só com `AssinanteId`, operação, tipo do erro e código HTTP. Nunca nome, documento, e-mail, telefone ou corpo.
- **Atenção**: tratar `AsaasException` antes de `ErrorHelper.Seguro`. Ele grava a exceção no log, e a `description` do Asaas iria junto.

*Atualizar o cliente (ficha do Admin)*
- `AssinanteController.Atualizar` chama o serviço **depois** do commit, na mesma trava e relendo a conta.
- Só age com pagamento ligado e código do ambiente atual. Nunca cria cliente.
- Atualiza em **todo** salvar, mesmo sem mudança. Essa é a repetição: se falhou, basta salvar de novo. O "Continuar" também atualiza.
- Falha não muda o 200 da ficha. A resposta traz `AvisoAsaas`: "Ficha salva, mas o Asaas não foi atualizado. Salve de novo em alguns
  minutos."
- Se o Admin apagar o documento, a ficha é salva e o Asaas mantém o anterior. O próximo "Continuar" pede o documento.
- `Auth/CorrigirEmail` não chama o Asaas: só vale para conta sem e-mail confirmado, que não consegue entrar com o e-mail ligado. Se
  houver exceção (conta que entrou com o e-mail desligado), o próximo "Continuar" corrige.

**Etapa 4: `AssinaturaController`**
- `[Authorize(Roles = Assinante)]`, `no-store`, tenant por `AssinanteEscopo`, sem `[ModuloPlano]`. A etapa 3 do desenho usa o mesmo
  controller.
- `GET api/Assinatura/Situacao`: só lê o banco, não chama o Asaas.
- `POST api/Assinatura/PrepararCliente`: chama "garantir o cliente".
- Nunca repassar o 401 ou 403 do Asaas: o SPA derrubaria a sessão ou recarregaria os módulos. Toda falha é 400 em texto.

### Front-end
**Etapa 5: tela "Minha assinatura" e aviso na ficha** (termina com `npm run build` sem erros)
- Rota `/assinante/assinatura` em `rotasAssinante`, **sem item de menu nesta etapa**. O menu e o botão "Assinar" entram no plano 33.
- Mostra plano, valor por mês e botão "Continuar". Se faltar documento, mostra antes o campo CPF/CNPJ, com máscara, e o texto:
  "Este documento também liga sua conta às equipes: você verá os eventos em que um coordenador escalou este CPF ou CNPJ. Depois de
  salvo, só o suporte pode alterar."
- Botão desativado durante o envio. Em caso de erro, mostrar a mensagem e consultar a situação de novo, porque o documento pode já
  ter sido gravado.
- Sucesso: "Cadastro de pagamento pronto. A assinatura ainda não está disponível."
- Pagamento indisponível: mostrar só a mensagem da API, sem botão.
- Ficha do assinante (Admin): se vier `AvisoAsaas`, mostrar esse texto no lugar de "Assinante salvo com sucesso."
- Arquivos: `modules/assinante/assinatura/`, `services/assinatura.service.ts`, DTOs, `AvisoAsaas` na entidade `Assinante` e
  `Assinatura.*` em `environment.ts` e `environment.prod.ts`.

### App (Flutter)
Não se aplica.

### Contrato back ↔ front

`GET api/Assinatura/Situacao` (200):

| Propriedade | Tipo | Conteúdo |
|---|---|---|
| `Disponivel` | bool | falso se o pagamento estiver desligado ou com configuração inválida, ou se o plano tiver valor 0 |
| `Mensagem` | texto ou nulo | motivo, quando não disponível |
| `PlanoNome` | texto ou nulo | nome do plano |
| `PlanoValor` | decimal | valor do plano |
| `PrecisaDocumento` | bool | conta sem CPF/CNPJ |

`POST api/Assinatura/PrepararCliente`
- Entrada: `{ ASS_CPF_CNPJ }`, texto ou nulo, usado só se a conta não tiver documento.
- Saída: 200 `{ Mensagem }`. O código `cus_...` não sai na resposta.

`PUT api/Assinante/Atualizar`: ganha `AvisoAsaas` (texto ou nulo, somente saída).

| Situação | Mensagem (400; as duas primeiras também em `Situacao.Mensagem`) |
|---|---|
| Pagamento desligado ou configuração inválida | "O pagamento não está disponível no momento." |
| Plano de valor 0 | "Seu plano não tem cobrança." |
| Falta documento | "Informe o CPF ou CNPJ para continuar." |
| Documento inválido | "CPF/CNPJ inválido" |
| Documento de outra conta | "Já existe um assinante com este CPF/CNPJ." |
| Documento diferente do já gravado | "Sua conta já tem CPF/CNPJ. Para corrigir, fale com o suporte." |
| Asaas recusou os dados (400) | a `description` do Asaas |
| Espera da trava esgotada | "Seu cadastro já está sendo preparado. Tente de novo em instantes." |
| Qualquer outra falha | "Não foi possível preparar o pagamento agora. Tente de novo em alguns minutos." |

### Virada para produção (etapa 7)
- Ao trocar chave e endereço, um código do Sandbox deixa de valer sozinho, porque o ambiente gravado é outro. O próximo "Continuar"
  busca ou cria o cliente em produção e substitui código e ambiente. Não precisa de SQL nem de limpeza manual.
- Os planos 33 a 37 devem obter o código sempre por esse serviço, nunca direto da coluna.
- **Chave do Sandbox no servidor, ajuste ao plano 31**: ela serve só para conferir se o `$` chega inteiro ao container. Feita a
  conferência, deixar `AGENDA_ASAAS_APIKEY` **vazia antes do deploy deste plano** e até a etapa 7. Com a chave preenchida, o "Continuar"
  de um cliente real mandaria os dados dele para o ambiente de testes.

### Critérios de pronto
1. Clique duplo, ou duas abas ao mesmo tempo, resulta em um só cliente no Asaas e um só código no banco.
2. Antes de criar, a API busca por `externalReference` e só aceita referência idêntica e cliente não excluído.
3. Criação com resultado incerto não é repetida sem nova busca.
4. Nenhuma transação do banco fica aberta durante chamada ao Asaas.
5. Conta sem documento só continua depois de informar um válido e único. Documento existente não é trocado por esse caminho.
6. Conta Gratuito e Admin recebem 403. Plano de valor 0 recebe 400 sem chamar o Asaas.
7. Cadastro, upgrade e troca de plano não chamam o Asaas.
8. Salvar a ficha com o Asaas fora do ar responde 200, grava os dados e traz `AvisoAsaas`.
9. Conta sem código, ou com código de outro ambiente, não gera chamada ao salvar a ficha.
10. Com pagamento desligado, a ficha funciona como hoje e a tela mostra só a mensagem.
11. Falha do Asaas nunca vira 401 ou 403 na nossa API.
12. Logs e endereços chamados não têm nome, documento, e-mail, telefone nem corpo de resposta.
13. A migration tem só duas colunas anuláveis e um índice único.
14. `dotnet build` e `npm run build` sem erros.

### Roteiro de teste no Sandbox
Preparação:
- Iniciar a API aplica a migration no banco: o colaborador decide quando.
- A chave precisa de `CUSTOMER:READ` e `CUSTOMER:WRITE`.
- Usar só nome, e-mail, telefone e CPF/CNPJ **fictícios**, com dígitos verificadores válidos.
- Criar pela tela um plano de teste com valor maior que 0, fora da landing, e atribuí-lo a uma conta de teste. Não mudar o preço dos
  planos existentes.

| Teste | Resultado esperado |
|---|---|
| Conta criada pelo Admin sem documento, "Continuar" | Pede CPF/CNPJ e depois cria o cliente |
| Painel do Asaas | Dados certos, referência igual ao Id da conta, avisos desligados |
| Duas abas, "Continuar" quase junto | Um cliente só |
| "Continuar" de novo | Continua um só |
| CPF inválido ou de outra conta | Mensagem na tela, nada criado |
| Admin muda nome, e-mail, telefone e documento | O painel do Asaas reflete a mudança |
| API reiniciada com chave inventada `$aact_hmlg_...`, salvar a ficha | Ficha salva com aviso, Admin continua logado |
| Chave correta de volta, salvar de novo | Asaas atualizado, sem aviso |
| Plano de valor 0 e pagamento desligado | Mensagem própria, sem chamada ao Asaas |
| Cliente excluído no painel, "Continuar" | Novo cliente, código substituído |
| Tela em 360 px | Sem corte nem rolagem lateral |

Tempo esgotado na criação e código de outro ambiente: testar com respostas simuladas, fora do repositório. Não usar a chave de produção.

**Conferir no Sandbox e registrar na seção 4:**
1. O que o Asaas responde ao atualizar um cliente excluído (404 ou `deleted`).
2. Se o cliente recém-criado já aparece na busca por `externalReference`.
3. Se `mobilePhone` vazio na atualização apaga o número. Se não apagar, o número antigo fica no Asaas, sem efeito prático, porque os
   avisos estão desligados.
4. O texto da `description` quando o documento é recusado.

### Fora do escopo
- Próximos planos: 33 Assinatura (botão "Assinar", Checkout e menu), 34 Webhooks, 35 Bloqueio (inclui o marcador "já usou o teste"),
  36 Minha assinatura completa, 37 Admin e produção.
- Excluir ou unificar clientes no Asaas e mostrar o código do cliente em tela.
- Tela de perfil para a conta editar os próprios dados e confirmação de que o documento é da pessoa.
- Rotina automática de sincronização.

### Documentação a atualizar
- `CLAUDE.md` da raiz: módulo 32, resumo do Asaas e permissão da conta para preencher o próprio documento quando vazio.
- `AgendaFotografo.WebApi/CLAUDE.md`: `AssinaturaController`, `AsaasClientes`, trava, regra do log e `AvisoAsaas`.
- `AgendaFotografo.Infra.Data/CLAUDE.md`: colunas, índice e migration `AsaasCliente`.
- `AgendaFotografo.WebSPA/CLAUDE.md`: rota e tela "Minha assinatura".
- `docs/deploy.md`: permissões da chave e chave vazia no servidor até a etapa 7.
- `docs/testes/usuarios.md`: conta e plano de teste usados, sem senha.

## 2. Execução (pedreiros)

### Back-end
Etapas 1 a 4 construídas em 22/12/2026. Migration criada, não aplicada; API não iniciada; Asaas nunca chamado de verdade.

- Arquivos criados:
  - `AgendaFotografo.CrossCutting/Services/Asaas/Models/` (`AsaasClienteDados.cs`, `AsaasCliente.cs`)
  - `AgendaFotografo.Infra.Data/Migrations/20261223001409_AsaasCliente.cs` e `.Designer.cs`
  - `AgendaFotografo.WebApi/Controllers/AssinaturaController.cs`
  - `AgendaFotografo.WebApi/Services/Asaas/` (`AsaasClientes.cs`, `AsaasTravas.cs`)
  - `AgendaFotografo.WebApi/Models/Assinatura/` e `Validators/Assinatura/PrepararClienteValidator.cs`
- Arquivos alterados: `Assinante.cs`, `AssinanteMap.cs`, `EfDbContextModelSnapshot.cs`, `AsaasClient.cs`, `AsaasException.cs`,
  `AssinanteController.cs`, `AssinanteModel.cs`, `Setup.cs`, `CLAUDE.md` (raiz, WebApi e Infra.Data) e `docs/deploy.md`
- Endpoints: `GET api/Assinatura/Situacao`, `POST api/Assinatura/PrepararCliente`; `PUT api/Assinante/Atualizar` ganhou `AvisoAsaas`
- Migration: `AsaasCliente` (duas colunas anuláveis e um índice único)
- Build: `dotnet build` numa cópia fora do repositório (a API do colaborador estava no ar): 0 erros, só o aviso `NU1903`
- Testes: 62 de 62, com handler falso e SQLite, em projeto temporário fora do repositório. Não provam o comportamento real do Asaas nem o
  índice e a concorrência no MySQL
- Desvios do plano: nenhum
- Observações:
  - Cliente excluído só é trocado se o Asaas responder 404 ou `deleted` na atualização. Se responder 400, o código é mantido (item 1 de
    "Conferir no Sandbox").
  - Na ficha do Admin, um 404 também traz o `AvisoAsaas` e salvar de novo não resolve: o próximo "Continuar" é que cria outro cliente.
  - A trava é por conta: duas contas informando o mesmo documento no mesmo instante não são barradas (não há índice único em
    `ASS_CPF_CNPJ`, como no cadastro atual). Sugestão para depois.

### Front-end
Etapa 5 construída em 22/12/2026. Não testada no navegador; nenhuma chamada à API ou ao Asaas.

- Arquivos criados em `AgendaFotografo.WebSPA/src/app/`: `modules/assinante/assinatura/` (`assinatura.routes.ts` e
  `assinatura-index/`), `services/assinatura.service.ts`, `models/DTOs/requests/PrepararClienteModel.ts`,
  `models/DTOs/responses/SituacaoAssinatura.ts` e `PrepararClienteResponse.ts`
- Arquivos alterados: `app.routes.ts`, `models/entities/Assinante.ts`, `assinante-details.component.ts`, `environment.ts`,
  `environment.prod.ts`, `CLAUDE.md` do SPA e a linha do módulo 32 no `CLAUDE.md` da raiz
- Rotas e menu: `/assinante/assinatura` em `rotasAssinante`, sem item de menu e sem guarda de módulo
- Permissões: só a role `Assinante` (bloco de rotas)
- Build: `npx ng build` com saída fora do repositório, concluído
- Desvios do plano: nenhum. Depois do sucesso, o botão "Continuar" e o campo de documento somem da tela (o plano não definia)

### Ajustes da revisão (back-end)
22/12/2026, os quatro itens Menores da rodada 1, autorizados pelo colaborador. Sem migration.
1. Documento da própria conta gravado num único comando, só se ainda vazio; zero linhas = relê depois do commit e não sobrescreve
   (`AgendaFotografo.WebApi/Services/Asaas/AsaasClientes.cs`, `ResolverDocumentoAsync`).
2. `PUT api/Assinante/Atualizar` ganhou a entrada opcional `DocumentoAoAbrir`: ficha antiga não apaga nem troca o documento (400), e a
   troca é condicionada ao valor lido (`Controllers/AssinanteController.cs`, `Atualizar`; `Models/Assinantes/AssinanteModel.cs`).
3. Rate limit `PrepararCliente`, 10 por minuto por conta, 429 em texto; `UseRateLimiter` passou para depois de `UseAuthorization`
   (`Setup.cs`, `Program.cs`, `Controllers/AssinaturaController.cs`).
4. Cliente inexistente no Asaas (404 ou `deleted`) tem `AvisoAsaas` próprio (`AssinanteController.cs`, `AsaasClientes.AtualizarAsync`).

- Build: `dotnet build` com saída fora do repositório: 0 erros, aviso `NU1903`. API não reiniciada.
- Testes simulados: 89 de 89. SQLite não prova o comportamento do MySQL sob concorrência (REPEATABLE READ e bloqueio de linha); a outra
  gravação foi simulada na mesma conexão. A ordem dos middlewares do `Program.cs` foi reproduzida no teste, não executada dele.
- Pendente (front-end): a ficha do Admin enviar `DocumentoAoAbrir`. Sem isso, o Admin não consegue trocar nem apagar um documento já gravado.

5. (25/12/2026, falha da quarta rodada da seção 4) Atualizar cliente excluído responde 400 no Sandbox. Depois de um 400 no `PUT`,
   `AsaasClient.AtualizarClienteAsync` consulta `GET customers/{id}`: 404 ou `deleted` = inexistente; existente ou consulta sem resposta =
   erro original, sem criar outro (`AgendaFotografo.CrossCutting/Services/Asaas/AsaasClient.cs`, `ConfirmarRecusaAsync`;
   `AsaasException.CodigoConsulta`). A busca não volta a adotar o código inexistente (`Services/Asaas/AsaasClientes.cs`). O log traz
   `Codigo` (PUT) e `CodigoConsulta` (GET). Vale para o "Continuar" e para a ficha. Sem migration e sem mudança de contrato.
   - Build: 0 erros (aviso `NU1903`). Testes simulados: 119 de 119, com o Asaas falso respondendo 400 ao `PUT` de excluído. A resposta real
     do `GET` de um cliente excluído só o Sandbox comprova.

### Ajustes da revisão (front-end)
22/12/2026, complemento do item 2 do back-end. Sem mudança em rotas, menu ou permissões.
- A ficha do Admin envia `DocumentoAoAbrir` no `Atualizar`: o `ASS_CPF_CNPJ` devolvido pela API, não o valor do campo
  (`modules/admin/assinantes/assinante-details/assinante-details.component.ts`; `models/entities/Assinante.ts`).
- Dados novos da API com a ficha aberta (Bloquear, Reativar, Redefinir, Alterar plano): referência e campo só acompanham se o campo não
  foi editado (`receberDocumento`), para uma ficha antiga não apagar o documento.
- O 400 de documento mudado e o `AvisoAsaas` usam o snackbar que já existia; o 429 do `PrepararCliente` já chegava à tela. Sem mudança.
- Build: `npx ng build` com saída fora do repositório, concluído. Não testado no navegador.
- Desvios do plano: nenhum

## 3. Revisão (revisor)

### Rodada 1 (22/12/2026)

- Veredito: Aprovado, sem ajustes obrigatórios (só itens Menores)
- Build: `dotnet build` OK (0 erros, 2 avisos `NU1903`); `npm run build` OK. Os dois com saída fora do repositório
- Testes simulados executados de novo: 62 de 62, sobre código igual ao do repositório

**Pontos fortes**
- Trava por conta, busca antes de criar, uma criação só e nova busca no resultado incerto (`AsaasClientes.cs:43-70, 200-227`).
- A transação do documento termina antes do HTTP (`AsaasClientes.cs:130-148`) e a da ficha também (`AssinanteController.cs:320`).
- `AsaasException` é tratada antes do `ErrorHelper` (`AssinaturaController.cs:101`). Nenhum 401/403 do Asaas chega ao SPA.
- As colunas novas só são usadas em `AsaasClientes.cs`; não saem em nenhuma resposta.

**Critérios de pronto**

| Nº | Resultado | Onde |
|---|---|---|
| 1 a 3 | Cumpridos no código e na simulação | `AsaasClientes.cs:47, 185-227`, `AsaasTravas.cs` |
| 4 | Cumprido | `AsaasClientes.cs:130-148`, `AssinanteController.cs:320` |
| 5 | Cumprido, com a ressalva do Menor 1 | `AsaasClientes.cs:114-157` |
| 6 | Cumprido | `AssinaturaController.cs:20`, `AsaasClientes.cs:51` |
| 7 | Cumprido: só `AssinaturaController` e `AssinanteController.Atualizar` usam o serviço | busca no código |
| 8 e 9 | Cumpridos | `AsaasClientes.cs:76-106`, `AssinanteController.cs:320-324` |
| 10 e 11 | Cumpridos | `AssinaturaController.cs`, `assinatura-index.component.html` |
| 12 | Cumprido | `AsaasClient.cs`, `AsaasClientes.cs` |
| 13 | Cumprido; Designer e snapshot iguais | `20261223001409_AsaasCliente.cs` |
| 14 | Cumprido | builds acima |

**Crítico**
- Nenhum

**Importante**
- Nenhum

**Menor**
1. (back-end) `AsaasClientes.cs:133-145`: a releitura não protege de uma gravação do Admin no mesmo instante. No MySQL, a transação
   continua vendo a foto da primeira consulta, e o `UPDATE` por Id sobrescreve o documento que o Admin acabou de gravar. A janela é de
   milissegundos, mas esse documento liga a conta às equipes. Correção: gravar com a condição "documento ainda vazio"
   (`ExecuteUpdateAsync` com `Where`) e, se nenhuma linha mudar, reler e responder `MsgDocumentoDiferente` ou seguir.
2. (back-end) `AssinanteController.cs:295`: se o Admin abriu a ficha antes de a conta preencher o documento e salva depois, o campo vazio
   apaga o documento, e a conta pode informar outro. A ficha já funcionava assim (vale o último a salvar), mas agora a própria conta também
   grava esse campo. Correção possível: avisar o Admin quando o documento mudou desde a abertura.
3. (back-end) `AsaasClientes.cs:133`: "Já existe um assinante com este CPF/CNPJ." deixa uma conta sem documento testar documentos sem
   limite de tentativas. O texto é o do plano e o cadastro do site já revela o mesmo, mas lá há limite de 10 por minuto. Correção: pôr
   limite de requisições em `PrepararCliente`.
4. (back-end) `AssinanteController.cs:62`: com o cliente excluído no Asaas, "Salve de novo em alguns minutos" nunca resolve; só o
   "Continuar" da conta cria outro. Correção: texto próprio para esse caso.

**Não verificado**
- Sandbox: resposta ao atualizar cliente excluído (404, `deleted` ou 400; com 400 o código antigo fica e a tela diz "pronto"); se o cliente
  recém-criado já aparece na busca por `externalReference` (disso depende o critério 3 na prática); efeito de `mobilePhone` ausente; texto da
  `description`; permissão `CUSTOMER:WRITE`.
- MySQL: aplicação da migration, índice único com vários nulos e a corrida do Menor 1. Os testes usam SQLite.
- Os testes não simulam falha ao gravar o código depois da criação (passo 6) nem a corrida com o Admin; foram conferidos só por leitura.
- Tela no navegador, inclusive em 360 px.
- `docs/testes/usuarios.md` ainda sem a conta e o plano de teste: preencher ao criar os dados do Sandbox.

### Conferência do ajuste (22/12/2026)

- Veredito: Aprovado. Os quatro Menores estão resolvidos no código; nenhum Crítico ou Importante novo
- Build: `dotnet build` da solução OK (0 erros, 2 avisos `NU1903`); `ng build` OK. Os dois com saída fora do repositório
- Testes simulados executados de novo: 89 de 89, sobre código igual ao do repositório

1. Gravação do documento pela própria conta: RESOLVIDO (`AsaasClientes.cs:139-170`). Um só `UPDATE` com "ainda vazio", `UpdatedAt` incluído,
   releitura depois do commit e rollback em qualquer erro.
2. Ficha antiga do Admin: RESOLVIDO (`AssinanteController.cs:277-283, 307-314`; `assinante-details.component.ts:159, 236-243`). Ficha antiga ou
   sem o campo recebe 400; apagar ou trocar de propósito funciona na ficha atual; compara só dígitos. Bloquear, Reativar, Redefinir e Alterar
   plano não gravam o documento nem perdem o que foi digitado. Todas as saídas com erro encerram a transação.
3. Limite no `PrepararCliente`: RESOLVIDO (`Setup.cs:47-56`, `Program.cs:114, 146-150`, `AssinaturaController.cs:87`). As políticas
   `Cadastro`, `Vitrine` e `LinkPublico` continuam por IP: `UseForwardedHeaders` segue primeiro, `UseCors` segue antes do limite, e as actions
   são `[AllowAnonymous]`. Única diferença: quem envia um JWT válido passa pela conferência da sessão antes do 429 (cache de 30 s por usuário).
   Sem JWT ou com JWT inválido, a autenticação não consulta o banco.
4. Aviso de cliente inexistente: RESOLVIDO (`AssinanteController.cs:63-64, 345-350`; `AsaasClientes.cs:105-109`), para 404 e `deleted`.

**Problemas novos da correção**
- Menor (back-end) `AssinanteController.cs:63-64`: o aviso promete que o cadastro "será refeito quando ela clicar em Continuar", mas uma conta
  Gratuito, bloqueada ou em plano de valor 0 não consegue continuar. Só o texto fica impreciso; nenhum dado é afetado.

**Pendências para o colaborador decidir**
- Nenhuma obrigatória. O Menor acima é opcional.

**Não verificado**
- API no ar: o pedreiro registrou que ela não foi reiniciada depois do ajuste. Os testes da seção 4 não citam nenhum dos quatro ajustes e não
  servem de prova deles. Reiniciar a API antes de testar.
- MySQL: a corrida entre a conta e o Admin (REPEATABLE READ e bloqueio de linha). O teste usa SQLite, com a outra gravação na mesma conexão.
- `Program.cs` real: o teste monta a própria sequência de middlewares, sem CORS, `ForwardedHeaders` nem as outras três políticas. Esses
  pontos foram conferidos só por leitura.
- Sandbox: se o cliente excluído responde 404, `deleted` ou 400. Com 400 aparece o aviso antigo ("Salve de novo em alguns minutos").
- Navegador: ficha do Admin (400 de documento mudado, os dois avisos, as quatro ações com o campo editado e não editado) e o 429 em
  "Minha assinatura".

**Observações fora do escopo**
- `CLAUDE.md` da raiz (linha 115) e da WebApi (linha 29) dizem que a migration `AsaasCliente` não foi aplicada, mas a seção 4 registra o código
  do cliente gravado no zeus. Conferir e atualizar.
- Duas contas informando o mesmo documento no mesmo instante continuam sem barreira (sem índice único), como já registrado na seção 2.

### Conferência da correção do cliente excluído (25/12/2026)

- Veredito: Aprovado no código, sem Crítico, Importante ou Menor novo. Falta comprovar no Sandbox a resposta do `GET` de cliente excluído
- Build: `dotnet build` da solução OK (0 erros, 2 avisos `NU1903`), saída fora do repositório. SPA não compilado (não mudou)
- Testes simulados executados de novo: 119 de 119, sobre código igual ao do repositório

1. Falha da quarta rodada (400 no `PUT` de cliente excluído): RESOLVIDO no código e na simulação (`AsaasClient.cs:78-81, 93-112`).
   - Só o 404 (no `PUT` ou no `GET`) ou `deleted` verdadeiro leva a buscar e criar. `GET` com 400, 401, 403, 429, 5xx, rede, tempo esgotado
     ou corpo ilegível mantém a recusa original. Um 200 sem o campo `deleted` conta como cliente existente (só leitura).
   - Cancelar a requisição durante o `GET` interrompe o fluxo antes da criação e libera a trava (só leitura; sem teste próprio).
2. Código excluído não é readotado: RESOLVIDO (`AsaasClientes.cs:66-79, 224-227, 247`), também depois de criação incerta. A lista vale só para
   a requisição, e isso basta: se a criação falhar, o código antigo continua gravado e o próximo clique confirma a exclusão de novo.
   A conta não fica presa. Duplicar só seria possível se a criação incerta tivesse dado certo e a busca ainda não a mostrasse no clique
   seguinte, risco que já existia.
3. "Continuar" refaz o cadastro; a ficha só consulta e avisa, nunca cria (`AsaasClientes.cs:90-120`).
4. Tempo máximo contra os 120 s do Nginx, sem contar o banco: ficha, 40 s (trava 10 + `PUT` 15 + `GET` 15); "Continuar", 85 s (trava 10 +
   `PUT`, `GET`, busca, criação e nova busca, 15 cada). Cada outro cliente excluído que a busca devolva sem `deleted` soma até 30 s: com
   dois, passaria de 120 s. É um caso extremo. Se o Nginx desistir antes da criação, nada é criado; durante, o código é gravado mesmo assim.
5. Log só com tipo e códigos HTTP (`AsaasClientes.cs:261-264`); `description` e corpo não aparecem. Nenhuma transação aberta durante HTTP.
6. Tela "Pagamentos" (plano 31): sem efeito. `VerificarConexaoAsync` não passa pelo código novo (conferido por leitura).

**Problemas novos da correção**
- Nenhum

**Pendências para o colaborador decidir**
- Nenhuma nova. Continua opcional o Menor do texto do aviso, da conferência de 22/12.

**Não verificado**
- Sandbox: o `GET customers/{id}` de cliente excluído precisa responder 404 ou `deleted: true`. Se responder outra coisa, a conta continua
  presa como na quarta rodada. Reiniciar a API e repetir a quarta rodada com a mesma conta; no log, conferir `CodigoConsulta`.
- Sandbox: se a busca devolve o cliente excluído, com ou sem `deleted`. Os dois casos foram simulados.

**Observações fora do escopo**
- Se o `PUT` for recusado e o `GET` não esclarecer, o "Continuar" ainda responde "Cadastro de pagamento pronto", como o plano define. Quando
  houver cobrança (planos 33 em diante), a etapa seguinte precisa tratar a recusa do Asaas a esse cliente.

## 4. Testes (testador)

### Teste no navegador (22/12/2026)
- Resultado: Aprovado (nenhuma falha no que foi possível testar; ver "Não testado")
- Ambiente: banco zeus confirmado; Asaas Sandbox; API já rodando (subida fora deste teste, na 5289); SPA já rodando (4200). O teste foi
  pausado no meio por queda de rede e retomado; os erros de "Connect Timeout" do MySQL no log são da queda e não contam.
- Perfis usados: Assinante (teste.assinante31@agendafotografo.test, teste.clique32@agendafotografo.test,
  teste.abas32@agendafotografo.test), Gratuito (teste.fotografo31@agendafotografo.test). Admin não usado (sem senha válida).

**Passou**
- `/assinante/assinatura` abre pela URL, sem item de menu, e mostra plano e valor (R$ 47,00 e R$ 27,00). Conta com documento não vê o campo.
- "Continuar" (conta do plano de R$ 47,00): mensagem de sucesso, um único POST, resposta só com `Mensagem`. No log: busca, uma criação e
  gravação do código. Cerca de 11,8 s no navegador (Asaas: 2,7 s na busca e 0,6 s na criação).
- Recarregar e "Continuar" de novo: sucesso; no log só um `PUT` no mesmo cliente, sem segunda criação. Cerca de 7,2 s (Asaas: 0,2 s).
- Clique duplo na primeira criação (conta nova): um só POST no navegador e uma só criação no Asaas. Cerca de 13,6 s (Asaas: 5,4 s na busca).
- Duas requisições simultâneas na primeira criação (conta nova, disparadas pelo console do navegador, no lugar de duas abas): as duas 200
  (4,8 s e 5,3 s); no log uma busca, uma criação e um `PUT`. Critério 1 comprovado do lado da API.
- Conta com documento enviando outro documento ou um inválido pela API: 400 "Sua conta já tem CPF/CNPJ. Para corrigir, fale com o suporte.",
  sem chamada ao Asaas.
- Sem login: 401 no `GET` e no `POST`. Conta Gratuito: a rota volta para a Agenda do fotógrafo e a API responde 403 no `GET` e no `POST`.
- 360 px: sem rolagem lateral nem texto cortado, no estado com o botão e no de sucesso (o campo de documento não foi visto).
- Log da API: nenhuma ocorrência de `$aact_`, CPF, nome, e-mail ou telefone das contas de teste; parâmetros do SQL ocultos; a busca no
  Asaas aparece com a consulta mascarada; nenhuma exceção do fluxo do Asaas. O código `cus_...` aparece no endereço do `PUT` no log.

**Falhou**
- Nenhum

**Não testado**
- Campo de CPF/CNPJ (vazio, incompleto, inválido, sem POST), "Continuar" digitando o documento e documento de outra conta: não há conta de
  teste sem documento com senha disponível. O cadastro do site sempre grava o documento; só o Admin cria conta sem ele. Conferir o código não
  substitui este teste.
- Ficha do Admin (`AvisoAsaas`, atualização ao salvar, chave inválida): sem login de Admin.
- Plano de valor 0, pagamento desligado, cliente excluído no Asaas, código de outro ambiente e tempo esgotado na criação: exigiriam reiniciar
  a API, mexer no painel ou simular respostas.
- Painel do Asaas (dados, referência, avisos desligados): conferência manual.

**Observação fora do plano**
- A API local está lenta: `GET api/Auth/ConfiguracaoLogin`, que não acessa o banco, levou cerca de 6 s em três medições. A causa não foi
  investigada.

### Teste no navegador, segunda rodada (22/12/2026, após os "Ajustes da revisão")
- Resultado: Aprovado
- Ambiente: banco zeus confirmado; Asaas Sandbox; API já rodando com o código corrigido, sem migration pendente; SPA já rodando.
- Perfis usados: Assinante (teste.assinante31@agendafotografo.test, teste.abas32@agendafotografo.test), Gratuito
  (teste.fotografo31@agendafotografo.test). Nenhuma conta criada.

**Passou**
- "Continuar" em conta que já tem cliente: sucesso, um POST (200), no log só um `PUT` no mesmo cliente. 2,0 s no navegador (Asaas: 0,4 s).
- Limite por conta: dez chamadas com outro documento dão 400 e a 11ª dá 429 em `text/plain` ("Muitas requisições. Aguarde um minuto e
  tente de novo."). Com 25 em paralelo, 10 passaram e 15 deram 429. Nenhum 400 ou 429 chamou o Asaas.
- Na tela da conta limitada, "Continuar" mostra o texto do 429 e o botão volta a funcionar. No mesmo minuto, a outra conta recebe 200 no
  "Continuar" e `Situacao` da conta limitada responde 200.
- Sem login: 401 em `Situacao` e `PrepararCliente`. Gratuito: 403 nos dois. Login com senha, `Plano/Vitrine` e `Auth/ConfiguracaoLogin`
  respondem. Política `Cadastro`: dez `Auth/Cadastrar` vazios deram 400 e o 11º e o 12º deram 429 (nenhuma conta criada).
- Log: sem `$aact_`, documento, telefone, nome ou e-mail das contas de teste; parâmetros do SQL ocultos; nenhuma linha `fail` ou exceção
  (só o aviso de `wwwroot` ausente); nenhuma criação de cliente nesta rodada.
- `Auth/ConfiguracaoLogin`, cinco medições: 0,92 s, 0,90 s, 1,05 s, 1,53 s e 0,90 s.

**Falhou**
- Nenhum

**Não testado**
- Ficha do Admin (`DocumentoAoAbrir`, `AvisoAsaas`), gravação do documento em conta sem documento (ajuste 1) e cliente excluído no Asaas
  (ajuste 4): ficam com o colaborador.

**Observação**
- O limite usa janela fixa: uma sequência que cruza a virada da janela passa de 10 sem receber 429 (visto em duas séries de 11 chamadas,
  provavelmente por isso). É o comportamento do tipo de limite escolhido, não uma falha do ajuste.

### Teste no navegador, terceira rodada (25/12/2026, ficha do Admin e conta sem documento)
- Resultado: Aprovado
- Ambiente: banco zeus confirmado; Asaas Sandbox; API e SPA iniciados antes do teste, sem migration pendente.
- Perfis usados: Admin (login entregue pelo colaborador) e Assinante (teste.semdoc32@agendafotografo.test, criada nesta rodada pelo Admin,
  plano "Fotógrafo", sem CPF/CNPJ). Admin e conta em contextos separados do navegador. O Admin só criou e editou essa conta.

**Passou**
- Admin cria a conta sem CPF/CNPJ; a senha temporária é mostrada e a troca é exigida no primeiro acesso.
- `/assinante/assinatura` em 360 px: campo com o texto de aviso, sem rolagem lateral nem corte.
- Campo vazio ("Informe o CPF ou CNPJ para continuar."), incompleto ("CPF/CNPJ incompleto.") e inválido ("CPF/CNPJ inválido."): nenhum
  POST enviado.
- CPF de outra conta de teste: 400 "Já existe um assinante com este CPF/CNPJ.", nada gravado, sem chamada ao Asaas (7,3 s).
- CPF fictício livre: 200, um POST, no log uma busca e uma criação (12,3 s; Asaas: 3,2 s e 1,2 s).
- Ficha aberta antes do documento, telefone alterado e salvo: 400 "O CPF/CNPJ desta conta mudou depois que a ficha foi aberta. Abra a
  ficha de novo antes de salvar.", ficha continua aberta com o telefone digitado, documento segue gravado, sem chamada ao Asaas.
- Ficha reaberta: telefone salvo (200, "Assinante salvo com sucesso.", sem `AvisoAsaas`, um `PUT`; 13,5 s, Asaas: 5,5 s).
- Troca do CPF por outro válido: 200, sem `AvisoAsaas`, um `PUT`.
- CPF apagado e salvo: 200, "Assinante salvo com sucesso.", sem `AvisoAsaas`, documento nulo na resposta, um `PUT` (200) no log. A conta
  volta a ver o campo de CPF/CNPJ.
- CPF regravado pela ficha: 200, sem `AvisoAsaas`, um `PUT`. A conta terminou com documento e cliente.
- Log: sem chave, senha (inclusive do Admin), CPF, nome, e-mail ou telefone; parâmetros do SQL ocultos; uma única criação de cliente.
  Há três linhas `fail` de requisições canceladas pelo navegador nas navegações do próprio teste (`OperationCanceledException` e conexão
  com o banco interrompida), sem relação com o plano.

**Falhou**
- Nenhum

**Não testado**
- O que o Asaas mantém quando o CPF é apagado na ficha (o plano prevê o anterior): o documento foi regravado em seguida.
- Cliente excluído no painel do Asaas: próxima rodada, depois de o colaborador excluir o cliente `cus_000010555854`
  ("Teste Automatizado 25/12 Sem Documento").

### Teste no navegador, quarta rodada (25/12/2026, cliente excluído no Asaas)
- Resultado: Reprovado
- Ambiente: banco zeus confirmado; Asaas Sandbox; API e SPA já rodando.
- Perfis usados: Admin e Assinante (teste.semdoc32@agendafotografo.test), em contextos separados. Cliente `cus_000010555854` excluído
  antes, no painel, pelo colaborador.

**Passou**
- Ficha salva mesmo com o cliente excluído: 200 e Admin continua logado. O aviso cabe em 360 px, sem corte.
- Log sem chave, senha (inclusive do Admin), CPF, nome, e-mail ou telefone; parâmetros do SQL ocultos; nenhuma exceção do fluxo. As duas
  linhas `fail` novas são requisições canceladas pelo navegador nas navegações do teste.

**Falhou**
1. Admin, salvar a ficha (duas vezes). Esperado: "Ficha salva. O cadastro desta conta não existe mais no Asaas e será refeito quando ela
   clicar em Continuar em Minha assinatura." Aconteceu: "Ficha salva, mas o Asaas não foi atualizado. Salve de novo em alguns minutos."
   No log: `PUT customers/cus_000010555854` com 400, `Operacao=AtualizarFicha Tipo=RequisicaoInvalida Codigo=400`.
2. Conta, "Continuar". Esperado: PUT recusado, busca e uma criação. Aconteceu: "Cadastro de pagamento pronto." (200) sem busca nem
   criação; no log só o `PUT` com 400 (`Operacao=Atualizar`). Nenhum cliente novo; o código excluído continua gravado.
3. Conta, "Continuar" de novo: o mesmo `PUT` no cliente excluído, com 400. A conta fica presa nesse estado.
4. Admin, salvar de novo: o `AvisoAsaas` continua aparecendo.

**Causa observada**: o Sandbox responde **400**, e não 404, à atualização de cliente excluído (item 1 de "Conferir no Sandbox"). O código
só trata como cliente inexistente o 404 (ou `deleted`). O texto da `description` do 400 não vai para o log e não foi visto.

**Não testado**
- O que acontece depois de criado o cliente novo (um só `PUT` nele e ficha sem aviso): não houve criação.

**Medição de tempo (horário de chegada de cada linha do log; nada foi alterado)**

| Operação | Total | Antes do 1º SQL | SQL | Asaas | Demais |
|---|---|---|---|---|---|
| "Continuar" 1 | 7,2 s | 6,3 s | 0,5 s (4) | 0,2 s | 0,3 s |
| "Continuar" 2 | 9,7 s | 6,4 s | 0,5 s (4) | 2,4 s | 0,3 s |
| Salvar ficha 1 | 12,3 s | 6,3 s | 1,2 s (8) | 3,8 s | 1,1 s |
| Salvar ficha 2 | 7,9 s | 6,4 s | 0,8 s (6) | 0,2 s | 0,6 s |

- Cada comando SQL leva cerca de 130 ms. O maior tempo é a espera de cerca de 6 s antes do primeiro comando.
- `GET api/Auth/ConfiguracaoLogin` (não consulta tabelas) também levou 6,0 s em quatro medições; o 401 sem login, 12 ms.
- Causa provável, não comprovada: `Setup.cs` chama `ServerVersion.AutoDetect(connectionString)` dentro do `AddDbContext`, o que abre uma
  conexão nova com o zeus a cada requisição que cria o `EfDbContext`. Para comprovar: detectar a versão uma vez, na subida, e medir de novo.
  A resolução de nome e a conexão TCP com o zeus, medidas à parte, levam menos de 0,2 s.

### Teste no navegador, quinta rodada (25/12/2026, cliente excluído, com a correção)
- Resultado: Aprovado
- Ambiente: banco zeus confirmado; Asaas Sandbox; API reiniciada com o código novo, sem migration pendente; SPA já rodando.
- Perfis usados: Admin e Assinante (teste.semdoc32@agendafotografo.test e teste.assinante31@agendafotografo.test).

**Passou**
- Admin salva a ficha com o cliente `cus_000010555854` excluído: 200 e "Ficha salva. O cadastro desta conta não existe mais no Asaas e
  será refeito quando ela clicar em Continuar em Minha assinatura.", inteiro em 360 px. No log: `PUT` 400, `GET` do cliente 200,
  `Tipo=NaoEncontrado Codigo=400 CodigoConsulta=200`; nada criado.
- "Continuar": 200; no log `PUT` 400, `GET` do cliente, busca e uma criação; código gravado. Cliente novo: `cus_000010556095` (9,2 s).
- "Continuar" de novo: um só `PUT` 200 no cliente novo, sem `GET` nem criação (12,2 s; Asaas: 5,3 s).
- Admin salva a ficha: "Assinante salvo com sucesso.", sem `AvisoAsaas`, um `PUT` 200 no cliente novo.
- Outra conta com cliente existente: "Continuar" com um `PUT` 200, sem criação.
- `/admin/pagamentos`: "Asaas conectado (Sandbox)".
- Log sem chave, senha, documento, nome, e-mail ou telefone; parâmetros do SQL ocultos; uma única criação de cliente. A única linha `fail`
  é uma conexão com o banco interrompida por requisição cancelada nas navegações do teste.

**Falhou**
- Nenhum

**Não testado**
- Nada desta rodada. No painel do Asaas, conferir que `cus_000010556095` tem os dados da conta e os avisos desligados.

### Para o plano 33 (levantado nos testes)
- **CPF/CNPJ apagado pelo Admin**: o `PUT` responde 200, mas não se sabe se o Asaas apaga o documento ou mantém o anterior. Conferir no painel antes de cobrar.
- **Atualização recusada pelo Asaas** com o cliente existente: o "Continuar" ainda responde "Cadastro de pagamento pronto". Com cobrança, a recusa precisa ser tratada.
- **Texto do aviso de cadastro inexistente**: promete o "Continuar" também a contas que não conseguem continuar (Gratuito, bloqueada ou plano de valor 0). Opcional.
