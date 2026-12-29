 # 37 - Asaas etapa 7 Admin e preparação

- Data: 27/12/2026
- Commit de partida: 61dcba4
- Status: Concluído com pendências

## 1. Plano (engenheiro)

### Objetivo
O Admin vê quem está em atraso, quem está ou será bloqueado e por quê, e o que deu errado com o Asaas. Nenhuma ação dele deixa uma conta sendo cobrada por engano. As pendências dos planos 35 e 36 ficam resolvidas ou descartadas com motivo. Nada é ligado em produção.

### Contexto
Os planos 31 a 36 deixaram prontos a assinatura, os avisos do Asaas, o bloqueio (desligado) e "Minha assinatura". Falta o lado do Admin e resolver
as pendências, para que ligar o bloqueio seja seguro. A virada para produção fica no plano 38, porque depende da conta no Asaas, dos preços e de
uma compra real.

### O que já existe e o que falta

| Item | Hoje | Falta |
|---|---|---|
| Situação e "pago até" | Selo na lista e na ficha | Bloqueio por pagamento e motivo |
| Filtros da lista | Busca e Ativos/Bloqueados (`ASS_ATIVO`) | Filtro de pagamento |
| Pendência no Asaas (duas ativas, não encontrada) | Só no log | Gravar e mostrar |
| Avisos com erro | Gravados em `ASAASEVENTOS`, sem tela | Mostrar em "Pagamentos" |
| Trocar plano, Gratuito e bloquear | Sem conferir a assinatura: ela continua cobrando | Exigir o cancelamento |
| Excluir conta | Não existe no sistema, e o banco impede com assinatura | Nada a fazer |
| Política de privacidade | Não existe | Criar a página |
| "Fale com o suporte" | Aparece nas telas, sem contato | Mostrar o contato |

### Como funciona

**Ações do Admin numa conta com assinatura**

| Ação | Regra nova |
|---|---|
| Trocar para outro plano ou para o Gratuito | Recusada com assinatura ativa ou em atraso |
| Bloquear a conta | Igual |
| Marcar "Sem prazo" | Igual |
| Qualquer uma com pagamento aberto e não pago | O sistema fecha o pagamento aberto e segue |

Na tela é um passo só: o diálogo avisa que há assinatura e oferece "Cancelar a assinatura e continuar". Se a segunda parte falhar, a tela diz que a assinatura já foi cancelada e que falta repetir a ação.

**Quem será bloqueado**: com o bloqueio desligado, a lista já mostra "Será bloqueada ao ligar". O colaborador usa isso para dar prazo antes da virada. Funciona também sem a chave do Asaas.

### Decisões deste plano

| # | Decisão | Motivo |
|---|---|---|
| D1 | Uma coluna nova, `ASN_PENDENCIA` | Hoje a pendência só vai ao log. Duas assinaturas cobrando precisa aparecer logo |
| D2 | O Admin cancela pela ficha, com a mesma rotina da conta | Sem isso, teria de ir ao painel do Asaas e esperar a conferência |
| D3 | Conta "Sem prazo" nunca tem assinatura vigente | Só o Admin cria essa mistura, ao apagar a data. Proibir elimina a conta bloqueada sem orientação e os textos contraditórios |
| D4 | A conferência e a ação usam a trava por conta que já existe | A pessoa pode pagar enquanto o Admin troca o plano |
| D5 | Plano com assinatura vigente não pode virar grátis, anual ou menor que R$ 5,00 | A conta ficaria liberada sem cobrança e continuaria pagando |
| D6 | Mudar a data do teste para hoje ou depois limpa `ASS_ULTIMO_AVISO` | Prazo novo gera aviso novo, mesmo com menos de 15 dias |
| D7 | Sem botão de prazo em massa e sem e-mail novo: 30 dias, pela ficha | O filtro mostra as contas, e a ficha já muda a data |

### Pendências anteriores

| Pendência | Destino |
|---|---|
| Upgrade do Gratuito que já usou o teste | Etapas 5 e 9 |
| Bloqueio junto de "Pagamento confirmado" | Etapa 9 |
| Prazo de até 15 dias sem e-mail | D6 |
| 20 e-mails por hora | Descartada: com prazo novo, ninguém é bloqueado no dia de ligar, e o limite protege o "Esqueci minha senha" |
| Pendência permanente e duas assinaturas | Etapas 1, 2 e 6 |
| "Sem prazo" com estorno ou em atraso | D3 |
| Cancelada "Sem prazo" sem "Assinar" | Mantida: conta "Sem prazo" não assina |
| Histórico aberto, texto de devolução, e-mail depois de estorno | Etapas 5 e 9 |
| Fatura do mês seguinte com a anterior em atraso | Conferência abaixo; não trava a obra, porque os dois botões existem |
| Host da fatura, dados da empresa e nome exibido | Plano 38 |
| Pagamento à mão no Sandbox | Roteiro de teste, feito pelo colaborador |

### Referência no projeto
API = `AgendaFotografo.WebApi`; SPA = `AgendaFotografo.WebSPA/src/app`.
- Regra de acesso: API `Services/Assinantes/AcessoConta.cs` (`Avaliar` é função pura).
- Cancelar, conferir e fechar Checkout: API `Services/Asaas/Assinaturas.cs`; trava em `AsaasTravas.cs`.
- Ações do Admin: API `Controllers/AssinanteController.cs` (`Listar`, `Atualizar`, `AlterarPlano`, `AlterarSituacaoAsync`).
- Avisos: API `Services/Asaas/AsaasEventosProcessador.cs` e `Controllers/AsaasController.cs`.
- Telas: SPA `modules/admin/assinantes/`, `modules/admin/pagamentos/`, `modules/assinante/assinatura/`, `modules/fotografo/upgrade-plano-dialog/` e `utils/assinatura.ts`.
- Página estática: `AgendaFotografo.WebSPA/src/landing/index.html` e `AgendaFotografo.WebSPA/nginx.conf`.

### Passo 0: mapeamento
Não se aplica.

### Conferência no Sandbox (não trava a obra)
Assinatura semanal com a primeira cobrança vencida: ver se o Asaas gera as seguintes. Se o Sandbox não mostrar em poucos dias, o colaborador pergunta ao suporte do Asaas. O resultado vai para a seção 4 e para o desenho.

### Back-end
Cada etapa termina com `dotnet build` sem erros.

**Etapa 1: pendência gravada** (migration `AssinaturaPendencia`, só criada)
- `ASN_PENDENCIA`: inteiro, aceita nulo, enum `PendenciaAssinatura`.
- Gravada em todas as linhas da conta no ambiente em uso, junto com a próxima conferência. Conferência com sucesso limpa; falha de rede não altera.
- Vale também quando a troca de cartão deixa duas ativas porque a remoção da antiga falhou.
- Conta sem nenhuma linha em `ASSINATURAS` não tem onde gravar: aparece pelos avisos com erro.

**Etapa 2: situação na lista e na ficha**
- `AcessoConta.Avaliar` passa a devolver o motivo do bloqueio. A decisão continua só nele.
- Leitura para o Admin que avalia como se o bloqueio estivesse ligado. Sem chave, usa o ambiente de produção.
- `Assinante/Listar`: parâmetro `pagamento` com os filtros do contrato, combinado com a busca e a situação. Total e paginação corretos.

**Etapa 3: cancelar, conferir e proteger as ações**
- `CancelarAssinatura` e `ConferirAssinatura` no `AssinanteController`, usando os métodos que já existem em `Assinaturas`. Valem também para conta bloqueada ou Gratuito.
- Método novo em `Assinaturas`: confere que a conta não tem assinatura, fecha o Checkout aberto e entrega a trava a quem chamou. Só chama o Asaas se houver linha vigente ou Checkout aberto.
- Usado antes da transação em `AlterarPlano` (só se o plano muda), `Inativar` (só se está ativa) e `Atualizar` (só quando a data vira "Sem prazo").
- A trava é solta depois do commit e **antes** de `AsaasClientes.AtualizarAsync`, que usa a mesma trava.
- Com o pagamento desligado, assinatura vigente de produção continua impedindo a ação; a do Sandbox é ignorada.
- `Plano/Atualizar`: aplica a D5, só com consulta ao banco.

**Etapa 4: avisos e estado da configuração**
- `Asaas/Status` informa também se os avisos e o bloqueio estão ligados e quando chegou o último aviso.
- `Asaas/Avisos`: os 50 mais recentes dos últimos 30 dias com erro ou ainda pendentes, com a conta quando for conhecida. Nenhum código do Asaas sai na resposta.

**Etapa 5: ajustes**
- `Assinante/Atualizar`: aplica a D6.
- `UpgradePlano/Planos`: informa se a conta entraria bloqueada naquele plano, pela mesma `Avaliar`. Mês já pago conta. Os itens do cache da vitrine não mudam.
- E-mails `pagamento-pendente` e `acesso-bloqueado` (HTML, texto e cópias em `docs/emails/`): em vez de "pague a fatura", "abra Minha assinatura e veja como regularizar". Entra também o contato do suporte.

### Front-end

**Etapa 6: lista e ficha do Admin**
- Filtro "Pagamento": Todos, Em atraso, Bloqueadas por pagamento, Sem prazo, Com pendência. Com o bloqueio desligado, o terceiro se chama "Serão bloqueadas ao ligar".
- Selos novos com o motivo. Pendência em vermelho, por exemplo "Duas assinaturas no Asaas".
- Os filtros funcionam também em 360 px, onde a coluna de assinatura não aparece.
- Ficha: última conferência, "Conferir agora" e "Cancelar assinatura" (só com assinatura vigente).

**Etapa 7: ações do Admin**
- Bloquear, Alterar plano e "Sem prazo": o diálogo de um passo descrito em "Como funciona".
- O diálogo informa até quando a pessoa ainda usa e que o estorno é feito no painel do Asaas.

**Etapa 8: Pagamentos**
- Na tela atual: estado da conexão, dos avisos e do bloqueio, e a data do último aviso.
- Lista "Avisos com erro", com data, conta (abre a ficha) e motivo em português. Vazia: "Nenhum aviso com erro."

**Etapa 9: Minha assinatura e upgrade**
- Se o acesso mudar por fora da tela, ela recarrega a situação.
- "Ver pagamentos" aberto se atualiza quando a situação muda, sem consulta repetida.
- O texto sobre devolução só aparece para quem tem mês pago: "Para desistir em até 7 dias da contratação, fale com o suporte. Depois disso, o valor
  pago não é devolvido."
- "Suporte" vira link para o WhatsApp (27) 99670-9710 (`https://wa.me/5527996709710`). O número fica num lugar só no SPA e num só na API (e-mails).
- Upgrade que entra bloqueado avisa antes de confirmar: "Você já usou o teste grátis. O plano só libera depois do pagamento. Até lá, você vê os eventos em que foi escalado, mas não as vagas." No fim: "Entre de novo e assine em Minha assinatura."

**Etapa 10: política de privacidade**
- Página estática em `/privacidade`, no estilo da landing, com rota no `nginx.conf` e no `sitemap.xml`.
- Links no rodapé da landing, no cadastro e antes de "Ir para o pagamento".
- Conteúdo: dados guardados e motivo; envio ao Asaas de nome, CPF/CNPJ, e-mail, telefone e endereço; cartão digitado só na página do Asaas; endereço não guardado; login com Google, assistente com IA e e-mails; como pedir correção ou exclusão; empresa e contato (WhatsApp).
- Nome da empresa e CNPJ ainda não foram informados: não usar dado suposto. **A página só recebe links e só pode ir para produção com eles preenchidos.**
- O texto precisa ser aprovado pelo colaborador antes de publicar.

### App (Flutter)
Não se aplica.

### Contrato back ↔ front/app

| Endpoint (só Admin) | Entrada | Saída |
|---|---|---|
| `GET api/Assinante/Listar` | novo `pagamento` (número, opcional) | como hoje, com os campos abaixo |
| `POST api/Assinante/CancelarAssinatura` | `id` | `AssinanteModel` |
| `POST api/Assinante/ConferirAssinatura` | `id` | `AssinanteModel` |
| `GET api/Asaas/Avisos` | nenhuma | lista de `{ RecebidoEm, Tipo, AssinanteId, AssinanteNome, Situacao, ProximaTentativa }` |

| Onde | Propriedade | Tipo |
|---|---|---|
| Lista e ficha | `AcessoPagamento` | `AcessoPagamento` ou nulo |
| Lista e ficha | `AcessoMotivo` | `MotivoBloqueio` ou nulo |
| Lista e ficha | `AssinaturaPendencia` | `PendenciaAssinatura` ou nulo |
| Ficha | `AssinaturaConferidaEm` | data e hora ou nulo |
| `Asaas/Status` | `AvisosLigados`, `BloqueioLigado` | bool |
| `Asaas/Status` | `UltimoAvisoEm` | data e hora ou nulo |
| `UpgradePlano/Planos` | `BloqueadoAtePagar` | bool; não sai na vitrine pública |

| Enum | Valores |
|---|---|
| `FiltroPagamento` | 1 EmAtraso, 2 Bloqueadas, 3 SemPrazo, 4 ComPendencia |
| `AcessoPagamento` | 1 Bloqueado, 2 SeraBloqueado |
| `MotivoBloqueio` | 1 TesteVencido, 2 PagamentoEmAtraso, 3 PagamentoDesfeito, 4 AssinaturaCancelada |
| `PendenciaAssinatura` | 1 DuasAssinaturas, 2 NaoEncontrada, 3 Inativa, 4 SemCobrancas, 5 Desconhecida |
| `SituacaoAviso` | 1 Aguardando, 2 ClienteDesconhecido, 3 Pendencia, 4 Falhou, 5 SemCliente |

Erros 400, em texto:
- "Esta conta tem uma assinatura ativa. Cancele a assinatura antes."
- "Há um pagamento em andamento nesta conta. Aguarde alguns minutos e tente de novo."
- "Não conseguimos conferir a assinatura no Asaas. Nada foi alterado."
- "Há uma pendência no Asaas. Resolva no painel e clique em Conferir agora."
- "Este plano tem assinaturas ativas. O valor precisa ser mensal e de pelo menos R$ 5,00."

### Critérios de pronto
1. Trocar plano, passar ao Gratuito, bloquear e marcar "Sem prazo" são recusados com assinatura vigente, também chamando a API direto.
2. Com Checkout aberto, a ação só é gravada depois de ele ser fechado. Sem prova, nada muda.
3. Conta sem linha vigente nem Checkout aberto não gera chamada ao Asaas nessas ações. Exceção: Checkout vencido sem conferência boa posterior à validade mais 10 minutos é conferido uma vez.
4. Nenhuma transação fica aberta durante chamada ao Asaas, e a trava é solta antes de atualizar o cliente.
5. Cancelar pelo Admin usa o mesmo método da conta e só mostra "Cancelada" com a remoção confirmada.
6. Bloqueio e motivo saem só de `AcessoConta.Avaliar`. Com o bloqueio desligado, ninguém recebe 402.
7. Cada filtro devolve o total certo, inclusive com busca e mais de uma página.
8. Duas ativas gravam a pendência na primeira conferência; resolvida no painel, ela some em "Conferir agora".
9. Avisos e logs sem código do Asaas, chave, token, link, documento ou valor.
10. Data de teste nova, de hoje em diante, limpa `ASS_ULTIMO_AVISO`; salvar a ficha sem mudar a data não limpa.
11. O upgrade só avisa quando a conta entraria mesmo bloqueada; com o bloqueio desligado, não avisa.
12. Assinante e Fotógrafo recebem 403 nos endpoints novos do Admin.
13. `/privacidade` abre sem login, também ao recarregar a página.
14. A migration tem só uma coluna; `dotnet build` e `npm run build` sem erros.
15. Se a API for para o IIS: seção "Publicação (IIS)" no `CLAUDE.md` da WebApi e aviso ao colaborador para ativar `AlwaysRunning`, `Idle Time-out = 0` e `Preload Enabled`. No Docker atual não se aplica.

### Roteiro de teste
Banco zeus e Asaas Sandbox, contas de teste novas, e-mail em modo Pasta ou desligado. Bloqueio ligado só por variável no processo local. Sem SQL manual.

| Teste | Esperado |
|---|---|
| Trocar plano, Gratuito, bloquear e "Sem prazo": em dia, em atraso e no teste | Recusa pela API; na tela, cancela e conclui |
| As mesmas ações com Checkout aberto | O Checkout deixa de aceitar pagamento |
| Pagar o Checkout e trocar o plano logo em seguida | Recusa, porque já há assinatura |
| Criar à mão uma segunda assinatura no painel | "Duas assinaturas"; some depois de resolver e conferir |
| Bloqueio desligado e ligado, com e sem chave | "Será bloqueada" vira "Bloqueada"; motivos certos |
| Prazo novo de 2 dias em conta já avisada | Novo e-mail de teste terminando |
| Upgrade de quem já usou o teste | Aviso antes de confirmar |
| Estorno com o histórico aberto | Situação e lista atualizadas |
| Todas as telas em 1280 e 360 px | Sem corte nem rolagem lateral |
| **À mão, pelo colaborador**: pagar um Checkout e uma fatura vencida | Pagamento aceito e tela atualizada |

Com respostas simuladas, fora do repositório: Asaas fora do ar em cada ação e remoção sem confirmação.

### Riscos aceitos
- Com o Asaas fora do ar, o Admin não consegue bloquear uma conta com assinatura. "Redefinir acesso" troca a senha, mas não derruba a sessão aberta.
- Assinatura criada à mão no painel, para conta que nunca assinou, só aparece se o aviso chegar.
- O Admin pode cancelar a assinatura e a segunda ação falhar. A tela avisa e basta repetir.
- Assinatura que o Asaas responde 404 ("Não encontrada") impede bloquear, trocar o plano e marcar "Sem prazo" até ser resolvida.
- Com o Asaas fora do ar, conta com Checkout aberto (ou vencido e ainda sem conferência) também não pode ser bloqueada.

### Documentação a atualizar
- `CLAUDE.md` da raiz (módulos 36 e 37; o plano 34 aparece duas vezes), da WebApi, do Infra.Data e do WebSPA.
- Desenho do pagamento: conta "Sem prazo" sem assinatura e a divisão entre os planos 37 e 38.
- `docs/deploy.md`: rota `/privacidade` e o roteiro abaixo. `docs/testes/usuarios.md`: contas novas.

### Decidido pelo colaborador (27/12/2026)
1. Conta "Sem prazo" não pode ter assinatura. O Admin cancela antes de marcar, e a conta não vê "Assinar".
2. Contas atuais com teste vencido: 30 dias, com a data mudada na ficha de cada uma e mensagem do colaborador.
3. Devolução para quem pedir em até 7 dias da contratação, com estorno feito no painel do Asaas. Falta ele confirmar com advogado ou contador.
4. Suporte pelo WhatsApp (27) 99670-9710, visível nas telas, nos e-mails e na política de privacidade.

**Falta ele informar**: nome da empresa e CNPJ para a política de privacidade, e aprovar o texto dela.

### Fora do escopo
- Chave de produção, webhook de produção e ligar o bloqueio (plano 38).
- Estorno pela nossa tela, exclusão de conta, nota fiscal e painel de receita.

### Próximo plano: 38 - Virada para produção
Quase tudo é do colaborador. Código, só se a compra real mostrar algo diferente, como o host da fatura.

**Antes**
1. Conta do Asaas aprovada, com nome, CNPJ, e-mail, endereço e telefone corretos: a página da fatura mostra esses dados ao cliente.
2. Taxas conferidas na conta e preços definidos.
3. Política de privacidade aprovada e backup do banco.

**Preparar, com o bloqueio desligado**

4. Publicar o sistema com `AGENDA_ASAAS_APIKEY` vazia.
5. Pôr os preços nos planos. Eles aparecem na landing na hora.
6. Ver os filtros "Serão bloqueadas ao ligar" e "Sem prazo". **Atenção**: conta criada pelo site num plano que estava com R$ 0 ficou "Sem prazo", ou seja, grátis para sempre, até alguém pôr uma data.
7. Dar 30 dias a cada conta com teste vencido, pela ficha, e avisar as pessoas.
8. Criar a chave de produção com permissão de clientes, checkout, assinaturas (ler e remover) e cobranças. Guardar num gerenciador de senhas.
9. No Dokploy, preencher juntos a chave (entre aspas simples), `AGENDA_ASAAS_URLBASE` de produção e `AGENDA_ASAAS_WEBHOOK_TOKEN`. Conferir o `$` pelo `docs/deploy.md`.
10. Cadastrar o webhook sem `www`, em modo sequencial, com os eventos do `docs/deploy.md`.
11. "Pagamentos" deve mostrar "Asaas conectado (Produção)" e avisos ligados.

**Compra real**, com uma conta própria de teste vencido

12. Assinar com cartão real. Conferir o nome exibido, a volta para o site, o aviso recebido e o "pago até".
13. Trocar o cartão se a próxima cobrança permitir, cancelar pela tela e estornar no painel.
14. Conferir o host da fatura (o sistema aceita `asaas.com` e `www.asaas.com`). Se for outro, corrigir antes de seguir.

**Ligar**

15. Conferir que "Serão bloqueadas ao ligar" está vazio ou só com quem deve ser bloqueado.
16. Pôr `AGENDA_ASAAS_BLOQUEIO=true` e acompanhar "Pagamentos" e o filtro nos primeiros dias.

**Se der problema**: voltar `AGENDA_ASAAS_BLOQUEIO` para `false`. **Não apagar a chave** com assinaturas ativas: o Asaas continuaria cobrando, e ninguém conseguiria cancelar pela tela.

**Pronto quando**: uma assinatura real foi paga, cancelada e estornada, e o bloqueio está ligado sem atingir quem está em dia.

## 2. Execução (pedreiros)

### Back-end

**Etapas 1 a 5 prontas** (27/12/2026). O que está abaixo até "Desvios do plano" é das etapas 1 e 2; as demais vêm em seguida.

- Arquivos novos: `AgendaFotografo.Domain/Enums/PendenciaAssinatura.cs` e `MotivoBloqueio.cs`; `AgendaFotografo.WebApi/Models/Assinantes/FiltroPagamento.cs` e `AcessoPagamento.cs`; migration `AgendaFotografo.Infra.Data/Migrations/20261228001649_AssinaturaPendencia` (e o `.Designer.cs`).
- Arquivos alterados: `Assinatura.cs`, `AssinaturaMap.cs`, snapshot, `Services/Asaas/Assinaturas.cs`, `Services/Assinantes/AcessoConta.cs`, `AssinanteController.cs`, `AssinanteModel.cs`, `AssinanteListItem.cs`; `CLAUDE.md` da WebApi e do Infra.Data.
- Endpoints: nenhum novo. `GET api/Assinante/Listar` ganhou `pagamento` (1 a 4; outro valor = 400 "Filtro de pagamento inválido"). Lista e toda ficha de conta existente trazem `AcessoPagamento`, `AcessoMotivo` e `AssinaturaPendencia`; a ficha traz também `AssinaturaConferidaEm`.
- Migration: `AssinaturaPendencia` (só a coluna `ASN_PENDENCIA`, `int` nula). Criada, **não aplicada**: a API aplica ao iniciar.
- Para a etapa 3: a pendência é gravada na hora em que é vista (`Assinaturas.GravarPendenciaAsync`), em qualquer caminho, e `MarcarConferenciaAsync` com sucesso a limpa. O método novo da etapa 3 não precisa gravar nada: basta usar `ConferirNaTravaAsync`/`AtivasDaContaAsync`.
- Verificação: `dotnet build` sem erros (só o aviso NU1903, que não vem deste plano). Programa temporário com SQLite e Asaas simulado, apagado: 48 verificações sem falha, inclusive a `Avaliar` nova igual à anterior em 400 mil casos sorteados. SQL do MySQL conferido sem conectar ao banco. Não testado: API rodando, banco zeus, Asaas Sandbox e a gravação da pendência pelo `Assinar`.
- Desvios do plano:
  - a pendência não espera a próxima conferência para ser gravada: é gravada quando é vista, para valer também no `Assinar`, que não marca conferência; um `Assinar` que consulta tudo sem problema a limpa;
  - "Em atraso" segue o que a lista mostra: sem a chave do Asaas, o filtro vem vazio (o selo de situação também). Bloqueio e pendência, sem chave, usam o ambiente de produção;
  - "Sem prazo" = conta com plano (não Gratuito) sem data de teste.

**Etapas 3 a 5**

- Arquivos novos: `Models/Asaas/AsaasAvisoItem.cs` e `SituacaoAviso.cs`.
- Arquivos alterados: `Assinaturas.cs`, `AsaasTravas.cs`, `AcessoConta.cs`, `TesteGratis.cs`, `EmailModelos.cs`, `AssinanteController.cs`, `AsaasController.cs`, `PlanoController.cs`, `UpgradePlanoController.cs`, `AsaasStatusResponse.cs`, `PlanoVitrineItem.cs`, modelos `pagamento-pendente` e `acesso-bloqueado` (HTML, texto e `docs/emails/`); `CLAUDE.md` da raiz e da WebApi, desenho do pagamento e `docs/deploy.md`.
- Endpoints: `POST api/Assinante/CancelarAssinatura?id=`, `POST api/Assinante/ConferirAssinatura?id=`, `GET api/Asaas/Avisos`. Mudaram: `Assinante/AlterarPlano`, `Inativar` e `Atualizar`, `Plano/Atualizar`, `Asaas/Status`, `UpgradePlano/Planos`.
- Migration: nenhuma outra.
- Verificação: `dotnet build` sem erros. Programa temporário (API em memória, sem porta, SQLite e Asaas simulado), apagado: 123 verificações sem falha, incluindo as quatro ações em cada situação, trava, nenhuma chamada ao Asaas com transação aberta, D5, D6, avisos e 401/403. Não testado: banco zeus (MySQL), Asaas Sandbox, concorrência real no MySQL e o e-mail aberto num leitor.
- Desvios do plano:
  - com o pagamento desligado, Checkout de produção ainda aberto também impede a ação (não há como fechá-lo);
  - `Asaas/Status` diz `BloqueioLigado` só quando ele vale de fato (configuração ligada e pagamento válido);
  - a D5 olha as assinaturas vigentes, não os Checkouts abertos (como no plano): um Checkout aberto de um plano que ficou grátis ainda pode ser pago nos 60 minutos dele. Sugestão, se incomodar: recusar também nesse caso.

### Front-end
**Etapas 6 a 10 construídas** (27/12/2026).

- Criados (em `WebSPA/src`): `app/core/constants/Contato.ts`, `app/modules/shared/components/link-suporte/`, `landing/privacidade.html`.
- Alterados: `assinatura-index` (ts e html), `utils/assinatura.ts`, `upgrade-plano-dialog.component.html`, `models/DTOs/responses/VitrinePlano.ts`, `auth/sign-in` (ts e html), `landing/index.html`, `sitemap.xml`, `nginx.conf` e o `CLAUDE.md` do SPA.
- Rotas e menu: nenhuma rota do Angular nem item de menu. Permissões: sem mudança (telas do Admin continuam só Admin).
- Desvios do plano: a política está pronta, mas **desligada** (`/privacidade` = 404, fora do `sitemap.xml`, links escondidos) até o colaborador informar empresa e CNPJ e aprovar o texto.

**Para publicar a política** (tudo junto):
1. preencher `[PREENCHER: razão social e CNPJ]` em `WebSPA/src/landing/privacidade.html` e conferir a data;
2. `nginx.conf`: trocar os três `location` que respondem 404 por `location = /privacidade { try_files /landing/privacidade.html =404; }`, `location = /privacidade/ { return 301 /privacidade; }` e `location = /landing/privacidade.html { return 301 /privacidade; }`;
3. incluir `https://quemclica.com.br/privacidade` no `src/sitemap.xml`;
4. `PRIVACIDADE_PUBLICADA = true` em `core/constants/Contato.ts`;
5. tirar o `hidden` do link no rodapé de `src/landing/index.html`;
6. build, deploy e abrir/recarregar `/privacidade` sem login.

- Decisões de detalhe: nas mensagens da API que citam o suporte, o link aparece embaixo, sem mudar o texto; "mês pago ainda valendo" = `PagoAte` de hoje em diante; o link da política também aparece acima de "Assinar" quando ele abre o pagamento direto; o upgrade que entra bloqueado não mostra o selo de dias grátis; a recarga por mudança de acesso lê só a situação e não recarrega o acesso em resposta; o histórico aberto é relido uma vez por mudança de situação, sem repetição em erro.
- Verificação: `npm run build` sem erros; no Edge, com API simulada e o build servido em 127.0.0.1:4377, em 1280 e 360 px, 118 de 118 com os links desligados e de novo ligados (numa cópia). Não verificado: API real, Asaas, `nginx.conf` (não há Nginx nesta máquina) e aparelho real.

### Ajuste da revisão (back-end)
1. Importante 1, Checkout vencido sem conferência: a proteção das ações do Admin confere no Asaas, uma vez, e só segue com a consulta das assinaturas feita e sem nenhuma ativa (`Services/Asaas/Assinaturas.cs`, `TravarSemAssinaturaAsync`, `SemConferenciaAposVencer`).
2. Importante 2, bloqueio contra "Assinar"/"Voltar a assinar": `ASS_ATIVO` lido na trava; 400 "Sua conta está bloqueada. Fale com o suporte." (`Assinaturas.cs`, `LerContaAsync` e `PrepararAssinaturaAsync`).
3. Menor 2, D5 com Checkout aberto (até 10 minutos depois da validade), mesmo texto (`PlanoController.cs`, `GarantirValorCobravelAsync`).
4. Menor 4, `CancelarAssinatura` fecha o Checkout que sobrou; sem prova, 400 já existente (`AssinanteController.cs`, `CancelarEFecharCheckoutAsync`).
5. Menor 7: textos apontam para o plano 38 (`CLAUDE.md`, `docker-compose.yml`, `docs/deploy.md`).
6. Menores 1 e 6 em "Riscos aceitos" e critério 3 ajustado. Menor 3 fica com o front-end; Menor 5 sem mudança.

**Etapas 6 a 8 (Admin) e ajustes das etapas 9 e 10**
- Criados (em `WebSPA/src/app`): enums `AcessoPagamento`, `MotivoBloqueio`, `PendenciaAssinatura`, `FiltroPagamento`, `SituacaoAviso`; `models/DTOs/responses/AsaasAviso.ts`; `utils/assinatura-admin.ts`.
- Alterados: `assinante-acoes.service`, `alterar-plano-dialog`, `assinante-details`, `assinante-index`, `pagamentos-index`, `assinante.service`, `asaas.service`, modelos `Assinante`, `AssinanteListItem` e `AsaasStatus`, os dois `environment`, `plano-alterado.ts`, `upgrade-plano-dialog.component.ts`, `sign-in.component.ts`, `nao-disponivel.component.ts`; `nginx.conf`, `sitemap.xml` e o `CLAUDE.md` do SPA.
- Decisões: "Bloqueado" (ASS_ATIVO) virou "Bloqueado pelo Admin"; abaixo de `md` os selos ficam sob o nome; falha depois de cancelar abre o diálogo "Falta repetir a ação"; erro do próprio cancelamento mostra o texto da API, relê lista e ficha e não segue (a assinatura pode ter sido cancelada); "Conferir agora" só diz "Assinatura conferida." se `AssinaturaConferidaEm` avançou (relida antes); "+30 dias" na ficha, a partir de hoje ou da data atual, o que for maior; "Avisos com erro" em lista, não em tabela; a tela "não disponível" ganhou o link do suporte (antes, sem link de contato, por decisão do plano 24).
- Verificação: `npm run build` sem erros; Edge com API simulada e o build em 127.0.0.1:4377, em 1280 e 360 px, 136 de 136. Não verificado: API real, Asaas, `nginx.conf` e aparelho real.

## 3. Revisão (revisor)

### Rodada 1 (back-end) (27/12/2026)

Só as etapas 1 a 5 e a documentação delas. Front-end e conferência do contrato ficam para o segundo pedido.

- Veredito: Precisa de ajustes (2 Importantes, os dois em `Assinaturas.cs`)
- Build: `dotnet build` OK (0 erros; aviso NU1903 já existente); `npm run build` não rodado nesta parte

**Pontos fortes**
- Nenhuma transação aberta durante chamada ao Asaas. A ordem é sempre trava e depois banco, e o `Atualizar` solta a trava antes do `AtualizarAsync`: não achei deadlock. A trava é solta em todo caminho de erro, e o `Dispose` repetido é seguro.
- `Avaliar`: a decisão não mudou, só ganhou o motivo. A leitura do Admin só é usada no `AssinanteController`; filtro, login, vagas e e-mails seguem em `ObterAsync`/`ObterVariasAsync`.
- `Trocar` e `BloqueadoAtePagar` usam a mesma conta da data de teste e a mesma `Avaliar`; o cache da vitrine não é alterado.
- Filtros aplicados antes da contagem, com leituras únicas por página (sem N+1).
- Pendência gravada quando é vista, preservada em falha de rede e limpa só com sucesso, inclusive na troca de cartão com remoção falhada.
- Migration com uma só coluna; Designer e snapshot coerentes. `[Authorize(Roles = Admin)]` na classe cobre os endpoints novos. E-mails com o contato certo e cópias idênticas em `docs/emails/`.

**Critérios de pronto (back-end)**
- Cumpridos por leitura: 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 e a parte de API do 14. O 15 não se aplica (sem rotina nova).
- Parciais: 1 e 2 (Importantes 1 e 2).

**Crítico**
- Nenhum

**Importante**
1. `AgendaFotografo.WebApi/Services/Asaas/Assinaturas.cs:280-282` (com `EmAberto`, 1344): Checkout vencido e ainda não conferido é tratado como "sem Checkout". Passados 10 minutos da validade, a linha Aguardando deixa de contar, e a ação do Admin segue sem consultar o Asaas. Se a pessoa pagou e o aviso se perdeu ou o Asaas falhou, já existe assinatura cobrando, e a conta é bloqueada, vira Gratuito ou "Sem prazo" sem o Admin saber. A conferência automática pode demorar até 24 h (linha reaproveitada mantém a `ASN_PROXIMA_CONFERENCIA`) e deixa de olhar a linha 2 dias depois da validade. Corrigir: com o pagamento ligado, conferir também quando houver linha Aguardando com link e sem conferência boa posterior à validade + 10 minutos (`ASN_CONFERIDA_EM` nula ou anterior). Conferida uma vez, não chama mais. Ajustar o texto do critério 3.
2. `Assinaturas.cs:1317` (`LerContaAsync`) e `661-699` (`AssinarNaTravaAsync`): "Assinar" não confere `ASS_ATIVO` dentro da trava. Se a pessoa clica em "Assinar" enquanto o Admin bloqueia, a requisição já autenticada espera a trava (até 10 s), entra depois do commit e abre um Checkout novo para a conta bloqueada, que pode ser pago por até 60 minutos. É raro, mas é o caso que a D4 quer impedir; plano e "Sem prazo" já são relidos na trava, só o bloqueio não. Corrigir: ler `ASS_ATIVO` em `LerContaAsync` e recusar em `PrepararAssinaturaAsync`, antes de chamar o Asaas (cobre também "Voltar a assinar"). Não recusar em cancelar nem em conferir, que valem para conta bloqueada.

**Menor**
1. `Assinaturas.cs:1109-1126` e `478-484`: pendência "Não encontrada" não tem saída. Se o Asaas responde 404 para a assinatura gravada, conferir e cancelar falham sempre, e bloquear, trocar plano e "Sem prazo" ficam impossíveis; "Resolva no painel" não resolve o que não existe lá. Deve ser raro (assinatura removida volta como `deleted`, não 404; ocorreria, por exemplo, ao trocar de conta do Asaas no mesmo ambiente). Decisão do colaborador: aceitar como risco ou permitir ao menos o bloqueio.
2. `AgendaFotografo.WebApi/Controllers/PlanoController.cs:365`: a D5 não olha Checkout aberto (desvio já declarado). Quem pagar nesse intervalo fica num plano grátis e pagando. Corrigir incluindo na consulta a linha Aguardando com link e dentro da validade, ou registrar em "Riscos aceitos".
3. `Assinaturas.cs:226-241` com `AssinanteController.cs:517`: "Conferir agora" responde 200 e registra "Assinatura conferida pelo Admin" mesmo se a leitura das cobranças falhou; só a data da última conferência não muda. Corrigir devolvendo o resultado e respondendo "Não conseguimos conferir..." nessa falha.
4. `AssinanteController.cs:512`: com só um Checkout aberto, "Cancelar" responde 200 e registra "Assinatura cancelada", mas o Checkout continua aberto. A tela só mostra o botão com assinatura vigente e a ação seguinte fecha o Checkout, então afeta só quem chama a API direto.
5. `AssinanteController.cs:489-494`: em `RedefinirAcesso`, as leituras de assinatura vêm depois do commit e antes de devolver a senha. Se uma falhar, a senha já mudou e o Admin não a vê (repetir resolve). Já era assim; o plano aumentou de uma para quatro leituras.
6. Riscos aceitos: falta citar que, com o Asaas fora do ar, conta com Checkout aberto também não pode ser bloqueada (hoje por até 70 minutos; com a correção do Importante 1, até a primeira conferência boa).
7. `CLAUDE.md:120` e `:134`, `docker-compose.yml:71` e `docs/deploy.md:55-56` (tabela): ainda dizem que o bloqueio pode ser ligado depois dos planos 36 e 37; agora é só no roteiro do plano 38.

**Não verificado**
- Execução real: MySQL (tradução dos filtros e da consulta de avisos), Asaas Sandbox e concorrência. Os números dos pedreiros (48 e 123 verificações) vêm de programas apagados e não foram reproduzidos. Confirmar no roteiro de teste.
- Aparência dos e-mails num leitor real.

### Rodada 1 (front-end, contrato e conferência do back-end) (27/12/2026)

- Veredito: Aprovado (sem Crítico nem Importante). Liberado para o teste no navegador, depois de aplicada a migration `AssinaturaPendencia`.
- Build: dotnet build OK (0 erros; 2 avisos NU1903 já existentes); npm run build OK

**Conferência dos ajustes do back-end (por leitura)**
1. Importante 1, Checkout vencido sem conferência: RESOLVIDO (`Services/Asaas/Assinaturas.cs:268-330` e `:1357`). Ver o Menor 1 abaixo.
2. Importante 2, conta bloqueada pelo Admin assinando: RESOLVIDO (`Assinaturas.cs:695`); vale para Assinar e Voltar a assinar, e cancelar e conferir seguem livres.
3. Menor 2, D5 com Checkout aberto: RESOLVIDO (`PlanoController.cs:376`).
4. Menor 4, Cancelar fecha o Checkout que sobrou: RESOLVIDO (`AssinanteController.cs:514-521`). Em erro parcial a assinatura fica Cancelada no banco, sai o 400 e a tela relê.
5. Menor 7, textos sobre a virada: RESOLVIDO (`CLAUDE.md`, `docker-compose.yml`, `docs/deploy.md`).
6. Menor 3, resposta de "Conferir agora": RESOLVIDO no front-end, que compara `AssinaturaConferidaEm` antes e depois.

**Pontos fortes**
- Diálogo de um passo: se o cancelamento falha, a segunda ação não acontece; se ela falha depois do cancelamento, a tela diz o que falta repetir.
- "Assinatura cancelada." só com 200 e "Assinatura conferida." só com a data nova.
- Contrato igual nos dois lados: rotas nos dois `environment`, parâmetros, nomes, enums, nulos e o texto do 400 de assinatura ativa.
- "Minha assinatura" relê a situação quando o acesso muda, sem laço, e cancela as requisições ao sair.
- Política desligada nos três pontos: 404 no Nginx, link com `hidden` na landing e constante desligada no SPA. Número do suporte igual em todos os lugares.

**Crítico**
- Nenhum

**Importante**
- Nenhum

**Menor**
1. (back-end) `Assinaturas.cs:327`: com Checkout vencido, a ação do Admin exige também a leitura boa das cobranças. Uma assinatura antiga cancelada com pendência de cobranças pode recusar a ação sempre, mesmo provado que não há assinatura ativa. Correção: bastar a consulta das assinaturas ter dado certo.
2. (front-end) `alterar-plano-dialog.component.ts:175`: o campo de plano continua habilitado durante o cancelamento e o valor só é lido depois; trocar a opção no meio aplica outro plano. Correção: guardar o valor ao clicar ou desabilitar o campo.
3. (front-end) `assinante-acoes.service.ts:133` e `:186`: um 502/504 do Nginx numa chamada longa mostraria o HTML do erro no aviso. Correção: usar o texto padrão quando o status for 5xx ou o corpo for HTML.
4. (front-end) `assinante-index.component.ts:124`: cada abertura da lista chama `Asaas/Status`, que consulta o Asaas, só para o texto do filtro.
5. (front-end) Lista de assinantes: se a ação tira a última linha da última página, aparece "Nenhum assinante encontrado." com total maior que zero. Já existia; os filtros novos tornam mais comum. Correção: voltar uma página.
6. (front-end) `pagamentos-index.component.html:55`: o texto diz "que não foram resolvidos", mas um aviso com pendência continua 30 dias na lista mesmo depois de resolvida. Correção: ajustar o texto.
7. (docs) `CLAUDE.md:122`: o item 37 ainda diz que aguarda o front-end. Em "2. Execução", "Ajuste da revisão (back-end)" ficou no meio da parte do front-end, e as etapas 6 a 8 parecem ser dele.
8. (front-end) `sign-in.component.ts:342`: `privacidadePublicada` ficou entre um comentário do plano 23 e o campo que ele explica.

**Não verificado**
- Tradução das consultas no MySQL: a da D5 usa construções que o sistema já usa, mas não foi executada. Confirmar salvando um plano com assinatura ativa e com Checkout aberto.
- API real, Asaas Sandbox, erro parcial no cancelamento, Nginx (404 da política) e aparelho real.
- Os números dos pedreiros (118 e 136 verificações no Edge) não foram reproduzidos.
- Critério 13 (política publicada): pendente de propósito, até empresa, CNPJ e aprovação do texto.

#### Menores corrigidos depois da revisão (sessão principal)
- Menor 1: Checkout vencido não exige mais a leitura das cobranças; basta a consulta das assinaturas, que recusa a ação se falhar ou houver pendência.
- Menor 2: o plano aplicado é o do clique, e o campo fica desabilitado até o fim.
- Menores 6 e 7: textos de "Avisos com erro" e do `CLAUDE.md` da raiz.
- Menores 3, 4, 5 e 8: não corrigidos.

## 4. Testes (testador)

### Teste no navegador (27/12/2026)
- Resultado: Aprovado no que foi testado, com 3 pontos menores. Incompleto: nenhuma tela do Admin foi testada.
- Ambiente: banco zeus confirmado; API e SPA subidos pelo testador e parados no fim; Asaas Sandbox; e-mail desligado; bloqueio ligado só por variável local; migration `AssinaturaPendencia` aplicada pela API ao subir (só `ASN_PENDENCIA`).
- Perfis usados: Admin (somente pela API), Assinante Individual e Organizador e Gratuito (contas `teste.a37` a `teste.m37`, em `docs/testes/usuarios.md`).
- Assinaturas de teste criadas direto pela API do Sandbox na conta que já tinha o Checkout aberto (sem pagar pela página).

**Passou**
- Recusa pela API de trocar plano, Gratuito, bloquear e "Sem prazo", em dia, em atraso e no teste (12 de 12), sem mudar nada no Asaas. Salvar o mesmo plano é aceito.
- `CancelarAssinatura` e depois a ação: as quatro concluídas, com a remoção confirmada no Sandbox.
- Checkout aberto: bloquear, trocar plano, "Sem prazo" e Gratuito fecharam o Checkout (a página do Asaas deixou de oferecer o pagamento).
- Conta sem assinatura: todas as ações normais, sem criar cliente no Asaas.
- Duas assinaturas: "Conferir agora" grava a pendência, as ações são recusadas e, removida a duplicada, a pendência some e a data da conferência avança.
- Filtros 1 a 4 com busca, situação (ativos, bloqueados, todos) e 2 por página: totais certos, sem repetidos e iguais aos selos; filtro 9 = 400. Bloqueio desligado e ligado, com e sem chave: "Será bloqueada" vira "Bloqueada" só com chave e bloqueio. Motivos 1, 3 e 4 certos. Em atraso dentro da tolerância não aparece como bloqueada.
- D5 no MySQL: grátis, R$ 4,99 e anual recusados com assinatura vigente e só com Checkout aberto; R$ 5,00 aceito; sem os dois, R$ 0 aceito.
- `Asaas/Status` (avisos, bloqueio e último aviso) e `Asaas/Avisos` (29 itens, sem códigos do Asaas); 403 para Assinante e Fotógrafo e 401 sem login nos endpoints do Admin.
- Upgrade do Gratuito que usou o teste: desligado sem aviso; ligado com o aviso antes de confirmar e "Entre de novo e assine em Minha assinatura."; a vitrine não traz `BloqueadoAtePagar`.
- Minha assinatura: histórico aberto se atualiza após o pagamento da fatura (uma consulta só); texto de devolução só com mês pago; WhatsApp `https://wa.me/5527996709710`; conta bloqueada pelo Admin recebe 401 ao assinar e não cria cliente.
- Política desligada: sem links no login e no cadastro; `/privacidade` = página não encontrada no `ng serve`; link do rodapé da landing com `hidden` (só pelo código).
- 1280 e 360 px nas telas de usuário tocadas, sem rolagem lateral; sem erros de console e sem 4xx/5xx inesperados.

**Falhou**
1. Menor (critério 9; vem dos planos 31 e 32) — Qualquer ação que chame o Asaas e olhar o log da API. Esperado: log sem código do Asaas. Aconteceu: o `HttpClient.AsaasClient` registra em `Information` o endereço inteiro, com `cus_...` e `sub_...`. O `appsettings.json` usa `Default: Information` e o `docker-compose.yml` não reduz essa categoria.
2. Menor — Admin cancela uma assinatura com mês pago e marca "Sem prazo"; a conta abre Minha assinatura. Esperado: só a informação de conta liberada. Aconteceu: "Assinatura cancelada. Você usa até 27/01/2027." junto de "Sua conta está liberada sem cobrança."
3. Menor — Conta bloqueada com Minha assinatura aberta; o Admin estende o teste; a pessoa volta à aba. Esperado (etapa 9): a tela recarrega. Aconteceu: continua "Seu acesso está bloqueado", sem nenhuma consulta (só atualiza com F5, navegação ou outro aviso de acesso da API).

**Observação (não é falha)**
- Se a duplicidade for resolvida removendo no painel a assinatura original (e não a outra), a conta fica "Cancelada" com pendência "Desconhecida" e ainda sendo cobrada; "Conferir agora" segue recusando até remover a que sobrou. O texto não diz qual manter.

**Não testado**
- Todas as telas do Admin (lista, filtro e selos, ficha, "Conferir agora" e "Cancelar assinatura" na ficha, "+30 dias", diálogo de um passo, campo de plano travado, Pagamentos, 1280 e 360 px). O login do Admin no navegador sem expor a senha exigiria entregá-la por um servidor local, e isso foi recusado pelo modo automático; não houve outra tentativa.
- D6 (novo e-mail com prazo novo): só por leitura do código, como pedido.
- Motivo 2 (em atraso além da tolerância): o Sandbox só vence a cobrança há 2 dias.
- Pagar o Checkout e trocar o plano em seguida: precisa de pagamento à mão na página do Asaas.
- Asaas fora do ar e remoção sem confirmação (respostas simuladas).
- Cobrança semanal com a primeira vencida: não verificado. O Sandbox gerou 5 cobranças já na criação (até 28 dias à frente), então hoje não dá para saber se continua gerando com atraso. A assinatura e o cliente avulsos foram removidos.
- Recebimento de e-mail: não se aplica (e-mail desligado).

### Correções depois do teste (sessão principal)
1. Log: os logs do `HttpClient` do Asaas foram desligados (`Setup.cs`, `RemoveAllLoggers`); as falhas seguem registradas pelo `AsaasClient`, sem códigos.
2. "Sem prazo": a API não envia mais `UsaAte` nessa conta, e "Você usa até" some.
3. Conta bloqueada: ao voltar para a aba, a tela relê o acesso (no máximo uma vez a cada 10 s) e se atualiza se ele mudou.

### Reteste das correções (27/12/2026)
- Resultado: Aprovado. As três falhas menores estão corrigidas.
- Ambiente: banco zeus confirmado; API e SPA subidos pelo testador e parados no fim; Asaas Sandbox; e-mail desligado; bloqueio só por variável local. Admin só pela API.
- Perfis usados: Admin (API), Assinante Individual (`teste.b37`, `h37`, `l37`, `n37`, `o37`).

**Passou**
- Log: conferir, assinar, cancelar, histórico, fatura, troca de cartão e estorno, sem nenhum `cus_`, `sub_`, `pay_`, `chk`, `api-sandbox.asaas.com` ou `aact_`. Com uma chave falsa só no processo local, as falhas continuam registradas (tipo `ChaveRecusada`, código 401), também sem códigos.
- "Sem prazo" cancelada com mês pago: só "Sua conta está liberada sem cobrança.". Cancelada com prazo: continua "Você usa até 27/01/2027." (1280 e 360 px).
- Conta bloqueada: estendido o teste pela API, a volta à aba mostra "Seu acesso foi liberado." sem F5. Em 30 trocas de aba em 30 s, só 3 leituras de `Auth/Modulos` (0, 10 e 20 s) e nada muda enquanto bloqueada.
- Bloqueada com assinatura em atraso (pagamento estornado): `Assinatura/Conferir` continua ao voltar à aba, sem excesso, e a liberação também aparece.

**Falhou**
- Nenhum

**Não testado**
- Telas do Admin (dependem do colaborador).

### Telas do Admin (28/12/2026, sessão principal)
- Resultado: aprovado. Banco zeus, Asaas Sandbox, 1280 e 360 px, sem rolagem lateral.
- Passou: filtros (totais, selos, busca), com o bloqueio desligado ("Serão bloqueadas ao ligar") e ligado ("Bloqueadas por pagamento"); "Conferir agora"; "+30 dias" (só muda o campo, nada é salvo); "Cancelar assinatura" pela ficha; cancelar e continuar num passo só em "Sem prazo", troca de plano (campo travado) e bloqueio (clique duplo = uma ação); Pagamentos.
- As quatro assinaturas canceladas constam como removidas no Sandbox. Duas foram criadas direto pela API do Sandbox.
- Não testado nas telas: "Em atraso" e "Com pendência" com contas na lista (vieram vazios) e falha no meio do passo único.
- Contas alteradas: `teste.clique32` (agora "Sem prazo"), `teste.p500x33` (agora no plano Fotógrafo), `teste.c37` e `teste.o37`.

### Pendências ao concluir
1. ~~Testar as telas do Admin~~: feito em 28/12/2026 (acima).
2. Pagamento à mão no Sandbox: pagar um Checkout e uma fatura vencida; pagar e trocar o plano logo em seguida.
3. Política de privacidade: aprovada e ativada em 28/12/2026 (IA: OpenAI). E-mail confirmado como ZeptoMail (registro `bounce-zem` no DNS do domínio) e hospedagem como Hostinger. IA confirmada como OpenAI pelo colaborador (chave `sk-`, sem `AGENDA_IA_PROVEDOR`).
4. Devolução em até 7 dias: confirmar com advogado ou contador.
5. Cobrança seguinte com a anterior vencida: o Sandbox não mostrou; perguntar ao suporte do Asaas.
6. Não testados na prática: D6 (novo e-mail com prazo novo), atraso além da tolerância, Asaas fora do ar nas ações do Admin e o 404 da política no Nginx.
7. Menores 3, 4, 5 e 8 da revisão do front-end.
8. Duas contas que não são de teste apareciam em "Serão bloqueadas ao ligar": são parceiros e ficam "Sem prazo" (decisão do colaborador, 28/12/2026). Feito no zeus; repetir em produção na virada.
