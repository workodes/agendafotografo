# 31 - Asaas etapa 1 Autenticação

- Data: 22/12/2026
- Commit de partida: 16c196d (o desenho `docs/superpowers/specs/2026-12-22-pagamento-asaas-design.md` ainda estava sem commit; o colaborador autorizou seguir)
- Status: Construído, revisado sem pendências e testado no Sandbox; faltam a chave recusada com o Admin logado, a tela em 360 px e o servidor (Dokploy)

## 1. Plano (engenheiro)

### Objetivo
A API passa a se conectar ao Asaas com a chave da conta, e o Admin ganha uma tela que mostra se a conexão está
funcionando ("Asaas conectado (Sandbox)") ou o que está errado. Sem chave, o pagamento fica desligado e o sistema
funciona como hoje. Nada é cobrado nesta etapa.

### Referência no projeto
- Configuração que desliga quando vazia: `AgendaFotografo.CrossCutting/Services/IA/IASettings.cs` e `IAExtensions.cs`.
- Aviso na subida: `AgendaFotografo.WebApi/Services/Chat/ChatAvisoInicial.cs`.
- Chamada HTTP externa: `AgendaFotografo.WebApi/Services/Locais/LocalBusca.cs`; registro em `Setup.RegisterCustomServices`
  (`AddHttpClient<LocalBusca>` e, sem redirecionamento automático, `AddHttpClient<LinkMapsExpansor>`).
- Controller só do Admin: `AgendaFotografo.WebApi/Controllers/AtividadeController.cs`; enum de resposta:
  `Models/Atividade/SituacaoUso.cs`.
- SPA: `modules/admin/uso/`, `services/atividade.service.ts`, `app.routes.ts` (`rotasAdmin`),
  `core/navigation/menu.data.ts`, `modules/shared/components/pagina-cabecalho/`, `utils/mensagem-erro.ts`.
- Deploy: bloco `IA__*` do `docker-compose.yml` e tabela de variáveis do `docs/deploy.md`.
- Documentação do Asaas: [Autenticação](https://docs.asaas.com/docs/autenticação-1.md),
  [Chaves de API](https://docs.asaas.com/docs/chaves-de-api.md),
  [Sandbox](https://docs.asaas.com/docs/como-configurar-sua-conta-no-sandbox.md),
  [Limites da API](https://docs.asaas.com/reference/rate-e-quota-limit.md),
  [Listar clientes](https://docs.asaas.com/reference/listar-clientes.md).

### Passo 0: mapeamento
Não se aplica (os `CLAUDE.md` existem).

### Back-end
Sem migration, sem entidade e sem pacote novo. Cada etapa termina com `dotnet build` sem erros.

**Etapa 1: configuração e cliente HTTP** (`AgendaFotografo.CrossCutting/Services/Asaas/`)
- `AsaasSettings`: `ApiKey` e `UrlBase`, sem espaços nas pontas. `ApiKey` vazia = desligado. `UrlBase` vazia = Sandbox.
- Conferência **antes** de chamar o Asaas. Qualquer falha impede a chamada:
  - `UrlBase` só pode ser um dos dois endereços oficiais (com ou sem barra no fim):
    `https://api-sandbox.asaas.com/v3` ou `https://api.asaas.com/v3`. Assim a chave nunca vai para outro servidor.
  - A chave precisa começar com `$aact_hmlg_` (Sandbox) ou `$aact_prod_` (produção) e não ter espaço nem quebra de linha.
  - Chave e endereço precisam ser do mesmo ambiente.
- `AsaasClient`: classe com `HttpClient` injetado, registrada no `Setup.cs`.
  - Cabeçalhos: `access_token`, `User-Agent: quemclica` e JSON.
  - Sem redirecionamento automático, para a chave não ser repassada, e com `access_token` oculto nos logs do `HttpClient`.
  - Tempo limite de 60 s no cliente; a verificação de conexão usa 10 s.
  - Nenhuma repetição automática.
- Tratamento de erros num ponto único, reaproveitado nas próximas etapas: 400 (guarda a `description` do Asaas),
  401, 403, 429 e sem resposta (tempo esgotado, rede ou 5xx).
- Log só com o código HTTP e o tipo do erro. Nunca a chave, parte dela, os cabeçalhos ou o corpo da resposta.

**Etapa 2: verificação, aviso na subida e endpoint**
- Verificação: `GET /v3/customers?limit=1` (listar clientes; conferido na referência do Asaas em 22/12/2026).
  - Motivo: só lê e usa a permissão `CUSTOMER:READ`, útil já na etapa 2 do desenho. Saldo e dados comerciais pediriam
    permissões que o desenho não usa.
  - A resposta pode ter dados de cliente: usar só o código HTTP, sem ler, logar nem devolver o corpo.
- `AsaasAvisoInicial` (`WebApi/Services/Asaas/`): na subida, loga "desligado", "configuração inválida" (com o motivo)
  ou "ligado" com o ambiente. **Não chama o Asaas**, e a API sobe em todos os casos.
- `AsaasController`: `GET api/Asaas/Status`, `[Authorize(Roles = Admin)]`, `Cache-Control: no-store`, sem cache.
- Responde **200 também quando o Asaas recusa a chave**. Se a nossa API repassasse o 401, o SPA derrubaria a
  sessão do Admin (`auth.interceptor.ts`).
- Model e enums em `Models/Asaas/`.

### Front-end
**Etapa 3: tela "Pagamentos" do Admin** (termina com `npm run build` sem erros)
- Rota `/admin/pagamentos` em `rotasAdmin` e item "Pagamentos" no menu do Admin, depois de "Uso das contas".
- Um cartão com selo (sempre com texto, não só cor), ambiente, mensagem da API e botão "Testar de novo".
- A consulta é feita pela própria tela, e não por resolver: ela pode levar 10 s e a página não deve ficar parada.
  Mostrar "Verificando a conexão" e desativar o botão enquanto isso.
- Se a nossa API falhar, mostrar o erro na tela, com o botão disponível.
- Sem campo para digitar a chave: ela só é configurada no servidor.
- Arquivos: `modules/admin/pagamentos/`, `services/asaas.service.ts`, `models/DTOs/responses/AsaasStatus.ts`,
  `models/enums/SituacaoAsaas.ts`, `models/enums/AmbienteAsaas.ts` e `Asaas.status` em `environment.ts` e
  `environment.prod.ts`.

### App (Flutter)
Não se aplica.

### Contrato back ↔ front
`GET api/Asaas/Status` (só Admin) responde 200:

| Propriedade | Tipo | Conteúdo |
|---|---|---|
| `Situacao` | `SituacaoAsaas` | ver abaixo |
| `Ambiente` | `AmbienteAsaas` ou nulo | 1 Sandbox, 2 Producao; nulo se desligado ou configuração inválida |
| `Mensagem` | texto | pronto para a tela |

| `SituacaoAsaas` | Quando | `Mensagem` |
|---|---|---|
| 1 `Desligado` | sem chave | "Pagamento desligado: a chave do Asaas não foi configurada." |
| 2 `Conectado` | resposta 2xx | "Asaas conectado (Sandbox)" ou "Asaas conectado (Produção)" |
| 3 `ConfiguracaoInvalida` | falhou na conferência, sem chamar o Asaas | uma das três abaixo |
| 4 `ChaveRecusada` | 401 | "O Asaas recusou a chave. Confira se ela está ativa ou gere outra." |
| 5 `AcessoNegado` | 403 | "O Asaas negou o acesso. Confira as permissões da chave." |
| 6 `LimiteAtingido` | 429 | "Limite de consultas do Asaas atingido. Tente mais tarde." |
| 7 `SemResposta` | tempo esgotado, rede, 5xx ou outra resposta | "O Asaas não respondeu como esperado. Tente de novo em alguns minutos." |

Mensagens da situação 3:
- Ambientes trocados: "A chave é de <ambiente>, mas o endereço é de <ambiente>. Use os dois do mesmo ambiente."
- Chave: "A chave do Asaas está incompleta ou em formato inesperado. Confira se o $ do início foi mantido."
- Endereço: "O endereço do Asaas configurado não é válido."

### Configuração e deploy

| Chave | `appsettings.json` | Variável no Dokploy | Vira no `agenda-api` |
|---|---|---|---|
| `Asaas:ApiKey` | **sempre vazia** | `AGENDA_ASAAS_APIKEY` (padrão vazio) | `Asaas__ApiKey` |
| `Asaas:UrlBase` | endereço do Sandbox | `AGENDA_ASAAS_URLBASE` (padrão Sandbox) | `Asaas__UrlBase` |

- **Exceção à convenção do projeto**: as credenciais costumam ficar no `appsettings.json`, que vai para o git. O desenho
  aprovado proíbe isso para a chave do Asaas. Em desenvolvimento ela fica em User Secrets, que a WebApi já suporta.
- Não criar `appsettings.Production.json`.
- Entram só quando forem usadas: `WebhookToken` na etapa 4 do desenho; `ToleranciaDias` e `BloqueioLigado` na etapa 5.

**Chave no computador (colaborador):** aspas **simples**, para o terminal não interpretar o `$`:
`dotnet user-secrets set "Asaas:ApiKey" '<chave do Sandbox>' --project AgendaFotografo.WebApi`

**Chave no servidor (colaborador):**
1. No Environment do Dokploy, preencher `AGENDA_ASAAS_APIKEY` com o valor entre aspas simples e fazer o redeploy.
   O Docker Compose lê aspas simples como texto literal; falta **conferir** se o Dokploy as mantém.
2. No terminal da VM, conferir tamanho e início, sem mostrar a chave:
   `docker exec <container agenda-api> sh -c 'printf %s "$Asaas__ApiKey" | wc -c; printf %s "$Asaas__ApiKey" | cut -c1-11'`
3. O tamanho deve ser igual ao da chave original, e o início deve ser `$aact_hmlg_` ou `$aact_prod_`.
4. Tamanho 0, ou "Desligado" na tela com a variável preenchida, indica que o `$` foi interpretado. Ajustar as aspas e repetir.

O Asaas mostra a chave uma única vez e expira de vez a que ficar 6 meses sem uso. Guardar num gerenciador de senhas.

### Critérios de pronto
1. Com chave e endereço do Sandbox, o Admin vê "Asaas conectado (Sandbox)".
2. Sem chave, a API sobe, a tela mostra "Desligado" e nenhuma chamada sai para o Asaas.
3. Ambientes trocados, chave fora do formato ou endereço não oficial dão `ConfiguracaoInvalida` sem chamar o Asaas.
4. 401 do Asaas vira `ChaveRecusada` com HTTP 200 na nossa API, e o Admin continua logado.
5. 403, 429 e falta de resposta têm situação própria, sem repetição automática; a verificação desiste em 10 s.
6. `api/Asaas/Status` responde 401 para anônimo e 403 para Assinante e Fotografo.
7. A chave não aparece em resposta, log, SPA, `appsettings.json`, compose ou docs. O corpo da resposta do Asaas não é
   lido na verificação.
8. O cliente envia `access_token` e `User-Agent: quemclica` e não segue redirecionamento.
9. Os valores dos enums são iguais no back e no front.
10. Não há migration, entidade nova nem `appsettings.Production.json`.
11. `dotnet build` e `npm run build` sem erros.

### Roteiro de teste no Sandbox
Iniciar a API acessa o banco e aplica as migrations pendentes: o colaborador decide quando. Reiniciar a API a cada troca
de configuração.

| Configuração | Resultado esperado |
|---|---|
| Sem chave | Desligado |
| Chave e endereço do Sandbox | Asaas conectado (Sandbox) |
| Chave do Sandbox com endereço de produção | Configuração inválida, ambientes trocados |
| Chave sem o `$` do início | Configuração inválida, formato |
| `$aact_hmlg_` seguido de texto inventado | Chave recusada, e o Admin continua logado |
| Chave correta, internet desligada depois do login (só se o banco continuar acessível) | Sem resposta |

Conferir também o acesso com Assinante e Fotógrafo, a tela no celular (360 px) e a ausência da chave nos logs e na aba
Rede do navegador. 403 e 429 são conferidos pelo código: não forçar o limite do Asaas.

### Fora do escopo
- Próximos planos: 32 Clientes, 33 Assinatura, 34 Webhooks, 35 Bloqueio e liberação, 36 Minha assinatura,
  37 Admin e produção.
- Cadastrar ou trocar a chave pela tela, histórico de verificações e verificação automática periódica.
- Qualquer cobrança, dado de cartão ou uso da chave de produção.

### Documentação a atualizar
- `CLAUDE.md` da raiz: seção `Asaas` em "Configuração", com a exceção da chave; variáveis em "Deploy"; módulo 31.
- `AgendaFotografo.WebApi/CLAUDE.md`: seção do Asaas (cliente, conferência, `AsaasController`, regra do 200).
- `AgendaFotografo.WebSPA/CLAUDE.md`: tela Pagamentos.
- `docs/deploy.md`: as duas variáveis e a conferência do `$`.
- `AgendaFotografo.Infra.Data/CLAUDE.md`: não muda.

## 2. Execução (pedreiros)

### Back-end
- Feito: etapas 1 e 2. `dotnet build --no-incremental` sem erros e sem aviso de código. Aparece o `NU1903` (pacote transitivo
  `Microsoft.Bcl.Cryptography` 10.0.2 da WebApi), que não vem desta obra: nenhum pacote mudou.
- Arquivos criados: `AgendaFotografo.CrossCutting/Services/Asaas/` (`AmbienteAsaas.cs`, `AsaasSettings.cs`, `AsaasException.cs`, `AsaasClient.cs`);
  `AgendaFotografo.WebApi/Controllers/AsaasController.cs`, `Services/Asaas/AsaasAvisoInicial.cs`, `Models/Asaas/` (`SituacaoAsaas.cs`,
  `AsaasStatusResponse.cs`).
- Arquivos alterados: `AgendaFotografo.WebApi/Setup.cs`, `appsettings.json` (seção `Asaas`, `ApiKey` vazia), `docker-compose.yml`, `docs/deploy.md`,
  `CLAUDE.md` da raiz e da WebApi.
- Endpoint: `GET api/Asaas/Status` (só Admin), no contrato da seção 1.
- Migration: nenhuma. Pacote novo: nenhum.
- Testes: projeto temporário fora do repositório, com o registro real do `Setup.cs`, handler falso e chave inventada: conferência (sem chamar o Asaas),
  status 200/302/400/401/403/404/429/500/503, erro de rede, desistência em 10 s, redirecionamento desligado, `access_token` oculto em log `Trace`,
  corpo não lido, aviso da subida. Sem falhas. O Asaas não foi chamado e a API não foi iniciada.
- Não conferido: conexão real com o Sandbox, 401/403 da nossa API em execução (só o atributo) e a interpolação do `$` no compose/Dokploy
  (sem Docker nesta máquina).
- Desvios do plano: `AmbienteAsaas` fica em `CrossCutting/Services/Asaas/` (e não em `Models/Asaas/`), porque a configuração o usa e o CrossCutting
  não referencia a WebApi. Os valores e o JSON não mudam.

### Front-end
- Feito: etapa 3. `npm run build` sem erros e sem avisos.
- Arquivos criados (em `AgendaFotografo.WebSPA/src/app/`): `modules/admin/pagamentos/` (`pagamentos.routes.ts`, `pagamentos-index/`),
  `services/asaas.service.ts`, `models/DTOs/responses/AsaasStatus.ts`, `models/enums/SituacaoAsaas.ts` e `AmbienteAsaas.ts`.
- Arquivos alterados: `app.routes.ts`, `core/navigation/menu.data.ts`, `environments/environment.ts` e `environment.prod.ts`,
  `AgendaFotografo.WebSPA/CLAUDE.md` e a linha do módulo 31 no `CLAUDE.md` da raiz.
- Rotas e menu: `/admin/pagamentos` em `rotasAdmin`; item "Pagamentos" depois de "Uso das contas".
- Permissões: só o bloco de rotas e o menu do Admin (a API também restringe ao Admin).
- Não testado: a tela no navegador (incluindo 360 px) e a chamada real, porque a API não foi iniciada.
- Desvios do plano: nenhum.

## 3. Revisão (revisor)

### Rodada 1 (22/12/2026)

- Veredito: Aprovado, sem ajustes obrigatórios (3 itens menores)
- Build: `dotnet build --no-incremental` OK (0 erros; só o aviso `NU1903`); `npm run build` OK (0 erros, feito com Node 18.20.8; o projeto pede Node 22)

**Critérios de pronto** (conferidos lendo o código; "teste" = falta ver funcionando)

| # | Resultado | Onde |
|---|---|---|
| 1 | Cumprido no código; teste | `AsaasController.cs:37` e `:51` |
| 2 | Cumprido; teste | `AsaasController.cs:28`; `AsaasAvisoInicial.cs` não chama o Asaas |
| 3 | Cumprido | `AsaasSettings.cs` (`ProblemaConfiguracao`), conferido no controller e de novo no `AsaasClient.EnviarAsync` |
| 4 | Cumprido; teste | `AsaasController.cs:43`: responde 200, então o `auth.interceptor.ts` não derruba a sessão |
| 5 | Cumprido | `AsaasClient.cs` (`EnviarAsync`): sem repetição, 10 s na verificação |
| 6 | Cumprido no atributo; teste | `AsaasController.cs:14` |
| 7 | Cumprido | `appsettings.json:43` com `ApiKey` vazia; só prefixos nos arquivos; corpo não lido (`AsaasClient.cs:31`) |
| 8 | Cumprido | `AsaasClient.cs:46-47`, `Setup.cs:228-230` |
| 9 | Cumprido | `SituacaoAsaas` 1 a 7 e `AmbienteAsaas` 1 e 2 iguais nos dois lados |
| 10 | Cumprido | nenhuma mudança em Domain, Infra.Data ou `.csproj` |
| 11 | Cumprido | ver Build |

**Pontos fortes**
- A chave só é enviada às constantes dos endereços oficiais, nunca ao texto configurado (`AsaasSettings.UrlOficial`).
- A conferência é repetida no cliente, então as próximas etapas não conseguem pular essa proteção.
- A tela não trava durante a consulta, cancela ao sair e mostra o erro da nossa API com o botão disponível.

**Crítico**
- Nenhum

**Importante**
- Nenhum

**Menor**
1. `AgendaFotografo.CrossCutting/Services/Asaas/AsaasClient.cs:78` (back-end): a leitura da `description` do erro 400 foi pedida no plano, mas
   nenhum caminho a usa ainda (a verificação passa `lerDescricaoDoErro: false`). Testar na etapa 2, a primeira que envia dados.
2. `AgendaFotografo.CrossCutting/Services/Asaas/AsaasClient.cs:50` (back-end): o limite de tempo é descartado quando o método retorna. Hoje não
   afeta nada, porque o corpo não é lido. Uma chamada futura com `ResponseHeadersRead` que leia o corpo depois ficaria sem esse limite: usar
   `ResponseContentRead` nesses casos.
3. `CLAUDE.md:37` (documentação): falta a vírgula em "endereço) serviço de e-mail".

**Aviso NU1903:** anterior a esta obra. O pacote vem de `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.14 ->
`Microsoft.IdentityModel.Tokens` 8.19.2 -> `Microsoft.Bcl.Cryptography` 10.0.2. Nenhum `.csproj` mudou desde o commit de partida, e o último commit
que mexeu no da WebApi ou no do CrossCutting é de 15/11/2026. A vulnerabilidade é classificada como alta: vale tratar à parte.

**Não verificado**
- Conexão real com o Sandbox e se a permissão `CUSTOMER:READ` basta: roteiro de teste, com a chave em User Secrets.
- 401 para anônimo e 403 para Assinante e Fotógrafo com a API em execução.
- Chave ausente dos logs e da aba Rede com a API em execução (no código, está oculta).
- Tela no navegador, inclusive em 360 px.
- Se o Dokploy mantém as aspas simples e o `$` da chave: conferência no container descrita em `docs/deploy.md`.
- Os testes com handler falso citados na Execução ficaram fora do repositório: não os vi nem os repeti.

## 4. Testes (testador)

### Teste no navegador (22/12/2026)
- Resultado: Inconclusivo (nenhuma falha da entrega; os cenários que exigem login não foram executados por falta de credencial válida)
- Ambiente: banco zeus confirmado; API subida pelo testador (nenhuma migration pendente: "No migrations were applied. The database is already up to date."); SPA subido pelo testador com Node 18.20.8 (o projeto pede Node 22); ambos parados ao final
- Perfis usados: nenhum. O login foi recusado (400 "E-mail ou senha inválidos") para admin@agendafotografo.com.br (senha do seed e senha padrão de teste), teste.a2 e teste.b (senha padrão de teste). Não há conta Fotografo documentada

**Passou**
- Chave do Sandbox em User Secrets carregada: log "Asaas ligado. Ambiente=Sandbox"
- `GET api/Asaas/Status` anônimo: 401
- `/admin/pagamentos` sem sessão redireciona para `/sign-in?redirectURL=%2Fadmin%2Fpagamentos`, sem erros no console
- Nenhuma ocorrência de "aact_" no log da API em nenhuma das subidas
- Aviso na subida, sobrescrevendo só por variável de ambiente: endereço de produção com a chave do Sandbox (ambientes trocados); chave inventada sem o `$` (formato inesperado); endereço não oficial (endereço não é válido); `Asaas__ApiKey` vazia sobrescreve o User Secrets ("Asaas não configurado; pagamento desligado."); chave inventada com `$aact_hmlg_` passa na conferência ("Asaas ligado")

**Falhou**
- Nenhum

**Não testado**
- Menu "Pagamentos", tela "Verificando a conexão", "Asaas conectado (Sandbox)" e botão "Testar de novo" (sem login de Admin). A conexão real com o Asaas continua sem conferência
- "Chave recusada" com o Admin ainda logado; situação e mensagem da tela nos demais cenários de configuração (só o aviso na subida foi conferido), inclusive a ausência de chamada ao Asaas pelo endpoint
- 403 com Assinante e Fotografo, e o menu e a rota para essas roles
- Aba Rede com a tela aberta (chave ausente, campos da resposta e `no-store`)
- Tela em 360 px e em computador
- Login e Início dos três perfis

### Teste no navegador, complemento (22/12/2026)
- Resultado: Inconclusivo (perfis Assinante e Fotografo aprovados; a tela de Admin não foi vista pelo testador)
- Ambiente: banco zeus confirmado; e-mail em modo Pasta; nenhuma migration pendente; API e SPA subidos pelo testador e deixados no ar a pedido (colaborador usando)
- Perfis usados: Assinante (teste.assinante31@agendafotografo.test), Fotografo (teste.fotografo31@agendafotografo.test), contas criadas com autorização do colaborador; ficam no zeus

**Passou**
- `GET api/Asaas/Status` com Assinante e com Fotografo: 403, corpo vazio (`Content-Length: 0`), sem nada sobre a chave ou a configuração
- Assinante e Fotografo não têm "Pagamentos" no menu; `/admin/pagamentos` volta para `/assinante/inicio` e `/fotografo/agenda`
- Cadastro, confirmação de e-mail e página inicial dos dois perfis (Assinante: Início; Fotografo: Agenda), sem erros no console
- Log da API: uma chamada `GET https://api-sandbox.asaas.com/v3/customers` com resposta 200 (feita por uma sessão de Admin que não é do testador) e nenhuma ocorrência de "aact_"

**Falhou**
- Nenhum

**Não testado**
- Login e Início do Admin; menu e tela Pagamentos, "Verificando a conexão", "Testar de novo", aba Rede com `no-store`, 360 px (conferência do colaborador)
- "Chave recusada" e a tela nos demais cenários de configuração

### Conferência do colaborador (22/12/2026)
- Como Admin, em `/admin/pagamentos`, apareceu "Asaas conectado (Sandbox)" com a chave real do Sandbox. O log da API confirma a chamada com resposta 200.
- Continuam sem teste: "Chave recusada" com o Admin logado, a tela em 360 px, a aba Rede do Admin e o `$` da chave no Dokploy.
