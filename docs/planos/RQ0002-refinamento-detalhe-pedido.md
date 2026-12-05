# RQ#0002 Refinamento do Detalhe do Pedido

Branch: `feat/rq0002-refinamento-detalhe-pedido`
Título do PR: `RQ#0002 Refinamento do Detalhe do Pedido`
Requisito relacionado: REQ17 (detalhe do pedido do produtor, RQ#0001).

## Resumo do plano aprovado

### Objetivo

Refinar a tela de detalhe do pedido (RQ#0001, REQ17) para seguir a experiência da tela de demonstração, com status amigável vindo da API, budgets no Design System, link para o evento, ícones de pagamento, textos mais claros e observações por balão no ícone "i".

### Escopo

- (a) A API devolve o status com rótulo em português e tom.
- (b) Budgets por status no Design System: "Pago" em verde, com negrito verde escuro; "Não disponível" em vermelho, ao lado do título.
- (c) Descrição do evento com link para o evento.
- (d) Métodos de pagamento com ícones (PIX, boleto, cartão).
- (e) Remover a observação de ofuscação do CPF.
- (f) "Taxa da Ntix" passa a ser "Taxa de intermediação".
- (g) Observações só no hover e no foco do ícone "i", em balão.
- (h) Textos mais claros e coloridos; a demonstração tem a mesma experiência da página real.

### Fora de escopo

- Subdomínio de intermediação e de afiliados: seguem "não disponível", com default zero.
- Paginação da listagem.

### Ordem das entregas

1. Contrato v1 (OpenAPI da WebApi), alinhado à tela de demonstração.
2. Backend: status com rótulo e tom, e os campos novos.
3. Front: Design System, página de detalhe e demonstração.
4. Testes: unitários, integrados, funcionais e do front.
5. Documentação: atualização do REQ17 em `docs/funcionalidades/` e de `backlog/`, conforme o `full-cycle`.

<!-- ai-usage:start -->
### Uso de IA
_Custo estimado pelo preço de API por modelo, incluindo cache; não é a fatura._

| Sessão | Nome | Início | Fim | Duração |
|---|---|---|---|---|
| `66c7309e` | Detalhes do pedido - Página produtor | 2026-12-05 11:50 | 2026-12-05 13:57 | 2h 6m |

| Modelo | Entrada | Saída | Total | Custo estimado (US$) |
|---|---:|---:|---:|---:|
| claude-haiku-5-5 | 1.472 | 781.489 | 782.961 | US$ 1,76 |

| Subagente | Modelo | Execuções | Arquivos alterados | Tokens | Custo estimado (US$) |
|---|---|---:|---:|---:|---:|
| architect | claude-haiku-5-5 | 2 | 0 | 25.001 | US$ 0,03 |
| gateway-developer | claude-haiku-5-5 | 1 | 2 | 24.000 | US$ 0,03 |
| docs-writer | claude-haiku-5-5 | 2 | 3 | 45.674 | US$ 0,06 |
| harness-optimizer | claude-haiku-5-5 | 3 | 7 | 106.115 | US$ 0,14 |
| react-developer | claude-haiku-5-5 | 2 | 8 | 108.245 | US$ 0,17 |
| test-engineer | claude-haiku-5-5 | 2 | 0 | 178.989 | US$ 0,44 |
| security-reviewer | claude-haiku-5-5 | 1 | 0 | 11.028 | US$ 0,01 |
| dotnet-developer | claude-haiku-5-5 | 2 | 24 | 148.072 | US$ 0,27 |
| pipeline-creator | claude-haiku-5-5 | 1 | 2 | 18.468 | US$ 0,03 |

| Área | Linhas alteradas |
|---|---|
| .claude | +0 / −0 em 1 arquivo |
| docs | +103 / −30 em 2 arquivos |
| src | +267 / −17 em 11 arquivos |
| tsts | +438 / −10 em 7 arquivos |
| web | +445 / −127 em 10 arquivos |

**Totais:** 1 sessão, 2h 6m de duração, 782.961 tokens, US$ 1,76 estimados.
<!-- ai-usage:end -->
