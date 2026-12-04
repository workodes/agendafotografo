# 25 - Candidaturas da equipe

- Data: 01/12/2026
- Commit de partida: e2cd629. Decisão do colaborador (01/12/2026): o ajuste anterior, ainda sem commit, entra no mesmo pacote desta obra. São a ordem dos eventos por status dentro do dia, o `PUT Evento/AtualizarStatus` com o `app-evento-status-chip` e o conflito de escala só na mesma data e hora (`EscalaConsultas`, avisos e Assistente). A revisão deve conferir esse ajuste junto com esta obra.
- Status: Revisado (rodada 1: aprovado sem ajustes; a conferência do ajuste da regra 15 trouxe 1 Importante, corrigido em seguida pela sessão principal, ver "Ajuste do Importante da conferência"); aguarda os testes no navegador (migration `Candidaturas` não aplicada)

## 1. Plano (engenheiro)

### Objetivo
O coordenador cria grupos na Equipe, como "CrossFit" e "Noturna". Na ficha do evento, ele abre as candidaturas para toda a equipe (membros com função Fotógrafo) ou só para os grupos escolhidos.

A vaga aparece na aba nova **Vagas** para quem cumpre tudo isto:
- está na Equipe, ativo;
- tem CPF ou CNPJ cadastrado no membro;
- tem conta no quemclica com esse mesmo documento (Fotógrafo gratuito ou coordenador de outra equipe).

Ali a pessoa marca "Tenho disponibilidade". O coordenador vê os candidatos na ficha: aprovar já escala a pessoa, recusar a deixa de fora.

### Decisões do colaborador (01/12/2026)
1. **Abertura gravada no próprio evento.** Quatro colunas novas em `EVENTOS`:
   - `EVE_CANDIDATURA_ABERTA` (bool, padrão false);
   - `EVE_CANDIDATURA_SO_GRUPOS` (bool; false = toda a equipe);
   - `EVE_CANDIDATURA_PRAZO` (date?);
   - `EVE_CANDIDATURA_VAGAS` (int?).

   Tabelas novas: `EVENTOXGRUPO` (`EXG_`, grupos liberados no evento), `EVENTOCANDIDATURAS` (`ECA_`, tabela filha do evento), `GRUPOS` (`GRU_`) e `GRUPOXMEMBRO` (`GXM_`). Só `Evento/Candidatura` e `Evento/AtualizarCandidatura` mexem nessas colunas. `Criar`, `Atualizar` (`Aplicar`/`EventoModel`) e `AtualizarStatus` não mexem, e `EventoModel` e `EventoListItem` não as expõem.
2. **Nomes:** o módulo se chama "Candidaturas" (`ModuloPlano` 8) e a aba, "Vagas".
3. **Ações do candidato:** só "Tenho disponibilidade" e "Desistir", sem "Não posso".
4. **O que o candidato vê antes da aprovação:** nome, data, hora, cidade, local, tipo, coordenador, Informações e flyer.
5. **Aprovar já escala.** Se a pessoa sair da escala, a candidatura volta para Recusada. Para recusar uma aprovada, é preciso tirar da escala antes.
6. **Grupos** fazem parte do módulo Candidaturas.
7. **Desistir** só enquanto a candidatura estiver Aguardando.
8. **Prazo** opcional. **Vagas** só informativas, não fecham sozinhas.
9. Só membro **ativo** vê as vagas.
10. **Aviso no sino** para as candidaturas que aguardam resposta.
11. **"Toda a equipe"** = só membros com `FuncaoMembro.Fotografo`. Por grupo, vale qualquer função.
12. **Quem se candidata:** só quem está na Equipe. Organizador, não.
13. **Acesso:** só com login, sem link anônimo.
14. **Privacidade aceita:** quem se candidata revela, ao agir, que tem conta. A lista de membros continua sem indicar nada.
15. **Encerramento (decisão de 01/12/2026, depois da revisão):** a partir do dia do evento (`EVE_DATA <= hoje`), toda candidatura Aguardando conta como Recusada: quem não foi aprovado até o dia do evento é rejeitado automaticamente. A regra é calculada na leitura, num ponto único, sem rotina em segundo plano e sem gravar em GET. Ela vale para `Candidatos`, para os contadores do `Candidatura`, para o aviso do sino e para o `Vaga`. O prazo vencido e o fechamento manual só impedem candidaturas novas: não rejeitam ninguém, e as Aguardando continuam aguardando até o dia do evento. No dia do evento, a vaga some da aba Vagas (é visível só com `EVE_DATA > hoje`). O coordenador ainda pode aprovar uma Recusada pela ficha.

### Referência no projeto
- **Vínculo por documento:** a regra é única e será reaproveitada. Está em `WebApi/Services/Escalas/EscalaFotografoConsultas.cs` e `Services/CurrentUser/FotografoEscopo.cs` (`ObterContaEscalaAsync`). Os controllers `EscalaController` e `EscalaCoordenadorController` são o molde do controller do candidato.
- **Opção por evento com seção na ficha:** actions `Link`/`AtualizarLink` do `EventoController` e `WebSPA/.../eventos/evento-link-publico/`.
- **Escala:** `EventoController.AdicionarMembro`, `RemoverMembro` e `Excluir`, e `Services/Eventos/EscalaConsultas.cs` (`OutrosEventosAsync`, conflito por data e hora, só aviso).
- **Tabelas filhas:** `EVENTOPENDENCIAS` e `EVENTOXMEMBRO`.
- **Molde do cadastro dos Grupos:**
  - API: `TipoEventoController`, com a sincronização de filhos copiada do `PlanoController`;
  - SPA: `tipos-evento` e `equipe`.
- **Módulos:** `ModuloPlano`, `Services/Planos/ModulosAcesso.cs` (`LiberadoParaAssinanteAsync`), `ModulosCatalogo` e `[ModuloPlano]`. No SPA: `modulo.guard.ts`, `plano-modulo.service.ts` e `SECOES_FICHA`.
- **Avisos:** `Services/Avisos/AvisoConsultas.cs`, `TipoAviso` e `shared/components/aviso-item/`.
- **Tela do candidato:** `modules/fotografo/escala-detalhe/` (lista branca e flyer por blob).
- **Menu e rotas:** `core/navigation/menu.data.ts` e `app.routes.ts`.

### Back-end

**Etapa 1: entidades, maps e migration `Candidaturas`**
- **`Evento`** ganha as 4 colunas. Os bools começam em false no C#, sem `HasDefaultValue`. Nenhum índice novo.
- **`Grupo`** (`GRUPOS`/`GRU_`): `GRU_ASSINANTE_ID`, `GRU_NOME` (até 60), `GRU_ATIVO`. Índice único `(GRU_ASSINANTE_ID, GRU_NOME)`.
- **`GrupoMembro`** (`GRUPOXMEMBRO`/`GXM_`): assinante, grupo e membro. Índice único `(GXM_GRUPO_ID, GXM_MEMBRO_ID)` e índice `(GXM_ASSINANTE_ID, GXM_MEMBRO_ID)`.
- **`EventoGrupo`** (`EVENTOXGRUPO`/`EXG_`): assinante, evento e grupo. Índice único `(EXG_EVENTO_ID, EXG_GRUPO_ID)`.
- **`EventoCandidatura`** (`EVENTOCANDIDATURAS`/`ECA_`):
  - colunas: assinante dono, evento, `ECA_MEMBRO_ID` e `ECA_STATUS` (enum `StatusCandidatura`: 1 Aguardando, 2 Aprovada, 3 Recusada);
  - índices: único `(ECA_EVENTO_ID, ECA_MEMBRO_ID)` e `(ECA_ASSINANTE_ID, ECA_STATUS)`;
  - não grava a conta nem o documento de quem se candidatou.
- **Enums:** `ModuloPlano.Candidaturas = 8`, com `[Description("Candidaturas")]` e descrição em `ModulosCatalogo`. Nasce desligado em todos os planos; os planos padrão não mudam.
- **Migration:**
  - 4 `AddColumn` em `EVENTOS` (bools com `defaultValue: false`) e o `CreateTable` das 4 tabelas;
  - FKs `Restrict`; DbSets registrados;
  - gerada sem acessar o banco.

**Etapa 2: `GrupoController` (`api/Grupo/*`)**
- **Acesso:** `[Authorize(Roles = Assinante)]` e `[ModuloPlano(Candidaturas)]`. Molde `TipoEventoController`. Tenant só por `AssinanteEscopo`, e toda carga é por Id e assinante.
- **`Listar`** devolve `PaginatedResponse<GrupoListItem { Id, GRU_NOME, GRU_ATIVO, QtdMembros }>`.
- **`Obter`** devolve `GrupoModel { Id, GRU_NOME, GRU_ATIVO, MembroIds, Membros[{ Id, MEM_NOME, MEM_INSTAGRAM, MEM_FUNCAO, MEM_ATIVO }] }`. Não achou: 404 "Grupo não encontrado".
- **`Criar` / `Atualizar`:**
  - nome único por assinante (400 "Já existe um grupo com este nome.");
  - membro de outro assinante: 400 "Membro não encontrado.";
  - membro inativo só fica se já estava no grupo (400 "Membro inativo.");
  - `GRUPOXMEMBRO` sincronizado por entidades rastreadas, numa transação.
- **`Inativar` / `Ativar`:** idempotentes. Não há Excluir. Grupo inativo deixa de liberar vagas.
- **`Opcoes`** no formato de sempre. `MEM_CPF` nunca sai.

**Etapa 3: abertura no evento (actions do `EventoController`, `[ModuloPlano(Candidaturas)]`, `no-store`)**
- **`GET Candidatura?id=`** devolve `EventoCandidaturaItem { EVE_CANDIDATURA_ABERTA, EVE_CANDIDATURA_SO_GRUPOS, EVE_CANDIDATURA_PRAZO, EVE_CANDIDATURA_VAGAS, GrupoIds, Aguardando, Aprovadas, Recusadas }`.
- **`PUT AtualizarCandidatura?id=`** recebe o body `EventoCandidaturaModel`:
  - carrega a entidade rastreada e altera só as 4 colunas; sincroniza `EVENTOXGRUPO`; tudo numa transação;
  - "Só grupos" com a candidatura aberta exige ao menos um grupo (400 "Escolha ao menos um grupo.");
  - grupo de outro assinante: 400 "Grupo não encontrado."; grupo inativo: 400 "Grupo inativo.", salvo se já estava gravado;
  - abrir evento Cancelado ou com data passada: 400;
  - prazo novo ou alterado precisa ficar entre hoje e a data do evento;
  - vagas de 1 a 99;
  - fechar mantém os candidatos.
- **`Excluir` do evento** passa a apagar `EVENTOCANDIDATURAS` e `EVENTOXGRUPO` na mesma transação.

**Etapa 4: `VagaController` (`api/Vaga/*`, lado do candidato)**
- **Vínculo sem regra nova:** `EscalaFotografoConsultas` ganha um método que devolve os membros vinculados à conta, com o predicado que já existe. `Escala` e `EscalaCoordenador` continuam iguais.
- **`Services/Candidaturas/VagaConsultas`:** a vaga é visível quando tudo isto vale:
  - existe membro vinculado **ativo** do dono;
  - a candidatura está aberta;
  - o evento não está cancelado e é de hoje em diante;
  - o prazo está vazio ou é de hoje em diante;
  - em "toda a equipe", o membro tem `MEM_FUNCAO = Fotografo`; em "só grupos", o membro está num grupo ativo do evento;
  - o dono tem o módulo, conferido por um ponto único no `ModulosAcesso`.
- **Acesso:** `[Authorize(Roles = Fotografo,Assinante)]`, sem `[ModuloPlano]`, com `ObterContaEscalaAsync`, `no-store` e 403 de vínculo antes do `catch`.
- **Actions:**
  - **`GET Listar`** devolve `VagaItem[] { EventoId, EVE_NOME, EVE_DATA, EVE_HORA, EVE_CIDADE, EVE_LOCAL, TipoEventoNome, CoordenadorNome, EVE_CANDIDATURA_PRAZO, EVE_CANDIDATURA_VAGAS, MinhaCandidatura, Escalado }`;
  - **`GET Obter?id=<EventoId>`** devolve `VagaEventoModel`: os campos do `VagaItem` mais `EVE_INFORMACOES` e `TemFlyer`. É lista branca. Sem vínculo: 404 "Vaga não encontrada.";
  - **`GET Arquivo?id=&tipo=1`** serve só o flyer;
  - **`POST Candidatar?id=`** grava Aguardando. Responde 400 se a pessoa já se candidatou (o índice único também barra o clique duplo) ou já está escalada, e 404 sem vaga visível;
  - **`DELETE Desistir?id=`** só funciona com Aguardando; caso contrário, 400.
- **Log:** nunca documento, nome ou telefone.

**Etapa 5: candidatos na ficha (actions do `EventoController`, `[ModuloPlano(Candidaturas)]`)**
- **`GET Candidatos?id=`** devolve `EventoCandidatoItem[] { Id, MembroId, MEM_NOME, MEM_INSTAGRAM, MEM_FUNCAO, MEM_ATIVO, ECA_STATUS, CandidatadoEm, Escalado, OutrosEventos }`. Ordem: Aguardando, Aprovada, Recusada.
- **`POST AprovarCandidato?id=`** recebe `{ EVM_POSICAO }` opcional:
  - grava Aprovada e escala na mesma transação;
  - a inserção na escala é um método privado único, também usado pelo `AdicionarMembro`;
  - membro inativo: 400.
- **`POST RecusarCandidato?id=`:** candidatura Aprovada dá 400 "Tire o membro da escala para recusar a candidatura.".
- **Escala e candidatura sempre coerentes:**
  - `RemoverMembro` de um aprovado deixa a candidatura Recusada;
  - `AdicionarMembro` (ficha, Visão do dia ou Assistente) de um candidato deixa a candidatura Aprovada.

**Etapa 6: aviso no sino**
- **Tipo novo:** `TipoAviso.CandidaturasAguardando = 6`, gravidade Atenção, agrupado. Chave `candidaturas-aguardando`, título "N candidaturas aguardando resposta" e 3 eventos em Detalhes.
- **O que conta:** só candidaturas Aguardando de eventos não cancelados, de hoje em diante, e só se o dono tiver o módulo.

**Etapa 7: documentação**
- Atualizar o `CLAUDE.md` da WebApi, o do Infra.Data e o da raiz. Na lista de módulos da raiz, o 25 passa a ser Candidaturas e o e-mail de lembretes vira o 26.

### Front-end
- **Enums e environments:**
  - enums: `ModuloPlano.Candidaturas = 8`, `TipoAviso` 6 e `StatusCandidatura`. Os rótulos do candidato são "Aguardando o coordenador", "Aprovado" e "Não selecionado";
  - environments, nos dois arquivos: `Grupo.*`, `Evento.candidatura|atualizarCandidatura|candidatos|aprovarCandidato|recusarCandidato` e `Vaga.*`.
- **Services:** `grupo.service.ts`, `vaga.service.ts` (um só para os dois perfis) e métodos novos no `EventoService`.
- **Grupos** (`modules/assinante/grupos/`, molde `tipos-evento`):
  - rota `/assinante/grupos` com `ModuloGuard`; item Cadastros > Grupos;
  - lista com busca e filtro de situação;
  - ficha no drawer com nome e membros em chips;
  - Inativar e Ativar com confirmação.
- **Ficha do evento** (seção `sec-candidaturas`, componente `evento-candidaturas`, molde `evento-link-publico`):
  - toggle "Aceitar candidaturas";
  - escolha "Toda a equipe (fotógrafos)" ou "Só grupos" (multi-select);
  - prazo e vagas, os dois opcionais;
  - aviso quando o evento está cancelado ou já passou;
  - lista de candidatos com alerta de conflito e os botões "Aprovar e escalar" e "Recusar";
  - selo "N aguardando" na navegação.
- **Sino:** o `aviso-item` passa a tratar o tipo 6.
- **Aba Vagas** (`modules/shared/vagas/`):
  - rotas `vagas` e `vagas/:id` para Fotógrafo e Assinante; item Vagas no menu dos dois, logo depois de Agenda;
  - cada card traz data, hora, nome, cidade, "Equipe de X", prazo, vagas e status, com os botões "Tenho disponibilidade" e "Desistir";
  - para quem já está escalado, o card leva ao detalhe da escala;
  - o detalhe tem o visual do `escala-detalhe`, com o flyer por blob;
  - mensagem de vazio própria; o 404 vira "Esta vaga não está mais disponível.".
- **Admin:** nada a codar. Você liga o módulo nos planos pela tela.

### Contrato back <-> front
Os formatos estão descritos nas Etapas 2 a 6. `id` sempre vai na query. Datas no formato "yyyy-MM-dd" e horas em "HH:mm:ss". Os erros vêm em texto pt-BR. `EventoModel` e `EventoListItem` não mudam.

### Critérios de pronto
1. A migration traz só as 4 colunas em `EVENTOS` e as 4 tabelas novas, e foi gerada sem acessar o banco.
2. O cadastro do evento (`Aplicar`, `ParaModel`, `EventoModel`, `EventoListItem`, `AtualizarStatus`) não cita `EVE_CANDIDATURA_*`.
3. Sem o módulo, `Grupo/*` e as actions de candidatura respondem 403 "Candidaturas não está disponível no seu plano.". A seção da ficha e o item Grupos somem.
4. A regra do documento continua só em `EscalaFotografoConsultas`, e `Escala/*` e `EscalaCoordenador/*` devolvem o mesmo que antes.
5. A vaga aparece só nas condições da Etapa 4. Fora delas, `Vaga/*` responde o mesmo 404.
6. `VagaEventoModel` é lista branca, e `Vaga/Arquivo` serve só o flyer.
7. Candidatura repetida dá 400, inclusive no clique duplo. Desistir fora do Aguardando também dá 400.
8. Aprovar escala na mesma transação; o conflito só avisa. Recusar uma aprovada dá 400.
9. `RemoverMembro` e `AdicionarMembro` mantêm a candidatura coerente com a escala.
10. `Evento/Excluir` apaga junto as candidaturas e os grupos do evento.
11. Os Grupos isolam o tenant, e o nome é único por assinante.
12. O aviso aparece só para o dono que tem o módulo.
13. Nenhum model expõe `MEM_CPF` ou `ASS_CPF_CNPJ`, e nenhum log traz documento, nome ou telefone.
14. As rotas e o menu Vagas existem nos dois perfis, e `dotnet build` e `npm run build` passam sem erros.

### Fora do escopo
- Link anônimo e Organizador como candidato.
- Botão "Não posso", mensagens entre candidato e coordenador e vagas que fecham sozinhas.
- E-mail, push ou WhatsApp.
- Indicador na Agenda e grupos como filtro.
- Histórico de vagas.
- Vagas no Assistente, no Dashboard ou na busca.
- Locks além dos índices únicos.

## 2. Execução (pedreiros)

### Back-end, Etapa 1
- Arquivos criados: `Domain/Entities/{Grupo,GrupoMembro,EventoGrupo,EventoCandidatura}.cs`, `Domain/Enums/StatusCandidatura.cs`, `Infra.Data/Mapping/{Grupo,GrupoMembro,EventoGrupo,EventoCandidatura}Map.cs`, migration `20261201182418_Candidaturas` (+ Designer).
- Arquivos alterados: `Domain/Entities/Evento.cs` (4 colunas `EVE_CANDIDATURA_*`), `Domain/Enums/ModuloPlano.cs` (`Candidaturas = 8`), `WebApi/Services/Planos/ModulosCatalogo.cs` (descrição), `Infra.Data/Mapping/EventoMap.cs`, `Infra.Data/Context/EfDbContext.cs` (DbSets `Grupos`, `GrupoMembros`, `EventoGrupos`, `EventoCandidaturas` e maps), `EfDbContextModelSnapshot.cs`.
- Migration: `Candidaturas` (4 AddColumn em `EVENTOS`, bools com `defaultValue: false`; CreateTable de `GRUPOS`, `GRUPOXMEMBRO`, `EVENTOXGRUPO`, `EVENTOCANDIDATURAS`; FKs Restrict). Gerada sem acessar o banco; não aplicada. `dotnet build` sem erros.
- Desvios do plano: nenhum.

### Back-end, Etapa 2
- Arquivos criados: `WebApi/Controllers/GrupoController.cs`, `Models/Cadastros/{GrupoListItem,GrupoModel}.cs` (`GrupoModel` traz também `GrupoMembroItem`), `Validators/Grupo/GrupoValidator.cs`.
- Endpoints: `GET api/Grupo/Listar`, `GET Obter?id=`, `POST Criar`, `PUT Atualizar`, `POST Inativar?id=`, `POST Ativar?id=`, `GET Opcoes`.
- Migration: nenhuma.
- Desvios do plano: nenhum. `Inativar`/`Ativar` devolvem o `GrupoModel`, como no `TipoEventoController`.

### Back-end, Etapa 3
- Arquivos criados: `Models/Eventos/{EventoCandidaturaModel,EventoCandidaturaItem}.cs`, `Validators/Evento/EventoCandidaturaValidator.cs`.
- Arquivos alterados: `Controllers/EventoController.cs` (repositórios de `EventoGrupo`, `EventoCandidatura` e `Grupo` no construtor; actions `Candidatura` e `AtualizarCandidatura`; `Excluir` apaga `EVENTOCANDIDATURAS` e `EVENTOXGRUPO` na mesma transação). `Aplicar`, `ParaModel`, `EventoModel`, `EventoListItem` e `AtualizarStatus` não foram tocados.
- Endpoints: `GET api/Evento/Candidatura?id=`, `PUT api/Evento/AtualizarCandidatura?id=`.
- Migration: nenhuma.
- Desvios do plano: nenhum. Interpretações: "abrir" cancelado/passado só é barrado na transição de fechada para aberta; o prazo só é conferido quando é novo ou mudou; fechar grava os valores do body e mantém candidatos e grupos conforme enviados.

### Back-end, Etapa 4
- Arquivos criados: `WebApi/Controllers/VagaController.cs`, `Services/Candidaturas/VagaConsultas.cs`, `Models/Fotografo/VagaItem.cs` (`VagaItem` e `VagaEventoModel`).
- Arquivos alterados: `Services/Escalas/EscalaFotografoConsultas.cs` (novo `MembrosVinculadosAsync`, que concentra o predicado do documento; `ConsultarAsync` passou a usá-lo por subconsulta `IN`, mesmo critério de antes; construtor ganhou `IBaseRepository<Membro>`), `Services/Planos/ModulosAcesso.cs` (`AssinantesComModulo(modulo)`, `IQueryable<Guid>` do banco, usável dentro de consulta), `Setup.cs` (`VagaConsultas` scoped).
- Endpoints: `GET api/Vaga/Listar`, `GET api/Vaga/Obter?id=`, `GET api/Vaga/Arquivo?id=&tipo=1`, `POST api/Vaga/Candidatar?id=`, `DELETE api/Vaga/Desistir?id=`.
- Migration: nenhuma.
- Desvios do plano: nenhum. Interpretações: com mais de um membro vinculado do mesmo dono, a candidatura usa o de menor Id, e "já candidatou/já escalado" olha todos os membros vinculados; `Desistir` sem candidatura da conta responde o mesmo 404 "Vaga não encontrada."; sem login válido de Fotografo/Assinante e sem vínculo = 403 padrão.

### Back-end, Etapa 5
- Arquivos criados: `WebApi/Models/Eventos/EventoCandidatoItem.cs` (`EventoCandidatoItem` e `EventoCandidatoAprovarModel`).
- Arquivos alterados: `Controllers/EventoController.cs` (actions `Candidatos`, `AprovarCandidato`, `RecusarCandidato`; método privado único `InserirNaEscalaAsync`, usado também pelo `AdicionarMembro`, que passa a marcar a candidatura Aprovada; `RemoverMembro` deixa a candidatura Aprovada como Recusada, na mesma transação).
- Endpoints: `GET api/Evento/Candidatos?id=<evento>`, `POST api/Evento/AprovarCandidato?id=<candidatura>`, `POST api/Evento/RecusarCandidato?id=<candidatura>` (todos `[ModuloPlano(Candidaturas)]`, no-store).
- Migration: nenhuma.
- Desvios do plano: nenhum. Interpretações: `Aprovar` e `Recusar` devolvem o `EventoCandidatoItem` atualizado; recusar uma Recusada é idempotente; aprovar quem já está escalado dá 400 "Este membro já está escalado neste evento."; o Assistente não escala por esse caminho (não usa `EventoMembro`), então não precisou de ajuste.

### Back-end, Etapa 6
- Arquivos alterados: `WebApi/Models/Avisos/TipoAviso.cs` (`CandidaturasAguardando = 6`), `WebApi/Services/Avisos/AvisoConsultas.cs` (construtor ganhou `IBaseRepository<EventoCandidatura>` e `ModulosAcesso`; novo `AdicionarCandidaturasAsync`).
- Aviso: Atenção, agrupado, `Chave` `candidaturas-aguardando`, título "N candidaturas aguardando resposta", até 3 eventos em `Detalhes` ("<nome> (dd/MM): N"), `Data` = evento mais próximo, `EventoId` só com um evento. Só Aguardando de eventos não cancelados de hoje em diante e só se o dono tem o módulo (`LiberadoParaAssinanteAsync`).
- Endpoints: nenhum novo (`GET api/Aviso/Listar`). Migration: nenhuma. Desvios do plano: nenhum.

### Back-end, Etapa 7
- Documentação atualizada: `CLAUDE.md` da WebApi (tabela de correspondência, seção "Candidaturas da equipe", mapa endpoint -> módulo, aviso tipo 6, `MembrosVinculadosAsync` e `AssinantesComModulo`), `CLAUDE.md` do Infra.Data (colunas, tabelas, enum, migration `Candidaturas` não aplicada) e `CLAUDE.md` da raiz (módulo 25 = Candidaturas, e-mail de lembretes vira o 26, Vagas no vínculo por documento e `Candidaturas = 8`).
- Desvios do plano: nenhum.

### Front-end
- Arquivos criados: enums `StatusCandidatura.ts`; models `entities/Grupo.ts`, `DTOs/responses/{GrupoListItem,EventoCandidaturaItem,EventoCandidatoItem,VagaItem}.ts`, `DTOs/requests/EventoCandidaturaModel.ts`; services `grupo.service.ts` e `vaga.service.ts`; `resolvers/grupo.resolver.ts`; `modules/assinante/grupos/` (routes, `grupo-index`, `grupo-details`); `modules/assinante/eventos/evento-candidaturas/`; `modules/shared/vagas/` (`vagas.routes.ts`, `vaga-lista`, `vaga-detalhe`).
- Arquivos alterados: `environment.ts` e `environment.prod.ts` (`Grupo.*`, `Vaga.*` e 5 chaves `Evento.*`), `ModuloPlano.ts` (8, rótulo e ícone), `TipoAviso.ts` (6), `utils/aviso.ts`, `evento.service.ts`, `evento-details.component.{ts,html}`, `app.routes.ts`, `menu.data.ts`.
- Rotas e menu: `/assinante/grupos` (`ModuloGuard`, `data.modulo = Candidaturas`) e item Cadastros > Grupos (`meta.modulo`); `vagas` e `vagas/:id` em `rotasAssinante` e `rotasFotografo`, sem guarda de módulo, e item Vagas (`heroicons_outline:hand-raised`) depois de Agenda nos dois menus. Seção `sec-candidaturas` na ficha do evento (entre Equipe e Pendências, `modulo: Candidaturas`, `bloqueadaNoNovo`), com selo "N aguardando".
- Comportamento: abertura salva por botão "Salvar candidaturas" (toggle, Toda a equipe/Só grupos, prazo, vagas); candidatos com "Aprovar e escalar" e "Recusar", alerta de conflito (`textoOutrosEventos`); aprovar recarrega a Equipe e os candidatos, e escalar, remover da escala e mudança de data recarregam os candidatos. Aviso tipo 6: ficha do evento se há `EventoId`, senão Agenda no dia de `Data`. Vagas: card com data, hora, nome, cidade, "Equipe de X", prazo, vagas e situação; Candidatar/Desistir recarregam a lista/detalhe; "Escalado" leva a `/<perfil>/escalas/:id`; detalhe com flyer por blob revogado no `ngOnDestroy`.
- Permissões: Grupos e seção da ficha só com o módulo Candidaturas; Vagas sem módulo (a API decide).
- `npm run build`: sem erros.
- Desvios do plano: nenhum. Interpretações: "Aprovar e escalar" também aparece para candidatura Recusada (a API decide); Desistir pede confirmação; textos de vazio das Vagas escritos por mim (não havia texto no plano).

### Back-end, Ajuste pós-revisão
- Arquivos criados: `WebApi/Services/Candidaturas/CandidaturaRegras.cs` (ponto único da regra 15: `Encerrada`, `Efetivo`, `EfetivamenteAguardando`).
- Arquivos alterados: `Controllers/EventoController.cs` (contadores do `Candidatura` e `Candidatos` com status efetivo e ordem coerente; o fechamento NÃO grava Recusada, conforme a correção do colaborador), `Services/Avisos/AvisoConsultas.cs` (só efetivamente Aguardando, `EVE_DATA > hoje`), `Services/Candidaturas/VagaConsultas.cs` (vaga visível só com `EVE_DATA > hoje`; `MinhaCandidatura` efetiva), `Controllers/VagaController.cs` (`Desistir` de efetivamente Recusada = 400), `Setup.cs` (using em vez do namespace completo), `CLAUDE.md` da raiz (item 25) e da WebApi (regra 15; frase do `AvisoConsultas`).
- Endpoints: nenhum novo. Migration: nenhuma. Desvios do plano: nenhum.

### Ajuste do Importante da conferência (sessão principal, 01/12/2026)
- API (`EventoController.AtualizarCandidatura`): abrir candidaturas agora é barrado também no dia do evento, por `CandidaturaRegras.Encerrada`, com a mensagem 400 "Evento de hoje ou com data passada não aceita candidaturas.". O prazo novo ou alterado vai de hoje até a véspera do evento (400 "O prazo deve ser até a véspera do evento."). Isso resolve o Menor do prazo.
- SPA (`evento-candidaturas`): `passado` usa `<= hojeIso()`; o aviso diz "A partir do dia do evento: não dá para abrir candidaturas."; o datepicker do prazo tem `[min]` = hoje e `[max]` = véspera do evento (Menor 6 da rodada 1).
- `CLAUDE.md` da WebApi: as duas mensagens foram atualizadas.
- `dotnet build` e `ng build` passaram sem erros.

### Front-end, ajustes do colaborador
1. **Grupo rápido na ficha:** com "Só grupos", o botão "Novo grupo" ao lado do select abre `grupo-rapido-dialog.component.ts` (nome + membros, `POST api/Grupo/Criar`); ao salvar, as opções de grupos são relidas e o grupo criado já fica marcado no select (formulário sujo; falta clicar em "Salvar candidaturas").
2. **Aba Vagas no padrão da Agenda** (`modules/shared/vagas/vaga-lista/`): Lista agrupada por dia (itens compactos) e Calendário (pílulas/marcadores por dia e painel do dia), toggle e `?mes=&visao=&dia=` na query string, Lista padrão no celular e Calendário a partir de md, navegação ◀ mês ▶ e "Hoje" (utils/calendario). Carga única de `Vaga/Listar`, com o mês filtrado no SPA. Cores: sem candidatura = laranja, Aguardando = âmbar, Aprovado/Escalado = verde, Não selecionado = cinza (com legenda). Filtros: "Todas / Minhas candidaturas" e, com mais de uma equipe, select de Equipe (pelo nome do coordenador). "Tenho disponibilidade", "Desistir" e "Ver a escala" ficam no item da lista e no painel do dia. A API não mudou; `npm run build` sem erros.

## 3. Revisão (revisor)

### Rodada 1 (01/12/2026)

- Veredito: Aprovado, sem ajustes (os itens Menores ficam a critério do colaborador)
- Build: dotnet build OK; npm run build OK
- Escopo: o diff inteiro desde `e2cd629` (40 arquivos alterados e 48 novos), incluindo o ajuste anterior que o colaborador decidiu juntar a esta obra (ordem por status, `Evento/AtualizarStatus` com `app-evento-status-chip`, conflito por data e hora).

**Pontos fortes**
- O tenant vem sempre do escopo. Toda carga do coordenador é feita por Id e assinante (`GrupoController`, `Candidatura`, `AtualizarCandidatura`, `Candidatos`, `AprovarCandidato`, `RecusarCandidato`). No `VagaController`, assinante e membro saem só da consulta de visibilidade (`VagaController.cs:131-137`), nunca do body.
- A regra do documento continua num lugar só. `MembrosVinculadosAsync` (`EscalaFotografoConsultas.cs:288-301`) tem o mesmo predicado de antes. O `ConsultarAsync` (`:304-319`) passou a usá-lo por subconsulta `IN` e manteve as checagens de escala e evento no mesmo assinante. O resultado de `Escala/*` e `EscalaCoordenador/*` é equivalente; só mudou a ordem (ver Menor 4).
- Escala e candidatura ficam coerentes por um método único, `InserirNaEscalaAsync` (`EventoController.cs:1115-1142`), usado por `AdicionarMembro` e `AprovarCandidato`. O `RemoverMembro` (`:609-627`) leva Aprovada para Recusada na mesma transação. Não há outro caminho que grave em `EVENTOXMEMBRO` (conferido por grep).
- Critério 2: `Atualizar` usa a entidade rastreada com `Aplicar` (`EventoController.cs:310-321`), então as colunas `EVE_CANDIDATURA_*` não são sobrescritas pela edição comum. `EventoModel`, `EventoListItem` e `AtualizarStatus` não as citam.
- Migration limpa: 4 `AddColumn` (bools com `defaultValue: false`) e 4 `CreateTable` com FKs `Restrict`. O snapshot não remove nada.
- Leitura das traduções EF pedidas, sem acesso ao banco:
  - todas as subconsultas usam o mesmo `EfDbContext` scoped (`Setup.cs:185`; o `BaseRepository` recebe o contexto);
  - o `Escalado` com `_repEventoMembro.SelectContext().Any(...)` dentro da projeção repete um padrão que já existe (`DashboardConsultas.cs:116`);
  - o ternário do `OrderBy` e o `OrdemStatus` viram `CASE`;
  - o `GroupBy` do aviso agrupa por colunas escalares, com a navegação expandida antes;
  - `donos.Contains(...)` vira `IN`.
  Nada indica avaliação no cliente.
- Clique duplo: o índice único `(ECA_EVENTO_ID, ECA_MEMBRO_ID)` é tratado no `catch (DbUpdateException)`, que devolve o mesmo 400 "Você já se candidatou a esta vaga." (`VagaController.cs:142-148`).
- Lista branca respeitada: `VagaEventoModel` não traz organizador, equipe, notas, documento nem ids de assinante. O `Arquivo` serve só o tipo 1. Os logs trazem só o `EventoId`.
- SPA:
  - environments nos dois arquivos;
  - enums com os mesmos números (`ModuloPlano` 8, `TipoAviso` 6, `StatusCandidatura` 1 a 3);
  - nomes C# exatos nos models;
  - erros da API no snackbar por `mensagemErro`;
  - flyer por blob, revogado no `ngOnDestroy`;
  - a ficha do grupo mantém o membro inativo já gravado como opção "(inativo)" (`grupo-details.component.ts:142-149`), coerente com a regra da API.
- O chip de status só aparece nos eventos próprios (`agenda.component.html:45,155`). A Agenda recarrega pelo `alterado$`.

**Crítico**
- Nenhum

**Importante**
- Nenhum

**Menor**
1. `CLAUDE.md` (raiz), item 25 da lista de módulos: ainda diz "back-end construído (etapas 1 a 7), aguarda o front-end". O front já foi entregue. Trocar por "construído (back-end e front-end), aguarda revisão e testes (migration `Candidaturas` não aplicada)".
2. `AgendaFotografo.WebApi/CLAUDE.md`, seção Avisos: a frase do plano 24 "o `AvisoConsultas` não consulta módulos" agora contradiz o item `CandidaturasAguardando` da mesma seção e a de `ModulosAcesso`. Ajustar para "só consulta o módulo Candidaturas (tipo 6)".
3. `evento-details.component.ts:322-326`: `aoAprovarCandidato` chama `recarregarEquipe()`, que por sua vez chama `candidaturas.recarregarCandidatos()` (`:786-791`). O próprio componente já recarregou em `aprovar()` (`evento-candidaturas.component.ts:206`), então saem duas requisições `Candidatura` + `Candidatos` iguais. É inofensivo; dá para tirar uma das duas.
4. `EscalaFotografoConsultas.cs:331-333`: a ordem de `Escala/Listar` e `EscalaCoordenador/Listar` mudou (cancelados por último no dia). Vem do ajuste anterior juntado à obra, está documentado e o SPA faz a mesma coisa. Só registro que o critério 4 ("devolvem o mesmo que antes") vale para o conteúdo, não para a ordem.
5. `evento-candidaturas.component.html:31`: `[disabled]` no `mat-slide-toggle` junto com `formControlName` funciona, mas o Angular avisa no console em dev. A forma idiomática é `form.get('aberta').disable()` ou `enable()` no `aplicarResumo`.
6. `evento-candidaturas.component.html:50`: o datepicker do prazo não tem `[min]`/`[max]` (hoje e a data do evento). A API barra, mas limitar na tela evita o 400.
7. `Setup.cs:197`: `VagaConsultas` foi registrado com o namespace completo em vez de `using`. Só estilo.
8. Comportamento a observar no uso: quando o coordenador fecha as candidaturas ou o prazo vence, o candidato em Aguardando deixa de ver a vaga e não consegue mais desistir (404). O coordenador continua vendo o candidato, e o aviso tipo 6 segue contando. Está de acordo com o plano (visibilidade só nas condições da Etapa 4), mas vale confirmar se é o esperado.

**Não verificado**
- As traduções EF/Pomelo no MySQL real foram conferidas só na leitura: `VagaConsultas.VisiveisAsync` com `Any` aninhado e `IN` de `AssinantesComModulo`, `MembrosVinculadosAsync` como subconsulta, `GroupBy` do aviso, `CASE` do `OrdemStatus` e do `Candidatos`. Como confirmar: aplicar a migration `Candidaturas`, abrir as telas com o log de SQL do EF em `Information` e conferir que nenhuma consulta cai em avaliação no cliente e que `Escala/Listar` devolve os mesmos eventos de antes.
- O `dotnet build` respondeu em poucos segundos (incremental). Se quiser confirmar com compilação completa, use `dotnet build --no-incremental`.
- O fluxo de ponta a ponta no navegador, com duas contas (coordenador A com o módulo ligado no plano e fotógrafo com o documento gravado em um membro de A): abrir candidaturas, ver a vaga, candidatar, clique duplo, desistir, aprovar e escalar com conflito na mesma hora, remover da escala (deve virar Recusada), aviso no sino e sumiço da seção e do menu Grupos sem o módulo. Fica para o testador.

### Conferência do ajuste (01/12/2026)

Recorte: a decisão 15 (encerramento no dia do evento) e os Menores 1, 2 e 7 da rodada 1, como descritos em "Back-end, Ajuste pós-revisão". Build: `dotnet build --no-incremental` OK (0 avisos, 0 erros); `npm run build` OK.

1. Ponto único da regra 15: RESOLVIDO (`WebApi/Services/Candidaturas/CandidaturaRegras.cs:16-24`). `Encerrada` (`EVE_DATA <= hoje`), `Efetivo` (em memória) e `EfetivamenteAguardando` (expressão) têm a mesma condição. A expressão só usa coluna, navegação e um `DateOnly` capturado, então o EF traduz para `ECA_STATUS = 1 AND EVE_DATA > @hoje` com JOIN em `EVENTOS`. Os únicos usos estão em `EventoController.cs:1177,1339`, `VagaConsultas.cs:128`, `VagaController.cs:169` e `AvisoConsultas.cs:262`, conferidos por grep.
2. `Evento/Candidatos`, status efetivo e ordem: RESOLVIDO (`EventoController.cs:1154-1181`). A projeção traz `EVE_DATA`, e o status efetivo é aplicado em memória antes da ordem. Por isso a ordem (Aguardando, Aprovada, Recusada, depois `CandidatadoEm`) já segue o status efetivo. `AprovarCandidato` e `RecusarCandidato` devolvem o item pelo mesmo método.
3. Contadores do `Evento/Candidatura`: RESOLVIDO (`EventoController.cs:1337-1343`). No dia do evento ou depois, as Aguardando passam a contar em `Recusadas` e `Aguardando` fica 0. `Aprovadas` não muda.
4. Aviso tipo 6: RESOLVIDO (`AvisoConsultas.cs:257-263`). Só conta as efetivamente Aguardando, ou seja, com `EVE_DATA > hoje`, depois do filtro de assinante e de cancelado. O `GroupBy` continua igual ao conferido na rodada 1.
5. `Vaga`, visibilidade, `MinhaCandidatura` e `Desistir`: RESOLVIDO.
   - `VagaConsultas.cs:46`: a vaga só aparece com `e.EVE_DATA > hoje`.
   - `:128`: `MinhaCandidatura` usa o status efetivo.
   - `VagaController.cs:167-170`: `Desistir` de uma efetivamente Recusada responde 400.
   - Com a visibilidade nova, a vaga já some no dia do evento (404 antes de chegar ao `Efetivo`). O cálculo efetivo no `Vaga/*` serve de defesa e não muda o que o candidato vê.
6. `AtualizarCandidatura` não grava Recusada ao fechar: RESOLVIDO (`EventoController.cs:1021-1094`). A action só altera as 4 colunas `EVE_CANDIDATURA_*` e `EVENTOXGRUPO`, sem nenhuma escrita em `EVENTOCANDIDATURAS`. Fechar e o prazo vencido continuam sem rejeitar ninguém, e as Aguardando seguem Aguardando até o dia do evento.
7. Menor 1 (`CLAUDE.md` raiz, item 25): RESOLVIDO (`CLAUDE.md:108`).
8. Menor 2 (`WebApi/CLAUDE.md`, frase do `AvisoConsultas`): RESOLVIDO (`AgendaFotografo.WebApi/CLAUDE.md:153`). A regra 15 também está documentada em `:161,233,235`.
9. Menor 7 (`Setup.cs`, `using`): RESOLVIDO (`Setup.cs:13,198`).
10. Front coerente sem mudança: RESOLVIDO, com uma ressalva (ver Problemas novos).
    - Na ficha, o `ECA_STATUS` efetivo 3 aparece como "Recusada" (`evento-candidaturas.component.html:81`). "Recusar" some e "Aprovar e escalar" continua disponível (`:89,93`), o que bate com "o coordenador ainda pode aprovar uma Recusada".
    - O selo "N aguardando" usa o contador efetivo (`:4`).
    - Na aba Vagas, o status 3 aparece como "Não selecionado". No dia do evento, a vaga cai no estado 404 "Esta vaga não está mais disponível." (`vaga-detalhe.component.html:19-22`) ou some da lista.

**Problemas novos da correção**
- Importante (back-end e front-end): no dia do evento ainda dá para abrir as candidaturas, mas elas não servem para nada.
  - Onde: `EventoController.cs:1049-1053` só barra `EVE_DATA < hoje`, e `evento-candidaturas.component.ts:94-96` (`passado`) usa o mesmo `<`.
  - O que acontece: com `EVE_DATA == hoje`, o toggle "Aceitar candidaturas" fica habilitado e a API aceita. A tela mostra "Candidaturas abertas.", mas pela regra 15 a vaga não aparece para ninguém naquele dia, e qualquer candidatura já conta como Recusada.
  - Por que importa: o coordenador que abre a vaga de última hora acha que a equipe está vendo, e não está.
  - Correção: na API, trocar a condição por `CandidaturaRegras.Encerrada(evento.EVE_DATA, hoje)` com a mensagem "Evento de hoje ou com data passada não aceita candidaturas.". No front, `passado` passa a ser `<= hojeIso()`, com o aviso do `:27` ajustado ("A partir do dia do evento: não dá para abrir candidaturas."). Fechar continua liberado.
- Menor: um prazo igual à data do evento ainda é aceito (`EventoController.cs:1059`; o `CLAUDE.md` da WebApi, `:235`, diz que essa regra não mudou), mas a vaga já some nesse dia. Na prática, esse prazo vale o mesmo que a véspera. Se quiser deixar coerente: `prazo >= evento.EVE_DATA` = 400 "O prazo deve ser até a véspera do evento.", junto com o Menor 6 da rodada 1 (`[max]` do datepicker na véspera).
- Menor: o comentário em `vaga-detalhe.component.html:18` não cita "dia do evento" entre os motivos do 404. Só comentário.

**Pendências para o colaborador decidir**
- Se o Importante acima entra como ajuste (recomendado) ou se aceita que, no dia do evento, o toggle abra uma vaga que ninguém vê.
- Continua valendo o Menor 8 da rodada 1, agora com a regra 15: com a vaga fechada ou o prazo vencido, o candidato Aguardando não vê mais a vaga e não consegue desistir (404). Para o coordenador, ele continua Aguardando até o dia do evento e conta no sino. Está de acordo com a decisão 15, mas confirme se é o esperado.

**Observações fora do escopo**
- Nenhuma

## 4. Testes (testador)
