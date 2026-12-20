# Personas e jornadas da Ntix

Este documento mostra quem usa a Ntix e o que cada pessoa consegue fazer do começo ao fim, em **jornadas**. Uma jornada é um caminho completo que gera valor para alguém, como comprar um ingresso ou fazer a entrada de um evento. Cada jornada tem o seu próprio documento, com o passo a passo, o que já funciona e o que ainda falta.

As jornadas estão ordenadas da mais crítica para a menos crítica para o negócio. Criticidade aqui quer dizer o quanto a jornada move dinheiro ou sustenta a operação: sem ela, a Ntix não vende nem entrega o que vendeu.

## Personas

| Persona | Quem é | Sub-personas | Status | Jornadas em que aparece |
|---|---|---|---|---|
| **Produtora** | Empresa que cria os eventos, vende os ingressos e recebe o dinheiro. | Usuários da produtora: quem entra no painel com o próprio e-mail e senha (hoje, o administrador). Equipe com perfis e convites ainda não existe. | Ativa | 1, 2, 3, 4, 5, 7, 8, 9, 10, 11, 12 |
| **Cliente** | Pessoa que compra ingressos no hub da Ntix ou na loja de uma produtora. | Nenhuma. É o comprador. | Ativa | 1, 2, 5, 6, 8, 11, 12 |
| **Plataforma** | A própria Ntix: a equipe que opera a plataforma e os processos automáticos que rodam sem ninguém clicar. | Equipe Ntix (aprova produtoras, mantém o catálogo de fornecedores de pagamento); processos automáticos (aviso de pagamento vindo do AbacatePay, catálogo de fornecedores). | Ativa | 1, 2, 3, 7, 10, 12 |
| **Afiliado** | Pessoa ou empresa que divulga os eventos e ganha comissão em cada venda feita pelo seu link. | Nenhuma. | **Desabilitada** | 12 |

Além das jornadas, a Plataforma tem dois requisitos transversais, que valem para todas elas:

- [REQ15 - Reputação do domínio e classificação como grayware](../../backlog/REQ15-reputacao-do-dominio-e-classificacao-como-grayware.md): faz o site da Ntix não ser bloqueado como suspeito por antivírus e filtros de navegação, o que afeta a compra de qualquer comprador.
- [REQ16 - Ambiente de demonstração](../../backlog/REQ16-ambiente-de-demonstracao.md): a demonstração com dados fictícios, em endereço próprio, usada pelo comercial e pelo produtor antes do cadastro.

### Status das personas

- **Ativa**: a persona já compõe jornadas da plataforma.
- **Desabilitada**: a persona ainda não tem jornada em operação. Hoje, só o Afiliado está desabilitado.

## Jornadas por criticidade

| # | Jornada | Personas | Status | Documento |
|---|---|---|---|---|
| 1 | Compra do ingresso pelo cliente | Cliente, Produtora, Plataforma | Implementada Parcialmente | [01-compra-do-ingresso.md](01-compra-do-ingresso.md) |
| 2 | Check-in do ingresso na entrada | Cliente, Produtora, Plataforma | Não implementada | [02-check-in-do-ingresso.md](02-check-in-do-ingresso.md) |
| 3 | Recebimento da produtora (integrações e rotas de pagamento) | Produtora, Plataforma | Implementada | [03-recebimento-da-produtora.md](03-recebimento-da-produtora.md) |
| 4 | Criação e publicação de eventos e lotes | Produtora | Implementada | [04-criacao-e-publicacao-de-eventos.md](04-criacao-e-publicacao-de-eventos.md) |
| 5 | Acompanhamento de vendas da produtora | Produtora, Cliente | Implementada Parcialmente | [05-acompanhamento-de-vendas.md](05-acompanhamento-de-vendas.md) |
| 6 | Pós-venda do cliente (meus pedidos e ingressos) | Cliente | Implementada | [06-pos-venda-do-cliente.md](06-pos-venda-do-cliente.md) |
| 7 | Cadastro e acesso da produtora | Produtora, Plataforma | Implementada Parcialmente | [07-cadastro-e-acesso-da-produtora.md](07-cadastro-e-acesso-da-produtora.md) |
| 8 | Loja whitelabel da produtora | Produtora, Cliente | Implementada Parcialmente | [08-loja-whitelabel.md](08-loja-whitelabel.md) |
| 9 | Equipe da produtora | Produtora | Não implementada | [09-equipe-da-produtora.md](09-equipe-da-produtora.md) |
| 10 | Financeiro da produtora (carteira, cobranças e plano de intermediação) | Produtora, Plataforma | Não implementada | [10-financeiro-da-produtora.md](10-financeiro-da-produtora.md) |
| 11 | Gestão de clientes da produtora | Produtora, Cliente | Não implementada | [11-gestao-de-clientes-da-produtora.md](11-gestao-de-clientes-da-produtora.md) |
| 12 | Venda por afiliado | Afiliado, Produtora, Cliente, Plataforma | Não implementada | [12-venda-por-afiliado.md](12-venda-por-afiliado.md) |

## Legenda dos status

| Status | O que significa |
|---|---|
| **Implementada** | A pessoa consegue fazer a jornada de ponta a ponta na plataforma real. Os pontos listados como faltantes são melhorias ou partes que ficaram para depois, sem quebrar o caminho principal. |
| **Implementada Parcialmente** | O caminho principal funciona, mas parte importante da jornada ainda não existe ou ainda é demonstração. A lista de pontos faltantes diz o quê. |
| **Não implementada** | Não há caminho real. A tela, se existir, é só demonstração. |

## Como manter este documento

- Todo requisito que cria ou altera um endpoint, ou que muda o status de uma jornada, atualiza a jornada afetada no mesmo PR.
- A tabela de jornadas e a de personas deste arquivo precisam refletir o status de cada jornada.
- O status é conferido contra o que a API e a plataforma real fazem, e não contra o texto do requisito.
- A lista de endpoints de cada jornada precisa cobrir todo endpoint exposto pela API. Endpoint que não aparece em nenhuma jornada é sinal de que falta documentar.
- Funcionalidades entregues ganham documento em [funcionalidades](../funcionalidades/README.md). Requisitos ainda não entregues são linkados em `backlog/`.
