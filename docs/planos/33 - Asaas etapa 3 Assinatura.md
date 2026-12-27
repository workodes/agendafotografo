# 33 - Asaas etapa 3 Assinatura

- Data: 25/12/2026
- Commit de partida: f954965
- Status: Concluído com pendências menores (ver "Pendências ao fechar")

## 1. Plano (engenheiro)

### Objetivo
A conta com plano pago clica em "Assinar", paga na página do Asaas e volta para "Minha assinatura". O sistema guarda o valor contratado e
nunca deixa a mesma conta com duas assinaturas. Nesta etapa nada é bloqueado nem liberado, e tudo roda só no Sandbox.

### Referência no projeto
- Desenho: `docs/superpowers/specs/2026-12-22-pagamento-asaas-design.md`, "Etapa 3: Assinatura".
- Asaas: `AgendaFotografo.CrossCutting/Services/Asaas/AsaasClient.cs` (`EnviarAsync`), `AgendaFotografo.WebApi/Services/Asaas/AsaasClientes.cs`
  e `AsaasTravas.cs`.
- Controller: `AssinaturaController.cs`. Regra do teste: `Services/Assinantes/TesteGratis.cs`.
- Entidade e map: `GastoFixo.cs` e `GastoFixoMap.cs`. Endereço do site: `EmailModelos.UrlSistema`.
- SPA: `modules/assinante/assinatura/`, `core/navigation/menu.data.ts` e `navigation.service.ts`, `core/services/plano-modulo.service.ts`.
- Documentação do Asaas: [Checkout com assinatura](https://docs.asaas.com/docs/checkout-com-assinatura-recorrente.md),
  [Dados do cliente](https://docs.asaas.com/docs/como-informar-os-dados-do-cliente.md),
  [Link e retorno](https://docs.asaas.com/docs/link-do-checkout-e-redirecionamento-do-cliente.md),
  [Erros comuns](https://docs.asaas.com/docs/erros-comuns-e-boas-práticas.md),
  [Criar checkout](https://docs.asaas.com/reference/criar-novo-checkout.md),
  [Cancelar checkout](https://docs.asaas.com/reference/cancelar-um-checkout.md),
  [Listar assinaturas](https://docs.asaas.com/reference/listar-assinaturas.md),
  [FAQ de assinaturas](https://docs.asaas.com/docs/faq-assinaturas.md),
  [Cartões de teste](https://docs.asaas.com/docs/testando-pagamento-com-cartão-de-crédito.md).

### Passo 0: mapeamento
Não se aplica (os `CLAUDE.md` existem).

### Decisões deste plano
| Assunto | Decisão |
|---|---|
| Quem assina | Role `Assinante`, no próprio plano, com valor de R$ 5,00 ou mais (mínimo do Asaas) e recorrência Mensal. Plano inativo ainda pode ser assinado por quem já está nele |
| Telefone e endereço | O Asaas exige os dois para abrir o Checkout. A tela pede e a API só repassa: o que for digitado não é gravado no banco. O telefone que a conta já tem é usado sem perguntar |
| Quando pedir o endereço | Sempre que for preciso abrir um Checkout novo. Não perguntamos ao Asaas se ele já tem o endereço: é mais simples e não expõe dado pessoal. Para continuar um Checkout aberto, não pede |
| Conta "Sem prazo" (`ASS_TESTE_ATE` nulo) | Não assina: a tela informa que a conta está liberada sem cobrança. Para cobrar, o Admin põe uma data de fim de teste na ficha |
| Primeira cobrança | Teste valendo: dia seguinte a `ASS_TESTE_ATE`. Teste vencido: hoje. "Hoje" segue a regra já usada em `TesteGratis` |
| Validade do Checkout | 60 minutos |
| Saber se já há assinatura, sem webhook | Consulta pontual às assinaturas do cliente no Asaas, dentro da trava da conta. Sem repetição automática |
| Dúvida ou falha na consulta | Não cria nada e pede para tentar de novo |
| Checkouts abertos | No máximo um por conta. O novo só é criado depois de o anterior estar comprovadamente fechado |
| Volta do Asaas | Só dispara a consulta. Nunca marca como pago |

**Por que um Checkout com resposta perdida não é perigoso:** só a nossa API recebe o link, e ele só sai para a tela depois de gravado.
Se a criação der tempo esgotado ou a gravação falhar, ninguém tem o link, e o Checkout expira sozinho. O próximo clique pode criar outro.

### Back-end
Cada etapa termina com `dotnet build` sem erros.

**Etapa 1: tabela e migration**
- Entidade `Assinatura`, tabela `ASSINATURAS`, prefixo `ASN_` (nomes aprovados pelo colaborador):

| Campo | Tipo | Uso |
|---|---|---|
| `ASN_ASSINANTE_ID` | FK `Restrict` | dono |
| `ASN_PLANO_ID` | FK `Restrict` | plano contratado |
| `ASN_VALOR` | decimal(12,2) | valor contratado |
| `ASN_PRIMEIRA_COBRANCA` | date | data enviada ao Asaas |
| `ASN_STATUS` | int | `StatusAssinatura`: 1 Aguardando, 2 Ativa, 3 Atrasada, 4 Cancelada. O 3 só passa a ser usado no plano 34 |
| `ASN_AMBIENTE` | int | 1 Sandbox, 2 Produção |
| `ASN_CLIENTE` | varchar(50) | código `cus_...` usado |
| `ASN_CHECKOUT` | varchar(50) | código do Checkout |
| `ASN_CHECKOUT_LINK` | varchar(500), nulo | link; apagado quando o Checkout deixa de valer |
| `ASN_CHECKOUT_VALIDADE` | data e hora | até quando o Checkout pode ser pago |
| `ASN_CODIGO` | varchar(50), nulo | código `sub_...` |

- Índices: (`ASN_ASSINANTE_ID`, `ASN_AMBIENTE`, `ASN_STATUS`); únicos em (`ASN_AMBIENTE`, `ASN_CHECKOUT`) e (`ASN_AMBIENTE`, `ASN_CODIGO`).
- "Pago até", cancelamento e fatura em aberto ficam para os planos que os usam.
- Migration `Assinaturas`: só a tabela nova. É criada, nunca aplicada à mão: a API aplica ao iniciar.
- `PlanoController.Excluir`: plano com linha em `ASSINATURAS` responde 400 "Este plano já teve assinaturas. Inative-o em vez de excluir."

**Etapa 2: chamadas no `AsaasClient`**
- Três operações, todas por `EnviarAsync`, com 15 s, sem repetição e com as regras de erro do plano 32:
  - criar Checkout (`POST checkouts`);
  - cancelar Checkout (`POST checkouts/{id}/cancel`);
  - listar assinaturas de um cliente (`GET subscriptions?customer=...&includeDeleted=true&limit=100`). `hasMore` verdadeiro conta como falha.
- Campos do Checkout:
  - `billingTypes: CREDIT_CARD`, `chargeTypes: RECURRENT`, `minutesToExpire: 60`;
  - `customer` (nunca `customerData`) e `externalReference` com o Id do assinante;
  - um item: `name` "Assinatura quemclica" (limite de 30 caracteres), `description` "Plano <nome>" (limite de 150), `quantity` 1 e
    `value` do plano;
  - `subscription`: `cycle: MONTHLY` e `nextDueDate` "AAAA-MM-DD", sem `endDate`;
  - `callback`: `<UrlSistema>/assinante/assinatura?retorno=sucesso`, `cancelado` ou `expirado`.
- Usar o `link` devolvido, sem montar endereço. Só aceitar `https` e o host do ambiente: `sandbox.asaas.com` no Sandbox, `asaas.com` ou
  `www.asaas.com` em produção. Link ausente ou de outro host conta como falha, e nada é gravado.
- Das assinaturas, ler só `id`, `status`, `deleted`, `customer`, `checkoutSession` e `value`. O `nextDueDate` da resposta já é a **segunda**
  cobrança e não é lido: a primeira é sempre a data que enviamos (`ASN_PRIMEIRA_COBRANCA`).
- **Complementos depois da conferência** (feitos junto com a etapa 3):
  - consultar uma assinatura pelo código (`GET subscriptions/{id}`), com as mesmas regras de tempo e de erro;
  - `AsaasClienteDados` ganha `phone`, `postalCode`, `address`, `addressNumber`, `complement` e `province`. Campo nulo continua fora do
    pedido, nunca como `null`;
  - tirar `NextDueDate` de `AsaasAssinatura` (no pedido do Checkout ele continua).

**Parada obrigatória: conferir no Sandbox antes da etapa 3**
Com autorização do colaborador, um projeto temporário fora do repositório usa o `AsaasClient` e a chave dos User Secrets. Se o item 1 ou o
item 5 falhar, o plano volta ao engenheiro, porque a regra contra assinatura dupla muda.
1. `customer` é aceito, e a assinatura criada fica **nesse** cliente, mesmo se a pessoa mudar os dados na página. A referência técnica não
   lista esse campo no pedido; o texto dela e o guia, sim.
2. O pedido é aceito sem `imageBase64` (a referência marca como obrigatório; o guia e a página de erros, não). Se for exigido, enviar o ícone do projeto.
3. `nextDueDate` só com a data é aceito (o guia mostra data e hora) e gera a data certa.
4. `callback` com `http://localhost:4200` é aceito. Se não for, usar um túnel no teste local.
5. O que o cancelamento responde para Checkout aberto, já pago e expirado, e se o link cancelado deixa de aceitar pagamento.
6. `checkoutSession` vem preenchido na assinatura, e em quanto tempo ela aparece na lista depois do pagamento.
7. Se um cliente com assinatura pode ser excluído, e o que acontece com a assinatura dele.
8. Host do `link` devolvido e valor mínimo aceito.

**Etapa 3: serviço `Assinaturas`** (`WebApi/Services/Asaas/`)

*Ajuste em `AsaasClientes`*
- A parte interna de "garantir o cliente" passa a devolver o código e a rodar dentro da trava de quem chama (a trava não pode ser pedida
  duas vezes). Para assinar, **qualquer** falha ao atualizar o cliente interrompe o fluxo. Resolve a pendência do plano 32.
- Ela recebe telefone e endereço como dados opcionais, usados ao criar ou atualizar o cliente:
  - 11 dígitos vão em `mobilePhone`, e 10 dígitos, em `phone` (um dos dois basta para o Asaas);
  - `ASS_TELEFONE` preenchido é o que vale, e um telefone enviado pela tela é ignorado. Só com a conta sem telefone vale o digitado;
  - sem complemento, enviar texto vazio, para não sobrar o de um endereço antigo.
- **Ficha do Admin**: continua sem enviar endereço. Os campos ficam **ausentes** do pedido, e o Asaas mantém o que tem.

*Assinar*, tudo dentro da trava da conta:
1. Reler conta, plano e linhas de `ASSINATURAS` do ambiente atual. Recusar plano sem cobrança, abaixo de R$ 5,00, plano não mensal e conta
   "Sem prazo".
2. Garantir o cliente, com o documento, se faltar, e com telefone e endereço, se vieram.
3. Consultar as assinaturas no Asaas: a lista do cliente atual e, se for outro, a do cliente gravado na linha Aguardando. Se há linha Ativa
   e o código dela não veio na lista, consultar essa assinatura **pelo código**.

Em cada assinatura, conferir **primeiro** `deleted` e só depois `status`: a removida volta com `INACTIVE`.

| Resultado | O que fazer |
|---|---|
| Alguma consulta falhou | Parar. Nada é criado nem cancelado |
| Uma `ACTIVE` não removida, com linha no banco | Gravar como Ativa, com o código, e recusar: já existe assinatura |
| Uma `ACTIVE` não removida, sem linha no banco | Só recusar, sem gravar: já existe assinatura |
| Mais de uma `ACTIVE`, ou não removida com status `INACTIVE` ou desconhecido | Recusar e orientar a falar com o suporte. Log só com a quantidade |
| Linha Ativa, e a assinatura está removida (na lista ou na consulta pelo código) | Marcar como Cancelada e seguir |
| Linha Ativa, e a consulta pelo código responde 404 | Recusar e orientar a falar com o suporte |
| Linha Aguardando, e uma removida ou encerrada tem o `checkoutSession` dela | Marcar como Cancelada, com o código, e seguir: esse Checkout já foi usado |
| Nenhuma, ou só removidas e encerradas | Seguir |

Excluir o cliente no painel do Asaas remove a assinatura junto e deixa a lista vazia, sem erro. Por isso a linha Ativa é resolvida pelo
código: a conta não fica presa, e a lista vazia sozinha continua não valendo como prova.

4. Se há Checkout em Aguardando:
   - **já fechado** se `ASN_CHECKOUT_LINK` está vazio ou se passaram 10 minutos da validade: ir ao passo 5;
   - **reaproveitar** se plano, valor, data da primeira cobrança, cliente e ambiente são os mesmos e faltam mais de 5 minutos para vencer:
     devolver o mesmo link;
   - senão, **fechar**. Antes de cancelar, conferir se telefone e endereço vieram. Se faltarem, recusar e manter o Checkout como está:
     - cancelamento confirmado: apagar o link **na hora**, antes de criar o próximo. Se a criação falhar, o clique seguinte já sabe que o
       anterior está fechado;
     - cancelamento recusado (400) ou sem resposta: o Asaas dá o mesmo 400 para "já pago" e "já cancelado". Listar as assinaturas de novo
       e aplicar a tabela do passo 3. Se nada for encontrado, recusar e pedir para aguardar.
5. Exigir telefone e endereço, criar o Checkout **uma vez**, gravar e só então devolver o link. A linha Aguardando é reaproveitada, com os
   dados novos. Sem linha Aguardando, cria outra.

**Limite da espera:** se o Asaas cancelou, mas nem o apagar do link foi gravado, a conta espera no máximo a validade mais 10 minutos (cerca
de 70 minutos desde a abertura). Depois disso, o passo 4 considera o Checkout fechado.

*Conferir* (volta do Asaas ou botão): na mesma trava, faz só as consultas do passo 3 e atualiza a linha. Usa o cliente já gravado: nunca cria
nem altera nada no Asaas.

*CEP e endereço recusados*
- A API confere antes: CEP com 8 dígitos (`EnderecoRules.CepValido`), endereço, número e bairro preenchidos e telefone com DDD.
- CEP inexistente só é recusado ao abrir o Checkout (400, falta a cidade): o Asaas aceita o cliente assim. A tela pede para conferir telefone,
  CEP e endereço. Nada fica gravado, e os campos digitados continuam na tela.

*Regras do serviço*
- Nenhuma transação do banco fica aberta durante chamada ao Asaas.
- **Corrida entre pagar e clicar de novo**: com os mesmos dados, volta o mesmo link. Com dados diferentes, o Checkout pago não pode ser
  cancelado, e o passo 4 recusa em vez de criar outro.
- Tudo o que vem antes da criação tem prazo total de 90 s; estourou, não cria. A criação começa com no máximo 15 s pela frente, dentro dos
  120 s do Nginx, e não é interrompida se a pessoa fechar a aba.
- Assinatura com `checkoutSession` ou valor diferente do gravado: aceitar como existente e registrar o aviso no log, sem o valor.
- "Ativa" quer dizer que a assinatura existe no Asaas, **não** que foi paga. Nenhum acesso muda.
- Telefone digitado e endereço existem só durante a requisição: sem coluna, sem cache e nunca devolvidos pela API.
- Log só com `AssinanteId`, operação, tipo do erro, código HTTP e quantidades. Nunca link, nome, documento, telefone, CEP, endereço, valor ou
  corpo. Como no plano 32, o log HTTP padrão mostra códigos no endereço chamado: o do Checkout no cancelamento e o da assinatura na consulta.
- `UrlSistema` sem `https` ou apontando para `localhost`: não chamar o Asaas, registrar o motivo no log e responder a mensagem genérica.
- `AsaasException` continua tratada antes de `ErrorHelper.Seguro`.
- Primeira cobrança: função nova em `TesteGratis`, ponto único da regra.

**Etapa 4: endpoints**
- `AssinaturaController`, com as regras atuais (só `Assinante`, `no-store`, tenant por `AssinanteEscopo`, falha sempre 400 em texto):
  - `GET Situacao`: continua só no banco, com propriedades novas;
  - `POST Assinar`: substitui o `PrepararCliente`, que sai junto com seus modelos;
  - `POST Conferir`.
- `Assinar` e `Conferir` dividem o limite de 10 por minuto por conta que já existe.
- `Auth/Modulos` e a resposta do login ganham `PagamentoDisponivel`, lido só da configuração.

### Front-end
**Etapa 5: tela, menu e retorno** (termina com `npm run build` sem erros)
- Item "Minha assinatura" no fim do menu do assinante, nos dois tipos de plano, **só com `PagamentoDisponivel` verdadeiro**.
- Estados da tela:

| Estado | O que mostra |
|---|---|
| Sem assinatura | Plano, valor por mês, aviso da primeira cobrança, CPF/CNPJ se faltar (com o texto do plano 32), telefone se faltar, endereço e "Assinar" |
| Aguardando | "Sua assinatura ainda não foi confirmada.", aviso da primeira cobrança, "Continuar pagamento" e "Já paguei, conferir". Telefone e endereço só aparecem se for preciso abrir outro Checkout (`PrecisaEndereco`) |
| Ativa | "Assinatura criada", plano e valor contratados e data da primeira cobrança. Sem botões |
| Indisponível | Só a mensagem da API |

- **Endereço**: CEP (com máscara), endereço, número, complemento (opcional) e bairro. Sem cidade, que sai do CEP, e sem busca automática de
  CEP. Usar o preenchimento automático do navegador.
- Texto junto dos campos: "O Asaas, que processa o pagamento, exige telefone e endereço. O endereço é só repassado a ele e não fica guardado no
  quemclica."
- Em caso de erro, os campos continuam preenchidos. Nada disso vai para a URL nem para o armazenamento do navegador.
- **Aviso antes de sair**, acima do botão, em "Assinar" e em "Continuar pagamento":
  - cobrança futura: "A primeira cobrança será em DD/MM/AAAA. Hoje nada é cobrado. A página do Asaas vai mostrar 'Pagar' e 'Pagamento
    confirmado' mesmo assim: é a confirmação do seu cartão."
  - cobrança hoje: "A primeira cobrança é hoje."

- "Assinar" e "Continuar pagamento" chamam `Assinar` e abrem o link na mesma aba. Antes, o SPA confere `https` e host `asaas.com` ou
  terminado em `.asaas.com`; se não bater, mostra erro.
- Retorno `sucesso`: chama `Conferir` uma vez. Se ainda não achar: "Confirmando seu pagamento. Isso pode levar alguns minutos.", com o botão
  de conferir. `cancelado` e `expirado`: mensagem simples e botão para tentar de novo. O parâmetro sai da URL depois de lido.
- A tela nunca diz "pago". Se a primeira cobrança é hoje: "Assinatura criada. A confirmação do pagamento pode levar alguns minutos."
- Botões desativados durante o envio. Ao voltar pelo botão do navegador, a tela recarrega a situação.
- Arquivos: `modules/assinante/assinatura/`, `assinatura.service.ts`, DTOs, enum `StatusAssinatura`, `environment.ts`,
  `environment.prod.ts`, menu e `plano-modulo.service.ts`.

### App (Flutter)
Não se aplica.

### O que o cliente real vê até a etapa 7
A chave fica vazia no servidor. O item de menu não aparece, e quem abrir a URL vê "O pagamento não está disponível no momento." O teste
vencido continua sem bloquear nada.

### Contrato back ↔ front

`GET api/Assinatura/Situacao` e `POST api/Assinatura/Conferir` (sem corpo) respondem 200 com:

| Propriedade | Tipo | Conteúdo |
|---|---|---|
| `Disponivel` | bool | como hoje; também falso para "Sem prazo", plano não mensal e plano abaixo de R$ 5,00, se não houver assinatura |
| `Mensagem` | texto ou nulo | motivo, quando não disponível |
| `PlanoNome`, `PlanoValor` | texto ou nulo, decimal | do plano atual; com assinatura Ativa, os contratados |
| `PrecisaDocumento` | bool | conta sem CPF/CNPJ |
| `PrecisaTelefone` | bool | conta sem telefone. O número nunca sai na resposta |
| `PrecisaEndereco` | bool | falso só quando há um Checkout que pode ser reaproveitado; calculado só pelo banco |
| `Status` | número ou nulo | `StatusAssinatura` (1 a 4); nulo = nunca assinou |
| `PrimeiraCobranca` | data ou nulo | calculada; com assinatura Ativa, a contratada |

`POST api/Assinatura/Assinar`: saída 200 `{ Link }`. Nenhum código do Asaas vira propriedade. Entrada, toda opcional no formato:

| Propriedade | Regra quando usada |
|---|---|
| `ASS_CPF_CNPJ` | só se a conta não tiver documento |
| `Telefone` | DDD e número, 10 ou 11 dígitos; só se a conta não tiver telefone |
| `Cep` | 8 dígitos |
| `Endereco` | até 200 caracteres |
| `Numero` | até 10 caracteres ("S/N" é aceito) |
| `Complemento` | opcional, até 100 caracteres |
| `Bairro` | até 100 caracteres |

A API exige telefone e endereço só quando vai abrir um Checkout novo. Se a tela não os pediu e eles passaram a ser necessários (o Checkout
venceu, por exemplo), a API responde 400, e a tela consulta a situação de novo e mostra os campos.

`Auth/Login` (e demais respostas com token) e `GET Auth/Modulos`: ganham `PagamentoDisponivel` (bool; falso para Admin e Fotógrafo).

| Situação | Mensagem (400; as três primeiras também em `Situacao.Mensagem`) |
|---|---|
| Conta "Sem prazo" | "Sua conta está liberada sem cobrança." |
| Plano não mensal | "A assinatura deste plano não está disponível." |
| Plano com valor entre R$ 0,01 e R$ 4,99 | "A assinatura deste plano não está disponível." |
| Falta telefone ou endereço | "Informe telefone e endereço para continuar." |
| Telefone ou CEP inválido | "Telefone inválido (informe DDD + número)" ou "CEP inválido" |
| Já existe assinatura | "Sua conta já tem uma assinatura." |
| Mais de uma, inativa ou não encontrada pelo código | "Encontramos uma pendência na sua assinatura. Fale com o suporte." |
| Checkout anterior sem confirmação de fechamento | "Há um pagamento em andamento. Aguarde alguns minutos e confira de novo." |
| Asaas recusou os dados do cliente (400) | a `description` do Asaas |
| Asaas recusou o Checkout (400) | "O Asaas não aceitou os dados. Confira telefone, CEP e endereço e tente de novo." |
| Qualquer outra falha | "Não foi possível abrir o pagamento agora. Tente de novo em alguns minutos." |

As demais mensagens do plano 32 continuam.

### Riscos até a etapa 7
O bloqueio completo dessas ações é do plano 37. Até lá, valem só para contas de teste no Sandbox:
- **Admin troca o plano**: a assinatura continua com plano e valor antigos. Um Checkout já aberto ainda pode ser pago com os dados antigos.
- **Admin passa para o Gratuito ou bloqueia a conta**: a assinatura continua cobrando, e a conta não vê mais a tela. O bloqueio
  (`ASS_ATIVO`) não está no desenho da etapa 7: incluir no plano 37.
- **Exclusão de conta**: não existe no sistema hoje. A FK também a impediria.
- **Regra**: não configurar chave no servidor antes da etapa 7.

### Critérios de pronto
1. Clique duplo ou duas abas resultam em um só Checkout aberto e o mesmo link.
2. Conta com assinatura ativa no Asaas não recebe link, mesmo sem registro no banco.
3. Falha na consulta de assinaturas não cria nem cancela Checkout.
4. Checkout só é reaproveitado com plano, valor, data, cliente e ambiente iguais e mais de 5 minutos de validade.
5. Checkout anterior ainda válido só é substituído depois de cancelamento confirmado. Se a confirmação se perder, a conta espera no máximo a
   validade mais 10 minutos.
6. O link só sai da API depois de gravado e só com host do Asaas do ambiente em uso; o SPA confere de novo.
7. Valor, plano e data vêm do banco. Valor enviado pela tela é ignorado.
8. Mudar o preço do plano não altera `ASN_VALOR` de assinatura existente.
9. A primeira cobrança segue a regra: teste valendo, dia seguinte ao fim; teste vencido, hoje; "Sem prazo", não assina.
10. Voltar com `?retorno=sucesso` sem ter pago não muda a situação para Ativa.
11. Nenhuma transação do banco aberta durante chamada ao Asaas, e nenhuma falha do Asaas vira 401 ou 403.
12. Admin e Gratuito recebem 403. Com a chave vazia, o menu não mostra o item.
13. Nenhum campo, tela ou log tem dado de cartão. Logs sem link, nome, documento, telefone, CEP, endereço, valor ou corpo de resposta.
14. A migration só cria `ASSINATURAS`. Plano com assinatura não é excluído.
15. O endereço e o telefone digitado não são gravados no banco nem devolvidos pela API. Não há coluna nem migration nova para eles.
16. Salvar a ficha no Admin não envia nenhum campo de endereço ao Asaas, nem nulo.
17. Assinatura com `deleted` verdadeiro conta como removida, qualquer que seja o `status`.
18. Cliente excluído no Asaas, com linha Ativa no banco: a linha vira Cancelada, e a conta consegue assinar de novo.
19. Plano abaixo de R$ 5,00 é recusado sem chamar o Asaas.
20. A tela mostra a data da primeira cobrança antes de sair e nunca usa o `nextDueDate` da assinatura.
21. `dotnet build` e `npm run build` sem erros.

### Roteiro de teste no Sandbox
Preparação:
- Iniciar a API aplica a migration no banco: o colaborador decide quando.
- A chave precisa também de `CHECKOUT:WRITE` e `SUBSCRIPTION:READ`, além das permissões de cliente.
- **Retorno no teste local**: o Asaas recusa `localhost`. Deixar `MailSettings:UrlSistema` vazio: o retorno usa `https://quemclica.com.br`, que
  ele aceita. Depois do pagamento, o navegador cai no site de produção. Basta abrir à mão
  `http://localhost:4200/assinante/assinatura?retorno=sucesso` (ou `cancelado`, `expirado`). Nenhum código nem configuração de produção muda.
- Só contas, documentos e [cartões de teste](https://docs.asaas.com/docs/testando-pagamento-com-cartão-de-crédito.md) fictícios.

| Teste | Resultado esperado |
|---|---|
| Teste valendo, assinar com cartão aprovado | No painel: valor do plano e primeira cobrança no dia seguinte ao fim do teste |
| Teste vencido, assinar | Primeira cobrança hoje; a tela não diz "pago" |
| Conta "Sem prazo" e plano anual | Mensagem própria, sem chamada ao Asaas |
| "Assinar" em duas abas | Mesmo link, um Checkout |
| Sair da página e clicar em "Continuar pagamento" | Mesmo link |
| Mudar o preço ou o fim do teste com o Checkout aberto | O anterior é cancelado, e o novo tem os dados novos |
| Pagar numa aba e clicar em "Assinar" na outra, com e sem mudança de preço | Nunca duas assinaturas |
| Abrir `?retorno=sucesso` sem pagar | "Confirmando seu pagamento", sem virar Ativa |
| Cartão recusado | Nenhuma assinatura Ativa indevida; dá para tentar de novo |
| Assinar de novo com assinatura ativa | Recusa com mensagem |
| Remover a assinatura no painel e assinar de novo | Linha vira Cancelada, e uma nova é criada |
| Chave sem `SUBSCRIPTION:READ` | Mensagem genérica, nada criado, sessão continua |
| Chave vazia | Sem item de menu; a URL mostra a mensagem |
| Tela e página do Asaas em 360 px | Sem corte nem rolagem lateral |
| Conta com telefone e conta sem telefone | Só a segunda vê o campo de telefone |
| Assinar sem endereço, com CEP incompleto e com CEP inexistente | Mensagem na tela, campos mantidos, nenhuma assinatura |
| Banco e log depois de assinar | Sem endereço e sem o telefone digitado |
| Admin salva a ficha depois da assinatura | No painel, o endereço do cliente continua lá |
| Excluir o cliente no painel, com assinatura Ativa, e assinar de novo | Linha vira Cancelada; novo cliente e nova assinatura |
| Plano de R$ 4,99 e de R$ 5,00 | O primeiro é recusado sem chamada; o segundo abre o Checkout |
| Assinar durante o teste | A tela avisa a data e o texto da página do Asaas antes de sair |
| Deixar o Checkout vencer e clicar em "Continuar pagamento" | A tela pede o endereço e abre outro Checkout |

Testar com respostas simuladas, fora do repositório: tempo esgotado, falha ao gravar, cancelamento com 400 (já pago e já cancelado),
cancelamento confirmado seguido de falha na criação e assinatura removida com `INACTIVE`. Pagar um Checkout aberto
antes da meia-noite depois dela, com cobrança "hoje": testar se possível; se não, registrar como não testado.

**Os três itens que o desenho manda conferir (registrar na seção 4)**

| Item | Dá para ver agora? |
|---|---|
| 1. Avisos com a primeira cobrança futura | **Sim, sem o plano 34.** Cadastrar no painel do Sandbox um webhook temporário com os eventos de Checkout, assinatura e cobrança, apontando para um endereço de teste do colaborador, e assinar. Anotar tipos e ordem, sem copiar o conteúdo. Apagar o webhook no fim |
| 2. Nova tentativa de cartão recusado na renovação | **Talvez.** Assinar com um cartão de recusa e primeira cobrança amanhã. Se o Asaas aceitar, acompanhar a cobrança por alguns dias. Se recusar já no cadastro, não há como testar agora: perguntar ao suporte do Asaas |
| 3. Pagar a fatura atrasada com outro cartão troca o cartão da assinatura | **Só se o item 2 gerar uma cobrança vencida.** Pagar essa fatura com outra bandeira e ver o cartão da assinatura no painel. Senão, perguntar ao suporte |

O item 1 é necessário para o plano 34. O item 2 afeta a tolerância do plano 35, e o item 3, o plano 36.

### Fora do escopo
- Próximos planos: 34 Webhooks (confirma pagamento e "Atrasada"), 35 Bloqueio, 36 Minha assinatura (cancelar, trocar cartão, histórico),
  37 Admin e produção.
- Consulta automática e repetida ao Asaas, e rotina em segundo plano.
- Troca de plano pela própria conta, plano anual, Pix e boleto.
- Voltar a assinar respeitando o mês já pago: depende do "pago até" (planos 34 e 36).
- Guardar endereço ou telefone digitado, e buscar o endereço pelo CEP.

### Documentação a atualizar
- `CLAUDE.md` da raiz: módulo 33 e resumo do Asaas.
- `AgendaFotografo.WebApi/CLAUDE.md`: endpoints, serviço `Assinaturas`, regra de um Checkout aberto, `PagamentoDisponivel`, telefone e endereço
  só repassados, `deleted` antes de `status` e valor mínimo.
- `AgendaFotografo.Infra.Data/CLAUDE.md`: `ASSINATURAS` e a migration `Assinaturas`.
- `AgendaFotografo.WebSPA/CLAUDE.md`: menu, estados da tela e retorno.
- `docs/deploy.md`: permissões novas da chave, chave vazia até a etapa 7, retorno só com `https` (o Asaas recusa `localhost`) e, para a
  política de privacidade do plano 37, o envio de telefone e endereço ao Asaas.
- `docs/testes/usuarios.md`: contas usadas, sem senha.

### Decidido pelo colaborador (25/12/2026)
1. A tabela é `ASSINATURAS`, com prefixo `ASN_` e os campos da etapa 1 (`ASS_` já é de `ASSINANTES`).
2. A conta "Sem prazo" não assina. Para cobrar, o Admin põe uma data de fim de teste na ficha.
3. Se os itens 2 e 3 do desenho não puderem ser testados no Sandbox, a obra segue para o plano 34 com o item 1 conferido. Os outros dois
   são perguntados ao suporte do Asaas, e os planos 35 e 36 só fecham com a resposta.
4. Assinatura ativa no Asaas sem linha no banco: só recusar, sem gravar. A tabela fica como está.
5. Conferência no Sandbox autorizada, com dados fictícios e a chave de teste.
6. Telefone e endereço são pedidos na tela antes de "Assinar" e só repassados ao Asaas. O endereço não é guardado no banco.

## 2. Execução (pedreiros)

### Back-end
Etapas 1 e 2 (25/12/2026), antes da conferência no Sandbox. As etapas 3 e 4 estão nos blocos seguintes.

- **Etapa 1, arquivos**: criados `Domain/Entities/Assinatura.cs`, `Domain/Enums/StatusAssinatura.cs` e `Infra.Data/Mapping/AssinaturaMap.cs`;
  alterados `EfDbContext.cs` (DbSet `Assinaturas` e map) e `PlanoController.cs` (recusa no `Excluir`).
- **Etapa 2, arquivos**: criados `CrossCutting/Services/Asaas/Models/AsaasCheckout.cs` e `AsaasAssinatura.cs`; alterado `AsaasClient.cs`
  (`CriarCheckoutAsync`, `CancelarCheckoutAsync`, `ListarAssinaturasAsync`, conferência do link; `EnviarClienteAsync` virou `EnviarJsonAsync`).
- **Endpoints**: nenhum novo. `DELETE api/Plano/Excluir` ganhou o 400 "Este plano já teve assinaturas. Inative-o em vez de excluir."
- **Migration**: `20261225174850_Assinaturas`, só `CreateTable` `ASSINATURAS` com as duas FKs `Restrict` e os índices (o `Down` remove só a
  tabela). Criada com a factory fictícia; não aplicada.
- **Build**: `dotnet build` sem erros (os 2 avisos `NU1903` do pacote `Microsoft.Bcl.Cryptography` não vêm desta obra).
- **Testes**: 153 de 153 verificações com handler HTTP falso, em projeto temporário fora do repositório (corpo do Checkout, limites de 30 e
  150, data `AAAA-MM-DD`, links ausentes, `http` e hosts parecidos, `hasMore`, 400/401/403/404/429/5xx, tempo esgotado, rede, resposta
  ilegível, chave vazia sem chamada e log sem códigos, link, valor ou `description`). Nada foi chamado no Asaas nem no banco.
- **Desvios do plano**: nenhum no escopo. Escolhas onde o plano não detalhava, todas para o lado seguro:
  - o cancelamento só conta como confirmado se a resposta trouxer `status` `CANCELED` ou `EXPIRED` (conferir no item 5 do Sandbox);
  - a lista de assinaturas também falha se `hasMore` ou `data` faltarem, ou se um item vier sem `id`;
  - além do host, o link é recusado com porta diferente, usuário no endereço, espaço, barra invertida, caractere fora do ASCII ou mais de
    500 caracteres;
  - `imageBase64` não é enviado (item 2 do Sandbox).
- **Ponto a decidir antes da etapa 3: resolvido** (decisão 4 do colaborador): assinatura ativa no Asaas sem linha no banco só é recusada,
  sem gravar. A tabela e a migration ficaram como estavam.

Etapa 3 (serviço `Assinaturas`) e complementos da etapa 2.

- **Criados** (em `WebApi/`): `Services/Asaas/Assinaturas.cs`, `Models/Assinatura/AssinarModel.cs`, `Validators/Assinatura/AssinarValidator.cs`.
- **Alterados**: `Services/Asaas/AsaasClientes.cs` (`GarantirDentroDaTravaAsync`, contato, `TelefoneComDdd`), `Services/Assinantes/TesteGratis.cs`
  (`PrimeiraCobranca`), `Setup.cs`; no CrossCutting, `AsaasClient.cs` (`ObterAssinaturaAsync`), `AsaasClienteDados.cs` (telefone fixo e
  endereço) e `AsaasAssinatura.cs` (sem `NextDueDate`).
- **Endpoints**: nenhum novo nem alterado. **Migration**: nenhuma. O serviço ainda não é chamado por ninguém.
- **Build**: `dotnet build` sem erros (2 avisos `NU1903`, que não vêm desta obra).
- **Testes**: 234 de 234 verificações em projeto temporário (SQLite em memória, Asaas falso com o comportamento da seção 4, relógio
  injetado; cerca de 2 s), cobrindo as linhas do passo 3, os ramos do passo 4, cliques simultâneos, falhas, prazos, validações e log sem
  dados pessoais. Os 153 testes da etapa 2 passam (só saiu o `NextDueDate`). Não há testes do plano 32 guardados para repetir.
- **Escolhas onde o plano não diz** (conferir):
  1. linha Ativa cuja assinatura veio `EXPIRED` e não removida vira Cancelada (a tabela só trata a removida). Não enviamos `endDate`, então
     não se espera que aconteça;
  2. `Conferir` responde erro quando há assinatura sem linha ("Sua conta já tem uma assinatura."), pendência ou falha;
  3. "conta com telefone" é a que tem 10 ou 11 dígitos; outro formato vale como sem telefone (senão a conta nunca abriria o Checkout);
  4. o telefone fixo da conta agora vai como `phone` também no `PrepararCliente` e na ficha do Admin (antes não ia);
  5. o serviço devolve toda falha como `Exception` com o texto pronto, inclusive as do Asaas: o controller só precisa do `ErrorHelper.Seguro`;
  6. trava ocupada por mais de 10 s usa a mensagem do plano 32 ("Seu cadastro já está sendo preparado...");
  7. qualquer falha no cancelamento (também 401, 403, 404 e 429) segue o caminho do 400: consulta de novo e pede para aguardar.
- **Para a etapa 4**: `Assinaturas.AssinarAsync(assinanteId, AssinarModel, ct)` devolve o link; `ConferirAsync(assinanteId, ct)`. A `Situacao`
  usa `Assinaturas.MotivoIndisponivel`, `Assinaturas.PodeReaproveitar` (`PrecisaEndereco`), `AsaasClientes.TelefoneComDdd` (`PrecisaTelefone`)
  e `TesteGratis.PrimeiraCobranca`.

Etapa 4 (endpoints).

- **Alterados**: `Controllers/AssinaturaController.cs` (`Situacao` ampliada, `Assinar`, `Conferir`; saiu o `PrepararCliente`),
  `Controllers/AuthController.cs`, `Models/LoginModel.cs` e `Models/Auth/ModulosUsuarioResponse.cs` (`PagamentoDisponivel`),
  `Models/Assinatura/SituacaoAssinaturaResponse.cs`, `Services/Asaas/Assinaturas.cs` (`ObterSituacaoAsync`), `AsaasClientes.cs`,
  `Validators/Assinatura/AssinarValidator.cs` (passou a validar o documento), `Setup.cs` e `Program.cs` (política `Assinatura`).
  **Criado**: `Models/Assinatura/AssinarResponse.cs`. **Removidos**: `PrepararClienteModel`, `PrepararClienteResponse`, `PrepararClienteValidator`.
- **Endpoints**: `GET api/Assinatura/Situacao`, `POST api/Assinatura/Assinar`, `POST api/Assinatura/Conferir`; `Auth/Login` e `Auth/Modulos`
  com `PagamentoDisponivel`. Saiu `POST api/Assinatura/PrepararCliente`. **Migration**: nenhuma.
- **Build**: `dotnet build` sem erros (2 avisos `NU1903`).
- **Testes**: 296 de 296 (os da etapa 3 mais um grupo com o contêiner do `Setup` real, `ValidateOnBuild`, servidor de teste local, login
  real, SQLite e Asaas falso: cada estado do contrato, 401/403, 429, `no-store`, isolamento entre contas e valores enviados pela tela
  ignorados) e 153 de 153 da etapa 2.
- **Desvios**: `GarantirAsync` e o parâmetro `exigirAtualizacao` saíram, porque só o `PrepararCliente` os usava (saíram 3 verificações da
  etapa 3 que os exercitavam). Com pagamento desligado, `Disponivel` é falso e `Status` é nulo, mesmo que a conta tenha linha em outro
  ambiente. O SPA ainda chama o `PrepararCliente` até a etapa 5.

### Front-end
Etapa 5 (25/12/2026).

- **Criados** (em `AgendaFotografo.WebSPA/src/app/`): `utils/assinatura.ts`, `models/enums/StatusAssinatura.ts`,
  `models/DTOs/requests/AssinarModel.ts`, `models/DTOs/responses/AssinarResponse.ts`.
- **Alterados**: tela `modules/assinante/assinatura/assinatura-index/` (`.ts` e `.html`), `assinatura.routes.ts` e `app.routes.ts`
  (comentários), `services/assinatura.service.ts`, `SituacaoAssinatura.ts`, `ModulosUsuario.ts`, `AuthModel.ts`, `Usuario.ts`,
  `core/auth/auth.service.ts`, `core/services/plano-modulo.service.ts`, `core/navigation/menu.data.ts` e `navigation.service.ts`,
  `environment.ts` e `environment.prod.ts`, `CLAUDE.md` do SPA.
- **Removidos**: `PrepararClienteModel.ts` e `PrepararClienteResponse.ts`.
- **Rotas e menu**: rota `/assinante/assinatura` já existia; item "Minha assinatura" no fim do menu do assinante, só com
  `PagamentoDisponivel`.
- **Permissões**: só a role Assinante; sem módulo de plano.
- **Build**: `npx ng build` sem erros (saída fora do repositório).
- **Testes**: 32 de 32 verificações das regras puras (link, datas, estados, texto de erro) em script temporário. A tela não foi aberta
  no navegador, nem contra a API.
- **Desvios do plano**: nenhum no escopo. Escolhas onde o plano não diz:
  - status 3 (Atrasada, só a partir do plano 34): plano, valor, data e "Há uma pendência na sua assinatura. Fale com o suporte.", sem botões;
  - com `?retorno=sucesso` e sem assinatura aberta, aparecem a mensagem de confirmação e o botão de conferir;
  - em "cancelado" e "expirado", o botão de tentar de novo é o próprio "Assinar" ou "Continuar pagamento";
  - o texto da API só é mostrado em 400, 403 e 429; nos demais erros, mensagem padrão.

## 3. Revisão (revisor)

### Rodada 1 (25/12/2026)

- Veredito: Precisa de ajustes (1 Importante, que depende de um teste no Sandbox)
- Build: `dotnet build` da WebApi e dependências OK (2 avisos `NU1903`, anteriores à obra); `npx ng build` OK. Saídas fora do repositório
- Testes simulados: 296 de 296 (contra a DLL recém-compilada), 153 de 153 e 32 de 32

**Critérios de pronto:** os 21 estão cumpridos no código. Os que dependem do Asaas real só foram vistos com respostas simuladas.

| Critérios | Onde |
|---|---|
| 1, 4, 5 | `Assinaturas.cs:182`, `76-85`, `210-220` e `268-287` |
| 2, 3, 17, 18 | `Assinaturas.cs:293-384` |
| 6 | `Assinaturas.cs:259-261`, `AsaasClient.cs:172-184`, `utils/assinatura.ts:36-48` |
| 7, 8, 9, 19 | `Assinaturas.cs:66-70`, `184-187`, `208`, `248-250`; `TesteGratis.cs` (`PrimeiraCobranca`) |
| 10, 20 | `assinatura-index.component.ts:109-169`, `.html:118`; `AsaasAssinatura` não lê `nextDueDate` |
| 11, 12, 13 | `AssinaturaController.cs:18-76`, `AuthController.cs` (`PagamentoDisponivel`), `navigation.service.ts:84-86` |
| 14, 15, 16 | migration `Assinaturas` (só `CreateTable`), `PlanoController.Excluir`, `AsaasClientes.cs:126` e `201-220` |
| 21 | builds acima |

**Pontos fortes**
- A trava cobre a operação inteira, a linha é relida dentro dela, e o link só sai depois de gravado. Tempo esgotado, falha ao gravar ou aba
  fechada não levam a dois Checkouts pagáveis criados pelo sistema.
- `deleted` é conferido antes de `status`, e a lista vazia sozinha não cancela nada.
- Conta, plano, valor e data vêm sempre do banco. Não há id de assinante no contrato, então não há como alcançar outra conta.
- Telefone e endereço não têm coluna, não voltam na resposta e não vão a log, URL ou armazenamento do navegador.
- Com a chave vazia: sem item de menu, sem chamada ao Asaas e sem leitura de `ASSINATURAS` na `Situacao`. SPA sem `PagamentoDisponivel`
  (sessão antiga) trata como falso.
- Token vencido na volta do Asaas: conferido com o roteador do Angular, o `?retorno=sucesso` sobrevive ao login.

**Crítico**
Nenhum.

**Importante**
1. `Assinaturas.cs:210-220` e `assinatura-index.component.html:33-40` (back-end e front-end): a volta por "cancelado" e por "expirado" manda
   "Use o botão abaixo para tentar de novo", mas o botão pode não funcionar. O comportamento do Asaas nesses dois casos não foi testado
   (seção 4). Simulado com o código atual:
   - **Cancelado**: se sair pela página do Asaas deixa o Checkout `CANCELED` (a referência descreve `cancelUrl` como "URL de direcionamento
     para checkout cancelado"), "Continuar pagamento" devolve o mesmo link morto por até 55 minutos. Depois disso, o cancelamento dá 400 e a
     tela pede para aguardar até completar 70 minutos.
   - **Expirado**: a pessoa volta aos 60 minutos, preenche o endereço, e o sistema tenta cancelar um Checkout já vencido. Se o Asaas
     responder 400, como faz com o já pago e o já cancelado, aparece "Há um pagamento em andamento" por cerca de 10 minutos.

   Por que importa: é a saída mais comum de quem desiste ou demora, e o roteiro espera que funcione. Não há risco de cobrança dupla.
   Como corrigir: antes de mexer, testar no Sandbox (1) o status depois de sair pelo botão da página e (2) o cancelamento de um Checkout
   vencido. Se o vencido der 400, trocar o texto de "expirado" para avisar da espera de cerca de 10 minutos, sem encurtar a margem no
   servidor. Se o cancelado ficar `CANCELED`, o plano volta ao engenheiro: a regra de reaproveitar precisa prever o link morto. Se o Asaas
   mantiver o Checkout aberto e aceitar cancelar o vencido, o item cai sem mudança.

**Menor**
1. `Assinaturas.cs:357-369` (back-end): uma assinatura ativa que não veio do Checkout da linha (criada à mão no painel) é adotada pela linha
   Aguardando, e o link é apagado do banco sem cancelar o Checkout. Quem ainda está com a página aberta consegue pagar: duas assinaturas
   ativas (simulado). O próximo acesso acusa a pendência, mas a cobrança é dupla. O plano manda aceitar a assinatura; falta fechar o Checkout
   ou registrar o risco: até a etapa 7, não criar assinatura à mão no painel para conta com Checkout aberto.
2. `assinatura-index.component.ts:140` (front-end): com `?retorno=sucesso` e a situação "indisponível", a tela não chama `Conferir`. Se o Admin
   puser a conta "Sem prazo" ou mudar o preço com o Checkout aberto, a pessoa paga, volta e lê "Sua conta está liberada sem cobrança.", com a
   assinatura ativa no Asaas. Correção: na volta com sucesso, conferir também nesse estado; a API já aceita.
3. `utils/assinatura.ts:27` (front-end): "hoje" é a data do aparelho, e a cobrança segue o horário de Brasília. Em Manaus, entre 23h e meia-noite,
   com o teste vencido, a tela diz "Hoje nada é cobrado", e o Asaas já cobra. Correção: a API informar se a cobrança é imediata.
4. `AsaasClientes.cs:204` (back-end): só o tamanho do telefone é conferido. Se a conta tem um telefone de 10 ou 11 dígitos que o Asaas recusa, a
   tela não mostra o campo e a pessoa não consegue corrigir: só o Admin. Registrar no atendimento ou pedir outro telefone nesse caso.
5. `assinatura-index.component.ts:166` (front-end): se o `Conferir` da volta falha com "Encontramos uma pendência...", aparece junto
   "Confirmando seu pagamento", que diz o contrário.
6. `assinatura-index.component.ts:247-259` (front-end): o `retorno` sai da URL antes da primeira resposta. Se a API derrubar a sessão com 401
   (token ainda válido no navegador), ele se perde no login. A tela mostra "Já paguei, conferir", então dá para seguir.
7. `AgendaFotografo.WebApi/CLAUDE.md:65` (documentação): o título ainda diz "planos 31 e 32 ... nada é cobrado", o do Checkout diz que a tela
   está por fazer, e `LoginResponse` "traz os mesmos três campos" (agora são quatro).
8. `assinatura-index.component.html:25-28 e 60-114` (front-end): "Assinatura criada" aparece duas vezes quando a cobrança é hoje, e a indentação
   dos campos está irregular.

**O que os testes simulados não provam**
- O Asaas falso nunca vence um Checkout sozinho: o caso "fecha em 65 minutos" passa porque ele aceita o cancelamento.
- O banco é SQLite: índices únicos, datas e isolamento do MySQL não são exercitados.
- O grupo HTTP monta o próprio servidor com o `Setup` real, sem o `Program.cs`. A ordem do limite por conta e o texto do 429 foram conferidos só
  por leitura.
- Os 32 testes do SPA cobrem funções puras, não a tela.

**Não verificado**
- Tela no navegador, inclusive 360 px, volta pelo botão do navegador e preenchimento automático: roteiro da seção 1.
- Migration no MySQL real: só ao iniciar a API.
- Se `checkoutSession` é igual ao `id` devolvido na criação. A seção 4 só diz que vem preenchido; a regra de "Checkout já usado" depende disso.
  Comparar os dois no Sandbox.
- Host do link em produção (`asaas.com` ou `www.asaas.com`): vem da documentação, não de uma chamada.
- Checkout com cobrança "hoje" pago depois da meia-noite.

### Ajustes da revisão (25/12/2026)
Feitos os dois testes no Sandbox que o Importante 1 pedia (resultados na seção 4):
- **Cancelado**: o Checkout continua aberto e o link reaproveitado funciona. Essa parte cai sem mudança.
- **Expirado**: o Asaas recusa o cancelamento (400). O texto da volta por "expirado" em `assinatura-index.component.html` agora diz
  "O prazo da página de pagamento terminou. Espere cerca de 10 minutos e use o botão abaixo para tentar de novo." A margem do servidor não mudou.

Os 8 Menores não foram alterados.

### Conferência do ajuste (25/12/2026)

- Veredito: Aprovado. Conferido por leitura; builds e testes não foram repetidos (o do SPA está com a sessão principal)

1. Volta por "cancelado" e "expirado": RESOLVIDO.
   - **Cancelado**: caiu sem mudança. O Checkout continua aberto, então devolver o mesmo link (`Assinaturas.cs:215-216`) está certo, e fechá-lo
     depois funciona (200).
   - **Expirado** (`assinatura-index.component.html:37-40`): o texto pede para esperar cerca de 10 minutos, que é a margem do servidor. Antes
     disso, o 400 leva a uma nova consulta e a "Há um pagamento em andamento" (`Assinaturas.cs:277-282`), sem criar nada. Depois, o Checkout é
     dado por fechado sem chamar o cancelamento (`Assinaturas.cs:212-213`), e outro é criado.

**Efeito dos resultados novos em `Assinaturas.cs`**
- `checkoutSession` idêntico ao `id` confirma as regras das linhas 358 e 373. Sai da lista "Não verificado" da rodada 1.
- O 400 do vencido já era tratado como falta de confirmação. A margem de 10 minutos deve ficar: ela protege quem pagou no fim do prazo e
  ainda não apareceu na lista.

**Problemas novos da correção**
- Nenhum.

**Pendências para o colaborador decidir**
- Os 8 Menores da rodada 1. O primeiro envolve dinheiro: até a etapa 7, não criar assinatura à mão no painel do Asaas para conta com Checkout
  aberto.

**Observações fora do escopo**
- Roteiro da seção 1, "Deixar o Checkout vencer e clicar em 'Continuar pagamento'": só abre outro Checkout cerca de 70 minutos depois da
  abertura. Entre 60 e 70, o esperado é a mensagem de pagamento em andamento, também para quem abre a tela sem passar pela volta do Asaas.

## 4. Testes (testador)

### Conferência no Sandbox antes da etapa 3 (25/12/2026)
Feita com um programa temporário fora do repositório, o `AsaasClient` real, dados fictícios e cartões de teste.

| Item | Resultado |
|---|---|
| 1. `customer` | **Aceito só se o cliente já tiver telefone, CEP, endereço, número e bairro** (400 sem eles; a cidade sai do CEP). Com eles, a assinatura fica no cliente certo e os dados vêm travados na página. `isAddressRequired: false` não dispensa o endereço |
| 1. Sem `customer` | O Asaas cria **outro** cliente com o mesmo CPF, sem a nossa referência e com avisos ligados. A consulta pelo nosso cliente não mostra a assinatura. Não serve. `customerData` também exige endereço e telefone |
| 2. `imageBase64` | Não é exigido |
| 3. `nextDueDate` | "AAAA-MM-DD" aceito; a primeira cobrança ficou na data pedida. Na assinatura, `nextDueDate` já é a **segunda** cobrança: não usar como primeira |
| 4. `callback` | `http://localhost:4200` é **recusado** (400). `https://quemclica.com.br` é aceito |
| 5. Cancelamento | Checkout aberto: 200 com `CANCELED`, e o link deixa de abrir. Já pago ou já cancelado: 400, mesma mensagem nos dois casos. **Expirado: 400**, "O Checkout não está ativo para ser cancelado." |
| 6. `checkoutSession` | Vem preenchido e é **idêntico** ao `id` devolvido na criação do Checkout. A assinatura estava na lista cerca de 8 s depois do pagamento |
| 7. Excluir cliente com assinatura | O Asaas permite e remove a assinatura junto (`deleted: true`): ela não fica cobrando. A lista por `customer` volta vazia, mesmo com `includeDeleted` |
| 8. Link e valor | Host `sandbox.asaas.com`. Valor mínimo: R$ 5,00 |

- Cartão recusado: aviso na página, nenhuma assinatura criada, e o mesmo link aceita nova tentativa.
- Assinatura removida volta com `deleted: true` **e** `status: INACTIVE`: conferir `deleted` antes do status.
- Com a primeira cobrança futura, a página do Asaas mostra "Pagar R$ ..." e "Pagamento confirmado", mesmo sem cobrar no dia.
- Atualizar o cliente sem os campos de endereço mantém o endereço no Asaas; `complement` vazio apaga o anterior; número "S/N" é aceito.
- Só telefone fixo (`phone`) ou só celular (`mobilePhone`) basta para abrir o Checkout.
- CEP inexistente: o cliente é aceito sem cidade, e o Checkout é recusado (400).
- Sair pelo botão de voltar da página do Asaas leva à `cancelUrl`, mas **não cancela** o Checkout: o mesmo link continua abrindo, e o
  cancelamento feito depois respondeu 200.
- Não testados: avisos (webhook), nova tentativa na renovação e troca de cartão pela fatura.

### Teste no navegador (25/12/2026)
- Resultado: Aprovado, com itens não testados por falta do login de Admin (ver abaixo)
- Ambiente: banco zeus confirmado; API e SPA subidos pelo testador (nenhum estava rodando); na subida foi aplicada só a migration
  `20261225174850_Assinaturas`; Asaas em Sandbox (confirmado pelo log da API, "Ambiente=Sandbox", e pelo host `sandbox.asaas.com` dos
  links; a tela `/admin/pagamentos` não foi aberta)
- Perfis usados: Assinante Individual (teste.clique32, teste.abas32, teste.semdoc32, teste.volta33), Assinante Organizador
  (teste.assinante31) e Fotógrafo (teste.fotografo31), todos `@agendafotografo.test`

**Passou**
- Menu "Minha assinatura" no Individual e no Organizador; ausente no Fotógrafo, que é redirecionado ao abrir a URL; `Situacao`, `Assinar` e
  `Conferir` respondem 403 para ele e `Situacao` responde 401 sem login.
- Teste valendo: aviso com a data certa (dia seguinte ao fim do teste) e texto da página do Asaas; telefone e CPF/CNPJ não pedidos quando a
  conta já tem.
- Validações: campos vazios, CEP incompleto, CEP inexistente ("O Asaas não aceitou os dados...") com os campos mantidos; na API, sem
  endereço, CEP inválido e número longo respondem 400 com texto.
- Cartão recusado: aviso na página do Asaas, sem assinatura, e o mesmo link aceitou o cartão aprovado em seguida.
- Pagamento aprovado (duas contas): a tela fica "Assinatura criada", com plano, valor e data da primeira cobrança, sem dizer "pago".
  `?retorno=sucesso` depois de pagar chama `Conferir` e fica Ativa.
- `?retorno=sucesso` sem pagar ("Confirmando seu pagamento", continua Aguardando), `cancelado` e `expirado` (texto dos 10 minutos).
- Duas abas e voltar pelo navegador: mesmo link, um só Checkout criado; o botão volta reativado.
- Pagar numa aba e clicar em "Continuar pagamento" na outra: "Sua conta já tem uma assinatura."; assinar de novo pela API também recusa.
- Checkout vencido (teste.assinante31): entre 60 e 70 minutos, "Há um pagamento em andamento..." (cancelamento 400, nada criado); depois de
  70 minutos, link novo.
- Conta "Sem prazo": "Sua conta está liberada sem cobrança."
- 360 px: tela do sistema e página do Asaas sem corte nem rolagem lateral.
- Chave vazia (`Asaas__ApiKey` vazia só no processo; venceu os User Secrets): sem item de menu, a URL mostra "O pagamento não está
  disponível no momento." e `Assinar` responde 400.
- `Situacao` com `Cache-Control: no-store`; log da API sem link, nome, e-mail, documento, telefone, CEP, endereço, cartão ou chave; chamadas
  do SPA só para `localhost`; sem erros no console além dos 400 esperados.
- Regressão rápida: login de Assinante e Fotógrafo e Agenda.

**Falhou**
1. Menor (visual). Assinante Organizador, telas de 1192 e 1366 px: com o item novo no menu, "Visão da semana" quebra em três linhas e
   "Minha assinatura" em duas, e a primeira linha encosta no topo. Passos: entrar como teste.assinante31 e abrir qualquer tela. Esperado:
   menu em uma linha.

**Não testado**
- Tudo o que depende do Admin: a senha do admin neste banco não é a do seed (login recusado) e o colaborador estava ausente. Ficaram de
  fora: tela `/admin/pagamentos`; menu e URL com o perfil Admin; teste vencido (cobrança hoje); plano anual; R$ 4,99 e R$ 5,00; mudar preço
  ou fim do teste com Checkout aberto; excluir plano com assinatura; salvar a ficha depois da assinatura; login e Assinantes do Admin na
  regressão.
- Conta sem telefone (o cadastro do site exige telefone; a única conta sem documento/telefone criada pelo Admin está "Sem prazo").
- Remover assinatura e excluir cliente no painel do Asaas; chave sem `SUBSCRIPTION:READ`; webhooks.
- Conferência direta no banco (sem endereço nem telefone digitado): não há coluna nova para eles e a API não os devolve; o banco não foi
  consultado.
- Respostas simuladas (tempo esgotado, falha ao gravar etc.) e pagamento depois da meia-noite.

Observação sem classificação de falha: na página do Asaas, um telefone fixo (10 dígitos) aparece no campo "Celular" com máscara de celular.
A tela do sistema demora de 10 a 20 segundos para sair de "Carregando" no computador local (banco remoto e servidor de desenvolvimento).

### Teste no navegador, segunda rodada (25/12/2026, itens do Admin)
- Resultado: Aprovado, com o texto de cobrança "hoje" depois de pagar não observado (reCAPTCHA do Asaas)
- Ambiente: banco zeus confirmado; API e SPA subidos pelo testador; nenhuma migration aplicada; Asaas em Sandbox (tela
  `/admin/pagamentos`: "Asaas conectado (Sandbox)")
- Perfis usados: Admin (login entregue pelo colaborador, fora do git), as contas novas `teste.*33` e, no menu, teste.assinante31,
  teste.clique32 e teste.fotografo31

**Passou**
- Admin: menu sem "Minha assinatura", `/assinante/assinatura` volta para o Início, e Pagamentos, Assinantes e Planos abrem.
- Teste vencido: "A primeira cobrança é hoje." na tela, a página do Asaas mostra a data de hoje e `?retorno=sucesso` sem pagar continua
  Aguardando.
- Plano anual e de R$ 4,99: "A assinatura deste plano não está disponível.", sem botão, `Assinar` 400 e nenhuma chamada de Checkout. O de
  R$ 5,00 abriu o Checkout.
- Fim do teste mudado com Checkout aberto: o Checkout anterior foi cancelado, o link antigo não mostra mais o formulário e o novo traz a
  data nova. Preço mudado (10 para 12): link novo com o valor novo.
- Pagar, mudar o preço (12 para 15) e clicar em "Continuar pagamento" numa aba antiga: 400 "Sua conta já tem uma assinatura."; a tela
  mostra Ativa com o valor contratado (R$ 12,00). Uma só assinatura no fluxo.
- Excluir plano que já teve assinatura (sem contas nele): 400 "Este plano já teve assinaturas. Inative-o em vez de excluir." Inativar
  funciona.
- Salvar a ficha depois da assinatura: "Assinante salvo com sucesso.", sem aviso do Asaas, e a conta continua com a assinatura criada.
- Conta criada pelo Admin sem telefone: a tela pede o campo, valida vazio e curto, o Checkout abre e o telefone não é gravado na conta.
- Menu em 1192, 1280, 1366 e 1440 px: uma linha e nada cortado no Organizador, Individual, Admin e Fotógrafo. No Organizador, abaixo de
  1280 px abre em gaveta (conferidos também 960 e 1279), que abre e navega; busca por ícone e por campo consulta a API; submenus
  Cadastros e Financeiro abrem.
- Log da API sem senha, chave, link, nome, e-mail, documento, telefone, CEP, endereço ou cartão. As linhas `fail` são requisições
  canceladas ao fechar as páginas do teste.

**Falhou**
- Nenhum

**Não testado**
- "Assinatura criada. A confirmação do pagamento pode levar alguns minutos." (assinatura Ativa com cobrança hoje): na conta de teste
  vencido, a página do Asaas passou a exigir reCAPTCHA ("Não sou um robô"), que o testador não resolve. Para fechar, uma pessoa abre
  "Continuar pagamento" nessa situação, marca a caixa e paga com o cartão de teste.
- Pagamento concluído pela conta sem telefone: o Checkout abriu, mas o envio não se confirmou e não foi repetido por causa do reCAPTCHA.

Observação: a listagem de Planos só oferece "Excluir" quando o plano não tem assinantes; para ver a recusa, as contas de teste foram
movidas para outro plano de teste.

### Ajuste pedido pelo colaborador depois dos testes (25/12/2026)
O pagamento abre em outra aba (o plano previa a mesma), e a tela original confere sozinha até a assinatura aparecer, sem clique. Verificado no
navegador com API e Asaas simulados: aba nova sem `opener`, falha fecha a aba, atualização sozinha (cerca de 13 s), conferência ao voltar o
foco e aba bloqueada (abre na mesma). Só front-end. Não passou pelo revisor.

### Ajustes pedidos pelo colaborador (27/12/2026)
- **Pagamento feito à mão pelo colaborador** (`teste.vencido33`, cobrança no dia 25/12): assinatura criada, vista na tela em 27/12.
- "Minha assinatura" saiu do menu principal e foi para o menu do usuário, acima de "Alterar senha". Ideia futura: tela "Meu perfil".
- O aviso de teste continuava aparecendo para quem já assinou: `Auth/TesteGratis` agora devolve nulo com assinatura Ativa ou Atrasada. Teste
  encerrado sem assinatura leva à tela de assinar. A lista e a ficha do Admin ainda mostram só a data do teste (tratar no plano 34).
- `ServerVersion.AutoDetect` rodava a cada requisição; agora, uma vez por processo. `ConfiguracaoLogin`: de cerca de 6 s para menos de 0,02 s.
- Verificado no navegador com a API real: Individual com assinatura, Organizador com teste valendo, Fotógrafo e celular (375 px); teste
  encerrado sem assinatura, com a resposta simulada. Não passou pelo revisor.
- **Tela "Minha assinatura" simplificada** (o colaborador achou confusa: dois botões de pagamento e texto demais). Uma coisa por vez: plano com
  "Assinar", os dados que faltam (se faltarem) e a espera, que se atualiza sozinha. Saíram "Continuar pagamento" e "Já paguei, conferir".
  Verificado no navegador com as respostas da assinatura simuladas (computador e 360 px). Não passou pelo revisor.
- **Aba do pagamento com a marca**: o texto solto "Abrindo o pagamento" passava pouca confiança. Agora mostra logo, "Preparando seu
  pagamento", quem é o Asaas, o plano e o valor. Verificado no navegador com a resposta simulada (computador e 360 px).
- **Pagamento real do colaborador no Sandbox** (`teste.p500x33`, 27/12): assinatura ativa no Asaas e primeira cobrança pendente para
  21/01/2027, como o previsto.
- **Menores da revisão, resolvidos em 27/12/2026** (sem passar pelo revisor):
  1. Assinatura que não veio do Checkout em aberto: a API fecha o Checkout antes de aceitá-la. Sem confirmação do Asaas, nada é gravado e a
     próxima conferência tenta de novo. Testado no Sandbox com uma assinatura criada à mão (removida no fim).
  2. Conta que ficou indisponível com o pagamento aberto: a tela confere ao carregar e, na volta com sucesso, espera a confirmação.
  3. `CobrancaHoje` vem da API; a tela não usa mais a data do aparelho.
  4. Telefone da conta com DDD inexistente ou formato errado conta como falta de telefone: a tela pede outro, e o da conta não muda.
  5. "Encontramos uma pendência..." e "Sua conta já tem uma assinatura." aparecem sozinhas, sem "Confirmando" e sem botão.
  6. O `retorno` só sai da URL depois da primeira resposta da API.
  8. Texto repetido e indentação, corrigidos.
  Tela verificada no navegador com as respostas simuladas.

### Pendências ao fechar (25/12/2026)
1. ~~Pagamento pela conta sem telefone e cobrança no dia~~: pago pelo colaborador em 27/12/2026 (`teste.semfone33`). Assinatura ativa e
   cobrança de R$ 27,00 confirmada no Asaas, e a conta passou a Ativa no sistema. O botão de volta do Asaas caiu na tela 404 porque o
   retorno usa `https://quemclica.com.br`, que ainda não tem esta tela (o Asaas recusa `localhost`). Conferir a volta de novo depois de publicar.
2. ~~Menu do Organizador quebra em várias linhas~~: corrigido em 25/12/2026. O cabeçalho também passava da largura da tela entre 960 e
   1535 px. Medido de 959 a 1920 px, com sessão simulada: uma linha e nada cortado, no Organizador e no Individual.
3. ~~Menores da revisão~~: resolvidos em 27/12/2026 (ver acima); o 7 já tinha sido corrigido no fechamento.
4. Até a etapa 7, evitar criar assinatura à mão no painel do Asaas para conta com Checkout aberto: o Checkout só é fechado quando a conta
   abre "Minha assinatura" ou clica em "Assinar"; até lá, ainda pode ser pago.
5. Itens 1 a 3 do desenho: webhook com cobrança futura (necessário para o plano 34), nova tentativa na renovação e troca de cartão pela
   fatura (perguntar ao suporte do Asaas; os planos 35 e 36 só fecham com a resposta).
6. Para o plano 37: conta bloqueada (`ASS_ATIVO`) com assinatura ativa, e nome exibido na conta de produção do Asaas.
