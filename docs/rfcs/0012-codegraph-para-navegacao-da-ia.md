# RFC 0012: CodeGraph para a navegação da IA no repositório

- **Status**: Aceita
- **Data**: 2026-11-28
- **Requisito**: pedido do usuário para reduzir o consumo de tokens da squad multiagente (sem REQ de negócio)

## Contexto

A squad (`orchestrator` e subagentes em `.claude/agents/`) descobre código por Grep, Glob e leitura de arquivos inteiros. O repositório tem cerca de 550 `.cs` e 140 `.ts/.tsx`. Cada trabalho gasta tokens varrendo áreas que não são afetadas, e cada subagente refaz essa varredura porque começa sem o contexto da conversa. Nada na solução mapeia quem chama quem ou o que é afetado ao mudar um símbolo.

## Decisão

- `@colbymchenry/codegraph` `1.6.2` (03/10/2026), instalado como CLI global por `npm install --global --ignore-scripts`. O pacote não tem script de instalação: ele traz o runtime de cada plataforma em `optionalDependencies` (`@colbymchenry/codegraph-win32-x64` na máquina do projeto). A 1.6.5 saiu no dia desta RFC e a 1.6.4 oito dias antes; a 1.6.2 foi escolhida por já ter quase dois meses de uso.
- Ferramenta só de desenvolvimento, para a IA. Não entra no build, no runtime, nos testes, na imagem de contêiner nem na esteira.
- Telemetria desligada (`codegraph telemetry off`, feito pelo `setup`).
- Onde é usada:
  - `.claude/skills/codegraph/scripts/codegraph.mjs`: `setup` (instala a versão fixada e indexa), `sync` (cria ou atualiza o índice) e `impact` (arquivos afetados agrupados por arquivo, prontos para o briefing).
  - `.claude/hooks/codegraph-sync.mjs`: hook `SessionStart`, que sincroniza o índice ao abrir a sessão.
  - `.mcp.json`: servidor `codegraph serve --mcp` com `CODEGRAPH_MCP_TOOLS=explore,node,impact,callers`. O servidor mantém o índice atualizado enquanto os arquivos mudam.
  - `.claude/settings.json`: liga o servidor (`enabledMcpjsonServers`), libera as ferramentas `mcp__codegraph__*`, que só leem, e registra o hook.
- Só o agente principal consulta o grafo. Ele entrega a cada subagente a lista de arquivos afetados no briefing (skill `codegraph`).

## Alternativas consideradas

| Alternativa | Por que não foi escolhida |
|---|---|
| Não adicionar dependência (manter Grep/Glob) | É o problema que motivou a RFC: varredura repetida por agente e por trabalho |
| Implementar o grafo internamente (Roslyn para C# e o compilador do TypeScript) | Duas extrações, resolução de referências, persistência e sincronização para manter; fora do produto |
| Instalador PowerShell do projeto (`irm .../install.ps1 \| iex`) | Executa um script remoto sem versão fixada; o npm fixa a versão e permite `--ignore-scripts` |
| `codegraph install` (configuração global em `~/.claude.json`) | Fica fora do repositório, não é versionado e escreve um bloco próprio no `CLAUDE.md`; a configuração do projeto em `.mcp.json` vale para quem clonar |
| Hook que injeta as instruções do grafo em todo subagente | Os subagentes da squad têm `tools` sem MCP; a injeção alcançaria agentes que não precisam dela, gastaria tokens em todos e induziria a evitar Grep onde o grafo não enxerga. Decisão do usuário: o orquestrador entrega a lista pronta |

## Justificativa

Licença MIT, sem custo, local (o código não sai da máquina) e com suporte completo a C# e TypeScript/TSX. No repositório, indexa 718 arquivos em cerca de 10 s (13 mil símbolos, 34 mil arestas). `impact CreateCustomerUseCase` devolve o caso de uso, o controller, a interface e os testes unitários em quatro linhas, em vez de uma busca por texto em todo o repositório.

## Consequências

- Cada máquina e cada worktree tem o próprio índice em `.codegraph/` (cerca de 40 MB, fora do Git pelo `.gitignore`). O primeiro `SessionStart` de um worktree leva cerca de 10 s.
- O repositório fica no OneDrive, que sincroniza o banco SQLite do índice. Se aparecer conflito ou corrupção, apague `.codegraph/` e rode o `sync`, que recria o índice.
- O servidor MCP sobe um daemon que observa os arquivos e segura o lock do banco enquanto sincroniza. O `sync` do hook trata o lock ocupado como sincronização em andamento, não como erro.
- O servidor acrescenta cerca de 7 mil caracteres de instruções e o esquema de quatro ferramentas ao contexto do agente principal.
- O grafo não vê injeção de dependência, SQL em string, bindings Reqnroll, rotas chamadas pelo `web/` nem yml. O Grep continua necessário para esses casos, e a skill diz isso.
- No WSL, o índice precisa de `CODEGRAPH_DIR=.codegraph-wsl` para não disputar o do Windows.
- Atualizar a versão exige mudar `VERSION` no script e esta RFC.

## Como reverter

Remover `.mcp.json`, o hook `SessionStart`, `enabledMcpjsonServers` e a permissão `mcp__codegraph__*` de `.claude/settings.json`, `.claude/hooks/codegraph-sync.mjs`, a skill `.claude/skills/codegraph/`, as menções no `CLAUDE.md`, no `orchestrator`, no `full-cycle` e no `standards.md`, e as entradas do `.gitignore`. Na máquina: `codegraph uninit` e `npm uninstall --global @colbymchenry/codegraph`.
