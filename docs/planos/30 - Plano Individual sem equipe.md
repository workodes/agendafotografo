# 30 - Plano Individual sem equipe

- Data: 17/12/2026
- Commit de partida: c7b9e41
- Status: Concluído

## Contexto
O "Fotógrafo pago" (role Assinante, plano de tipo Individual, `PLA_TIPO = 1`) hoje vê o menu Cadastros (Equipe, Organizadores, Tipos de evento, Checklist padrão), porque esses itens são base fixa para todo plano pago (`PlanosPadrao.ModulosBase`). O colaborador decidiu que um fotógrafo não tem cadastros: **o evento do fotógrafo é só dele e não envolve equipe**. Em vez de um módulo marcável novo, quem decide é o **tipo do plano** (já existe desde o plano 27). Sem migration. Plano Organizador: nada muda.

## 1. Plano (engenheiro)

### Decisões do colaborador (fechadas)
- D1. Quem decide é o tipo do plano (`TipoPlano.Individual`). Sem migration.
- D2. No Individual somem: grupo Cadastros inteiro (Equipe, Organizadores, Tipos de evento, Grupos), seção Escala da ficha, Candidaturas, "Convidar fotógrafo" e o **campo Organizador** inteiro (inclusive "+ novo organizador"). Tipo de evento continua obrigatório, com os 7 tipos padrão da conta; `TipoEvento/Opcoes` continua liberado.
- D3. A API recusa dados de equipe vindos de conta Individual (não só esconde no SPA).
- D4. O Checklist padrão sai de Cadastros e passa a abrir por um botão na tela Pendências, para **todos** os planos (continua base).
- D5. Continuam iguais: Agenda, ficha (local, rota, flyer, arquivos), Pendências, Financeiro/Link público/Avisos/Assistente conforme módulos, "Eventos de outras equipes" e Vagas (candidato).
- D6. Visão da semana e Candidaturas viram **módulos só de Organizador pelo tipo** (negados ao Individual mesmo com linha em `PLANOMODULOS`; fora da ficha do plano Individual, dos cadeados do Gratuito e da vitrine Individual).
- D7. O plano do autocadastro (`CoordenadorCompletoId`) fica **travado no tipo Organizador**.
- D8. 403 com **texto pronto por recurso** (concordância certa); o SPA reconhece "disponível/disponíveis no seu plano.".
- D9. Dados antigos de equipe de uma conta que vira Individual: **não mexer** (nada apagado; escala por documento e link público seguem como estão).
- D10. Textos do Individual aprovados (ver Etapa 3 e 6).

### Referência no projeto
- Acesso por plano: `Domain/Constants/PlanosPadrao.cs`, `Domain/Enums/ModuloPlano.cs`, `Domain/Enums/TipoPlano.cs`, `WebApi/Services/Planos/ModulosAcesso.cs`, `PlanoModulosCache.cs`, `ModulosCatalogo.cs`, `VitrineConsulta.cs`, `WebApi/Attributes/ModuloPlanoAttribute.cs` + `ModuloPlanoFilter.cs` (molde), `Services/Security/SessaoUsuarioCache.cs`, `AuthController` (`EmitirLoginAsync`, `Modulos`), `PlanoController`, `Validators/Plano/PlanoValidator.cs`, `Seed.cs` (`GarantirPlanosPadraoAsync`).
- Pontos de equipe: `MembroController`, `OrganizadorController`, `TipoEventoController`, `GrupoController`, `EventoController` (`GarantirTipoEOrganizadorAsync`, escala, `GarantirResponsavelAsync`, candidaturas), `Services/Avisos/AvisoConsultas.cs`, `Services/Chat/ChatFerramentas.cs` e `ChatPrompt.cs`, `ChatController`, `Services/Candidaturas/VagaConsultas.cs`.
- SPA: `core/navigation/menu.data.ts`, `navigation.service.ts`, `core/services/plano-modulo.service.ts`, `core/auth/guards/modulo.guard.ts`, `app.routes.ts`, `models/AuthModel`, `models/enums/ModuloPlano.ts` (`ehBloqueioDeModulo`), resolvers de evento/agenda/pendência, `modules/assinante/eventos/evento-details/` (`SECOES_FICHA`), `agenda/`, `pendencias/`, `inicio/`, `checklist-padrao/`, `layout/common/assistente/`, `modules/admin/planos/`, `modules/fotografo/upgrade-plano-dialog/`.
- Planos 24 e 27 em `docs/planos/`.

### Back-end (cada etapa termina com `dotnet build` limpo; sem migration)

**Etapa 1: o tipo do plano no acesso**
- `ModulosCatalogo.SoOrganizador` = { `VisaoSemana`, `Candidaturas` }.
- `PlanoModulosInfo` ganha o tipo (mesma carga; `PLA_TIPO = 0` vale Organizador). `ModulosUsuario` ganha `Tipo`; Assinante sem plano = Organizador.
- `ModulosAcesso` tira `SoOrganizador` do Individual em `ObterAsync`, `ObterParaUsuarioAsync`, `LiberadoAsync`, `LiberadoParaAssinanteAsync`, `ObterCadeadosAsync`; `AssinantesComModulo` exige plano não Individual para esses módulos. Novo `TipoDoPlanoParaAssinanteAsync(assinanteId, ct)`. Tenant/plano sempre do banco.
- `LoginResponse` e `ModulosUsuarioResponse` ganham `PlanoTipo` (`TipoPlano?`; nulo para Admin/Fotografo).
- Atributo novo `Attributes/SomenteOrganizadorAttribute(string mensagem)` (classe ou action), tratado pelo mesmo `ModuloPlanoFilter`, só na role Assinante: plano Individual → **403 texto com a mensagem pronta**. Log só com `AssinanteId` e recurso.
- Marcação:
  - `MembroController` (classe): "Equipe não está disponível no seu plano."
  - `OrganizadorController` (classe, inclusive `Opcoes`): "Organizadores não estão disponíveis no seu plano."
  - `TipoEventoController` em `Listar/Obter/Criar/Atualizar/Inativar/Ativar` (**`Opcoes` livre**): "Tipos de evento não estão disponíveis no seu plano."
  - `EventoController` em `Membros`, `OpcoesEscala`, `AdicionarMembro`, `AtualizarMembro`, `RemoverMembro`: "Escala não está disponível no seu plano."
  - `GrupoController` (classe, além do `[ModuloPlano(Candidaturas)]`): "Grupos não estão disponíveis no seu plano."
  - `Evento/Dia` e candidaturas caem pelo módulo (negado ao Individual). Sem marcação: `PendenciaModelo/*`, pendências, `EscalaCoordenador/*`, `Vaga/*`, `Local`, `Auth`.
- Invalidação: nada novo (`Plano/Atualizar` já invalida `PlanoModulosCache`; `AlterarPlano` já invalida `SessaoUsuarioCache`; `UpgradePlano/Trocar` derruba a sessão).

**Etapa 2: escritas, avisos e Assistente**
- `Evento/Criar|Atualizar`: no Individual, `EVE_ORGANIZADOR_ID` deve ser igual ao gravado (no `Criar`, nulo); senão 400 "Organizador não está disponível no seu plano." (junto de `GarantirTipoEOrganizadorAsync`).
- `AdicionarPendencia|AtualizarPendencia`: mesma regra para `EVP_MEMBRO_ID` → 400 "Responsável não está disponível no seu plano.".
- `AvisoConsultas`: Individual sem "Sem equipe" e sem `ConflitoEscala` (tipo 4).
- Assistente: `ChatFerramentas.Montar(assinanteId, individual)`; no Individual saem `BuscarOrganizadores` e `BuscarMembros`, `ProporEvento` recusa organizador e membros, `ConsultarDia` sem equipe/livres/conflitos, `BuscarEventos` ignora `membroId`/`incluirEquipe`; `ChatPrompt` diz "a conta é individual: sem equipe e sem organizador".

**Etapa 3: planos no Admin, vitrine e Seed**
- `Plano/Criar|Atualizar`: Individual (inclusive Gratuito) com módulo de `SoOrganizador` → 400 "<Módulo> é só do plano Organizador.". `CoordenadorCompletoId` com tipo ≠ Organizador → 400 "O plano do autocadastro é sempre do tipo Organizador.".
- `Plano/Listar.QtdModulos` conta só os módulos válidos para o tipo.
- `Plano/Modulos`: `ModuloCatalogoItem.SoOrganizador` (bool) e `SempreLiberadosIndividual` (`string[]`).
- `PlanosPadrao.ModulosBaseIndividual` = "Agenda e ficha do evento (local, rota e arquivos)", "Pendências e checklist padrão", "Eventos de outras equipes"; `TextoBaseVitrineIndividual` = "Agenda, ficha do evento e pendências".
- `VitrineConsulta`: Individual usa `TextoBaseVitrineIndividual` e descarta `SoOrganizador`. Formato do JSON não muda.
- Seed: "Fotógrafo pago" nasce sem módulos (só banco novo).

**Dados existentes (D9)**: nada apagado; leitura do próprio tenant em endpoints base não muda (o SPA não mostra); escala por documento e link público seguem iguais. Voltando a Organizador, tudo reaparece na requisição seguinte.

### Front-end (cada etapa termina com `npm run build` limpo)

**Etapa 4: estado, menu, rotas, Checklist padrão e 403**
- `AuthModel`, `Usuario`, `ModulosUsuario` ganham `PlanoTipo`. `PlanoModuloService`: `planoTipo` + `Individual()`; `alterado$` emite quando o tipo muda; `ReagirAoBloqueio` sai de rota `data.somenteOrganizador`.
- `ehBloqueioDeModulo`/`AuthorizationErrorHandlerService` reconhecem "disponível no seu plano." e "disponíveis no seu plano." (D8).
- `menu.data.ts`: "Checklist padrão" sai de Cadastros; grupo Cadastros com `meta: { somenteOrganizador: true }`, filtrado no `NavigationService` quando `Individual()`.
- `ModuloGuard` lê `data.somenteOrganizador` → `/assinante/nao-disponivel`. Rotas `equipe`, `organizadores`, `tipos-evento`, `grupos` com o flag e o guard. `checklist-padrao` sem guarda.
- Pendências: botão "Checklist padrão" no cabeçalho (todos os planos); Checklist padrão com "Voltar para Pendências".

**Etapa 5: telas base no Individual**
- Ficha do evento: resolver sem `Evento/Membros` e `Organizador/Opcoes`; esconde `sec-equipe`; some campo Organizador e "+ novo organizador"; devolve o `EVE_ORGANIZADOR_ID` carregado sem mexer.
- Agenda: sem `Membro/Opcoes`, sem filtro Membro, sem linha/coluna de equipe.
- Pendências: sem `Membro/Opcoes`, sem filtro/coluna/campo Responsável; devolve o `EVP_MEMBRO_ID` carregado.
- Início: sem cartão "Sem equipe em 30 dias", bloco Equipe e chip "Sem equipe"; "Cidades e organizadores" vira "Cidades".
- Assistente: sem `Organizador/Opcoes`, rascunho sem Organizador e Membros, confirmar sem `AdicionarMembro`.

**Etapa 6: Admin (Planos) e oferta do Gratuito**
- `app-modulos-plano` recebe o tipo: Individual (inclusive Gratuito) não mostra `SoOrganizador`; trocar para Individual desmarca. "Sempre liberados" usa `SempreLiberadosIndividual`. Contagens por tipo.
- `plano-details`: select de tipo travado em Organizador no plano do autocadastro; aviso fixo ao trocar o tipo de plano com assinantes: "As contas deste plano mudam na hora: no Individual, equipe, organizadores e escala ficam guardados e escondidos."
- `upgrade-plano-dialog`: "No plano pago você continua vendo os eventos em que foi escalado e passa a criar e organizar os seus: agenda, pendências e checklist padrão. Veja abaixo o que cada plano inclui."

### Contrato back ↔ front
- `LoginResponse.PlanoTipo`; `GET api/Auth/Modulos` → `{ PlanoNome, Modulos, PlanoTipo }` (`TipoPlano`: 1 Individual, 2 Organizador; nulo para Admin/Fotografo). No Individual, `Modulos` nunca traz 2 nem 8.
- `GET api/Plano/Modulos` → `{ Liberaveis: [{ Modulo, Nome, Descricao, SoOrganizador }], SempreLiberados, SempreLiberadosIndividual }`.
- 403 texto (Individual): "Equipe não está disponível no seu plano.", "Organizadores não estão disponíveis no seu plano.", "Tipos de evento não estão disponíveis no seu plano.", "Escala não está disponível no seu plano.", "Grupos não estão disponíveis no seu plano.", e os de módulo "Visão da semana / Candidaturas não está disponível no seu plano.".
- 400 texto: "Organizador não está disponível no seu plano.", "Responsável não está disponível no seu plano.", "<Módulo> é só do plano Organizador.", "O plano do autocadastro é sempre do tipo Organizador.".
- Sem mudança: `Plano/Vitrine`, `UpgradePlano/*`, `TipoEvento/Opcoes`, `EventoModel`, `EventoListItem`, `DashboardResumoResponse`, `AvisosResponse`.

### Critérios de pronto
1. `dotnet build` e `npm run build` limpos; nenhuma migration; nada aplicado no banco.
2. Individual: 403 com os textos acima nos endpoints marcados; `TipoEvento/Opcoes`, `PendenciaModelo/*`, pendências, `EscalaCoordenador/*`, `Vaga/*` = 200. Organizador: nada muda.
3. Individual com organizador/responsável novo → 400; com o valor gravado passa e mantém.
4. `ModulosAcesso` é o único ponto de decisão; Individual nunca tem VisaoSemana/Candidaturas; mudança de tipo/plano vale na requisição seguinte.
5. Avisos do Individual sem "Sem equipe" e `ConflitoEscala`; Assistente sem equipe/organizador.
6. Plano Individual com módulo `SoOrganizador` → 400; plano do autocadastro travado em Organizador; vitrine Individual com o texto novo; Seed do "Fotógrafo pago" sem módulos.
7. SPA Individual: sem Cadastros no menu; rotas de cadastro → "não disponível"; ficha sem Escala, Candidaturas e Organizador; Agenda/Pendências/Início sem equipe, responsável e organizador; nenhuma chamada a `Membro/*`, `Organizador/*`, `Evento/Membros`.
8. Todos os planos: "Checklist padrão" fora de Cadastros, aberto pelo botão em Pendências.
9. Admin: plano Individual/Gratuito sem cartões de Visão da semana e Candidaturas; "Sempre liberados" do Individual; aviso ao trocar tipo; tipo travado no plano do autocadastro.
10. Dados antigos não apagados e reaparecem ao voltar para Organizador.
11. Nenhum documento, e-mail, nome ou telefone em log.
12. `CLAUDE.md` da raiz, WebApi e WebSPA atualizados, com o item 30 na lista de módulos.

### Fora do escopo
Apagar/migrar dados de equipe; `EVL_MOSTRAR_EQUIPE`, "Observações para a equipe" e categorias de pendência "Escala da equipe"/"Organizador" no Individual; esconder campos de equipe nas leituras da API (só SPA); aviso no "Alterar plano" do Admin; textos da landing estática; cobrança e teste vencido. Riscos aceitos: Admin pode mudar o tipo de plano com assinantes (há aviso); SPA percebe a mudança no F5 ou no primeiro 403; linhas antigas de módulos `SoOrganizador` ficam no banco sem efeito; uma instância da API.

## Verificação
- `dotnet build` (solução) e `npm run build` (WebSPA) após cada etapa.
- Revisão pelo `fartec:revisor` (modo revisão completa) contra este plano.
- Testes no navegador (opcional, `fartec:testador`): login com conta de plano Individual (menu sem Cadastros, rota `/assinante/equipe` → não disponível, ficha sem Escala/Organizador, botão Checklist padrão em Pendências) e com conta Organizador (nada muda); Admin na ficha do plano Individual e no plano do autocadastro. Depende das migrations `Planos`, `Candidaturas` e `PlanoTipo` aplicadas no banco de teste (zeus).

## 2. Execução (pedreiros)

### Back-end, Etapa 1 (o tipo do plano no acesso)
- Arquivos criados: `AgendaFotografo.WebApi/Attributes/SomenteOrganizadorAttribute.cs`.
- Arquivos alterados: `Services/Planos/ModulosCatalogo.cs` (`SoOrganizador` = VisaoSemana e Candidaturas), `Services/Planos/PlanoModulosCache.cs` (`PlanoModulosInfo` com `Tipo`; `PLA_TIPO = 0` vale Organizador), `Services/Planos/ModulosAcesso.cs` (`ModulosUsuario.Tipo`; `DoPlanoAsync` tira `SoOrganizador` do Individual, o que vale para `ObterAsync`, `ObterParaUsuarioAsync`, `LiberadoAsync`, `LiberadoParaAssinanteAsync` e `ObterCadeadosAsync`; `AssinantesComModulo` exige plano não Individual para esses módulos; novo `TipoDoPlanoParaAssinanteAsync(assinanteId, ct)`), `Attributes/ModuloPlanoFilter.cs` (trata `SomenteOrganizador` antes do módulo, só role Assinante, 403 texto com a mensagem do atributo; log só com `AssinanteId` e o recurso), `Models/LoginModel.cs` (`LoginResponse.PlanoTipo`), `Models/Auth/ModulosUsuarioResponse.cs` (`PlanoTipo`), `Controllers/AuthController.cs` (`EmitirLoginAsync` e `Modulos` preenchem `PlanoTipo`), e as marcações em `MembroController` (classe), `OrganizadorController` (classe, inclusive `Opcoes`), `TipoEventoController` (`Listar`, `Obter`, `Criar`, `Atualizar`, `Inativar`, `Ativar`; `Opcoes` livre), `EventoController` (`Membros`, `OpcoesEscala`, `AdicionarMembro`, `AtualizarMembro`, `RemoverMembro`) e `GrupoController` (classe, antes do `[ModuloPlano(Candidaturas)]`).
- Endpoints: nenhum novo. Contrato: `LoginResponse.PlanoTipo` e `GET api/Auth/Modulos` -> `{ PlanoNome, Modulos, PlanoTipo }` (`TipoPlano?`: 1 Individual, 2 Organizador; nulo para Admin/Fotografo e na resposta pendente; Assinante sem plano = 2). No Individual, `Modulos` nunca traz 2 nem 8.
- Migration: nenhuma
- Desvios do plano: nenhum. Observação: o `SomenteOrganizador` é conferido antes do `ModuloPlano` no mesmo filtro, para o `GrupoController` responder "Grupos não estão disponíveis no seu plano." (e não o texto de Candidaturas).
- Verificação: `dotnet build` da solução sem erros e sem avisos.

### Back-end, Etapa 2 (escritas, avisos e Assistente)
- Arquivos alterados (todos em `AgendaFotografo.WebApi/`): `Controllers/EventoController.cs` (injeta `ModulosAcesso`; `GarantirTipoEOrganizadorAsync` e `GarantirResponsavelAsync` recusam, no Individual, organizador/responsável diferente do gravado), `Services/Avisos/AvisoConsultas.cs` (tipo do plano por `TipoDoPlanoParaAssinanteAsync`; Individual sem "Sem equipe" e sem `ConflitoEscala`), `Controllers/ChatController.cs` (injeta `ModulosAcesso`, calcula `individual` e repassa), `Services/Chat/ChatFerramentas.cs` (`Montar(assinanteId, individual)`), `Services/Chat/ChatPrompt.cs` (`Montar(agora, individual)`).
- Evento: `Criar` e `Atualizar` passam por `GarantirTipoEOrganizadorAsync`; no Individual, `EVE_ORGANIZADOR_ID` diferente do gravado (no `Criar`, não nulo) = 400 "Organizador não está disponível no seu plano."; igual ao gravado passa e mantém. `AdicionarPendencia` e `AtualizarPendencia` passam por `GarantirResponsavelAsync`: `EVP_MEMBRO_ID` diferente do gravado (na criação, não nulo) = 400 "Responsável não está disponível no seu plano.". O tipo vem do `ModulosAcesso.ObterAsync` (banco, cache 30 s), nunca do body.
- Avisos: `AvisoConsultas.ListarAsync` lê o tipo do banco; no Individual não gera o problema "Sem equipe" do `EventoProximo` nem chama `AdicionarConflitosAsync`. A consulta da escala (`EVENTOXMEMBRO`) segue sendo feita (custo irrelevante), só o texto sai.
- Assistente: no Individual saem as ferramentas `BuscarOrganizadores` e `BuscarMembros`; `ProporEvento` recusa organizador e membros com texto para o modelo ("Organizador não está disponível no plano desta conta..."/"Equipe não está disponível...") e ignora `membrosNaoEncontrados`; `ConsultarDia` devolve só os eventos (sem equipe, livres e conflitos); `BuscarEventos` ignora `membroId` e `incluirEquipe`; `ChatPrompt` ganha a linha "A conta é individual: sem equipe e sem organizador..." e remove as regras de escala, organizador, conflito, "quem está livre" e "quem está escalado". Organizador e Equipe continuam iguais no plano Organizador (parâmetro padrão `false`).
- Endpoints: nenhum novo. Migration: nenhuma.
- Desvios do plano: (1) `BuscarEventos` também omite o nome do organizador na linha de cada evento no Individual (dado antigo guardado, D9), coerente com "sem organizador"; (2) a recusa de organizador/membros no `ProporEvento` é por texto ao modelo (rascunho não é montado até ele reenviar sem eles).
- Verificação: `dotnet build` da solução sem erros e sem avisos.

### Back-end, Etapa 3 (planos no Admin, vitrine e Seed)
- Arquivos alterados: `AgendaFotografo.Domain/Constants/PlanosPadrao.cs` (`ModulosBaseIndividual` e `TextoBaseVitrineIndividual`, textos exatos do plano), `AgendaFotografo.WebApi/Validators/Plano/PlanoValidator.cs` (Individual, inclusive o Gratuito, com módulo `SoOrganizador` = 400 "<Módulo> é só do plano Organizador."), `Controllers/PlanoController.cs` (`Atualizar`: `CoordenadorCompletoId` com tipo diferente de Organizador = 400 "O plano do autocadastro é sempre do tipo Organizador."; `Listar.QtdModulos` conta só módulos válidos para o tipo), `Models/Planos/ModulosCatalogoResponse.cs` e `Services/Planos/ModulosCatalogo.cs` (`ModuloCatalogoItem.SoOrganizador`, `SempreLiberadosIndividual`), `Services/Planos/VitrineConsulta.cs` (Individual usa `TextoBaseVitrineIndividual` e descarta `SoOrganizador` do cartão), `Seed.cs` ("Fotógrafo pago" nasce sem módulos, só em banco novo).
- CLAUDE.md: raiz (parágrafo "Planos e módulos", textos dos sempre liberados e item 30 na lista de módulos) e WebApi (catálogo, mapa endpoint -> módulo com `[SomenteOrganizador]`, `ModulosAcesso`, `PlanoController`, planos padrão, `Auth/Modulos` e login com `PlanoTipo`, Checklist padrão). O `CLAUDE.md` do WebSPA fica para a etapa 4 em diante.
- Endpoints: nenhum novo. Contrato final: `GET api/Plano/Modulos` -> `{ Liberaveis: [{ Modulo, Nome, Descricao, SoOrganizador }], SempreLiberados: string[], SempreLiberadosIndividual: string[] }`. 400 texto novos no `Plano/Criar|Atualizar`: "<Módulo> é só do plano Organizador." (uma linha por módulo, juntas por quebra de linha) e "O plano do autocadastro é sempre do tipo Organizador.".
- Migration: nenhuma
- Desvios do plano: (1) a regra de módulo `SoOrganizador` no Individual está no `PlanoValidator` (vale para `Criar` e `Atualizar`) e não no controller; (2) o `Plano/Obter` continua devolvendo as linhas antigas de módulos `SoOrganizador` de um plano Individual (sem efeito no acesso; o SPA as ignora na etapa 6) e o Gratuito com tipo diferente de Individual continua com a mensagem do plano 27 (a do tipo vem antes da dos módulos só se o validator passar); (3) a tradução de `QtdModulos` (`Contains` em array local) não foi executada contra o banco, só compilada.
- Verificação: `dotnet build` da solução sem erros e sem avisos.

### Front-end, Etapa 4 (estado, menu, rotas, Checklist padrão e 403)
- Arquivos alterados (todos em `AgendaFotografo.WebSPA/src/app/`): `models/AuthModel.ts`, `models/entities/Usuario.ts`, `models/DTOs/responses/ModulosUsuario.ts` (`PlanoTipo`), `core/auth/auth.service.ts` (`registrarSessao` guarda `PlanoTipo` e o passa ao `PlanoModuloService`), `core/services/plano-modulo.service.ts` (signal `planoTipo`, `Individual()`, `Definir` com o tipo, `alterado$` também na mudança de tipo, `RotaAtualSoOrganizador`, `ReagirAoBloqueio` sai de rota `somenteOrganizador`, tipo em `localStorage['usuario']`), `models/enums/ModuloPlano.ts` (`ehBloqueioDeModulo` reconhece o plural "não estão disponíveis no seu plano."; `AuthorizationErrorHandlerService` não precisou mudar), `core/navigation/menu.data.ts` ("Checklist padrão" saiu de Cadastros; grupo com `meta: { somenteOrganizador: true }`), `core/navigation/navigation.service.ts` (filtra `somenteOrganizador` no Individual), `core/auth/guards/modulo.guard.ts` (lê `data.somenteOrganizador` e manda para `/assinante/nao-disponivel`), `app.routes.ts` (`equipe`, `organizadores`, `tipos-evento` e `grupos` com o flag e o guard; `checklist-padrao` sem guarda), `modules/assinante/pendencias/pendencia-index/pendencia-index.component.html` (botão "Checklist padrão" no cabeçalho, todos os planos), `modules/assinante/checklist-padrao/checklist-index/checklist-index.component.html` ("Voltar para Pendências"), e o `CLAUDE.md` do WebSPA (seção "Plano 30" e as duas linhas do menu/Checklist).
- Rotas e menu: sem rota nova; Cadastros some do menu no Individual; Checklist padrão só pelo botão em Pendências.
- Permissões: nenhuma por ação (só o tipo do plano, decidido pela API; o SPA é conforto de tela).
- Enum `TipoPlano` já existia (plano 27).
- Desvios do plano: nenhum. Observação: o destino de bloqueio por `somenteOrganizador` não leva `?modulo=` (inclusive em Grupos, que também tem `data.modulo`), então mostra o texto genérico "Este recurso não está disponível no seu plano.".
- Verificação: `npm run build` sem erros.

### Front-end, Etapa 5 (telas base no Individual)
- Arquivos alterados (em `AgendaFotografo.WebSPA/src/app/`):
  - Ficha: `resolvers/evento.resolver.ts` (espera `GarantirCarregado()`; sem `Evento/Membros` e `Organizador/Opcoes` no Individual), `modules/assinante/eventos/evento-details/evento-details.component.ts|html` (sem `sec-equipe` na página e na navegação, sem campo Organizador e "Novo organizador", sem responsável nas pendências da ficha, `EVE_ORGANIZADOR_ID` carregado devolvido sem mexer e nulo no novo, sem releitura da escala, textos sem equipe).
  - Agenda: `resolvers/agenda.resolver.ts`, `modules/assinante/agenda/agenda.component.ts|html` (sem `Membro/Opcoes`, filtro Membro, `?membroId=` ignorado, sem linha/coluna de equipe; o aviso dos filtros diz "status e tipo").
  - Pendências: `resolvers/pendencia.resolver.ts`, `pendencias/pendencia-index/*`, `pendencia-linha`, `pendencia-quadro` (`.ts|html`) e `pendencia-form` (`.ts|html`): sem `Membro/Opcoes`, filtro, coluna, texto e campo Responsável; `?membroId=` ignorado; `EVP_MEMBRO_ID` carregado volta como está.
  - Início: `modules/assinante/inicio/inicio-assinante.component.ts|html` (sem cartão "Sem equipe", bloco Equipe e chip; grades de 3 cartões e de 2 blocos; título "Cidades" sem alternância).
  - Assistente: `services/chat.service.ts` (`Opcoes` sem `Organizador/Opcoes`), `layout/common/assistente/assistente-rascunho/*` (sem campo Organizador; Organizador e Membros descartados do rascunho; confirmar sem `AdicionarMembro`; "Abrir no formulário" sem membros).
  - `CLAUDE.md` do WebSPA (item "Etapa 5" na seção "Plano 30").
- Rotas e menu: sem mudança. "Convidar fotógrafo" existe só em `membro-index` (Equipe, rota `somenteOrganizador`): não aparece em outro lugar para o Individual.
- Permissões: nenhuma por ação (tipo do plano decidido pela API; o SPA só esconde).
- Desvios do plano: nenhum. Observações: (1) o Início do Individual continua chamando `Dashboard/Resumo` (sem mudança de contrato); os dados de equipe do resumo só não são mostrados. (2) A Visão da semana e o diálogo de escala não receberam tratamento porque ficam atrás de `ModuloGuard`/módulo Visão da semana e da seção Equipe (nunca abertos no Individual).
- Verificação: `npm run build` sem erros nem avisos.

### Front-end, Etapa 6 (Admin Planos e oferta do Gratuito)
- Arquivos alterados (em `AgendaFotografo.WebSPA/src/app/`): `models/DTOs/responses/ModulosCatalogo.ts` (`SoOrganizador`, `SempreLiberadosIndividual`), `modules/admin/planos/modulos-plano/modulos-plano.component.ts|html` (`[tipo]`; Individual e Gratuito em `modoVitrine` sem os `SoOrganizador`; contagem e "Marcar todos" só dos visíveis), `modules/admin/planos/plano-details/plano-details.component.ts|html` (tipo atual, desmarca ao virar Individual, ignora e nunca reenvia linhas antigas `SoOrganizador`, "Sempre liberados" do tipo, tipo travado em Organizador no plano do autocadastro com dica, aviso fixo ao trocar o tipo com assinantes), `modules/admin/planos/plano-index/plano-index.component.ts|html` (coluna Módulos "N de M" por tipo), `modules/fotografo/upgrade-plano-dialog/upgrade-plano-dialog.component.html` (texto do plano) e os `CLAUDE.md` do WebSPA e da raiz (linha do item 30).
- Rotas e menu: sem mudança. Permissões: só Admin (como já era).
- Desvios do plano: nenhum. Observação: o aviso de troca de tipo aparece em qualquer troca (Individual para Organizador ou o inverso), com o texto fixo do plano.
- Verificação: `npm run build` sem erros nem avisos.

## 3. Revisão (revisor)

### Rodada 1 (17/12/2026)

- Veredito: Aprovado, sem ajustes
- Build: dotnet build OK (0 avisos, 0 erros); npm run build OK (AgendaFotografo.WebSPA)

**Pontos fortes**
- Ponto único de decisão mantido: o tipo entra na mesma carga do `PlanoModulosCache` (`PlanoModulosInfo.Tipo`, `PLA_TIPO = 0` vale Organizador) e o `ModulosAcesso.DoPlanoAsync` (`Services/Planos/ModulosAcesso.cs:137`) tira `SoOrganizador` do Individual. Por isso a regra vale de uma vez para `ObterAsync`, `ObterParaUsuarioAsync`, `LiberadoAsync`, `LiberadoParaAssinanteAsync` (avisos de candidatura, link público) e `ObterCadeadosAsync` (cadeados do Gratuito). `AssinantesComModulo` (`:78`) faz o mesmo em SQL para as vagas. Tenant e plano continuam vindo só do banco.
- `[SomenteOrganizador]` é conferido no mesmo `ModuloPlanoFilter`, antes do módulo (`Attributes/ModuloPlanoFilter.cs:30`). Assim `GrupoController` responde "Grupos não estão disponíveis..." e não o texto de Candidaturas. O log traz só `AssinanteId` e o nome da action. As marcações batem com o plano: `Membro` e `Organizador` na classe (inclusive `Opcoes`), `TipoEvento` em 6 actions com `Opcoes` livre, e 5 actions de escala no `EventoController`.
- Escritas protegidas na API (D3): `GarantirTipoEOrganizadorAsync` (`Controllers/EventoController.cs:889-892`) e `GarantirResponsavelAsync` (`:1538-1540`) só aceitam o valor gravado. O tipo vem do `ModulosAcesso` (memorizado na requisição), nunca do body.
- Invalidação certa: `Plano/Atualizar` já invalida `PlanoModulosCache` e `VitrineCache` em toda gravação, então mudar só o tipo vale em até 30 s. `UpgradePlano/Trocar` e `AlterarPlano` não precisaram de nada novo. A conta Gratuito que vira Individual ganha os 7 tipos padrão (`AssinantePlanoTroca`), então o tipo de evento obrigatório continua possível sem `TipoEvento/Criar`.
- SPA coerente com o contrato (`PlanoTipo` numérico e nomes C# exatos). `Individual()` só é verdadeiro com tipo 1 e, sem tipo conhecido, a conta é tratada como Organizador (sessões antigas não perdem nada). Os resolvers esperam `GarantirCarregado()` antes de decidir. Ficha, Agenda, Pendências (lista, quadro, linha, formulário), Início e Assistente não chamam `Membro/*`, `Organizador/*` nem `Evento/Membros` no Individual e devolvem `EVE_ORGANIZADOR_ID`/`EVP_MEMBRO_ID` gravados sem mexer. Nenhuma `colspan` quebrada nas tabelas.
- Admin: `modulos-plano` esconde `SoOrganizador` no Individual e no Gratuito, e "N de M" e "Marcar todos" contam só os visíveis. `plano-details` ignora as linhas antigas e nunca as reenvia, desmarca ao virar Individual e trava o tipo no plano do autocadastro. A API também recusa (`PlanoValidator.cs:34`, `PlanoController.cs:300`). O aviso de troca de tipo só aparece com `QtdAssinantes > 0`, valor que o `Plano/Obter` devolve.
- Vitrine e modal de upgrade usam o mesmo `VitrineConsulta`, então o "Fotógrafo pago" com a linha antiga de Visão da semana não promete o módulo no modal.

**Critérios de pronto**
1. Cumprido: builds limpos; nenhum arquivo de migration novo.
2. Cumprido no código: textos 403 por recurso conferidos nos atributos. `TipoEvento/Opcoes`, `PendenciaModelo/*`, pendências, `EscalaCoordenador/*` e `Vaga/*` ficaram sem marcação. Para Organizador nada muda (o filtro só age com `Tipo == Individual`).
3. Cumprido no código (`EventoController.cs:889-892`, `:1538-1540`).
4. Cumprido (`ModulosAcesso.cs:137`, `:78`).
5. Cumprido: `AvisoConsultas` (sem "Sem equipe" e sem `AdicionarConflitosAsync`); `ChatFerramentas`/`ChatPrompt` com `individual`.
6. Cumprido: `PlanoValidator.cs:34`, `PlanoController.cs:300`, `VitrineConsulta` com `TextoBaseVitrineIndividual`, `Seed.cs` "Fotógrafo pago" com `[]`.
7. Cumprido no código: menu (`meta.somenteOrganizador`), rotas com `ModuloGuard`, ficha sem `sec-equipe`/Organizador, Candidaturas negada pelo módulo; telas sem equipe/responsável.
8. Cumprido: item saiu de `menu.data.ts`; botão em `pendencia-index.component.html` (com `RouterModule` importado) e "Voltar para Pendências" no Checklist.
9. Cumprido no código (ver Pontos fortes).
10. Cumprido: nada é apagado; voltar para Organizador reabre tudo na requisição seguinte (API) e no F5 (SPA).
11. Cumprido: nenhum log novo com documento, e-mail, nome ou telefone.
12. Cumprido, com o detalhe do item Menor 1.

**Crítico**
- Nenhum

**Importante**
- Nenhum

**Menor**
1. `AgendaFotografo.WebSPA/CLAUDE.md:513`: a frase "As Etapas 5 e 6 (...) ainda não estão aqui." ficou desatualizada, porque as duas etapas estão logo abaixo. Na `:69`, o trecho "Pendências e Cadastros > Checklist padrão são base" ainda descreve o menu antigo (a mesma linha corrige mais adiante). Quem lê o guia se confunde. Correção: apagar a frase da `:513` e trocar "Cadastros > Checklist padrão" por "Checklist padrão (botão em Pendências)".
2. `AgendaFotografo.WebSPA/src/app/services/utils/authorization-error-handler.service.ts:21`: risco já aceito no plano. Se a sessão ainda acha que a conta é Organizador (o Admin acabou de trocar o tipo), abrir a ficha de um evento faz o resolver chamar `Evento/Membros`. O 403 "Escala não está disponível..." leva a pessoa para "não disponível" em vez de abrir a ficha sem a escala. O interceptor recarrega o tipo e o próximo clique funciona. Só registro: se incomodar nos testes, o resolver da ficha pode tratar esse 403 como lista vazia.
3. `AgendaFotografo.WebApi/Services/Chat/ChatPrompt.cs:23`: no Individual o prompt ainda abre com "sistema de agenda para coordenadores de equipes de fotógrafos". A linha 30 corrige ("A conta é individual..."), mas a abertura pode puxar o modelo para falar de equipe. Correção opcional: na abertura, trocar por "fotógrafos de eventos esportivos" quando `individual`.

**Não verificado**
- Tradução para SQL do `QtdModulos` em `PlanoController.cs:112-115` (`soOrganizador.Contains(m.PLM_MODULO)` com array local de enum, dentro da subconsulta da projeção). Pelo código e pelos precedentes (`Seed.cs:93`, `AtividadeConsultas.cs:320`), o Pomelo 9 deve gerar `IN (2, 8)`, mas não rodou contra o banco. Como confirmar: abrir a lista de Planos no Admin com a API em Development e conferir a coluna Módulos do "Fotógrafo pago" (com a linha antiga de Visão da semana deve mostrar uma a menos). Se der erro de tradução, trocar por `m.PLM_MODULO != ModuloPlano.VisaoSemana && m.PLM_MODULO != ModuloPlano.Candidaturas`.
- Comportamento em execução (403/400 reais, menu, rotas, ficha, Admin, Assistente com o modelo real): depende das migrations `Planos`, `Candidaturas` e `PlanoTipo` aplicadas no banco de teste. Fica para o `fartec:testador`, pelo roteiro da seção "Verificação".
- Respostas do Assistente no Individual (se o modelo respeita o prompt e reenvia o rascunho sem organizador/membros): só dá para ver com a IA ligada.

## 4. Testes (testador)

Não executado: dispensado pelo colaborador.
