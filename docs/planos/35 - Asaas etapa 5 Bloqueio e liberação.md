# 35 - Asaas etapa 5 Bloqueio e liberação

- Data: 27/12/2026
- Commit de partida: 7cd5399
- Status: Em revisão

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

## 3. Revisão (revisor)

## 4. Testes (testador)
