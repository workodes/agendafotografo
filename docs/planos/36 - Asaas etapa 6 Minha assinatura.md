# 36 - Asaas etapa 6 Minha assinatura

- Data: 27/12/2026
- Commit de partida: 94f6df6
- Alterações sem commit que são do plano 35, não deste: `CrossCutting/Services/Mail/` (`EmailMensagem`, `EmailService`, `EnvioEmailEmSegundoPlano`),
  `WebApi/Services/Emails/EmailsAcesso.cs`, `WebApi/Setup.cs` (`RodizioEmailsAcesso`), `WebApi/Services/Assinantes/TesteGratis.cs` (comentário) e
  `layout/layouts/horizontal/modern/` no SPA
- Status: Concluído com pendências menores (Ajuste 1 incluído)

## 1. Plano (engenheiro)

### Objetivo
Em "Minha assinatura", a pessoa cancela, troca o cartão, paga a fatura em atraso e vê o histórico, sem falar com o suporte. Quem cancela e volta não paga o mesmo mês duas vezes. Cancelar ou trocar o cartão nunca tira um acesso já pago.

### Como funciona

| Ação | Quando aparece | O que acontece |
|---|---|---|
| **Cancelar** | Assinatura Ativa ou Atrasada, inclusive no teste e com a conta bloqueada | Pede confirmação e remove a assinatura no Asaas. O acesso vale até o fim do mês pago ou do teste. Sem devolução |
| **Assinar de novo** | Depois de cancelar | Preço atual do plano, sem novo teste. A primeira cobrança é na maior destas datas: hoje, dia seguinte ao teste, "pago até" |
| **Trocar cartão** | Em dia, com a próxima cobrança a pelo menos 2 dias | Abre um Checkout com o mesmo plano e valor contratado e a primeira cobrança na data da próxima. A assinatura antiga sai quando a nova é confirmada |
| **Pagar fatura** | Pagamento em atraso com fatura vencida | Abre a página da fatura no Asaas |
| **Ver pagamentos** | Já houve assinatura | Vencimento, valor e situação, lidos do Asaas no clique |

### Como a troca de cartão evita cobrança dupla

**Alternativas avaliadas**

| Opção | Resultado |
|---|---|
| Trocar só pela fatura | Não serve sozinha: quem está em dia não tem fatura vencida, e não sabemos se a página troca o cartão |
| Cancelar e assinar de novo | Nunca há duas assinaturas, mas quem desiste no meio fica sem nenhuma e perde o acesso no fim do mês |
| **Checkout novo e remoção da antiga (escolhida)** | Quem desiste não perde nada. As duas só convivem até a remoção da antiga, e nenhuma cobra nos 2 dias seguintes ao pedido |

**Estado gravado, sem coluna nova**: a troca em andamento é uma linha Aguardando ao lado de uma linha vigente. Hoje esse par não existe, porque `Assinar` recusa quem já tem assinatura.

Toda conferência (tela, aviso do Asaas ou rotina diária) consulta o Asaas e decide pelo que encontra:

| O que o Asaas mostra | O que fazer |
|---|---|
| Só a antiga ativa | Nada muda. O Checkout da troca continua aberto até vencer |
| Antiga ativa **e** nova ativa, com `checkoutSession` igual ao Checkout da troca | Remover a antiga, consultar de novo e, só com `deleted` confirmado, gravar as duas linhas juntas: antiga Cancelada, nova Ativa |
| Só a nova ativa (queda depois da remoção) | Antiga Cancelada, nova Ativa |
| Remoção sem confirmação | Nada é gravado. Resultado Falha: os avisos tentam em 1, 5, 15 e 60 minutos, e a conferência, em 1 hora |
| Nova já removida | O Checkout da troca é dado por usado; a antiga continua |
| Qualquer outra combinação de duas ativas | Pendência, como hoje. Nada é removido |

| Situação | Resultado |
|---|---|
| Abandona | O Checkout vence em 60 minutos e o cartão atual continua |
| Tenta pagar tarde | O Checkout vencido não aceita pagamento |
| Clique duplo ou duas abas | A trava da conta devolve o mesmo link |
| Entra em atraso com a troca aberta | A troca já paga é concluída; outra não pode ser aberta |

O acesso não cai: a linha antiga mantém o "pago até", e a nova vale até a primeira cobrança + 5 dias.

### Decisões deste plano

| # | Decisão | Motivo |
|---|---|---|
| D1 | Sem migration | O par de linhas, os códigos e o "pago até" já bastam |
| D2 | Margem de 2 dias para trocar o cartão | Dá tempo de repetir uma remoção que falhou. Perto da cobrança, a tela informa a data e pede para trocar depois |
| D3 | A troca mantém plano e valor contratados; assinar de novo usa o preço atual | Preço novo vale só para assinatura nova |
| D4 | A troca não pede endereço | O cliente já tem esses dados no Asaas |
| D5 | Sem confirmação do Asaas, a tela nunca diz "cancelada" | A pessoa não pode achar que cancelou e ser cobrada |
| D6 | Falha na consulta das cobranças não impede cancelar | Cancelar é prioridade; o "pago até" anterior fica |
| D7 | Estorno e contestação não têm fatura a pagar | O caminho é cancelar e assinar de novo |
| D8 | O histórico não é guardado nem fica em cache | O Asaas é a fonte |

### Referência no projeto
API = `AgendaFotografo.WebApi`; SPA = `AgendaFotografo.WebSPA/src/app`.
- Desenho: `docs/superpowers/specs/2026-12-22-pagamento-asaas-design.md`, "Regra de acesso" e "Etapa 6".
- Assinatura e trava: API `Services/Asaas/Assinaturas.cs` (`ConsultarEAtualizarAsync`, `FecharAsync`, `CalcularPagamentoAsync`) e `AsaasTravas.cs`.
- Chamadas e validação de link: `AgendaFotografo.CrossCutting/Services/Asaas/AsaasClient.cs`.
- Rotina: API `Services/Asaas/AsaasEventosProcessador.cs`. Acesso: API `Services/Assinantes/AcessoConta.cs` (não muda).
- Tela: SPA `modules/assinante/assinatura/assinatura-index/`, `utils/assinatura.ts` e `utils/aba-pagamento.ts`.
- Diálogo de confirmação: SPA `modules/admin/assinantes/assinante-acoes.service.ts`.

### Passo 0: mapeamento
Não se aplica.

### Parada obrigatória: conferir no Sandbox antes da etapa 1
Programa temporário fora do repositório, com dados e cartões fictícios. Resultados na seção 4.

| # | Conferir | Se der errado |
|---|---|---|
| 1 | Fatura vencida (`invoiceUrl`): host, se abre sem login, se aceita outro cartão e se o vencimento continua o mesmo depois de paga | Sem "Pagar fatura": em atraso, a tela orienta a cancelar e assinar de novo |
| 2 | Se pagar pela página troca o cartão da assinatura (comparar só o final) | A tela avisa que o cartão da assinatura não mudou e sugere "Trocar cartão" |
| 3 | Segundo Checkout para um cliente com assinatura ativa, sem atualizar o cadastro: aceito, `checkoutSession` preenchido, data certa e nada cobrado no dia | Sem "Trocar cartão": a tela orienta a cancelar e assinar de novo |
| 4 | `DELETE subscriptions/{id}`: resposta, repetição numa já removida, permissão da chave e se a outra assinatura do cliente fica intacta | Sem permissão: o colaborador ajusta a chave antes de seguir |
| 5 | O que acontece com a cobrança **vencida** e o link dela depois da remoção | Se continuar pagável, o cancelamento também apaga a cobrança (`DELETE payments/{id}`) |

Se a página exigir "Não sou um robô", uma pessoa precisa concluir o pagamento.

### Back-end
Cada etapa termina com `dotnet build` sem erros.

**Etapa 1: chamadas no `AsaasClient`**
- Remover assinatura: `DELETE subscriptions/{id}`, por `EnviarAsync`, 15 s, sem repetição. Quem chama confirma depois com `ObterAssinaturaAsync`.
- `AsaasCobranca` passa a ler `value` e `invoiceUrl`.
- A validação do link do Checkout (https, host exato do ambiente, sem usuário nem porta) passa a valer também para a fatura.
- Apagar cobrança só se o item 5 da parada exigir.

**Etapa 2: assinar de novo sem pagar o mês duas vezes**
- `TesteGratis.PrimeiraCobranca` passa a considerar o maior "pago até" da conta no ambiente em uso. `Situacao`, reaproveitamento do Checkout e `Assinar` usam a mesma função.
- Antes de definir a data, `Assinar` recalcula as cobranças das linhas com código. Se falhar, não cria nada.
- A conferência diária inclui as canceladas alteradas nos últimos 2 dias, mesmo sem mês pago. Assim, um pagamento aprovado junto com o cancelamento não se perde. Resolve o Menor 3 da revisão do plano 35; pular se já tiver sido corrigido lá.

**Etapa 3: cancelar** (`Assinaturas`, dentro da trava)
1. Consultar o Asaas. Sem assinatura ativa, gravar o que foi visto e responder sucesso: repetir o pedido não dá erro.
2. Fechar o Checkout de troca, se houver. Se o Asaas recusar, consultar de novo:
   - a troca foi paga: remover as duas assinaturas;
   - não há prova de que fechou: responder "Há um pagamento em andamento" e não cancelar. A espera termina no máximo 10 minutos depois do vencimento do Checkout.
3. Remover e confirmar com nova consulta. Tempo esgotado também passa por essa consulta.
4. Confirmada, gravar Cancelada e recalcular o "pago até".
5. Sem confirmação: 400 "Não conseguimos confirmar o cancelamento. Tente de novo em alguns minutos."

Depois de pedida, a remoção não é interrompida se a pessoa fechar a aba.

**Etapa 4: trocar cartão**
- Recalcular as cobranças e exigir linha Ativa com a próxima cobrança ("pago até" ou, sem ele, primeira cobrança) a pelo menos 2 dias.
- Criar o Checkout com o cliente, o plano e o valor da linha vigente. Reaproveitar o que estiver aberto com os mesmos dados.
- Aplicar a tabela "O que o Asaas mostra" em `ConsultarEAtualizarAsync`. **Atenção**: hoje esse método fecha qualquer Checkout aberto quando existe assinatura ativa; isso cancelaria toda troca. A exceção vale só quando a ativa é a da própria linha vigente.
- Com troca aberta, a próxima conferência é marcada para a validade do Checkout + 10 minutos, e não para 24 horas.
- Duas ativas sem conseguir remover: log de erro com `AssinanteId`, sem códigos.

**Etapa 5: fatura e histórico**
- Fatura: confere a conta e escolhe a cobrança vencida mais recente da linha vigente. A tela não envia código nenhum.
- Sem cobrança vencida, ou com vencimento há 1 mês ou mais (pagar não liberaria o acesso): 400 "Não há fatura para pagar. Para voltar, cancele e assine de novo."
- Histórico: cobranças das linhas da conta no ambiente em uso, da mais nova para a mais antiga, até 24. Pendente apagada não aparece. Situação desconhecida sai como "Em análise".

**Etapa 6: endpoints e textos**
- `AssinaturaController`: quatro actions novas, já cobertas por role, tenant, `no-store` e liberação para conta bloqueada. Todas usam a política `Assinatura` (10 por minuto por conta, somadas a `Assinar` e `Conferir`).
- E-mails `pagamento-pendente` e `acesso-bloqueado` (HTML, texto e cópias em `docs/emails/`): trocar "fale com o suporte" por pagar a fatura ou assinar em "Minha assinatura".
- Depois de cancelar não sai e-mail de atraso. O de teste terminando e o de bloqueio continuam, no máximo um por ocasião.

### Front-end

**Etapa 7: Minha assinatura**
- Mesma rota e mesmo menu, com um botão principal por vez:

| Situação | Texto | Botão principal | Ações discretas |
|---|---|---|---|
| Em dia | "Próxima cobrança em DD/MM/AAAA." | nenhum | Trocar cartão, Ver pagamentos, Cancelar assinatura |
| Troca em andamento | "Conclua a troca na outra aba. Seu cartão atual continua valendo." | Abrir de novo | Ver pagamentos, Cancelar assinatura |
| Em atraso | "Pagamento em atraso." | Pagar fatura | Ver pagamentos, Cancelar assinatura |
| Primeiro pagamento estornado | "O pagamento foi desfeito. Para voltar, cancele e assine de novo." | nenhum | Ver pagamentos, Cancelar assinatura |
| Cancelada com prazo | "Assinatura cancelada. Você usa até DD/MM/AAAA." e a data da primeira cobrança se voltar | Assinar | Ver pagamentos |
| Cancelada sem prazo | "Assinatura cancelada." | Assinar | Ver pagamentos |

- Confirmação do cancelamento: "Cancelar a assinatura?", com "Nenhuma cobrança nova será feita. Você usa até DD/MM/AAAA. O valor já pago não é devolvido." Sem data: "Seu acesso pode ser bloqueado agora."
- Botões do diálogo: "Cancelar assinatura" e "Manter".
- Fatura e troca abrem em outra aba, com a página de espera e a conferência automática que já existem. A espera da troca termina quando `TrocaEmAndamento` fica falso.
- `?retorno=cancelado` com assinatura vigente: "A troca não foi concluída. Seu cartão atual continua valendo."
- O histórico abre na própria tela, só no clique, e pode ser fechado.
- Conta bloqueada: some a orientação de falar com o suporte quando houver fatura a pagar. Ao liberar, segue o "Entrar no sistema" do plano 35.

### App (Flutter)
Não se aplica.

### Contrato back ↔ front/app

| Endpoint | Entrada | Saída |
|---|---|---|
| `POST api/Assinatura/Cancelar` | nenhuma | `SituacaoAssinaturaResponse` |
| `POST api/Assinatura/TrocarCartao` | nenhuma | `AssinarResponse { Link }` |
| `POST api/Assinatura/Fatura` | nenhuma | `AssinarResponse { Link }` |
| `GET api/Assinatura/Historico` | nenhuma | lista de `{ Vencimento, Valor, Situacao }` |

Erros: 400 e 429 em texto, como hoje.

Propriedades novas em `Assinatura/Situacao` e `Conferir`:

| Propriedade | Tipo | Significado |
|---|---|---|
| `Cancelada` | bool | Já teve assinatura e não há vigente |
| `UsaAte` | "AAAA-MM-DD" ou nulo | Maior data entre teste e "pago até", se for de hoje em diante |
| `ProximaCobranca` | "AAAA-MM-DD" ou nulo | Só com assinatura em dia |
| `PodeTrocarCartao` | bool | Ativa e com a margem de 2 dias |
| `PodePagarFatura` | bool | Atrasada e sem o primeiro pagamento estornado |
| `TrocaEmAndamento` | bool | Há Checkout de troca que ainda pode ser pago |

`PagoAte` passa a ser o maior da conta, para não sumir depois da troca. `StatusAssinatura` e `SituacaoPagamento` não mudam.

Enum novo `SituacaoCobranca`: 1 Paga, 2 AVencer, 3 Vencida, 4 Estornada, 5 Contestada, 6 EmAnalise.

### Critérios de pronto
1. A antiga só é removida com exatamente duas ativas: uma com o código da linha vigente, outra com o `checkoutSession` da troca. Qualquer outro caso vira pendência.
2. A nova só é gravada como Ativa depois de a remoção da antiga ser confirmada, na mesma gravação.
3. Queda em qualquer ponto da troca é resolvida pela conferência seguinte, sem ação da pessoa.
4. Conferir a conta com o Checkout de troca aberto e não pago não fecha o Checkout.
5. Trocar cartão é recusado em atraso, em confirmação e com menos de 2 dias para a cobrança.
6. A troca usa o valor contratado mesmo com o preço alterado; assinar de novo usa o preço atual.
7. "Pago até" e acesso não diminuem na troca nem no cancelamento.
8. Quem assina de novo com mês pago tem a primeira cobrança no "pago até". Se as cobranças não puderem ser consultadas, nenhum Checkout é criado.
9. Cancelar duas vezes responde sucesso nas duas. Tempo esgotado só vira sucesso com `deleted` confirmado.
10. Cancelar funciona em dia, no teste, em atraso e com a conta bloqueada.
11. Cancelar com a troca já paga remove as duas assinaturas.
12. A fatura é da própria conta e só sai com o host do ambiente. Nenhum endpoint novo recebe código do Asaas.
13. O histórico não traz link nem código, não grava nada e só chama o Asaas no clique.
14. Admin e Fotografo recebem 403 nos quatro endpoints; Assinante bloqueado não recebe 402.
15. Todo acesso que altera algo no Asaas usa a trava da conta, sem transação aberta durante a chamada.
16. Logs sem link, código, valor, cartão, nome ou documento, exceto os códigos que o log HTTP padrão já mostra no endereço chamado.
17. Depois de cancelar, nenhum e-mail de pagamento pendente é enviado.
18. Nenhuma migration nova; `dotnet build` e `npm run build` sem erros.

### Roteiro de teste
Banco zeus e Asaas Sandbox, com contas de teste novas. Bloqueio ligado só por variável no processo local e e-mail em modo Pasta ou desligado. Sem SQL manual.

| Teste | Esperado |
|---|---|
| Cancelar no teste, com mês pago, em atraso e bloqueado | Removida no Asaas; data de uso certa na tela |
| Cancelar com mês pago e assinar de novo | Primeira cobrança no "pago até"; nada cobrado no dia |
| Mudar o preço, trocar o cartão e depois cancelar e assinar | Troca com valor antigo; nova assinatura com valor novo |
| Trocar o cartão e pagar | Uma só ativa no Asaas, com a data da próxima cobrança |
| Trocar e abandonar; clicar duas vezes; usar duas abas | Antiga intacta; um só Checkout |
| Pagar a troca com a API desligada e religar | A antiga é removida sozinha |
| Cancelar com o Checkout de troca aberto e com ele já pago | Nenhuma ativa no fim |
| Forçar vencimento, bloquear e pagar a fatura | Acesso volta sem novo login |
| Estornar o primeiro pagamento | Sem "Pagar fatura"; cancelar e assinar de novo funciona |
| Histórico com cobrança paga, vencida, estornada e a vencer | Datas, valores e situações certos |
| Organizador e Individual, em 1280 e 360 px | Sem corte nem rolagem lateral |

Com respostas simuladas, fora do repositório: remoção com tempo esgotado antes e depois de valer, remoção recusada, queda entre remover e gravar, duas ativas desconhecidas, host de fatura inválido, 429 e meses curtos.

### Riscos aceitos
- Se a remoção da antiga falhar por 2 dias seguidos, pode haver cobrança dupla. Fica no log, e o Admin remove e estorna no painel do Asaas. A tela de alerta é do plano 37.
- Estorno ou contestação do último mês **depois** de uma troca: o acesso segue até a primeira cobrança da nova + 5 dias.
- Contrato no dia 31 trocado ou refeito num mês curto passa a cobrar no dia mais cedo.
- Uma cobrança em processamento na hora do cancelamento pode ser aprovada. O mês conta como pago, e a pessoa usa até o fim dele.
- Continua proibido ligar o bloqueio em produção antes do plano 37.

### Decisões aprovadas (27/12/2026)
O colaborador pediu para seguir com as recomendações, sem parar, e mostrar no fim o que foi escolhido. Ele não leu o texto final deste plano.
1. Conferência no Sandbox com dados e cartões fictícios. Se uma página pedir "Não sou um robô", o item fica sem teste e o que depende dele não é construído.
2. Quem ficou mais de um mês em atraso paga só a fatura vencida mais recente.
3. Quem cancela com fatura vencida não continua devendo: ela deixa de valer junto com a assinatura.

### Documentação a atualizar
- `CLAUDE.md` da raiz (módulo 36), da WebApi (regra das duas assinaturas, endpoints, conferência) e do WebSPA (estados da tela).
- Desenho do pagamento: margem de 2 dias, data ao assinar de novo e resultados do Sandbox.
- `docs/deploy.md`: permissão da chave para remover assinatura.

### Fora do escopo
- Telas do Admin, alerta de duas assinaturas, troca de plano com assinatura ativa e produção (plano 37).
- Troca de plano pela conta, estorno pela tela, Pix e boleto.
- E-mail de confirmação de cancelamento ou de troca, recibo e exportação do histórico.
- Mais de uma instância da API e teste de carga.

### Ajuste 1: "Voltar a assinar" num passo só (pedido pelo colaborador em 27/12/2026)
Quem não tem fatura que possa ser paga deixa de cancelar e assinar em dois passos. Um botão faz tudo. Sem migration.

**Quando aparece** (no lugar de "cancele e assine de novo"):
- primeiro pagamento estornado ou contestado (Atrasada com `PodePagarFatura` falso);
- `POST Fatura` respondeu que não há fatura para pagar e a assinatura continua em atraso.

**Endpoint**: `POST api/Assinatura/VoltarAAssinar`, com a mesma entrada, a mesma saída (`{ Link }`) e os mesmos erros do `Assinar`. Role Assinante, liberado com
a conta bloqueada, `no-store`, política `Assinatura`. Tudo dentro da trava da conta, nesta ordem:
1. Validar o que o `Assinar` valida (dados, plano, documento, "Sem prazo"). Se algo impedir, nada é cancelado.
2. Conferir no Asaas. Assinatura já em dia: 400 "Seu pagamento já foi confirmado.". Fatura que ainda pode ser paga: 400 "Há uma fatura para pagar. Use
   Pagar fatura.". Nos dois casos nada é cancelado. Sem assinatura vigente: segue como o `Assinar`.
3. Cancelar pelas mesmas regras do `Cancelar`, inclusive Checkout de troca aberto ou já pago. Sem confirmação do Asaas, responder o texto do
   cancelamento e **não** abrir pagamento.
4. Criar o Checkout como o `Assinar`: preço atual, sem novo teste, primeira cobrança pela mesma função.

Se o passo 4 falhar, a conta fica Cancelada e a tela mostra o "Assinar" normal.

**Tela**: botão principal "Voltar a assinar", que abre o mesmo formulário do "Assinar", com o preço atual, a data da primeira cobrança e a frase "Sua
assinatura anterior será encerrada e passa a valer a nova, com o valor e a data acima." (texto trocado na revisão: serve para atraso e estorno). "Cancelar
assinatura" volta a ser só ação discreta. Os textos "Para voltar, cancele e assine de novo." viram "Para voltar, assine de novo.", iguais nos dois lados.

**Contrato de apoio à tela** (`Situacao`, `Conferir` e `Cancelar`): só com assinatura Atrasada e o plano atual assinável, senão nulo/false:
`PlanoAtualNome` (string), `PrecoAtual` (decimal), `PrimeiraCobrancaAoVoltar` ("AAAA-MM-DD", a mesma regra do `VoltarAAssinar`) e `CobrancaHojeAoVoltar`
(bool). `PlanoValor` e `PrimeiraCobranca` continuam os contratados. Sem `PrecoAtual`, a volta não é oferecida. Em atraso, `PrecisaEndereco` é sempre verdadeiro.

**Critérios de pronto**: nunca há duas assinaturas ativas; nada é cancelado quando há fatura recente, pagamento confirmado ou impedimento para assinar;
clique duplo gera um só Checkout; queda entre cancelar e criar o Checkout deixa a conta Cancelada, e ela consegue assinar.

## 2. Execução (pedreiros)

### Back-end
Etapas 1 a 3 construídas (27/12/2026). Etapas 4 a 6 pendentes. Nenhum endpoint novo ainda: `Assinaturas.CancelarAsync` ganha a action na etapa 6.

- Alterados: `CrossCutting/Services/Asaas/AsaasClient.cs` (`RemoverAssinaturaAsync`; `LinkDoAsaasValido` público, para o Checkout e a fatura) e `Models/AsaasCobranca.cs` (`Value`, `InvoiceUrl`); WebApi `Services/Asaas/Assinaturas.cs` (cancelar, consulta separada da gravação, data ao assinar de novo), `AsaasEventosProcessador.cs` e `Services/Assinantes/TesteGratis.cs`.
- `DELETE payments/{id}` não foi construído (parada obrigatória, item 5).
- Migration: nenhuma.
- Para as etapas 4 a 6: `LerAssinaturasAsync` só lê e `AplicarAsync` grava; a etapa 4 muda `AplicarAsync` (tabela da troca e o Checkout que não pode ser fechado) sem mexer no cancelamento. `Situacao.PagoAte` já é o maior da conta.
- Decisões de detalhe:
  - Cancelar remove toda assinatura ativa ligada a uma linha da conta (pelo código ou pelo Checkout). Ativa sem linha, status desconhecido ou assinatura sumida = pendência, e nada é removido.
  - Checkout de troca comprovadamente encerrado vira linha Cancelada na hora, mesmo que a remoção falhe depois: ele não pode mais ser pago, e uma linha Aguardando sem link apareceria na tela.
  - Sem assinatura ativa, a troca ainda aberta também é fechada antes de responder sucesso.
  - Qualquer falha do cancelamento (inclusive na primeira consulta) responde o texto do passo 5.
  - Assinar de novo com pendência nas cobranças responde o texto de pendência; com falha, o de `MsgFalha`.
- Ajuste do plano 35 (Menor da conferência): destinatário recusado de vez (`RecipientNotAccepted`, 5xx) não desfaz a marca do e-mail de acesso (`EnvioEmailEmSegundoPlano.cs`; `CLAUDE.md` da WebApi).
- Documentação do plano 36 (`CLAUDE.md`, desenho, `deploy.md`): fica para as próximas etapas.
- Verificação: `dotnet build` sem erros (só o NU1903); programa temporário (removido), 34 de 34, com SQLite e Asaas simulado. Não verificado: Asaas real (inclusive o host da fatura em produção), MySQL, SMTP e API iniciada.

Etapas 4 a 6 construídas (27/12/2026), com a documentação de back-end. O que o bloco acima dá como pendente está feito.

- Criados: `WebApi/Models/Assinatura/SituacaoCobranca.cs` e `CobrancaHistoricoItem.cs`.
- Alterados: `Services/Asaas/Assinaturas.cs` e `AssinaturaExibicao.cs`, `Controllers/AssinaturaController.cs` e `AssinanteController.cs`, `SituacaoAssinaturaResponse.cs`, e-mails `pagamento-pendente` (HTML, texto, `docs/emails/`) e `acesso-bloqueado` (idem), `CLAUDE.md` da raiz e da WebApi, desenho do pagamento e `docs/deploy.md`.
- Endpoints: `POST api/Assinatura/Cancelar`, `TrocarCartao`, `Fatura`; `GET api/Assinatura/Historico`. Contrato como na tabela do plano.
- Migration: nenhuma.
- Desvios do plano: nenhum.
- Decisões de detalhe:
  - `PagoAte` do Admin (lista e ficha) e o `Pagamento` usam o maior da conta, senão depois da troca apareceria sem mês pago.
  - `PodeTrocarCartao` continua verdadeiro com a troca aberta (o "Abrir de novo" usa o mesmo endpoint).
  - Clicar em trocar quando a troca já foi paga conclui a troca e responde "Seu cartão já foi trocado.", sem abrir outra.
  - "1 mês ou mais" da fatura usa a mesma conta do "pago até" (meses curtos voltam ao dia contratado).
  - O histórico esconde toda cobrança apagada que não seja paga, estornada ou contestada.
- Verificação: `dotnet build` sem erros (só o NU1903); programa temporário (removido), 70 de 70, com SQLite, Asaas simulado e os quatro endpoints no pipeline MVC com os filtros reais. Não verificado: Asaas real, MySQL, API iniciada (`Program.cs` não executado) e aparência dos e-mails.

### Front-end
Etapa 7 construída numa cópia do SPA (o repositório estava em uso nos testes do plano 35).

- Criados (em `WebSPA/src/app`): `models/enums/SituacaoCobranca.ts`, `models/DTOs/responses/CobrancaHistoricoItem.ts`.
- Alterados: `assinatura-index` (ts e html), `services/assinatura.service.ts`, `utils/assinatura.ts` e `aba-pagamento.ts`, `models/DTOs/responses/SituacaoAssinatura.ts`, `environments/environment.ts` e `environment.prod.ts`, CLAUDE.md do WebSPA.
- Rotas, menu e permissões: sem mudança.
- Desvios do plano: nenhum.
- Decisões de detalhe: em dia e confirmado, "Próxima cobrança em" substitui "Pago até"; sem margem para trocar o cartão, a tela diz para esperar a cobrança; depois do 400 de fatura, "Cancelar assinatura" vira o botão principal; `retorno=expirado` com assinatura vigente mostra o mesmo texto de troca não concluída; confirmação de cancelamento em menos de 500 ms é ignorada (no celular, o clique duplo confirmava); conta já bloqueada e sem data não recebe "Seu acesso pode ser bloqueado agora"; conferência automática a cada 20 s (antes 15 s), no mínimo 10 s entre duas, com pausa de 1 minuto depois de um 429, para sobrar limite aos botões; nenhuma mensagem de "cartão trocado" é deduzida pela tela.
- Verificação: `npm run build` sem erros; no navegador (Edge, API simulada, 1280 e 360 px): as linhas da tabela, diálogo com e sem data, clique duplo, 400, 429 e falha de rede, histórico vazio, cheio e com erro, troca, fatura, volta do Checkout, assinar pela primeira vez e conta bloqueada nos dois tipos de plano. Não testado com a API real nem com o Asaas.

### Ajustes da revisão (back-end)
1. Importante 1: `ObterFaturaAsync` responde 400 "Seu pagamento já foi confirmado." quando, depois da conferência da própria action, a assinatura vigente está Ativa, inclusive se ela já estava (`WebApi/Services/Asaas/Assinaturas.cs`). Os demais casos mantêm o texto anterior.
2. Menor 1: o Admin calculava o `Pagamento` sobre a linha com o "pago até" trocado pelo da conta. Agora a linha fica intacta e o maior da conta vai à parte (`WebApi/Controllers/AssinanteController.cs`, `LinhasAtuaisAsync`); só um "pago até" de hoje em diante conta como mês pago de outra linha. A tela da própria pessoa já calculava assim.
3. Menor 2: item 36 do `CLAUDE.md` da raiz atualizado.
- Verificação: `dotnet build` sem erros; programa temporário (removido), 7 de 7. Não verificado: Asaas real, MySQL e API iniciada.

### Ajustes da revisão (front-end)
Rodada 1, na cópia do SPA (`assinatura-index.component.ts`).

1. Importante 1: "Seu pagamento já foi confirmado." (400 do `POST Fatura`) aparece como aviso, com a situação recarregada. Erro vindo do pedido da fatura é apagado quando a situação deixa de estar em atraso, e "Cancelar assinatura" deixa de ser o botão principal (`abrirPagina`, `acompanharEsperaVigente`).
2. Importante 1: assinatura Atrasada, bloqueada ou não, é conferida ao abrir a tela e ao voltar o foco, com o mesmo intervalo mínimo de 10 s e a pausa depois do 429 (`conferirEmSilencio`).
3. Menor 3: comentário de `VIGIA_INTERVALO_MS` corrigido.

Verificação: `npm run build` sem erros; no navegador (Edge, API simulada, 1280 e 360 px): atraso pago por fora, os três 400 com a situação recarregada em dia, 400 de fatura ainda em atraso, foco antes e depois de 10 s e pausa depois do 429.

### Ajuste 1 (back-end)
- Endpoint novo: `POST api/Assinatura/VoltarAAssinar` (entrada, saída e erros do `Assinar`; contrato da seção sem mudança). Sem migration.
- Alterados: `WebApi/Services/Asaas/Assinaturas.cs` (`VoltarAAssinarAsync`; os passos do `Assinar` viraram `PrepararAssinaturaAsync` e `AbrirCheckoutAsync`, e a regra da fatura, `FaturaPagavelAsync`, sem mudar o comportamento), `Controllers/AssinaturaController.cs`, `CLAUDE.md` da WebApi e linha 36 do `CLAUDE.md` da raiz. O texto da fatura agora é "Não há fatura para pagar. Para voltar, assine de novo.".
- Decisões de detalhe:
  - Com assinatura vigente, telefone e endereço são exigidos antes de cancelar; sem vigente, vale a regra do `Assinar`.
  - O cliente no Asaas é atualizado antes da conferência (é onde o Asaas pode recusar os dados).
  - Troca de cartão já paga é concluída pela conferência, e a resposta é "Seu pagamento já foi confirmado.", sem cancelar a assinatura nova.
  - Falha inesperada durante o cancelamento responde o texto do cancelamento.
- Verificação: `dotnet build` sem erros; programa temporário (removido), 33 de 33, com SQLite, Asaas simulado e o endpoint no pipeline MVC com os filtros reais. Não verificado: Asaas real, MySQL e API iniciada.

- Complemento: `Situacao`, `Conferir` e `Cancelar` ganharam `PlanoAtualNome`, `PrecoAtual`, `PrimeiraCobrancaAoVoltar` e `CobrancaHojeAoVoltar` (`SituacaoAssinaturaResponse.cs`, `Assinaturas.ObterSituacaoAsync`; `CLAUDE.md` da WebApi); em atraso `PrecisaEndereco` passou a ser sempre verdadeiro. Verificação: `dotnet build` sem erros; programa temporário (removido), 8 de 8.

### Ajuste 1 (front-end)
- Arquivos (em `AgendaFotografo.WebSPA/`): `modules/assinante/assinatura/assinatura-index/` (`.ts` e `.html`), `services/assinatura.service.ts`, `models/DTOs/responses/SituacaoAssinatura.ts`, `utils/assinatura.ts`, `environments/environment.ts` e `environment.prod.ts` (`assinatura.voltarAAssinar`), `CLAUDE.md`.
- Rotas, menu e permissões: sem mudança.
- Comportamento: "Voltar a assinar" em atraso com estorno ou depois do 400 sem fatura, só com `PrecoAtual` preenchido; abre o formulário com plano, preço e data novos e o aviso de encerramento; "Ir para o pagamento" abre a aba no clique. "Cancelar assinatura" ficou só discreto.
- Decisões de detalhe: o botão nunca envia direto (a pessoa lê o aviso antes); endereço sempre pedido na volta; envio em menos de 500 ms ignorado; depois de erro, o formulário continua com o digitado se a assinatura segue em atraso; sem `PrecoAtual`, o erro da fatura mostra só "Não há fatura para pagar."; na espera aparece "Sua assinatura anterior foi encerrada.".
- Verificação: `npm run build` sem erros; navegador (Edge) com API simulada em 1280 e 360 px, 236 de 236 (estorno, sem fatura, cada erro incluindo pagamento em andamento, rede e 429, conta bloqueada nos dois tipos, campos nulos ou ausentes, primeira assinatura, trocar cartão, pagar fatura e cancelar). Não verificado: API real, banco, Asaas, aparelho real e app instalado (link na mesma aba).
- Ajustes da revisão (Menores 3, 4 e 5):
  - 3: o formulário avisa "Seu acesso pode ser bloqueado até o novo pagamento ser confirmado." quando a conta não está bloqueada. O contrato não distingue o estorno de um segundo mês da fatura velha, então "Os meses em atraso não serão cobrados." saiu dos dois casos; o texto é "Sua assinatura anterior será encerrada e passa a valer a nova, com o valor e a data acima.".
  - 4: pendência na conferência automática fecha o formulário (`voltando = false`).
  - 5: comentários atualizados.
  - Verificação: `npm run build` sem erros; navegador com API simulada em 1280 e 360 px, 104 de 104.
- Correção dos Menores 1 e 2 da revisão do Ajuste 1 (`Services/Asaas/Assinaturas.cs`, só `VoltarAAssinar`; `Cancelar`, `Assinar` e `Fatura` sem mudança de comportamento; `CLAUDE.md` da WebApi atualizado):
  1. Cobrança em análise de risco (`AWAITING_RISK_ANALYSIS`, qualquer uma da linha vigente, não excluída) responde "Há um pagamento em andamento. Aguarde alguns minutos e confira de novo.", sem cancelar nem criar nada. Estados de contestação continuam liberando o botão.
  2. Se as cobranças não puderem ser lidas depois do cancelamento, o Checkout não é criado: resposta igual à do `Assinar`, a conta fica Cancelada e pode usar "Assinar".
  - Verificação: `dotnet build` sem erros e programa temporário 12/12 (SQLite e Asaas simulado, apagado no fim), com atraso antigo, estorno e contestação ainda aceitos. Não verificado: Asaas real, MySQL e API iniciada.

## 3. Revisão (revisor)

### Rodada 1 (27/12/2026)

- Veredito: Precisa de ajustes (1 Importante, com parte no back-end e parte no front-end)
- Build: `dotnet build --no-incremental` OK (só o aviso NU1903, já existente); `npm run build` OK na cópia do SPA
- Como foi conferido: leitura do código e simulação de cabeça. Nada foi executado contra a API, o banco ou o Asaas. Linhas de `Assinaturas.cs` são de `WebApi/Services/Asaas/`.

| Critério | Situação |
|---|---|
| 1. Antiga só sai com exatamente duas ativas certas | Cumprido: `Assinaturas.cs`, `AplicarAsync` (condição com `ativas.Count == 2`, código da vigente e `checkoutSession` da troca) |
| 2. Nova Ativa só com a remoção confirmada, na mesma gravação | Cumprido: `RemoverEConfirmarAsync` antes de alterar as linhas; um só `GravarAsync` |
| 3. Queda resolvida pela conferência seguinte | Cumprido na leitura: só a nova ativa conclui a troca; falha marca nova conferência em 1 hora |
| 4. Conferir não fecha o Checkout da troca | Cumprido: exceção para a ativa da própria linha vigente |
| 5. Troca recusada em atraso, em confirmação e com menos de 2 dias | Cumprido: `TrocarNaTravaAsync` |
| 6. Valor contratado na troca, preço atual ao reassinar | Cumprido: `vigente.ASN_VALOR` na troca, `conta.PlanoValor` em `AssinarNaTravaAsync` |
| 7. "Pago até" e acesso não diminuem | Cumprido: a linha Cancelada mantém o "pago até". No cancelamento acaba a tolerância de 5 dias, e o diálogo avisa |
| 8. Reassinar cobra no "pago até"; sem consulta, não cria | Cumprido: `CalcularPagamentoAsync` antes de `TesteGratis.PrimeiraCobranca` |
| 9. Cancelar duas vezes; tempo esgotado só com `deleted` | Cumprido |
| 10. Cancelar em dia, no teste, em atraso e bloqueada | Cumprido |
| 11. Cancelar com a troca paga remove as duas | Cumprido: `AtivasDaConta` aceita a nascida do Checkout |
| 12. Fatura da própria conta, host do ambiente, sem código na entrada | Cumprido: `ObterFaturaAsync` e `LinkDoAsaasValido` |
| 13. Histórico sem link nem código, sem gravar, só no clique | Cumprido |
| 14. 403 para Admin e Fotografo; sem 402 para bloqueado | Cumprido: `[Authorize]` e `[LiberadoSemPagamento]` na classe `AssinaturaController` |
| 15. Trava da conta, sem transação aberta | Cumprido |
| 16. Logs limpos | Cumprido |
| 17. Sem e-mail de pendência depois de cancelar | Cumprido: `AcessoConta.Avaliar` só gera `PagamentoPendente` com linha vigente |
| 18. Sem migration, builds sem erros | Cumprido |

**Pontos fortes**
- Leitura do Asaas (`LerAssinaturasAsync`) separada da gravação (`AplicarAsync`): tela, aviso e rotina seguem a mesma regra.
- Não encontrei combinação em que a assinatura errada seja removida ou em que a conta fique sem nenhuma por causa da troca. Na dúvida, é pendência e nada é removido.
- A remoção só vale com `deleted` lido de novo, inclusive depois de tempo esgotado.
- A tela nunca afirma "cancelada" nem "cartão trocado" sem a resposta da API.
- Contrato igual nos dois lados (nomes, enum e os dois `environment`).
- O Menor da conferência do plano 35 foi resolvido: destinatário recusado de vez não desfaz a marca (`EnvioEmailEmSegundoPlano.cs`).

**Crítico**
- Nenhum

**Importante**
1. Quem acabou de pagar a fatura pode ser orientado a cancelar a assinatura.
   - Back-end, `Assinaturas.cs`, `ObterFaturaAsync`: a action confere a conta antes. Se o pagamento já entrou, a linha passa de Atrasada para Ativa e a resposta é "Não há fatura para pagar. Para voltar, cancele e assine de novo.".
   - Front-end, `src/app/modules/assinante/assinatura/assinatura-index/assinatura-index.component.ts`, `abrirPagina` e `aplicar`: a situação é recarregada como Ativa, mas o erro continua na tela. Fica "Pagamento confirmado" com a orientação de cancelar logo abaixo.
   - Front-end, `conferirEmSilencio`: com a assinatura Atrasada e a conta ainda não bloqueada, a tela não confere ao abrir nem ao voltar o foco. Só confere se a fatura foi aberta naquela mesma tela.
   - Quando acontece: a pessoa paga e recarrega a tela, volta da fatura aberta na mesma aba (app instalado ou aba bloqueada) ou paga por fora, e clica em "Pagar fatura" antes de o aviso do Asaas ser processado (ou com os avisos desligados).
   - Por que importa: a pessoa pode cancelar uma assinatura que acabou de pagar.
   - Como corrigir: no back-end, responder outro texto quando a linha já está Ativa (ex.: "Seu pagamento já foi confirmado."). No front-end, mostrar esse texto como aviso, como já é feito com "Seu cartão já foi trocado.", e conferir ao abrir e ao voltar o foco também com a assinatura Atrasada.

**Menor**
1. Back-end, `Controllers/AssinanteController.cs`, `LinhasAtuaisAsync`: o "pago até" da linha é trocado pelo maior da conta antes de calcular o `Pagamento`. Quem cancelou há meses, ganhou novo teste e assinou de novo aparece no Admin como "Confirmando pagamento", e na própria tela como "Assinatura criada". Corrigir calculando com a linha original e o maior da conta em separado.
2. Back-end, `CLAUDE.md` da raiz: o item 36 ainda diz "aguarda front-end".
3. Front-end, `assinatura-index.component.ts`, comentário de `VIGIA_INTERVALO_MS`: diz que a conferência automática gasta no máximo 3 por minuto por aba, mas voltar o foco também confere (mínimo de 10 s), o que chega a 6. Ainda cabe no limite de 10; corrigir o comentário.

**Não verificado**
- Asaas real, MySQL, API iniciada e telas no navegador: seguir o roteiro de teste, principalmente troca paga com a API desligada, cancelamento com a troca já paga e fatura paga com a conta bloqueada.
- Host da fatura em produção (`LinkDoAsaasValido` aceita `asaas.com` e `www.asaas.com`): conferir no plano 37.
- O front-end foi revisado na cópia. Ao levar para o repositório, conferir que ficou igual e rodar `npm run build` de novo.

**Aviso (IIS)**: a obra altera a rotina `AsaasEventosProcessador`. Se a API for publicada em IIS, o Application Pool precisa de `AlwaysRunning`, `Idle Time-out = 0` e `Preload Enabled`; senão, a conferência das trocas e dos cancelamentos para quando o site fica ocioso. No Docker (publicação atual) não se aplica.

### Conferência do ajuste (27/12/2026)

- Veredito: Aprovado, sem pendências
- Build: `dotnet build --no-incremental` OK (só o NU1903); `npm run build` OK na cópia do SPA
- Conferido por leitura do código; nada foi executado contra a API, o banco ou o Asaas.

1. Importante 1, back-end: RESOLVIDO (`WebApi/Services/Asaas/Assinaturas.cs:55` e `ObterFaturaAsync`, linha 723 em diante). Com a assinatura Ativa depois da conferência, responde "Seu pagamento já foi confirmado."; sem fatura em atraso de verdade, o texto anterior continua.
2. Importante 1, front-end: RESOLVIDO (`assinatura-index.component.ts:64`, `abrirPagina`, `acompanharEsperaVigente`, `conferirEmSilencio`). O texto é idêntico ao da API e aparece como aviso. O erro da fatura some quando a conta sai do atraso. Assinatura Atrasada é conferida ao abrir e ao voltar o foco.
3. Menor 1: RESOLVIDO (`WebApi/Controllers/AssinanteController.cs`, `LinhasAtuaisAsync`). A linha fica intacta, e o maior "pago até" vai à parte, na lista e na ficha.
4. Menor 2: RESOLVIDO (`CLAUDE.md` da raiz, item 36).
5. Menor 3: RESOLVIDO (comentário de `VIGIA_INTERVALO_MS`).

**Sem regressão**
- Cancelar e trocar cartão: o erro continua na tela, porque só o erro vindo da fatura é apagado. Cada ação nova limpa a marca (`iniciarAcao`).
- Conferência automática: continuam o mínimo de 10 s, a pausa depois do 429 e a espera enquanto há ação em andamento. Em atraso sem fatura aberta não há repetição, só ao abrir e ao voltar o foco.

**Problemas novos da correção**
- Nenhum

**Pendências para o colaborador decidir**
- Nenhuma

**Observações fora do escopo**
- O front-end ainda está só na cópia: levar para o repositório, conferir que ficou igual e rodar `npm run build` antes dos testes no navegador.

### Ajuste 1 (27/12/2026)

- Veredito: Aprovado (nenhum Crítico nem Importante; 5 Menores)
- Build: `dotnet build --no-incremental` OK (só o NU1903); `npm run build` OK, já no repositório
- Conferido por leitura do código e simulação de cabeça; nada foi executado contra a API, o banco ou o Asaas.

| Cenário | Resultado da leitura |
|---|---|
| Fatura pagável, pagamento já confirmado ou impedimento para assinar | Nada é cancelado: as três recusas vêm antes de `CancelarParaVoltarAsync` (`Assinaturas.cs`, `VoltarAAssinarAsync`) |
| Duas ativas | Não ocorre: o Checkout novo só nasce com `deleted` confirmado em todas as ativas |
| Queda ou aba fechada entre cancelar e criar o Checkout | A conta fica Cancelada e a tela mostra "Assinar" |
| Remoção sem confirmação | Texto do cancelamento, nenhum Checkout. Repetir conclui |
| Clique duplo e duas abas | A trava faz a segunda esperar; ela encontra a conta sem vigente e devolve o mesmo link |
| Troca aberta | O Checkout da troca é fechado antes; sem prova, "Há um pagamento em andamento" |
| Troca já paga | A conferência conclui a troca e responde "Seu pagamento já foi confirmado." |
| Estorno de um segundo mês | Só aparece depois de "Pagar fatura" responder que não há fatura. Funciona, com a ressalva do Menor 3 |
| `Assinar`, `Cancelar`, `Fatura` e troca | Mesmas etapas, ordem e textos de antes da separação, fora o texto novo da fatura |
| Preço e data | Mesmas fontes da cobrança: preço atual do plano e `TesteGratis.PrimeiraCobranca` |
| Contrato | Rota, propriedades e textos comparados pela tela idênticos nos dois lados e nos dois `environment` |

**Pontos fortes**
- Tudo o que pode recusar vem antes do cancelamento, inclusive telefone, endereço e o aceite dos dados pelo Asaas.
- O cancelamento é o mesmo método do `Cancelar`, sem regra duplicada.
- Depois de qualquer erro, a tela lê a situação de novo, sem supor se a antiga foi encerrada.

**Crítico**
- Nenhum

**Importante**
- Nenhum

**Menor**
1. Back-end, `Assinaturas.cs`, `FaturaPagavelAsync` e `VoltarAAssinarAsync`: cobrança em análise de risco (`AWAITING_RISK_ANALYSIS`) não conta como vencida nem como paga. Com dois meses vencidos e o mais recente pago e em análise, a resposta é "sem fatura", e a volta encerra a assinatura e cobra de novo hoje. Se a análise aprovar, são duas cobranças. É raro, e o plano já aceita esse risco no `Cancelar`, mas aqui há cobrança nova: recomendo corrigir antes da produção, respondendo "Há um pagamento em andamento" quando houver cobrança nessa situação.
2. Back-end, `Assinaturas.cs`, `CancelarNaTravaAsync` seguido de `AbrirCheckoutAsync`: se a leitura das cobranças falhar depois do cancelamento, a volta usa o "pago até" lido segundos antes. O `Assinar` não cria nada nesse caso. Só importa se um pagamento entrar nesse intervalo. Corrigir exigindo a leitura boa antes de abrir o Checkout.
3. Front-end, `assinatura-index.component.html`, aviso de "Voltar a assinar": quem ainda está nos 5 dias de tolerância perde o acesso assim que a antiga é encerrada, até pagar, e o formulário não avisa (o diálogo de cancelar avisa). No estorno de um segundo mês também aparece "Os meses em atraso não serão cobrados.", que o plano não quer em caso de estorno.
4. Front-end, `assinatura-index.component.ts`, `conferirEmSilencio`: se a conferência automática responder pendência com o formulário da volta aberto, `passo` vira `resumo`, mas `voltando` continua verdadeiro. Somem o formulário, o resumo e os botões; fica só a mensagem do suporte, até recarregar. Corrigir com `voltando = false` nesse ponto.
5. Front-end, `assinatura-index.component.ts`: comentários de `semFatura`, `orientaSuporte` e `acompanharEsperaVigente` ainda falam em cancelar e assinar de novo.

**Não verificado**
- Asaas real, MySQL, API iniciada e a tela com a API real. Testar: estorno e volta num passo só; duas abas; volta com a troca aberta; abandonar o pagamento depois da volta e usar "Assinar".
- Fatura vencida há 1 mês ou mais e falha na remoção: difíceis de reproduzir no Sandbox; só simuladas pelos construtores.

O aviso do IIS da rodada 1 continua valendo.

## 4. Testes (testador)

### Conferência no Sandbox antes de construir (27/12/2026)
Programa temporário fora do repositório e páginas do Asaas abertas no navegador, com clientes e cartões fictícios, removidos no fim. Nenhuma página
pediu para resolver desafio de robô. **Os 5 itens passaram: a obra segue sem corte.**

| # | Resultado |
|---|---|
| 1. Fatura vencida | Host `sandbox.asaas.com`, abre sem login e aceita outro cartão (crédito ou débito). Depois de paga: `CONFIRMED`, com o mesmo vencimento |
| 2. Cartão da assinatura | **Pagar pela página da fatura troca o cartão da assinatura** (de Visa para Mastercard). Não é preciso o aviso de que o cartão não mudou |
| 3. Segundo Checkout | Aceito com assinatura ativa no mesmo cliente, sem atualizar o cadastro e sem pedir endereço. Assinatura nova `ACTIVE`, `checkoutSession` igual ao Checkout, primeira cobrança `PENDING` na data pedida e nada cobrado no dia |
| 4. Remoção | 200 com `deleted: true`, com a chave atual. Repetir numa já removida também dá 200. A outra assinatura do cliente fica intacta, e a cobrança paga da antiga continua na lista |
| 5. Fatura vencida depois da remoção | Some da lista de cobranças e fica `deleted: true`. A página diz que foi removida e não aceita pagamento: **não é preciso `DELETE payments/{id}`** |

- O segundo Checkout não foi testado num cliente sem endereço. Toda assinatura feita pelo sistema já exigiu o endereço antes.
- **Para o plano 37**: a página da fatura mostra a quem paga o nome, o CNPJ, o e-mail, o endereço e parte do telefone da conta do Asaas. Conferir
  esses dados na conta de produção.

### Teste no navegador (27/12/2026)
- Resultado: Aprovado, com três pontos menores e itens não testados
- Ambiente: banco zeus confirmado pela trava; API e SPA subidos pelo testador; Asaas em Sandbox; e-mail desligado (confirmado no log); `Asaas__BloqueioLigado` desligado no começo e ligado só no processo local para os casos de bloqueio. Sem webhook.
- Perfis usados: Individual (teste.a36, b36, c36, d36, e36, g36, h36), Organizador (teste.f36), Fotógrafo (teste.fotografo31), Admin (pela API), todos `@agendafotografo.test`
- Admin, só em contas e plano de teste, pela API: datas do teste grátis, plano "Teste 36 preco" e troca de plano da h36.

**Passou**
- Troca de cartão com mês pago e no teste: valor contratado, primeira cobrança da nova na data da próxima, nada cobrado no dia, uma só ativa no Asaas e acesso igual.
- Troca paga com a API desligada: concluída ao abrir a tela (a36) e sozinha, pela rotina, sem abrir a tela (d36; prevista para 19:11, validade do Checkout + 10 min, e conferida às 19:14). Nos dois casos a antiga saiu e ficou uma só ativa.
- Cancelar com o Checkout de troca aberto (o Checkout deixa de aceitar pagamento) e com a troca já paga (as duas removidas): nenhuma ativa.
- Cancelar no teste, com mês pago, em atraso (fatura aparece como cancelada no Asaas) e bloqueada; duas vezes e em duas abas, sem erro. Diálogo com a data certa e "Manter" não cancela.
- Assinar de novo com mês pago: primeira cobrança no "pago até", nada cobrado no dia. Preço novo ao assinar (R$ 19,00), antigo na troca (R$ 12,00; o pagamento dessa troca não foi feito).
- Fatura vencida paga pela página: a tela se atualizou sem novo login. Paga por fora: "Seu pagamento já foi confirmado.".
- Estorno do primeiro pagamento: bloqueio, sem "Pagar fatura", cancelar e assinar de novo funciona e "Entrar no sistema" libera.
- Primeira assinatura (Individual e Organizador, inclusive bloqueado), faixa de teste terminando e "Entrar no sistema".
- Histórico: paga, vencida, estornada e a vencer (a vencer pela API); conta sem assinatura não mostra "Ver pagamentos".
- Margem de 2 dias (tela sem o botão e API 400), troca em atraso recusada, clique duplo (um só Checkout), duas abas (mesmo link), `?retorno=cancelado`, abandonar a troca, limite de 10 por minuto (429 em texto).
- Admin e Fotógrafo: 403 nos quatro endpoints; anônimo: 401; Assinante bloqueado: sem 402.
- Telas em 360 e 1280 px sem rolagem lateral; os dois modelos de e-mail (HTML de `docs/emails/`) em 360 px.

**Falhou**
1. Menor. Histórico aberto não se atualiza quando a situação muda na própria tela (depois de concluir a troca ou de pagar): abrir "Ver pagamentos", pagar em outra aba e voltar. Esperado: a lista acompanhar. Aconteceu: a lista antiga fica (ex.: só "Estornada" com "Pagamento confirmado" no alto) até fechar e abrir.
2. Menor. Conta "sem prazo" (data do teste apagada pelo Admin) com pagamento em atraso: "Cancelar assinatura". O diálogo diz "Seu acesso pode ser bloqueado agora.", e a tela em seguida diz "Sua conta está liberada sem cobrança.". Esperado: o diálogo não falar em bloqueio.
3. Menor (texto). Cancelada de conta "sem prazo": aparece "Assinatura cancelada. Sua conta está liberada sem cobrança.", sem "Assinar". A tabela do plano prevê "Assinar" em "Cancelada sem prazo"; decidir se a regra da conta liberada prevalece (parece intencional) e ajustar o plano.

**Observações**
- O diálogo diz "O valor já pago não é devolvido." também a quem nunca pagou (teste grátis e atraso).
- O e-mail de pagamento pendente manda pagar a fatura, mas depois de um estorno não há fatura (o caminho é cancelar e assinar de novo).
- Falhas pontuais de conexão com o zeus (Connect Timeout): uma vez "Minha assinatura" mostrou "Não foi possível abrir o pagamento agora." e voltou em "Tentar de novo".
- Assinaturas de teste no Sandbox: todas removidas (nenhuma ativa nas contas a36 a h36). Plano "Teste 36 preco" inativado. As contas continuam no banco.

**Não testado**
- Fatura vencida com a conta bloqueada: o atraso só bloqueia 5 dias depois da primeira cobrança.
- Troca de cartão paga num Checkout em que o reCAPTCHA do Asaas recusou o envio (h36, uma vez; sem desafio na tela; não foi insistido). Os demais pagamentos passaram.
- Remoção com tempo esgotado ou recusada, queda entre remover e gravar, duas ativas desconhecidas, host de fatura inválido e meses curtos (só com respostas simuladas).
- SMTP real, webhook, login com Google e telas do Admin.

### Ajuste 1: teste no navegador de "Voltar a assinar" (27/12/2026)
- Resultado: Aprovado, com um ponto menor e itens não testados
- Ambiente: banco zeus confirmado; API e SPA subidos pelo testador; Asaas em Sandbox; e-mail desligado; `Asaas__BloqueioLigado=true` só no processo local; sem webhook (conferência pela tela)
- Perfis usados: Individual (teste.j36 a n36), Fotógrafo (teste.fotografo31, só o 403), Admin (pela API: datas do teste, preço e reativação do plano "Teste 36 preco")

**Passou**
- Estorno do primeiro pagamento (conta bloqueada): "Voltar a assinar", formulário com preço e data, pagamento e "Entrar no sistema" sem novo login; uma só ativa, a antiga removida (k36).
- Preço mudado de R$ 12,00 para R$ 19,00: a tela mostrou e o Asaas cobrou R$ 19,00.
- Pagamento abandonado depois da volta: conta Cancelada, nenhuma ativa, "Assinar" abre o pagamento.
- Atraso com fatura recente: só "Pagar fatura"; `VoltarAAssinar` pela API responde 400 "Há uma fatura para pagar. Use Pagar fatura." e a assinatura continua ativa no Asaas.
- Formulário desatualizado depois de outra aba pagar: 400 "Seu pagamento já foi confirmado.", nada cancelado, tela atualizada.
- Clique duplo e duas abas: um só Checkout.
- Troca de cartão aberta, estorno e volta: nenhuma ativa sobrando, e o Checkout da troca deixa de oferecer "Pagar".
- "Sem prazo": em atraso com fatura recente e com estorno, sem "Voltar a assinar"; a API recusa sem cancelar.
- Admin e Fotógrafo: 403; anônimo: 401. Telas da volta em 360 e 1280 px sem rolagem lateral.
- Depois da reorganização do código: primeira assinatura, troca de cartão paga (uma só ativa) e cancelar.

**Falhou**
1. Menor. Conta "Sem prazo" com o primeiro pagamento estornado e o bloqueio ligado: a tela diz "Seu acesso está bloqueado" e "O pagamento foi desfeito", sem orientação nem botão de volta. A saída é "Cancelar assinatura" (libera o acesso), o que a tela não diz. Pela API, `VoltarAAssinar` responde "Sua conta está liberada sem cobrança." com a conta bloqueada. Passos: assinar, pagar, o Admin apagar a data do teste, estornar e abrir "Minha assinatura".

**Não testado**
- Fatura vencida há 1 mês ou mais ("sem fatura" na tela): o Sandbox recusa vencimento anterior a hoje.
- Pagar a fatura vencida pela página nesta rodada: a página abriu, mas o envio não confirmou a cobrança em três tentativas, sem desafio visível (provável reCAPTCHA; causa não confirmada). Tinha passado na rodada anterior.
- O primeiro envio do Checkout de j36, na volta, foi recusado pelo reCAPTCHA e não foi insistido.
- Cobrança em análise de risco, falha na remoção, falha na leitura depois do cancelamento, webhook, SMTP e telas do Admin.

### Pendências ao fechar (27/12/2026)
1. "Ver pagamentos" aberto não se atualiza quando a situação muda na mesma tela; fechar e abrir resolve.
2. Conta "Sem prazo" em atraso: o diálogo de cancelamento avisa que o acesso pode ser bloqueado, mas ela continua liberada.
3. Conta "Sem prazo" cancelada não mostra "Assinar", ao contrário da tabela da etapa 7. Segue a regra do plano 33 (sem prazo não assina): confirmar
   com o colaborador.
4. "O valor já pago não é devolvido." aparece também para quem nunca pagou.
5. O e-mail de pagamento pendente manda pagar a fatura também depois de estorno, quando não há fatura.
6. Sem teste real: fatura com a conta já bloqueada por atraso, falha na remoção da assinatura (só simulada pelos construtores), webhook com as
   funções novas, SMTP e host da fatura em produção.

### Pendências do Ajuste 1 (27/12/2026)
1. Conta "Sem prazo" com o pagamento estornado e o bloqueio ligado: a tela diz que está bloqueada e não orienta. Cancelar a assinatura libera.
   Resolver no plano 37, antes de ligar o bloqueio.
2. Página de pagamento do Asaas no Sandbox: alguns envios do navegador automático não foram aceitos (suspeita de reCAPTCHA, não confirmada).
   Fazer um pagamento à mão, no Checkout e na fatura, antes da produção.
3. Sem teste real: fatura vencida há 1 mês ou mais (o Sandbox não aceita vencimento no passado) e cobrança em análise de risco. Também falta
   confirmar se o Asaas continua gerando a fatura do mês seguinte com a anterior em atraso.
