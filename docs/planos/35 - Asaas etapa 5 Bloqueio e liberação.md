# 35 - Asaas etapa 5 Bloqueio e liberação

- Data: 27/12/2026
- Commit de partida: 7cd5399
- Status: Concluído com pendências menores (nenhuma impede continuar; todas valem antes de ligar o bloqueio)

## 1. Plano (engenheiro)

### Objetivo
A conta de plano pago sem teste e sem pagamento perde o acesso e o recupera sozinha quando o pagamento é confirmado, sem novo login. A pessoa é avisada antes, na tela e por e-mail. Tudo nasce **desligado**: até o plano 37 ligar o bloqueio, ninguém é bloqueado nem avisado.

### Como funciona

**Quem está em dia.** A regra só se aplica com o bloqueio ligado e o pagamento configurado. A primeira linha que servir decide:

| # | Situação | Acesso |
|---|---|---|
| 1 | Bloqueio desligado, sem chave ou ambiente do Asaas inválido | Liberado |
| 2 | Conta Gratuito, sem plano, plano com valor 0, ou plano que não pode ser assinado (não mensal ou abaixo de R$ 5,00) | Liberado |
| 3 | Teste vale (`ASS_TESTE_ATE` >= hoje) | Liberado |
| 4 | "Sem prazo" (`ASS_TESTE_ATE` nulo) e nenhuma assinatura vigente | Liberado |
| 5 | Assinatura vigente (Ativa ou Atrasada) com "pago até" | Liberado até "pago até" + 5 dias |
| 6 | Vigente, nunca paga e sem estorno | Liberado até a primeira cobrança + 5 dias |
| 7 | Vigente, com o primeiro pagamento estornado ou contestado | Bloqueado na hora |
| 8 | Cancelada | Liberado até "pago até", sem tolerância |
| 9 | Teste vencido sem assinatura, ou só com assinatura Aguardando | Bloqueado |

- O último dia do prazo ainda é liberado; o bloqueio começa no dia seguinte.
- Só contam assinaturas do ambiente do Asaas em uso. Com mais de uma, vale o maior prazo.
- **Linhas 5 e 6 só bloqueiam com prova**: é preciso uma conferência no Asaas com sucesso feita depois do fim do prazo. Com o Asaas fora do ar, quem pagou não é bloqueado. Como a conferência é diária, o bloqueio pode sair cerca de um dia depois do prazo.
- Se o banco falhar ao ler a situação, a requisição é liberada.

**O que cada bloqueado usa**

| | Organizador | Individual |
|---|---|---|
| Entrar, sair e trocar ou definir senha | Sim | Sim |
| Minha assinatura | Sim | Sim |
| Eventos de outras equipes (só leitura) | Não | Sim |
| Resto do sistema | 402 | 402 |

Nada é apagado, e `ASS_ATIVO`, `ASS_TIPO`, plano e role não mudam. O link público e as escalas já criadas continuam visíveis para a equipe.

### Decisões deste plano

| # | Decisão | Motivo |
|---|---|---|
| D1 | Tolerância de 5 dias é constante no código, não configuração (desvio do desenho, que previa `ToleranciaDias`) | Menos uma variável para errar em produção |
| D2 | O cache guarda os dados lidos, não o veredito | A virada do dia vale na hora |
| D3 | O filtro nega por padrão; o que continua liberado é marcado | Endpoint novo do assinante nasce bloqueado |
| D4 | `ModulosAcesso` não muda | O link público e os avisos dependem dele |
| D5 | Assinatura Cancelada antiga não anula o "Sem prazo" | `MotivoIndisponivel` recusa assinar quando não há prazo; a conta ficaria presa |
| D6 | No upgrade feito pela própria conta, teste já usado vira data de ontem, nunca nulo | Nulo significa "Sem prazo", ou seja, grátis para sempre |
| D7 | Os e-mails saem da rotina que já existe (`AsaasEventosProcessador`) | Nenhum serviço novo |
| D8 | O e-mail é marcado como enviado antes de entrar na fila | Nunca repete; se a API reiniciar nesse instante, aquele e-mail se perde |

### Referência no projeto
Caminhos a partir da raiz; "API" é `AgendaFotografo.WebApi`.
- Regra: `docs/superpowers/specs/2026-12-22-pagamento-asaas-design.md` ("Regra de acesso" e "Etapa 5").
- Filtro global: API `Attributes/ModuloPlanoFilter.cs`, registrado em `Program.cs`.
- Cache com invalidação segura: `VitrineCache` (API `Services/Planos`), em que uma carga antiga não volta depois de invalidada.
- Pagamento: API `Services/Asaas/Assinaturas.cs`, `AsaasPagamentoCalculo.cs` e `AsaasEventosProcessador.cs`.
- Teste grátis: API `Services/Assinantes/TesteGratis.cs`, `Controllers/UpgradePlanoController.cs` e `Controllers/AssinanteController.cs`.
- E-mails: API `Services/Emails/EmailsConta.cs`, `EmailModelos.cs` e `Modelos/`; originais em `docs/emails/`.
- SPA (`AgendaFotografo.WebSPA/src/app`): `core/services/plano-modulo.service.ts`, `core/auth/auth.interceptor.ts`, `core/auth/guards/modulo.guard.ts`, `modules/assinante/assinatura/` e `modules/fotografo/agenda/`.

### Passo 0: mapeamento
Não se aplica: os CLAUDE.md da raiz, WebApi, Infra.Data e WebSPA existem.

### Back-end

**Etapa 1: colunas e migration `BloqueioAcesso`** (só criada; quem aplica é a API ao iniciar)

| Coluna | Tipo | Para que serve |
|---|---|---|
| `ASS_TESTE_USADO` | bool, padrão falso | A conta já teve teste grátis |
| `ASS_ULTIMO_AVISO` | varchar(40), nulo | Último e-mail enviado (tipo + data de referência) |
| `ASN_ESTORNADA` | bool, padrão falso | Há cobrança estornada ou contestada e nenhuma paga |
| `ASN_CONFERIDA_EM` | data e hora, nulo | Última conferência com sucesso no Asaas |

- Contas existentes: um passo idempotente no `Seed`, antes de `ZerarTesteDosFotografosAsync`, marca `ASS_TESTE_USADO` em quem tem `ASS_TESTE_ATE` preenchido.
- Limite: quem já voltou ao Gratuito teve a data apagada e não é identificável. Essas contas ainda podem ganhar um teste.

**Etapa 2: cálculo do pagamento e teste único**
- `AsaasPagamentoCalculo`: o "pago até" só diminui quando há cobrança estornada ou contestada com vencimento posterior ao da última paga. Lista só com cobranças em aberto ou vencidas mantém a data. O resultado passa a informar se o primeiro pagamento foi desfeito.
- `Assinaturas`: grava `ASN_ESTORNADA` junto com o "pago até", e `ASN_CONFERIDA_EM` só quando a conferência termina com sucesso.
- `ASS_TESTE_USADO` vira verdadeiro sempre que `ASS_TESTE_ATE` é preenchido (cadastro, upgrade e ficha do Admin) e nunca volta a falso.
- `UpgradePlano/Trocar`: quem já usou o teste recebe `ASS_TESTE_ATE` = ontem e `DiasGratis` nulo.
- `UpgradePlano/Planos`: devolve `DiasGratis` nulo para quem já usou o teste, sem alterar os itens guardados no cache da vitrine.
- `Assinante/AlterarPlano`, do Gratuito para plano pago: continua gravando `ASS_TESTE_ATE` nulo ("Sem prazo"), como hoje. Para cobrar, o Admin põe uma data na ficha.

**Etapa 3: ponto único de decisão** (`Services/Assinantes/AcessoConta`)
- Uma função pura aplica a tabela "Quem está em dia" e devolve: bloqueado, aviso e data limite. Uma leitura busca os dados de uma conta ou de várias de uma vez.
- `AsaasSettings` ganha `BloqueioLigado`: só `true` liga; vazio ou inválido fica desligado. O estado aparece no log de subida.
- Cache de 30 s por conta. Invalidar depois do commit em: gravações de `Assinaturas`, `Assinante/Atualizar`, `Assinante/AlterarPlano`, `UpgradePlano/Trocar` e `Plano/Atualizar`.
- Falha de leitura: libera, não guarda no cache e registra só `AssinanteId` e o tipo do erro.

**Etapa 4: filtro 402**
- Filtro global registrado antes do `ModuloPlanoFilter`. Só age na role Assinante e ignora endpoints anônimos (o `LinkPublicoController` mistura os dois).
- Resposta: 402, texto "Seu acesso está bloqueado. Veja Minha assinatura para continuar.", com `no-store`.
- Liberados por atributo: `AssinaturaController` inteiro; em `AuthController`, `AlterarSenha`, `SolicitarCodigoDefinirSenha`, `DefinirSenha`, `Modulos` e `TesteGratis`; `EscalaCoordenadorController` só para o plano Individual.
- `VagaConsultas.VisiveisAsync`: vagas de Organizador bloqueado somem para os candidatos; as candidaturas ficam guardadas e tudo volta quando ele pagar.

**Etapa 5: situação no login e nas telas**
- `LoginResponse` e `Auth/Modulos` recebem `AcessoBloqueado`, `AcessoAviso` e `AcessoAte`.
- `Assinatura/Situacao` e `Assinatura/Conferir` recebem `AcessoBloqueado`.
- Aviso de teste: faltam 3 dias ou menos e não há assinatura vigente (mesmo limite de `testeEmAlerta` no SPA).
- Aviso de pagamento: assinatura Atrasada, ou 2 dias depois do vencimento sem confirmação. O segundo caso existe porque não sabemos se o Asaas tenta de novo o cartão recusado na renovação; a regra não depende dessa resposta.

**Etapa 6: e-mails**
- Três modelos (HTML e texto): teste terminando, pagamento não confirmado e acesso bloqueado. Todos levam para "Minha assinatura".
- Parte nova e isolada na rotina de hora em hora: uma falha nela não atrapalha avisos nem conferência.
- Só envia com bloqueio ativo **e** e-mail ligado. Caso contrário, não envia nem marca.
- Só para conta ativa com e-mail confirmado. O e-mail de bloqueio só sai quando a conta está de fato bloqueada.
- Um envio por ocasião, controlado por `ASS_ULTIMO_AVISO`. Se a fila estiver cheia, a marca é desfeita e a próxima rodada tenta de novo.

### Front-end

**Etapa 7: estado, rotas e menu**
- `PlanoModuloService` guarda os três campos de acesso, vindos do login e de `Auth/Modulos`.
- Guard no bloco `/assinante` que nega por padrão: bloqueado só abre rota marcada como liberada. Organizador vai para `/assinante/assinatura`; Individual, para `/assinante/escalas`.
- Rota nova `/assinante/escalas` ("Eventos de outras equipes"), reaproveitando `AgendaFotografoComponent` com o service e o caminho do detalhe conforme o perfil. A Agenda atual não serve, porque também chama `Evento/Agenda`.
- O "voltar" do detalhe da escala vai para `/assinante/escalas` quando a conta está bloqueada.
- Menu do bloqueado só com esses itens; busca, "Novo evento", sino e Assistente somem.

**Etapa 8: tratamento do 402**
- O interceptor recarrega `Auth/Modulos` uma vez, compartilhada entre requisições simultâneas, e só navega se a rota atual não for permitida. Não faz logout, e o próprio `Auth/Modulos` fica fora da regra para não criar laço.
- `AuthorizationErrorHandlerService` não leva o 402 para a página de erro genérico.

**Etapa 9: Minha assinatura e avisos**
- "Minha assinatura" é a tela de bloqueio: aviso no alto dizendo que os dados estão guardados e o botão "Assinar".
- Bloqueado com assinatura vigente: a tela confere o pagamento ao abrir e, se continuar em atraso, orienta a falar com o suporte. Pagar a fatura pela tela é o plano 36.
- Quando `AcessoBloqueado` vira falso, recarrega módulos e menu e mostra "Entrar no sistema", sem novo login.
- Faixa de aviso no layout, com link para "Minha assinatura":
  - "Seu teste grátis termina em DD/MM."
  - "Ainda não recebemos o pagamento. Seu acesso continua até DD/MM."
- O modal do upgrade não promete dias grátis quando `DiasGratis` vem nulo.

### App (Flutter)
Não se aplica.

### Contrato back ↔ front/app

| Onde | Propriedade | Tipo |
|---|---|---|
| `LoginResponse`, `Auth/Modulos` | `AcessoBloqueado` | bool |
| idem | `AcessoAviso` | enum `AcessoAviso` ou nulo: 1 TesteTerminando, 2 PagamentoPendente |
| idem | `AcessoAte` | data `AAAA-MM-DD` ou nulo (último dia liberado) |
| `Assinatura/Situacao`, `Assinatura/Conferir` | `AcessoBloqueado` | bool |
| `UpgradePlano/Planos`, `UpgradePlano/Trocar` | `DiasGratis` | já existe; nulo se o teste já foi usado |

- Admin, Fotografo e bloqueio desligado: `false`, nulo e nulo.
- HTTP 402 passa a significar só "acesso bloqueado por falta de pagamento"; corpo em texto.
- Configuração: `Asaas:BloqueioLigado` (`false`); no servidor, `AGENDA_ASAAS_BLOQUEIO`, padrão `false` no `docker-compose.yml`.

### Critérios de pronto
1. Com o bloqueio desligado ou sem chave, nenhuma resposta é 402, nenhum aviso ou e-mail novo aparece e as telas ficam como hoje.
2. Cada linha da tabela "Quem está em dia" dá o resultado previsto nos planos Individual e Organizador, inclusive no último dia e no seguinte.
3. A decisão existe só em `AcessoConta`; filtro, login, vagas e e-mails a utilizam.
4. Endpoint da role Assinante sem o atributo de liberação responde 402 para conta bloqueada.
5. Organizador bloqueado recebe 402 em `EscalaCoordenador/*`; Individual bloqueado recebe 200.
6. Link público e `Escala/*` do Organizador bloqueado continuam respondendo, inclusive com ele logado no mesmo navegador.
7. Com o prazo vencido e sem conferência posterior com sucesso, a conta não é bloqueada.
8. Erro ao ler a situação libera a requisição e não fica no cache.
9. Lista do Asaas só com cobranças em aberto mantém o "pago até"; estorno comprovado o reduz.
10. Pagamento confirmado libera na requisição seguinte à gravação, sem novo login.
11. Quem já teve teste não ganha outro no upgrade feito pela própria conta, e a data gravada não é nula. Pelo Admin, a conta que sai do Gratuito fica "Sem prazo".
12. No SPA, o 402 não causa logout, laço nem página de erro genérico.
13. Cada ocasião gera no máximo um e-mail, mesmo com a API reiniciada; com e-mail ou bloqueio desligado, `ASS_ULTIMO_AVISO` não muda.
14. Logs sem documento, e-mail, nome, telefone, link ou valor.
15. A migration tem só as quatro colunas; `dotnet build` e `npm run build` sem erros.
16. Seção "Publicação (IIS)" do CLAUDE.md da WebApi cita os e-mails da rotina, e o colaborador é avisado de ativar `AlwaysRunning`, `Idle Time-out = 0` e `Preload Enabled` se publicar no IIS.

### Roteiro de teste
O bloqueio é ligado só pela variável `Asaas__BloqueioLigado=true` no processo da API local, nunca no `appsettings.json`. O banco é o zeus: iniciar a API aplica a migration, e a rotina de e-mails percorre todas as contas dele. Antes de ligar, conferir se o e-mail está em modo Pasta ou desligado, para nada sair para contas reais. Sem SQL manual.

1. **Regra e filtro**: programa temporário, fora do repositório, com todas as linhas da tabela, limites de data, meses curtos e virada do dia.
2. **Desligado**: login, menu e telas como hoje, com e sem chave.
3. **Teste e "Sem prazo"**: mudar a data pela ficha do Admin, nos dois tipos de plano.
4. **Bloqueado**: menu, rotas digitadas à mão, atualização da página e troca de senha, nos dois tipos.
5. **Desbloqueio**: assinar no Sandbox com dados fictícios e entrar no sistema sem novo login.
6. **Atraso e estorno**: forçar vencimento e estorno total no Sandbox. Contestação só pelo programa temporário, pois não foi reproduzida lá.
7. **Equipe**: link público, escala do fotógrafo e vagas de um Organizador bloqueado.
8. **Teste único**: conta que teve teste vai ao Gratuito pelo Admin e volta pelo upgrade (sem outro teste) e pelo Admin ("Sem prazo").
9. **E-mails**: os três modelos em modo Pasta; reiniciar a API e confirmar que não repetem.

### Riscos até a etapa 7
- **Não ligar o bloqueio em produção antes dos planos 36 e 37.** Quem estiver bloqueado com assinatura atrasada ainda não consegue pagar pela tela, e as contas atuais com teste vencido precisam antes de aviso e prazo novo.
- Ao ligar, toda conta já vencida recebe uma vez o e-mail de bloqueio.
- Gastos fixos: ao voltar, a conta gera os meses que faltaram, como já acontece hoje com quem fica sem abrir o Financeiro.

### Decidido pelo colaborador (27/12/2026)
1. Nomes no banco: `ASS_TESTE_USADO`, `ASS_ULTIMO_AVISO`, `ASN_ESTORNADA` e `ASN_CONFERIDA_EM`.
2. Primeiro pagamento ainda não confirmado: liberado até 5 dias depois da primeira cobrança.
3. Estorno total e contestação: sem prazo extra; se era o primeiro pagamento, bloqueia na hora. Se não era o primeiro, o "pago até" volta ao mês pago anterior e valem os 5 dias de tolerância sobre ele (sem coluna nova).
4. Plano pago que não pode ser assinado não bloqueia.
5. O "pago até" só diminui com estorno ou contestação comprovados.
6. Conta que o Admin passa do Gratuito para um plano pago continua "Sem prazo", ou seja, sem cobrança até ele pôr uma data na ficha.
7. Vagas de Organizador bloqueado somem até ele pagar.
8. Sem consulta ao Asaas com sucesso depois do prazo, não bloqueia.

### Documentação a atualizar
- `CLAUDE.md` da raiz (módulos 34 e 35, regra de acesso, "Teste grátis vencido" em Melhorias futuras), da WebApi, do Infra.Data e do WebSPA.
- Desenho do pagamento: tolerância constante, exigência de conferência e colunas novas.
- `docs/deploy.md`, `docker-compose.yml` e `docs/emails/`.

### Fora do escopo
- Cancelar, trocar cartão, pagar fatura em atraso e histórico (plano 36).
- Telas do Admin sobre bloqueio, prazo novo para contas atuais e ligar em produção (plano 37).
- Bloquear por limite de uso, apagar dados de conta bloqueada e avisos por WhatsApp.

## 2. Execução (pedreiros)

### Back-end
Etapas 1 a 6 construídas.

- Criados: `Domain/Enums/AcessoAviso.cs`; WebApi `Services/Assinantes/AcessoConta.cs` e `AcessoContaCache.cs`, `Attributes/AcessoContaFilter.cs` e `LiberadoSemPagamentoAttribute.cs`, `Services/Emails/EmailsAcesso.cs`, 3 modelos (HTML e texto); 3 HTML em `docs/emails/`; migration `BloqueioAcesso` (só criada, não aplicada).
- Alterados: entidades e maps de `Assinante` e `Assinatura`, snapshot, `Seed.cs`, `Setup.cs`, `Program.cs`, `appsettings.json`, `docker-compose.yml`, `AsaasSettings.cs`, `AsaasAvisoInicial.cs`, `AsaasPagamentoCalculo.cs`, `Assinaturas.cs`, `AsaasEventosProcessador.cs`, `AssinanteCadastro.cs`, controllers `Assinante`, `Plano`, `UpgradePlano`, `Auth`, `Assinatura` e `EscalaCoordenador`, `VagaConsultas.cs`, `EmailModelos.cs`, `TipoEmailConta.cs`, models `LoginResponse`, `ModulosUsuarioResponse`, `SituacaoAssinaturaResponse` e `PlanoVitrineItem`; CLAUDE.md (raiz, WebApi, Infra.Data), desenho do pagamento e `docs/deploy.md`.
- Endpoints: nenhum novo. Contrato como na tabela acima; `AcessoAte` na resposta nunca é anterior a hoje.
- Desvios do plano: nenhum.
- Decisões de detalhe: `ASS_ULTIMO_AVISO` = `estágio|referência` (nova ocasião = mais de 15 dias à frente; a referência não recua); conta sem e-mail confirmado não é marcada; o aviso de teste não aparece quando um mês pago vai além do teste; o upgrade de quem já usou o teste grava ontem também em plano de valor 0.

Alcance da role Assinante com a conta bloqueada (conferido chamando todos os endpoints nos dois tipos de plano):

| Resultado | Controller: actions |
|---|---|
| 402 nos dois tipos | `Aviso`: Listar. `Chat`: Status, Enviar. `Dashboard`: Resumo, Financeiro. `Evento`: todas, inclusive BaixarArquivo e EnviarArquivo. `GastoFixo`, `Grupo`, `Lancamento`, `Membro`, `Organizador`, `PendenciaModelo`, `TipoEvento`: todas. `Local`: Buscar. `Vaga`: Listar, Obter, Arquivo, Candidatar, Desistir |
| Liberado só no Individual (402 no Organizador) | `EscalaCoordenador`: Listar, Obter, Arquivo |
| Liberado nos dois tipos | `Assinatura`: Situacao, Assinar, Conferir. `Auth`: AlterarSenha, SolicitarCodigoDefinirSenha, DefinirSenha, Modulos, TesteGratis |
| Anônimo (o filtro ignora, mesmo com token) | `Auth`: Login, LoginGoogle, ConfiguracaoLogin, Cadastrar, CadastrarGoogle, ConfirmarEmail, ReenviarCodigo, CorrigirEmail, EsqueciSenha, RedefinirSenha. `LinkPublico`: Acessar, Evento, Arquivo. `Plano`: Vitrine. `AsaasWebhook`: Receber |
| Role Assinante não alcança | `Admin`: Asaas, Assinante, Atividade, Plano. `Fotografo`: Escala, EventoPessoal, UpgradePlano |

- Verificação: `dotnet build` sem erros; programas temporários (removidos): 99 de 99 (regra, cálculo, cache, teste único) e 521 de 521 (filtro em todos os endpoints com o MVC real, contrato, vagas, e-mails, consultas traduzidas pelo Pomelo sem conectar).

### Front-end
Etapas 7, 8 e 9 construídas, mais o ajuste da revisão.

- Criados (em `WebSPA/src/app`): `core/auth/guards/acesso.guard.ts`, `models/enums/AcessoAviso.ts`, `modules/assinante/escalas/escalas.routes.ts`.
- Alterados: `app.routes.ts`, `core/services/plano-modulo.service.ts`, `core/auth/auth.service.ts` e `auth.interceptor.ts`, `core/navigation/menu.data.ts` e `navigation.service.ts`, `layout/layouts/horizontal/modern/` (ts e html), `models/` (`AuthModel`, `Usuario`, `ModulosUsuario`, `SituacaoAssinatura`), `assinatura-index` (ts e html), `agenda-fotografo` e `escala-detalhe` (ts e html), `authorization-error-handler.service.ts`, CLAUDE.md do WebSPA.
- Rotas e menu: `/assinante/escalas` (lista) nova; `escalas/:id` passou para as mesmas rotas. Menu do bloqueado: "Eventos de outras equipes" (Individual) e "Minha assinatura".
- Permissões: nenhuma role nova; `AcessoGuard` no bloco `/assinante`, que nega por padrão.
- Desvios do plano: nenhum. Decisões de detalhe: a faixa de aviso aparece também em Minha assinatura (a de bloqueio não); depois de um 402, outro dentro de 5 s não recarrega `Auth/Modulos`; ao sair de uma tela por bloqueio, os diálogos abertos fecham (menos a troca obrigatória de senha); se `Auth/Modulos` falhar ou não confirmar o bloqueio, a tela fica como está, e no F5 sem tela aberta vai para Minha assinatura; o Individual bloqueado que paga em outro aparelho só vê a liberação ao atualizar a página ou abrir Minha assinatura; o modal do upgrade já não mostrava dias grátis com `DiasGratis` nulo.
- Verificação: `npm run build` sem erros; no navegador (Edge, API simulada, 1280 e 360 px): desligado com e sem os campos, Organizador e Individual bloqueados (URL digitada, F5, login com `redirectURL`), faixas, 402 no meio do uso, `Auth/Modulos` falhando ou sem bloqueio, voltar do navegador e desbloqueio sem novo login. Não testado com a API real.

### Ajustes da revisão (front-end)
1. Importante 2 (Individual bloqueado sem explicação): a faixa aparece também com a conta bloqueada, "Seu acesso está bloqueado. Seus dados estão guardados.", com "Ver minha assinatura"; não aparece em Minha assinatura (sem faixa dupla) e some no desbloqueio (`layout/layouts/horizontal/modern/modern.component.ts`, `avisoAcesso`). Conferido em 1280 e 360 px: lista e detalhe do Individual, Organizador, desbloqueio e desligado.

### Ajustes da revisão (back-end)
1. Importante 1 (falha do SMTP consumia o aviso): `EmailMensagem` ganhou `AoFalhar` opcional (`AgendaFotografo.CrossCutting/Services/Mail/EmailMensagem.cs:9`), chamado pelo `EnvioEmailEmSegundoPlano` (`EnvioEmailEmSegundoPlano.cs:35`); só o e-mail de acesso o usa e ele desfaz `ASS_ULTIMO_AVISO` apenas se a marca ainda for a mesma (`AgendaFotografo.WebApi/Services/Emails/EmailsAcesso.cs`). A nova tentativa é na rodada seguinte. No máximo 20 por rodada, em rodízio entre as contas (`RodizioEmailsAcesso`, singleton em memória).
   - Para não repetir e-mail entregue (`EmailService.cs`): falha depois de a transmissão começar, sem resposta do servidor (tempo esgotado, queda), não desfaz a marca (esse aviso pode se perder); falha só ao desconectar, depois do aceite, deixou de contar como falha, o que vale para todos os e-mails.
   - API reiniciada entre marcar e enviar: segue a D8. Se o banco falhar ao desfazer, a marca fica e o erro vai para o log com o `AssinanteId`.
4. Menor 4: textos corrigidos em `CLAUDE.md:81`, `AgendaFotografo.WebApi/CLAUDE.md:251` e `TesteGratis.cs:8`; o item de e-mails do `CLAUDE.md` da WebApi descreve a nova tentativa e o limite.
- Verificação: `dotnet build` sem erros (só o NU1903); programa temporário (removido), 14 de 14 com SQLite e e-mail falso. Não verificado: SMTP real (inclusive falha durante a transmissão ou ao desconectar) e MySQL.

## 3. Revisão (revisor)

### Rodada 1 (27/12/2026)

- Veredito: Precisa de ajustes
- Build: dotnet build OK (sem erros; só o aviso NU1903 de pacote); npm run build OK

**Critérios de pronto** (conferidos por leitura do código e pelos builds; nada foi executado)

| # | Resultado | Onde |
|---|---|---|
| 1 | Cumprido | `AcessoConta.cs` (`RegraAtiva`), `AcessoContaFilter.cs`, `EmailsAcesso.cs` |
| 2 | Cumprido | `AcessoConta.Avaliar` |
| 3 | Cumprido | filtro, login, `Modulos`, vagas e e-mails usam `AcessoConta` |
| 4 e 5 | Cumpridos | `Program.cs`, `AcessoContaFilter.cs`, `EscalaCoordenadorController.cs` |
| 6 | Cumprido | endpoint anônimo e role Fotografo ficam fora do filtro |
| 7 e 8 | Cumpridos | `faltaProva` e `catch` em `AcessoConta.cs`; falha não vai ao cache |
| 9 | Cumprido | `AsaasPagamentoCalculo.cs` |
| 10 | Cumprido | `Assinaturas.cs`: cache invalidado no `finally`, depois das gravações |
| 11 | Cumprido | `UpgradePlanoController.cs`, `AssinanteController.cs` |
| 12 | Cumprido | `auth.interceptor.ts`, `plano-modulo.service.ts`, `authorization-error-handler.service.ts` |
| 13 | Cumprido (nunca repete), mas pode perder: Importante 1 | `EmailsAcesso.cs` |
| 14 | Cumprido | logs novos só com `AssinanteId`, quantidade e tipo do erro |
| 15 | Cumprido | quatro `AddColumn`; builds sem erros |
| 16 | Cumprido | `AgendaFotografo.WebApi/CLAUDE.md:344`; aviso no fim desta revisão |

**Pontos fortes**
- A regra é uma função pura num lugar só, e o bloqueio por atraso exige conferência com sucesso posterior ao prazo.
- O filtro nega por padrão, e o cache por geração impede que uma leitura antiga volte depois da invalidação.
- `ASN_CONFERIDA_EM` só é gravada se assinaturas e cobranças terminaram bem; falha parcial mantém a anterior.
- Os nomes, os tipos e os números do enum são iguais no C# e no TypeScript. A troca obrigatória de senha continua possível com a conta bloqueada.

**Crítico**
Nenhum.

**Importante**
1. (back-end) `AgendaFotografo.WebApi/Services/Emails/EmailsAcesso.cs:142` e `AgendaFotografo.CrossCutting/Services/Mail/EnvioEmailEmSegundoPlano.cs:30`: falha do SMTP consome o aviso para sempre. A marca é gravada antes da fila e só é desfeita com a fila cheia; o envio tem uma única tentativa e, se falhar, só registra no log. Cenário: no dia de ligar o bloqueio, com a senha do SMTP errada ou o limite do provedor atingido, todas as contas enfileiradas ficam marcadas sem receber nada, e não há como reenviar sem SQL manual. A D8 só aceitou perder o e-mail de um reinício. Como corrigir: quando o envio falhar, desfazer a marca de forma condicional (só se ainda for a mesma), para a próxima rodada tentar de novo. Limitar também a quantidade por rodada, para a fila (500 lugares, um envio por vez) não atrasar nem descartar o "Esqueci minha senha", cujo código vale 15 minutos.
2. (front-end) `AgendaFotografo.WebSPA/src/app/layout/layouts/horizontal/modern/modern.component.ts:216`: o Individual bloqueado não é informado do bloqueio. Ele entra em `/assinante/escalas`, a faixa devolve nulo para conta bloqueada e a tela não fala do assunto. Cenário: teste vencido, a pessoa faz login e vê só uma lista de eventos; Agenda, Financeiro e Pendências sumiram sem explicação, e ela só descobre se abrir "Minha assinatura". Como corrigir: mostrar a faixa também quando bloqueado, fora da própria tela "Minha assinatura", com texto como "Seu acesso está bloqueado." e o link que já existe.

**Menor**
1. (back-end) `EmailsAcesso.cs:99`: prazo novo até 15 dias depois da data já marcada não gera outro aviso de teste. Se a conta já recebeu o e-mail de bloqueio, o segundo bloqueio também sai sem e-mail. O CLAUDE.md da WebApi documenta só a primeira parte. Considerar no plano 37, que dará prazo novo às contas atuais: usar mais de 15 dias ou limpar `ASS_ULTIMO_AVISO` quando o Admin mudar a data.
2. (back-end) `AgendaFotografo.WebApi/Services/Asaas/Assinaturas.cs:495`: conta com pendência permanente no Asaas (assinatura inativa, não encontrada ou duas ativas) nunca tem conferência com sucesso e, por isso, não é bloqueada por atraso. Segue a decisão 8, mas só aparece no log. Mostrar essas contas ao Admin no plano 37.
3. (back-end) `AgendaFotografo.WebApi/Services/Asaas/AsaasEventosProcessador.cs:278`: se a conferência grava Cancelada e a consulta das cobranças falha em seguida, com "pago até" nulo ou já vencido, a conferência diária não volta a essa conta. Um último pagamento ainda não lido só entra por aviso do Asaas. Caso raro.
4. (documentação) `CLAUDE.md:81`, `AgendaFotografo.WebApi/CLAUDE.md:251` e `Services/Assinantes/TesteGratis.cs:8` ainda dizem que o prazo vencido não bloqueia nada.
5. (documentação) A seção "2. Execução" não tem o relato do front-end (etapas 7 a 9). O código existe e foi revisado pelo diff.

**Não verificado**
- Comportamento em execução: 402 real, desbloqueio sem novo login, menu e faixa no navegador. Confirmar pelo roteiro de teste, itens 2 a 7.
- Migration e passo do Seed no MySQL: só lidos. Confirmar ao iniciar a API.
- Os programas temporários citados na execução (99 e 521 verificações) foram removidos; os números são só relato.
- Aparência dos três e-mails. Confirmar em modo Pasta.

**Aviso (rotina agendada)**: no Docker atual nada muda. Se a API for publicada no IIS, ativar `AlwaysRunning`, `Idle Time-out = 0` e `Preload Enabled`, senão a conferência e os e-mails param quando ninguém acessa o sistema.

### Conferência do ajuste (27/12/2026)

- Veredito: Aprovado, sem pendência Crítica nem Importante
- Build: dotnet build OK (só o NU1903); npm run build OK

1. Importante 1 (falha do SMTP consumia o aviso): RESOLVIDO. Falha sem entrega desfaz a marca, só se ainda for a mesma (`EnvioEmailEmSegundoPlano.cs:35`, `EmailsAcesso.cs:173` e `:189`), com escopo próprio de banco. No máximo 20 por rodada (`EmailsAcesso.cs:64`).
2. Importante 2 (Individual bloqueado sem explicação): RESOLVIDO (`modern.component.ts:220`), com link e sem faixa dupla em "Minha assinatura".
3. Menor 4 (textos): RESOLVIDO nos três arquivos.
4. Menor 5 (relato do front-end): RESOLVIDO na seção "2. Execução".

**Pontos de atenção conferidos**
- `EmailService.cs:91` e `:102`: falha ao desconectar só é ignorada depois de o servidor aceitar a mensagem. Nos códigos de confirmação e de definir senha isso é melhor que antes: o código de um e-mail já aceito não é mais apagado.
- Rodízio (`EmailsAcesso.cs:55`): continua depois da última conta enfileirada e dá a volta. Quem falha sempre não segura as outras. Reiniciar a API só volta ao começo da lista, sem repetir e-mail, porque a marca está no banco.

**Problemas novos da correção**
- Menor (back-end), `EnvioEmailEmSegundoPlano.cs:35`: endereço recusado em definitivo pelo servidor (ex.: caixa inexistente) também desfaz a marca. A conta bloqueada nessa situação gera nova tentativa em toda rodada em que chegar a sua vez, sem fim, o que pode prejudicar a reputação do remetente. Como corrigir, antes de ligar o bloqueio (plano 37): não desfazer a marca quando a recusa for do destinatário e permanente (`SmtpCommandException` com `RecipientNotAccepted` e código 5xx).

**Pendências para o colaborador decidir**
- Nenhuma que impeça os testes. Seguem para o plano 37 os Menores 1, 2 e 3 da rodada 1 e o Menor novo acima.
- Limite aceito na correção: se a conexão cair durante a transmissão, sem resposta do servidor, aquele aviso pode se perder, para não repetir um e-mail talvez entregue.
- Com 20 e-mails por hora, avisar muitas contas no dia de ligar leva tempo (cerca de 480 por dia). Considerar no plano 37.

**Observações fora do escopo**
- `CLAUDE.md:119` e `:121`: o plano 34 aparece duas vezes na lista de módulos, com textos diferentes.

**Não verificado**
- SMTP real e MySQL. As 14 verificações do back-end e as do navegador são relato dos pedreiros; aqui houve leitura do código e os dois builds.

## 4. Testes (testador)

### Teste no navegador (27/12/2026)
- Resultado: Aprovado, com dois pontos menores e itens não testados
- Ambiente: banco zeus confirmado; API subida pelo testador a partir da cópia publicada (não do código do repositório); SPA subido pelo testador; migration `BloqueioAcesso` aplicada na primeira subida e Seed concluído; Asaas em Sandbox; e-mail em modo Pasta; `Asaas__BloqueioLigado=true` só no processo local
- Perfis usados: Organizador (teste.org35, teste.atraso35), Individual (teste.ind35, teste.estorno35, teste.unico35), Fotógrafo (teste.foto35), todos `@agendafotografo.test`; Admin só pela API (mudar data do teste e plano)

**Passou**
- Desligado: login, menu, Início e Minha assinatura como antes, inclusive em contas com teste vencido; sem 402, sem aviso e sem e-mail de acesso.
- Bloqueio ligado sem chave do Asaas: ninguém bloqueado nem avisado; o log avisa que o bloqueio ficou sem efeito.
- Limites do teste: faltando 4 dias ou mais, nada; 2 dias e o último dia, aviso; dia seguinte, 402; "Sem prazo", liberado.
- Organizador bloqueado: menu só com "Minha assinatura"; aviso "Seus dados estão guardados."; Financeiro, Vagas, Escalas e login com `redirectURL` caem em Minha assinatura; recarregar mantém; 402 no meio do uso leva à tela sem logout; troca de senha funciona.
- Individual bloqueado: menu "Eventos de outras equipes" e "Minha assinatura"; faixa "Seu acesso está bloqueado. Seus dados estão guardados."; lista, detalhe e "voltar" funcionam; Agenda e ficha do evento digitadas voltam para as escalas.
- 402 em texto, com `Cache-Control: no-store`.
- Desbloqueio pagando no Sandbox, sem novo login: Organizador (a tela se atualizou sozinha, pagamento em outra aba) e Individual (volta com `?retorno=sucesso`); "Entrar no sistema" e menu completo.
- Estorno total do primeiro pagamento: bloqueio na hora nos dois tipos ("Pagamento em atraso. Fale com o suporte.").
- Atraso (assinatura nunca paga, cobrança vencida no Sandbox): faixa "Ainda não recebemos o pagamento. Seu acesso continua até 12/01." (primeira cobrança + 5), sem bloquear.
- Faixa "Seu teste grátis termina em 29/12." em 1280 e 360 px.
- Teste único: depois de ir ao Gratuito pelo Admin, o upgrade não mostra dias grátis, grava o dia anterior e bloqueia; pelo Admin, a volta fica "Sem prazo" e liberada. Conta que nunca teve teste vê 15 dias.
- Organizador bloqueado: link público abre (com ele logado no mesmo navegador); Fotógrafo e Individual bloqueado continuam vendo a escala; a vaga some para o candidato (lista vazia e 404 no detalhe) e, liberado o coordenador, volta com a candidatura.
- E-mails (teste terminando, pagamento não confirmado e bloqueado): os três gerados, com data, conta e botão para "Minha assinatura", sem marcador sobrando; aparência boa em 1280 e 360 px. Não repetiram depois de reiniciar a API. Com o e-mail desligado, `ASS_ULTIMO_AVISO` não mudou e o aviso saiu quando o e-mail voltou.
- Chamadas do SPA só para `localhost`; logs da API sem e-mail, telefone, endereço, link ou chave.

**Falhou**
1. Menor. Individual em "Minha assinatura" com o pagamento confirmado: estornar no Sandbox, chamar `Assinatura/Conferir` por fora da tela e clicar em "Agenda". Esperado: a tela mostrar a situação nova. Aconteceu: aparece o aviso de bloqueio junto de "Pagamento confirmado. Pago até 27/01/2027." até recarregar a página (depois: "Pagamento em atraso").
2. Menor (decidir antes de ligar o bloqueio). Gratuito que já usou o teste: clicar no cadeado do Financeiro, "Escolher este plano", "Confirmar troca". Esperado: saber antes que o acesso fica bloqueado até pagar. Aconteceu: a confirmação não avisa e o sucesso diz "Entre de novo para começar a usar"; ao entrar, a conta está bloqueada, perde as Vagas que tinha no Gratuito (402) e só volta ao Gratuito pelo suporte. Segue o plano como escrito (só não promete dias grátis).

**Não testado**
- Bloqueio por atraso depois dos 5 dias, exigência de conferência posterior e cancelada com mês pago: a primeira cobrança não pode ser movida para o passado sem esperar os dias.
- Asaas fora do ar e falha do banco ao ler o acesso; contestação; estorno de um segundo mês.
- SMTP real, nova tentativa após falha, limite de 20 por rodada e rodízio.
- Telas do Admin no navegador; login com Google; definir senha por código; troca obrigatória de senha com a conta bloqueada; Individual bloqueado pagando em outro aparelho; telas do Fotógrafo (escala e vagas conferidas pela API).

**Observações**
- A rotina marcou `ASS_ULTIMO_AVISO` em uma conta que não é de teste, com teste vencido no zeus. O e-mail só foi gravado em pasta; essa conta não receberá de novo o aviso de bloqueio neste banco.
- Sobraram no banco as contas `*35`; os eventos de teste foram excluídos e os 2 membros inativados (não há exclusão). As três assinaturas do Sandbox foram removidas (ficaram "Cancelada"); os clientes continuam lá.
- Fora do plano: console em desenvolvimento mostrou um `NG0100` na barra de carregamento (FuseLoadingBar); uma falha pontual de tempo de conexão com o zeus na primeira subida.

### Pendências (resolver ou decidir no plano 37, antes de ligar o bloqueio)
1. Upgrade do Gratuito que já usou o teste: avisar, antes de confirmar, que a conta entra bloqueada até pagar e que a volta ao Gratuito é pelo suporte.
2. "Minha assinatura" pode mostrar o aviso de bloqueio junto de "Pagamento confirmado" até recarregar a página, se a situação mudar por fora da tela.
3. Prazo novo de até 15 dias não gera outro e-mail de teste terminando (Menor 1 da revisão).
4. Conta com pendência permanente no Asaas nunca é bloqueada por atraso: mostrar ao Admin (Menor 2 da revisão).
5. Sem teste real: bloqueio depois dos 5 dias de atraso, contestação e envio por SMTP.

Resolvidos no plano 36: Menor 3 da revisão (cancelada volta à conferência) e o Menor da conferência (destinatário recusado de vez).
