# RFC 0013: ai-memory como memória de curto e longo prazo da IA

- **Status**: Aceita
- **Data**: 2026-11-28
- **Requisito**: pedido do usuário para que a IA tenha uma base de conhecimento em grafo como memória de curto e longo prazo, e para que regras, conhecimentos e desvios novos passem a ser registrados nela (sem REQ de negócio)

## Contexto

O que a IA aprende no ntix-backend fica hoje em três lugares que não conversam entre si:

- `full-cycle/references/standards.md` e `self-improvement/references/guardrails.md`, arquivos Markdown lidos por inteiro no início do trabalho, que crescem sem busca nem relação entre os fatos;
- a memória nativa do Claude Code (`~/.claude/projects/<projeto>/memory/`), que só o Claude Code vê;
- o histórico das sessões, que se perde: cada sessão nova começa sem saber onde a anterior parou.

Não há busca por relevância, ligação entre fatos (uma regra que corrige outra, um desvio que causou uma regra), decaimento do que ficou velho nem continuidade entre sessões. E os subagentes da squad, que não têm MCP, só veem o que o orquestrador lembra de colar no briefing.

## Decisão

- **ai-memory** (`akitaonrails/ai-memory`) **3.6.4** (27/11/2026), binário Rust nativo para Windows, instalado pelo `install.ps1` da release fixada. O instalador confere o SHA-256 publicado, não precisa de administrador e grava em `%LOCALAPPDATA%\Programs\ai-memory`, colocando o diretório no PATH do usuário. O próprio `install.ps1` foi baixado, conferido contra o `.sha256` da release e lido antes de rodar.
- Ferramenta só de desenvolvimento, para a IA. Não entra no build, no runtime, nos testes, na imagem de contêiner nem na esteira.
- **Dados em `%USERPROFILE%\.ai-memory`**, fixados pela variável de usuário `AI_MEMORY_DATA_DIR`. Nada de `%LOCALAPPDATA%\ai-memory`: o Claude Desktop é um pacote MSIX, e o Windows redireciona as gravações em `%LOCALAPPDATA%` dos processos filhos dele para o cache privado do pacote (`Packages\Claude_*\LocalCache`). A memória sumiria num reset do app e ficaria invisível para um `claude` aberto num terminal comum.
- O servidor sobe no logon do usuário (`HKCU\...\Run\ai-memory`, `ai-memory service-host`) e escuta só em `127.0.0.1:49374`, com token bearer em `<dados>/auth-tokens/default`. A interface web (`/web`) é só local.
- Integração com o Claude Code, escrita pelo `ai-memory setup --agent claude-code --data-dir ... --absolute-paths`:
  - `~/.claude/settings.json`: os 11 hooks de ciclo de vida (SessionStart, UserPromptSubmit, Pre/PostToolUse, PostToolUseFailure, PreCompact, Stop, StopFailure, SessionEnd, SubagentStart e SubagentStop), que capturam a sessão e entregam o resumo e o handoff;
  - `~/.claude.json`: o servidor MCP `ai-memory` (`ai-memory mcp-bridge`, que lê o token do arquivo e não o grava na configuração);
  - `~/.claude/skills/ai-memory-*`: as seis skills gerenciadas do ai-memory (consulta, handoff, páginas duráveis, manutenção etc.).
- No repositório:
  - `.ai-memory.toml`: fixa o escopo `default/otaviovb-ntix-backend` e liga o `[briefing]`, que injeta as páginas fixadas, de `_rules/` e de `_slots/` no início da sessão e de cada subagente (no máximo 9.000 caracteres);
  - skill `project-memory`: onde cada tipo de conhecimento é gravado, protocolo de leitura e de escrita, e o script `setup.ps1` de máquina nova;
  - `.claude/settings.json`: libera, por decisão do usuário, as ferramentas MCP de leitura, handoff e escrita do ai-memory (`memory_query`, `memory_read_page`, `memory_write_page`, `memory_patch_page` etc.). As de exclusão, limpeza, restauração e consolidação (`memory_delete_page`, `memory_forget_sweep`, `memory_restore_page`, `memory_write_pages_batch`, `memory_consolidate`, `memory_auto_improve`) continuam pedindo confirmação;
  - `CLAUDE.md`, `self-improvement`, `full-cycle`, `business-requirement` e os agentes passam a registrar regras, conhecimentos e desvios novos no ai-memory.
- O histórico das sessões anteriores deste projeto foi importado (`ai-memory backfill`): 15 de 18 sessões. As outras 3 tinham itens que a política de captura descarta.

## Alternativas consideradas

| Alternativa | Por que não foi escolhida |
|---|---|
| Não adicionar dependência (manter `standards.md`, `guardrails.md` e a memória nativa) | É o problema da RFC: arquivos lidos por inteiro, sem busca, sem relação entre fatos e sem continuidade entre sessões |
| Servidor MCP de memória em grafo (`@modelcontextprotocol/server-memory`) | Um JSON de entidades e relações, sem captura automática das sessões, sem handoff, sem decaimento e sem injeção nos subagentes; tudo dependeria da IA lembrar de gravar |
| Banco de grafo dedicado (Neo4j e semelhantes) | Um servidor a mais para operar, e ainda faltaria a captura, a recuperação e a integração com o Claude Code |
| ai-memory em Docker ou no WSL | O Docker não está instalado na máquina, e o Claude Code roda no Windows: os hooks precisariam atravessar a fronteira com o WSL a cada evento |
| `irm .../latest/download/install.ps1 \| iex` (como diz o README) | Roda um script remoto sem versão fixada e sem leitura prévia; a release 3.6.4 foi fixada e o script conferido e lido |
| Dados no padrão `%LOCALAPPDATA%\ai-memory` | Virtualizado pelo MSIX do Claude Desktop (ver Decisão) |
| Migrar todo o `standards.md` para a memória | Ele é versionado, revisado em PR e lido por quem não tem o servidor (esteira, outra máquina, sessão na nuvem). Fica como a linha de base consolidada; o que é novo vai para a memória |

## Justificativa

Licença MIT, sem custo, local (nada sai da máquina) e sem chamada a LLM no caminho padrão. A memória é uma wiki em Markdown versionada em Git (a fonte da verdade) com um índice SQLite derivado (FTS5, entidades, vizinhança no grafo e embeddings opcionais). O ai-memory captura as sessões sozinho pelos hooks, devolve o handoff na sessão seguinte (curto prazo) e guarda páginas duráveis com camadas e decaimento (longo prazo). As páginas se ligam por links e por relações tipadas (`causes`, `fixes`, `contradicts`). E o `[briefing]` resolve a lacuna dos subagentes: as regras chegam a eles pelo hook `SubagentStart`, sem depender do briefing do orquestrador.

## Consequências

- A memória é **local à máquina** e fica fora do repositório. Outra máquina, a esteira e as sessões na nuvem não a veem. Por isso o `standards.md` continua como linha de base, e cópia é com `ai-memory backup`.
- Cada sessão do Claude Code passa a disparar os hooks do ai-memory em todo evento (o comando nativo `ai-memory hook`, sem shell). Se o servidor estiver fora, os eventos ficam no spool local e `ai-memory recover` os reprocessa.
- O resumo injetado consome até 9.000 caracteres no início da sessão e de cada subagente. Páginas de `_rules/` precisam ser curtas e abrir com um resumo de uma linha, que é o que entra quando falta espaço.
- O antivírus pode pôr em quarentena o executável, que não é assinado (issue #1280 do projeto).
- Os hooks e o MCP ficam na configuração do usuário, não no `.claude/settings.json` do projeto: valem para todo projeto aberto na máquina, e cada projeto tem o próprio escopo.
- Atualizar a versão: `ai-memory upgrade` e atualizar `VERSION` no `setup.ps1` e esta RFC.

## Como reverter

Na máquina: `ai-memory uninstall --apply` (hooks, MCP, instruções e skills gerenciadas), apagar a entrada `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\ai-memory`, a variável `AI_MEMORY_DATA_DIR`, `%LOCALAPPDATA%\Programs\ai-memory` (e sua entrada no PATH) e, se não quiser guardar a memória, `%USERPROFILE%\.ai-memory`. No repositório: remover `.ai-memory.toml`, a skill `project-memory`, as permissões `mcp__ai-memory__*` de `.claude/settings.json` e voltar `CLAUDE.md`, `self-improvement`, `full-cycle`, `business-requirement` e os agentes a gravarem em `standards.md` e `guardrails.md`. Antes de remover, exporte o que a memória aprendeu (`ai-memory export-okf`) e consolide o que valer em `standards.md`.
