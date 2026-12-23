# 32 - Asaas etapa 2 Clientes

- Data: 22/12/2026
- Commit de partida: definir ao iniciar a construção
- Status: Planejado (aguardando aprovação do colaborador)
- **Pré-condição da construção**: plano 31 e desenho do Asaas commitados, com a árvore do git limpa.

## 1. Plano (engenheiro)

### Objetivo
Cada conta com plano pago passa a ter um único cadastro de cliente no Asaas, criado só quando a pessoa pede para continuar com a
assinatura. Se faltar CPF/CNPJ, a tela pede antes. Quando o Admin altera a ficha, o Asaas é atualizado. Nada é cobrado nesta etapa.

### Referência no projeto
- Desenho: `docs/superpowers/specs/2026-12-22-pagamento-asaas-design.md`, "Etapa 2: Clientes".
- Asaas: `AgendaFotografo.CrossCutting/Services/Asaas/AsaasClient.cs` (`EnviarAsync`), `AsaasException.cs`, `AsaasSettings.cs`.
- Entidade e map: `AgendaFotografo.Domain/Entities/Assinante.cs`, `AgendaFotografo.Infra.Data/Mapping/AssinanteMap.cs`.
- Regras da conta: `Services/Assinantes/AssinanteCadastro.cs` (`SomenteDigitosOuNulo`, `GarantirCpfCnpjUnicoAsync`) e
  `CpfCnpjPolicy.CpfOuCnpjValido`.
- Controller do assinante: `UpgradePlanoController.cs` (`no-store`, plano lido do banco) e `AssinanteEscopo` (tenant).
- SPA: `modules/admin/pagamentos/` (carregando e erro), `modules/admin/assinantes/assinante-details/` (máscara e validação do
  CPF/CNPJ), `utils/mensagem-erro.ts`, `utils/moeda.ts`.
- Documentação do Asaas: [Criando um cliente](https://docs.asaas.com/docs/criando-um-cliente.md),
  [Criar](https://docs.asaas.com/reference/criar-novo-cliente.md),
  [Atualizar](https://docs.asaas.com/reference/atualizar-cliente-existente.md),
  [Listar](https://docs.asaas.com/reference/listar-clientes.md).

### Passo 0: mapeamento
Não se aplica (os `CLAUDE.md` existem).

### Decisões deste plano
| Assunto | Decisão |
|---|---|
| Quem pode | Só role `Assinante`, com plano de `PLA_VALOR > 0`. Conta Gratuito e plano de valor 0 nunca viram cliente no Asaas |
| Quando cria | Só no clique em "Continuar". Nunca no cadastro, no upgrade ou na troca de plano |
| CPF/CNPJ | A conta só preenche se estiver **vazio**. Trocar um documento existente continua só com o Admin |
| Sandbox e produção | O ambiente é gravado junto do código. Código de outro ambiente é tratado como inexistente |
| Clique duplo | Uma trava por conta, em memória (há uma só instância da API) |
| Atualização | Direto no salvar do Admin, depois do commit. Sem fila nem serviço em segundo plano |

**Por que não deixar a própria conta trocar o documento:** `ASS_CPF_CNPJ` também decide quais eventos de outras equipes a conta vê.
- Ao preencher, a conta passa a ver na hora os eventos e as vagas dos coordenadores que têm esse documento na equipe. A tela avisa.
- Se pudesse trocar, bastaria testar documentos para ver a agenda de várias pessoas, e a conta perderia os próprios vínculos.
- Continua o risco já aceito no plano 23: o documento não é provado. Aqui ele só pode ser informado uma vez.
- O site já exige CPF/CNPJ. A falta deve aparecer só em contas criadas pelo Admin ou anteriores a essa regra.

### Back-end
Cada etapa termina com `dotnet build` sem erros.

**Etapa 1: colunas e migration**
- `Assinante`, as duas anuláveis e gravadas só pelo servidor:
  - `ASS_ASAAS_CLIENTE`, texto até 50: código `cus_...`.
  - `ASS_ASAAS_AMBIENTE`, inteiro: 1 Sandbox, 2 Produção. Na entidade é `int?`, porque o Domain não referencia o CrossCutting.
- Índice **único** em (`ASS_ASAAS_AMBIENTE`, `ASS_ASAAS_CLIENTE`). O MySQL aceita vários nulos.
- Migration `AsaasCliente`: só as duas colunas e o índice. É criada, nunca aplicada à mão: a API aplica ao iniciar.
- As colunas não entram em nenhuma resposta da API.

**Etapa 2: chamadas de cliente no `AsaasClient`**
- Três operações, todas por `EnviarAsync`:
  - buscar por `externalReference`;
  - criar (`POST customers`);
  - atualizar (`PUT customers/{id}`).
- Campos enviados: `name`, `cpfCnpj`, `email`, `mobilePhone`, `externalReference` (Id do assinante) e `notificationDisabled: true`.
- `mobilePhone` só vai com 11 dígitos. O sistema aceita telefone fixo (10 dígitos), que o Asaas pode recusar como celular.
- 15 s por chamada, sem repetição automática, com `ResponseContentRead`, para o limite valer também na leitura do corpo
  (achado 2 da revisão do plano 31).
- Ler a `description` do erro 400 (achado 1 da mesma revisão).
- Novo `AsaasTipoErro.NaoEncontrado` para 404. Resposta 2xx sem `id` ou ilegível conta como `SemResposta`.
- A busca usa **só** `externalReference`: CPF/CNPJ e e-mail nunca vão no endereço, que pode aparecer em log.

**Etapa 3: serviço `AsaasClientes`** (`WebApi/Services/Asaas/`) e trava por conta (singleton)

*Garantir o cliente*, tudo dentro da trava da conta:
1. Reler a conta e o plano no banco.
2. Se faltar documento, validar o informado, conferir se é único e gravar, numa transação curta encerrada **antes** de chamar o Asaas.
3. Se há código do ambiente atual, atualizar o cliente e terminar.
   - 404 ou cliente excluído: seguir como se não houvesse código.
   - Outra falha: manter o código, registrar no log e terminar com sucesso. A próxima vez atualiza de novo.
4. Sem código: buscar por `externalReference`. Só aceitar item com referência **idêntica** ao Id e `deleted` falso. Havendo mais de
   um, usar o primeiro e registrar a quantidade. Atualizar os dados do cliente encontrado.
5. Não achou: criar **uma vez**. Se o resultado for incerto (tempo esgotado, rede, 5xx, corpo ilegível), buscar mais uma vez. Se ainda
   não achar, responder "tente de novo": o próximo clique começa pela busca.
6. Gravar código e ambiente. Se a gravação falhar, o próximo clique recupera o cliente pela busca.

*Regras do serviço*
- Nenhuma transação do banco fica aberta durante a chamada ao Asaas.
- Depois que a criação começa, fechar a aba não a interrompe: usar um cancelamento próprio, e não o da requisição.
- Quem espera a trava por mais de 10 s recebe mensagem para tentar de novo.
- Log só com `AssinanteId`, operação, tipo do erro e código HTTP. Nunca nome, documento, e-mail, telefone ou corpo.
- **Atenção**: tratar `AsaasException` antes de `ErrorHelper.Seguro`. Ele grava a exceção no log, e a `description` do Asaas iria junto.

*Atualizar o cliente (ficha do Admin)*
- `AssinanteController.Atualizar` chama o serviço **depois** do commit, na mesma trava e relendo a conta.
- Só age com pagamento ligado e código do ambiente atual. Nunca cria cliente.
- Atualiza em **todo** salvar, mesmo sem mudança. Essa é a repetição: se falhou, basta salvar de novo. O "Continuar" também atualiza.
- Falha não muda o 200 da ficha. A resposta traz `AvisoAsaas`: "Ficha salva, mas o Asaas não foi atualizado. Salve de novo em alguns
  minutos."
- Se o Admin apagar o documento, a ficha é salva e o Asaas mantém o anterior. O próximo "Continuar" pede o documento.
- `Auth/CorrigirEmail` não chama o Asaas: só vale para conta sem e-mail confirmado, que não consegue entrar com o e-mail ligado. Se
  houver exceção (conta que entrou com o e-mail desligado), o próximo "Continuar" corrige.

**Etapa 4: `AssinaturaController`**
- `[Authorize(Roles = Assinante)]`, `no-store`, tenant por `AssinanteEscopo`, sem `[ModuloPlano]`. A etapa 3 do desenho usa o mesmo
  controller.
- `GET api/Assinatura/Situacao`: só lê o banco, não chama o Asaas.
- `POST api/Assinatura/PrepararCliente`: chama "garantir o cliente".
- Nunca repassar o 401 ou 403 do Asaas: o SPA derrubaria a sessão ou recarregaria os módulos. Toda falha é 400 em texto.

### Front-end
**Etapa 5: tela "Minha assinatura" e aviso na ficha** (termina com `npm run build` sem erros)
- Rota `/assinante/assinatura` em `rotasAssinante`, **sem item de menu nesta etapa**. O menu e o botão "Assinar" entram no plano 33.
- Mostra plano, valor por mês e botão "Continuar". Se faltar documento, mostra antes o campo CPF/CNPJ, com máscara, e o texto:
  "Este documento também liga sua conta às equipes: você verá os eventos em que um coordenador escalou este CPF ou CNPJ. Depois de
  salvo, só o suporte pode alterar."
- Botão desativado durante o envio. Em caso de erro, mostrar a mensagem e consultar a situação de novo, porque o documento pode já
  ter sido gravado.
- Sucesso: "Cadastro de pagamento pronto. A assinatura ainda não está disponível."
- Pagamento indisponível: mostrar só a mensagem da API, sem botão.
- Ficha do assinante (Admin): se vier `AvisoAsaas`, mostrar esse texto no lugar de "Assinante salvo com sucesso."
- Arquivos: `modules/assinante/assinatura/`, `services/assinatura.service.ts`, DTOs, `AvisoAsaas` na entidade `Assinante` e
  `Assinatura.*` em `environment.ts` e `environment.prod.ts`.

### App (Flutter)
Não se aplica.

### Contrato back ↔ front

`GET api/Assinatura/Situacao` (200):

| Propriedade | Tipo | Conteúdo |
|---|---|---|
| `Disponivel` | bool | falso se o pagamento estiver desligado ou com configuração inválida, ou se o plano tiver valor 0 |
| `Mensagem` | texto ou nulo | motivo, quando não disponível |
| `PlanoNome` | texto ou nulo | nome do plano |
| `PlanoValor` | decimal | valor do plano |
| `PrecisaDocumento` | bool | conta sem CPF/CNPJ |

`POST api/Assinatura/PrepararCliente`
- Entrada: `{ ASS_CPF_CNPJ }`, texto ou nulo, usado só se a conta não tiver documento.
- Saída: 200 `{ Mensagem }`. O código `cus_...` não sai na resposta.

`PUT api/Assinante/Atualizar`: ganha `AvisoAsaas` (texto ou nulo, somente saída).

| Situação | Mensagem (400; as duas primeiras também em `Situacao.Mensagem`) |
|---|---|
| Pagamento desligado ou configuração inválida | "O pagamento não está disponível no momento." |
| Plano de valor 0 | "Seu plano não tem cobrança." |
| Falta documento | "Informe o CPF ou CNPJ para continuar." |
| Documento inválido | "CPF/CNPJ inválido" |
| Documento de outra conta | "Já existe um assinante com este CPF/CNPJ." |
| Documento diferente do já gravado | "Sua conta já tem CPF/CNPJ. Para corrigir, fale com o suporte." |
| Asaas recusou os dados (400) | a `description` do Asaas |
| Espera da trava esgotada | "Seu cadastro já está sendo preparado. Tente de novo em instantes." |
| Qualquer outra falha | "Não foi possível preparar o pagamento agora. Tente de novo em alguns minutos." |

### Virada para produção (etapa 7)
- Ao trocar chave e endereço, um código do Sandbox deixa de valer sozinho, porque o ambiente gravado é outro. O próximo "Continuar"
  busca ou cria o cliente em produção e substitui código e ambiente. Não precisa de SQL nem de limpeza manual.
- Os planos 33 a 37 devem obter o código sempre por esse serviço, nunca direto da coluna.
- **Chave do Sandbox no servidor, ajuste ao plano 31**: ela serve só para conferir se o `$` chega inteiro ao container. Feita a
  conferência, deixar `AGENDA_ASAAS_APIKEY` **vazia antes do deploy deste plano** e até a etapa 7. Com a chave preenchida, o "Continuar"
  de um cliente real mandaria os dados dele para o ambiente de testes.

### Critérios de pronto
1. Clique duplo, ou duas abas ao mesmo tempo, resulta em um só cliente no Asaas e um só código no banco.
2. Antes de criar, a API busca por `externalReference` e só aceita referência idêntica e cliente não excluído.
3. Criação com resultado incerto não é repetida sem nova busca.
4. Nenhuma transação do banco fica aberta durante chamada ao Asaas.
5. Conta sem documento só continua depois de informar um válido e único. Documento existente não é trocado por esse caminho.
6. Conta Gratuito e Admin recebem 403. Plano de valor 0 recebe 400 sem chamar o Asaas.
7. Cadastro, upgrade e troca de plano não chamam o Asaas.
8. Salvar a ficha com o Asaas fora do ar responde 200, grava os dados e traz `AvisoAsaas`.
9. Conta sem código, ou com código de outro ambiente, não gera chamada ao salvar a ficha.
10. Com pagamento desligado, a ficha funciona como hoje e a tela mostra só a mensagem.
11. Falha do Asaas nunca vira 401 ou 403 na nossa API.
12. Logs e endereços chamados não têm nome, documento, e-mail, telefone nem corpo de resposta.
13. A migration tem só duas colunas anuláveis e um índice único.
14. `dotnet build` e `npm run build` sem erros.

### Roteiro de teste no Sandbox
Preparação:
- Iniciar a API aplica a migration no banco: o colaborador decide quando.
- A chave precisa de `CUSTOMER:READ` e `CUSTOMER:WRITE`.
- Usar só nome, e-mail, telefone e CPF/CNPJ **fictícios**, com dígitos verificadores válidos.
- Criar pela tela um plano de teste com valor maior que 0, fora da landing, e atribuí-lo a uma conta de teste. Não mudar o preço dos
  planos existentes.

| Teste | Resultado esperado |
|---|---|
| Conta criada pelo Admin sem documento, "Continuar" | Pede CPF/CNPJ e depois cria o cliente |
| Painel do Asaas | Dados certos, referência igual ao Id da conta, avisos desligados |
| Duas abas, "Continuar" quase junto | Um cliente só |
| "Continuar" de novo | Continua um só |
| CPF inválido ou de outra conta | Mensagem na tela, nada criado |
| Admin muda nome, e-mail, telefone e documento | O painel do Asaas reflete a mudança |
| API reiniciada com chave inventada `$aact_hmlg_...`, salvar a ficha | Ficha salva com aviso, Admin continua logado |
| Chave correta de volta, salvar de novo | Asaas atualizado, sem aviso |
| Plano de valor 0 e pagamento desligado | Mensagem própria, sem chamada ao Asaas |
| Cliente excluído no painel, "Continuar" | Novo cliente, código substituído |
| Tela em 360 px | Sem corte nem rolagem lateral |

Tempo esgotado na criação e código de outro ambiente: testar com respostas simuladas, fora do repositório. Não usar a chave de produção.

**Conferir no Sandbox e registrar na seção 4:**
1. O que o Asaas responde ao atualizar um cliente excluído (404 ou `deleted`).
2. Se o cliente recém-criado já aparece na busca por `externalReference`.
3. Se `mobilePhone` vazio na atualização apaga o número. Se não apagar, o número antigo fica no Asaas, sem efeito prático, porque os
   avisos estão desligados.
4. O texto da `description` quando o documento é recusado.

### Fora do escopo
- Próximos planos: 33 Assinatura (botão "Assinar", Checkout e menu), 34 Webhooks, 35 Bloqueio (inclui o marcador "já usou o teste"),
  36 Minha assinatura completa, 37 Admin e produção.
- Excluir ou unificar clientes no Asaas e mostrar o código do cliente em tela.
- Tela de perfil para a conta editar os próprios dados e confirmação de que o documento é da pessoa.
- Rotina automática de sincronização.

### Documentação a atualizar
- `CLAUDE.md` da raiz: módulo 32, resumo do Asaas e permissão da conta para preencher o próprio documento quando vazio.
- `AgendaFotografo.WebApi/CLAUDE.md`: `AssinaturaController`, `AsaasClientes`, trava, regra do log e `AvisoAsaas`.
- `AgendaFotografo.Infra.Data/CLAUDE.md`: colunas, índice e migration `AsaasCliente`.
- `AgendaFotografo.WebSPA/CLAUDE.md`: rota e tela "Minha assinatura".
- `docs/deploy.md`: permissões da chave e chave vazia no servidor até a etapa 7.
- `docs/testes/usuarios.md`: conta e plano de teste usados, sem senha.

## 2. Execução (pedreiros)

## 3. Revisão (revisor)

## 4. Testes (testador)
