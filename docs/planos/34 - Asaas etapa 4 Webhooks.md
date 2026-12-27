# 34 - Asaas etapa 4 Webhooks

- Data: 27/12/2026
- Commit de partida: e215be4
- Status: Concluído com pendências menores (ver "Pendências ao fechar")

## 1. Plano (engenheiro)

### Objetivo
O sistema passa a saber sozinho quando uma assinatura foi paga, atrasou, foi estornada ou contestada. "Minha assinatura" mostra pagamento
confirmado ou em atraso, e o Admin vê isso na lista e na ficha. Nada bloqueia nem libera acesso (plano 35), e tudo roda só no Sandbox.

### Como funciona
O aviso do Asaas é só uma campainha: diz qual conta mudou. A API guarda o aviso, responde 200 e, em segundo plano, consulta o Asaas e grava o
estado atual. A conferência diária usa o mesmo código. Aviso repetido, fora de ordem ou perdido não estraga nada, e não há regra por tipo.

### Referência no projeto
- Desenho: `docs/superpowers/specs/2026-12-22-pagamento-asaas-design.md`, "Etapa 4" e "Regra de acesso".
- Consulta, trava e chamadas: `Assinaturas.cs` e `AsaasTravas.cs` (`WebApi/Services/Asaas/`), `AsaasClient.cs` e `AsaasSettings.cs`
  (`CrossCutting/Services/Asaas/`).
- Segundo plano: `Services/Emails/ProcessadorPedidoNovaSenha.cs` (um escopo por item, log só com o tipo do erro).
- Entidade e map: `Assinatura.cs` e `AssinaturaMap.cs`. Duplicidade no banco: `AssinanteCadastro.EhDuplicidade`.
- SPA: `modules/assinante/assinatura/`, `modules/admin/assinantes/`, `utils/assinatura.ts` e `utils/teste-gratis.ts`.

### Passo 0: mapeamento
Não se aplica (os `CLAUDE.md` existem).

### Decisões deste plano
| Assunto | Decisão |
|---|---|
| O que guardar do aviso | Código, tipo, cliente, datas, tentativas e erro. **Muda o desenho**, que previa guardar o conteúdo: ele traz final e token do cartão |
| Pago até | Vencimento da última cobrança paga + 1 mês |
| Dias 29 a 31 | Se o vencimento caiu no último dia do mês por falta do dia contratado, a soma volta ao dia contratado. Ex.: contrato no dia 31, cobrança em 28/02, pago até 31/03 |
| Atrasada | A cobrança mais recente já resolvida está vencida, estornada por inteiro ou contestada. Cobrança ainda por vencer não conta |
| Conferência diária | Cada conta é conferida 24 h depois da última conferência, sem horário fixo. Reinício ou deploy não faz perder o dia |
| Limite de chamadas no endpoint | Nenhum: poderia pausar a fila do Asaas. O token é conferido antes de ler o corpo e de acessar o banco |
| Filtro por IP | Nenhum: os IPs do Sandbox não são publicados |
| Cadastro do webhook | À mão, no painel do Asaas |

### Parada obrigatória no Sandbox (antes de qualquer código no repositório)
Um programa temporário fora do repositório recebe os avisos pelo túnel, responde 200 e anota **só** tipo, ordem, hora e quais campos vieram
preenchidos, nunca os valores. Outro usa a chave dos User Secrets para as consultas. O túnel aponta para esse programa, não para a API.

| # | Conferir | Por que importa |
|---|---|---|
| 1 | Avisos com primeira cobrança **futura**: tipos, ordem e se todos trazem o cliente | Sem cliente não há como achar a conta |
| 2 | O mesmo com cobrança **hoje** | Caminho do pagamento confirmado |
| 3 | `GET payments?subscription=sub_...&limit=100` filtra certo, traz `id`, `status`, `dueDate`, `subscription` e `hasMore`, e qual permissão exige (suposição: `PAYMENT:READ`). Alternativa: `GET subscriptions/{id}/payments` | É a base de todo o cálculo |
| 4 | Ao chegar `PAYMENT_CONFIRMED`, a consulta já mostra a cobrança confirmada | Se não, esperar alguns segundos antes de consultar |
| 5 | Cobrança vencida: a assinatura continua `ACTIVE`? O Sandbox permite forçar o vencimento? | Outro status hoje vira "pendência" |
| 6 | Estorno total e parcial: status da cobrança em cada um | Só o total desfaz o mês |
| 7 | Assinatura removida e cliente excluído: as cobranças pagas ainda aparecem? | Preservar o "pago até" |
| 8 | Responder 500 uma vez: o aviso volta com o mesmo código? | Confirma a regra do repetido |
| 9 | Primeira cobrança no dia 31: qual é a segunda data | Confirma a soma do mês |

Se os itens 1 ou 3 falharem, o plano volta ao engenheiro. Os outros só ajustam as listas da etapa 3. Contestação provavelmente não pode ser
provocada no Sandbox: testar com resposta simulada. Registrar tudo na seção 4.

### Back-end
Cada etapa termina com `dotnet build` sem erros.

**Etapa 1: tabela, colunas e migration**

Entidade `AsaasEvento`, tabela `ASAASEVENTOS`, prefixo `AEV_` (nomes aprovados pelo colaborador). "Recebido em" é o `CreatedAt`.

| Campo | Tipo | Uso |
|---|---|---|
| `AEV_CODIGO` | varchar(150), único | código do aviso |
| `AEV_TIPO` | varchar(80) | tipo, só para consulta |
| `AEV_CLIENTE` | varchar(50), nulo | código `cus_...` |
| `AEV_DATA` | data e hora, nulo | data informada pelo Asaas |
| `AEV_PROCESSADO_EM` | data e hora, nulo | nulo = pendente |
| `AEV_TENTATIVAS` | int | quantas vezes falhou |
| `AEV_PROXIMA_TENTATIVA` | data e hora, nulo | quando tentar de novo |
| `AEV_ERRO` | varchar(60), nulo | nome curto do erro, nunca a mensagem |

- Índice em (`AEV_PROCESSADO_EM`, `AEV_PROXIMA_TENTATIVA`).
- `ASSINATURAS` ganha `ASN_PAGO_ATE` (date, nulo) e `ASN_PROXIMA_CONFERENCIA` (data e hora, nulo), com índice em (`ASN_STATUS`,
  `ASN_PROXIMA_CONFERENCIA`).
- Migration `AsaasEventos`: só a tabela, as duas colunas e os índices. É criada, nunca aplicada à mão: a API aplica ao iniciar.

**Etapa 2: receber o aviso**
- Configuração `Asaas:WebhookToken`, em `AsaasSettings`. É segredo: vazia no `appsettings.json`, User Secrets no computador e
  `AGENDA_ASAAS_WEBHOOK_TOKEN` no compose. Válida com 32 a 255 caracteres, sem espaços e diferente da `ApiKey`. Inválida = endpoint
  desligado, com o motivo (sem o valor) no log da subida, em `AsaasAvisoInicial`.
- `AsaasWebhookController`, anônimo: `POST api/AsaasWebhook/Receber`, `no-store`, corpo de até 256 KB, nesta ordem:

| Situação | Resposta |
|---|---|
| Pagamento desligado, ou token não configurado ou inválido | 404 |
| Cabeçalho `asaas-access-token` ausente, repetido ou errado | 401, sem ler o corpo nem acessar o banco |
| Corpo acima do limite | 413 |
| Corpo ilegível, sem código ou com código maior que a coluna | 200, sem gravar, com aviso no log. Um erro aqui pausaria a fila, e a conferência diária cobre |
| Aviso novo | grava, acorda o processamento e responde 200 |
| Código já gravado, inclusive em duas chegadas simultâneas | 200, sem gravar |
| Banco indisponível ou gravação acima de 8 segundos (o Asaas espera 10) | 503, para o Asaas reenviar |

- O token é comparado em tempo constante.
- Do corpo, ler só `id`, `event`, `dateCreated` e o `customer` de `payment`, `subscription` ou `checkout`. Campo desconhecido é ignorado.
- Nunca consulta o Asaas durante a requisição.

**Etapa 3: consultar e gravar o estado**

*Nova chamada no `AsaasClient`*: cobranças de uma assinatura, por `EnviarAsync`, 15 s, sem repetição. `hasMore` verdadeiro, lista ausente, item
incompleto ou de outra assinatura conta como falha. Cem cobranças mensais são mais de 8 anos: não é preciso paginar.

*Proteção contra segunda assinatura*: hoje parte de `Assinaturas.cs` só reconhece a linha Ativa. Quem tem linha Atrasada poderia assinar de
novo. Criar uma única definição de "vigente" (Ativa ou Atrasada) e usá-la em:

| Lugar | Mudança |
|---|---|
| `ConsultarEAtualizarAsync`, busca pelo código da linha que não veio na lista | vale para vigente |
| idem, linha cuja assinatura foi removida ou encerrada vira Cancelada | vale para vigente |
| idem, gravação da assinatura encontrada | não rebaixar Atrasada para Ativa: quem decide é o cálculo das cobranças |
| `ConferirAsync`, "existe assinatura, mas nenhuma linha" | vale para vigente |
| `ObterSituacaoAsync` e `Auth/TesteGratis` | já tratam as duas: só usar a definição única |

As demais regras do plano 33 não mudam.

*Cálculo do pagamento* (função pura), para cada linha da conta com código de assinatura, inclusive Cancelada:

| Status da cobrança no Asaas | Conta como |
|---|---|
| `CONFIRMED`, `RECEIVED`, `RECEIVED_IN_CASH`, `DUNNING_RECEIVED`, `REFUND_REQUESTED`, `REFUND_IN_PROGRESS` | paga (estorno ainda não concluído não desfaz) |
| `OVERDUE`, `DUNNING_REQUESTED` | vencida |
| `REFUNDED`, `CHARGEBACK_REQUESTED`, `CHARGEBACK_DISPUTE`, `AWAITING_CHARGEBACK_REVERSAL` | desfeita |
| `PENDING`, `AWAITING_RISK_ANALYSIS` | em aberto, não muda nada |
| qualquer outro | falha: não grava nada |

- "Pago até" sai do maior vencimento entre as pagas. Estornar a última volta ao mês anterior; estornar uma antiga não muda nada. Se o Asaas
  vence a contestação, a cobrança volta a ser paga, e o mês também.
- Status da linha vigente: a cobrança mais recente entre pagas, vencidas e desfeitas é paga, ou não há nenhuma = Ativa; senão, Atrasada.
  Empate no vencimento: vale a paga. Linha Cancelada continua Cancelada e só atualiza o "pago até".
- **Nunca derrubar "pago até" por falha**: qualquer erro mantém o que estava. Lista vazia numa linha que já tem "pago até" conta como
  pendência, não como "nada pago".

*Quem usa*
- Um método novo em `Assinaturas` faz, dentro da trava da conta, `ConsultarEAtualizarAsync` e depois o cálculo. Devolve um resultado
  (atualizada, ocupada, falha, limite ou chave recusada, pendência), sem depender do texto do erro.
- `Conferir` passa a calcular o pagamento também. Falha **só** nas cobranças vai ao log e não vira erro na tela. `Assinar` não muda.
- Sucesso marca a próxima conferência para 24 h depois; falha ou pendência, para 1 h depois.
- Nenhuma transação do banco fica aberta durante chamada ao Asaas.

**Etapa 4: processamento em segundo plano**
- `AsaasEventosProcessador` (`BackgroundService` em `WebApi/Services/Asaas/`). Acorda quando chega aviso e, por segurança, a cada minuto. O que
  está pendente fica no banco: sobrevive a reinício. Sem chave, não faz nada.
- **Avisos**: espera 3 s para juntar os que chegam em sequência, lê os pendentes, agrupa por cliente e consulta cada conta **uma vez**. Marca como
  processados só os avisos lidos antes da consulta; os que chegarem durante ficam para a volta seguinte.
- **Achar a conta**: pelo código do cliente no ambiente em uso, em `ASSINANTES` ou em `ASSINATURAS` (o cliente pode ter sido refeito).

| Caso | O que fazer |
|---|---|
| Sem cliente, cliente desconhecido, conta que não existe ou aviso de outro ambiente | Marcar como processado, com o erro. Não tentar de novo |
| Pendência (duas assinaturas, por exemplo) | Marcar como processado, com o erro. A conferência diária tenta de novo |
| Trava ocupada ou falha do Asaas | Tentar de novo em 1, 5, 15 e 60 minutos e depois a cada 6 h. Na oitava falha, desistir: a conferência diária assume |
| 429, 401 ou 403 | O mesmo, e parar a rodada inteira |

- **Conferência diária**: depois dos avisos, a cada minuto, até 20 contas com conferência vencida, uma por vez, com 2 s entre elas. Entram:
  linhas Ativa e Atrasada; Cancelada com "pago até" de hoje em diante; Aguardando cujo Checkout venceu há mais de 10 minutos e menos de 2 dias
  (aviso perdido de quem pagou e não voltou).
- **Limpeza**: uma vez por dia, apagar avisos processados recebidos há mais de 90 dias (o Asaas só guarda 14).
- Erro numa conta não interrompe as outras nem derruba a API.
- **Log**: só `AssinanteId`, tipo do erro, código HTTP e quantidades. Nunca corpo, token, código do aviso ou do cliente. O log HTTP padrão
  mostra o código da assinatura no endereço chamado, como já ocorre desde o plano 33.
- **Datas**: "hoje" usa o relógio de `Assinaturas` (o Dockerfile e o compose já fixam `America/Sao_Paulo`). Vencimento é data sem hora, sem
  conversão de fuso. `AEV_DATA` é só informativa.

**Etapa 5: respostas da API**
- `Assinatura/Situacao` e `Conferir`, `Assinante/Listar` e `Assinante/Obter` ganham as propriedades do contrato. A regra que escolhe a linha a
  mostrar (vigente, senão Aguardando, senão a mais nova) e a que calcula `SituacaoPagamento` ficam num ponto único.
- Na lista do Admin, uma só consulta para a página inteira. Os campos são só de saída: `Criar` e `Atualizar` os ignoram.

### Front-end
**Etapa 6: telas** (termina com `npm run build` sem erros)

"Minha assinatura", com assinatura Ativa ou Atrasada. Plano e valor continuam aparecendo, sem botões novos:

| `Pagamento` | Título | Texto |
|---|---|---|
| 1 Agendado | "Assinatura criada" | "Primeira cobrança em DD/MM/AAAA." |
| 2 Confirmado | "Pagamento confirmado" | "Pago até DD/MM/AAAA." |
| 3 EmConfirmacao | "Confirmando seu pagamento" | "Isso pode levar alguns minutos." |
| 4 EmAtraso | "Pagamento em atraso" | "Fale com o suporte." e, se houver, "Pago até DD/MM/AAAA." |

- Em `EmConfirmacao`, a tela confere ao abrir e ao voltar o foco, com o intervalo mínimo que já existe. Sem nova repetição automática.

Admin, **lista**: na coluna do teste, que passa a se chamar "Teste / Assinatura", um selo abaixo do teste. **Ficha**: linha "Assinatura:" junto
de "Teste grátis:", inclusive no celular, onde a coluna não aparece.

| Situação | Selo |
|---|---|
| Nunca assinou, ou pagamento desligado | nenhum na lista; "Sem assinatura" na ficha |
| Aguardando | "Assinatura não concluída" |
| Agendado | "1ª cobrança em DD/MM/AAAA" |
| Confirmado | "Pago até DD/MM/AAAA" (verde) |
| EmConfirmacao | "Confirmando pagamento" (âmbar) |
| EmAtraso | "Em atraso" (vermelho) |
| Cancelada | "Cancelada" e, se houver, "pago até DD/MM/AAAA" |

- Arquivos: tela e `utils/assinatura.ts`, `SituacaoAssinatura.ts`, `AssinanteListItem.ts`, `Assinante.ts`, enum novo `SituacaoPagamento.ts`, lista
  e ficha em `modules/admin/assinantes/`. Sem rota, menu ou environment novo.
- Datas sem `new Date(texto)`: usar `utils/data-evento.ts`.

### App (Flutter)
Não se aplica.

### Contrato back ↔ front
Enum `SituacaoPagamento`, avaliado nesta ordem e nulo sem assinatura Ativa ou Atrasada:

| Valor | Quando |
|---|---|
| 4 `EmAtraso` | linha Atrasada |
| 2 `Confirmado` | "pago até" de hoje em diante |
| 1 `Agendado` | sem "pago até" e primeira cobrança depois de hoje |
| 3 `EmConfirmacao` | o resto |

| Resposta | Propriedades novas |
|---|---|
| `Assinatura/Situacao` e `Conferir` | `Pagamento` (número ou nulo), `PagoAte` ("AAAA-MM-DD" ou nulo) |
| `Assinante/Listar` (item) e `Obter` | `AssinaturaStatus` (`StatusAssinatura` ou nulo), `AssinaturaPagamento` (número ou nulo), `AssinaturaPagoAte` e `AssinaturaPrimeiraCobranca` (data ou nulo) |

`StatusAssinatura` não muda (1 Aguardando, 2 Ativa, 3 Atrasada, 4 Cancelada). Nenhum código do Asaas sai na resposta.

### Critérios de pronto
1. O mesmo aviso enviado duas vezes, inclusive ao mesmo tempo, gera uma linha e responde 200 nas duas.
2. Token errado ou ausente responde 401 sem ler o corpo nem acessar o banco. Token não configurado responde 404.
3. O endpoint não chama o Asaas e não tem limite de requisições.
4. Nenhuma coluna, log ou resposta traz conteúdo do aviso, cartão, token ou chave.
5. O código não decide nada pelo tipo do aviso. Aviso e conferência diária chamam o mesmo método.
6. Conta com linha Atrasada não recebe link de pagamento, mesmo com a lista do Asaas vazia: a assinatura é consultada pelo código.
7. Falha, lista incompleta, lista vazia inesperada ou status desconhecido não alteram "pago até".
8. Estorno total ou contestação da última cobrança volta "pago até" ao mês anterior; contestação vencida pelo Asaas restaura.
9. Vencimentos em 31/01, 28/02, 29/02, 30/04 e 31/12 dão a data esperada para contratos nos dias 29, 30 e 31.
10. Vários avisos da mesma conta resultam em uma consulta por rodada.
11. Avisos pendentes são processados depois de reiniciar a API. As tentativas respeitam a espera e o limite.
12. Cliente desconhecido não gera nova tentativa nem erro na API.
13. A conferência diária corrige uma conta cujo aviso se perdeu, e um 429 interrompe a rodada.
14. Nenhuma transação do banco fica aberta durante chamada ao Asaas, e todo acesso a ele usa a trava da conta.
15. Nenhum acesso muda: conta em atraso continua usando tudo.
16. A migration só cria `ASAASEVENTOS`, as duas colunas e os índices.
17. Com a chave vazia, o processador não consulta nada, e as telas ficam como antes.
18. `CLAUDE.md` da WebApi com a seção "Publicação (IIS)" e aviso ao colaborador: se um dia a API for para o IIS, ativar `AlwaysRunning`,
    `Idle Time-out = 0` e `Preload Enabled`. No Docker atual não é preciso.
19. `dotnet build` e `npm run build` sem erros.

### Roteiro de teste no Sandbox
Preparação:
- Iniciar a API aplica a migration no zeus: o colaborador decide quando. Só um computador com a chave configurada por vez, porque a trava fica
  na memória e o banco é compartilhado.
- Criar o token com `openssl rand -hex 32` e gravá-lo nos User Secrets. Incluir na chave a permissão confirmada na parada.
- Túnel (`cloudflared`) só para um repassador temporário, fora do repositório, que aceita apenas `POST /api/AsaasWebhook/Receber` e responde 404
  ao resto. **Nunca direto para a porta 5289**: a API local está ligada ao zeus. Antes de cadastrar a URL, confirmar por ela o 404 em `/swagger`
  e em `/api/Auth/ConfiguracaoLogin`. Fechar o túnel e trocar o token no fim.
- Quase tudo pode ser testado sem túnel, com um `POST` local: o aviso é só a campainha, e a API consulta o Asaas de verdade.
- No painel do Sandbox, criar o webhook: endereço do túnel + `/api/AsaasWebhook/Receber`, o token, envio **sequencial**, e-mail para o aviso de
  fila pausada e os eventos do desenho, mais `PAYMENT_DELETED`, `PAYMENT_PARTIALLY_REFUNDED`, `PAYMENT_CHARGEBACK_DISPUTE` e
  `PAYMENT_AWAITING_CHARGEBACK_REVERSAL`. Apagar o webhook no fim.

| Teste | Resultado esperado |
|---|---|
| Assinar com primeira cobrança futura e fechar a aba | A conta fica Ativa sozinha; a tela mostra a data da cobrança |
| Assinar com cobrança hoje | "Pagamento confirmado" e "Pago até" um mês depois |
| Forçar o vencimento, se o Sandbox permitir | "Pagamento em atraso" e selo vermelho no Admin |
| Conta em atraso chamar `Assinar` pela API | Recusa: já existe assinatura |
| Pagar a cobrança vencida | Volta a "Pagamento confirmado" |
| Estorno total e estorno parcial no painel | O total desfaz o mês; o parcial não muda nada |
| Remover a assinatura no painel | Cancelada, com "pago até" mantido |
| Repetir um aviso pelo terminal; enviar com token errado | 200 sem linha nova; 401 |
| Desligar a API, gerar avisos e ligar | O Asaas reenvia, e tudo é processado |
| Fechar o túnel, pagar e vencer a conferência da conta | A conferência diária corrige |
| Chave sem a permissão de cobranças | "Pago até" não muda, e o erro fica no aviso |
| Tela do assinante, lista e ficha do Admin, também em 360 px | Sem corte nem rolagem lateral |

Com respostas simuladas, fora do repositório: contestação e reversão, 429, tempo esgotado, status desconhecido, `hasMore`, lista vazia, dois
avisos simultâneos, reinício no meio, meses curtos e cada linha da tabela de "vigente".

### Riscos até a etapa 7
- **Servidor**: chave e token continuam vazios, e nenhum webhook de produção é cadastrado. Em produção o endereço será
  `https://quemclica.com.br/api/AsaasWebhook/Receber`, sem `www`: o `www` redireciona, e o Asaas não segue redirecionamento.
- **Cancelar e assinar de novo com mês pago**: a primeira cobrança ainda não respeita o "pago até" (plano 36).

### Fora do escopo
- Planos 35 (bloqueio, tolerância e e-mails), 36 (cancelar, trocar cartão, fatura e histórico) e 37 (filtro de atrasados, tela de avisos com erro e
  produção).
- Cadastrar o webhook pela API, reprocessar avisos por botão e avisar o Admin de erro.
- Mais de uma instância da API e teste de carga.

### Decidido pelo colaborador (27/12/2026)
1. O aviso é só uma campainha, e o conteúdo dele não é guardado.
2. Nomes no banco: `ASAASEVENTOS` (`AEV_`), `ASN_PAGO_ATE` e `ASN_PROXIMA_CONFERENCIA`.
3. Estorno total ou contestação da última cobrança aparece como "Pagamento em atraso".
4. Conferência no Sandbox autorizada, com dados fictícios. A chave temporária para simular atraso e contestação só pode ser criada por ele, no
   painel do Asaas. Sem ela, usar a chave atual e registrar na seção 4 o que não foi testado.
5. Túnel com `cloudflared`, só para o programa temporário.
6. Plano aprovado sem a leitura do texto final: ele estava fora do computador e pediu para seguir com as recomendações, sem parar, e mostrar
   no fim o que foi definido por nós. Na lista do Admin, foi definido o selo na coluna "Teste / Assinatura".

### Documentação a atualizar
- Desenho: o conteúdo do aviso não é guardado, e a conferência diária cobre todas as assinaturas vigentes.
- `CLAUDE.md` da raiz: módulo 34, `Asaas:WebhookToken` e o endpoint anônimo.
- `AgendaFotografo.WebApi/CLAUDE.md`: endpoint, processador, cálculo, "vigente" e "Publicação (IIS)".
- `AgendaFotografo.Infra.Data/CLAUDE.md`: tabela, colunas e migration.
- `AgendaFotografo.WebSPA/CLAUDE.md`: estados da tela, enum e selo do Admin. Sai a regra "a tela nunca diz pago".
- `docs/deploy.md` e `docker-compose.yml`: `AGENDA_ASAAS_WEBHOOK_TOKEN` (vazio até a etapa 7), permissão nova da chave, cadastro do webhook e
  como reativar a fila pausada. O `nginx.conf` não muda.

## 2. Execução (pedreiros)

### Back-end

**Etapas 1 e 2 construídas (27/12/2026).** Faltam as etapas 3 a 5. `dotnet build` sem erros.

- Arquivos criados: `Domain/Entities/AsaasEvento.cs`, `Infra.Data/Mapping/AsaasEventoMap.cs`, `Infra.Data/Migrations/20261227184805_AsaasEventos*`,
  `WebApi/Controllers/AsaasWebhookController.cs`, `WebApi/Services/Asaas/AsaasAvisoLeitura.cs` e `AsaasEventosSinal.cs`.
- Arquivos alterados: `Assinatura.cs`, `AssinaturaMap.cs`, `EfDbContext.cs`, snapshot, `AsaasSettings.cs`, `AsaasAvisoInicial.cs`, `Setup.cs`,
  `appsettings.json`, `docker-compose.yml`, `docs/deploy.md` e os `CLAUDE.md` de Infra.Data e WebApi.
- Endpoints: `POST api/AsaasWebhook/Receber` (anônimo).
- Migration: `AsaasEventos` (criada, não aplicada).
- Ponto para a etapa 4: `AsaasEventosSinal` (singleton, `Acordar()` / `EsperarAsync(limite, ct)`); pendente = `AEV_PROCESSADO_EM` nulo e
  `AEV_PROXIMA_TENTATIVA` nula ou vencida.
- Desvios do plano: nenhum no comportamento. Decisões de detalhe:
  - a action não recebe `CancellationToken` (usa `HttpContext.RequestAborted`), para o MVC não ler o corpo antes do token;
  - as gravações são uma por vez, para o repetido simultâneo não gerar no log do EF o erro de duplicidade com o código do aviso;
  - os 8 segundos valem para a leitura do corpo e a gravação juntas;
  - espaços nas pontas do token são cortados, como já é feito com a chave; no meio, o token é inválido;
  - `AEV_TIPO` é obrigatório e fica vazio quando o aviso não traz o tipo; cliente com mais de 50 caracteres fica nulo;
  - token recusado não gera log (o endpoint é público).
- Verificado com programa temporário, sem o banco real nem o Asaas: 404, 401 sem ler o corpo, 413, 200 ilegível, novo, repetido, simultâneo,
  503 (gravação lenta e banco fora) e logs sem código, cliente, token, chave ou cartão.

**Etapas 3, 4 e 5 construídas (27/12/2026).** `dotnet build` sem erros.

- Arquivos criados: `CrossCutting/Services/Asaas/Models/AsaasCobranca.cs`; `WebApi/Services/Asaas/AsaasPagamentoCalculo.cs`,
  `AsaasEventosProcessador.cs` e `AssinaturaExibicao.cs`; `WebApi/Models/Assinatura/SituacaoPagamento.cs`.
- Arquivos alterados: `Assinatura.cs`, `StatusAssinatura.cs` (comentário), `AsaasClient.cs`, `Assinaturas.cs`, `Setup.cs`, `AuthController.cs`,
  `AssinanteController.cs`, `SituacaoAssinaturaResponse.cs`, `AssinanteListItem.cs`, `AssinanteModel.cs`, `CLAUDE.md` (raiz e WebApi), desenho
  e `docs/deploy.md`.
- Endpoints com propriedades novas: `Assinatura/Situacao` e `Conferir`, `Assinante/Listar` e `Obter`. Migration: nenhuma nova.
- Desvios do plano:
  - as propriedades da assinatura saem em toda resposta com a ficha (também `Atualizar`, `Inativar`, `Ativar`, `RedefinirAcesso` e
    `AlterarPlano`), para a tela não perder a linha "Assinatura" depois de salvar.
- Decisões de detalhe:
  - cobrança `deleted`: paga ou desfeita continua contando; vencida, em aberto ou desconhecida é ignorada;
  - status desconhecido conta como falha (tenta de novo); lista vazia com "pago até" conta como pendência;
  - problema no cálculo de uma linha não impede gravar as outras; falha do Asaas não grava nenhuma;
  - assinatura no Asaas sem linha no banco, em segundo plano, é pendência;
  - conta com trava ocupada na conferência diária não é marcada e volta no minuto seguinte;
  - a conferência diária roda no máximo uma vez por minuto, mesmo que avisos acordem o processamento antes;
  - até 500 avisos por rodada.
- Verificado com programa temporário (SQLite em memória e Asaas simulado, 154 verificações): "vigente", status de cobrança, meses curtos,
  falhas, `hasMore`, lista vazia, status desconhecido, trava, 429, esperas e limite de oito, agrupamento, aviso chegando durante a consulta,
  retomada, seleção e limite da conferência diária, limpeza, parada durante uma chamada, respostas do Admin e do assinante. O SQL das consultas
  novas foi gerado pelo Pomelo sem conectar.
- Não verificado: execução no MySQL real, o Asaas real e um `Program.cs` iniciado de verdade.

### Front-end

**Etapa 6 construída (27/12/2026).** `npm run build` sem erros.

- Arquivos criados: `models/enums/SituacaoPagamento.ts`.
- Arquivos alterados (em `AgendaFotografo.WebSPA/`): `utils/assinatura.ts`, `SituacaoAssinatura.ts`, `StatusAssinatura.ts` (comentário),
  `AssinanteListItem.ts`, `Assinante.ts`, tela `assinatura-index` (`.ts` e `.html`), lista e ficha em `modules/admin/assinantes/` e `CLAUDE.md`.
- Rotas e menu: nada novo. Permissões: nada novo.
- Desvios do plano: nenhum. Decisões de detalhe:
  - com assinatura Atrasada, a tela e o selo mostram atraso mesmo que o `Pagamento` não venha; Ativa sem `Pagamento` mostra "Assinatura criada";
  - a tela deixou de mostrar "A confirmação do pagamento pode levar alguns minutos" com a primeira cobrança: o estado 3 cobre;
  - ícone do atraso em vermelho (era âmbar); o da confirmação é um relógio âmbar;
  - cancelada com mês pago aparece em uma linha só: "Cancelada, pago até DD/MM/AAAA";
  - a ficha calcula o selo só com a resposta do `Obter`, para Bloquear, Reativar e Alterar plano não o apagarem.
- Verificado no navegador (Edge sem janela, build servido com a API simulada): os 4 estados da tela em 1280 e 360 px, sem botões nem rolagem
  lateral; em confirmação, `Conferir` ao abrir e ao voltar o foco, e nos outros estados nenhuma chamada; os 8 casos do selo na lista (1280 px) e
  na ficha (1280 e 360 px); sem exceções no console.
- Observado, sem mudança: em 1280 px a tabela de Assinantes já rolava na horizontal dentro do quadro (1355 para 1216 px), com a mesma largura com
  ou sem os selos. Abaixo de 960 px a coluna do selo segue a regra da coluna do teste (some abaixo de `md`).
- Não verificado: a API real (back-end em construção) e o Asaas.

## 3. Revisão (revisor)

### Rodada 1 (27/12/2026)

- Veredito: Aprovado, sem ajustes obrigatórios (6 pontos menores)
- Build: `dotnet build` OK (0 erros; aviso NU1903 de pacote, sem relação com esta obra); `npm run build` OK
- Revisão feita por leitura do código. Nada foi executado contra banco, API ou Asaas.

**Pontos fortes**
- Segunda assinatura: "vigente" tem uma definição só (`Assinatura.cs`), e a linha Atrasada que não vem na lista é consultada pelo código
  (`Assinaturas.cs:433`). Sem resposta conclusiva, vira pendência e nenhum link sai.
- "Pago até" só é gravado depois de todas as consultas (`Assinaturas.cs:248-282`); falha, lista incompleta ou vazia e status desconhecido não o tocam.
- Endpoint na ordem do plano: 404, 401 sem ler o corpo nem abrir o banco, 413, e 200 só depois do `SaveChanges` (`AsaasWebhookController.cs:51-78`).
- Só são concluídos os avisos lidos antes da consulta (`AsaasEventosProcessador.cs:128,166`). Um aviso que chega durante ela mantém o sinal e é tratado na volta seguinte.
- Toda conferência, com sucesso ou falha, marca a próxima (24 h ou 1 h): conta que falha sempre não ocupa a fila a cada minuto.

**Critérios de pronto**

| # | Resultado pela leitura |
|---|---|
| 1 a 3 | Cumpridos: `AsaasWebhookController.cs:51-53, 98-118`, índice único em `AsaasEventoMap.cs` |
| 4 | Cumprido: `AsaasAvisoLeitura.cs:36-43` lê só quatro dados; logs só com tipo do erro, `AssinanteId` e quantidades |
| 5 | Cumprido: `AEV_TIPO` nunca é lido; os dois caminhos usam `AtualizarContaAsync` (`AsaasEventosProcessador.cs:162, 275`) |
| 6 | Cumprido: `Assinaturas.cs:334, 433-450, 502` |
| 7 | Cumprido: `AsaasClient.cs:179`, `AsaasPagamentoCalculo.cs:44-47, 64` (ver Menor 1) |
| 8 e 9 | Cumpridos: `AsaasPagamentoCalculo.cs:66-78, 85-92`; as datas do critério 9 foram conferidas à mão |
| 10 a 13 | Cumpridos: `AsaasEventosProcessador.cs:137-177, 221-239, 246-279` |
| 14 | Cumprido: nenhuma transação aberta em `Assinaturas`; as consultas do processamento ficam na trava (`Assinaturas.cs:196`) |
| 15 | Cumprido: nada no diff mexe em módulos, filtro ou login |
| 16 | Cumprido: migration com uma tabela, duas colunas anuláveis e três índices |
| 17 | Cumprido: `AsaasEventosProcessador.cs:59`; Admin e assinante recebem nulos |
| 18 e 19 | Cumpridos |

Contrato com o SPA: nomes, valores do enum e datas conferem nos dois lados.

**Crítico**

Nenhum

**Importante**

Nenhum

**Menor**
1. `AsaasPagamentoCalculo.cs:76-78` (back): com "pago até" gravado, uma lista que só traz cobranças em aberto o apaga. Segue a letra do plano e
   tem um caso legítimo (recebimento em dinheiro desfeito), mas uma lista incompleta sem `hasMore` teria o mesmo efeito. Hoje só muda a tela.
   Decidir antes do plano 35, quando isso passar a bloquear: tratar como pendência quando não há cobrança paga nem desfeita.
2. `Assinaturas.cs:260` (back): com duas linhas com problema, vale o último resultado. "Falha" seguida de "Pendência" conclui o aviso sem nova
   tentativa. Do mesmo modo, `Assinaturas.cs:200` devolve Pendência mesmo depois de um 429, e a rodada não para. Raro, e a conferência em 1 h
   cobre. Corrigir dando prioridade a limite, depois falha, depois pendência.
3. `Assinaturas.cs:270-273` (back): o prazo de 90 s estourado nas cobranças não deixa log. Em `Conferir`, a falha some por completo, e o plano
   pede que ela vá ao log. Incluir um aviso com `AssinanteId`.
4. `AssinanteController.cs:357, 450, 538, 599` (back): a assinatura é consultada também em `Atualizar`, `RedefinirAcesso`, `AlterarPlano` e
   Bloquear/Reativar, mas a ficha usa só a do `Obter`. Sobra, e fica depois do commit: se essa leitura falhar, a tela mostra erro numa ação já
   feita (em `RedefinirAcesso`, perde a senha temporária). O nome do plano já tinha o mesmo risco. Deixar só no `Obter`.
5. `docs/deploy.md` e `CLAUDE.md` (raiz) usam o texto certo, mas a linha 118 do `CLAUDE.md` ainda diz "back-end construído": o front-end também está.
6. `AsaasPagamentoCalculo.cs:57` (back): sem defeito, só atenção no plano 35. `DUNNING_REQUESTED` e as contestações deixam a conta Atrasada no
   mesmo dia, sem distinguir de uma cobrança vencida.

**Não verificado**
- SQL no MySQL real (agrupamento da conferência diária, `ExecuteUpdate`) e a migration aplicada: conferir na primeira subida da API.
- As verificações com programa temporário e no navegador descritas em "2. Execução" são relato dos construtores; não foram repetidas.
- No Sandbox (seção 4): estorno parcial, contestação, avisos de um Checkout pago e a terceira cobrança de um contrato no dia 31.
- Nome da permissão de leitura de cobranças da chave: conferir no painel do Asaas.

**Aviso ao colaborador (rotina agendada)**: no Docker atual não há nada a configurar. Se um dia a API for para o IIS, ativar `AlwaysRunning`,
`Idle Time-out = 0` e `Preload Enabled`, como está em "Publicação (IIS)" no `CLAUDE.md` da WebApi.

## 4. Testes (testador)

### Conferência no Sandbox antes de construir (27/12/2026)
Feita com programas temporários fora do repositório, túnel `cloudflared` só para o receptor, clientes e cartões fictícios. As assinaturas foram
criadas direto pela API do Asaas, e não pelo Checkout. Webhook, clientes e túnel removidos no fim.

| # | Resultado |
|---|---|
| 1. Cobrança futura | `SUBSCRIPTION_CREATED` e `PAYMENT_CREATED` (`PENDING`), os dois com o cliente. A ordem entre eles varia |
| 2. Cobrança hoje | Os mesmos dois e `PAYMENT_CONFIRMED`. `PAYMENT_CREATED` já pode vir como `CONFIRMED` |
| 3. Consulta | `payments?subscription=...&limit=100` filtra certo e traz os campos e `hasMore`. A chave atual já tem a permissão (o nome dela não foi conferido) |
| 4. Consulta logo após pagar | Já mostra `CONFIRMED` |
| 5. Atraso | A assinatura continua `ACTIVE`, e a cobrança fica `OVERDUE`. O Sandbox força com `POST sandbox/payment/{id}/overdue`, que também muda o vencimento para 2 dias antes. Paga com cartão, volta a `CONFIRMED` |
| 6. Estorno | Total: `REFUNDED`, e a assinatura continua `ACTIVE`. **Parcial não testado**: o Asaas só aceita no dia seguinte ao pagamento |
| 7. Remoção | Assinatura removida ou cliente excluído: `INACTIVE` com `deleted: true`, e as cobranças pagas e estornadas continuam na lista. As pendentes somem |
| 8. Reenvio | Depois do 500, o aviso voltou em 32 s com o mesmo código, e os seguintes esperaram na fila |
| 9. Dia 31 | Primeira em 31/01, segunda em 28/02. A terceira não foi vista |

- Todos os avisos trouxeram o cliente, inclusive `CHECKOUT_CREATED` e `CHECKOUT_CANCELED`. O código do aviso tinha 45 caracteres.
- O conteúdo do aviso traz o estado na hora do envio, não na do acontecimento (`CHECKOUT_CREATED` chegou como `CANCELED`). Reforça a campainha.
- O cadastro do webhook exige e-mail.
- **Para o plano 36**: pagar a cobrança vencida com outro cartão, pela API, trocou o cartão da assinatura (de Visa para Mastercard). Falta
  confirmar pela página da fatura.
- Não testados: contestação, estorno parcial e avisos de um Checkout pago.

### Teste no navegador (27/12/2026)
- Resultado: Aprovado
- Ambiente: banco zeus confirmado pela trava; API e SPA subidos pelo testador e parados no fim (migration `AsaasEventos` aplicada no zeus na
  primeira subida); avisos reais do Asaas Sandbox pelo túnel e repassador da sessão principal
- Perfis usados: Admin (admin@agendafotografo.com.br), Assinante (teste.hoje34, teste.futura34 e teste.multi34), Fotografo (teste.fotografo31)

**Passou**
- Migration aplicada sem erro; processador sem falha nem erro de tradução de consulta no MySQL.
- Contas antigas com assinatura preenchidas sozinhas pela conferência diária (semfone33: pago até 27/01/2027; vencido33: 25/01/2027; p500x33:
  1ª cobrança em 21/01/2027; p499x33: Cancelada).
- Checkout pago sem voltar à tela, com cobrança hoje ("Pagamento confirmado", pago até 27/01/2027) e futura (1ª cobrança em 11/01/2027). Avisos
  reais chegaram com 200.
- Atraso (com e sem "pago até"), `Assinar` recusado em atraso ("Sua conta já tem uma assinatura."), pagamento da vencida, estorno total da
  última cobrança (volta ao mês anterior), estorno e vencimento de cobrança antiga (não mudam nada) e remoção (Cancelada, "pago até" mantido).
- Tela do assinante (confirmado, em atraso com e sem "pago até", cancelada) em 1280 e 360 px; selos na lista (1280 px) e na ficha (1280 e
  360 px); a linha "Assinatura" continua na ficha depois de Bloquear e Reativar.
- Endpoint: sem token, token errado ou vazio = 401 sem consulta ao banco; token não configurado = 404; corpo ilegível, vazio, sem código, código
  enorme ou array = 200 sem gravar; acima do limite = 413; cliente desconhecido = 200, sem conta e sem erro; repetido e 10 em paralelo = 200 com
  uma só gravação; `no-store` em todas.
- Vários avisos da mesma conta em uma consulta; aviso pendente processado depois de reiniciar a API; com a API fora, o Asaas reenviou e tudo foi
  processado.
- Conta em atraso usa o sistema (criou e excluiu evento). Fotógrafo sem regressão; `Assinatura/*` = 401 anônimo e 403 para Fotógrafo e Admin.
- Logs sem token, chave, conteúdo do aviso, código do aviso ou cartão. Sem erros no console do navegador.

**Falhou**
Nenhum

**Observações (não são falha deste plano)**
1. Cancelada com mês pago (teste.hoje34): "Minha assinatura" não cita o "pago até" e o botão "Assinar" anuncia "A primeira cobrança é hoje".
   É o risco já registrado para o plano 36.
2. O log HTTP padrão mostra o código `cus_` no `PUT customers/{id}` feito ao assinar (vem do plano 32, não dos avisos).
3. Durante o teste houve alguns `Connect Timeout` com o zeus em telas (Início, eventos, avisos), sem relação com os avisos.
4. Na lista do Admin, em 1280 px, os selos com data quebram em duas linhas.

**Não testado**
- Estorno parcial (o Asaas só aceita no dia seguinte) e contestação (não se provoca no Sandbox).
- Tela e selo "Confirmando pagamento" (não houve como deixar uma conta nesse estado sem esperar o vencimento).
- Conferência diária corrigindo um aviso perdido (a próxima é 24 h depois); só o primeiro preenchimento foi visto.
- 429, tempo esgotado, chave sem a permissão de cobranças, status desconhecido, 503 com banco fora, limpeza de 90 dias e datas nos dias 29 a 31.
- Conteúdo da tabela `ASAASEVENTOS` (sem SQL): a gravação única foi conferida pelo log da API.
- Ficaram no banco: as três contas `*34` e algumas linhas de aviso fictícias (`evt_t34_*`), apagadas pela limpeza em 90 dias.

### Pendências ao fechar (27/12/2026)
1. **Antes do plano 35**: decidir se uma lista só com cobranças em aberto pode apagar o "pago até" (Menor 1 da revisão), e se contestação e
   estorno bloqueiam como uma cobrança vencida (Menor 6).
2. **Plano 36**: conta cancelada com mês pago ainda pode assinar com cobrança no dia e pagar o mês duas vezes. Usar o "pago até".
3. Menores 2, 3 e 4 da revisão, não corrigidos. O 4 merece atenção: se a leitura da assinatura falhar ao redefinir o acesso, a senha temporária
   já gerada não aparece. O Menor 5 (texto do `CLAUDE.md`) foi corrigido.
4. Sem teste real: estorno parcial, contestação, estado "Confirmando pagamento" e conferência diária corrigindo um aviso perdido.
5. No Sandbox não ficou webhook. Sem ele, só a conferência diária atualiza as contas. Para usar de novo, seguir o `docs/deploy.md`.
