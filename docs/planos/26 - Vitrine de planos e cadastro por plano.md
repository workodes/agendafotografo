# 26 - Vitrine de planos e cadastro por plano

- Data: 04/12/2026
- Commit de partida: e2cd629
- Status: Concluído (revisão rodada 1 aprovada sem ajustes, 5 Menores; testes no navegador dispensados pelo colaborador)
- **Nota (04/12/2026):** no plano 27 (`27 - Tipo de plano e upgrade do Gratuito.md`) os módulos marcados no plano Gratuito deixaram de ser ignorados: viram item com cadeado no menu da conta Gratuito (e abrem o modal de venda dos planos Individuais), sem liberar o uso do módulo.

## 1. Plano (engenheiro)

### Objetivo
A landing passa a mostrar os planos que o Admin configurou: só os ativos e marcados "Mostrar na landing", na ordem de `PLA_ORDEM`. O botão de cada cartão leva ao `/sign-up?plano=<Id>`. No cadastro, o plano escolhido aparece no topo, com um lápis que abre um modal para trocar, e a conta nasce nesse plano. O Gratuito passa a ser um plano fixo do seed; por dentro continua `ASS_TIPO = 2`, role `Fotografo`. A escolha "Coordeno uma equipe" / "Sou fotógrafo" sai da tela. Não há cobrança nesta entrega. Não há migration: os campos da vitrine existem desde o plano 24.

### Decisões do colaborador (04/12/2026)
| # | Assunto | Decisão |
|---|---|---|
| D1 | Entrega | Vitrine na landing, Gratuito como plano fixo e cadastro com o plano escolhido. Cobrança fica fora |
| D2 | Planos | Gratuito, Fotógrafo pago e Organizador completo (o "Coordenador completo" do seed, renomeado) |
| D3 | Gratuito por dentro | Continua `ASS_TIPO = 2`, role `Fotografo`, sem teste e com CPF/CNPJ obrigatório |
| D4 | `/sign-up` | Sem plano na URL, abre no Organizador completo; o lápis abre o modal; a escolha de perfil sai e o tipo vem do plano |
| D5 | Planos aceitos | Modal e cadastro só com os planos da vitrine; a API recusa plano fora dela, conferindo no banco |
| D6 | Teste grátis | Plano pago (valor > 0) ganha `Teste:DiasGratis`; o Gratuito continua sem teste |
| D7 | Contas Gratuito | Ficam ligadas ao plano: `ASS_PLANO_ID = GratuitoId`, e o seed liga as que já existem. Invariante: `ASS_TIPO = 2` se e somente se `ASS_PLANO_ID = GratuitoId` |
| D8 | Valores no seed | Os 3 planos nascem com **R$ 0,00** e o Admin ajusta pela tela **antes de publicar** (até lá, o Organizador completo fica sem teste e aparece como "Grátis") |
| D9 | Cartão | Uma linha fixa da base, mais os módulos incluídos (`PLM_TEXTO_LANDING` ou o nome do módulo). No Gratuito, uma lista fixa no código |
| D10 | Plano de valor 0 que não é o Gratuito | Sem teste (`ASS_TESTE_ATE` nulo) e "Grátis" na vitrine |
| D11 | Plano do autocadastro | Sempre na vitrine: "Mostrar na landing" fica travado, como o "Ativo" |
| D12 | URL | `?plano=<Id>` (Guid), sem slug |
| D13 | Gratuito fora da vitrine | O Admin pode tirar, com um aviso na ficha |
| D14 | Desenvolvimento | `proxy.conf.json` no `npm start` para ver a vitrine em localhost |
| D15 | Renomeação | Só nas constantes do seed; plano que já existe é renomeado pelo Admin na tela |
| D16 | Vitrine fora do ar no `/sign-up` | Bloqueia o cadastro, com "Tentar de novo" |
| D17 | Contrato | `ASS_TIPO` sai do cadastro (se vier, é ignorado) |

### Desenho
- **Gratuito**: `PlanosPadrao.GratuitoId` (Guid fixo novo), "Gratuito", R$ 0, Mensal, ativo, `PLA_ORDEM = 1`, na vitrine e sem módulos. Não é excluído nem inativado; valor sempre 0; os módulos são ignorados, porque o Gratuito não passa pelo `ModuloPlanoFilter`. Pode ser renomeado e ter descrição, ordem e destaque. Não mudam `ModulosAcesso`, `SessaoUsuarioCache`, `Auth/Modulos`, `LoginResponse`, `ModuloPlanoFilter`, `EscalaFotografoConsultas` nem `FotografoEscopo`, que decidem pela role ou pelo `ASS_TIPO`.
- **Nomes**: muda só o texto mostrado. `CoordenadorCompletoNome` = "Organizador completo" (ordem 3, destaque); `FotografoNome` = "Fotógrafo pago" (ordem 2, só `VisaoSemana`, já criado pelo seed). Os nomes C# ficam como estão.
- **Teste**: só quando `PLA_VALOR > 0` e o plano não é o Gratuito. Sem teste não sai o e-mail de boas-vindas (regra do plano 18, que não muda).
- **Itens do cartão**: a API monta `Itens`. Nos planos pagos, `PlanosPadrao.TextoBaseVitrine` e depois os módulos na ordem do enum. No Gratuito, `PlanosPadrao.ItensVitrineGratuito`.

### Referência no projeto
- Back-end:
  - `WebApi/Controllers/PlanoController.cs`: as guardas do plano do autocadastro em `Excluir`, `AlterarSituacaoAsync` e `PadraoAutocadastro` servem de molde.
  - `Controllers/AuthController.cs`: `ConfiguracaoLogin`, `Cadastrar`, `CadastrarGoogle` e `CriarAutocadastroAsync`.
  - `Controllers/AssinanteController.cs`: `Criar`, `AlterarPlano` (l. ~409-500), `ObterPlanoParaAtribuirAsync` e `ParaModel`.
  - `Services/Assinantes/AssinanteCadastro.cs` e `TesteGratis.cs`.
  - `Services/Planos/PlanoModulosCache.cs` (molde do cache) e `ModulosCatalogo.cs`.
  - `Seed.cs` (`GarantirPlanosPadraoAsync`), `Program.cs` (rate limit), `Validators/Auth/CadastroValidator.cs`, `Models/Auth/CadastroModel.cs` e `CadastroGoogleModel.cs`, `Domain/Constants/PlanosPadrao.cs`.
- SPA:
  - `src/landing/index.html` e `nginx.conf` (não muda).
  - `modules/auth/sign-in/`: `escolha-perfil/`, `fraseGratis`, `dicaCpfFotografo`, `aoReceberCredencial` e `concluirGoogle`.
  - `modules/admin/planos/` e `modules/admin/assinantes/alterar-plano-dialog/`.
  - `services/plano.service.ts`.

### Back-end (`fartec:backend`; cada etapa termina com `dotnet build` sem erros)

**Etapa 1: Gratuito como plano, seed e Admin**
- `PlanosPadrao`: `GratuitoId`, `GratuitoNome`, os nomes novos, `TextoBaseVitrine` e `ItensVitrineGratuito` (textos abaixo).
- `Seed.GarantirPlanosPadraoAsync` (idempotente, um `SaveChanges`, log só de quantidades):
  1. cria pelo Id, só se faltar: Gratuito (1), Fotógrafo pago (2, `VisaoSemana`) e Organizador completo (3, todos os módulos, destaque), todos com R$ 0 e na vitrine;
  2. coordenador sem plano recebe `CoordenadorCompletoId` (como já é hoje);
  3. **novo**: conta com `ASS_TIPO = 2` e plano diferente de `GratuitoId` recebe `GratuitoId`;
  4. **novo**: plano do autocadastro com `PLA_MOSTRAR_LANDING = false` passa para `true`.
- `AssinanteCadastro.CriarAsync`: o plano é obrigatório também no Gratuito (`GratuitoId`).
- `AssinanteController`:
  - `Criar` com o `GratuitoId`: 400 "A conta Gratuito é criada só pelo cadastro do site.".
  - `AlterarPlano` passa a receber `{ Id, ASS_PLANO_ID }` (o `Gratuito` sai). Escolher o `GratuitoId` segue o fluxo Gratuito de hoje (exige o documento, grava `ASS_TIPO = 2`, `ASS_PLANO_ID = GratuitoId` e `ASS_TESTE_ATE = null`, e passa a role para `Fotografo`). Plano vazio: 400 "Escolha o plano.". Transação, invalidação da sessão e log ficam como estão; o log passa a registrar o `PlanoId`.
  - `Listar`/`Obter`: `PlanoNome` preenchido também no Gratuito.
- `PlanoController`:
  - mensagens novas (400): "Este é o plano Gratuito e não pode ser excluído." (`Excluir`), "Este é o plano Gratuito e não pode ser inativado." (`Inativar`), "O plano Gratuito não tem valor." (`Atualizar` com valor > 0) e "O plano do autocadastro sempre aparece na vitrine." (vitrine desligada no plano do autocadastro);
  - no Gratuito, os `Modulos` do `Atualizar` são ignorados (grava vazio);
  - `PlanoListItem` e `PlanoModel` ganham `PlanoGratuito`;
  - `Opcoes` devolve `{ Id, Nome, Gratuito }` e ganha `incluirGratuito` (padrão `true`).

**Etapa 2: vitrine anônima e cadastro com plano**
- `GET api/Plano/Vitrine`:
  - `[AllowAnonymous]` na action e `[EnableRateLimiting("Vitrine")]`;
  - devolve só os planos ativos e com "Mostrar na landing", ordenados por `PLA_ORDEM`, `PLA_NOME` e `Id`;
  - lista branca: `{ Id, PLA_NOME, PLA_DESCRICAO, PLA_VALOR, PLA_RECORRENCIA, PLA_DESTAQUE, Gratuito, Padrao, DiasGratis, Itens }`;
  - `Cache-Control: public, max-age=60` e sem log por chamada.
- `Services/Planos/VitrineCache`: singleton sobre `IMemoryCache`, 60 s. É invalidado depois do commit de `Plano/Criar`, `Atualizar`, `Inativar`, `Ativar` e `Excluir`. Os itens são montados no `Services/Planos/VitrineConsulta`.
- `Program.cs`: política `Vitrine` com 60 requisições por minuto por IP, janela fixa, `QueueLimit = 0` e 429 em texto.
- Cadastro:
  - `CadastroModel`/`CadastroGoogleModel` ganham `PlanoId` (Guid?) e perdem `ASS_TIPO`; sai a regra "Perfil inválido.".
  - `CriarAutocadastroAsync` lê o banco, nunca o cache. Sem plano informado, usa o do autocadastro. Plano informado tem de existir, estar ativo e estar na vitrine; senão, 400 "Este plano não está disponível. Escolha outro plano.".
  - `GratuitoId` = Fotografo; qualquer outro plano = Coordenador. Teste só se valor > 0 e não for o Gratuito.
  - O log ganha `PlanoId` (nunca e-mail nem documento).

### Front-end (`fartec:frontend`; cada etapa termina com `npm run build` sem erros)

**Etapa 3: Admin**
- Models e `PlanoService`: `PlanoGratuito`, `AssinantePlanoModel { Id, ASS_PLANO_ID }`, `PlanoOpcao { Id, Nome, Gratuito }`, `Opcoes(..., incluirGratuito)`.
- `plano-details`:
  - no Gratuito: nota no lugar dos módulos, valor travado em 0, sem Inativar e Excluir; ao desmarcar "Mostrar na landing", o aviso "Sem o Gratuito na vitrine, ninguém consegue criar conta de fotógrafo.";
  - no plano do autocadastro: "Mostrar na landing" travado;
  - a seção passa a se chamar "Vitrine na landing".
- `plano-index`: selo "Gratuito"; Inativar e Excluir somem na linha do Gratuito.
- `alterar-plano-dialog`: sai o toggle "Gratuito". O select traz o Gratuito, e os avisos dependem do plano escolhido. Sem CPF/CNPJ, escolher o Gratuito não salva.
- `assinante-details` (Novo): `incluirGratuito = false`.

**Etapa 4: `/sign-up` com o plano**
- `PlanoService.Vitrine()`, com uma carga por página.
- `app-plano-escolhido` no topo da aba Cadastro e da etapa "Complete seu cadastro": nome, valor/mês ou /ano (ou "Grátis"), "N dias grátis" e o lápis ("Trocar plano"). Enquanto carrega, esqueleto. Se falhar, a mensagem com "Tentar de novo", e "Criar conta" e o Google ficam bloqueados.
- `planos-dialog`: MatDialog com os cartões em `radiogroup` acessível. "Escolher" atualiza a URL (`replaceUrl`, `merge`).
- `?plano=` válido vale. Sem plano, ou com um que não está na vitrine, vale o `Padrao`; no segundo caso, com a nota.
- Sai o `escolha-perfil/`, com `tipoCadastro` e `tipoGoogle`. Os textos passam a vir do plano: `fraseGratis` e a dica de CPF (só no Gratuito).
- `Cadastrar`/`CadastrarGoogle` enviam `PlanoId`. No Google, o plano fica no estado e na URL.
- O 400 de plano indisponível recarrega a vitrine e abre o modal.

**Etapa 5: landing**
- `src/landing/index.html`:
  - seção `#planos` entre "Como começar" e "Dúvidas", e o link "Planos" no menu, os dois escondidos até a vitrine trazer algum plano;
  - um terceiro script inline faz `fetch('/api/Plano/Vitrine')` com timeout de 8 s e monta os cartões só com `createElement`/`textContent`. O link é `/sign-up?plano=` + `encodeURIComponent(Id)`. Se der erro, a seção continua escondida.
- Visual chamativo, com a paleta e as fontes da página: 1 coluna no celular e 3 no desktop; o destaque tem borda #F97316, fica mais alto e leva o selo "Recomendado"; preço grande em Baloo 2; selo "N dias grátis"; checks em SVG; botão primário. Nenhuma requisição externa.
- FAQ "Como funciona o teste grátis?" atualizada na seção Dúvidas e no JSON-LD, palavra por palavra.
- `proxy.conf.json` (`/api` para `http://localhost:5289`) e `proxyConfig` no `angular.json`.

### Textos propostos (ajustáveis na aprovação)
- Título da seção: "Escolha como usar o quemclica". Selo do destaque: "Recomendado". Botões: "Começar com <Nome>" nos pagos e "Criar conta grátis" no Gratuito.
- Linha da base: "Agenda, escala, pendências e cadastros da equipe".
- Itens do Gratuito: "Agenda com os eventos em que você for escalado", "Ficha do evento com local, rota, flyer e contato do organizador" e "Grátis, sem prazo e sem cartão".
- FAQ: "Os planos pagos começam com 15 dias grátis, sem cartão. A conta Gratuito não tem teste porque é grátis sempre."
- Frases do cadastro: Gratuito = "Conta de fotógrafo grátis, sem cartão."; pago = "N dias grátis, sem cartão."; valor 0 = "Grátis, sem cartão.". Nota do `?plano=` inválido: "Esse plano não está disponível; mostramos o Organizador completo.".

### Contrato back <-> front
- `GET api/Plano/Vitrine` (anônimo, política `Vitrine`, `public, max-age=60`) devolve `[{ Id, PLA_NOME, PLA_DESCRICAO, PLA_VALOR, PLA_RECORRENCIA (1 Mensal, 2 Anual), PLA_DESTAQUE, Gratuito, Padrao, DiasGratis (number|null), Itens: string[] }]`.
- `POST api/Auth/Cadastrar`: `{ ASS_NOME, ASS_EMAIL, ASS_TELEFONE, ASS_CPF_CNPJ, Senha, PlanoId }`. `POST api/Auth/CadastrarGoogle`: `{ IdToken, ASS_NOME, ASS_TELEFONE, ASS_CPF_CNPJ, PlanoId }`. 400 novo: "Este plano não está disponível. Escolha outro plano.".
- `PUT api/Assinante/AlterarPlano`: `{ Id, ASS_PLANO_ID }`.
- `PlanoListItem`/`PlanoModel` ganham `PlanoGratuito`. `Opcoes?somenteAtivos&incluirId&incluirGratuito` devolve `[{ Id, Nome, Gratuito }]`.
- `TipoAssinante` e `ModuloPlano` não mudam.

### Critérios de pronto
- Nenhuma migration nova; `dotnet build` e `npm run build` sem erros.
- A vitrine é anônima, tem rate limit e lista branca, e o cache é invalidado pelas 5 escritas.
- O cadastro valida o plano no banco. O tipo e o teste vêm do plano, e o Gratuito fica com `ASS_PLANO_ID = GratuitoId`, sem teste.
- O seed cria os 3 planos só se faltarem e liga as contas Gratuito ao plano.
- O Gratuito não é excluído nem inativado e tem sempre valor 0.
- A landing usa só `textContent` com dado da API e esconde a seção se a vitrine falhar.
- `ModulosAcesso`, `ModuloPlanoFilter` e a escala ficam sem alteração.
- No navegador: os 3 cartões na ordem certa; o `/sign-up` com plano, sem plano e com plano inválido; Gratuito vai para `/fotografo/agenda`, e plano pago vai para `/assinante/*` com teste quando o valor é maior que 0; o cadastro pelo Google sai no plano certo; as regras do Gratuito valem no Admin.

### Riscos
1. **Valores em R$ 0 (D8)**: enquanto o Admin não ajustar os valores, o Organizador completo e o Fotógrafo pago aparecem como "Grátis" e nascem sem teste. Ajustar antes de publicar.
2. Se os planos do plano 24 já estiverem no banco, o seed não renomeia nem reordena; o Admin ajusta pela tela.
3. Uma aba aberta com o bundle antigo cria a conta no Organizador completo (risco baixo: o `index.html` sai `no-cache`).
4. O rate limit e o cache ficam em memória, o que exige uma só instância da API.
5. "Organizador completo" convive com o cadastro "Organizadores".

### Fora do escopo
Cobrança, gateway, checkout, bloqueio por vencimento, `offers` no JSON-LD, slug, itens editáveis para a base e o Gratuito, comparação com os módulos não incluídos, boas-vindas para conta sem teste e o e-mail diário (módulo 25).

### Documentação
- `CLAUDE.md` da raiz (modelo de acesso, perfis, planos, endpoints anônimos, item 26).
- `CLAUDE.md` da WebApi, do Infra.Data (`ASS_PLANO_ID`) e do WebSPA (autocadastro, landing com o 3º script e o proxy, Admin de planos).
- `docs/deploy.md`: nota de que Nginx e compose não mudam.
- Plano 24: nota datada.

### Divisão em etapas
Back 1 (Gratuito, seed, Admin) → Back 2 (vitrine, cadastro) → Front 3 (Admin) → Front 4 (`/sign-up`) → Front 5 (landing) → documentação. Revisão em duas partes: A = etapas 1 e 3; B = etapas 2, 4 e 5.

## 2. Execução (pedreiros)

### Back-end, etapa 1 (Gratuito como plano, seed e Admin)
- Arquivos criados/alterados:
  - `AgendaFotografo.Domain/Constants/PlanosPadrao.cs`: `GratuitoId` (`5119c45f-c863-4c58-96ca-f9036ebcf927`), `GratuitoNome = "Gratuito"`, `CoordenadorCompletoNome = "Organizador completo"`, `FotografoNome = "Fotógrafo pago"`, `TextoBaseVitrine` e `ItensVitrineGratuito` (textos da seção "Textos propostos").
  - `AgendaFotografo.Domain/Entities/Assinante.cs`: só o comentário de `ASS_PLANO_ID` (invariante do plano 26; sem mudança de modelo).
  - `AgendaFotografo.WebApi/Seed.cs`: `GarantirPlanosPadraoAsync` cria pelo Id, só se faltar, Gratuito (ordem 1, sem módulos), Fotógrafo pago (ordem 2, `VisaoSemana`) e Organizador completo (ordem 3, todos os módulos, destaque), todos R$ 0, Mensal, ativos e na vitrine; continua ligando conta `ASS_TIPO = 1` sem plano ao `CoordenadorCompletoId`; liga conta `ASS_TIPO = 2` com plano nulo ou diferente ao `GratuitoId`; põe `PLA_MOSTRAR_LANDING = true` no plano do autocadastro se estiver falso. Um `SaveChanges`, log só com quantidades.
  - `AgendaFotografo.WebApi/Services/Assinantes/AssinanteCadastro.cs`: `CriarAsync` exige o plano em toda conta e confere a invariante (Fotógrafo se e somente se `GratuitoId`; falha = `InvalidOperationException`, erro interno, nunca vem do usuário); grava `ASS_PLANO_ID = dados.PlanoId` também no Gratuito.
  - `AgendaFotografo.WebApi/Controllers/AuthController.cs` (`CriarAutocadastroAsync`): "Sou fotógrafo" passa a gravar `PlanosPadrao.GratuitoId` (a troca para `PlanoId` no cadastro fica para a etapa 2).
  - `AgendaFotografo.WebApi/Controllers/AssinanteController.cs`: `Criar` com o `GratuitoId` = 400 "A conta Gratuito é criada só pelo cadastro do site."; `AlterarPlano` recebe `{ Id, ASS_PLANO_ID }` (vazio = 400 "Escolha o plano."; plano lido por `ObterPlanoParaAtribuirAsync`; `GratuitoId` segue o fluxo Gratuito com documento obrigatório, `ASS_TIPO = 2`, `ASS_PLANO_ID = GratuitoId`, `ASS_TESTE_ATE = null` e role `Fotografo`; outro plano segue o fluxo de antes); log com `AtorId`, `AssinanteId` e `PlanoId`; a resposta traz o `PlanoNome` também no Gratuito. `Listar`/`Obter` já preenchem o `PlanoNome` do Gratuito pelo join, sem mudança de código.
  - `AgendaFotografo.WebApi/Models/Assinantes/AssinantePlanoModel.cs`: sai `Gratuito`. Comentários de `AssinanteModel` e `AssinanteListItem` atualizados.
  - `AgendaFotografo.WebApi/Controllers/PlanoController.cs`: 400 "Este é o plano Gratuito e não pode ser excluído." (`Excluir`), "Este é o plano Gratuito e não pode ser inativado." (`Inativar`), "O plano Gratuito não tem valor." (`Atualizar` com valor > 0) e "O plano do autocadastro sempre aparece na vitrine." (`Atualizar` do plano do autocadastro com `PLA_MOSTRAR_LANDING = false`); no `Atualizar` do Gratuito os `Modulos` do body são descartados antes da validação (grava vazio); `PlanoGratuito` no `Listar` e no `MontarModelAsync`; `Opcoes` devolve `PlanoOpcaoModel { Id, Nome, Gratuito }` e ganha `incluirGratuito` (padrão `true`).
  - `AgendaFotografo.WebApi/Models/Planos/PlanoOpcaoModel.cs` (novo), `PlanoListItem.cs` e `PlanoModel.cs` (`PlanoGratuito`).
- Endpoints alterados: `PUT api/Assinante/AlterarPlano`, `POST api/Assinante/Criar`, `GET api/Plano/Listar`, `GET api/Plano/Obter`, `GET api/Plano/Opcoes`, `PUT api/Plano/Atualizar`, `POST api/Plano/Inativar`, `DELETE api/Plano/Excluir`.
- Migration: nenhuma.
- `dotnet build` da solução: sem erros e sem avisos. Banco não acessado, API não iniciada.
- Desvios do plano:
  - `ModulosAcesso`, `ModuloPlanoFilter`, `SessaoUsuarioCache` e a escala não foram tocados.
  - `CriarAsync` também recusa conta com plano (`ASS_TIPO = 1`) no `GratuitoId` (o outro lado da invariante D7), como erro interno; hoje nenhum fluxo chega a isso.
  - O seed não corrige conta `ASS_TIPO = 1` que esteja no `GratuitoId` (o plano não pede e nenhum fluxo grava isso).
  - Até a etapa 3 do front, o diálogo "Alterar plano" do SPA ainda manda `{ Gratuito: true, ASS_PLANO_ID: null }` e recebe 400 "Escolha o plano." ao passar uma conta para Gratuito; a troca entre planos pagos continua funcionando.
  - Os `CLAUDE.md` não foram atualizados nesta etapa (o plano deixa a documentação para o fim).

### Back-end, etapa 2 (vitrine anônima e cadastro com plano)
- Arquivos criados/alterados:
  - `AgendaFotografo.WebApi/Models/Planos/PlanoVitrineItem.cs` (novo): lista branca `{ Id, PLA_NOME, PLA_DESCRICAO, PLA_VALOR, PLA_RECORRENCIA, PLA_DESTAQUE, Gratuito, Padrao, DiasGratis, Itens }`.
  - `AgendaFotografo.WebApi/Services/Planos/VitrineCache.cs` (novo): singleton sobre `IMemoryCache`, uma chave, 60 s, `ObterAsync(carregar)` e `Invalidar()` (molde do `PlanoModulosCache`).
  - `AgendaFotografo.WebApi/Services/Planos/VitrineConsulta.cs` (novo, scoped): planos ativos e com `PLA_MOSTRAR_LANDING`, ordem `PLA_ORDEM`, `PLA_NOME`, `Id`; duas consultas (planos e módulos), sem log. `Itens`: Gratuito = `ItensVitrineGratuito`; demais = `TextoBaseVitrine` + módulos na ordem do enum com `PLM_TEXTO_LANDING` (aparado) ou `ModulosCatalogo.Nome` (valor reservado, como o 3, é descartado por `ModulosCatalogo.Existe`). `DiasGratis` = `Teste:DiasGratis` quando o plano tem teste, senão `null`.
  - `AgendaFotografo.WebApi/Services/Assinantes/TesteGratis.cs`: `PlanoTemTeste(planoId, valor)` (valor > 0 e não Gratuito), ponto único usado pelo cadastro e pela vitrine.
  - `AgendaFotografo.WebApi/Controllers/PlanoController.cs`: `GET Vitrine` (l. 183) com `[AllowAnonymous]` e `[EnableRateLimiting("Vitrine")]` (a classe continua Admin), `Cache-Control: public, max-age=60` no 200 (`no-store` no 400); `VitrineCache.Invalidar()` depois do commit em `Criar`, `Atualizar`, `Excluir` e `AlterarSituacaoAsync` (`Inativar`/`Ativar`).
  - `AgendaFotografo.WebApi/Program.cs`: política `Vitrine` (60/min por IP, janela fixa, `QueueLimit = 0`, mesmo `OnRejected` 429 texto).
  - `AgendaFotografo.WebApi/Setup.cs`: `AddSingleton<VitrineCache>()` e `AddScoped<VitrineConsulta>()`.
  - `AgendaFotografo.WebApi/Models/Auth/CadastroModel.cs` e `CadastroGoogleModel.cs`: saem `ASS_TIPO`, entra `PlanoId` (`Guid?`); `ASS_TIPO` no JSON é ignorado (propriedade desconhecida).
  - `AgendaFotografo.WebApi/Validators/Auth/CadastroValidator.cs`: saem `PerfilValido`, `ObterTipo`, `Perfil` e a regra "Perfil inválido."; CPF/CNPJ obrigatório e válido sempre.
  - `AgendaFotografo.WebApi/Controllers/AuthController.cs`: `Cadastrar` e `CadastrarGoogle` passam `model.PlanoId`; `CriarAutocadastroAsync` (l. 560) lê o plano no banco, dentro da transação (nunca no cache): nulo/vazio = `CoordenadorCompletoId`; plano inexistente, inativo ou fora da vitrine = 400 "Este plano não está disponível. Escolha outro plano."; `GratuitoId` = Fotografo, demais = Coordenador; `ASS_TESTE_ATE` só com `PlanoTemTeste`, senão nulo. Log com `AssinanteId`, `PlanoId`, `Tipo`, `Via` e `ConfirmacaoPendente`. `LoginGoogle` não mudou.
- Endpoints: `GET api/Plano/Vitrine` (novo, anônimo); `POST api/Auth/Cadastrar` e `POST api/Auth/CadastrarGoogle` (contrato alterado).
- Migration: nenhuma.
- `dotnet build` da solução (também com `--no-incremental`): sem erros e sem avisos. Banco não acessado, API não iniciada.
- Desvios do plano:
  - Sem `PlanoId`, o plano do autocadastro passa pela mesma conferência (existe, ativo, na vitrine). As guardas da etapa 1 garantem isso; se um dia falhar, a resposta é o mesmo 400 de plano indisponível, em vez de criar conta num plano fora da vitrine.
  - E-mail de boas-vindas (plano 18): não mudou. Ele já só sai para Coordenador de autocadastro com prazo de teste (`EmailsConta.EnfileirarBoasVindasAsync`); por isso conta em plano de valor 0 (hoje os 3 planos do seed, D8) e o Gratuito não recebem boas-vindas.
  - Cache por instância (como o rate limit): exige uma só instância da API (risco 4 do plano). Nginx e compose não mudam (o `map` do `nginx.conf` deixa o `Cache-Control` de `/api/` com a API).
  - Até a etapa 4 do front, o `/sign-up` atual ainda manda `ASS_TIPO` (ignorado) e não manda `PlanoId`: toda conta nova, inclusive pelo "Sou fotógrafo", nasce no Organizador completo.
  - Os `CLAUDE.md` não foram atualizados (documentação fica para o fim, como na etapa 1).

### Front-end, etapa 3 (Admin: Planos e Assinantes)
- Arquivos criados/alterados (todos em `AgendaFotografo.WebSPA/src/app/`):
  - `models/DTOs/responses/PlanoOpcao.ts` (novo): `{ Id, Nome, Gratuito }`.
  - `models/DTOs/requests/AssinantePlanoModel.ts`: `{ Id, ASS_PLANO_ID }` (sai `Gratuito`).
  - `models/DTOs/responses/PlanoListItem.ts` e `models/entities/Plano.ts`: `PlanoGratuito`; comentários do autocadastro ("Organizador completo", sempre na vitrine) e do texto do módulo na vitrine.
  - `models/entities/Assinante.ts` e `models/DTOs/responses/AssinanteListItem.ts`: comentários "null = Gratuito" trocados (no Gratuito, `ASS_PLANO_ID` = Id do plano Gratuito e `PlanoNome` preenchido; Gratuito = `ASS_TIPO 2`).
  - `services/plano.service.ts`: `Opcoes(somenteAtivos, incluirId, incluirGratuito = true)` devolve `PlanoOpcao[]` e manda `incluirGratuito` na query.
  - `resolvers/assinante.resolver.ts`: `assinanteNovoResolver` chama `Opcoes(true, null, false)` (Novo sem o Gratuito).
  - `modules/admin/planos/plano-index/`: selo "Gratuito" na coluna Nome; Inativar e Excluir somem na linha do Gratuito (`podeExcluir` também confere `PlanoGratuito`).
  - `modules/admin/planos/plano-details/`: selo "Gratuito" no cabeçalho e texto de situação próprio; no Gratuito, a nota "O Gratuito só vê a agenda dos eventos em que for escalado; os módulos não se aplicam." no lugar do `app-modulos-plano`, valor travado em 0 (controle desabilitado, dica "O plano Gratuito não tem valor."), `Modulos: []` e `PLA_VALOR: 0` no body, sem Inativar/Excluir, e o aviso "Sem o Gratuito na vitrine, ninguém consegue criar conta de fotógrafo." sempre que "Mostrar na landing" estiver desligado; no plano do autocadastro, "Mostrar na landing" marcado e desabilitado, com a dica "O plano do autocadastro sempre aparece na vitrine."; travas aplicadas a cada troca de rota (`aplicarTravas`). Seção renomeada "Vitrine na landing" (sai o "(ainda não exibida)" e o aviso âmbar de que a landing não mostra os planos).
  - `modules/admin/assinantes/alterar-plano-dialog/`: sai o toggle "Gratuito" (e o `MatSlideToggleModule`); o select (`Opcoes(true, plano atual)`, com o Gratuito) indica o Gratuito na opção (" · conta Gratuito, só vê a agenda") e mostra uma nota quando ele está escolhido; `escolhidoGratuito` vem do `Gratuito` da opção, e os avisos de antes (saída do sistema, dados guardados, "Os módulos mudam na hora.") passam a comparar o plano escolhido com o `ASS_TIPO` atual; sem CPF/CNPJ, escolher o Gratuito mostra o aviso e não salva; body `{ Id, ASS_PLANO_ID }`.
  - `modules/admin/assinantes/assinante-details/`: `planos: PlanoOpcao[]`; o texto "Plano:" do Gratuito usa o `PlanoNome` (o Gratuito pode ser renomeado), com "Gratuito" de reserva.
  - `modules/admin/assinantes/assinante-index/`: só o comentário do `gratuito`.
- Rotas e menu: sem mudança.
- Permissões: sem mudança (telas só do Admin).
- `npm run build`: sem erros e sem avisos. A tela não foi aberta no navegador (depende da API no ar com o banco).
- Desvios do plano:
  - O texto "hoje: ..." do diálogo e a linha "Plano:" da ficha passam a usar o `PlanoNome` também no Gratuito ("<nome> (só vê a agenda)"), porque o Gratuito pode ser renomeado.
  - O texto de situação do plano do autocadastro na ficha foi atualizado ("Quem se cadastra pelo site sem escolher outro plano entra neste... e sempre aparece na vitrine"), porque o antigo falava em "quem se cadastra como coordenador".
  - A coluna "Módulos" da lista continua mostrando "0 de N" na linha do Gratuito (o plano não pede mudança; sugestão: mostrar "Não se aplica").
  - `/sign-up` e a landing não foram tocados (etapas 4 e 5). Os `CLAUDE.md` não foram atualizados (documentação fica para o fim).

### Front-end, etapa 4 (`/sign-up` com o plano)
- Arquivos criados/alterados (todos em `AgendaFotografo.WebSPA/src/`):
  - `app/models/DTOs/responses/VitrinePlano.ts` (novo): `{ Id, PLA_NOME, PLA_DESCRICAO, PLA_VALOR, PLA_RECORRENCIA, PLA_DESTAQUE, Gratuito, Padrao, DiasGratis, Itens }`.
  - `app/models/DTOs/requests/CadastroModel.ts` e `CadastroGoogleModel.ts`: sai `ASS_TIPO`, entra `PlanoId: string | null`.
  - `environments/environment.ts` e `environment.prod.ts`: `Plano.vitrine` (`/Plano/Vitrine`), mesma chave nos dois.
  - `app/services/plano.service.ts`: `Vitrine(recarregar = false)`: uma carga por página com `shareReplay` (abas, etapa do Google e modal usam o mesmo resultado); `recarregar` força nova busca; falha não fica guardada.
  - `app/utils/plano-vitrine.ts` (novo): `valorPlano` ("R$ 49,90" ou "Grátis"), `sufixoPlano` ("/mês", "/ano"), `diasGratisPlano` ("N dias grátis") e `fraseGratisPlano` (Gratuito = "Conta de fotógrafo grátis, sem cartão."; com `DiasGratis` = "N dias grátis, sem cartão."; valor 0 = "Grátis, sem cartão.").
  - `app/modules/auth/sign-in/plano-escolhido/plano-escolhido.component.ts` (novo, `app-plano-escolhido`, OnPush): rótulo "Plano", nome, valor + sufixo, selo "N dias grátis" e o lápis (`aria-label="Trocar plano"`, `aria-describedby` = nome, 44 px); esqueleto (`animate-pulse`, `role="status"`) ao carregar; falha = "Não foi possível carregar os planos." + "Tentar de novo" (`role="alert"`); nota âmbar do `?plano=` inválido.
  - `app/modules/auth/sign-in/planos-dialog/` (novo, `app-planos-dialog`): MatDialog 600 px / `maxWidth: 95vw`, título "Escolha o plano", cartões num `radiogroup` (`role="radio"`, `aria-checked`, tabindex móvel, setas movem e marcam, Espaço/Enter marcam, foco inicial no cartão marcado; nome como `aria-labelledby` e preço/dias/descrição/itens como `aria-describedby`); destaque com selo "Recomendado" visível e em texto para leitor de tela; preço em Baloo 2; itens com check; "Cancelar" e "Escolher" (fecha devolvendo o Id). O conteúdo usa `qc-shell qc-shell-dialogo` para ter as fontes e cores das telas públicas no overlay.
  - `styles/auth-shell.scss`: `.qc-shell-dialogo` (fundo transparente) e `.qc-preco`.
  - `app/modules/auth/sign-in/sign-in.component.ts/.html`: sai o `escolha-perfil/` (pasta apagada), `tipoCadastro`, `tipoGoogle`, `escolhaPendente`, `exigirEscolhaCadastro`, a mensagem "Escolha como você vai usar o quemclica." e os `diasGratis`/`textoDias` do `ConfiguracaoLogin` (os dias vêm do plano). Entram `planos`, `estadoVitrine`, `planoEscolhido`, `notaPlano`, `carregarVitrine`, `aplicarPlanoDaUrl`, `trocarPlano`, `escolherPlano` e `tratarPlanoIndisponivel`. A vitrine é buscada no Cadastro (no Entrar, só quando o Google pede para completar). Escolha inicial: `?plano=` na vitrine vale; sem ele, o `Padrao`; desconhecido = `Padrao` com "Esse plano não está disponível; mostramos o <PLA_NOME do Padrao>." (nome da API). "Escolher" atualiza o estado e a URL (`router.navigate([], { relativeTo, queryParams: { plano }, queryParamsHandling: 'merge', replaceUrl: true })`). Sem plano (carregando ou falha), "Criar conta" fica desabilitado nas duas vias e o botão do Google do Cadastro fica `inert` e esmaecido (a credencial também é ignorada). `fraseGratis` e o subtítulo vêm do plano; a dica de CPF/CNPJ só aparece no Gratuito (`planoGratuito`). `Cadastrar`/`CadastrarGoogle` enviam `PlanoId` e não enviam `ASS_TIPO`. No Google, o plano fica no estado e na URL (veio do Entrar sem `?plano=` = `Padrao` com o lápis; "Voltar" mantém o plano). O 400 "Este plano não está disponível. Escolha outro plano." mostra o alerta, recarrega a vitrine (`Vitrine(true)`) e abre o modal; no Google o ID token continua em memória e a pessoa fica na etapa; escolher outro plano apaga esse alerta.
- Rotas e menu: sem mudança (`/sign-in` e `/sign-up` como antes; o `?plano=` passa entre as abas pelo `queryParamsHandling: 'preserve'` que já existia).
- Permissões: sem mudança (tela pública; `Plano/Vitrine` é anônimo).
- `npm run build`: sem erros e sem avisos. A tela não foi aberta no navegador (depende da API no ar, que acessa o banco).
- Desvios do plano:
  - Vitrine vazia ou sem nenhum plano para mostrar conta como falha (mensagem + "Tentar de novo", cadastro bloqueado). Se a vitrine vier sem item `Padrao` (a API garante que não acontece), vale o primeiro plano da lista.
  - O `?plano=` inválido continua na URL (só a nota avisa); a URL só muda quando a pessoa escolhe no modal.
  - O subtítulo do cartão também vem do plano: Gratuito = "Grátis para ver as suas escalas." (o texto do plano 21), demais = a mesma frase de baixo; sem plano, "Crie a sua conta no quemclica.".
  - Texto de apoio no modal, não previsto nos "Textos propostos": "Sem cobrança no cadastro. A conta nasce no plano que você escolher." (ajustável).
  - O enum `TipoAssinante` ficou (o Admin usa); o `DiasGratis` do `ConfiguracaoLogin` deixou de ser lido no `/sign-up`.
  - Os `CLAUDE.md` não foram atualizados (documentação fica para o fim, como nas etapas anteriores); a seção "Autocadastro e teste grátis" do `CLAUDE.md` do SPA ainda descreve a escolha de perfil.

### Front-end, etapa 5 e documentação do SPA
- Arquivos criados/alterados (todos em `AgendaFotografo.WebSPA/`):
  - `src/landing/index.html`:
    - menu principal: link "Planos" (`#menu-planos`, `hidden`) entre "Como começar" e "Dúvidas";
    - seção `#planos` (`hidden`, `aria-labelledby="planos-titulo"`) entre "Como começar" e "Dúvidas": título "Escolha como usar o quemclica" (com o rabisco), subtítulo "Sem cobrança no cadastro. A conta nasce no plano que você escolher." (o mesmo texto do `planos-dialog`), o "click!" da logo em SVG decorativo e a lista `#planos-grade` (`role="list"`);
    - CSS da seção: fundo `--marrom-fundo` com dois brilhos radiais laranja, cartões brancos, 1 coluna até 900 px (máx. 440 px) e `repeat(--colunas, minmax(0, 380px))` centralizado no desktop (`--colunas` = mín(planos, 3)); destaque com borda `#F97316` de 3 px, halo e `margin: -18px 0` acima de 900 px (mais alto); selo "Recomendado" em `#7C2D12` com texto branco; preço em Baloo 2 (`clamp(40px, 4.2vw, 56px)`); selo "N dias grátis" em pêssego/`#C2410C`; botão `#C2410C` com texto branco (hover `#7C2D12`); entrada escalonada por `IntersectionObserver` e hover que levanta o cartão só em `prefers-reduced-motion: no-preference`;
    - terceiro script inline (fim do `body`): `fetch('/api/Plano/Vitrine')` com timeout de 8 s (`AbortController` + trava que ignora resposta atrasada), cartões só com `createElement`/`createElementNS`/`textContent`/`setAttribute` (nenhum `innerHTML`), link `/sign-up?plano=` + `encodeURIComponent(Id)`, "Começar com <Nome>" (não Gratuito) e "Criar conta grátis" (Gratuito), check em SVG `aria-hidden`, `article` com `aria-labelledby` no nome; valor, sufixo e dias com as mesmas regras de `utils/plano-vitrine.ts`; erro HTTP, rede, timeout, JSON inválido, resposta que não é lista ou lista vazia = seção e link continuam escondidos (limpa a grade, sem log);
    - FAQ "Como funciona o teste grátis?" = "Os planos pagos começam com 15 dias grátis, sem cartão. A conta Gratuito não tem teste porque é grátis sempre." na seção Dúvidas e no JSON-LD, palavra por palavra. JSON-LD sem `offers`. Os "Começar" existentes continuam em `/sign-up`.
  - `proxy.conf.json` (novo): `/api` -> `http://localhost:5289`.
  - `angular.json`: `serve.options.proxyConfig = "proxy.conf.json"`.
  - `CLAUDE.md` do SPA: "Comandos" (proxy), "Autocadastro e teste grátis" (novo item "Plano escolhido": `PlanoService.Vitrine`, `utils/plano-vitrine.ts`, `app-plano-escolhido`, `planos-dialog`, regra do `?plano=`, `PlanoId` no cadastro, 400 de plano indisponível; sai a escolha de perfil; textos do cartão vindos do plano), "Landing page" (três scripts inline, revogando "só os dois"; seção `#planos`; regra do `textContent`; chamada à API da mesma origem; proxy de desenvolvimento; FAQ do plano 26) e "Planos (Admin)" (Gratuito como plano, `PlanoOpcao`/`incluirGratuito`, selo e travas do Gratuito e do plano do autocadastro, seção "Vitrine na landing", cache de ~1 min da vitrine, `alterar-plano-dialog` sem toggle, Novo sem o Gratuito). Os outros `CLAUDE.md` não foram tocados.
- Rotas e menu: sem mudança no SPA; na landing, o link "Planos" do menu principal (só quando há plano).
- Permissões: sem mudança (`Plano/Vitrine` é anônimo).
- Verificação: `npm run build` sem erros e sem avisos. O script da vitrine foi exercitado em Node com um DOM falso (3 planos com destaque, Gratuito, valor 0 e `PLA_DESCRICAO` com HTML, que saiu como texto; plano anual com 1 dia; lista vazia, objeto, JSON inválido, 429 e falha de rede = seção escondida). No `ng serve`, `/landing/index.html` respondeu 200 e `/api/Plano/Vitrine` passou pelo proxy (504 com a API fora do ar, seção escondida). A API não foi iniciada (acessa o banco) e não havia navegador para Playwright: **o visual dos cartões não foi conferido no navegador**.
- Desvios do plano:
  - CSP: a página e o `nginx.conf` não têm CSP; nada a liberar (registrado no `CLAUDE.md` do SPA o que liberar se um dia houver).
  - Botão dos cartões em `#C2410C` (pedido desta etapa), diferente do `.btn-primario` da página (`#EA580C`), que não mudou.
  - "Recomendado" e o botão "Começar com <Nome>" seguem os campos da API (`PLA_DESTAQUE` e `Gratuito`): um plano pago com R$ 0 (situação do seed, D8) mostra "Grátis" e "Começar com <Nome>".
  - Subtítulo da seção reaproveita o texto do `planos-dialog` (não estava nos "Textos propostos").
  - Os textos que já citam "15 dias" no hero, no passo 1 e nas metas não mudaram (fora do pedido); com os planos em R$ 0, o cadastro nasce sem teste até o Admin ajustar os valores (risco 1).

### Documentação (back-end e raiz)
- Conferido no código antes de escrever (`PlanosPadrao`, `PlanoController`, `AuthController.CriarAutocadastroAsync`, `AssinanteController.Criar`/`AlterarPlano`, `AssinanteCadastro`, `TesteGratis`, `VitrineCache`, `VitrineConsulta`, `PlanoVitrineItem`, `PlanoOpcaoModel`, `Seed.GarantirPlanosPadraoAsync`, `Program.cs`, `Setup.cs`, `EmailsConta.EnfileirarBoasVindasAsync` e o `map` do `nginx.conf`). Nenhum código alterado.
- Arquivos alterados:
  - `CLAUDE.md` (raiz): "Modelo de acesso" (toda conta tem plano; Gratuito = plano fixo `PlanosPadrao.GratuitoId` com a invariante; nomes "Gratuito", "Fotógrafo pago" e "Organizador completo"; cadastro no plano escolhido, sem escolha de perfil, teste só em plano pago); "Financeiro" (o "Organizador completo" tem o módulo); "Endpoints anônimos de cadastro" (`PlanoId` no `Cadastrar`/`CadastrarGoogle`, 400 de plano indisponível, `ASS_TIPO` saiu, `Plano/Vitrine` anônimo com a política `Vitrine` 60/min, cache de 60 s e `public, max-age=60`); "Planos e módulos" (Gratuito e plano do autocadastro fixos, o do autocadastro sempre na vitrine, `TesteGratis.PlanoTemTeste`, `AlterarPlano` com `{ Id, ASS_PLANO_ID }`, valores do seed em R$ 0; "Organizador completo" no lugar de "Coordenador completo"); "Perfis" (`Assinante` e `Fotografo`); item **26** em "Módulos planejados" e a frase de status em "Subagents".
  - `AgendaFotografo.WebApi/CLAUDE.md`: exceções `[AllowAnonymous]` (`Plano/Vitrine`); tabela (`PLANOS` com o plano 26); Seed (planos 24 e 26) e serviços (`VitrineCache`, `VitrineConsulta`); "Conta do fotógrafo" (prazo só com `PlanoTemTeste`); "AssinanteController" (`PlanoNome` no Gratuito, `Criar` com `GratuitoId` = 400, `AlterarPlano` `{ Id, ASS_PLANO_ID }`, log sem `Gratuito`); "Autocadastro" (introdução, `PlanoTemTeste`, "Cadastro com plano" no lugar do "Cadastro com perfil", `Cadastrar`/`CadastrarGoogle` com `PlanoId`, log com `PlanoId`, `DiasGratis` do `ConfiguracaoLogin` sem uso no `/sign-up`, política `Vitrine`); "E-mails de conta" (boas-vindas não saem sem teste: plano de valor 0 e Gratuito); "Planos e módulos" (conta e invariante, `VitrineCache` nos caches, `PlanoGratuito`, `Opcoes` com `incluirGratuito`, mensagens novas de `Inativar`/`Excluir`/`Atualizar`, "Planos padrão" com os 3 planos, o Seed e D8, nova entrada "Vitrine", "Autocadastro" e "Sessão").
  - `AgendaFotografo.Infra.Data/CLAUDE.md`: `ASS_PLANO_ID` (Gratuito = `GratuitoId`, nulo só entre a migration e o Seed), `PLA_MOSTRAR_LANDING` em uso pela vitrine e nota na migration `Planos` (o Seed liga as contas Gratuito; o plano 26 não tem migration).
  - `docs/deploy.md`: na "Landing page", a seção "Planos" usa a API; nota "Vitrine de planos" (Nginx e compose não mudam, a chamada passa pelo `location /api/`, uma só instância) e o lembrete "Antes de publicar o plano 26" (ajustar os valores dos planos pagos pela tela, D8).
  - `docs/planos/24 - Planos e módulos por assinante.md`: nota datada (04/12/2026) no cabeçalho (Gratuito virou plano fixo, D4 e D5 revogados, vitrine no plano 26, nomes novos).
- Desvios: nenhum. O `CLAUDE.md` do SPA não foi tocado (já atualizado na etapa 5).

## 3. Revisão (revisor)

### Rodada 1 (04/12/2026)

- Veredito: Aprovado, sem ajustes
- Build: dotnet build OK (0 avisos, 0 erros); npm run build OK (sem avisos)
- Escopo lido: `git diff e2cd629` inteiro (49 arquivos) e os 11 arquivos novos não rastreados; fora do diff, só para checar riscos: `ModulosAcesso`, `EmitirLoginAsync`, `ErrorHelper.Seguro`, `PlanoValidator`, `Normalizar` do `PlanoController`, `authInterceptor`, `sw.js`, `nginx.conf` (`map` de cache e `location /api/`) e o `OnRejected`/ordem dos middlewares no `Program.cs`. Nenhuma migration nova.

**Pontos fortes**
- Invariante D7 protegida nos três pontos que gravam `ASS_TIPO`/`ASS_PLANO_ID`: `AssinanteCadastro.CriarAsync` (`AssinanteCadastro.cs:127-130`, nos dois sentidos), `AssinanteController.AlterarPlano` (`AssinanteController.cs:449-473`) e o Seed (`Seed.cs:117-122`); `AssinanteController.Criar` recusa o `GratuitoId` antes de qualquer gravação (`AssinanteController.cs:193-195`). Nenhum outro ponto do código grava esses campos.
- `CriarAutocadastroAsync` confere o plano no banco, dentro da transação, com ativo + vitrine na mesma consulta (`AuthController.cs:566-571`); tipo e teste vêm só do plano; `ASS_TIPO` do body é ignorado (sem `UnmappedMemberHandling`). Log só com `AssinanteId`, `PlanoId`, `Tipo`, `Via` e `ConfirmacaoPendente`.
- Vitrine: `[AllowAnonymous]` só na action, `[EnableRateLimiting("Vitrine")]`, lista branca real em `PlanoVitrineItem` (nada de ativo, ordem, quantidade de assinantes ou módulos crus), `public, max-age=60` só no 200 e `no-store` no erro; `VitrineCache.Invalidar()` depois do commit nas 5 escritas (`PlanoController.cs` Criar, Atualizar, Excluir e `AlterarSituacaoAsync`). `ModulosAcesso`, `ModuloPlanoFilter`, `SessaoUsuarioCache`, `EscalaFotografoConsultas` e `FotografoEscopo` ficaram intactos e continuam decidindo pela role/`ASS_TIPO` (conferido em `ModulosAcesso.cs:38-58` e `AuthController.cs:117-125`).
- Guardas do Gratuito e do plano do autocadastro completas no back (Excluir, Inativar, valor > 0, vitrine desligada, módulos descartados antes da validação) e espelhadas no front (`plano-details`: `aplicarTravas` + `getRawValue`, então o controle travado ainda vai no body; `plano-index`: Inativar e Excluir somem).
- Landing: o terceiro script usa só `createElement`/`createElementNS`/`textContent`/`setAttribute`, `encodeURIComponent(Id)`, `credentials: 'omit'`, timeout de 8 s com trava contra resposta atrasada, valida que é lista e que cada item tem `Id` e `PLA_NOME`; qualquer falha deixa a seção e o link do menu escondidos. FAQ igual, palavra por palavra, no HTML e no JSON-LD; sem `offers`.
- `/sign-up`: `?plano=` válido, ausente e inválido tratados como o plano pede (nota com o nome do `Padrao` vindo da API); "Criar conta" e o Google (`inert`) bloqueados sem plano; o 400 de plano indisponível é reconhecido pelo texto exato e mantém o ID token na etapa do Google. Modal com `radiogroup` acessível (tabindex móvel, setas, Espaço/Enter, foco inicial no marcado, "Recomendado" também em texto).
- Contrato back <-> front com nomes C# exatos (`PlanoVitrineItem`/`VitrinePlano`, `PlanoOpcaoModel`/`PlanoOpcao`, `AssinantePlanoModel`, `CadastroModel`/`CadastroGoogleModel` com `PlanoId`, `PlanoGratuito` nos dois models); `RecorrenciaPlano` como int; `Plano.vitrine` nos dois `environment`.

**Simulação de uso (resumo)**
- Vitrine anônima: banco novo = Gratuito (1), Fotógrafo pago (2), Organizador completo (3, destaque), todos "Grátis" e sem `DiasGratis` até o Admin ajustar (D8). API fora do ar ou 429: landing esconde a seção; `/sign-up` mostra "Tentar de novo" e bloqueia o cadastro (D16).
- Cadastro manual e Google em cada plano: Gratuito = `Fotografo`, `ASS_PLANO_ID = GratuitoId`, `ASS_TESTE_ATE` nulo; pago com valor > 0 = `Coordenador` com teste; pago com valor 0 = `Coordenador` sem teste e sem boas-vindas. CPF/CNPJ obrigatório sempre. `PlanoId` nulo = Organizador completo.
- `?plano=` fora da vitrine (ou lixo): Padrao com a nota; a URL só muda no "Escolher".
- Plano tirado da vitrine com a tela aberta: API devolve 400, alerta + recarga + modal (ver Menor 1 sobre o cache do navegador).
- AlterarPlano: pago -> Gratuito sem CPF/CNPJ = bloqueado no diálogo e 400 na API; com documento = `ASS_TIPO 2`, `GratuitoId`, teste nulo, role `Fotografo`, sessão invalidada. Gratuito -> pago = `ASS_TIPO 1`, role `Assinante`, tipos de evento padrão criados se faltarem. Plano vazio = 400 "Escolha o plano.".
- Seed em banco com os planos do plano 24: cria só o Gratuito, devolve o "Coordenador completo" à vitrine e liga as contas Gratuito ao `GratuitoId` (ver Menor 3). Contas Gratuito existentes continuam fora do filtro de módulos (decisão pela role).

**Crítico**
Nenhum.

**Importante**
Nenhum.

**Menor**
1. `AgendaFotografo.WebSPA/src/app/services/plano.service.ts:80` (com `PlanoController.cs:188`): o `Vitrine(true)` do 400 de plano indisponível (e do "Tentar de novo") faz um GET na mesma URL, e a resposta anterior tem `Cache-Control: public, max-age=60`; o navegador devolve a lista velha do cache HTTP (a da landing também serve, é a mesma URL em produção) por até 60 s. Se o Admin tirou o plano há menos de um minuto, o modal reabre com o plano removido marcado, e a pessoa pode escolhê-lo de novo e receber outro 400. Como corrigir: no `recarregar`, mandar um parâmetro que fure o cache (ex.: `params: { t: Date.now() }`, a API ignora) ou o header de requisição `Cache-Control: no-cache`.
2. `AgendaFotografo.WebApi/Services/Planos/VitrineCache.cs:18-24`: se uma carga começa antes de um `Invalidar()` e termina depois, o `cache.Set` grava a lista antiga por mais 60 s (corrida clássica de cache-aside). Efeito limitado (o cadastro confere no banco), mas a vitrine pode ficar até ~2 min desatualizada depois de uma edição do Admin. Como corrigir, se incomodar: guardar um contador de versão incrementado no `Invalidar()` e só fazer o `Set` se a versão não mudou durante a carga.
3. `docs/deploy.md:217` e `AgendaFotografo.WebApi/Seed.cs:92-97`: em banco onde o Seed do plano 24 já rodou (produção, se o commit d504e54 já foi publicado), o Gratuito nasce com ordem 1, empatando com o "Coordenador completo" (ordem 1 do plano 24; pelo nome, ele vem antes do Gratuito), sem destaque, com o nome antigo, e o plano "Fotógrafo" fica fora da vitrine (`PLA_MOSTRAR_LANDING = false` do plano 24). O risco 2 do plano cobre nome e ordem, mas o lembrete "Antes de publicar o plano 26" só fala dos valores. Como corrigir: acrescentar ao lembrete do `deploy.md` "se os planos do plano 24 já existirem: renomear para Organizador completo / Fotógrafo pago, ajustar ordem 1-2-3, ligar o destaque no Organizador e o 'Mostrar na landing' no Fotógrafo pago".
4. `AgendaFotografo.WebSPA/src/app/modules/auth/sign-in/sign-in.component.ts:285-292`: `escolherPlano` apaga o alerta "Este plano não está disponível..." mesmo quando a pessoa escolhe de novo o mesmo plano que acabou de falhar. Como corrigir: só apagar o alerta se o Id escolhido for diferente do que estava antes.
5. `AgendaFotografo.WebSPA/src/app/modules/admin/planos/plano-index/plano-index.component.html:67-70`: a coluna "Módulos" mostra "0 de N" na linha do Gratuito (já registrado pelos pedreiros). Sugestão: mostrar "Não se aplica" quando `PlanoGratuito`.

**Não verificado**
- Nada foi aberto no navegador nem a API foi iniciada (acessa o banco): visual dos cartões da landing e do modal, redirecionamento do Gratuito para `/fotografo/agenda` e do pago para `/assinante/*`, botão do Google `inert`, cadastro pelo Google no plano certo e as regras do Gratuito no Admin ficam para o testador (critério de pronto "No navegador").
- Seed: a idempotência e o `SaveChanges` único com os planos inseridos antes das contas que apontam para eles foram conferidos só na leitura; confirmar subindo a API num banco com e sem os planos do plano 24 (o colaborador decide quando acessar o banco).
- Rate limit da vitrine atrás do proxy: depende de `ForwardedHeaders:KnownIPNetworks` estar certo no Dokploy (sem isso, todos os visitantes dividem os 60/min do IP do proxy). Confirmar com várias requisições pelo domínio depois do deploy.
- Se houver CDN ou proxy com cache na frente do Nginx (hoje não há no compose), o `public, max-age=60` passa a valer também para ele.

### Ajuste dos Menores (04/12/2026, pedido do colaborador)
Os 5 pontos Menores da rodada 1 foram corrigidos como ajuste pontual (sem nova revisão):
1. `plano.service.ts`: `Vitrine(true)` manda `_=<Date.now()>` na URL e fura o cache de 60 s do navegador (parâmetro em vez de cabeçalho, sem preflight CORS).
2. `VitrineCache.cs`: a chave leva uma geração (`Interlocked`); `Invalidar()` incrementa a geração e remove a chave anterior, então uma carga atrasada grava numa chave que ninguém mais lê.
3. `docs/deploy.md`: o lembrete "Antes de publicar o plano 26" passou a incluir nome, ordem, destaque e "Mostrar na landing" quando o seed do plano 24 já rodou.
4. `sign-in.component.ts`: o alerta de plano indisponível só some quando se escolhe um plano diferente do que deu o 400 (`_planoIndisponivelId`).
5. `plano-index.component.html`: a coluna "Módulos" mostra "Não se aplica" no Gratuito (o `CLAUDE.md` do SPA foi ajustado junto).
`dotnet build` e `npm run build` sem erros.

## 4. Testes (testador)

Não executado: dispensado pelo colaborador.
