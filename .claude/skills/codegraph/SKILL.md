---
name: codegraph
description: Grafo de código do ntix-backend (CodeGraph) para mapear arquivos e símbolos afetados sem varrer o repositório. Use no início de todo trabalho que toque código, antes de explorar com Grep/Glob e antes de delegar a qualquer subagente, para montar a lista de arquivos afetados do briefing. Também para instalar, atualizar ou recuperar o índice.
---

# Codegraph: impacto antes de varredura

O CodeGraph mantém em `.codegraph/` (local, fora do Git) um grafo SQLite dos símbolos, chamadas e referências de `src/`, `tsts/` e `web/` (RFC 0012). O hook `codegraph-sync` (`.claude/hooks/codegraph-sync.mjs`) cria ou atualiza o índice ao abrir e ao fechar a sessão, e o servidor MCP (`.mcp.json`) o mantém atualizado enquanto os arquivos mudam.

## Quem consulta

Só o agente principal (`orchestrator`). Os subagentes da squad têm `tools` sem MCP e não recebem as instruções do servidor: eles recebem do orquestrador a lista de arquivos afetados, já pronta, no briefing.

## Protocolo do orquestrador

1. **Mapeie o impacto antes de explorar.** Para cada símbolo ou arquivo de partida do trabalho (o caso de uso parecido, o controller, a entidade):
   ```bash
   node .claude/skills/codegraph/scripts/codegraph.mjs impact <Símbolo> [--file <trecho do caminho>] [--depth 2]
   ```
   A saída é a seção `## Arquivos afetados`, agrupada por arquivo e na ordem das camadas. A profundidade 1 é o padrão: a 2 atravessa interfaces genéricas como `IUseCase` e traz quase todos os controllers. Use 2 só quando precisar dos testes integrados e funcionais do símbolo.
   Para entender uma área, use as ferramentas MCP: `codegraph_explore` (área ou pergunta), `codegraph_node` (um símbolo ou arquivo com quem chama e quem é chamado), `codegraph_impact` e `codegraph_callers`.
2. **Entregue a lista no briefing.** Cole a seção `## Arquivos afetados` no prompt de cada subagente, recortada para a parte dele (produção para o `dotnet-developer`, testes para o `test-engineer`, tudo para o `architect`), com a instrução: comece por esses arquivos e leia só os trechos dos símbolos citados.
3. **Divida por arquivos.** Subagentes em paralelo recebem grupos de arquivos sem sobreposição.
4. **Grep continua valendo.** O grafo não vê injeção de dependência (`ServiceCollectionExtensions.cs`), SQL em string e scripts de `data/`, bindings Reqnroll dos `.feature`, rotas chamadas pelo `web/` nem yml da esteira e do gateway. Para esses, o subagente complementa com Grep, e o briefing diz isso.

## Instalação e recuperação

| Situação | Comando |
|---|---|
| Máquina nova, versão diferente da fixada | `node .claude/skills/codegraph/scripts/codegraph.mjs setup` |
| Índice ausente ou desatualizado | `node .claude/skills/codegraph/scripts/codegraph.mjs sync` |
| Ver o grafo no navegador (mapa, símbolos, fluxo) | `node .claude/skills/codegraph/scripts/codegraph.mjs ui` (Ctrl+C para parar) |
| Estado do índice | `codegraph status` |
| Lock velho (processo morto) | `codegraph unlock` e `sync` |

- A versão fica fixada em `VERSION` no script e na RFC 0012; atualizar exige atualizar os dois.
- Lock ocupado no `sync` é o daemon do servidor MCP atualizando o índice: não é erro.
- Cada worktree tem o próprio `.codegraph/`, criado no primeiro `SessionStart` (cerca de 10 s).
- No WSL, use `CODEGRAPH_DIR=.codegraph-wsl` para não disputar o índice do Windows.
