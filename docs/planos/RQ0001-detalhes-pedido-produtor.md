# RQ#0001 Detalhes do Pedido de Produtores

- **Branch:** `feat/rq0001-detalhes-pedido-produtor`
- **Status:** em andamento
- **Requisitos relacionados:** [REQ17](../../backlog/REQ17-consulta-paginada-de-vendas-do-produtor.md) (a lista de vendas de onde se abre o detalhe)

## Objetivo

O produtor abre um pedido da lista de vendas e vê os detalhes dele (itens, comprador, pagamento e situação), sem sair da tela de vendas.

## Escopo

- Consulta de detalhe de um pedido do produtor, por código do pedido, dentro do evento e da organização do produtor.
- Tela de detalhe no front, ligada à rota de vendas (`/vendas/{numeroDoPedido}/detalhes`), com o Design System de `web/`.
- Contrato da API no padrão REST da skill `rest-routes`: recurso no plural, identificador no caminho, sem verbo. Mapeamento proposto: `GET /api/v1/producers/{slug}/sales/orders/{orderCode}`.

## Fora do escopo

- Ações sobre o pedido (estorno, reenvio de ingresso, alteração).
- Novo funil ou painel de métricas: consulta de leitura não ganha funil (guardrail `consulta-sem-funil-no-grafana`).

## Ordem das entregas

1. Contrato v1 do detalhe (architect), com lacunas de contrato devolvidas pelo front.
2. Testes unitários, integrados e funcionais (test-engineer) em paralelo à implementação.
3. Implementação da consulta e da rota (dotnet-developer), do front (react-developer) e da documentação (docs-writer), em paralelo.
4. Gateway da rota de detalhe (gateway-developer), se o endpoint for exposto.
5. Validação no ambiente pelo usuário, depois do merge.

## Observação

Este resumo foi escrito a partir do pedido do supervisor. O texto completo do plano aprovado não está no repositório; se divergir, o plano aprovado prevalece.

<!-- ai-usage:start -->
### Uso de IA
_Custo estimado pelo preço de API por modelo, incluindo cache; não é a fatura._

| Sessão | Nome | Início | Fim | Duração |
|---|---|---|---|---|
| `66c7309e` | Detalhes do pedido - Página produtor | 2026-12-05 11:50 | em andamento | 0h 51m |
| `f56fc541` | Conversa paralela | 2026-12-05 12:15 | em andamento | 0h 0m |
| `d012b5e7` | Codegraph para otimização de tokens | 2026-12-05 12:28 | em andamento | 0h 0m |

| Modelo | Entrada | Saída | Total | Custo estimado (US$) |
|---|---:|---:|---:|---:|
| claude-haiku-5-5 | 836 | 454.240 | 455.076 | US$ 0,93 |

| Subagente | Modelo | Execuções | Arquivos alterados | Tokens | Custo estimado (US$) |
|---|---|---:|---:|---:|---:|
| architect | claude-haiku-5-5 | 1 | 0 | 11.428 | US$ 0,01 |
| gateway-developer | claude-haiku-5-5 | 1 | 2 | 24.000 | US$ 0,03 |
| docs-writer | claude-haiku-5-5 | 1 | 3 | 21.360 | US$ 0,03 |
| harness-optimizer | claude-haiku-5-5 | 1 | 0 | 52.256 | US$ 0,06 |
| react-developer | claude-haiku-5-5 | 1 | 8 | 55.228 | US$ 0,09 |
| test-engineer | claude-haiku-5-5 | 1 | 0 | 111.528 | US$ 0,25 |
| security-reviewer | claude-haiku-5-5 | 1 | 0 | 11.028 | US$ 0,01 |
| dotnet-developer | claude-haiku-5-5 | 1 | 21 | 90.953 | US$ 0,15 |
| pipeline-creator | claude-haiku-5-5 | 1 | 2 | 15.943 | US$ 0,02 |

| Área | Linhas alteradas |
|---|---|
| .claude | +115 / −7 em 8 arquivos |
| docs | +370 / −7 em 6 arquivos |
| outros | +103 / −3 em 4 arquivos |
| src | +862 / −0 em 21 arquivos |
| tsts | +1.317 / −1 em 9 arquivos |
| web | +679 / −7 em 11 arquivos |

**Totais:** 3 sessões, 0h 51m de duração, 455.076 tokens, US$ 0,93 estimados.
<!-- ai-usage:end -->
