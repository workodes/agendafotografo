# Tipo de plano (Individual/Organizador) e upgrade do Gratuito

- Data: 04/12/2026
- Origem: conversa com o colaborador (aprovado em 04/12/2026)
- Tamanho: projeto médio (back-end, front-end e uma migration)

## Intenção e porquê
O plano Gratuito não é um produto à venda: serve para o organizador mandar o evento a um fotógrafo da equipe, que acessa sem pagar e facilita a vida do organizador. Mesmo assim, a conta Gratuito pode virar uma porta para o plano de fotógrafo: módulos que o Admin marcar no Gratuito aparecem no menu com cadeado e, ao clicar, um modal persuasivo oferece o plano Individual, com troca na hora.

## Objetivos
- Plano ganha um **tipo**: Individual ou Organizador.
- Módulos marcados no plano Gratuito passam a significar "aparece no menu com cadeado" (não libera o uso).
- Modal de oferta na conta Gratuito, só com planos Individuais.
- Troca na hora do próprio plano (Gratuito para Individual pago), com teste grátis de 15 dias (plano com valor > 0) e novo login.

## Não objetivos / anti-objetivos
- Cobrança, gateway, checkout e bloqueio por vencimento (continuam por último).
- Voltar ao Gratuito sozinho (só o Admin, como hoje).
- Planos de tipo Organizador no modal.
- Liberar o uso de qualquer módulo no Gratuito: a API continua respondendo 403 (role `Fotografo`).
- Não quebrar o vínculo por documento: a conta que vira Assinante continua vendo os eventos escalados (plano 23).

## Restrições
- Estrutura espelhada no Fartec.Portal; migration só pelo EF (sem SQL manual); multi-tenant sempre pelo banco (`AssinanteEscopo`); a invariante `ASS_TIPO = 2` se e somente se `ASS_PLANO_ID = GratuitoId` continua valendo.
- Enums numéricos são contrato com o front; JSON com nomes C# exatos.
- Módulo novo nasce desligado em todos os planos; nada muda em `ModuloPlanoFilter` para o Gratuito.

## Abordagens
Há um caminho sensato, proposto e aceito pelo colaborador. Descartado: manter o Financeiro fixo no código para o Gratuito (não acompanha módulos novos) e só registrar o interesse no modal (o colaborador escolheu a troca na hora).

## Decisões do colaborador
- Tipo do plano: Individual (1) e Organizador (2). Gratuito e "Fotógrafo pago" são Individuais; "Organizador completo" é Organizador. Tipo travado em Individual no Gratuito.
- Módulos do Gratuito: o Admin marca na ficha do plano, e o resultado é só vitrine (cadeado + modal).
- Troca na hora: endpoint próprio da conta Gratuito; vira Assinante, ganha teste conforme `TesteGratis.PlanoTemTeste`, sessão cai e a pessoa entra de novo.
- Risco aceito: sem cobrança, o plano pago sai grátis por 15 dias, como no cadastro de hoje.
- O Admin precisa ligar o Financeiro no "Fotógrafo pago" pela tela (não é código).

## Calls minhas (a conferir)
- O modal lista planos ativos, Individuais, fora o Gratuito e marcados "Mostrar na landing" (a mesma regra da vitrine, uma chave só).
- Planos existentes sem tipo: o seed põe "Fotógrafo pago" e o Gratuito como Individual pelo Id; os demais ficam Organizador.

## Fica para o construtor
Nomes de campo e endpoint, texto do modal, desenho do cadeado no menu, valor padrão da coluna na migration, mensagens de validação e como o SPA reentra no login após a troca.
