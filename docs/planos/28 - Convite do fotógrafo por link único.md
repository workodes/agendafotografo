# 28 - Convite do fotógrafo por link único

- Data: 09/12/2026
- Commit de partida: 760acd0
- Status: Concluído (revisão rodada 1 aprovada sem ajustes, 2 Menores; testes no navegador feitos pelo colaborador)
- Desenho: `docs/superpowers/specs/2026-12-09-convite-do-fotografo-por-link-design.md`

## 1. Plano (engenheiro)

### Objetivo
O coordenador (Assinante) quer que o fotógrafo da equipe se cadastre sem precisar explicar como acessar, cadastrar ou escolher plano. Hoje existe `/sign-up?plano=<Id do Gratuito>` (plano 26), mas a URL carrega um Guid longo, a tela mostra o plano com lápis para trocar, só funciona com o Gratuito na vitrine, e nada avisa que o CPF/CNPJ tem de ser o mesmo gravado na Equipe (o vínculo é só por esse documento, planos 20 e 23). Resultado desejado: um **link único** para toda a equipe, que abre direto o cadastro no Gratuito, mais um botão "Convidar fotógrafo" na Equipe que copia o link ou abre o WhatsApp com a mensagem pronta. Sem migration.

### Decisões do colaborador (fechadas)
| # | Assunto | Decisão |
|---|---|---|
| D1 | Link | Um só, igual para toda a equipe. Sem link por membro, sem tabela de convites, token, expiração, nome pré-preenchido nem rastreio de quem usou; o coordenador continua sem saber se um documento tem conta |
| D2 | Tela | Reaproveita o `AuthSignInComponent` (aba Cadastro) com o Gratuito travado, boas-vindas, dica forte do CPF/CNPJ e frase de que é grátis |
| D3 | API | O Gratuito é resolvido sem depender da vitrine |
| D4 | Equipe | Botão "Convidar fotógrafo" (só Assinante) |
| D5 | Botão (09/12) | **Janelinha com 2 ações** ("Copiar link" com aviso e "Enviar pelo WhatsApp"), com o lembrete de conferir o CPF/CNPJ do membro na ficha |
| D6 | Documento errado (09/12) | O coordenador ajusta o `MEM_CPF` na Equipe (ou o Admin na ficha da conta); a Agenda vazia do fotógrafo explica isso. **Sem tela de perfil** nesta entrega |
| D7 | Endereço (09/12) | **`/sign-up/fotografo`** (`/fotografo` colide com a área autenticada da role Fotografo) |
| D8 | Fora | Rastrear, pré-preencher, e-mail de convite, token/expiração, cobrança, integração com WhatsApp além do `wa.me`, mudança no vínculo por documento, mudança na landing |

### Calls do engenheiro (a conferir na aprovação)
- **C1 URL**: `nginx.conf` não muda (`location /` faz `try_files ... /index.html`; não existe pasta `sign-up` no build). O link é permanente (já foi enviado): se um dia mudar, deixar redirecionamento.
- **C2 Regra da API**: campo novo opcional **`ConviteFotografo` (bool, padrão false)** em `CadastroModel` e `CadastroGoogleModel`. Com `true`, a API ignora `PlanoId` e usa `PlanosPadrao.GratuitoId` conferido **no banco** com `PLA_ATIVO`, **sem exigir `PLA_MOSTRAR_LANDING`** e sem passar pelo cache da vitrine. Descartados: endpoint dedicado (duplicaria validação, rate limit e a via do Google), o SPA descobrir o Id pela vitrine (falha se o Admin tira o Gratuito dela, D13 do plano 26) e o Id fixo no SPA. A flag não dá privilégio: o Gratuito já é aberto a qualquer pessoa pela vitrine.
- **C3 Gratuito inativo**: o `PlanoController` bloqueia excluir e inativar o Gratuito e o Seed o recria; se mesmo assim faltar, 400 "O cadastro de fotógrafo não está disponível no momento. Tente de novo mais tarde.".
- **C4 Domínio no texto**: `document.baseURI` + `sign-up/fotografo` (precedente `urlPublica()` em `utils/link-publico.ts`); funciona em dev e produção.
- **C5 Sem abas no modo convite**: no lugar do `tablist`, faixa de boas-vindas e, no fim, "Já tenho conta. Entrar".
- **C6 Sem migration**: `ASS_ORIGEM` continua Autocadastro; a adesão por convite só aparece no log do servidor (`Convite=true`, sem dado pessoal).

### Referência no projeto
Back-end: `WebApi/Controllers/AuthController.cs` (`Cadastrar`, `CadastrarGoogle`, `CriarAutocadastroAsync`, `MsgPlanoIndisponivel`), `Models/Auth/CadastroModel.cs` e `CadastroGoogleModel.cs`, `Services/Assinantes/AssinanteCadastro.cs` e `TesteGratis.cs` (não mudam), `Domain/Constants/PlanosPadrao.cs`, `Program.cs` (rate limit `Cadastro`, reaproveitado).
SPA (`AgendaFotografo.WebSPA/src/app`): `app.routes.ts` (bloco de entrada com `NoAuthGuard`), `modules/auth/sign-in/` (`sign-in.component.ts/html`, `plano-escolhido/`, `planos-dialog/`), `models/DTOs/requests/CadastroModel.ts` e `CadastroGoogleModel.ts`, `utils/plano-vitrine.ts`, Equipe (`modules/assinante/equipe/`, `membro-index`), **modelo do botão e do diálogo**: `modules/assinante/eventos/evento-link-publico/`, `utils/copiar-texto.ts`, `utils/link-publico.ts` (`urlWhatsApp`, `urlPublica`), `layout/common/user/definir-senha-dialog/`, Agenda do fotógrafo (`modules/fotografo/agenda/agenda-fotografo.component.html`, template `#vazio`). Só conferir: `nginx.conf`, `docs/deploy.md`.
Passo 0 (mapeamento): não se aplica.

### Back-end (`fartec:backend`; termina com `dotnet build` sem erros; sem migration)
**Etapa 1: `ConviteFotografo` no autocadastro**
- `CadastroModel` e `CadastroGoogleModel`: `bool ConviteFotografo { get; set; }` com comentário. Nenhum validator muda.
- `AuthController.Cadastrar` e `CadastrarGoogle` passam a flag para `CriarAutocadastroAsync` (parâmetro novo). Em `CadastrarGoogle`, a ordem das checagens do token não muda.
- `CriarAutocadastroAsync`: a resolução do plano vira um método privado (ex.: `ResolverPlanoDoCadastroAsync`) com dois ramos: **convite** (`Id == GratuitoId && PLA_ATIVO`, sem `PLA_MOSTRAR_LANDING`; falta = `MsgConviteIndisponivel`) e **normal** (exatamente a regra de hoje).
- O resto fica igual: tipo derivado do plano (Gratuito = `Fotografo`), `TesteAte` nulo pelo `PlanoTemTeste`, `ASS_ORIGEM = Autocadastro`, mesma transação, e-mail e boas-vindas como hoje. A invariante `ASS_TIPO = 2` se e somente se `ASS_PLANO_ID = GratuitoId` segue garantida por `AssinanteCadastro.CriarAsync`.
- Log do autocadastro ganha `Convite={Convite}`; nunca logar documento, e-mail, telefone, senha ou token.
- Não mudam: `Program.cs`, Seed, `PlanosPadrao`, `TesteGratis`, `AssinanteCadastro`, `VitrineConsulta`/`VitrineCache`, `Plano/Vitrine`, mensagens de e-mail ou CPF repetido (sem enumeração nova).

### Front-end (`fartec:frontend`; cada etapa termina com `npm run build` sem erros)
**Etapa 2: rota e cadastro por convite**
- `app.routes.ts`: rota irmã **antes** do `sign-up`: `{ path: 'sign-up/fotografo', data: { aba: 'cadastro', convite: 'fotografo' }, ... }`, dentro do bloco do `NoAuthGuard` (logado vai para a área da própria role).
- `CadastroModel.ts` e `CadastroGoogleModel.ts`: `ConviteFotografo?: boolean`.
- `sign-in.component.ts`: `convite = route.snapshot.data['convite'] === 'fotografo'`; **no convite não chama a vitrine** (nem no `ngOnInit` nem na etapa do Google); getter `cadastroPronto = convite || !!planoEscolhido` substitui `!planoEscolhido` nos guards de `cadastrar()`, `concluirGoogle()`, `aoReceberCredencial()` e nos `[disabled]`/`inert`/`opacity` do HTML; `planoGratuito` verdadeiro no convite; envia `PlanoId: null, ConviteFotografo: true` no cadastro manual e no Google. Textos: título "Criar conta grátis", subtítulo "Você foi convidado para ver a escala do seu coordenador.", frase "Conta de fotógrafo grátis, sem cartão.".
- `sign-in.component.html`, só no convite: esconder o `tablist` e o `app-plano-escolhido` (cadastro e etapa "Complete seu cadastro"); o modal de planos não abre; **caixa de destaque** acima do formulário (`role="note"`, ícone e texto, nunca só cor): "Importante: use o mesmo CPF ou CNPJ que o seu coordenador cadastrou para você na Equipe. É por ele que os seus eventos aparecem na agenda. Sem isso, a sua agenda fica vazia."; dica do campo: "Use o mesmo CPF ou CNPJ que o seu coordenador cadastrou para você (CPF com CPF, CNPJ com CNPJ)."; botão fantasma "Já tenho conta. Entrar" (44 px, leva a `/sign-in`); `tituloArte` "Bem-vindo à sua".
- Cadastro manual, Google, confirmação por código (`EmailLigado`), "Este e-mail já tem cadastro.", máscara e validação do CPF/CNPJ e o redirecionamento pós-cadastro seguem como hoje. `/sign-up`, `/sign-up?plano=` e `/sign-in` não mudam.

**Etapa 3: botão "Convidar fotógrafo" na Equipe**
- `utils/convite-fotografo.ts` (sem HTTP): `urlConviteFotografo()` = `${document.baseURI}sign-up/fotografo`; `textoConviteFotografo(url)` com o link **sozinho numa linha**: "Oi! Cadastre-se grátis no quemclica para ver a sua escala nos meus eventos:", linha em branco, o link, linha em branco, "Use o mesmo CPF ou CNPJ que eu cadastrei para você na Equipe."; o `wa.me` reaproveita `urlWhatsApp()`.
- `modules/assinante/equipe/convidar-fotografo-dialog/` (standalone, `MatDialog` 480 px, `maxWidth 95vw`, padrão do `definir-senha-dialog`): título "Convidar fotógrafo"; texto "O mesmo link serve para toda a equipe. O fotógrafo se cadastra grátis e vê a escala dos seus eventos. Confira se o CPF ou CNPJ dele está preenchido na ficha da Equipe: é por ele que o vínculo acontece."; campo somente leitura com o link e a prévia da mensagem; **"Enviar pelo WhatsApp"** como `<a ... [href]="urlWhatsApp(texto)" target="_blank" rel="noopener noreferrer">`; **"Copiar link"** com `copiarTexto(url)` chamado direto no clique e `<p role="status" aria-live="polite">` ("Link copiado." / "Não foi possível copiar. Selecione o endereço acima e copie manualmente."); "Fechar"; todos com `min-h-[44px]`, empilhando abaixo de `sm`.
- `membro-index.component.html/ts`: botão `mat-stroked-button` "Convidar fotógrafo" (ícone `heroicons_outline:chat-bubble-left-right`, `aria-haspopup="dialog"`) ao lado de "Novo" no `app-pagina-cabecalho`; contêiner `flex-wrap` para caber em 360 px. Só o Assinante vê (rota `/assinante/equipe`; Equipe é módulo base). Sem chave nova em `environments`, sem service novo.

**Etapa 4: texto da Agenda vazia do fotógrafo**
Só trocar o texto do `#vazio` de `agenda-fotografo.component.html`: "Quando um coordenador escalar você, o evento aparece aqui. Se você não vê nenhum evento, confira se o CPF ou CNPJ da sua conta é o mesmo que o coordenador gravou na Equipe do quemclica (CPF com CPF, CNPJ com CNPJ). Se for outro número, peça a ele para ajustar na Equipe."

**Etapa 5: documentação** (`fartec:backend` e `fartec:frontend`, cada um nos seus arquivos)
- `CLAUDE.md` da raiz: item **28** na lista de módulos (antes da linha "Integração com WhatsApp", que continua sem número; o `wa.me` do convite não é a integração); `ConviteFotografo` no parágrafo dos endpoints anônimos de cadastro; frase de status em "Subagents".
- `AgendaFotografo.WebApi/CLAUDE.md`: regra, mensagem nova e log com `Convite` na seção do autocadastro/Auth.
- `AgendaFotografo.WebSPA/CLAUDE.md`: rota `sign-up/fotografo`, modo convite em "Autocadastro", botão e diálogo em Equipe, texto da Agenda do fotógrafo.
- `docs/deploy.md`: uma linha dizendo que `/sign-up/fotografo` é servida pelo `location /` e que o `nginx.conf` não muda; incluir `curl -I https://quemclica.com.br/sign-up/fotografo` na conferência.

### Contrato back <-> front
- `POST api/Auth/Cadastrar` (anônimo, `Cadastro`): body `{ ASS_NOME, ASS_EMAIL, ASS_TELEFONE, ASS_CPF_CNPJ, Senha, PlanoId, ConviteFotografo }`; **`ConviteFotografo`** bool opcional (padrão false).
- `POST api/Auth/CadastrarGoogle` (anônimo, `Cadastro`): `{ IdToken, ASS_NOME, ASS_TELEFONE, ASS_CPF_CNPJ, PlanoId, ConviteFotografo }`.
- Com `ConviteFotografo = true`: plano `GratuitoId`, role `Fotografo`, `ASS_TIPO = 2`, `ASS_TESTE_ATE` nulo, `ASS_ORIGEM = 2`; `PlanoId` ignorado; respostas iguais às de hoje. Erro novo: 400 "O cadastro de fotógrafo não está disponível no momento. Tente de novo mais tarde.".
- Rota do SPA: `/sign-up/fotografo`, `data: { aba: 'cadastro', convite: 'fotografo' }`. Nenhum enum, endpoint de leitura ou migration novos.

### Divisão em etapas
Back 1 -> Front 2 -> Front 3 -> Front 4 -> documentação (back e front). Uma linha de progresso ao colaborador entre as etapas. Uma única revisão (partes: back-end, e front-end).

### Critérios de pronto (verificáveis no código)
1. `CadastroModel` e `CadastroGoogleModel` só ganham `bool ConviteFotografo`; JSON sem o campo se comporta exatamente como antes (planos 26 e 27 intactos).
2. Com a flag, `CriarAutocadastroAsync` usa `GratuitoId` conferido no banco com `PLA_ATIVO`, sem `PLA_MOSTRAR_LANDING` e sem `VitrineCache`/`VitrineConsulta`; `PlanoId` de outro plano é ignorado.
3. Conta do convite: `ASS_TIPO = 2`, `ASS_PLANO_ID = GratuitoId`, role `Fotografo`, `ASS_TESTE_ATE` nulo, CPF/CNPJ válido e obrigatório.
4. Gratuito fora da vitrine: o convite funciona; sem a flag, o Gratuito oculto continua dando 400 "Este plano não está disponível. Escolha outro plano.".
5. `Cadastrar` e `CadastrarGoogle` continuam `[AllowAnonymous]` com `[EnableRateLimiting("Cadastro")]` e `no-store`; nenhum token ou Id de coordenador no link; nenhuma mensagem nova revela se documento ou e-mail tem conta; nenhum log com senha, e-mail, CPF/CNPJ, telefone ou token.
6. `sign-up/fotografo` está no bloco do `NoAuthGuard`, antes de `sign-up`; `nginx.conf` sem alteração no `git diff`.
7. No convite, o SPA não chama `Plano/Vitrine`, não renderiza `app-plano-escolhido`, modal de planos nem `tablist`, e mostra a caixa "Importante..." e a frase de que é grátis; "Criar conta" e Google não dependem de `planoEscolhido`.
8. Em `/sign-up`, `/sign-up?plano=` e `/sign-in` nada mudou (`ConviteFotografo` não é enviado).
9. Equipe: "Convidar fotógrafo" só na rota do Assinante; diálogo com link, "Enviar pelo WhatsApp" (`https://wa.me/?text=` + `encodeURIComponent`, `rel="noopener noreferrer"`), "Copiar link" (`copiarTexto` direto no clique) com `role="status"`/`aria-live="polite"`, alvos de 44 px e sem rolagem horizontal em 360 px; o texto do WhatsApp deixa o link sozinho numa linha e cita "o mesmo CPF ou CNPJ".
10. Agenda vazia do fotógrafo com o novo texto.
11. `dotnet build` e `npm run build` limpos; `git diff --stat` só com arquivos deste plano; nenhuma migration nova; documentação atualizada.

### Riscos
1. **CPF/CNPJ diferente do gravado na Equipe**: agenda vazia. Mitigado por caixa de destaque, dica no campo, texto do diálogo, mensagem do WhatsApp e Agenda vazia explicativa; não há tela de perfil (já em "Melhorias futuras" do plano 23).
2. **Membro sem documento na Equipe**: o convite não resolve; o diálogo avisa para conferir a ficha (a lista da Equipe não traz o documento, `MEM_CPF` só trafega no `MembroModel`; mostrar "sem documento" exigiria mudar o contrato, fora do escopo).
3. **Gratuito fora da vitrine**: não afeta o convite; o Gratuito não pode ser inativado nem excluído (resta só edição manual no banco, coberta pelo 400 genérico).
4. **Link já enviado**: a URL é estável e sem parâmetros; se mudar, deixar redirecionamento.
5. **Google no convite**: em navegadores embutidos de apps (ex.: Instagram) o botão pode falhar; já existe a nota "Botão do Google indisponível neste navegador. Use e-mail e senha.".
6. **Rate limit `Cadastro` (10/min por IP)**: equipe cadastrando junto na mesma rede pode receber 429 em texto; sem mudança nesta entrega.
7. **Quem não é fotógrafo abre o link**: vira conta Gratuito (aberto como na vitrine); pode fazer o upgrade do plano 27 depois.
8. **Dependência das migrations**: `Planos`, `Candidaturas` e `PlanoTipo` já foram aplicadas ao subir a API em 09/12; em outro banco, o colaborador decide quando subir.
9. Uma só instância da API (rate limit e caches em memória).

### Fora do escopo
Link por membro; rastrear ou mostrar ao coordenador quem se cadastrou; pré-preencher dados; e-mail de convite; token, expiração ou revogação; cobrança; WhatsApp além do `wa.me`; mudança na regra do vínculo por documento; tela de perfil para corrigir o documento; "membros sem documento" na Equipe; mudança na landing, na vitrine ou no `nginx.conf`; coluna ou migration de origem do convite.

### Verificação ponta a ponta (depois de construído)
`dotnet build` e `npm run build` limpos; revisão pelo `fartec:revisor`; testes no navegador pelo `fartec:testador` se o colaborador quiser (API e SPA já sobem com as migrations aplicadas): `/sign-up/fotografo` no cadastro manual (com e sem `EmailLigado`) e pelo Google; e-mail repetido; CPF/CNPJ inválido e repetido; Gratuito tirado da vitrine com o convite funcionando; 400 de plano fora da vitrine no `/sign-up` normal; usuário logado abrindo o link; botão na Equipe (copiar, WhatsApp, 360 px) invisível para Fotografo e Admin; fotógrafo criado pelo convite vendo a escala de um membro com o mesmo documento.

## 2. Execução (pedreiros)

### Back-end, etapa 1
- Arquivos alterados: `AgendaFotografo.WebApi/Models/Auth/CadastroModel.cs` e `CadastroGoogleModel.cs` (`bool ConviteFotografo`, padrão false); `AgendaFotografo.WebApi/Controllers/AuthController.cs` (`Cadastrar` e `CadastrarGoogle` passam a flag; `CriarAutocadastroAsync` ganhou `bool conviteFotografo`; resolução do plano extraída para `ResolverPlanoDoCadastroAsync`; constante `MsgConviteIndisponivel`; log com `Convite={Convite}`).
- Endpoints: `POST api/Auth/Cadastrar` e `POST api/Auth/CadastrarGoogle` (mesmas rotas; campo novo opcional `ConviteFotografo`). Com `true`: plano `GratuitoId` lido no banco com `PLA_ATIVO`, sem `PLA_MOSTRAR_LANDING` e sem `VitrineCache`/`VitrineConsulta`; `PlanoId` ignorado; falta = 400 "O cadastro de fotógrafo não está disponível no momento. Tente de novo mais tarde.".
- Migration: nenhuma
- Desvios do plano: nenhum

### Front-end, etapa 2
- Arquivos alterados: `AgendaFotografo.WebSPA/src/app/app.routes.ts` (rota `sign-up/fotografo`, `data: { aba: 'cadastro', convite: 'fotografo' }`, antes de `sign-up`, no bloco do `NoAuthGuard`); `models/DTOs/requests/CadastroModel.ts` e `CadastroGoogleModel.ts` (`ConviteFotografo?: boolean`); `modules/auth/sign-in/sign-in.component.ts` e `.html`.
- Comportamento: `convite` vem da rota; no convite a vitrine nunca é chamada (nem no `ngOnInit` nem na etapa do Google) e o modal de planos não abre; getter `cadastroPronto = convite || !!planoEscolhido` nos guards e nos `[disabled]`/`inert`/`opacity`; envia `PlanoId: null, ConviteFotografo: true` (método `planoDoEnvio()`; fora do convite segue `PlanoId` e a flag não é enviada). Sem `tablist` nem `app-plano-escolhido`; `tabpanel` sem `role`/`aria-labelledby` no convite; título "Criar conta grátis", subtítulo, frase grátis, dica do CPF/CNPJ e `tituloArte` "Bem-vindo à sua" conforme o plano; caixa `role="note"` âmbar (ícone + texto) no cadastro e na etapa "Complete seu cadastro"; botão "Já tenho conta. Entrar" (`irParaLogin()`, 44 px, `/sign-in`). `dicaCpfFotografo` virou getter (texto do convite x texto de sempre).
- Build: `npm run build` sem erros.
- Desvios do plano: nenhum

### Front-end, etapa 3
- Arquivos criados: `src/app/utils/convite-fotografo.ts` (`urlConviteFotografo()`, `textoConviteFotografo(url)`); `modules/assinante/equipe/convidar-fotografo-dialog/convidar-fotografo-dialog.component.ts` e `.html`. Alterados: `modules/assinante/equipe/membro-index/membro-index.component.ts` e `.html` (botão "Convidar fotógrafo" ao lado de "Novo", `flex-wrap`, `aria-haspopup="dialog"`, injeta `MatDialog`; o "Novo" ganhou `min-h-[44px]` para alinhar com o novo botão).
- Diálogo: 480 px / `maxWidth 95vw`; link em campo somente leitura com rótulo, prévia da mensagem, "Enviar pelo WhatsApp" (`<a mat-flat-button>` com `urlWhatsApp`, `target="_blank"`, `rel="noopener noreferrer"`), "Copiar link" (`copiarTexto` direto no clique, aviso em `role="status"` `aria-live="polite"`) e "Fechar"; botões com `min-h-[44px]`, empilhados abaixo de `sm`. Sem service e sem chave nova nos environments.
- Build: `npm run build` sem erros.
- Desvios do plano: nenhum

### Front-end, etapa 4
- Arquivo alterado: `src/app/modules/fotografo/agenda/agenda-fotografo.component.html` (texto do template `#vazio`, conforme o plano).
- Build: `npm run build` sem erros.
- Desvios do plano: nenhum

### Documentação (front-end)
- Arquivo alterado: `AgendaFotografo.WebSPA/CLAUDE.md` (nenhum outro).
- "Perfis, rotas e guards": rota `sign-up/fotografo` (`data: { aba: 'cadastro', convite: 'fotografo' }`, no bloco do `NoAuthGuard`, antes de `sign-up`).
- "Autocadastro e teste grátis": novo item "Convite do fotógrafo (plano 28)" (flag `convite`, sem vitrine, `cadastroPronto`, `PlanoId: null` + `ConviteFotografo: true` no manual e no Google, caixa `role="note"`, sem tablist/plano escolhido, "Já tenho conta. Entrar", `/sign-up` e `/sign-up?plano=` inalterados).
- "Equipe": botão "Convidar fotógrafo", `convidar-fotografo-dialog`, `utils/convite-fotografo.ts` (`urlConviteFotografo`, `textoConviteFotografo`, `urlWhatsApp`), `copiarTexto` direto no clique e `aria-live`.
- "Fotógrafo": novo texto do `#vazio` da Agenda (substituiu o do plano 23).
- Desvios do plano: nenhum

### Documentação (back-end/raiz/deploy)
- Arquivos alterados: `CLAUDE.md` da raiz (item 28 em "Módulos planejados", antes da linha "Integração com WhatsApp"; `ConviteFotografo` no parágrafo "Endpoints anônimos de cadastro"; frase de status do plano 28 em "Subagents"); `AgendaFotografo.WebApi/CLAUDE.md` (novo item "Convite do fotógrafo (plano 28)" na seção do autocadastro, com `ResolverPlanoDoCadastroAsync` e seus dois ramos, `MsgConviteIndisponivel`, `PlanoId` ignorado e sem `VitrineCache`; `ConviteFotografo` nos contratos de `Cadastrar` e `CadastrarGoogle`; `Convite={Convite}` no log); `docs/deploy.md` (nota de que `/sign-up/fotografo` é servida pelo `location /` e o `nginx.conf` não muda; `curl -I https://quemclica.com.br/sign-up/fotografo` (esperado 200) na conferência pós-deploy). O `CLAUDE.md` do WebSPA é do `fartec:frontend`.
- Conferido no código real: `AuthController` (`MsgConviteIndisponivel`, `ResolverPlanoDoCadastroAsync`, log com `Convite`) e `CadastroModel`/`CadastroGoogleModel`.
- Desvios do plano: nenhum

## 3. Revisão (revisor)

### Rodada 1 (09/12/2026)

- Veredito: Aprovado, sem ajustes
- Build: dotnet build OK (0 avisos, 0 erros); npm run build OK
- Escopo: `git diff 760acd0` só traz arquivos deste plano (15 modificados + os 4 novos não rastreados: diálogo, `convite-fotografo.ts`, o plano e o desenho); `nginx.conf`, `Program.cs`, Seed, `PlanosPadrao`, validators e migrations sem alteração.

**Pontos fortes**
- Back-end mínimo e fiel ao plano: só a flag `bool ConviteFotografo` nos dois models (`CadastroModel.cs`, `CadastroGoogleModel.cs`) e o método `ResolverPlanoDoCadastroAsync` (`AuthController.cs:619-645`), com o ramo normal idêntico ao código anterior (critérios 1 e 4: JSON sem o campo e o 400 "Este plano não está disponível..." do Gratuito oculto seguem como antes).
- Critério 2 e 3: no convite o plano é lido do banco com `Id == GratuitoId && PLA_ATIVO`, sem `PLA_MOSTRAR_LANDING` e sem `VitrineCache`/`VitrineConsulta`; `PlanoId` do body é ignorado. Tipo `Fotografo` e `TesteAte` nulo continuam derivados de `plano.Id` e de `PlanoTemTeste` (`AuthController.cs:571-580`); CPF/CNPJ obrigatório e válido segue no `CadastroValidator` inalterado. A resolução fica dentro da transação e a falha cai no `catch` com rollback (`AuthController.cs:608-613`).
- Critério 5: `[AllowAnonymous]` + `[EnableRateLimiting("Cadastro")]` mantidos nas duas actions; `Cadastrar`/`CadastrarGoogle` não ganharam nenhuma mensagem que revele e-mail ou documento; a única mensagem nova (`MsgConviteIndisponivel`) só ocorre se o Gratuito faltar (impossível pelo seed e pelas travas do `PlanoController`). O log ganhou só `Convite={Convite}` (booleano), sem e-mail, documento, telefone ou token. A flag não concede privilégio (o Gratuito já é aberto na vitrine).
- Critério 6: rota `sign-up/fotografo` (`app.routes.ts:99`) dentro do bloco do `NoAuthGuard` e antes de `sign-up`; usuário logado vai para a área da própria role.
- Critério 7: no convite a vitrine nunca é chamada (`sign-in.component.ts:243` e `:521`), `trocarPlano()` e `tratarPlanoIndisponivel` ficam inertes, `cadastroPronto` substitui `!planoEscolhido` em `cadastrar()`, `concluirGoogle()`, `aoReceberCredencial()` e nos `[disabled]`/`inert` do HTML; sem `tablist` nem `app-plano-escolhido` (cadastro e etapa do Google); `tabpanel` sem `role` quando não há abas; caixa `role="note"` com ícone e texto, frase grátis e dica do documento. Os três ícones usados existem nos SVGs registrados (`exclamation-triangle` solid, `chat-bubble-left-right` e `clipboard-document` outline). "Voltar para o login" das etapas de código (`voltarAoLogin`) navega a `/sign-in`, então não deixa a pessoa presa no convite.
- Critério 8: fora do convite `planoDoEnvio()` devolve só `{ PlanoId }` (a flag não é enviada); `/sign-up`, `/sign-up?plano=` e `/sign-in` não mudam de comportamento.
- Critério 9: diálogo com link somente leitura, prévia, `<a>` do `wa.me` (`urlWhatsApp` = `encodeURIComponent`, `target="_blank"`, `rel="noopener noreferrer"`), `copiarTexto` chamado direto no clique, aviso em `role="status" aria-live="polite"` sempre presente no DOM, alvos `min-h-[44px]`, `max-width 95vw`, botões empilhados abaixo de `sm`, `break-words` na prévia e `w-full` no campo (sem rolagem horizontal prevista). O texto do WhatsApp deixa o link sozinho numa linha e cita "o mesmo CPF ou CNPJ" (`convite-fotografo.ts:11`). O botão na Equipe fica só na rota do Assinante, com `flex-wrap`.
- Critério 10: texto do `#vazio` da Agenda do fotógrafo conforme o plano (`agenda-fotografo.component.html:6`).
- Critério 11: documentação coerente com o código (raiz, WebApi, WebSPA, `deploy.md` com o `curl -I`); contrato back↔front com o mesmo nome `ConviteFotografo` (PascalCase) nos models C# e TS; sem enum, endpoint ou migration novos.

**Crítico**
Nenhum

**Importante**
Nenhum

**Menor**
1. `convidar-fotografo-dialog.component.html:17`: `<pre aria-labelledby=...>` sem papel semântico; `aria-labelledby` em elemento sem role é ignorado por parte dos leitores de tela. Sugestão: `role="group"` (ou `role="region"`) no `<pre>`, ou trocar por `<div>` com `whitespace-pre-wrap` e `role="group"`. Não bloqueia: o texto é lido de qualquer forma.
2. `membro-index.component.html:20`: `min-h-[44px]` foi adicionado também ao botão "Novo" (mudança visual fora da lista do plano, mas registrada pelo pedreiro e coerente com o alinhamento dos dois botões). Só para ciência do colaborador.
3. `sign-in.component.ts` (`irParaLogin`) usa `queryParamsHandling: 'preserve'`: se o link do convite for aberto com `?redirectURL=` ele é preservado, o que é desejável; nada a corrigir, apenas registro.

**Não verificado**
- Comportamento no navegador (360 px no diálogo e no cadastro, foco inicial do diálogo no campo do link, rolagem horizontal, contraste real da caixa âmbar, abertura do `wa.me` no celular, cópia no Safari do iPhone): só leitura de código e build. Confirmar nos testes do `fartec:testador` ou manualmente.
- Cadastro de ponta a ponta (manual com e sem `EmailLigado`, Google, e-mail e CPF/CNPJ repetidos, Gratuito fora da vitrine, 429 do rate limit): conferido por leitura do fluxo, sem executar contra a API/banco.
- `dotnet build` rodou rápido (build incremental com a API em execução); sem avisos nem erros.
- Existência de dados reais: que o plano Gratuito esteja ativo no banco depende do seed e das migrations já aplicadas (informado no plano, não verificado no banco).

## 4. Testes (testador)

Não executado: dispensado pelo colaborador (ele testa no navegador). Pontos para ele conferir: `/sign-up/fotografo` no cadastro manual (com e sem e-mail ligado) e pelo Google; botão "Convidar fotógrafo" na Equipe (copiar, WhatsApp, 360 px); fotógrafo criado pelo convite vendo a escala de um membro com o mesmo CPF/CNPJ.


