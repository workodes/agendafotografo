# Pagamento por assinatura mensal com o Asaas

- Data: 22/12/2026
- Origem: conversa com o colaborador
- Situação: **aprovado pelo colaborador em 22/12/2026**
- Tamanho: projeto, dividido em 7 etapas (um plano em `docs/planos/` por etapa, do 31 ao 37)

## Intenção e porquê
Cobrar pelos planos pagos do quemclica mês a mês, como a Netflix: a pessoa assina com o cartão, é cobrada sozinha todo mês e cancela quando quiser. Quem não paga perde o acesso.

## Decidido pelo colaborador
- Provedor: Asaas.
- Só cartão de crédito. Pix e boleto ficam de fora.
- Cobrança mensal.
- Entrega por etapas, começando pela autenticação.
- Regra de 09/12/2026, para teste vencido ou falta de pagamento:
  - **Organizador**: bloqueia tudo.
  - **Individual**: volta a ser como a conta Gratuito (confirmado em 22/12/2026): só vê os eventos em que foi escalado. Agenda própria, pendências e módulos pagos ficam bloqueados e guardados.

## Objetivos
- Assinar, trocar o cartão e cancelar sem falar com o suporte.
- Liberar e bloquear o acesso sem trabalho manual do Admin.
- Nenhum dado de cartão passa pelo nosso servidor nem fica no nosso banco.

## Fora do escopo
Pix, boleto, plano anual, cupom, nota fiscal automática, troca entre planos pagos pela própria conta e estorno pela nossa tela (o Admin estorna no painel do Asaas).

## O que não pode acontecer
- Cobrar depois do cancelamento, ou cobrar duas assinaturas da mesma conta.
- Bloquear quem pagou porque um aviso do Asaas atrasou ou chegou repetido.
- Apagar dados de quem parou de pagar. Se a pessoa voltar, tudo está como antes.

## Custos
Fonte: https://www.asaas.com/precos-e-taxas, em 22/12/2026. Confirmar em "Taxas" na conta do Asaas.
- Sem mensalidade e sem taxa de adesão.
- Cartão: R$ 0,49 + 2,99% por cobrança recebida (1,99% nos 3 primeiros meses, contados da criação da conta).
- Avisos do Asaas por e-mail e SMS: R$ 0,99 por cobrança paga. Neste desenho ficam desligados.

## Abordagens
| | A. Checkout do Asaas (escolhida) | B. Formulário próprio | C. Link de fatura |
|---|---|---|---|
| Como é | O botão leva à página do Asaas, que volta para o sistema | O cartão é digitado no quemclica e enviado pela nossa API | Criamos a assinatura e a pessoa paga a fatura |
| Vantagem | O cartão não passa por nós; menos tela para construir | Visual todo nosso | Simples de criar |
| Desvantagem | A pessoa sai do site por um momento | Traz para nós os cuidados de segurança com dados de cartão | A cobrança automática dos meses seguintes precisaria ser confirmada |

O colaborador seguiu com a lista de etapas que já previa o pagamento na página do Asaas.

## Regra de acesso
Vale só para conta com plano pago (`PLA_VALOR > 0`). O acesso está em dia quando **qualquer uma** destas condições é verdadeira:
1. O teste grátis ainda vale (`ASS_TESTE_ATE` de hoje em diante).
2. A conta é cortesia: `ASS_TESTE_ATE` nulo e nenhuma assinatura. É o "Sem prazo" que o Admin já marca na ficha.
3. O mês pago, mais a tolerância, ainda não terminou (`pago até + 5 dias`).

| Situação | O que acontece |
|---|---|
| Assina durante o teste | A primeira cobrança é no dia seguinte ao fim do teste |
| Assina com o teste vencido | Cobrança no mesmo dia |
| Cartão recusado na renovação | Aviso no sistema e por e-mail; 5 dias de tolerância; depois bloqueia |
| Cancela | Nenhuma cobrança nova; usa até o fim do mês pago, sem tolerância |
| Volta depois de cancelar | Assina de novo, sem novo teste; se ainda houver mês pago, a cobrança começa depois dele |
| Contestação no cartão (chargeback) ou estorno total | O mês contestado ou estornado deixa de contar como pago |

**Bloqueado, Organizador**: consegue entrar, mas só vê "Minha assinatura". O resto da API responde 402.

**Bloqueado, Individual**: vê só os eventos em que foi escalado e "Minha assinatura". A agenda própria e as pendências ficam guardadas até ele voltar a pagar. A conta não muda de plano nem de perfil: `ASS_TIPO`, `ASS_PLANO_ID` e a role ficam como estão, só o acesso é reduzido.

O bloqueio por pagamento **não usa** `ASS_ATIVO`, que continua sendo o bloqueio manual do Admin e impede o login. Quem deve precisa entrar para conseguir pagar.

## Como funciona
```
Assinar -> API cria o cliente e o Checkout -> página do Asaas -> volta para "Minha assinatura"
                                                   |
                                                   v
             Asaas avisa (webhook) -> API grava o aviso -> processa -> libera ou bloqueia
```
- A volta para o site **não** confirma pagamento. Só o aviso do Asaas confirma. Enquanto ele não chega, a tela mostra "Confirmando seu pagamento".
- A ligação entre o Asaas e a conta é pelo **código do cliente** (`cus_...`), criado antes do Checkout, um por conta. A documentação não garante que a nossa referência chegue à assinatura criada pelo Checkout.

### Dados novos (nomes a combinar com o colaborador)
- `ASSINANTES`: código do cliente no Asaas e marcador "já usou o teste grátis".
- `ASSINATURAS`: assinante, plano, valor contratado, código da assinatura e do checkout, situação (Aguardando, Ativa, Atrasada, Cancelada), pago até, data do cancelamento e link da fatura em aberto.
- `ASAASEVENTOS`: código do aviso (único), tipo, conteúdo, recebido em, processado em e erro.

## Etapas
Cada etapa é construída, revisada e testada antes da seguinte. Até a etapa 7 tudo roda no Sandbox (ambiente de testes) e o bloqueio fica desligado por configuração.

### Etapa 1: Autenticação (plano 31)
- Configuração `Asaas` (`ApiKey`, `UrlBase`, `WebhookToken`, `ToleranciaDias`, `BloqueioLigado`) e cliente HTTP no CrossCutting, com os cabeçalhos `access_token` e `User-Agent`.
- Chave vazia = pagamento desligado e a API sobe normalmente, como já é com a IA e o e-mail.
- A chave de produção fica só no Environment do Dokploy. Nunca vai ao SPA, ao git nem a logs. Ela contém `$`, que o Docker Compose pode interpretar: testar o valor lido no container.
- Tratamento de erros: 400 (mensagem do Asaas), 401 (chave ou ambiente errado) e 429 (não repetir na hora).
- **Pronto quando**: o Admin vê "Asaas conectado (Sandbox)".
- Docs: [Autenticação](https://docs.asaas.com/docs/autenticação-1.md), [Chaves de API](https://docs.asaas.com/docs/chaves-de-api.md), [Sandbox](https://docs.asaas.com/docs/como-configurar-sua-conta-no-sandbox.md), [Limites](https://docs.asaas.com/reference/rate-e-quota-limit.md)

### Etapa 2: Clientes (plano 32)
- Criar o cliente no Asaas na primeira vez que a pessoa clica em Assinar, com nome, CPF/CNPJ, e-mail e telefone, e guardar o código.
- O Asaas exige CPF ou CNPJ. Sem documento na conta, a tela pede antes de continuar.
- Avisos do Asaas ao cliente desligados (`notificationDisabled`).
- Mudou nome, e-mail, telefone ou documento: atualizar no Asaas.
- **Pronto quando**: clicar duas vezes não cria dois clientes.
- Docs: [Criando um cliente](https://docs.asaas.com/docs/criando-um-cliente.md), [Referência](https://docs.asaas.com/reference/criar-novo-cliente.md)

### Etapa 3: Assinatura (plano 33)
- Botão "Assinar" e criação do Checkout (`CREDIT_CARD`, `RECURRENT`, `MONTHLY`), com valor e plano sempre lidos do banco.
- Recusar se já houver assinatura ativa. Checkout ainda aberto é reaproveitado.
- O valor contratado fica gravado: mudar o preço do plano vale só para novas assinaturas.
- **Conferir no Sandbox antes de seguir**:
  1. Quais avisos chegam quando a primeira cobrança é futura.
  2. Se o Asaas tenta de novo um cartão recusado na renovação. Não encontrei isso na documentação.
  3. Se pagar a fatura atrasada com outro cartão troca o cartão da assinatura.
- **Pronto quando**: a assinatura aparece no painel do Sandbox com valor e data certos.
- Docs: [Checkout com assinatura](https://docs.asaas.com/docs/checkout-com-assinatura-recorrente.md), [Dados do cliente](https://docs.asaas.com/docs/como-informar-os-dados-do-cliente.md), [Link e retorno](https://docs.asaas.com/docs/link-do-checkout-e-redirecionamento-do-cliente.md), [Referência](https://docs.asaas.com/reference/criar-novo-checkout.md), [Cartões de teste](https://docs.asaas.com/docs/testando-pagamento-com-cartão-de-crédito.md)

### Etapa 4: Webhooks (plano 34)

> **Ajustes do plano 34 (27/12/2026)**, que valem sobre o texto abaixo: o **conteúdo do aviso não é guardado** (traz final e token do cartão);
> `ASAASEVENTOS` fica só com código, tipo, cliente, datas, tentativas e nome curto do erro. A **conferência diária cobre todas as assinaturas
> vigentes** (Ativa ou Atrasada), e não só as perto de bloquear, além das canceladas com mês pago e das que ficaram aguardando o pagamento.
- Endpoint anônimo que confere o cabeçalho `asaas-access-token`, grava o aviso e responde 200. O processamento é em segundo plano.
- Aviso repetido é ignorado pelo código único. Envio configurado como sequencial.
- Só o status 200 conta como entregue. Após 15 falhas seguidas o Asaas pausa a fila, e avisos com mais de 14 dias são apagados.
- Eventos: `CHECKOUT_PAID`, `CHECKOUT_CANCELED`, `CHECKOUT_EXPIRED`, `SUBSCRIPTION_CREATED`, `SUBSCRIPTION_UPDATED`, `SUBSCRIPTION_INACTIVATED`, `SUBSCRIPTION_DELETED`, `PAYMENT_CREATED`, `PAYMENT_CONFIRMED`, `PAYMENT_RECEIVED`, `PAYMENT_OVERDUE`, `PAYMENT_CREDIT_CARD_CAPTURE_REFUSED`, `PAYMENT_REPROVED_BY_RISK_ANALYSIS`, `PAYMENT_REFUNDED`, `PAYMENT_CHARGEBACK_REQUESTED`.
- O acesso é liberado em `PAYMENT_CONFIRMED`. No cartão, `PAYMENT_RECEIVED` só chega quando o dinheiro cai na conta.
- Conferência diária: consulta no Asaas as assinaturas perto de bloquear, para um aviso perdido não derrubar quem pagou.
- Nunca logar o conteúdo do aviso.
- Teste local precisa de um túnel (ngrok ou Cloudflare Tunnel).
- **Pronto quando**: aviso repetido não muda nada e token errado é recusado.
- Docs: [Receber eventos](https://docs.asaas.com/docs/receba-eventos-do-asaas-no-seu-endpoint-de-webhook.md), [Idempotência](https://docs.asaas.com/docs/como-implementar-idempotencia-em-webhooks.md), [Eventos de cobranças](https://docs.asaas.com/docs/webhook-para-cobrancas.md), [de assinaturas](https://docs.asaas.com/docs/eventos-para-assinaturas.md), [de checkout](https://docs.asaas.com/docs/eventos-para-checkout.md), [Fila pausada](https://docs.asaas.com/docs/fila-pausada.md)

### Etapa 5: Bloqueio e liberação (plano 35)

> **Ajustes do plano 35 (27/12/2026)**, que valem sobre o texto abaixo e sobre a "Regra de acesso": a tolerância de 5 dias é **constante no
> código** (não há `ToleranciaDias`); o atraso só bloqueia depois de uma **conferência no Asaas com sucesso posterior ao fim do prazo**; o
> estorno que não é do primeiro pagamento mantém os 5 dias sobre o mês pago anterior; o e-mail de atraso fala em pagamento não confirmado, não
> em cartão recusado; colunas novas `ASS_TESTE_USADO`, `ASS_ULTIMO_AVISO`, `ASN_ESTORNADA` e `ASN_CONFERIDA_EM`; chave
> `Asaas:BloqueioLigado`, desligada até os planos 36 e 37.
- Um ponto único decide se a conta está em dia, com o mesmo cache de 30 s da sessão, limpo quando chega um pagamento.
- Filtro global na API (402). Continuam liberados: login e conta, "Minha assinatura" e, no Individual, "Eventos de outras equipes".
- SPA: menu reduzido, tela de bloqueio com "Assinar" e aviso nos últimos dias do teste e na tolerância.
- E-mails nossos: teste terminando, cartão recusado e acesso bloqueado.
- Fechar a brecha do teste repetido com o marcador "já usou o teste grátis".
- O link público e as escalas já criadas por um Organizador bloqueado continuam visíveis para a equipe.
- **Pronto quando**: cada linha da tabela da regra de acesso foi testada nos dois tipos de plano.

### Etapa 6: Minha assinatura (plano 36)
- Mostra plano, valor, próxima cobrança, situação e histórico de pagamentos.
- **Cancelar**: remove a assinatura no Asaas, o que também apaga cobranças pendentes, e mostra até quando o acesso vale.
- **Trocar cartão**: abre um novo Checkout com a primeira cobrança depois do mês já pago. A assinatura antiga só é removida quando a nova for confirmada. A troca direta pela API exigiria receber os dados do cartão. Só em dia e com a próxima cobrança a pelo menos **2 dias**, para sobrar tempo de repetir uma remoção que falhe.
- **Assinar de novo**: a primeira cobrança é a maior entre hoje, o dia seguinte ao teste e o "pago até", para ninguém pagar o mesmo mês duas vezes.
- **Conferido no Sandbox (27/12/2026)**: a fatura vencida abre sem login em `sandbox.asaas.com` e aceita outro cartão, que passa a ser o da assinatura, com o mesmo vencimento; um segundo Checkout é aceito com assinatura ativa no mesmo cliente, sem nada cobrado no dia; a remoção responde 200 com `deleted: true`, também quando repetida, e não afeta a outra assinatura; a cobrança vencida some junto (não é preciso apagá-la). O host de produção não foi testado.
- **Pagar fatura atrasada**: abre a fatura no Asaas.
- **Pronto quando**: trocar o cartão nunca deixa duas assinaturas cobrando.
- Docs: [Remover assinatura](https://docs.asaas.com/reference/remover-assinatura.md), [FAQ de assinaturas](https://docs.asaas.com/docs/faq-assinaturas.md)

### Etapa 7: Admin e produção (plano 37)

> **Ajustes do plano 37 (27/12/2026)**, que valem sobre o texto abaixo e sobre a "Regra de acesso": a etapa foi dividida em **plano 37** (Admin,
> pendências, política de privacidade e preparação, sem ligar nada) e **plano 38** (virada para produção; roteiro em `docs/deploy.md`). Conta
> **"Sem prazo" não pode ter assinatura**: o Admin cancela antes de marcar, e a conta não vê "Assinar". Trocar plano, passar ao Gratuito,
> bloquear e marcar "Sem prazo" são recusados com assinatura vigente, e o Checkout aberto é fechado antes. Excluir conta não existe no sistema.
> Devolução para quem pedir em até 7 dias da contratação, com estorno no painel do Asaas. Suporte pelo WhatsApp (27) 99670-9710.
- Admin: situação e "pago até" na lista e na ficha, filtro de atrasados e avisos com erro.
- Trocar o plano pelo Admin, ou passar para o Gratuito, com assinatura ativa: exige cancelar a assinatura antes. Excluir a conta também.
- Virada: conta do Asaas aprovada, chave e webhook de produção, preços dos planos, política de privacidade citando o Asaas e uma compra real de teste.
- Contas atuais com teste vencido: aviso antecipado e prazo novo antes de ligar o bloqueio.
- **Pronto quando**: uma assinatura real foi paga, cancelada e estornada.

## Escolhas propostas e aprovadas com o desenho
- Tolerância de 5 dias.
- Primeira cobrança só depois do teste.
- Avisos do Asaas desligados e e-mails enviados por nós.
- Preço novo não muda quem já assina.
- Equipe continua vendo as escalas de um Organizador bloqueado.
- Contas "Sem prazo" continuam gratuitas.

## Fica para quem constrói
Nomes de colunas e controllers (seguindo o Portal), textos das telas e intervalo do processamento dos avisos.
