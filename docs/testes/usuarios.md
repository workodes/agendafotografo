# Usuários de teste

> Senha: padrão Fartec. Não registre senhas neste arquivo.

Modelo de acesso: Assinante + área administrativa (multi-tenant)

## Admin
- admin@agendafotografo.com.br (criado pelo seed; senha padrão em `Seed.SenhaPadraoAdmin`, no `Seed.cs`)

## Assinante
- teste.a2@agendafotografo.test (assinante A, "Teste Automatizado A editado"; tem 7 tipos padrão, 1 tipo extra, 4 membros e 1 organizador)
- teste.b@agendafotografo.test (assinante B, "Teste Automatizado B 05/11"; usado para testar o isolamento entre assinantes; tem 7 tipos padrão e 1 tipo extra)
- teste.c@agendafotografo.test (assinante C, "Teste Layout 375 ...", ativo, com senha temporária ainda não trocada; serviu para testar layout, bloqueio e lockout; para usar, faça "Redefinir acesso")
- teste.assinante31@agendafotografo.test (plano "Coordenador", Organizador, com teste grátis; criada em 22/12/2026 pelo cadastro do site; senha padrão de teste; tem cliente no Asaas Sandbox desde o teste do plano 32)
- teste.clique32@agendafotografo.test (plano "Fotógrafo", Individual, com teste grátis; criada em 22/12/2026 pelo cadastro do site no teste do plano 32; tem cliente no Asaas Sandbox; senha padrão de teste)
- teste.abas32@agendafotografo.test (plano "Fotógrafo", Individual, com teste grátis; criada em 22/12/2026 pelo cadastro do site no teste do plano 32; tem cliente no Asaas Sandbox; senha padrão de teste)
- teste.semdoc32@agendafotografo.test (plano "Fotógrafo", Individual; criada em 25/12/2026 pelo Admin, sem CPF/CNPJ, no teste do plano 32; o documento foi informado depois pela própria conta e a senha temporária já foi trocada; o primeiro cliente dela foi excluído no painel do Asaas Sandbox em 25/12/2026 e refeito no mesmo dia pelo "Continuar"; tem cliente no Asaas Sandbox; senha padrão de teste)

As senhas de A e B (redefinidas em 05/11/2026) ficam fora do projeto, em
`C:\GitHub\EKANDMH\agendafotografo-wip\senhas-teste.txt` (pasta irmã do repositório, fora do git)
(um e-mail por linha, seguido da senha). Se perder o arquivo, use "Redefinir acesso" na tela de Assinantes.

## Fotografo
- teste.fotografo31@agendafotografo.test (plano Gratuito, criada em 22/12/2026 por `/sign-up/fotografo`; senha padrão de teste)
