# 27 - Tipo de plano e upgrade do Gratuito

- Data: 04/12/2026
- Commit de partida: 5de968b
- Status: Concluído (revisão rodada 1 aprovada sem ajustes, 4 Menores; testes no navegador feitos pelo colaborador)
- Desenho aprovado: `docs/superpowers/specs/2026-12-04-tipo-de-plano-e-upgrade-do-gratuito-design.md`

## 1. Plano (engenheiro)

### Objetivo
O plano Gratuito não é um produto à venda: serve para o organizador mandar o evento a um fotógrafo da equipe, que acessa sem pagar. Mesmo assim, a conta Gratuito pode virar porta de entrada para o plano de fotógrafo: os módulos que o Admin marcar no Gratuito aparecem no menu com cadeado (sem liberar o uso) e, ao clicar, um modal de venda oferece os planos **Individuais**, com troca na hora (a conta vira Assinante, ganha o teste grátis conforme `TesteGratis.PlanoTemTeste` e entra de novo). O plano ganha um **tipo** (Individual ou Organizador). Há uma migration (`PLA_TIPO`). Sem cobrança.

### Decisões do colaborador (fechadas)
| # | Assunto | Decisão |
|---|---|---|
| D1 | Tipo | Enum `TipoPlano`: Individual (1), Organizador (2), coluna nova em `PLANOS`. Gratuito e "Fotógrafo pago" = Individual; "Organizador completo" = Organizador; travado em Individual no Gratuito. O Admin escolhe na ficha e vê na lista |
| D2 | Módulos do Gratuito | Marcados na ficha = "aparece no menu com cadeado", sem liberar uso (Financeiro continua `[Authorize(Roles = Assinante)]`, 403) |
| D3 | Modal | Planos ativos, Individuais, fora o Gratuito e marcados "Mostrar na landing" (uma chave só). Cada um mostra valor, dias grátis e itens. **Sem destacar** o plano que inclui o módulo clicado |
| D4 | Troca | Endpoint da própria conta Gratuito: `ASS_TIPO = 1`, `ASS_PLANO_ID`, `ASS_TESTE_ATE` por `PlanoTemTeste`, role `Fotografo` -> `Assinante`, sessão derrubada, novo login |
| D5 | Fora | Cobrança, voltar ao Gratuito sozinho (só Admin), planos Organizador no modal, liberar uso de módulo no Gratuito |
| D6 | Seed | **Não** liga módulos: o Admin liga o Financeiro no "Fotógrafo pago" e marca os cadeados no Gratuito pela tela |
| D7 | Textos de venda | No código do SPA (`MODULO_PLANO_VENDA`), com texto genérico para módulo novo |
| D8 | Menu | **Todos** os módulos marcados no Gratuito viram item com cadeado |
| D9 | E-mail na troca | Não sai e-mail de boas-vindas ao virar plano pago (fora desta entrega) |
| D10 | Numeração e e-mail diário | Este plano é o 27. O **e-mail diário de lembretes foi descartado** (04/12/2026); a ideia futura é integrar o **WhatsApp**, sem número. Na documentação, o item "27. E-mail diário de lembretes" do `CLAUDE.md` da raiz vira "Integração com WhatsApp (ideia futura, sem número; substitui o e-mail diário de lembretes)" e as menções de "e-mail de lembretes, módulo 27" no `CLAUDE.md` da WebApi (l. 138, 153 e 255) são ajustadas (o ponto de reuso `PendenciaConsultas` passa a servir "avisos e futuras notificações") |

### Calls do engenheiro (a conferir na aprovação)
1. **`UpgradePlanoController`** novo (`api/UpgradePlano/*`, `[Authorize(Roles = Fotografo)]`): não cabe no `PlanoController` (Admin) nem no `AssinanteController` (Admin) nem no `Auth` (já grande).
2. **A lista do modal reaproveita o `VitrineCache`** guardando um registro interno `VitrineEntrada(PlanoVitrineItem Item, TipoPlano Tipo)`. `Plano/Vitrine` (anônimo) continua devolvendo o mesmo JSON (o tipo não sai); o upgrade devolve só os Individuais não-Gratuito. **`Trocar` reconfere tudo no banco**, nunca no cache.
3. **Módulos com cadeado em endpoint próprio** (`GET UpgradePlano/Modulos` + `ModulosAcesso.ObterCadeadosAsync`), sem mexer em `Auth/Modulos`, `ModuloPlanoFilter`, `SessaoUsuarioCache` nem nos métodos que decidem o acesso.
4. **Planos existentes sem tipo**: a migration só faz `AddColumn PLA_TIPO int not null` (default 0 gerado pelo EF). O Seed trata só linha com `PLA_TIPO = 0`: Gratuito e Fotógrafo pago = Individual (pelo Id), os demais = Organizador; plano já tipado nunca é reescrito (exceto o Gratuito, sempre Individual).
5. **Extração `Services/Assinantes/AssinantePlanoTroca`** (scoped): o trecho "passar a conta para plano com `ASS_TIPO = 1`" (grava tipo e plano, troca a role por `UserManager`, cria tipos de evento padrão se a conta não tiver nenhum) sai do `AssinanteController.AlterarPlano`, com comportamento idêntico, e é usado também pelo `Trocar`.
6. **Volta ao login com aviso por `sessionStorage`** (`agf_plano_alterado`), não por URL.

### Referência no projeto
Back-end: `Domain/Entities/Plano.cs`, `Domain/Constants/PlanosPadrao.cs`, `Infra.Data/Mapping/PlanoMap.cs` (molde `PLA_RECORRENCIA`), `Domain/Enums/RecorrenciaPlano.cs`, migration `20261126234850_Planos.cs`; `WebApi/Controllers/PlanoController.cs` (`Listar`, `Obter`, `Criar`, `Atualizar`, `MontarModelAsync`, `Aplicar`, guardas do Gratuito), `Models/Planos/*`, `Validators/Plano/PlanoValidator.cs`; `Services/Planos/` (`VitrineCache`, `VitrineConsulta`, `ModulosAcesso`, `PlanoModulosCache`); `Controllers/AssinanteController.cs` (`AlterarPlano`, `TrocarRoleAsync`), `Services/Assinantes/` (`TesteGratis`, `AssinanteCadastro`); `Controllers/AuthController.cs` (`CriarAutocadastroAsync`, `Modulos`, `TesteGratis`); `Services/Security/SessaoUsuarioCache.cs`; `Services/CurrentUser/FotografoEscopo.cs`; `Seed.cs`; `Setup.cs`. Vínculo por documento (só conferir): `Services/Escalas/EscalaFotografoConsultas.cs`, `Controllers/EscalaCoordenadorController.cs`.

SPA (`AgendaFotografo.WebSPA/src/app`): `core/navigation/menu.data.ts` e `navigation.service.ts`, `core/services/plano-modulo.service.ts` (molde do estado), `app.resolvers.ts`, `core/auth/auth.service.ts` e `auth.interceptor.ts`, `modules/assinante/nao-disponivel/`, `modules/auth/sign-in/planos-dialog/` e `plano-escolhido/`, `utils/plano-vitrine.ts`, `models/DTOs/responses/VitrinePlano.ts`, `services/plano.service.ts`, `models/enums/ModuloPlano.ts`, `modules/admin/planos/{plano-details,plano-index,modulos-plano}/`, `models/entities/Plano.ts`, `models/enums/RecorrenciaPlano.ts`, `environments/*.ts`, `modules/auth/sign-in/sign-in.component.*`.

Passo 0 (mapeamento): não se aplica (CLAUDE.md existem; não há app Flutter).

### Back-end (`fartec:backend`; cada etapa termina com `dotnet build` sem erros; **não aplicar migration no banco**)

**Etapa 1: tipo do plano, migration e seed**
- `Domain/Enums/TipoPlano.cs`: `Individual = 1`, `Organizador = 2` (o 0 não é membro; é só o valor de transição da migration).
- `Plano.PLA_TIPO` (inicializador C# `Organizador`); `PlanoMap`: `IsRequired().HasConversion<int>()`.
- Migration `PlanoTipo` (pela `EfDbContextFactory`, sem acessar o banco): **só** `AddColumn PLA_TIPO`. Se o arquivo trouxer outra alteração, parar e relatar. Fica depois de `Planos` e `Candidaturas` (ainda não aplicadas).
- `Seed.GarantirPlanosPadraoAsync` (idempotente, um `SaveChanges`, log só de quantidades): `AdicionarPlano` recebe o tipo; passo novo para `PLA_TIPO == 0` e correção do Gratuito. O Seed **não** muda módulos de nenhum plano (D6).

**Etapa 2: `PlanoController` e modelos**
- `PlanoModel` e `PlanoListItem` ganham `PLA_TIPO`; `Listar`, `MontarModelAsync` e `Aplicar` preenchem/gravam.
- `PlanoValidator`: tipo fora do enum = 400 "Tipo do plano inválido". Gratuito com tipo diferente de Individual = 400 "O plano Gratuito é sempre do tipo Individual.".
- **Os `Modulos` do Gratuito deixam de ser descartados**: sai o `model.Modulos.Clear()` de `Atualizar`; `MontarModelAsync` devolve os módulos do Gratuito; `PlanoModulosCache.Invalidar` e `VitrineCache.Invalidar` já rodam. Atualizar os comentários ("sem módulos" deixa de valer).
- Excluir, Inativar e demais guardas (Gratuito, plano do autocadastro) não mudam.

**Etapa 3: lista do upgrade, cadeados e extração da troca**
- `VitrineCache`/`VitrineConsulta`: `VitrineEntrada`; `ListarAsync` segue devolvendo `PlanoVitrineItem` (JSON público idêntico); novo `ListarIndividuaisAsync`.
- `ModulosAcesso.ObterCadeadosAsync(ct)`: só para a role `Fotografo` com `PlanoId == GratuitoId`; devolve nome do plano e módulos (`PlanoModulosCache`, só valores do enum); outra role = vazio. Método separado; `ModuloPlanoFilter` não o chama. Marcar módulo no Gratuito não libera nada (`LiberadoParaAssinanteAsync` e `AssinantesComModulo` exigem `ASS_TIPO = 1`).
- `Services/Assinantes/AssinantePlanoTroca.PassarParaPlanoComContaAsync(...)`, registrado em `Setup.cs`; `AssinanteController.AlterarPlano` passa a usá-lo no ramo "outro plano", sem mudar mensagens nem o ramo Gratuito.

**Etapa 4: `UpgradePlanoController`**
- `GET Planos` -> `PlanoVitrineItem[]` (`no-store`; sem log por chamada).
- `GET Modulos` -> `{ PlanoNome, ModulosComCadeado: ModuloPlano[] }` (`no-store`).
- `POST Trocar` `{ PlanoId }` -> `{ PlanoNome, DiasGratis }`. Uma transação; `AssinanteSemVinculoException` -> 403 `AssinanteEscopo.MensagemSemVinculo`. Ordem: (1) `PlanoId` vazio = 400 "Escolha o plano."; (2) conta por `FotografoEscopo.ObterContaAsync` (tenant do banco), exige `ASS_TIPO == Fotografo` e `ASS_PLANO_ID == GratuitoId`, senão 400 "Sua conta não está no plano Gratuito."; (3) plano lido no banco: `Ativo && MostrarLanding && Tipo == Individual && Id != GratuitoId`, senão 400 "Este plano não está disponível. Escolha outro plano."; (4) usuários da conta, sem usuário = 400 "Assinante sem usuário de acesso."; (5) `AssinantePlanoTroca`, depois `ASS_TESTE_ATE` = `CalcularTesteAte` se `PlanoTemTeste`, senão nulo; commit; (6) **só depois do commit**, `SessaoUsuarioCache.Invalidar` para cada usuário; (7) log só com `AssinanteId`, `PlanoId`, `ComTeste` (nunca documento, e-mail, nome ou telefone). `ASS_CPF_CNPJ` intocado (a conta continua vendo os eventos escalados). Sem e-mail (D9).

### Front-end (`fartec:frontend`; cada etapa termina com `npm run build` sem erros)

**Etapa 5: Admin**
- `models/enums/TipoPlano.ts` (rótulos e lista para o select); `Plano.PLA_TIPO` e `PlanoListItem.PLA_TIPO`.
- `plano-details`: select "Tipo" (obrigatório; dica "Individual: plano de fotógrafo, oferecido na conta Gratuito. Organizador: plano de quem coordena equipes."); no Gratuito, travado em Individual.
- `plano-details` e `modulos-plano`: no Gratuito volta o `app-modulos-plano` com `@Input() modoVitrine` (sem "Sempre liberados"; título "Módulos no menu do Gratuito (com cadeado)"; selo "N de M no menu"; texto fixo "Os módulos marcados aparecem no menu da conta Gratuito com cadeado e levam à oferta dos planos Individuais. Marcar não libera o uso."). O body do Gratuito envia os módulos com `PLM_TEXTO_LANDING: null`.
- `plano-index`: coluna "Tipo" (chip; no celular desce abaixo do nome); a coluna Módulos do Gratuito passa a "N no menu".

**Etapa 6: conta Gratuito (menu com cadeado e modal)**
- Environments (os dois): `UpgradePlano: { planos, modulos, trocar }`; models `ModulosCadeado`, `TrocarPlanoModel`, `TrocarPlanoResponse`; a lista do modal reutiliza `VitrinePlano`.
- `core/services/upgrade-plano.service.ts` (molde do `PlanoModuloService`): `modulosComCadeado` (signal), `alterado$`, `Carregar`, `GarantirCarregado`, `Limpar` (no `signOut`), `Planos`, `Trocar`, `AbrirModal(modulo)`. Falha ao carregar = lista vazia, nunca bloqueia.
- `app.resolvers.ts`: para `Fotografo`, `GarantirCarregado()` antes do `navigation.get()`. `NavigationService`: depois de Agenda e Vagas, um item por módulo com cadeado (ordem do enum): ícone `heroicons_outline:lock-closed`, título esmaecido, tooltip "Disponível nos planos pagos", **sem `link`**, `function` = `AbrirModal(modulo)`. Conferir foco e teclado no menu horizontal e na gaveta do celular (a gaveta fecha ao abrir o modal).
- `modules/fotografo/upgrade-plano-dialog/` (MatDialog, 720 px, `maxWidth 95vw`, rolagem interna, foco no título, `aria-labelledby`), com os estados: carregando (esqueleto), lista (cartões: nome, "Recomendado" se `PLA_DESTAQUE`, valor + sufixo, "N dias grátis", descrição, itens com check, botão "Escolher este plano"; 1 coluna no celular, 2 a partir de `sm`; botões de 44 px), confirmação (mesmo modal: "Você vai passar para o plano <Nome>. Para ativar, o sistema vai pedir que você entre de novo. Seus eventos escalados continuam aparecendo. Voltar ao Gratuito depois só é possível pelo atendimento do quemclica."; botões "Voltar" e "Confirmar troca"), salvando (spinner; botões desabilitados), concluído ("Pronto! Você agora está no plano <Nome>. Entre de novo para começar a usar."; só "Entrar de novo"; ESC e clique fora também levam ao login), vazio ("No momento não há plano disponível para troca. Tente de novo mais tarde."), erro ao carregar ("Não foi possível carregar os planos." + "Tentar de novo"). O 400 "Este plano não está disponível..." recarrega a lista; outros 400 mostram o texto da API.
- Textos de venda em `MODULO_PLANO_VENDA` (ao lado de `MODULO_PLANO_ROTULO` e `MODULO_PLANO_ICONE`; genérico "Recurso disponível nos planos pagos do quemclica." para módulo sem texto): título "Desbloqueie o <Módulo>", subtítulo "Esse recurso é dos planos pagos do quemclica.", bloco comum "No plano pago você continua vendo os eventos em que foi escalado e passa a criar e organizar os seus: agenda, equipe, pendências e organizadores. Veja abaixo o que cada plano inclui."; por módulo: Início (painel com os números do mês), Visão da semana (semana inteira, quem está livre e quem está em conflito), Link público (ficha do evento por link com código de 4 números), Avisos (o sino avisa o que pede atenção), Assistente (cole a mensagem do WhatsApp ou envie o flyer e o evento é montado para conferir), Financeiro (receitas, despesas e gastos fixos que viram despesa sozinhos todo mês), Candidaturas (vagas nos eventos: a equipe se candidata e você escala). Sem preço escrito no texto: valor e dias vêm da API.

**Etapa 7: voltar ao login**
- No sucesso, o modal grava `sessionStorage['agf_plano_alterado'] = <PlanoNome>` e, ao fechar, chama `AuthService.signOut()` e navega para `/sign-in`. Se um 401 de uma requisição em andamento chegar antes, o interceptor faz `signOut` e `reload`; por isso o aviso vem do `sessionStorage`.
- `sign-in`: ao abrir, lê e apaga a chave e mostra o aviso de sucesso "Plano alterado para <Nome>. Entre de novo para usar o novo plano.". Depois do login, o `Role` `Assinante` leva à rota inicial por `getRotaInicial` e o aviso do teste grátis aparece pelo `Auth/TesteGratis`.

### Contrato back <-> front
- `PLA_TIPO` (1 Individual, 2 Organizador) em `PlanoModel` (entrada e saída), `PlanoListItem`, `Plano/Criar` e `Plano/Atualizar`. `Plano/Vitrine` **não muda**.
- `GET api/UpgradePlano/Planos` (só `Fotografo`, `no-store`) -> `PlanoVitrineItem[]` (mesmo formato da vitrine, `Gratuito` sempre falso).
- `GET api/UpgradePlano/Modulos` (só `Fotografo`, `no-store`) -> `{ PlanoNome: string | null, ModulosComCadeado: number[] }`.
- `POST api/UpgradePlano/Trocar` `{ PlanoId }` -> `{ PlanoNome, DiasGratis: number | null }`. 400 em texto: "Escolha o plano.", "Sua conta não está no plano Gratuito.", "Este plano não está disponível. Escolha outro plano.", "Assinante sem usuário de acesso."; 403 de vínculo; 401 sem login; 403 para Admin e Assinante pela role.
- 400 novos em `Plano/Atualizar`: "O plano Gratuito é sempre do tipo Individual." e "Tipo do plano inválido". `TipoPlano` com os mesmos números no C# e no SPA.

### Documentação (etapa 8)
- `CLAUDE.md` da raiz: modelo de acesso e "Planos e módulos" (tipo do plano; módulos do Gratuito = cadeado, não liberam; upgrade pela própria conta; "O Gratuito não tem módulos" sai); "Perfis"; item 27 da lista de módulos vira este plano e o item do e-mail diário vira "Integração com WhatsApp (ideia futura, sem número)"; frase de status em "Subagents".
- `AgendaFotografo.WebApi/CLAUDE.md`: `UpgradePlanoController`, "Planos e módulos" (`PLA_TIPO`, `Atualizar` do Gratuito com módulos, `ObterCadeadosAsync`, `VitrineEntrada`, Seed), nova seção do `Trocar`, e as menções de "e-mail de lembretes, módulo 27" (l. 138, 153, 255).
- `AgendaFotografo.Infra.Data/CLAUDE.md`: `PLA_TIPO`, migration `PlanoTipo`, enum `TipoPlano`.
- `AgendaFotografo.WebSPA/CLAUDE.md`: seção do Fotógrafo (menu com cadeado, modal, fluxo de saída e aviso), Planos (Admin), navegação.
- Planos 24 e 26: nota datada de que os módulos do Gratuito deixaram de ser ignorados (viram cadeado).

### Divisão em etapas e revisão
Back 1 -> Back 2 -> Front 5 -> Back 3 -> Back 4 -> Front 6 -> Front 7 -> documentação. Revisão em duas partes: **A** = etapas 1, 2 e 5; **B** = etapas 3, 4, 6 e 7. Uma linha de progresso ao colaborador entre as etapas.

### Critérios de pronto (verificáveis no código)
1. `dotnet build` e `npm run build` sem erros e sem avisos; **uma** migration nova (`PlanoTipo`), só `AddColumn PLA_TIPO`; nada aplicado no banco.
2. `Plano/Vitrine` devolve o mesmo JSON de antes; o tipo só existe no registro interno.
3. `UpgradePlano/Planos` só tem planos ativos, na landing, Individuais e não Gratuito; `Trocar` reconfere no banco e nunca usa o `VitrineCache`.
4. `Trocar`: tenant só pelo `FotografoEscopo`; transação única; tipo, plano, teste e role consistentes; tipos de evento padrão criados se a conta não tiver; `SessaoUsuarioCache.Invalidar` só depois do commit; log sem dados pessoais; `ASS_CPF_CNPJ` intocado.
5. Invariante `ASS_TIPO = 2` se e somente se `ASS_PLANO_ID = GratuitoId` vale nos 4 pontos que gravam (`AssinanteCadastro.CriarAsync`, `AlterarPlano`, `Trocar`, Seed); `AlterarPlano` se comporta como antes.
6. Marcar módulo no Gratuito não libera nada: `ModulosAcesso.ObterAsync`/`ObterParaUsuarioAsync`/`LiberadoAsync`/`LiberadoParaAssinanteAsync`/`AssinantesComModulo`, `ModuloPlanoFilter`, `SessaoUsuarioCache` e `Auth/Modulos` inalterados; os controllers do Financeiro seguem `[Authorize(Roles = Assinante)]`.
7. Gratuito: tipo travado na API e na tela; módulos aceitos e gravados; valor 0, sem excluir e sem inativar. Plano já tipado nunca é reescrito pelo Seed (exceto o Gratuito).
8. O menu do `Assinante` não muda; o do `Fotografo` ganha itens só para os módulos marcados no Gratuito, sem `link`, que abrem o modal.
9. Modal com os 6 estados, foco, rótulos acessíveis, botões de 44 px e uso em 360 px sem rolar na horizontal; confirmação antes de `Trocar`; depois do sucesso, o botão e o fechar levam ao `/sign-in` com o aviso (chave apagada ao ser lida).
10. A conta que vira Assinante continua listada por `EscalaCoordenadorController` (o vínculo usa o documento da conta e não olha o `ASS_TIPO`).
11. Nenhuma credencial, documento, e-mail ou telefone em log, CLAUDE.md ou resposta.

### Riscos
1. **Valor R$ 0 (D8 do plano 26)**: enquanto o "Fotógrafo pago" estiver com valor 0, o modal mostra "Grátis" e a troca não dá teste. Ajustar o valor pela tela antes de publicar.
2. **Teste grátis repetido**: sem cobrança, o plano pago sai grátis por 15 dias (risco aceito). Se o Admin devolver a conta ao Gratuito, `AlterarPlano` zera `ASS_TESTE_ATE` e uma nova troca dá outro teste.
3. **Cache de 30 s** (`SessaoUsuarioCache`, `PlanoModulosCache`): módulo marcado ou desmarcado no Gratuito leva até 30 s para chegar à API e vale no SPA no próximo F5. A vitrine tem cache de 60 s, invalidado pelas escritas; o `Trocar` não depende dele.
4. **Invariante `ASS_TIPO` x `GratuitoId`**: `Trocar` grava tipo, plano e role juntos, em transação; a guarda 400 cobre estado inconsistente.
5. **Ordem das migrations**: `Planos` (26/11) e `Candidaturas` (01/12) ainda não foram aplicadas; `PlanoTipo` vem depois. A primeira subida aplica as três em ordem e o Seed define os tipos na mesma subida (quando o colaborador decidir subir a API).
6. **Sessão e 401**: depois do commit, requisições em andamento recebem 401 e o interceptor dá `reload`; por isso o aviso vem do `sessionStorage`. Quem entra só pelo Google entra pelo Google de novo.
7. Aba aberta com o bundle antigo manda `PLA_TIPO` 0 e recebe "Tipo do plano inválido" até recarregar.
8. Cadeado em módulo sem tela para o Fotógrafo (Avisos, Assistente, Link público, Candidaturas) é só vitrine; o texto de venda explica o recurso.
9. Nada impede o Admin de pôr o "Organizador completo" como Individual (ele passaria a aparecer no modal) nem de usar `Assinante/Criar`/`AlterarPlano` com qualquer plano: o tipo é só classificação para a oferta, sem guarda nesta entrega.
10. Uma só instância da API (caches e contadores em memória).

### Depois da implantação (Admin, pela tela; não é código)
Ajustar valor, recorrência e "Mostrar na landing" do "Fotógrafo pago" (nasceu com valor 0); ligar o Financeiro (e o que mais valer) nele; marcar no Gratuito os módulos que devem aparecer com cadeado.

### Fora do escopo
Cobrança, gateway, checkout e bloqueio por vencimento; voltar ao Gratuito sozinho; planos Organizador no modal; liberar uso de módulo no Gratuito; e-mail de boas-vindas no upgrade; destaque no modal do plano que inclui o módulo clicado; textos de venda editáveis pelo Admin; tipo na vitrine pública ou no diálogo "Alterar plano"; filtro por tipo na lista de planos; guarda de tipo no plano do autocadastro; troca entre planos pagos pelo próprio usuário; integração com WhatsApp (ideia futura).

### Verificação ponta a ponta (depois de construído)
- `dotnet build` e `npm run build` limpos; `git diff --stat` mostra só os arquivos do plano.
- Revisão pelo `fartec:revisor` (partes A e B) e, se o colaborador quiser, testes no navegador pelo `fartec:testador` com: Admin (criar plano com tipo, travar Gratuito em Individual, marcar Financeiro no Gratuito), conta Gratuito (menu com cadeado, modal, troca, novo login, eventos escalados continuam aparecendo) e Assinante/Admin recebendo 403 em `UpgradePlano/*`. Os testes dependem de aplicar as migrations `Planos`, `Candidaturas` e `PlanoTipo` no banco (decisão do colaborador).

## 2. Execução (pedreiros)

### Back-end, etapa 1
- Arquivos criados/alterados: `AgendaFotografo.Domain/Enums/TipoPlano.cs` (novo); `AgendaFotografo.Domain/Entities/Plano.cs` (`PLA_TIPO`, inicializador `Organizador`); `AgendaFotografo.Infra.Data/Mapping/PlanoMap.cs` (`IsRequired().HasConversion<int>()`); `AgendaFotografo.Infra.Data/Migrations/20261204231427_PlanoTipo.cs`, `.Designer.cs` e `EfDbContextModelSnapshot.cs`; `AgendaFotografo.WebApi/Seed.cs` (`AdicionarPlano` com o tipo, passo para `PLA_TIPO == 0` e correção do Gratuito, log só com quantidades, um `SaveChanges`); `AgendaFotografo.Infra.Data/CLAUDE.md`.
- Endpoints: nenhum nesta etapa.
- Migration: `PlanoTipo` (só `AddColumn PLA_TIPO int not null` em `PLANOS`, default 0 do EF; `Down` só remove a coluna; snapshot sem outra divergência). Não aplicada no banco.
- Desvios do plano: nenhum. `dotnet build` da solução: 0 erros, 0 avisos.

### Back-end, etapa 2
- Arquivos alterados: `AgendaFotografo.WebApi/Controllers/PlanoController.cs`, `Models/Planos/PlanoModel.cs`, `Models/Planos/PlanoListItem.cs`, `Validators/Plano/PlanoValidator.cs`.
- Endpoints: sem rota nova. `Plano/Listar` e `Plano/Obter` passam a devolver `PLA_TIPO`; `Plano/Criar` e `Plano/Atualizar` passam a receber e gravar `PLA_TIPO`.
- Migration: nenhuma.
- Validação: `PLA_TIPO` fora do enum (inclusive 0 e campo ausente) = 400 "Tipo do plano inválido"; no `Atualizar`, Gratuito com tipo diferente de Individual = 400 "O plano Gratuito é sempre do tipo Individual." (constante `MsgGratuitoTipo`, ao lado de `MsgGratuitoValor`).
- Módulos do Gratuito: removido o `model.Modulos.Clear()` do `Atualizar`; a sincronização e o `MontarModelAsync` valem para todos os planos. `PlanoModulosCache.Invalidar(plano.Id)` e `VitrineCache.Invalidar()` já rodam depois do commit (conferido). Comentários da classe, do `Atualizar` e do `PlanoModel` atualizados.
- Desvios do plano: nenhum. `PlanoModel.PLA_TIPO` não tem valor inicial (default 0) de propósito, para o bundle antigo sem o campo receber "Tipo do plano inválido" (risco 7). `dotnet build` da solução: 0 erros, 0 avisos.

### Front-end, etapa 5 (Admin)
- Arquivos criados/alterados (em `AgendaFotografo.WebSPA/src/app`): `models/enums/TipoPlano.ts` (novo: `TipoPlano`, `TIPO_PLANO_ROTULO`, `TIPO_PLANO`); `models/entities/Plano.ts` e `models/DTOs/responses/PlanoListItem.ts` (`PLA_TIPO`); `modules/admin/planos/plano-details/` (ts e html); `modules/admin/planos/modulos-plano/` (ts e html, `@Input() modoVitrine`); `modules/admin/planos/plano-index/` (ts e html).
- Ficha: select "Tipo" obrigatório ao lado de Valor e Recorrência (3 colunas a partir de `sm`, 1 coluna no celular; os três campos com `subscriptSizing="dynamic"`), sem valor padrão no Novo, com a dica numa linha própria (`aria-describedby`). No Gratuito o controle fica desabilitado em Individual por `aplicarTravas` (entra no `getRawValue`; o body envia sempre `PLA_TIPO = 1`) e a dica vira "O plano Gratuito é sempre Individual.".
- Módulos: a nota "os módulos não se aplicam" saiu; o `app-modulos-plano` aparece também no Gratuito com `modoVitrine` (título "Módulos no menu do Gratuito (com cadeado)", selo "N de M no menu", status "Com cadeado no menu" / "Fora do menu", `aria-label` "Mostrar no menu com cadeado: <Módulo>", nota fixa de que marcar não libera o uso, sem o bloco "Sempre liberados"). O body do Gratuito envia os módulos marcados com `PLM_TEXTO_LANDING: null`; os textos da vitrine continuam sem uso no Gratuito.
- Lista: coluna "Tipo" (chip; abaixo de `sm` a coluna some e "Tipo: ..." desce para baixo do nome, como o valor); a coluna Módulos do Gratuito mostra "N no menu".
- Desvios do plano: nenhum. `npm run build`: sem erros e sem avisos. Não testado no navegador (a API não foi iniciada). O texto de apoio da ficha do Gratuito ("Quem cria a conta grátis... não tem valor...") não foi alterado; a etapa 8 (CLAUDE.md do SPA) segue pendente.

### Back-end, etapa 3
- Arquivos criados/alterados (em `AgendaFotografo.WebApi`): `Services/Planos/VitrineCache.cs` (novo registro `VitrineEntrada(PlanoVitrineItem Item, TipoPlano Tipo)`; o cache guarda `IReadOnlyList<VitrineEntrada>`, geração mantida); `Services/Planos/VitrineConsulta.cs` (carrega `PLA_TIPO`; `ListarAsync` devolve só os `Item`; novo `ListarIndividuaisAsync`); `Services/Planos/ModulosAcesso.cs` (novo `ObterCadeadosAsync`); `Services/Assinantes/AssinantePlanoTroca.cs` (novo); `Controllers/AssinanteController.cs` (`AlterarPlano` usa o serviço; o `TrocarRoleAsync` privado saiu); `Setup.cs` (`AddScoped<AssinantePlanoTroca>`).
- Assinaturas: `Task<IReadOnlyList<PlanoVitrineItem>> VitrineConsulta.ListarIndividuaisAsync(CancellationToken)`; `Task<ModulosUsuario> ModulosAcesso.ObterCadeadosAsync(CancellationToken)` (`PlanoNome` e `Modulos`; vazio fora de Fotografo no Gratuito); `Task AssinantePlanoTroca.PassarParaPlanoComContaAsync(Assinante assinante, IEnumerable<Usuario> usuarios, Plano plano, CancellationToken)` (não salva, não faz commit, não invalida sessão, não mexe em `ASS_TESTE_ATE`; plano Gratuito = `InvalidOperationException`) e `Task AssinantePlanoTroca.TrocarRoleAsync(Usuario, string roleAntiga, string roleNova)` (público, também usado pelo ramo Gratuito do `AlterarPlano`).
- Endpoints: nenhum novo. `Plano/Vitrine` inalterado (mesmo `PlanoVitrineItem`, sem campo novo). `AlterarPlano` com o mesmo comportamento e as mesmas mensagens.
- Migration: nenhuma.
- Desvios do plano: nenhum. `dotnet build` da solução: 0 erros, 0 avisos.

### Back-end, etapa 4
- Arquivos criados (em `AgendaFotografo.WebApi`): `Controllers/UpgradePlanoController.cs`; `Models/UpgradePlano/TrocarPlanoModel.cs`, `TrocarPlanoResponse.cs` e `ModulosCadeadoResponse.cs`. Nenhum arquivo existente alterado.
- Endpoints: `GET api/UpgradePlano/Planos`, `GET api/UpgradePlano/Modulos`, `POST api/UpgradePlano/Trocar` (classe com `[Authorize(Roles = Fotografo)]`; toda resposta `no-store` por `OnActionExecuting`, como o `EscalaController`).
- `Trocar`: uma transação; ordem 1 `PlanoId` vazio, 2 conta por `FotografoEscopo` + `ASS_TIPO`/`ASS_PLANO_ID` do Gratuito, 3 plano lido no banco (`Ativo`, `MostrarLanding`, `Individual`, não Gratuito), 4 usuários da conta, 5 `AssinantePlanoTroca` + `ASS_TESTE_ATE` por `PlanoTemTeste` + `SaveChanges` + commit, 6 `SessaoUsuarioCache.Invalidar` só depois do commit, 7 log só com `AssinanteId`, `PlanoId` e `ComTeste`. `ASS_CPF_CNPJ` intocado; sem e-mail.
- Migration: nenhuma.
- Desvios do plano: nenhum. Sem validator para o `TrocarPlanoModel` (campo único, regra "Escolha o plano." no controller como no `AlterarPlano`). `dotnet build` da solução: 0 erros, 0 avisos.

### Front-end, etapa 6 (conta Gratuito: menu com cadeado e modal)
- Arquivos criados/alterados (em `AgendaFotografo.WebSPA/src`): `environments/environment.ts` e `environment.prod.ts` (`UpgradePlano.planos/modulos/trocar`); `app/models/DTOs/responses/ModulosCadeado.ts`, `.../requests/TrocarPlanoModel.ts`, `.../responses/TrocarPlanoResponse.ts` (novos); `app/models/enums/ModuloPlano.ts` (`MODULO_PLANO_VENDA`, `MODULO_PLANO_VENDA_GENERICO`, `rotuloDoModulo`, `textoVendaModulo`); `app/core/services/upgrade-plano.service.ts` (novo); `app/core/auth/auth.service.ts` (`Limpar()` no `signOut`); `app/app.resolvers.ts`; `app/core/navigation/navigation.service.ts`; `app/modules/fotografo/upgrade-plano-dialog/` (ts e html, novos); `app/modules/shared/directives/menu-cadeado-acessivel.directive.ts` (novo); `app/layout/layouts/horizontal/modern/modern.component.{ts,html}`; `styles/styles.scss` (visual do item com cadeado).
- Menu: depois de Agenda e Vagas, um item por módulo marcado no Gratuito (ordem do enum), ícone `lock-closed`, título esmaecido (#78716C, 4,8:1; na gaveta #D6BFAE), tooltip "Disponível nos planos pagos", sem `link`, `function` = `AbrirModal`. O menu do Assinante não mudou. O `UpgradePlanoService` fecha a gaveta do celular antes de abrir o modal.
- Teclado: o Fuse renderiza o item com `function` e sem `link` como `<div>` sem foco (nos dois menus). Sem editar `src/@fuse`, a diretiva `appMenuCadeadoAcessivel` (no horizontal e na gaveta) dá `tabindex="0"`, `role="button"` e `aria-label` só aos itens `.menu-cadeado-item` e converte Enter/Espaço em clique; foco visível por CSS.
- Modal (720 px, `maxWidth 95vw`, rolagem interna, foco no título a cada estado, `aria-labelledby`, carregado sob demanda): carregando (esqueleto com `role="status"`), lista (1 coluna no celular, 2 a partir de `sm`; botões de 44 px), confirmação, salvando (spinner; Voltar, Confirmar e fechar desabilitados e `disableClose` ligado), concluído, vazio e erro (`role="alert"`, "Tentar de novo"). O 400 "Este plano não está disponível. Escolha outro plano." recarrega a lista e volta a ela com a mensagem; outro 400 mostra o texto da API na confirmação. Sem preço em texto.
- Desvios do plano: nenhum. Observação: os itens do menu horizontal com `link` (os que já existiam) também são `<div>` sem foco no Fuse; não foi alterado (fora do escopo). `npm run build`: sem erros e sem avisos. Não testado no navegador (a API não foi iniciada).

### Front-end, etapa 7 (voltar ao login)
- Arquivos criados/alterados: `app/core/auth/plano-alterado.ts` (novo; constante `CHAVE_PLANO_ALTERADO = 'agf_plano_alterado'`); `app/modules/fotografo/upgrade-plano-dialog/upgrade-plano-dialog.component.ts` (grava a chave no sucesso; no `afterClosed` do estado concluído chama `AuthService.signOut()` e navega para `/sign-in`, sem esperar o 401; vale para o botão "Entrar de novo", ESC e clique fora); `app/modules/auth/sign-in/sign-in.component.{ts,html}` (lê e apaga a chave ao abrir e mostra, acima do formulário, "Plano alterado para <Nome>. Entre de novo para usar o novo plano."; o aviso some ao iniciar o login e só aparece na etapa das abas).
- Se um 401 de requisição em andamento chegar antes, o interceptor existente faz `signOut` e `reload`; o aviso sobrevive porque vem do `sessionStorage`. Depois do login, o `Assinante` segue pelo `getRotaInicial` e o aviso do teste grátis pelo `Auth/TesteGratis` (nada disso foi alterado).
- Desvios do plano: nenhum. `npm run build`: sem erros e sem avisos.

### Documentação, front-end
- Arquivo alterado: `AgendaFotografo.WebSPA/CLAUDE.md` (nenhum código tocado; build não rodado).
- Seção "Fotógrafo": novo item "Upgrade do Gratuito (plano 27)" com `UpgradePlanoService`, environments e models, menu com cadeado (`cadeado-<modulo>`, sem `link`), diretiva `appMenuCadeadoAcessivel`, `MODULO_PLANO_VENDA`, modal de 6 estados com confirmação antes do `Trocar` e fluxo de saída (`sessionStorage['agf_plano_alterado']`, `signOut`, `/sign-in`, aviso verde, chave apagada ao ser lida, `reload` por 401).
- Seção "Planos (Admin)": `TipoPlano` (select, travado em Individual no Gratuito), coluna "Tipo", "N no menu" no Gratuito, `modoVitrine` no `app-modulos-plano`; a nota antiga "os módulos não se aplicam" e o `Modulos: []` do Gratuito foram corrigidos.
- Seções "Menu" e "Autenticação": item com cadeado do Fotografo (menu do Assinante inalterado) e `UpgradePlanoService.Limpar()` no `signOut`.
- Desvios do plano: nenhum.

### Documentação, back-end
- Arquivos atualizados: `CLAUDE.md` da raiz (modelo de acesso, "Planos e módulos", "Perfis", lista de módulos com o plano 27 e a ideia de integração com WhatsApp no lugar do e-mail diário, "Subagents"); `AgendaFotografo.WebApi/CLAUDE.md` (tabela de controllers, "Planos e módulos" com `PLA_TIPO`, `ObterCadeadosAsync`, `VitrineEntrada`, Seed e `AssinantePlanoTroca`, nova seção "Upgrade do Gratuito" com o `Trocar`, menções ao e-mail de lembretes ajustadas); notas datadas de 04/12/2026 nos planos 24 e 26.
- `AgendaFotografo.Infra.Data/CLAUDE.md`: conferido, já trazia `PLA_TIPO`, `TipoPlano` e a migration `PlanoTipo` (etapa 1); nada a completar. `AgendaFotografo.WebSPA/CLAUDE.md` fica com o `fartec:frontend`.
- Nenhum código alterado; sem build.

## 3. Revisão (revisor)

### Rodada 1 (04/12/2026)

- Veredito: **Aprovado, sem ajustes** (Parte A: Aprovada; Parte B: Aprovada; nenhum Crítico nem Importante)
- Build: `dotnet build` (solução) OK, 0 erros e 0 avisos; `npm run build` OK, sem erros e sem avisos (o chunk `upgrade-plano-dialog-component` sai em carga sob demanda)

Revisado a partir do diff contra `5de968b` e dos arquivos novos não rastreados; a seção "2. Execução" não foi tomada como prova.

**Pontos fortes**
- Migration `20261204231427_PlanoTipo.cs`: só `AddColumn PLA_TIPO int not null` (default 0) e `Down` só com `DropColumn`; o snapshot ganhou apenas a propriedade `PLA_TIPO`; o `Designer` bate com o snapshot. Nada aplicado no banco. `Plano.PLA_TIPO`/`PlanoMap` seguem o molde de `PLA_RECORRENCIA`; `TipoPlano` tem os mesmos números no C# (`TipoPlano.cs`) e no SPA (`models/enums/TipoPlano.ts`).
- Seed (`Seed.cs`, passo do tipo): trata só `PLA_TIPO == 0` (Gratuito e Fotógrafo pago = Individual, demais = Organizador), corrige apenas o Gratuito já tipado diferente de Individual, não toca em módulos, entra no mesmo `SaveChanges` e no mesmo log (só quantidades). Idempotente (segunda rodada não encontra linha com 0). Planos novos já nascem tipados.
- `PlanoController.Atualizar`: sai o `Modulos.Clear()` do Gratuito, entra a guarda `MsgGratuitoTipo` ao lado da do valor; `Aplicar`/`MontarModelAsync`/`Listar` gravam e devolvem `PLA_TIPO`; `PlanoValidator` usa `IsInEnum` (0 e campo ausente de bundle antigo = 400 "Tipo do plano inválido", como previsto no risco 7). Invalidação de `PlanoModulosCache` e `VitrineCache` continua depois do commit.
- `Plano/Vitrine` anônima: `VitrineConsulta.ListarAsync` devolve só `.Item` de cada `VitrineEntrada`; `PlanoVitrineItem` não mudou, então o JSON público é o mesmo. O Gratuito segue com `ItensVitrineGratuito` fixos (os módulos marcados nele não vazam para a vitrine). Nada mais lê `PLANOMODULOS` além de `ModulosAcesso`, `PlanoController`, `VitrineConsulta` e Seed.
- Marcar módulo no Gratuito não libera nada: `ModulosAcesso.ObterAsync`/`ObterParaUsuarioAsync`/`LiberadoAsync`/`LiberadoParaAssinanteAsync`/`AssinantesComModulo`, `ModuloPlanoFilter`, `SessaoUsuarioCache` e `Auth/Modulos` não aparecem no diff; `ObterCadeadosAsync` é método à parte (só role `Fotografo`, plano e conta pelo `SessaoUsuarioCache`, `PlanoId == GratuitoId`, senão vazio) e as três consultas de acesso exigem `ASS_TIPO = Coordenador`. Controllers do Financeiro não foram tocados (continuam `[Authorize(Roles = Assinante)]`).
- `AlterarPlano`: a extração para `AssinantePlanoTroca` preserva a ordem (tipo, plano, role por usuário, tipos de evento só se a conta não tiver nenhum), as mensagens e o ramo Gratuito (que passa a usar `TrocarRoleAsync` público do mesmo serviço, corpo idêntico ao antigo); `ASS_TESTE_ATE` não é tocado no ramo "outro plano". Registro em `Setup.cs` como scoped.
- `UpgradePlanoController.Trocar`: classe com `[Authorize(Roles = Fotografo)]` (Admin e Assinante = 403 pela role, anônimo = 401); transação com `BeginTransactionAsync` antes do `try` e `RollbackAsync` nos dois `catch`; ordem das validações e as quatro mensagens exatamente como no contrato; conta por `FotografoEscopo.ObterContaAsync` (tenant do banco, nunca body); plano lido direto no banco com `Ativo && MostrarLanding && Individual && Id != GratuitoId` (não usa o `VitrineCache`); `SaveChanges` + `Commit` antes de `SessaoUsuarioCache.Invalidar` por usuário; `ASS_TESTE_ATE` por `PlanoTemTeste` (senão nulo); log só com `AssinanteId`, `PlanoId`, `ComTeste`; `ASS_CPF_CNPJ` intocado, então o vínculo por documento do `EscalaCoordenadorController` segue valendo para a conta que vira Assinante. `GET Planos` e `GET Modulos` com `no-store` por `OnActionExecuting`, `ErrorHelper.Seguro` nos catches.
- Front, Admin: select "Tipo" obrigatório sem valor padrão no Novo, travado em Individual no Gratuito por `aplicarTravas` (entra no `getRawValue` e o body envia `PLA_TIPO = 1`); `app-modulos-plano` com `modoVitrine` no Gratuito (textos, nota "Marcar não libera o uso", sem "Sempre liberados"); `PLM_TEXTO_LANDING: null` no Gratuito; coluna "Tipo" e "N no menu" na lista; nomes das propriedades idênticos aos do C#.
- Front, conta Gratuito: `UpgradePlanoService` no molde do `PlanoModuloService` (falha ao carregar = lista vazia, nunca bloqueia; `Limpar` no `signOut`); o resolver só carrega para `Fotografo` e o menu do `Assinante` segue pelo mesmo caminho de antes; itens com cadeado sem `link`, com `function` (o `cloneDeep` do lodash preserva função em propriedade de objeto) e wrapper `menu-cadeado-item`; confirmei no template do Fuse (`horizontal` e `vertical` `basic.component.html`) que o item com `function` e sem `link` é um `<div>` filho do wrapper, o que casa com o seletor `.menu-cadeado-item > div` da diretiva `appMenuCadeadoAcessivel` (tabindex, `role="button"`, `aria-label`, Enter/Espaço).
- Modal: seis estados mais salvando, foco no título a cada estado, `aria-labelledby`, esqueleto com `role="status"`, erros com `role="alert"`, botões `!min-h-[44px]`, 1 coluna no celular e 2 a partir de `sm`, confirmação antes do `Trocar`, `disableClose` durante o salvamento, o 400 "Este plano não está disponível. Escolha outro plano." recarrega a lista, outros 400 mostram o texto da API; textos de venda em `MODULO_PLANO_VENDA` com genérico para módulo novo, em português correto e sem preço escrito. Depois do sucesso, `sessionStorage['agf_plano_alterado']` (só o nome do plano), `signOut` e `/sign-in` no `afterClosed` (botão, ESC e clique fora); o `sign-in` lê e apaga a chave ao abrir, mostra o aviso só na etapa das abas e o apaga ao iniciar o login.
- Documentação: os `CLAUDE.md` descrevem o que o código faz (`ObterCadeadosAsync`, `VitrineEntrada`, `AssinantePlanoTroca`, seção "Upgrade do Gratuito", contrato, Seed). O item do e-mail diário virou "Integração com WhatsApp (ideia futura, sem número...)" em `CLAUDE.md` (l. 111) e as menções da WebApi (l. 139, 154 e 264) foram reescritas; não sobrou menção a "módulo 27 = e-mail diário" nos `CLAUDE.md`.

**Crítico**
Nenhum.

**Importante**
Nenhum.

**Menor**
1. `AgendaFotografo.WebApi/Controllers/UpgradePlanoController.cs` (`Trocar`): dois envios simultâneos (duas abas, ou duplo clique que escape do `disableClose`) podem ler a conta ainda no Gratuito nas duas transações (a guarda 400 só cobre o caso sequencial). O resultado é idempotente para tipo, plano e role; o único efeito colateral possível é criar duas vezes os tipos de evento padrão (mesma janela que já existe no `AlterarPlano`). Na tela o risco é baixo (botões desabilitados em "salvando"). Se quiser fechar: `ASS_UPDATEDAT`/token de concorrência ou uma verificação de `ASS_PLANO_ID` no `UPDATE`, numa entrega futura.
2. `AgendaFotografo.WebSPA/src/app/modules/fotografo/upgrade-plano-dialog/upgrade-plano-dialog.component.html` (cartão do plano, `<div ... [attr.aria-labelledby]>`): `aria-labelledby` em `div` sem `role` é ignorado por leitor de tela. Pôr `role="group"` no `div` (o `<li>` já dá a lista) ou remover o atributo; o botão já tem `aria-describedby` com o nome do plano.
3. `AgendaFotografo.WebSPA/src/styles/styles.scss` (bloco `menu-cadeado-item`): a regra de `:focus-visible` existe só no menu horizontal; na gaveta do celular (`fuse-vertical-navigation.gaveta-marrom`) o item recebe `tabindex` mas não tem contorno de foco próprio. Acrescentar um `:focus-visible` com contorno claro sobre o marrom.
4. `upgrade-plano-dialog.component.ts` (`confirmar`): o `MatDialog` fecha por padrão ao mudar de rota (`closeOnNavigation`) mesmo com `disableClose`; se a pessoa usar o "voltar" do navegador no meio do `Trocar`, o `takeUntilDestroyed` cancela só o lado do cliente e a troca pode se completar sem o aviso no login (o resultado final é correto, só falta a mensagem). Se quiser, `closeOnNavigation: false` na `UPGRADE_PLANO_DIALOG_CONFIG` enquanto estiver salvando.

**Não verificado**
- Nenhuma execução no navegador nem na API (a API acessa o banco e as migrations `Planos`, `Candidaturas` e `PlanoTipo` não foram aplicadas): comportamento real do menu (cadeado, tab, gaveta), contraste (#78716C/#D6BFAE), uso do modal em 360 px sem rolagem horizontal, foco ao trocar de estado e o fluxo completo `Trocar` -> 401 -> `/sign-in` com aviso. Confirmar nos testes do `fartec:testador`.
- Tradução do filtro `(int)p.PLA_TIPO == 0` do Seed e do `Trocar` completo (Identity + `SaveChanges` na mesma transação) pelo Pomelo/MySQL: o padrão é o mesmo do `AlterarPlano`, mas só a primeira subida da API confirma.
- Planos que o Admin já tenha criado à mão antes desta entrega (se existirem no banco) serão tipados como Organizador pelo Seed (só o Gratuito e o "Fotógrafo pago" têm Id fixo); se algum deveria ser Individual, o Admin corrige pela ficha (já previsto nos riscos 5 e 9 do plano).
- Quanto à Parte A (etapas 1, 2 e 5) e à Parte B (etapas 3, 4, 6 e 7), ambas ficam **Aprovadas**.

## 4. Testes (testador)



Não executado: dispensado pelo colaborador (ele testa no navegador). Depende de aplicar as migrations `Planos`, `Candidaturas` e `PlanoTipo` no banco, na primeira subida da API.
