# Deploy no Dokploy (VM Hostinger)

Deploy por **Docker Compose** a partir do repositório (auto-deploy a cada push na branch configurada no Dokploy).
Credenciais de produção: as do serviço `agenda-mysql` ficam no `docker-compose.yml`; a connection string da API vem do Environment do Dokploy (`AGENDA_DB_CONNECTION`). Não repetir senhas aqui.

## Arquitetura

```
Internet ─HTTPS─> Traefik (Dokploy) ─> agenda-web (Nginx :80) ─┬─ / (exato)    -> landing page estática (/landing/index.html)
                                                               ├─ demais rotas -> Angular (dist/wwwroot)
                                                               ├─ www.*        -> 301 para quemclica.com.br
                                                               └─ /api/*       -> agenda-api (:8080) -> agenda-mysql (:3306)
```

| Serviço | Origem | Papel |
|---|---|---|
| `agenda-web` | `AgendaFotografo.WebSPA/Dockerfile` + `nginx.conf` | Build do Angular (Node 22) servido por Nginx; entrega a landing page em `/` (exato); proxy de `/api/` para a API (mesma origem, sem CORS); fallback de rotas do SPA para o `index.html` (com `noindex`); 301 do `www` para o domínio sem `www`; `nginx -t` no build da imagem; gzip, cache dos bundles com hash, upload até 12 MB. **Único serviço com domínio.** |
| `agenda-api` | `Dockerfile` (raiz) | `AgendaFotografo.WebApi` em `ASPNETCORE_ENVIRONMENT=Production`; banco (`AGENDA_DB_CONNECTION`), Google, dias de teste e pasta de arquivos vêm das variáveis do compose. Roda sem root. Ao subir aplica as migrations e o seed. |
| `agenda-mysql` | `mysql:8.0` | Banco `agenda_fotografo`. A API o enxerga pela rede `interna`; porta `3307` publicada **só em `127.0.0.1` da VM** (fechada para a internet), para acesso por túnel SSH (ver "Acessar o banco pelo DBeaver"). |

Volumes (persistem entre deploys; **incluir no backup**): `agenda-mysql-data` (banco) e `agenda-arquivos` (flyer, imagem de rota e GPX, em `/app/dados/arquivos`).

Por que a rede `interna`: na `dokploy-network` todos os projetos da VM se enxergam pelo nome do serviço. Com API e MySQL fora dela,
`agenda-mysql`/`agenda-api` nunca resolvem para o container de outro projeto (ex.: o `mysql` do Lhamium).

## Configuração no Dokploy (uma vez)

1. **Create Service → Compose**, provider GitHub, repositório e branch; *Compose Path* `./docker-compose.yml`.
2. **Domains**: adicionar no serviço **`agenda-web`**, porta **80**, HTTPS com Let's Encrypt, os dois domínios: `quemclica.com.br` e `www.quemclica.com.br`
   (o `www` só redireciona, pelo Nginx). No DNS, um registro para cada um (`quemclica.com.br` e `www.quemclica.com.br`) apontando para o IP da VM. (Não publicar `agenda-api` nem `agenda-mysql`.)
3. **Deployments / Auto Deploy**: ligado (webhook do GitHub).
4. Primeiro deploy: o MySQL inicializa o volume (até ~40 s); a API espera o *healthcheck* dele, aplica as migrations e cria o admin do seed
   (`admin@agendafotografo.com.br`, com troca de senha obrigatória no primeiro acesso fora do Development).

## Variáveis do Environment (Dokploy)

> **Antes do push desta entrega (autocadastro), crie `AGENDA_DB_CONNECTION` e `AGENDA_GOOGLE_CLIENT_ID` no Environment do Dokploy.**
> Sem `AGENDA_DB_CONNECTION` o deploy falha de propósito. Sem `AGENDA_GOOGLE_CLIENT_ID` o deploy funciona, mas o botão do Google não aparece.

Definidas em *Environment* do serviço Compose no Dokploy (ou num `.env` local). O compose as repassa ao `agenda-api`. Nenhum valor real vai para o git.

| Variável | Obrigatória | Padrão | Vira no `agenda-api` | Exemplo / observação |
|---|---|---|---|---|
| `AGENDA_DB_CONNECTION` | **Sim** | nenhum (o deploy falha) | `ConnectionStrings__DefaultConection` | `Server=agenda-mysql;Port=3306;Database=agenda_fotografo;User Id=<usuário do agenda-mysql>;Password=<senha do agenda-mysql>;` (mesmo usuário e senha do `agenda-mysql` no compose) |
| `AGENDA_GOOGLE_CLIENT_ID` | Não | vazio (sem botão do Google) | `Google__ClientId` | `123456789-abc.apps.googleusercontent.com` (ver "Login com Google") |
| `AGENDA_TESTE_DIAS_GRATIS` | Não | `15` | `Teste__DiasGratis` | `15`; o dia do cadastro conta como o 1º dia; valor inválido ou menor que 1 vale 15 |
| `AGENDA_REDE_CONFIAVEL` | Não | `172.16.0.0/12` | `ForwardedHeaders__KnownIPNetworks__0` | faixa CIDR do Nginx perante a API (ver "Link público") |
| `AGENDA_IA_PROVEDOR` | Não | `OpenAI` | `IA__Provedor` | `OpenAI` ou `AzureOpenAI` |
| `AGENDA_IA_APIKEY` | Não | vazio (chat desligado) | `IA__ApiKey` | chave do provedor (ver [`ia.md`](ia.md)) |
| `AGENDA_IA_MODELO` | Não | vazio (chat desligado) | `IA__Modelo` | nome do modelo ou do deployment |
| `AGENDA_IA_ENDPOINT` | Não | vazio | `IA__Endpoint` | obrigatório no Azure OpenAI |
| `AGENDA_IA_LIMITE_DIARIO` | Não | `100` | `IA__LimiteDiario` | mensagens por assinante por dia |
| `AGENDA_ASAAS_APIKEY` | Não | vazio (pagamento desligado) | `Asaas__ApiKey` | segredo do Asaas: só no Environment do Dokploy, entre aspas simples (ver "Pagamentos (Asaas)") |
| `AGENDA_ASAAS_URLBASE` | Não | `https://api-sandbox.asaas.com/v3` | `Asaas__UrlBase` | produção: `https://api.asaas.com/v3` (só com a chave de produção) |
| `AGENDA_ASAAS_WEBHOOK_TOKEN` | Não | vazio (avisos desligados) | `Asaas__WebhookToken` | segredo dos avisos do Asaas; vazio até o plano 38 (ver "Pagamentos (Asaas)") |
| `AGENDA_ASAAS_BLOQUEIO` | Não | `false` | `Asaas__BloqueioLigado` | bloqueio por falta de pagamento e e-mails de acesso. **Ligar só pelo roteiro do plano 38** (ver "Pagamentos (Asaas)") |
| `AGENDA_MAIL_REMETENTE` | Não | vazio (e-mail desligado) | `MailSettings__Mail` | endereço do remetente, do domínio verificado no provedor |
| `AGENDA_MAIL_USUARIO` | Não | vazio (usa o remetente) | `MailSettings__Usuario` | login do SMTP, quando for diferente do remetente (ver "E-mails da conta") |
| `AGENDA_MAIL_SENHA` | Não | vazio (e-mail desligado) | `MailSettings__Password` | segredo do SMTP: só no Environment do Dokploy |
| `AGENDA_MAIL_HOST` | Não | vazio (e-mail desligado) | `MailSettings__Host` | servidor SMTP do provedor |
| `AGENDA_MAIL_PORTA` | Não | `587` | `MailSettings__Port` | `587` (STARTTLS) ou `465` (SSL direto) |
| `AGENDA_URL_SISTEMA` | Não | `https://quemclica.com.br` | `MailSettings__UrlSistema` | base dos links e das imagens dos e-mails (URL http/https; sem barra no fim) |

## Pagamentos (Asaas)

Planos 31 a 33: a API confere a conexão, cadastra a conta como cliente no Asaas e abre a página de pagamento da assinatura quando a pessoa pede
para assinar. Sem `AGENDA_ASAAS_APIKEY` o pagamento fica desligado e o resto do sistema
funciona como antes. A API sobe mesmo com a configuração errada: o motivo aparece no log da subida e na tela "Pagamentos" do Admin.

- A chave (`$aact_hmlg_...` no Sandbox, `$aact_prod_...` na produção) **nunca** vai para o `appsettings.json`, o compose, as docs ou o git.
  É uma exceção à convenção das outras credenciais.
- Chave e endereço precisam ser do mesmo ambiente: `https://api-sandbox.asaas.com/v3` ou `https://api.asaas.com/v3`. Outro endereço é recusado.
- O Asaas mostra a chave uma única vez e expira de vez a que ficar 6 meses sem uso. Guardar num gerenciador de senhas.

**Permissões da chave**: `CUSTOMER:READ` e `CUSTOMER:WRITE` (plano 32); `CHECKOUT:WRITE` e `SUBSCRIPTION:READ` (plano 33); leitura de
cobranças, provavelmente `PAYMENT:READ` (plano 34; na conferência do Sandbox a chave usada já tinha o acesso, mas o nome da permissão não foi
conferido no painel); remoção de assinatura (plano 36), provavelmente `SUBSCRIPTION:WRITE` (no Sandbox a chave usada já tinha o acesso; nome não
conferido no painel). Sem ela, o cancelamento e a troca de cartão não concluem: conferir antes de produção.

### Avisos do Asaas (webhook, plano 34)

O Asaas avisa a API quando algo muda numa conta. O aviso é só uma campainha: a API guarda o código, responde 200 e depois consulta o Asaas.
Endpoint anônimo `POST /api/AsaasWebhook/Receber`, protegido pelo cabeçalho `asaas-access-token`. O `nginx.conf` não muda.

- **Token** (`Asaas:WebhookToken`): criar com `openssl rand -hex 32`. Precisa de 32 a 255 caracteres, sem espaços, e ser diferente da chave. No
  computador: `dotnet user-secrets set "Asaas:WebhookToken" '<token>' --project AgendaFotografo.WebApi`. Nunca no `appsettings.json`, no compose,
  nas docs ou no git. Vazio ou inválido (ou pagamento desligado) = o endpoint responde 404; o motivo, sem o valor, sai no log da subida.
- **No servidor, `AGENDA_ASAAS_WEBHOOK_TOKEN` fica vazio até o plano 38**, e nenhum webhook de produção é cadastrado antes disso.
- **Cadastro**, à mão no painel do Asaas (o e-mail é obrigatório e recebe o aviso de fila pausada): URL do sistema + `/api/AsaasWebhook/Receber`
  (em produção `https://quemclica.com.br/api/AsaasWebhook/Receber`, **sem `www`**: o `www` redireciona e o Asaas não segue redirecionamento),
  o mesmo token, envio **sequencial** e os eventos do desenho (`docs/superpowers/specs/2026-12-22-pagamento-asaas-design.md`), mais
  `PAYMENT_DELETED`, `PAYMENT_PARTIALLY_REFUNDED`, `PAYMENT_CHARGEBACK_DISPUTE` e `PAYMENT_AWAITING_CHARGEBACK_REVERSAL`.
- **Fila pausada** (o Asaas para de enviar depois de falhas seguidas): corrigir a causa (URL, token, API fora do ar; ver o log e as respostas
  no painel) e reativar a fila do webhook no painel do Asaas. O Asaas guarda os avisos por 14 dias.
- **No computador**: o Asaas só alcança a máquina por túnel, que deve levar apenas a um repassador temporário que aceita
  `POST /api/AsaasWebhook/Receber` (roteiro no plano 34). **Nunca** direto para a porta 5289: a API local usa o banco compartilhado.
- **Segundo plano**: com a chave configurada, a API processa os avisos e, uma vez por dia por conta, confere as assinaturas no Asaas (mesmo sem
  o token dos avisos). Só **um** computador ou servidor com a chave por banco: a trava é em memória. No Docker nada a mais a configurar; no IIS,
  ver "Publicação (IIS)" no `CLAUDE.md` da WebApi.

**Endereço de retorno** (plano 33): depois do pagamento o Asaas volta para `MailSettings:UrlSistema` (`AGENDA_URL_SISTEMA`; vazio =
`https://quemclica.com.br`). Precisa ser `https` e não pode ser `localhost`: o Asaas recusa, e a API nem abre o pagamento (o motivo vai ao log).
No computador, deixar vazio e abrir à mão `http://localhost:4200/assinante/assinatura?retorno=sucesso`.

**Bloqueio por falta de pagamento** (plano 35, `AGENDA_ASAAS_BLOQUEIO`): **deixar `false` em produção até o último passo da "Virada para produção"
(abaixo).** As contas atuais com teste vencido precisam antes de aviso e prazo novo. Ao
ligar, toda conta já vencida é bloqueada e recebe uma vez o e-mail de bloqueio (com o e-mail configurado). Só `true` liga, e só com a chave do
Asaas válida; o estado aparece no log de subida.

**Privacidade** (está na política, em `/privacidade`): para assinar, o telefone e o endereço digitados são repassados ao Asaas. O sistema não
grava o endereço nem o telefone digitado.

> **No servidor, deixar `AGENDA_ASAAS_APIKEY` vazia até o plano 38 (produção), inclusive antes do deploy dos planos 32 e 33.** A chave do Sandbox só foi
> necessária no servidor para conferir se o `$` chega inteiro ao container (passos abaixo). Com ela preenchida, o "Assinar" de um cliente real
> mandaria os dados dele para o ambiente de testes. Na virada para produção não é preciso SQL: o código gravado no Sandbox deixa de valer sozinho.

**No servidor** (só para a conferência do `$` e, no plano 38, para a chave de produção):
1. No *Environment* do Dokploy, preencher `AGENDA_ASAAS_APIKEY` com o valor entre **aspas simples** (`'...'`) e fazer o redeploy. O Docker Compose lê
   aspas simples como texto literal; **conferir** se o Dokploy as mantém (passo 2).
2. No terminal da VM, conferir o tamanho e o início, sem mostrar a chave:
   `docker exec <container agenda-api> sh -c 'printf %s "$Asaas__ApiKey" | wc -c; printf %s "$Asaas__ApiKey" | cut -c1-11'`
3. O tamanho deve ser igual ao da chave original, e o início deve ser `$aact_hmlg_` ou `$aact_prod_`.
4. Tamanho 0, ou "Desligado" na tela com a variável preenchida, indica que o `$` foi interpretado. Ajustar as aspas e repetir.

**No computador (desenvolvimento):** User Secrets, com aspas **simples** para o terminal não interpretar o `$`:
`dotnet user-secrets set "Asaas:ApiKey" '<chave do Sandbox>' --project AgendaFotografo.WebApi`

### Virada para produção (plano 38)

**Antes**
1. Conta do Asaas aprovada, com nome, CNPJ, e-mail, endereço e telefone corretos: a página da fatura mostra esses dados ao cliente.
2. Taxas conferidas na conta e preços definidos.
3. Backup do banco. (A política de privacidade já foi aprovada e ativada em 28/12/2026.)

**Preparar, com o bloqueio desligado**

4. Publicar o sistema com `AGENDA_ASAAS_APIKEY` vazia.
5. Pôr os preços nos planos (aparecem na landing na hora).
6. Ver em "Assinantes" os filtros "Serão bloqueadas ao ligar" e "Sem prazo". **Atenção**: conta criada pelo site num plano que estava com R$ 0
   ficou "Sem prazo", ou seja, grátis para sempre, até alguém pôr uma data.
7. Dar 30 dias a cada conta com teste vencido, pela ficha, e avisar as pessoas. **Exceção (28/12/2026)**: os dois parceiros da aplicação
   (contas `eduardokopp3367` e `patricg3`) ficam "Sem prazo". Já feito no zeus; **repetir no banco de produção**, que é outro.
8. Criar a chave de produção com permissão de clientes, checkout, assinaturas (ler e remover) e cobranças. Guardar num gerenciador de senhas.
9. No Dokploy, preencher juntos a chave (entre aspas simples), `AGENDA_ASAAS_URLBASE` de produção e `AGENDA_ASAAS_WEBHOOK_TOKEN`; conferir o
   `$` (passos acima).
10. Cadastrar o webhook sem `www`, em modo sequencial, com os eventos acima.
11. "Pagamentos" deve mostrar "Asaas conectado (Produção)" e avisos ligados.

**Compra real**, com uma conta própria de teste vencido

12. Assinar com cartão real. Conferir o nome exibido, a volta para o site, o aviso recebido e o "pago até".
13. Trocar o cartão se a próxima cobrança permitir, cancelar pela tela e estornar no painel.
14. Conferir o host da fatura (o sistema aceita `asaas.com` e `www.asaas.com`). Se for outro, corrigir antes de seguir.

**Ligar**

15. Conferir que "Serão bloqueadas ao ligar" está vazio ou só com quem deve ser bloqueado.
16. Pôr `AGENDA_ASAAS_BLOQUEIO=true` e acompanhar "Pagamentos" e o filtro nos primeiros dias.

**Se der problema**: voltar `AGENDA_ASAAS_BLOQUEIO` para `false`. **Não apagar a chave** com assinaturas ativas: o Asaas continuaria cobrando,
e ninguém conseguiria cancelar pela tela.

**Pronto quando**: uma assinatura real foi paga, cancelada e estornada, e o bloqueio está ligado sem atingir quem está em dia.

## Acessar o banco pelo DBeaver (túnel SSH)

O nome `agenda-mysql` só existe dentro da rede do Docker; de fora ele não resolve ("nodename nor servname provided"). O compose publica a porta
do MySQL só na própria VM (`127.0.0.1:3307:3306`), então o acesso é por túnel SSH. **Nunca** publicar sem o `127.0.0.1`: o Docker passa por cima
do firewall da VM e o banco ficaria aberto na internet.

1. Depois do deploy com essa porta, na conexão MySQL do DBeaver:
   - Aba **SSH**: "Use SSH Tunnel", Host = IP da VM, porta **2402** (o SSH da VM não usa a 22; o ufw só libera a 2402), usuário e senha/chave do SSH da VM (hPanel da Hostinger → VPS → Acesso SSH; normalmente `root`).
   - Aba **Main**: Host `127.0.0.1`, porta `3307`, banco `agenda_fotografo`, usuário e senha do `agenda-mysql` (os mesmos da `AGENDA_DB_CONNECTION`).
2. Teste o SSH antes no Terminal: `ssh -p 2402 root@<IP da VM>`. Timeout no DBeaver: use "Testar configuração do túnel" e, se preciso, a implementação SSHJ (Configurações avançadas); evite várias tentativas seguidas.
3. Se o deploy falhar com "port is already allocated", outro projeto da VM já usa a 3307: troque para outra porta livre (ex.: `127.0.0.1:3317:3306`) e use a mesma no DBeaver.
4. É o banco de **produção**: cuidado com alterações manuais (a estrutura vem só das migrations).

## Backup (Volume Backups do Dokploy)

Decisão: backup **diário** dos dois volumes, guardando as **4 cópias mais recentes** de cada um. Cada cópia é o volume inteiro, então o espaço no
bucket fica em torno de 4 × o tamanho de cada volume. Medir o volume de arquivos no terminal do `agenda-api`: `du -sh /app/dados/arquivos`.

1. **Settings → Destinations**: cadastrar o bucket S3 (o Dokploy só envia backup para destino compatível com S3; nunca guardar na própria VM).
2. No serviço Compose, aba **Volume Backups**, criar:

| Campo | Arquivos | Banco |
|---|---|---|
| Name | `agenda-arquivos` | `agenda-mysql` |
| Service Name | `agenda-api` | `agenda-mysql` |
| Volume Name | automático (`<app>_agenda-arquivos`) | automático (`<app>_agenda-mysql-data`) |
| Schedule | `0 3 * * *` | `30 3 * * *` |
| Backup Prefix | `agenda/arquivos` | `agenda/mysql` |
| Turn Off Container During Backup | **desmarcado** (API no ar) | **marcado** (para o MySQL) |
| Keep Latest Backups | `4` | `4` |

- **Retenção**: feita pelo próprio Dokploy no campo *Keep Latest Backups* (vazio = nunca apaga). Não precisa de regra de ciclo de vida no bucket.
- **Container OFF no banco**: copiar a pasta do MySQL com ele rodando pode gerar backup inconsistente; a API fica sem banco por alguns instantes
  às 3h30. Os arquivos são gravados uma vez e nunca alterados, então copiam com a API no ar.
- Se a aba **Backups** do Compose permitir escolher o `agenda-mysql` como banco MySQL (dump), preferir o dump ao volume do banco (sem parar o
  container), com a mesma retenção de 4.
- Depois do primeiro backup, **testar a restauração** uma vez (baixar do bucket e conferir imagens e pasta do MySQL).

## Pontos de atenção

- **Um só `appsettings.json`, apontando para o zeus** (desenvolvimento e testes). O container sobrescreve por variáveis de ambiente
  (`ConnectionStrings__DefaultConection`, com um "n" só, e `Arquivos__Pasta`). Não criar `appsettings.Production.json`: o testador bloqueia
  qualquer connection string fora do zeus nos appsettings. A connection string de produção vem do Environment do Dokploy
  (`AGENDA_DB_CONNECTION`, obrigatória, sintaxe `:?` no compose): se a variável não existir, o deploy falha em vez de a produção cair no zeus.
- Variáveis do MySQL (`MYSQL_*`) só valem na **criação** do volume. Trocar a senha depois exige `ALTER USER` no banco ou recriar o volume (perde os dados).
- `Jwt:Key` e `Seed:AdminPassword` vêm do `appsettings.json`. Para uma chave própria de produção, definir `Jwt__Key` em *Environment* do Dokploy
  e repassá-la ao `agenda-api` no compose (`Jwt__Key: ${Jwt__Key}`); a troca derruba as sessões abertas.
- Horário: API, Nginx e MySQL em `America/Sao_Paulo` (o código usa `DateTime.Now`).
- Build do Angular consome memória; se a VM tiver pouca RAM e o build falhar por *heap out of memory*, aumentar a swap da VM.
- Logs: aba *Logs* de cada serviço no Dokploy. A API loga servidor/banco/ambiente ao subir (nunca a senha).
- Rodar local (com Docker): crie um arquivo `.env` na raiz (já ignorado pelo git) com `AGENDA_DB_CONNECTION` (formato da seção abaixo), `docker network create dokploy-network` uma vez e `docker compose up --build`; abrir http://localhost só se publicar a porta do `agenda-web` (ex.: `ports: ["8080:80"]` num override local).

## Link público (`/e/<token>`)

- **Rota**: `/e/<token>` é rota do SPA, anônima. O `nginx.conf` tem um `location /e/` próprio que serve o `index.html` dentro dele mesmo (`rewrite ^ /index.html break;`, então F5 não dá 404),
  com `Cache-Control: no-store`, `Referrer-Policy: no-referrer` e `X-Robots-Tag: noindex, nofollow`. As chamadas `api/LinkPublico/*` passam pelo
  mesmo proxy de `/api/`. Nenhuma porta, volume ou tamanho de upload muda.
- **Correção do plano 13**: antes o `/e/` usava `try_files $uri /index.html`, cujo fallback faz um redirecionamento interno para o `location /` e **perdia** os `add_header` do `/e/` (`no-store`, `no-referrer`, `noindex`).
  Agora o `index.html` sai de dentro do próprio `/e/`. Conferir com `curl -I https://quemclica.com.br/e/abc` (ver a lista da seção "Landing page").
- **IP real (PENDENTE: confirmar a faixa de rede)**: o limite de tentativas por IP e o rate limit (60 req/min por IP) dependem de a API enxergar o IP
  do visitante. Cadeia: Traefik -> Nginx (`agenda-web`) -> API.
  - Nginx: `set_real_ip_from` + `real_ip_header X-Forwarded-For` + `real_ip_recursive on` resolvem o IP real a partir do Traefik, e o `/api/` entrega
    à API `X-Forwarded-For: $remote_addr` (um salto só).
  - API: `ForwardedHeaders` aceita `X-Forwarded-For`/`X-Forwarded-Proto` só de proxies conhecidos (`ForwardedHeaders:KnownProxies` e
    `ForwardedHeaders:KnownIPNetworks`, `ForwardLimit = 1`). No compose a faixa vem de `ForwardedHeaders__KnownIPNetworks__0`.
  - **Valores provisórios**: no `nginx.conf` estão as três faixas privadas (10/8, 172.16/12, 192.168/16) em `set_real_ip_from`; no compose o padrão é
    `172.16.0.0/12` (variável `AGENDA_REDE_CONFIAVEL`). Falta o colaborador rodar, no servidor, `docker network inspect dokploy-network` (faixa do
    Traefik) e `docker network inspect <projeto>_interna` (faixa do `agenda-web` perante a API) e trocar pelos valores reais: no Nginx editar o
    `set_real_ip_from`; na API definir `AGENDA_REDE_CONFIAVEL` no Dokploy (ex.: `172.18.0.0/16`). Valor mal formado derruba a subida da API com mensagem clara.
  - Se a faixa estiver errada, nada quebra: a API ignora o cabeçalho e todos os visitantes parecem ter o IP do Nginx, então o limite por IP (10 erros e
    60 req/min) vira "global" para o link. O limite por aparelho (5 erros, `X-Aparelho`) continua funcionando.
- **Contadores em memória**: tentativas erradas e bloqueios ficam na memória da API (`LinkPublicoTentativas`) e somem a cada deploy/reinício.
  **Não escalar `agenda-api` para mais de uma instância** sem antes trocar por cache distribuído, senão o limite multiplica por réplica.
- **Segredos**: o acesso de 7 dias é um JWT com chave derivada do `Jwt:Key`. Trocar `Jwt__Key` derruba também esses acessos (a página volta a pedir o código).

- **Mapa do GPX**: o navegador carrega tiles de `https://tile.openstreetmap.org` (único tráfego externo novo; só ao clicar em "Ver trajeto no mapa"). O `nginx.conf` não tem CSP, então nada a liberar; se entrar um CSP, permitir `img-src https://*.tile.openstreetmap.org`. Os tiles levam só a origem como Referer, nunca o token.

## Assistente com IA

- O chat do Assistente (plano 11) só liga com `IA__ApiKey` e `IA__Modelo` preenchidos no `agenda-api` (e `IA__Endpoint` no Azure OpenAI). O `docker-compose.yml` os recebe de
  `AGENDA_IA_PROVEDOR` (padrão `OpenAI`), `AGENDA_IA_APIKEY`, `AGENDA_IA_MODELO`, `AGENDA_IA_ENDPOINT` e `AGENDA_IA_LIMITE_DIARIO` (padrão 100), definidas em *Environment*
  do Dokploy. Sem elas o chat fica desligado e o resto do sistema funciona. **Nenhum valor real vai para o compose nem para o git.**
- Passo a passo (conta e chave na OpenAI, créditos, limite de gasto, modelo, testes e alternativa Azure OpenAI): [`ia.md`](ia.md). Os dados das mensagens são processados fora do Brasil.
- O limite diário fica em memória: manter **uma só instância** da API. O `/api/` do `nginx.conf` tem `proxy_read_timeout 120s`, acima do timeout de 60 s da chamada ao modelo.

## E-mails da conta

Plano 18: confirmação de e-mail no cadastro manual (código de 6 números), boas-vindas e "Esqueci minha senha". Funciona com qualquer serviço SMTP; trocar de provedor é trocar variáveis no Environment do Dokploy.

### Ligado e desligado
- **Ligado** = `AGENDA_MAIL_REMETENTE`, `AGENDA_MAIL_HOST` e `AGENDA_MAIL_SENHA` preenchidas (e `AGENDA_MAIL_USUARIO`, quando o login do SMTP não é o remetente). A API loga o modo na subida (sem valores).
- **Desligado** (qualquer uma vazia): o cadastro manual entra direto, como antes; não há boas-vindas; o link "Esqueci minha senha" não aparece; as actions novas de `api/Auth` respondem 400 "O envio de e-mails não está disponível no momento.". A API sobe normalmente, com um aviso no log.
- Ao configurar as variáveis e fazer o redeploy o fluxo liga sozinho, sem código novo. O modo "gravar em pasta" só existe no Development e nunca em produção.
- **O que muda para quem já usa:** autocadastros manuais ainda não confirmados vão pedir o código no próximo login, depois de ligar o e-mail. **Avisar essas pessoas antes de ligar.** Contas criadas pelo Admin, contas Google e o Admin entram como sempre.
- Os e-mails **não recebem respostas** (remetente `no-reply`, rodapé "Este é um e-mail automático e não recebe respostas.").
- A fila de boas-vindas e de nova senha fica em memória: reiniciar a API perde o que estiver na fila. Manter **uma só instância** da API. Trocar `Jwt__Key` invalida os códigos em andamento (no máximo 15 min).

### Remetente, domínio e entrega
- Use um remetente do próprio domínio (`no-reply@quemclica.com.br`): passa mais confiança e cai menos no spam.
- No DNS do domínio, configurar **SPF** e **DKIM** (o provedor mostra os registros) e conferir o **DMARC**. Sem eles os e-mails caem no spam.
- **Senha de app:** se o SMTP for de uma caixa de e-mail comum (Gmail, Zoho Mail etc.) com verificação em duas etapas, use uma senha de app, não a senha da conta. Em serviço de envio automático, use a senha SMTP do próprio serviço.
- **Portas:** `587` com STARTTLS (padrão) ou `465` com SSL direto. Outras portas também exigem STARTTLS; a API não envia senha nem código sem TLS.
- **Teste:** depois de configurar, cadastre uma conta de teste e confira a chegada no Gmail, no Outlook e no iPhone (se cai no spam, como fica com as imagens bloqueadas e no modo escuro, se o código aparece na notificação e se SPF/DKIM aparecem como "pass" nos cabeçalhos).
- As imagens dos e-mails ficam em `https://quemclica.com.br/assets/images/email/` (vêm do SPA): publique o SPA antes de ligar o e-mail.

### Passo a passo do provedor escolhido: ZeptoMail (Zoho)
1. Criar a conta no ZeptoMail e um **Mail Agent** para o quemclica.
2. Em **Domínios** (Sender Domains), adicionar `quemclica.com.br`, criar no DNS os registros que o ZeptoMail mostra (**SPF** e **DKIM**) e verificar o domínio. Associar o domínio ao Mail Agent. Conferir também o **DMARC** do domínio.
3. No Mail Agent, abrir a aba **SMTP**:
   - servidor: `smtp.zeptomail.com`; porta `587` (STARTTLS);
   - usuário: `emailapikey` (o mesmo texto para todos os agentes);
   - senha: o campo **Palavra-passe** (Password 1) do agente. É um segredo: só no Environment do Dokploy.
4. No Environment do Dokploy: `AGENDA_MAIL_REMETENTE` = `no-reply@quemclica.com.br`, `AGENDA_MAIL_USUARIO` = `emailapikey`, `AGENDA_MAIL_HOST` = `smtp.zeptomail.com`, `AGENDA_MAIL_PORTA` = `587` e `AGENDA_MAIL_SENHA` = a palavra-passe do passo 3. Redeploy da API.
5. **Créditos:** o ZeptoMail é pré-pago, em créditos de 10.000 e-mails (o primeiro é grátis; os seguintes valem 6 meses). Sem crédito, o envio falha (a tela mostra "Não conseguimos enviar o e-mail agora."). Acompanhar o saldo no painel.

## Login com Google

O cadastro e o login com Google usam o botão oficial (Google Identity Services, popup). O ID token é validado **sempre na API** (`Google.Apis.Auth`, audiência = Client ID); a API precisa de saída para a internet para baixar as chaves públicas do Google.

- **Client ID vazio = sem botão do Google**: o cadastro e o login por e-mail e senha continuam funcionando.
- O **segredo do cliente não é usado**: não copiar para lugar nenhum. O Client ID não é segredo, mas fica num lugar só (`Google:ClientId`; em produção, `AGENDA_GOOGLE_CLIENT_ID`).
- Se um dia entrar **CSP** no `nginx.conf`, liberar `https://accounts.google.com` (script, frame, estilo e conexão).
- Se um dia entrar **`Cross-Origin-Opener-Policy`**, usar `same-origin-allow-popups`, porque o botão usa popup.

### Passo a passo: criar o Client ID (uma vez)

1. Abrir https://console.cloud.google.com/ com a conta Google da empresa e criar um projeto (ex.: "quemclica").
2. Menu **Google Auth Platform** (antes "APIs e serviços → Tela de consentimento OAuth") → **Começar**:
   - nome do app: **quemclica**; e-mail de suporte: um e-mail da empresa;
   - público: **Externo**;
   - dados de contato do desenvolvedor: e-mail da empresa; aceitar a política.
3. Em **Branding**:
   - página inicial `https://quemclica.com.br` e domínio autorizado `quemclica.com.br`;
   - a logo é opcional: enviá-la exige verificação da marca pelo Google, e sem logo o login funciona normalmente;
   - link da política de privacidade: pendente (ver o plano 14, "Riscos conhecidos").
4. Em **Público**: clicar em **Publicar app**. Em modo "Teste", só os e-mails cadastrados como testadores conseguem entrar. Como só usamos os escopos básicos (`openid`, `email`, `profile`), o Google não exige revisão do app.
5. Em **Clientes** → **Criar cliente** → tipo **Aplicativo da Web**, nome "quemclica web":
   - **Origens JavaScript autorizadas**: `http://localhost`, `http://localhost:4200` (desenvolvimento) e `https://quemclica.com.br` (produção). O `www` não precisa, porque redireciona;
   - **URIs de redirecionamento**: deixar vazio. O botão do Google usa popup e não redireciona.
6. Copiar o **ID do cliente** (termina em `.apps.googleusercontent.com`) e colocar:
   - em `Google:ClientId` no `appsettings.json` (desenvolvimento);
   - em `AGENDA_GOOGLE_CLIENT_ID` no Environment do Dokploy (produção; o compose repassa como `Google__ClientId`).
7. Testar: abrir `http://localhost:4200/sign-up` e clicar em "Continuar com Google".

## Landing page (`/`)

- **O que é**: página estática (`AgendaFotografo.WebSPA/src/landing/`, plano 13) que o próprio Nginx do `agenda-web` entrega em `https://quemclica.com.br/`, com 200 e sem redirecionar. Os botões "Começar" levam a `/sign-up` (aba Cadastro) e "Entrar"/"Já tenho conta" a `/sign-in`. Não precisa de API, banco, volume nem variável nova (só a seção "Planos" usa a API, ver "Vitrine de planos" abaixo).
- **Como o Nginx a serve**:
  - `location = /` entrega `/landing/index.html`; `/landing/` e `/landing/index.html` respondem 301 para `/`; o resto de `/landing/` (fontes e `compartilhar.png`) só entrega arquivo existente (404 se não houver, sem cair no SPA).
  - Cache: a landing em `/`, `no-cache`; `/landing/*` e `/assets/*`, 7 dias; `robots.txt` e `sitemap.xml`, `no-cache`.
  - `X-Robots-Tag: noindex, nofollow` só no `index.html` do SPA (`/sign-in`, `/admin/*`, `/assinante/*` e demais rotas) e no `/e/`; a landing, `/landing/*`, `/assets/*`, robots e sitemap ficam sem ele.
  - `robots.txt` bloqueia `/api/`, `/e/`, `/admin`, `/assinante` e `/sign-out`, e aponta para o `sitemap.xml` (só com `/`).
  - `www.quemclica.com.br` responde 301 para `https://quemclica.com.br` com caminho e query.
  - O `Dockerfile` do SPA roda `nginx -t` depois de copiar o `nginx.conf`: se a configuração estiver errada, o build da imagem falha (e o site antigo continua no ar).
- **Hospedagem alternativa (IIS, `wwwroot` da WebApi)**: **não tem a landing**. Nesse modo `/` abre o SPA, que redireciona para o login, e não há `noindex` nem `www`. A landing só existe com o Nginx do `agenda-web`.
- **Se a imagem de compartilhamento mudar** (`landing/compartilhar.png`), trocar o nome do arquivo e o endereço no `og:image`/`twitter:image`, porque o WhatsApp e as redes guardam a prévia pelo endereço.
- **Vitrine de planos (plano 26)**: a seção "Planos" da landing chama `GET /api/Plano/Vitrine` (anônimo, 60 req/min por IP, cache de 60 s na API e `Cache-Control: public, max-age=60`) pela mesma origem, através do `location /api/` que já existe: **o `nginx.conf` e o compose não mudam** (o `map` do Nginx deixa o `Cache-Control` do `/api/` com a API). Se a API estiver fora do ar, a seção fica escondida e o `/sign-up` bloqueia o cadastro com "Tentar de novo". Cache e rate limit ficam em memória: **uma só instância** da API.
- **Antes de publicar o plano 26**: os 3 planos do seed (Gratuito, Fotógrafo pago e Organizador completo) nascem com **R$ 0,00**. Ajustar os valores dos planos pagos pela tela do Admin (Planos) **antes de publicar**: até lá eles aparecem como "Grátis" na vitrine e as contas novas nascem **sem teste grátis** (teste só em plano com valor maior que 0). **Se o seed do plano 24 já rodou nesse banco**, os planos antigos não são renomeados nem reordenados pelo seed: o Gratuito novo empata na ordem 1 com o "Coordenador completo" (sem destaque) e o "Fotógrafo" fica fora da vitrine. Pela mesma tela, conferir em cada plano o **nome** ("Gratuito", "Fotógrafo pago", "Organizador completo"), a **ordem** (1, 2, 3), o **destaque** (só no Organizador completo) e o **"Mostrar na landing"** ligado nos três; a vitrine reflete as mudanças em até cerca de 1 min.

- **Convite do fotógrafo (plano 28)**: o link `https://quemclica.com.br/sign-up/fotografo` é rota do SPA e é servido pelo `location /` do Nginx (fallback para `index.html`, como `/sign-up` e `/sign-in`): **o `nginx.conf` e o compose não mudam**. O link já é enviado aos fotógrafos pelo coordenador, então a URL deve ser permanente (se um dia mudar, deixar redirecionamento). Sem migration nova.

- **Política de privacidade (plano 37)**: aprovada em 28/12/2026 e publicada em `/privacidade` (`landing/privacidade.html`; `/privacidade/` e
  `/landing/privacidade.html` respondem 301). Depois do deploy, deve abrir sem login, também ao recarregar. O texto cita a **OpenAI**, usada em
  produção (chave `sk-`, sem `AGENDA_IA_PROVEDOR`). Se a IA passar a ser outra, atualizar a página antes.

### Conferir depois do deploy

1. **Cabeçalhos (`curl -I`)** em:
   - `https://quemclica.com.br/`: 200, `Cache-Control: no-cache`, sem `X-Robots-Tag`;
   - `/landing/` e `/landing/index.html`: 301 com `Location: /`;
   - uma fonte, por exemplo `/landing/fontes/baloo2-800-latin.woff2`: 200, `Content-Type: font/woff2` e cache de 7 dias;
   - um arquivo inexistente em `/landing/` (ex.: `/landing/nao-existe`): 404, e não o HTML do SPA;
   - `/sign-in`: 200 com `X-Robots-Tag: noindex, nofollow`;
   - `curl -I https://quemclica.com.br/sign-up/fotografo` (convite do fotógrafo, plano 28): 200 (o mesmo `index.html` do SPA, com `X-Robots-Tag: noindex, nofollow`);
   - `/e/abc`: 200 com `Cache-Control: no-store`, `Referrer-Policy: no-referrer` e `X-Robots-Tag: noindex, nofollow` (correção do `/e/`; compare com o resultado antes do deploy);
   - `/robots.txt` e `/sitemap.xml`: 200, sem `X-Robots-Tag`;
   - `https://www.quemclica.com.br/x?y=1`: 301 para `https://quemclica.com.br/x?y=1`.

   `/` e `/sign-in` também devem trazer `X-Content-Type-Options`, `X-Frame-Options` e `Referrer-Policy`.
2. **HTML entregue**: o `curl` de `/` traz o `h1` e as perguntas (a página não depende de JavaScript).
3. **PageSpeed Insights (celular)**: Desempenho >= 90, SEO 100 e Acessibilidade >= 90; registrar as notas na seção 4 do plano. Se a Acessibilidade ficar abaixo de 90, passar os botões, o texto da chamada final e os textos pequenos das prévias de `#EA580C` para `#C2410C` (hover `#7C2D12`).
4. **Dados estruturados**: o Teste de pesquisa aprimorada do Google e o validator.schema.org não mostram erro (o aviso sobre `offers` é esperado, não há preço).
5. **Prévia de compartilhamento**: no WhatsApp e no Sharing Debugger do Facebook aparecem imagem, título e descrição.
6. **Search Console**: criar a propriedade de **domínio** (verificação por registro TXT no DNS) e enviar `https://quemclica.com.br/sitemap.xml`.
7. **App instalado, se houver**: no Android abre em `/sign-in`; no iPhone o app antigo abre a landing e segue para `/sign-in`.
