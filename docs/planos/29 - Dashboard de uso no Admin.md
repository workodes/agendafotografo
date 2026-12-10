# 29 - Dashboard de uso no Admin

- Data: 09/12/2026
- Commit de partida: 0c9489a (o `CLAUDE.md` da raiz tinha uma alteração não commitada, alheia a esta obra; o colaborador autorizou seguir)
- Status: Concluído
- Arquivo: `docs/planos/29 - Dashboard de uso no Admin.md`

## 1. Plano (engenheiro)

### Objetivo
O Admin ganha uma tela "Uso das contas" para saber se as contas usam a plataforma. O uso é medido só pelo que cada
conta **fez** (criou ou editou evento, escala, pendência, membro, organizador, link público, grupo, respondeu ou fez
candidatura), lendo `CreatedAt`/`UpdatedAt` que já existem. A tela tem cartões por tipo de conta, um gráfico semanal,
uma lista com selo Usando / Esfriando / Parado e a ficha de cada conta com a linha do tempo das ações. Sem login, sem
financeiro e sem migration.

### Decisões do colaborador
- Foco nos coordenadores (plano do tipo Organizador); fotógrafos (pago/Individual e Gratuito) entram de forma resumida.
- **Login não é sinal**: nada de `LastLogin`, horários de entrada ou histórico de login (a tela não lê nem mostra `LastLogin`).
- **Financeiro totalmente fora**: nenhuma leitura de `LANCAMENTOS` ou `GASTOSFIXOS`, nem contagem nem "usa sim/não".
  `EVENTOSPESSOAIS` também fica fora.
- Sem migration: só `CreatedAt`/`UpdatedAt` do `BaseEntity`. **Sem índices novos** por enquanto: medir com dados reais.
- Selo: **Usando até 7 dias, Esfriando de 8 a 30, Parado acima de 30 ou sem ação** (constantes).
- **Conta Gratuito sem selo**: `Situacao = null`; a tela mostra o texto neutro "Candidatou-se há N dias" ou "Sem
  candidaturas". O filtro de situação não se aplica ao Gratuito (com `situacao` preenchido, o Gratuito não aparece).
- Linha do tempo: **tipo, data/hora e nome do evento** nas ações ligadas a evento. Nada de nomes de membros,
  organizadores, títulos de pendência, documento ou financeiro.
- **Gráfico semanal incluído** (8 semanas), com nota explicando o limite das edições antigas.
- Tela em **item novo "Uso das contas"** (`/admin/uso`, depois de Planos); o Início do Admin não muda.
- Gravações automáticas **não contam como criação**: pendências do checklist padrão (`EVP_MODELO_ID` preenchido) e os 7
  tipos de evento padrão (`TipoEventoPadrao.Nomes`).
- Contas bloqueadas fora dos cartões e do gráfico; a lista abre em "Ativos" (filtro Ativos / Bloqueados / Todos);
  busca só por nome e e-mail, sem CPF/CNPJ.

### Calls do engenheiro
- **C1 Criação x edição** (conferido no `AuditableEntitiesInterceptor`): em `Added` só o `CreatedAt` é preenchido e o
  `UpdatedAt` fica nulo; em `Modified`, `UpdatedAt = DateTime.Now`. **Edição** = `UpdatedAt` não nulo **e** mais de
  60 s depois do `CreatedAt` (constante `ToleranciaEdicaoSegundos = 60`), cobrindo fluxos que salvam duas vezes na mesma
  transação (ex.: `Evento/Criar` salva o evento e depois o checklist).
- **C2 Limite conhecido**: cada registro guarda só a **última** edição; exclusões não deixam rastro. Por isso a lista
  mostra também os **dias com ação** nos últimos 30 dias.
- **C3 Fontes de ação** (todas por `<PREFIXO>_ASSINANTE_ID`; as filhas do evento já têm a coluna, sem join):

  | Fonte | Criação conta como | Edição conta como |
  |---|---|---|
  | `EVENTOS` | Criou evento | Editou evento (inclui status e abertura de candidatura) |
  | `EVENTOXMEMBRO` | Escalou membro | Alterou posição na escala |
  | `EVENTOPENDENCIAS` | Criou pendência (só `EVP_MODELO_ID` nulo) | Atualizou pendência (qualquer) |
  | `EVENTOARQUIVOS` | Enviou arquivo | Substituiu arquivo |
  | `EVENTOLINKS` | Criou link público | Alterou link público |
  | `MEMBROS` | Cadastrou membro | Editou membro (inclui inativar/ativar) |
  | `ORGANIZADORES` | Cadastrou organizador | Editou organizador |
  | `TIPOSEVENTO` | Criou tipo (fora os 7 nomes de `TipoEventoPadrao.Nomes`) | Editou tipo de evento |
  | `PENDENCIAMODELOS` | Criou item do checklist padrão | Editou item do checklist |
  | `GRUPOS` + `GRUPOXMEMBRO` | Criou grupo | Editou grupo (edição de `GRUPOS` ou linha nova em `GRUPOXMEMBRO`) |
  | `EVENTOCANDIDATURAS` (dono) | (não conta) | Respondeu candidatura |
  | `EVENTOCANDIDATURAS` (candidato) | Candidatou-se a uma vaga (atribuída pelo documento, C5) | (não existe) |

  **Fora**: `LANCAMENTOS`, `GASTOSFIXOS`, `EVENTOSPESSOAIS`, `ASSINANTES`, `PLANOS`/`PLANOMODULOS`, tabelas do Identity,
  `EVENTOXGRUPO`, Assistente, acessos ao link público.
- **C4 Tipo da conta** (enum `TipoContaUso`): Gratuito = `ASS_TIPO = 2`; FotografoPago = `ASS_TIPO = 1` com
  `PLA_TIPO = Individual`; Coordenador = `ASS_TIPO = 1` com `PLA_TIPO = Organizador`, plano nulo ou `PLA_TIPO = 0`.
  O Admin não entra (base da tela é `ASSINANTES`).
- **C5 Candidatura do Gratuito**: `Vaga/Candidatar` grava `EVENTOCANDIDATURAS` no assinante **dono** da vaga com o
  `ECA_MEMBRO_ID`; só o candidato cria essas linhas. Atribuição: membro -> `MEM_CPF` -> conta com o mesmo
  `ASS_CPF_CNPJ`, de outro assinante, com o predicado do vínculo. O predicado continua **só em
  `EscalaFotografoConsultas`** (método novo, sem mudar `MembrosVinculadosAsync`, `Escala/*`, `EscalaCoordenador/*`,
  `Vaga/*`). Vale também para coordenador/fotógrafo pago que se candidata. `Desistir` apaga a linha.
- **C6** Contas bloqueadas fora dos cartões e do gráfico. **C7** "Hoje" = `DateTime.Now` (TZ America/Sao_Paulo no
  Dockerfile); janelas de 7 e 30 dias por dia civil, incluindo hoje.

### Referência no projeto
- Back-end: `Controllers/AssinanteController.cs` (Listar paginado, `ativo`, busca); `Controllers/DashboardController.cs`
  + `Services/Dashboard/DashboardConsultas.cs` (plano 17); `Models/Avisos/TipoAviso.cs` (enum só de resposta);
  `Services/Escalas/EscalaFotografoConsultas.cs`; `Services/TiposEvento/TipoEventoPadrao.cs`;
  `Domain/Constants/PlanosPadrao.cs`, `Domain/Enums/TipoPlano.cs`, `TipoAssinante.cs`;
  `Infra.Data/Interceptors/AuditableEntitiesInterceptor.cs`; `Setup.RegisterCustomServices`.
- SPA: `modules/admin/assinantes/` (rotas, index, details em `MatDrawer`) e `modules/admin/planos/`;
  `resolvers/assinante.resolver.ts`; `app.routes.ts` (`rotasAdmin`) e `core/navigation/menu.data.ts`;
  `modules/assinante/inicio/inicio-grafico-status/` + `utils/grafico.ts`; `services/dashboard.service.ts`;
  `environments/environment.ts` e `environment.prod.ts`; `modules/shared/components/filtro-painel/`;
  `utils/mensagem-erro.ts`.

### Passo 0
Não se aplica (os `CLAUDE.md` existem).

### Back-end (`fartec:backend`; cada etapa termina com `dotnet build` sem erros; sem migration)

**Etapa 1: atribuição da candidatura e serviço de consultas**
- `EscalaFotografoConsultas`: método público novo que devolve `IQueryable` das candidaturas com o Id da conta candidata
  (`ContaId`, `CandidaturaId`, `EventoId`, `CreatedAt`), com o mesmo predicado de `MembrosVinculadosAsync` (comentado).
  Nunca loga nem projeta documento.
- `Services/Atividade/AtividadeConsultas` (scoped, `AsNoTracking`, projeção só de Id, assinante, datas e, na ficha,
  `EVE_NOME`). Constantes: `ToleranciaEdicaoSegundos = 60`, `DiasUsando = 7`, `DiasEsfriando = 30`,
  `SemanasGrafico = 8`, `LimiteLinhaDoTempo = 50`.
- Agregação no banco: por fonte, `GROUP BY` assinante com última criação/edição; por fonte, pares distintos
  (assinante, dia) dos últimos 56 dias com quantidades; candidato via Etapa 1 agrupado por `ContaId`; consulta das contas
  (Id, nome, e-mail, ativo, `ASS_TIPO`, `PLA_TIPO`, nome do plano, `CreatedAt`). Teto de 3 consultas por fonte, sem N+1;
  união em memória só do agregado.
- Por conta: `UltimaAcaoEm`, `UltimaAcaoTipo`, `Acoes30Dias`, `DiasComAcao30`, `Situacao` (Usando ≤ 7 dias, Esfriando
  8–30, Parado > 30 ou sem ação; **null para Gratuito**).

**Etapa 2: `AtividadeController`** (`api/Atividade/*`, `[Authorize(Roles = Admin)]`; anônimo 401, Assinante/Fotografo
403; `no-store`; erros `BadRequest(ErrorHelper.Seguro(ex, _logger))`; models e enums em `Models/Atividade/`)
- `GET Resumo` -> cartões por tipo (só ativas) e 8 semanas (segunda a domingo) com contas distintas com ação, 3 séries.
- `GET Listar?page&pageSize&busca&tipo&situacao&ativo` -> `PaginatedResponse<AtividadeListItem>`; `pageSize` ≤ 100;
  busca em nome/e-mail; `tipo` 1–3, `situacao` 1–3, `ativo` true|false|todos; inválido = 400 "Filtro inválido"; ordem
  por última ação (sem ação por último), nome, Id.
- `GET Obter?id=` -> cabeçalho + `Linha` (até 50 itens: `Tipo`, `Quando`, `EventoNome` só em ações de evento) ou 404
  "Conta não encontrada".
- Sem log por chamada; nunca logar documento, e-mail ou nome.
- Docs: `CLAUDE.md` da WebApi (controller + seção "Uso das contas (plano 29)") e regra do Financeiro no `CLAUDE.md` da
  raiz (incluir o `AtividadeController` entre os fluxos que não leem `LANCAMENTOS`/`GASTOSFIXOS`).

### Front-end (`fartec:frontend`; cada etapa termina com `npm run build` sem erros)

**Etapa 3: contrato no SPA** — environments (`Atividade: { resumo, listar, obter }`), `services/atividade.service.ts`,
models em `models/DTOs/responses/`, enums `TipoAtividade` (rótulo + ícone), `TipoContaUso`, `SituacaoUso`,
`resolvers/atividade.resolver.ts`.

**Etapa 4: telas**
- Rota `/admin/uso` em `rotasAdmin` (título "Uso das contas"), lazy `modules/admin/uso/uso.routes.ts`, filha `:id`
  (ficha em `MatDrawer`, tela cheia no celular). Menu do Admin: "Uso das contas", `heroicons_outline:chart-bar`, depois
  de Planos.
- `uso-index`: cartões (Coordenadores e Fotógrafos pagos: com ação em 7/30 dias e parados, de um total; Gratuitos:
  candidataram-se em 30 dias, de um total; clicar filtra a lista); gráfico `uso-grafico-semanas` (ApexCharts, barras
  agrupadas, `aria-label`, nota sobre o limite); lista paginada (25) com nome/e-mail, tipo/plano, cadastro, última ação
  ("há N dias · Editou o evento"), ações em 30 dias, dias com ação e selo com texto (Usando verde, Esfriando âmbar,
  Parado stone; Gratuito com texto neutro "Candidatou-se há N dias"/"Sem candidaturas"); busca com debounce de 600 ms e
  selects de tipo, situação e ativo; colunas recolhidas em telas menores; estados de carregando, erro e vazio.
- `uso-details`: cabeçalho (nome, tipo/plano, selo ou texto neutro, cadastro, última ação, números de 30 dias), link
  "Abrir ficha do assinante", linha do tempo por dia (ícone, rótulo, nome do evento, hora), aviso "Mostra o que a conta
  criou ou editou. Exclusões e edições antigas do mesmo registro não aparecem."
- Cores do plano 16; sem rolagem horizontal em 360 px.
- Docs: `CLAUDE.md` do SPA e `CLAUDE.md` da raiz (módulo 29).

### Contrato back ↔ front (só Admin; nomes C# exatos; datas ISO sem fuso)
```
GET api/Atividade/Resumo -> AtividadeResumoResponse {
  Hoje: "yyyy-MM-dd",
  Coordenadores, FotografosPagos: { Total, Com7Dias, Com30Dias, Paradas: int },
  Gratuitos: { Total, Com30Dias: int },
  Semanas: [{ Inicio: "yyyy-MM-dd", Coordenadores, FotografosPagos, Gratuitos: int }]   // 8, da mais antiga à atual
}
GET api/Atividade/Listar?page&pageSize&busca&tipo&situacao&ativo -> PaginatedResponse<AtividadeListItem {
  Id, ASS_NOME, ASS_EMAIL, ASS_ATIVO, TipoConta: int, PlanoNome: string|null, CadastradoEm,
  UltimaAcaoEm: DateTime|null, UltimaAcaoTipo: int|null, Acoes30Dias: int, DiasComAcao30: int,
  Situacao: int|null /* null no Gratuito */ }>
GET api/Atividade/Obter?id= -> AtividadeContaModel { (campos do ListItem) + Linha: [{ Tipo: int, Quando: DateTime, EventoNome: string|null }] }
```
Enums (só resposta): `TipoContaUso` 1 Coordenador, 2 FotografoPago, 3 Gratuito. `SituacaoUso` 1 Usando, 2 Esfriando,
3 Parado. `TipoAtividade` 1 EventoCriado, 2 EventoEditado, 3 EscalaAdicionada, 4 EscalaAlterada, 5 PendenciaCriada,
6 PendenciaAtualizada, 7 ArquivoEnviado, 8 ArquivoSubstituido, 9 LinkPublicoCriado, 10 LinkPublicoAlterado,
11 MembroCadastrado, 12 MembroEditado, 13 OrganizadorCadastrado, 14 OrganizadorEditado, 15 TipoEventoCriado,
16 TipoEventoEditado, 17 ChecklistCriado, 18 ChecklistEditado, 19 GrupoCriado, 20 GrupoEditado,
21 CandidaturaRespondida, 22 CandidaturaFeita.
Nunca saem: `ASS_CPF_CNPJ`, `MEM_CPF`, telefone, `LastLogin`, `*_ASSINANTE_ID` de terceiros, nada de `LAN_`/`GAF_`/`EPS_`.

### Critérios de pronto
- Acesso: só Admin (Assinante/Fotografo 403, anônimo 401), `no-store`.
- Nenhuma consulta cita `Lancamento`, `GastoFixo`, `EventoPessoal`, `LastLogin` ou tabelas do Identity; JSON sem
  documento, telefone nem `LastLogin`.
- Contagem: edição só com `UpdatedAt` > `CreatedAt` + 60 s; pendências do checklist e tipos padrão não contam como
  criação; criação de candidatura conta só para a conta candidata.
- Vínculo: atribuição em `EscalaFotografoConsultas`, mesmo predicado; `Escala/*`, `EscalaCoordenador/*`, `Vaga/*` sem
  mudança de comportamento.
- Tipo da conta conforme C4; Admin não aparece; Gratuito com `Situacao = null`.
- Desempenho: Resumo/Listar com no máximo 3 consultas por fonte + contas + candidaturas, agregadas no banco; Obter com
  no máximo 1 consulta por fonte com `Take(50)`; sem N+1.
- Selo 7/30 dias; filtros inválidos = 400; bloqueadas fora dos cartões e do gráfico.
- SPA: rota e menu só do Admin; environments nos dois arquivos; selo com texto; gráfico com `aria-label`; estados de
  carregando/erro/vazio; sem rolagem horizontal em 360 px.
- `dotnet build` e `npm run build` sem erro; nenhuma migration; `CLAUDE.md` da raiz, WebApi e SPA atualizados.

### Fora do escopo
Login/acesso; financeiro e agenda pessoal; tabela de log de ações (histórico completo e exclusões, exige migration:
plano futuro); índices; cache; exportar CSV; alertas para contas paradas; mudanças no Início do Admin e na tela de
Assinantes; upgrade do Gratuito como sinal; Assistente; acessos ao link público; desistência de candidatura; mudanças no
vínculo por documento.

### Verificação
- `dotnet build` e `npm run build` em cada etapa; revisão pelo `fartec:revisor`.
- Testes do `fartec:testador` (se o colaborador quiser): consultas agregadas traduzem e rodam no MySQL; evento criado
  agora aparece como criação e não como edição; candidatura do Gratuito aparece na ficha dele; Assinante recebe 403;
  tela em 360 px e no desktop.

## 2. Execução (pedreiros)

### Back-end, Etapa 1
- Arquivos criados/alterados:
  - `AgendaFotografo.WebApi/Services/Escalas/EscalaFotografoConsultas.cs` (alterado): método novo `IQueryable<CandidaturaConta> CandidaturasPorConta()`; os métodos existentes não mudaram (só o construtor ganhou `IBaseRepository<EventoCandidatura>` e `IBaseRepository<Assinante>`; sem outro ponto que instancie a classe, o DI resolve).
  - `AgendaFotografo.WebApi/Services/Atividade/AtividadeConsultas.cs` (novo).
  - `AgendaFotografo.WebApi/Setup.cs` (alterado): `services.AddScoped<AtividadeConsultas>()` em `RegisterCustomServices`.
  - `AgendaFotografo.WebApi/Models/Atividade/` (novos): `TipoContaUso`, `SituacaoUso`, `TipoAtividade`, `AtividadeListItem`, `AtividadeContaModel` (+ `AtividadeLinhaItem`), `AtividadeResumoResponse` (+ `AtividadeResumoTipo`, `AtividadeResumoGratuito`, `AtividadeSemana`) e `CandidaturaConta` (projeção interna, não sai na API).
- Atribuição da candidatura: `CandidaturasPorConta()` junta `EVENTOCANDIDATURAS` -> `MEMBROS` -> `ASSINANTES` (conta) por `MEM_CPF = ASS_CPF_CNPJ` (conta com documento de 11 ou 14 dígitos), exigindo conta diferente do assinante do membro, assinante do membro Coordenador e ativo (mesmo predicado de `MembrosVinculadosAsync`, visto do lado da conta) e dono da candidatura = dono do membro. O documento só entra no JOIN; nunca é projetado.
- Serviço `AtividadeConsultas` (scoped; constantes públicas `ToleranciaEdicaoSegundos = 60`, `DiasUsando = 7`, `DiasEsfriando = 30`, `SemanasGrafico = 8`, `LimiteLinhaDoTempo = 50`): 13 fontes (C3; o candidato vem da Etapa 1). Por fonte, no máximo 3 consultas (última criação/edição por conta com `MAX(CASE ...)`; criações por conta e dia; edições por conta e dia), sem N+1; a ficha usa 1 consulta por fonte com `Take(50)` mais 1 consulta final com o nome dos eventos citados. Gratuito: só a fonte de candidatura, `Situacao = null`.
- Assinaturas públicas: `Task<AtividadeResumoResponse> ResumirAsync(DateOnly hoje, CancellationToken)`; `Task<PaginatedResponse<AtividadeListItem>> ListarAsync(DateOnly hoje, int page, int pageSize, string? busca, TipoContaUso? tipo, SituacaoUso? situacao, bool? ativo /* nulo = todos */, CancellationToken)`; `Task<AtividadeContaModel?> ObterAsync(Guid id, DateOnly hoje, CancellationToken)` (nulo = "Conta não encontrada"). O controller (Etapa 2) valida os filtros (400 "Filtro inválido") e passa `DateOnly.FromDateTime(DateTime.Now)`; o serviço só limita `page >= 1` e `pageSize` a 1..100.
- Verificação: `dotnet build` sem erros; sem migration e sem índices; o banco não foi acessado. A tradução das consultas para SQL do MySQL foi conferida com um projeto descartável fora do repositório (fora da pasta do projeto), com conexão suprimida e leitor vazio (nenhuma conexão real), que capturou o SQL das consultas de `ResumirAsync`, `ListarAsync` e `ObterAsync`. Falta só rodar contra dados reais (testador).
- Desvios do plano:
  - Selo e janelas (C7 x decisão do colaborador): `Situacao` e os cartões "7/30 dias" usam dias civis desde a última ação (Usando <= 7, Esfriando 8 a 30, Parado > 30 ou sem ação, como na decisão do colaborador); já `Acoes30Dias`/`DiasComAcao30` usam a janela de 30 dias incluindo hoje (hoje e os 29 anteriores, C7). Por isso uma conta cuja última ação foi há exatamente 30 dias é Esfriando com `Acoes30Dias = 0`. Se o colaborador preferir janelas idênticas, é trocar uma constante.
  - Cartões: `Com7Dias` = Usando, `Com30Dias` = Usando + Esfriando, `Paradas` = Parado (Coordenadores e Fotógrafos pagos); Gratuitos `Com30Dias` = última candidatura há até 30 dias.
  - Linha do tempo: a ficha lê os registros tocados mais recentemente (até 50 por fonte) e os expande em até 2 pontos (criação e edição) em memória, em vez de uma união (`Concat`) no banco, porque o EF não traduz a união com tipo constante na projeção (`Unable to translate set operation after client projection`). O resultado é o mesmo: os 50 itens mais recentes.
  - O limite "Take(50)" por fonte soma 1 consulta extra (nomes dos eventos citados) na ficha.

### Back-end, Etapa 2
- Arquivos criados/alterados: `AgendaFotografo.WebApi/Controllers/AtividadeController.cs` (novo); `AgendaFotografo.WebApi/CLAUDE.md` (linha na tabela de controllers e seção "Uso das contas (plano 29)"); `CLAUDE.md` da raiz (só a regra transversal do Financeiro, com edição pontual; a alteração anterior não commitada foi preservada).
- Endpoints: `GET api/Atividade/Resumo`; `GET api/Atividade/Listar?page&pageSize&busca&tipo&situacao&ativo`; `GET api/Atividade/Obter?id=`. `[Authorize(Roles = Admin)]`, `no-store` em toda resposta, erros por `ErrorHelper.Seguro`, sem log por chamada.
- Migration: nenhuma.
- Desvios do plano: nenhum (`pageSize` acima de 100 é reduzido a 100, como no `AssinanteController`; `pageSize` menor que 1 vale 25).

### Front-end, Etapa 3
- Arquivos criados/alterados (`AgendaFotografo.WebSPA/src/`):
  - `environments/environment.ts` e `environment.prod.ts` (alterados): `Atividade: { resumo, listar, obter }`, mesma chave nos dois.
  - `app/services/atividade.service.ts` (novo): `AtividadeService` com `Resumo()`, `GetAllPaginated(filtros)` e `Get(id)`.
  - `app/models/DTOs/responses/` (novos): `AtividadeResumo.ts` (`AtividadeResumo`, `AtividadeResumoTipo`, `AtividadeResumoGratuito`, `AtividadeSemana`), `AtividadeListItem.ts` e `AtividadeConta.ts` (`AtividadeConta` estende o item da lista com `Linha`; `AtividadeLinhaItem`).
  - `app/models/DTOs/filters/AtividadeFiltro.ts` (novo): `{ page, pageSize, busca?, tipo?, situacao?, ativo? }`.
  - `app/models/enums/` (novos): `TipoAtividade.ts` (`TIPO_ATIVIDADE_ROTULO`, `TIPO_ATIVIDADE_ICONE`, `TIPO_ATIVIDADE_ICONE_PADRAO`), `TipoContaUso.ts` (`TIPO_CONTA_USO_ROTULO`, `TIPO_CONTA_USO`), `SituacaoUso.ts` (`SITUACAO_USO_ROTULO`, `SITUACAO_USO_COR`, `SITUACAO_USO`).
  - `app/resolvers/atividade.resolver.ts` (novo): `atividadeListResolver` (`{ resumo, lista }`, página 1, 25, ativos) e `atividadeDetailsResolver` (`{ conta }`).
- Rotas e menu: nenhum (Etapa 4).
- Permissões: nenhuma no SPA (só Admin; a API decide).
- Verificação: `npm run build` sem erros.
- Desvios do plano: nenhum.

### Front-end, Etapa 4
- Arquivos criados/alterados (`AgendaFotografo.WebSPA/src/app/`):
  - `app.routes.ts` (alterado): rota `uso` em `rotasAdmin` (`data.titulo` "Uso das contas", lazy).
  - `core/navigation/menu.data.ts` (alterado): item "Uso das contas" (`heroicons_outline:chart-bar`) do Admin, depois de Planos.
  - `modules/admin/uso/uso.routes.ts` (novo): index com a filha `:id` e os resolvers da Etapa 3.
  - `modules/admin/uso/uso-index/` (novo): cartões, gráfico, filtros e lista paginada.
  - `modules/admin/uso/uso-details/` (novo): ficha em `MatDrawer` com a linha do tempo por dia.
  - `modules/admin/uso/uso-grafico-semanas/` (novo): `app-uso-grafico-semanas` (ApexCharts, barras agrupadas, `aria-label`, nota do limite).
  - `utils/uso-conta.ts` (novo): textos "há N dias", "Candidatou-se há N dias" e formatos de data/hora de ISO sem fuso.
  - `models/enums/TipoContaUso.ts` (alterado): `TIPO_CONTA_USO_COR`.
  - `CLAUDE.md` do SPA (seção "Uso das contas (Admin, plano 29)" e menu do Admin) e da raiz (módulo 29, edição pontual).
- Rotas e menu: `/admin/uso` e `/admin/uso/:id`; item "Uso das contas" só no menu do Admin.
- Permissões: só Admin (bloco `/admin` com `AuthGuard`; a API também só aceita Admin).
- Verificação: `npm run build` sem erros; não abri a tela no navegador (sem a API no ar).
- Desvios do plano:
  - Cartões: os três botões de cada tipo são Usando / Esfriando / Parados (Esfriando = `Com30Dias - Com7Dias`), mais a linha "Com ação nos últimos 30 dias: X de Y", porque um botão "30 dias" (Usando + Esfriando) não tem filtro equivalente na API (só uma situação por vez).
  - Os filtros de tipo, situação e ativo são campos na própria página (não no painel lateral), por serem poucos e para os cartões poderem acioná-los.

## 3. Revisão (revisor)

### Rodada 1 (09/12/2026)

- Veredito: Aprovado, sem ajustes obrigatórios (só itens Menores)
- Build: dotnet build OK (`--no-incremental`, 0 erros); npm run build OK (chunk `app-modules-admin-uso-uso-routes` gerado, sem avisos)

**Pontos fortes**
- Privacidade cumprida: `AtividadeConsultas.cs` e `AtividadeController.cs` não citam `Lancamento`, `GastoFixo`, `EventoPessoal`, `LastLogin`, `Usuario` nem tabelas do Identity (conferido por busca no código). A conta é projetada só com Id, nome, e-mail, ativo, tipo, plano e `CreatedAt` (`AtividadeConsultas.cs:232-242`). O documento só aparece no JOIN de `EscalaFotografoConsultas.cs:51` e não sai na projeção. Não há log por chamada: o único log possível é o do `ErrorHelper.Seguro` em erro inesperado, sem dados.
- Acesso: `[Authorize(Roles = RoleNames.Admin)]` na classe (`AtividadeController.cs:16`) e `no-store` nas três actions. A rota `uso` fica só em `rotasAdmin` (`app.routes.ts:28`) e o item de menu só no bloco do Admin (`menu.data.ts:43-50`).
- Regras de contagem fiéis ao plano. Edição só com `UpdatedAt > CreatedAt + 60 s`, a mesma regra no SQL e em memória (`:379-380`, `:408-409`, `:435-436`). A pendência do checklist não conta como criação (`ContaCriacao = EVP_MODELO_ID == null`, `:294`), e os 7 tipos padrão também não (`:320`). A candidatura conta como criação só para o candidato: a fonte do dono tem `Criacao = null` (`:341-344`) e a do candidato vem de `CandidaturasPorConta()` (`:265-273`). O Gratuito tem `Situacao = null` (`:470`) e só a candidatura vale para ele (`Ignorar`, `:439-440`). Também conferi o caso da conta que o Admin voltou ao Gratuito: o histórico antigo de coordenador fica de fora na lista, nos cartões e na ficha (`somenteCandidatura`).
- Vínculo: `CandidaturasPorConta()` repete o predicado de `MembrosVinculadosAsync` visto pelo lado da conta: mesmo `MEM_CPF`, outro assinante, Coordenador e ativo, sem filtrar `MEM_ATIVO`. A ausência do teste "só dígitos" não muda o resultado, porque a igualdade com `MEM_CPF`, que só tem dígitos, já o garante. `MembrosVinculadosAsync`, `ConsultarAsync`, `Escala/*`, `EscalaCoordenador/*` e `Vaga/*` não mudaram no diff. O construtor ganhou dois repositórios, mas ninguém instancia a classe com `new`: a busca no repositório só acha a própria declaração e o DI resolve.
- Agregação no banco com número fixo de consultas por fonte (sem N+1). O argumento do `Take(50)` por fonte na linha do tempo está correto: todo ponto entre os 50 mais recentes da fonte pertence a um dos 50 registros com a maior chave.
- Contrato back↔front: os nomes batem campo a campo (`AtividadeListItem`, `AtividadeConta`/`Linha`, `AtividadeResumo`, `AtividadeSemana`), os enums `TipoContaUso` (1-3), `SituacaoUso` (1-3) e `TipoAtividade` (1-22) têm os mesmos valores e os nulos batem. Os dois environments ganharam `Atividade { resumo, listar, obter }`. As datas sem fuso são tratadas por regex, nunca por `new Date(iso)`.
- SPA: o selo sempre tem texto (`uso-index.component.html:176-179`, `uso-details.component.html:21-23`) e o gráfico tem `role="img"` com `aria-label` e todos os números (`uso-grafico-semanas.component.html:4`). Há estados de carregando, erro com "Tentar de novo" e vazio. As cores seguem o plano 16: marrom `#7C2D12`, laranja da marca só como preenchimento, e `gray`, que no `tailwind.config.js` é `stone`. Abaixo de `sm`, as colunas recolhem com `table-fixed`.
- Os desvios registrados pelos pedreiros conferem com o código e são razoáveis. O selo usa os dias desde a última ação, e as janelas de 30 dias incluem hoje (`:56-57`, `:463-476`). A linha do tempo é expandida em memória (`:185-194`). Os cartões trazem Usando/Esfriando/Parados (`uso-index.component.ts:271-273`). Os filtros ficam na própria página.
- Só as duas linhas previstas mudaram no `CLAUDE.md` da raiz: a regra do Financeiro e o módulo 29. O item "Teste grátis vencido" é anterior a esta obra. O `CLAUDE.md` da WebApi e o do SPA foram atualizados.

**Crítico**
- Nenhum

**Importante**
- Nenhum

**Menor**
1. `AtividadeConsultas.cs:168`, `CLAUDE.md` da WebApi (seção "Uso das contas", item Desempenho) e "2. Execução" (Etapa 1): o critério "Obter com no máximo 1 consulta por fonte com `Take(50)`" não vale ao pé da letra. A ficha também chama `AgregarAsync(id, ...)` para os números do cabeçalho, com até 3 consultas por fonte. No total são cerca de 4 por fonte, mais a conta e os nomes de eventos. Todas filtram por `*_ASSINANTE_ID`, que tem índice de FK, e o número é fixo (sem N+1), então o impacto prático é pequeno. Mas o relatório e o `CLAUDE.md` dizem só "1 consulta por fonte + 1". Como corrigir: registrar como desvio no plano e na documentação. Os números do cabeçalho precisam da agregação de qualquer jeito.
2. `AtividadeController.cs:48`: `tipo` e `situacao` são `int?`, e o controller base não tem `[ApiController]`. Um valor que não é número (`tipo=abc`) vira nulo em silêncio e a lista volta sem filtro, em vez do 400 "Filtro inválido" do plano. Número fora do enum já dá 400. O SPA nunca manda texto, então só afeta chamada manual. É o mesmo comportamento do `funcao` do `MembroController`. Como corrigir, se quiserem: receber como `string?` e validar com `int.TryParse`.
3. `uso-index.component.ts:98` e `uso-details.component.ts:44`: o "há N dias" usa a data do navegador (`hojeIso()`), e o selo usa a data do servidor. O `Resumo` já traz `Hoje`. Em fuso diferente do de São Paulo, o texto e o selo podem divergir em um dia. Como corrigir: usar `resumo.Hoje` como referência.
4. `AtividadeConsultas.cs:139-141`: com `busca` ou `tipo`, o `ListarAsync` agrega todas as contas da base e não só as filtradas, por causa do `AgregarAsync(null, ...)`. O resultado está certo, mas cada busca com debounce dispara as ~37 consultas completas. É melhoria para quando a base crescer, junto com a decisão sobre índices.
5. `AtividadeConsultas.cs:335-338`: cada linha nova em `GRUPOXMEMBRO` conta como um "Editou um grupo". Incluir 5 membros num grupo de uma vez gera 5 pontos iguais na linha do tempo e soma 5 em `Acoes30Dias`. Como corrigir, se incomodar: agrupar por (grupo, `CreatedAt` da linha) antes de contar.
6. `uso-index.component.html:184-185`: a linha da tabela abre a ficha só com o mouse (sem `tabindex` nem tecla Enter). É o mesmo padrão de `assinante-index`, então não é regressão. Fica como melhoria de acessibilidade para todas as listas.

**Não verificado**
- Tradução e execução das consultas no MySQL real: `GroupBy` com `MAX(CASE ...)`, `DATE_ADD` para os 60 s, `CONVERT(..., date)` no agrupamento por dia, `NOT IN` dos 7 nomes padrão e JOIN por documento. Os pedreiros dizem que conferiram o SQL sem banco. Confirmar com o testador abrindo `Resumo`, `Listar` e `Obter` contra o banco de teste.
- Tempo de resposta com dados reais (~37 consultas sequenciais por `Resumo`/`Listar`, sem índice em `CreatedAt`/`UpdatedAt`). Medir no banco de teste.
- Ausência de rolagem horizontal em 360 px (tabela, cartões, paginador e gráfico com rótulos a -45°). Pelo CSS deve caber, mas só dá para confirmar no navegador (DevTools em 360 px).
- Evento criado agora aparece como "Criou o evento", e não também como "Editou", no fluxo real do `Evento/Criar` (segundo `SaveChanges` do checklist). Também não foi conferido que a candidatura de uma conta Gratuito aparece na ficha dela. Os dois ficam para o testador.

## 4. Testes (testador)

Não executado: dispensado pelo colaborador.
