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
| `d012b5e7` | Codegraph para otimização de tokens | 2026-11-28 12:57 | 2026-12-05 12:28 | 167h 32m |
| `66c7309e` | Detalhes do pedido - Página produtor | 2026-12-05 11:50 | 2026-12-05 13:06 | 1h 16m |
| `f56fc541` | Conversa paralela | 2026-12-05 11:50 | 2026-12-05 12:15 | 0h 25m |

| Modelo | Entrada | Saída | Total | Custo estimado (US$) |
|---|---:|---:|---:|---:|
| claude-opus-5-5 | 158 | 56.959 | 57.117 | US$ 4,58 |
| claude-haiku-5-5 | 1.508 | 857.149 | 858.657 | US$ 1,80 |

| Subagente | Modelo | Execuções | Arquivos alterados | Tokens | Custo estimado (US$) |
|---|---|---:|---:|---:|---:|
| Explore | claude-opus-5-5 | 1 | 0 | 4.256 | US$ 0,36 |
| web-fetch | claude-haiku-5-5 | 1 | 0 | 3.262 | < US$ 0,01 |
| architect | claude-haiku-5-5 | 1 | 0 | 11.428 | US$ 0,01 |
| gateway-developer | claude-haiku-5-5 | 1 | 2 | 24.000 | US$ 0,03 |
| docs-writer | claude-haiku-5-5 | 1 | 3 | 21.360 | US$ 0,03 |
| harness-optimizer | claude-haiku-5-5 | 1 | 0 | 52.256 | US$ 0,06 |
| react-developer | claude-haiku-5-5 | 1 | 8 | 58.019 | US$ 0,11 |
| test-engineer | claude-haiku-5-5 | 1 | 0 | 126.606 | US$ 0,36 |
| security-reviewer | claude-haiku-5-5 | 1 | 0 | 11.028 | US$ 0,01 |
| dotnet-developer | claude-haiku-5-5 | 1 | 24 | 112.479 | US$ 0,22 |
| pipeline-creator | claude-haiku-5-5 | 1 | 2 | 18.468 | US$ 0,03 |
| desconhecido | claude-haiku-5-5 | 8 | 31 | 297.252 | US$ 0,39 |

| Área | Linhas alteradas |
|---|---|
| .claude | +276 / −7 em 9 arquivos |
| docs | +374 / −7 em 6 arquivos |
| outros | +103 / −3 em 4 arquivos |
| src | +908 / −19 em 24 arquivos |
| tsts | +1.348 / −5 em 10 arquivos |
| web | +680 / −7 em 11 arquivos |

**Totais:** 3 sessões, 169h 13m de duração, 915.774 tokens, US$ 6,38 estimados.
<!-- ai-usage:end -->
