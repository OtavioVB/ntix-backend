# ntix-backend

Backend em .NET 10: `src/` (WebApi, Application, Domain, Infra) e `tsts/` (testes).

## Como trabalhamos

- O usuário define as regras de negócio e as definições de tecnologia. Claude é o engenheiro full cycle que as implementa, de ponta a ponta.
- Requisitos de negócio são escritos em `backlog/` (`REQ<n>-titulo.md`) pela skill `business-requirement` (`.claude/skills/business-requirement/SKILL.md`): Objetivo de Negócio, Problema de Negócio, Riscos e Implementação de Tecnologia.
- Todo requisito de negócio passa pela skill `full-cycle` (`.claude/skills/full-cycle/SKILL.md`), que cobre endpoint, presentation, casos de uso, infraestrutura, domínio e os quatro níveis de teste.
- A integração do front (`web/`) com a API passa pela skill `frontend-integration` (`.claude/skills/frontend-integration/SKILL.md`), guiada pelo OpenAPI da WebApi. O front fica em demonstração por padrão e só chama a API com `?api=real`.
- Clean Architecture à risca: Presentation (WebApi, Workers, Console etc.) referencia Application, que referencia Infra e Domain.
- Os padrões ficam em `.claude/skills/full-cycle/references/` (`standards.md` e `code-patterns.md`, a linha de base versionada) e, os estipulados depois dela, como artefato aplicável: regra de arquivo (`standards.md`, `code-patterns.md`, skill ou agente) ou hook. O ai-memory guarda o porquê, não a regra. Siga-os à risca e não introduza padrão, biblioteca ou arquitetura que não tenha sido estipulado. Antes de adicionar uma estrutura, avalie se ela é realmente necessária, mesmo que exista em um projeto de referência.
- Antes de abrir ou atualizar um PR, rode na máquina os testes unitários, integrados, funcionais e do front pela skill `local-tests` (`.claude/skills/local-tests/SKILL.md`), com PostgreSQL 18 no WSL, e corrija as falhas. O hook `stop-tests` roda o `all` sozinho no fim do turno quando o código mudou desde o último verde. Trabalho de estruturação ou refatoração do uso de IA (só `.claude/`, `CLAUDE.md`, `.mcp.json`, `.ai-memory.toml` e a documentação deles, sem tocar `src/`, `tsts/`, `web/` nem `data/`) não roda os testes: eles validam o produto, não o ambiente do engenheiro. Depois do push, acompanhe a esteira do PR e corrija o que falhar: o PR só é liberado com ela verde. Os testes de carga (k6) são escritos, não executados.
- Dependência nova exige explicação prévia e RFC em `docs/rfcs/`.

## Squad multiagente

Baseada no Everything Claude Code (ECC), em `.claude/agents/`, no **Supervisor Pattern**: o `orchestrator` é o agente principal da sessão (`.claude/settings.json`) e o supervisor das frentes. Ele fecha o contrato com o `architect` (derivado da tela de demonstração: a experiência manda), dispara as frentes em paralelo, cada uma na sua raia de arquivos (garantida pelo hook `lane-guard`), faz a mediação entre elas e integra. Todos usam Claude Haiku 5.5 com esforço baixo (`model: haiku`, `effort: low`; estipulado em 2026-12-01, pedido do usuário para reduzir o custo de token em toda a squad, antes em Opus para planejamento e segurança). Os papéis não mudam: `orchestrator` (supervisor), `architect` (desenho, só lê), `dotnet-developer` para `src/` e `data/`, `test-engineer` para `tsts/`, `react-developer` para `web/` pelo Design System, `docs-writer` para `docs/funcionalidades/` e `docs/jornadas/`, `harness-optimizer` para `.claude/`, `security-reviewer` para segurança, conformidade e reputação do domínio (só lê), `gateway-developer` para o Nginx em `gateway/` (rotas publicadas, rate limit e cabeçalhos, devolvendo ao supervisor rota pública, limite e caminho novo), `pipeline-creator` para a esteira em `.github/workflows/` (jobs, steps, ambientes e segredos; único que mexe nela, com `docs/pipeline/` no mesmo PR). Desvio aciona o `harness-optimizer` em paralelo. O uso de IA de cada PR (sessões, modelos, subagentes, linhas e tokens) vai para a descrição pelo hook `ai-usage`. Agente vindo do ECC é adaptado ao projeto, sem trazer scripts ou estruturas que não existam aqui.

## Navegação por codegraph

O CodeGraph (RFC 0012) mantém o grafo de símbolos e chamadas do repositório, atualizado pelo hook `SessionStart` e pelo servidor MCP de `.mcp.json`. Antes de varrer o repositório ou delegar, o `orchestrator` mapeia o impacto pela skill `codegraph` (`.claude/skills/codegraph/SKILL.md`) e entrega a cada subagente a lista de arquivos afetados no briefing; o subagente começa por ela e só usa Grep para o que o grafo não vê (DI, SQL, `.feature`, rotas do front, yml). Máquina nova: `node .claude/skills/codegraph/scripts/codegraph.mjs setup`.

## Memória da IA (ai-memory)

O ai-memory (RFC 0013) é a memória de curto e longo prazo da IA e a **memória de registro** de tudo o que ela aprende no projeto: uma wiki em grafo, local, servida em `127.0.0.1:49374` e ligada por hooks e pelo MCP `ai-memory`. As sessões são capturadas sozinhas e a seguinte recebe o handoff; as páginas fixadas e as de `_rules/` entram no contexto no início de toda sessão e de todo subagente (`.ai-memory.toml`). O que gravar, onde e como consultar está na skill `project-memory` (`.claude/skills/project-memory/SKILL.md`). Máquina nova: `powershell -File .claude/skills/project-memory/scripts/setup.ps1`.

Autorização permanente do usuário: regra, padrão, decisão, conhecimento e desvio novos são registrados no mesmo turno, sem pedir licença, mesmo que as skills `ai-memory-*` digam para gravar página só a pedido. O ai-memory guarda o contexto que orienta decisões e motivações (o porquê, o histórico, a decisão tomada). A regra que deve ser aplicada vai ao artefato do Claude Code que a faz valer: hook determinístico, se verificável; skill, se for procedimento; regra de arquivo, se for contexto permanente. Nenhum guardrail é gravado no ai-memory sem um artefato que o aplique. Este arquivo, as skills e o `standards.md` recebem a regra aplicável, não o histórico (quem pediu, quando, qual desvio). A memória nativa do Claude Code não é usada neste projeto.

## Ciclo de cada trabalho

1. Atualize a `main` (`git switch main && git pull`) e crie a branch do trabalho a partir dela.
2. Implemente e abra um PR para a `main`; um trabalho, um PR.
3. O usuário mergeia, implanta e valida manualmente no ambiente.
4. Só depois disso comece o próximo trabalho, voltando ao passo 1. Não empilhe trabalho novo em branch já mergeada.

## Manter as skills vivas

Parte do trabalho é acelerar o próprio trabalho, mesmo fora de um requisito:

- Quando o usuário estipular ou corrigir uma regra, um padrão ou uma decisão, ou quando a IA aprender algo que valha para os próximos trabalhos (armadilha, conhecimento de negócio), grave o porquê no ai-memory pela skill `project-memory` no mesmo turno, e a regra no artefato que a aplica (hook, skill ou regra de arquivo).
- Quando uma instrução de skill ficar obsoleta, refatore-a.
- Quando um trabalho mecânico se repetir, crie uma skill ou um script em `.claude/skills/` e avise o usuário.
- Token é recurso crítico. Sempre que identificar uma otimização do harness, aplique-a (ou proponha, se exigir dependência ou permissão nova): o que pode ser verificado de forma determinística vira hook ou script com saída enxuta, em vez de a IA ler saídas longas. Os hooks ficam em `.claude/hooks/` e são ligados em `.claude/settings.json`.
- Quando o usuário corrigir um desvio da IA, siga a skill `self-improvement` (`.claude/skills/self-improvement/SKILL.md`) no mesmo turno: aplique a regra do que não fazer num artefato (hook, skill ou regra de arquivo), grave o porquê no ai-memory e escale para script ou hook quando o erro se repetir ou for mecânico.
- A estrutura de IA tem um guia vivo em `docs/arquitetura-de-ia.md`, do básico ao avançado, com diagramas, casos reais e glossário. Todo PR que muda essa estrutura (`CLAUDE.md`, `.claude/agents|skills|hooks`, `.claude/settings.json`, `.mcp.json`, `.ai-memory.toml`) atualiza o guia, conforme a seção 13 dele; o `bash-guard` nega o push sem isso.
