# Usuários de teste

> Senha: padrão Fartec. Não registre senhas neste arquivo.

Modelo de acesso: Assinante + área administrativa (multi-tenant)

## Admin
- admin@agendafotografo.com.br (criado pelo seed; neste banco a senha não é a do seed e fica fora do git, em `agendafotografo-wip/admin-teste.txt`, na pasta irmã do repositório)

## Assinante
- teste.a2@agendafotografo.test (assinante A, "Teste Automatizado A editado"; tem 7 tipos padrão, 1 tipo extra, 4 membros e 1 organizador)
- teste.b@agendafotografo.test (assinante B, "Teste Automatizado B 05/11"; usado para testar o isolamento entre assinantes; tem 7 tipos padrão e 1 tipo extra)
- teste.c@agendafotografo.test (assinante C, "Teste Layout 375 ...", ativo, com senha temporária ainda não trocada; serviu para testar layout, bloqueio e lockout; para usar, faça "Redefinir acesso")
- teste.assinante31@agendafotografo.test (plano "Coordenador", Organizador, com teste grátis; criada em 22/12/2026 pelo cadastro do site; senha padrão de teste; tem cliente no Asaas Sandbox desde o teste do plano 32)
- teste.clique32@agendafotografo.test (plano "Fotógrafo", Individual, com teste grátis; criada em 22/12/2026 pelo cadastro do site no teste do plano 32; tem cliente no Asaas Sandbox; senha padrão de teste)
- teste.abas32@agendafotografo.test (plano "Fotógrafo", Individual, com teste grátis; criada em 22/12/2026 pelo cadastro do site no teste do plano 32; tem cliente no Asaas Sandbox; senha padrão de teste)
- teste.semdoc32@agendafotografo.test (plano "Fotógrafo", Individual; criada em 25/12/2026 pelo Admin, sem CPF/CNPJ, no teste do plano 32; o documento foi informado depois pela própria conta e a senha temporária já foi trocada; o primeiro cliente dela foi excluído no painel do Asaas Sandbox em 25/12/2026 e refeito no mesmo dia pelo "Continuar"; tem cliente no Asaas Sandbox; senha padrão de teste)
- teste.volta33@agendafotografo.test (plano "Fotógrafo", Individual, com teste grátis; criada em 25/12/2026 pelo cadastro do site no teste do plano 33; tem cliente e assinatura no Asaas Sandbox; senha padrão de teste)
- teste.hoje34@agendafotografo.test (plano "Coordenador", Organizador; criada em 27/12/2026 pelo cadastro do site no teste do plano 34; teste encerrado pelo Admin em 20/12/2026; assinatura paga pelo Checkout e depois removida no Sandbox: Cancelada, pago até 27/01/2027; senha padrão de teste)
- teste.futura34@agendafotografo.test (plano "Fotógrafo", Individual, com teste grátis; criada em 27/12/2026 no teste do plano 34; atraso, pagamento e estorno no Sandbox, depois removida: Cancelada sem mês pago; senha padrão de teste)
- teste.multi34@agendafotografo.test (plano "Fotógrafo", Individual, com teste grátis; criada em 27/12/2026 no teste do plano 34; assinatura semanal criada pela API do Sandbox para ter várias cobranças, depois removida: Cancelada; senha padrão de teste)

Situação no Asaas Sandbox depois do teste do plano 33 (25/12/2026): `teste.clique32` e `teste.volta33` têm assinatura criada; `teste.assinante31` teve Checkout aberto e não pago (teste de vencimento); `teste.abas32` não tem assinatura; `teste.semdoc32` está "Sem prazo" (não assina). A senha do Admin neste banco não é a do seed: ela fica fora do git, em `agendafotografo-wip/admin-teste.txt` (pasta irmã do repositório, linhas `login=` e `senha=`).

Contas criadas pelo Admin em 25/12/2026 para a segunda rodada do teste do plano 33 (plano Individual de teste, senha temporária já trocada pela senha padrão de teste; os planos "Teste 33" foram inativados no fim, fora da landing):
- teste.anual33@agendafotografo.test ("Teste 33 anual"; sem assinatura)
- teste.p499x33@agendafotografo.test (movida para "Fotógrafo" em 27/12/2026; assinatura de teste criada e removida no Sandbox)
- teste.p500x33@agendafotografo.test ("Teste 33 R$ 5,00"; fim do teste em 20/01/2027; assinatura paga pelo colaborador em 27/12/2026)
- teste.preco33@agendafotografo.test (assinatura criada no Sandbox com o plano "Teste 33 preco"; a conta foi movida depois para "Teste 33 R$ 4,99")
- teste.vencido33@agendafotografo.test ("Teste 33 R$ 5,00"; teste encerrado em 20/12/2026; Checkout não pago)
- teste.semfone33@agendafotografo.test (sem telefone; movida para "Fotógrafo" em 27/12/2026, com o teste encerrado em 20/12/2026: primeira cobrança no dia)

As senhas de A e B (redefinidas em 05/11/2026) ficam fora do projeto, em
`C:\GitHub\EKANDMH\agendafotografo-wip\senhas-teste.txt` (pasta irmã do repositório, fora do git)
(um e-mail por linha, seguido da senha). Se perder o arquivo, use "Redefinir acesso" na tela de Assinantes.

## Fotografo
- teste.fotografo31@agendafotografo.test (plano Gratuito, criada em 22/12/2026 por `/sign-up/fotografo`; senha padrão de teste)
