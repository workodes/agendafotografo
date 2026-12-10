# Convite do fotógrafo por link único

- Data: 09/12/2026
- Origem: conversa com o colaborador (abordagem "um link só" aprovada em 09/12/2026; plano em `docs/planos/28 - Convite do fotógrafo por link único.md`)
- Tamanho: pequeno a médio (back-end mínimo e front-end; sem migration)

## Intenção e porquê
O coordenador precisa que o fotógrafo da equipe se cadastre sem ter de explicar como acessar, cadastrar ou escolher plano. Um link só, igual para toda a equipe, abre o cadastro direto no plano Gratuito. Um botão na tela Equipe copia o link ou abre o WhatsApp com a mensagem pronta.

## Objetivos
- Link estável `/sign-up/fotografo` que abre o cadastro no Gratuito, sem landing, sem escolha de plano e sem lápis de troca.
- Aviso forte de que o CPF/CNPJ tem de ser o mesmo que o coordenador gravou na Equipe (o vínculo é só por esse documento).
- Botão "Convidar fotógrafo" na Equipe (só Assinante), com janelinha: link visível, "Copiar link" e "Enviar pelo WhatsApp".

## Não objetivos / anti-objetivos
- Link por membro, tabela de convites, token, expiração, nome pré-preenchido ou rastreio de quem se cadastrou.
- O coordenador descobrir se um documento tem conta (a regra de privacidade dos planos 20 e 23 continua).
- Tela de perfil para o fotógrafo corrigir o documento; e-mail de convite; integração com WhatsApp além do `wa.me`; mudança na landing, na vitrine ou no `nginx.conf`.

## Restrições
- Estrutura espelhada no Fartec.Portal; endpoint de cadastro continua anônimo, com a política de rate limit `Cadastro`; nada de documento, e-mail, telefone ou senha em log.
- JSON com nomes C# exatos; sem migration.

## Abordagens
Link único (escolhido) x link por membro (descartado: exigiria tabela de convites e quebraria a regra de que o coordenador nunca descobre se o documento tem conta). Para a API: campo opcional `ConviteFotografo` nos endpoints de cadastro (escolhido), em vez de endpoint dedicado, de descobrir o Gratuito pela vitrine ou de fixar o Id no SPA.

## Decisões do colaborador
Um link só; janelinha com 2 ações; o coordenador ajusta o documento na Equipe se o fotógrafo digitar outro; endereço `/sign-up/fotografo`.

## Fica para o construtor
Detalhes de layout da caixa de aviso e do diálogo, nomes internos e textos finais (propostos no plano).
