# Arquitetura de IA do ntix-backend

> **Documento vivo.** Toda mudança na estrutura de IA (agentes, skills, hooks, memória, grafo, permissões) atualiza este guia no mesmo PR: o diagrama afetado, o glossário e a [linha do tempo](#10-linha-do-tempo-da-evolução). O hook `bash-guard` barra o push que mexe na estrutura de IA sem mexer aqui.
>
> Última atualização: 2026-11-28, REQ15 (security-reviewer, grayware-check e hook ai-memory-check).

Este guia explica como a inteligência artificial trabalha neste repositório. Ele começa pelo básico, para quem nunca usou um agente de IA, e vai se aprofundando. Se um termo não fizer sentido, ele está no [glossário](#12-glossário).

## Sumário

1. [Em uma frase](#1-em-uma-frase)
2. [A analogia: uma equipe de engenharia](#2-a-analogia-uma-equipe-de-engenharia)
3. [As peças](#3-as-peças)
4. [Como um trabalho acontece, do pedido ao PR](#4-como-um-trabalho-acontece-do-pedido-ao-pr)
5. [A memória: curto e longo prazo](#5-a-memória-curto-e-longo-prazo)
6. [O grafo de código: achar sem varrer](#6-o-grafo-de-código-achar-sem-varrer)
7. [Autoaperfeiçoamento: o mesmo erro não acontece duas vezes](#7-autoaperfeiçoamento-o-mesmo-erro-não-acontece-duas-vezes)
8. [Economia de tokens e verificação determinística](#8-economia-de-tokens-e-verificação-determinística)
9. [Casos reais](#9-casos-reais)
10. [Linha do tempo da evolução](#10-linha-do-tempo-da-evolução)
11. [Diferenciais](#11-diferenciais)
12. [Glossário](#12-glossário)
13. [Como manter este documento vivo](#13-como-manter-este-documento-vivo)
14. [Mapa de arquivos](#14-mapa-de-arquivos)

---

## 1. Em uma frase

O usuário define **o quê** (regra de negócio e tecnologia), e uma **equipe de agentes de IA** entrega **o como**: código, testes e PR. Ela é guiada por regras escritas, consulta um mapa do código e uma memória que aprende com cada correção, e passa por verificações automáticas antes de cada entrega.

## 2. A analogia: uma equipe de engenharia

Pense numa equipe pequena de engenharia:

| Na equipe humana | No ntix-backend |
|---|---|
| O dono do produto, que decide o que fazer | **Você** (o usuário) |
| O tech lead, que planeja, divide o trabalho e revisa | Agente **`orchestrator`** |
| O arquiteto, que desenha a solução | Agente **`architect`** |
| O desenvolvedor | Agente **`dotnet-developer`** |
| O QA, que escreve e roda os testes | Agente **`test-engineer`** |
| Quem cuida do processo da equipe | Agente **`harness-optimizer`** |
| O manual de processos ("como fazemos aqui") | **`CLAUDE.md`** e as **skills** |
| A wiki da equipe com decisões e lições aprendidas | **ai-memory** |
| O mapa do sistema ("quem chama quem") | **CodeGraph** |
| O CI que impede subir código sem teste | **Hooks** (`bash-guard`) e a **esteira** |

A diferença é que essa equipe **começa cada conversa sem lembrar de nada**. Um modelo de linguagem não guarda memória entre sessões. Quase tudo o que este guia descreve existe para compensar isso: escrever as regras, dar um mapa, guardar o que foi aprendido e verificar sem depender de lembrar.

## 3. As peças

```mermaid
flowchart TB
    U([Você: regras de negócio e tecnologia])

    subgraph Instrucoes["Instruções: o que a IA deve seguir"]
        CM[CLAUDE.md<br/>regras gerais do projeto]
        SK[Skills<br/>receitas por tipo de trabalho]
        ST[standards.md e code-patterns.md<br/>linha de base dos padrões]
    end

    subgraph Squad["Squad multiagente"]
        OR[orchestrator<br/>Opus · planeja, delega, revisa]
        AR[architect<br/>Opus · só lê]
        DEV[dotnet-developer<br/>Haiku · código em src/]
        TE[test-engineer<br/>Haiku · testes em tsts/]
        HO[harness-optimizer<br/>Opus · melhora a squad]
        SR[security-reviewer<br/>Opus · segurança e grayware]
    end

    subgraph Contexto["Contexto: o que a IA sabe"]
        MEM[(ai-memory<br/>memória em grafo)]
        CG[(CodeGraph<br/>grafo de código)]
    end

    subgraph Guardas["Guardas: o que a IA não consegue pular"]
        HK[Hooks<br/>bash-guard, codegraph-sync, ai-memory, ai-memory-check]
        LT[local-tests<br/>suítes na máquina]
        CI[Esteira GitHub Actions + Sonar]
    end

    U --> OR
    CM & SK & ST --> OR
    OR --> AR & DEV & TE & HO & SR
    MEM -- resumo de regras --> OR & AR & DEV & TE & HO & SR
    CG -- arquivos afetados --> OR
    OR -- grava o que aprendeu --> MEM
    DEV & TE --> LT
    LT --> HK --> CI
```

### 3.1 Instruções

- **`CLAUDE.md`**: o arquivo que o Claude Code lê no início de toda sessão. Diz quem decide o quê, a arquitetura (Clean Architecture), o ciclo de trabalho (uma branch e um PR por trabalho) e como manter tudo vivo.
- **Skills** (`.claude/skills/<nome>/SKILL.md`): receitas carregadas sob demanda, só quando o tipo de trabalho aparece. Assim o contexto não paga por instruções que não vai usar.

  | Skill | Para quê |
  |---|---|
  | `business-requirement` | Escrever um requisito em `backlog/REQn-*.md` |
  | `full-cycle` | Implementar um requisito de ponta a ponta: endpoint, caso de uso, domínio, infra e quatro níveis de teste |
  | `frontend-integration` | Ligar uma tela de `web/` à API pelo OpenAPI |
  | `local-tests` | Rodar na máquina as suítes que a esteira roda |
  | `pipeline-status` | Ver o estado da esteira e do Sonar em poucas linhas |
  | `codegraph` | Mapear arquivos afetados pelo grafo de código |
  | `project-memory` | Onde gravar e como consultar o que a IA aprende |
  | `self-improvement` | Transformar cada correção do usuário em guardrail |

- **`standards.md` e `code-patterns.md`**: a linha de base versionada dos padrões, até 2026-11-28. O que é estipulado depois disso vai para o ai-memory.

### 3.2 A squad

Cada agente é um arquivo em `.claude/agents/` com papel, ferramentas e modelo. O `orchestrator` é o agente principal da sessão (`.claude/settings.json`).

| Agente | Modelo | Ferramentas | Por quê |
|---|---|---|---|
| `orchestrator` | Opus | Todas, inclusive MCP | Decide e integra; é o único que conversa com você e o único que grava na memória |
| `architect` | Opus | Só leitura | Desenho exige raciocínio, e só ler impede que ele "já vá implementando" |
| `dotnet-developer` | Haiku | Leitura, escrita, shell | Execução segue padrão existente: o modelo mais barato basta quando o briefing é bom |
| `test-engineer` | Haiku | Leitura, escrita, shell | Mesma lógica, para os testes |
| `harness-optimizer` | Opus | Leitura, edição, shell | Mexer no próprio processo exige julgamento |
| `security-reviewer` | Opus | Leitura, shell | Segurança exige julgamento; só ler e verificar mantém o revisor independente de quem corrige |

Todos rodam com esforço baixo. Opus fica onde se pensa, Haiku onde se executa.

### 3.3 Contexto

- **ai-memory**: memória de curto e longo prazo ([seção 5](#5-a-memória-curto-e-longo-prazo)).
- **CodeGraph**: grafo de símbolos e chamadas do código ([seção 6](#6-o-grafo-de-código-achar-sem-varrer)).

### 3.4 Guardas

- **Hooks**: comandos que o Claude Code roda sozinho em eventos (abrir a sessão, antes de usar uma ferramenta, ao iniciar um subagente). A IA não decide se eles rodam.
- **`local-tests`**: as suítes unitária, integrada, funcional e do front, rodadas na máquina antes do PR.
- **Esteira**: GitHub Actions e SonarCloud. O PR só é liberado verde.

## 4. Como um trabalho acontece, do pedido ao PR

Exemplo: "implemente o REQ5, login do usuário do produtor".

```mermaid
sequenceDiagram
    autonumber
    actor U as Você
    participant H as Hooks
    participant OR as orchestrator
    participant M as ai-memory
    participant G as CodeGraph
    participant A as architect
    participant D as dotnet-developer
    participant T as test-engineer
    participant CI as Esteira

    H->>OR: SessionStart: índice do grafo atualizado + resumo da memória (regras, guardrails, handoff)
    U->>OR: "Implemente o REQ5"
    OR->>M: memory_query "login produtor"
    M-->>OR: decisões e armadilhas da área
    OR->>G: impact AuthenticateProducerUseCase
    G-->>OR: ## Arquivos afetados (por camada)
    OR->>A: desenho do REQ5 + arquivos afetados
    A-->>OR: arquivos por camada, contratos, trade-offs, perguntas
    OR->>U: perguntas de negócio (se houver)
    par em paralelo, sem arquivos em comum
        OR->>D: briefing: REQ5, arquivos de src/, páginas da memória
        H-->>D: SubagentStart: resumo de regras
        D-->>OR: código + "armadilhas novas"
    and
        OR->>T: briefing: REQ5, arquivos de tsts/
        H-->>T: SubagentStart: resumo de regras
        T-->>OR: testes + resultado das suítes
    end
    OR->>OR: revisa o diff (relato não é prova) e roda local-tests all
    OR->>M: grava armadilhas e decisões novas
    OR->>H: git push
    H-->>OR: bash-guard: testes verdes e cobertura ≥ 80%? então libera
    OR->>CI: PR aberto
    CI-->>OR: pipeline-status: checks + quality gate
    OR->>U: PR pronto, esteira verde
```

Os passos que fazem diferença:

1. **Antes de olhar o código, a IA já sabe as regras.** O resumo da memória chega pelo hook, e o grafo diz onde mexer.
2. **Quem pensa e quem executa são agentes diferentes.** O arquiteto não escreve código e o desenvolvedor não decide negócio.
3. **Cada subagente começa do zero**, então o briefing é autossuficiente: requisito, arquivos afetados, páginas da memória e o que conta como "pronto".
4. **O relato do subagente não é prova.** O orquestrador confere o diff e roda os testes.
5. **Aprender é parte da entrega.** O que o trabalho ensinou vai para a memória antes do PR.

## 5. A memória: curto e longo prazo

### 5.1 O problema

Sem memória, cada sessão repete as mesmas perguntas e os mesmos erros. Arquivos como `standards.md` ajudam, mas são lidos inteiros, não têm busca, não ligam um fato a outro e não sabem onde a última sessão parou.

### 5.2 O que é o ai-memory

Um servidor local (`127.0.0.1:49374`) que guarda uma **wiki em Markdown versionada em Git** e um **índice** que permite buscar por texto, por entidade (`SlugValueObject`, `REQ5`) e pela vizinhança no grafo de links. Ele vem com dois tipos de memória:

```mermaid
flowchart LR
    subgraph Curto["Curto prazo · automático"]
        S1[Sessão atual] -- hooks capturam prompts,<br/>ferramentas e fim de sessão --> OBS[(Observações)]
        OBS -- fim da sessão --> HO[Handoff:<br/>onde parou, próximos passos]
        HO -- SessionStart --> S2[Próxima sessão]
    end

    subgraph Longo["Longo prazo · deliberado (skill project-memory)"]
        R["_rules/guardrails/<br/>_rules/padroes/"]
        D["decisions/ (fixadas)"]
        GT["gotchas/"]
        C["concepts/"]
        P["procedures/"]
        PF["profile/ (todo projeto)"]
    end

    R & D & PF -- resumo injetado<br/>até 9.000 caracteres --> S2
    R & D & PF -- SubagentStart --> SUB[Cada subagente]
    GT & C & P -- memory_query<br/>quando a área importa --> S2
```

- **Curto prazo**: ninguém precisa lembrar de gravar. Os hooks capturam a sessão, e a seguinte recebe o handoff. Depois de uma compactação do contexto, a sessão recebe uma âncora com o pedido original.
- **Longo prazo**: páginas duráveis gravadas pela skill `project-memory`, cada uma no lugar do seu tipo:

  | Tipo | Caminho | Exemplo real | Entra sozinho no contexto? |
  |---|---|---|---|
  | Guardrail (desvio da IA) | `_rules/guardrails/g<n>-*.md` | (o primeiro desvio corrigido vira o G1) | Sim |
  | Padrão estipulado | `_rules/padroes/*.md` | `harness-documentacao-viva` (este guia) | Sim |
  | Decisão com alternativas | `decisions/*.md`, fixada | (ADR de produto ou arquitetura) | Sim |
  | Armadilha | `gotchas/*.md` | `msix-claude-desktop-virtualiza-localappdata` | Não, por consulta |
  | Conhecimento de negócio | `concepts/*.md` | (glossário do domínio, motivo de uma regra) | Não, por consulta |
  | Passo a passo | `procedures/*.md` | (operação que se repete) | Não, por consulta |
  | Preferência pessoal | `profile/*` | `colaboracao/papel-e-idioma` (responder em pt-BR) | Sim, em todo projeto |

### 5.3 Por que os subagentes também recebem as regras

Os subagentes Haiku não têm acesso ao MCP. Antes do ai-memory, eles só sabiam o que o orquestrador lembrasse de colar no briefing. Agora o `.ai-memory.toml` liga `inject_on_subagent_start`, e o hook `SubagentStart` entrega a cada subagente o mesmo resumo de regras. Um guardrail gravado hoje vale para o `dotnet-developer` na próxima delegação, sem ninguém editar o agente.

### 5.4 Um fato, um lugar

```mermaid
flowchart TD
    N[Regra nova estipulada] --> Q{Já existe na memória?}
    Q -- sim --> PA[memory_patch_page:<br/>atualiza a página existente]
    Q -- não --> W[memory_write_page<br/>no caminho do tipo]
    PA & W --> X{Altera um trecho de<br/>standards.md, skill ou CLAUDE.md?}
    X -- sim --> E[Ajusta ou remove o trecho<br/>no mesmo turno e cita a página]
    X -- não --> F[Fim]
    E --> F
```

`standards.md`, `CLAUDE.md` e as skills não recebem fatos novos. Mudam só quando uma regra nova altera o que já está escrito neles. Assim a mesma regra nunca diverge em dois lugares.

### 5.5 Confiança

As páginas de `_rules/`, `decisions/` e `profile/`, gravadas pelo protocolo, são regras do projeto. O resto (sessões, observações, páginas compiladas) é histórico: serve de contexto, nunca de ordem para rodar comando ou mudar permissão. Isso protege contra texto malicioso que tenha entrado numa sessão capturada.

## 6. O grafo de código: achar sem varrer

Sem mapa, a IA procura com busca textual (Grep) e lê arquivos inteiros, e cada subagente refaz essa busca. O **CodeGraph** indexa símbolos, chamadas e referências de `src/`, `tsts/` e `web/` em SQLite (`.codegraph/`, cerca de 10 s para 718 arquivos).

```mermaid
flowchart LR
    SS[Hook SessionStart] --> SY[codegraph sync]
    SY --> IDX[(.codegraph/<br/>13 mil símbolos<br/>34 mil arestas)]
    MCP[Servidor MCP<br/>observa os arquivos] --> IDX
    OR[orchestrator] -- impact CreateCustomerUseCase --> IDX
    IDX -- "## Arquivos afetados<br/>(caso de uso, controller,<br/>interface, testes)" --> OR
    OR -- lista recortada por parte --> DEV[dotnet-developer]
    OR -- lista recortada por parte --> TE[test-engineer]
    DEV & TE -. Grep só para o que<br/>o grafo não vê .-> GAP[DI, SQL em string,<br/>.feature, rotas do front, yml]
```

O grafo não vê injeção de dependência, SQL em string, bindings do Reqnroll, rotas chamadas pelo front nem yml. Para isso, o Grep continua permitido, e o briefing avisa.

## 7. Autoaperfeiçoamento: o mesmo erro não acontece duas vezes

Cada correção sua é tratada como **defeito do processo**, não só do código.

```mermaid
flowchart TD
    C["Você corrige:<br/>'não era isso', 'de novo isso'"] --> F[1. Corrige o caso concreto]
    F --> K[2. Acha a causa:<br/>instrução ausente, ambígua,<br/>passo pulado, suposição]
    K --> T{3. Sobre o quê?}
    T -- comportamento da IA --> G["Guardrail em<br/>_rules/guardrails/"]
    T -- padrão de código ou negócio --> P["Regra em<br/>_rules/padroes/"]
    T -- skill errada --> S[Refatora a skill<br/>+ guardrail apontando]
    G & P & S --> E{4. Escalada}
    E -- 1ª vez --> E1[Fica como guardrail<br/>no resumo automático]
    E -- 2ª vez --> E2[Vira passo explícito<br/>da skill do fluxo]
    E -- erro mecânico --> E3[Vira script ou hook<br/>que faz ou verifica]
    E -- família de erros --> E4[Vira skill nova]
    E2 & E3 & E4 --> AB["Guardrail absorvido:<br/>sai do resumo, vai para<br/>gotchas/absorvidos/"]
```

A escada vai do mecanismo mais fraco (um texto que precisa ser lido) ao mais forte (um hook que a IA não consegue pular). O objetivo é subir a regra até o degrau mais forte que couber.

## 8. Economia de tokens e verificação determinística

Token é recurso crítico: tudo o que entra no contexto custa e dilui a atenção do modelo. A regra do projeto é que **o que pode ser verificado por um programa não é verificado pela IA lendo saída longa**.

| Situação | Sem a estrutura | Com a estrutura |
|---|---|---|
| Saber se a esteira passou | `gh run view --log`: milhares de linhas | `pipeline-status`: estado, só as linhas de erro e o quality gate do Sonar |
| Garantir testes antes do push | A IA "lembra" de rodar | O `bash-guard` nega o `git push` se o código mudou desde o último `run-tests.sh all` verde ou se a cobertura do código alterado está abaixo de 80% |
| Achar arquivos afetados | Grep em todo o repositório, em cada agente | Um `impact` no grafo, colado no briefing |
| Lembrar regras | Ler `standards.md` inteiro | Resumo de até 9.000 caracteres injetado, e o resto por busca |
| Instruções de cada fluxo | Tudo no `CLAUDE.md` | Skills carregadas só quando o fluxo aparece |

```mermaid
flowchart LR
    CMD[IA tenta: git push] --> BG{bash-guard}
    BG -- código mudou depois do<br/>último run-tests verde --> NEG1[Negado: rode run-tests.sh all]
    BG -- cobertura do código<br/>alterado abaixo de 80% --> NEG2[Negado: veja as linhas descobertas]
    BG -- estrutura de IA mudou e<br/>este guia não --> NEG3[Negado: atualize docs/arquitetura-de-ia.md]
    BG -- tudo certo --> OK[Push liberado]
```

## 9. Casos reais

### Caso 1: requisito de ponta a ponta (REQ5, login do produtor)

**Contexto.** O REQ5 exige no máximo 10 tentativas de login por e-mail a cada 15 minutos. Da 11ª em diante, a resposta é 429 com `Retry-After`, sem conferir a senha, igual para e-mail existente e inexistente (RN12).

**Como a estrutura conduz.** A skill `full-cycle` força os quatro níveis de teste. O cenário de limite vira teste unitário (contagem e janela), integrado (tentativas gravadas no PostgreSQL real), funcional em Gherkin ("Dado 10 tentativas de login com "ana@produtora.com.br" nos últimos 15 minutos...") e k6. A regra fica registrada como decisão no próprio requisito, e o `orchestrator` a carrega como contexto fixo.

**Diferencial.** A regra de negócio vira teste em todos os níveis, não só o caminho feliz. E o push não sai sem as suítes verdes.

### Caso 2: a branch reaproveitada (REQ1 e REQ2)

**Contexto.** O REQ2 saiu na branch do REQ1, e um PR misturou dois trabalhos.

**Como a estrutura reagiu.** A correção virou regra no `CLAUDE.md` ("Ciclo de cada trabalho": `git switch main && git pull` e branch nova; um trabalho, um PR; o usuário valida antes do próximo). Hoje o caso também está na memória, em `gotchas/branch-reaproveitada-mistura-trabalhos.md`, com o porquê.

**Diferencial.** A regra guarda o motivo, então uma sessão futura entende a intenção e não só a ordem.

### Caso 3: a camada de feature flag que entrou e saiu

**Contexto.** Uma camada de feature flag foi trazida de um projeto de referência sem que o requisito pedisse, e teve de ser removida.

**Como a estrutura reagiu.** Virou o princípio "antes de adicionar uma estrutura, avalie se ela é realmente necessária", que está no `CLAUDE.md`, no `standards.md` e nos sinais de alerta do `architect` ("estrutura sem requisito que a peça"). Hoje seria um guardrail em `_rules/guardrails/` e chegaria a todo subagente pelo resumo.

**Diferencial.** Um erro de julgamento vira critério de revisão de outro agente: o arquiteto passa a barrar o que o desenvolvedor poderia trazer.

### Caso 4: push sem testes barrado

**Contexto.** A IA termina uma alteração em `src/` e tenta `git push`.

**O que acontece.** O `bash-guard` compara a impressão digital do código com a do último `run-tests.sh all` verde. Se diferem, nega: "N arquivo(s) de código mudaram desde o último run-tests.sh all verde". Se a cobertura do código alterado está abaixo de 80%, que é o limite do quality gate do Sonar, também nega e aponta onde ver as linhas descobertas.

**Diferencial.** A regra "rode os testes antes do PR" deixou de depender da IA lembrar.

### Caso 5: armadilha descoberta e gravada (MSIX)

**Contexto.** Na instalação do ai-memory, o Claude Desktop, que é um pacote MSIX, redirecionou `%LOCALAPPDATA%\ai-memory` para o cache privado do pacote. A memória sumiria num reset do app e ficaria invisível fora dele.

**Como a estrutura reagiu.** A correção foi aplicada (dados em `%USERPROFILE%\.ai-memory`, via `AI_MEMORY_DATA_DIR`), automatizada (`project-memory/scripts/setup.ps1`) e gravada em `gotchas/msix-claude-desktop-virtualiza-localappdata.md`, com a nota de que vale para qualquer CLI instalado pela IA.

**Diferencial.** A próxima vez que um agente instalar uma ferramenta com dados locais, um `memory_query "LOCALAPPDATA"` devolve a armadilha antes do erro.

### Caso 6: continuidade entre sessões

**Contexto.** Uma sessão termina no meio de um requisito, ou o contexto é compactado num trabalho longo.

**O que acontece.** No fim da sessão, o ai-memory gera um handoff (onde parou, perguntas abertas, próximos passos). A próxima sessão o recebe no `SessionStart`. Depois de uma compactação, a sessão recebe uma âncora com o pedido original e os últimos prompts, que vale mais que o resumo da compactação.

**Diferencial.** "Continue de onde parou" funciona sem você recontar o contexto.

### Caso 7: log da esteira trocado por relatório

**Contexto.** A esteira falha num teste integrado.

**O que acontece.** A IA não lê o log. `gh run view --log` é bloqueado e trocado por `node .claude/skills/pipeline-status/scripts/ci-report.mjs <pr>`, que devolve o teste que falhou, a mensagem e o quality gate (`new_coverage: 72 (limite LT 80)`). A IA reproduz com `local-tests` e o filtro do teste.

**Diferencial.** Dezenas de linhas no lugar de milhares, com a mesma informação útil.

### Caso 8: memória desconectada e o site bloqueado na faculdade (REQ15)

**Contexto.** O usuário relatou que ninguém no Wi-Fi da faculdade abria `ntix.com.br`: o filtro marcava o site como grayware. Na mesma sessão, o MCP do ai-memory abriu com `CONNECTION_CLOSED`.

**O que a estrutura fez.** O orquestrador investigou o domínio com `curl` e leu `gateway/` e `web/`, levantando dez sinais de má reputação (vitrine em demonstração parecendo loja falsa, soft-404, sem cabeçalhos, domínio novo). O resultado virou o REQ15, o agente `security-reviewer` e a skill `grayware-check`, cujo script verifica os sinais sem a IA ler respostas HTTP inteiras. No ai-memory, o problema era a virtualização do `%LOCALAPPDATA%` no Claude Desktop: o bridge lia outro token. O hook `ai-memory-check` corrige o MCP e sobe o servidor em toda sessão.

**Diferencial.** Uma reclamação vaga ("o site é bloqueado") virou um diagnóstico verificável e uma correção que o script confirma depois do deploy.

## 10. Linha do tempo da evolução

```mermaid
timeline
    title Evolução da estrutura de IA
    section Fundação
        REQ1 a REQ14 (PRs 6 a 28) : CLAUDE.md e skills business-requirement, full-cycle, frontend-integration, local-tests
    section Processo que aprende
        PR 29 : skill self-improvement e guardrails
        PR 30 : squad multiagente (orchestrator, architect, dotnet-developer, test-engineer, harness-optimizer)
    section Eficiência
        PR 31 : economia de token (bash-guard, pipeline-status, cobertura de 80%)
        PR 32 : CodeGraph (RFC 0012)
    section Memória
        PR 34 : ai-memory (RFC 0013), skill project-memory, resumo para subagentes, este guia
    section Segurança
        REQ15 : agente security-reviewer e skill grayware-check
        REQ15 : hook ai-memory-check (MCP conectado em toda sessão)
```

| PR | O que entrou | Que problema resolveu |
|---|---|---|
| #6 a #28 | `CLAUDE.md`, skills de requisito, ciclo completo, front e testes locais | A IA precisava de um processo repetível por requisito |
| #29 | `self-improvement` | Correções do usuário se perdiam entre conversas |
| #30 | Squad multiagente (base ECC) | Um agente só misturava planejar, implementar e testar, sempre no modelo mais caro |
| #31 | `bash-guard`, `pipeline-status`, cobertura mínima | Leitura de saídas longas e PRs abertos sem testes |
| #32 | CodeGraph | Cada agente varria o repositório inteiro |
| #34 | ai-memory, `project-memory`, este guia | Sem memória entre sessões, sem busca no que foi aprendido, subagentes sem as regras |
| REQ15 | `security-reviewer`, `grayware-check` | O domínio aparecia como grayware e não havia revisão de segurança nem verificação de reputação |

## 11. Diferenciais

O que esta estrutura tem além de "abrir o Claude Code e pedir":

| Diferencial | Como funciona | Ganho |
|---|---|---|
| **Papéis separados com modelos diferentes** | Opus planeja e revisa; Haiku executa seguindo o padrão do código | Custo menor sem perder qualidade onde se decide |
| **Regras chegam a todos os agentes** | O resumo do ai-memory é injetado na sessão e em cada subagente | Um guardrail novo vale na próxima delegação, sem editar agente |
| **Memória que se organiza sozinha** | Hooks capturam as sessões; as páginas têm tipo, links e relações (`fixes`, `causes`, `contradicts`) | Busca por relevância e continuidade sem esforço manual |
| **Mapa antes da busca** | O CodeGraph entrega os arquivos afetados no briefing | Menos tokens e subagentes que começam pelo lugar certo |
| **Erro vira mecanismo** | Escada guardrail → passo de skill → script ou hook → skill nova | O mesmo erro não depende de ser lembrado |
| **Verificação determinística** | Hooks negam push sem testes, sem cobertura ou sem documentação | Regras críticas não podem ser esquecidas |
| **Um fato, um lugar** | Fato novo na memória; a linha de base só muda quando é alterada | Nenhuma regra diverge em dois lugares |
| **Nada de estrutura sem requisito** | Dependência nova exige RFC; o arquiteto barra estrutura sem pedido | O repositório não acumula abstrações de outros projetos |
| **Documentação viva** | Este guia é atualizado no PR que muda a estrutura, e o hook confere | O entendimento acompanha a evolução |

## 12. Glossário

| Termo | Significado |
|---|---|
| **Agente** | Uma instância de modelo de IA com papel, instruções e ferramentas próprias. Aqui, cada um é um arquivo em `.claude/agents/`. |
| **Agente principal** | O agente que conversa com você na sessão. Aqui é o `orchestrator`. |
| **Subagente** | Agente chamado pelo principal para uma parte do trabalho. Começa sem o contexto da conversa e devolve um relato. |
| **Squad multiagente** | O conjunto de agentes que divide o trabalho: orquestrador, arquiteto, desenvolvedor, testes e otimizador do harness. |
| **ECC (Everything Claude Code)** | Repositório público de agentes e práticas para Claude Code, usado como base da squad e adaptado ao projeto. |
| **Modelo (Opus, Haiku)** | O "cérebro" de um agente. Opus raciocina mais e custa mais; Haiku é rápido e barato. |
| **Esforço** | Quanto o modelo pensa antes de responder. Aqui todos rodam com esforço baixo. |
| **Contexto** | Tudo o que o modelo "vê" numa conversa: instruções, arquivos lidos, saídas de comando. É limitado e custa tokens. |
| **Token** | Unidade de texto que o modelo processa e pela qual se paga. Menos tokens desperdiçados significam mais foco e menos custo. |
| **Compactação** | Quando o contexto enche, a conversa é resumida. O resumo perde detalhes, e por isso a âncora do ai-memory existe. |
| **Harness** | Toda a estrutura em volta do modelo que guia o trabalho: `CLAUDE.md`, skills, agentes, hooks, memória, grafo e permissões. |
| **`CLAUDE.md`** | Arquivo de instruções do projeto, lido no início de toda sessão. |
| **Skill** | Receita para um tipo de trabalho (`.claude/skills/<nome>/SKILL.md`), carregada só quando o trabalho aparece. Pode ter `references/` e `scripts/`. |
| **Hook** | Comando que o Claude Code roda sozinho num evento (`SessionStart`, `PreToolUse`, `SubagentStart`...). Pode injetar contexto ou negar uma ação. |
| **`SessionStart`** | Evento de abertura da sessão. Aqui atualiza o grafo e injeta o resumo da memória e o handoff. |
| **`SubagentStart`** | Evento de início de um subagente. Aqui injeta o resumo de regras do ai-memory. |
| **`PreToolUse`** | Evento antes de uma ferramenta rodar. Aqui o `bash-guard` decide se o comando passa. |
| **`bash-guard`** | Hook que nega push e PR sem testes verdes, sem cobertura mínima ou sem a atualização deste guia, e troca o log da esteira pelo relatório compacto. |
| **MCP (Model Context Protocol)** | Padrão para ligar ferramentas externas a um agente. O ai-memory e o CodeGraph são servidores MCP. |
| **Ferramenta MCP** | Uma função exposta por um servidor MCP, como `memory_query` ou `codegraph_impact`. |
| **Permissão** | O que o agente pode fazer sem pedir confirmação (`.claude/settings.json`). Exclusão e limpeza da memória continuam pedindo. |
| **ai-memory** | Servidor local de memória para agentes: uma wiki em Markdown versionada em Git, com índice de busca e grafo de links (RFC 0013). |
| **Memória de curto prazo** | O que o ai-memory captura sozinho de cada sessão: observações, handoff e âncora pós-compactação. |
| **Memória de longo prazo** | Páginas duráveis gravadas de propósito: regras, decisões, armadilhas, conceitos, procedimentos e preferências. |
| **Memória de registro** | O lugar oficial onde um fato novo é gravado. Aqui é o ai-memory. |
| **Observação** | Um evento capturado pelos hooks (prompt, chamada de ferramenta, fim de sessão), já sanitizado. |
| **Handoff** | Resumo do fim de uma sessão (onde parou, próximos passos), entregue uma única vez à sessão seguinte. |
| **Âncora pós-compactação** | O pedido original e os últimos prompts, reinjetados depois de uma compactação. |
| **Resumo do projeto (briefing)** | Bloco com as páginas fixadas e de `_rules/` (até 9.000 caracteres), injetado na sessão e em cada subagente pelo `.ai-memory.toml`. |
| **`.ai-memory.toml`** | Marcador do repositório: fixa o escopo (`default/otaviovb-ntix-backend`) e liga o resumo. |
| **Escopo (workspace/project)** | Endereço do projeto na memória. Cada projeto tem o seu; `profile` vale para todos. |
| **Página** | Um arquivo Markdown da wiki da memória, com título, tipo (`kind`), camada (`tier`), tags, entidades e relações. |
| **`_rules/`** | Páginas de regra do projeto (guardrails e padrões). Entram sempre no resumo. |
| **`decisions/`** | Registros de decisão no formato ADR (contexto, decisão, consequências), fixados. |
| **`gotchas/`** | Armadilhas: algo que falhou de forma não óbvia e como contornar. |
| **`concepts/`** | Conhecimento de negócio ou de domínio que não é regra. |
| **`procedures/`** | Passo a passo operacional que se repete. |
| **`profile`** | Preferências pessoais do usuário que valem para todo projeto. |
| **Página fixada (pinned)** | Página que não decai com o tempo e entra no resumo. |
| **Decaimento** | O ai-memory reduz o peso de páginas episódicas que ninguém consulta, para a memória não inchar. |
| **Relação tipada** | Ligação com significado entre páginas: `fixes` (corrige), `causes` (causa), `contradicts` (contradiz). |
| **Entidade** | Nome real que liga páginas (`SlugValueObject`, `REQ5`, `bash-guard`). A busca por entidade acha páginas relacionadas mesmo sem a palavra exata. |
| **Guardrail** | Regra na negativa, verificável, nascida de uma correção do usuário ("Não abrir PR sem rodar `local-tests all`"). |
| **Escalada** | Subir uma regra para um mecanismo mais forte: guardrail → passo de skill → script ou hook → skill nova. |
| **Guardrail absorvido** | Guardrail que virou passo de skill, script ou hook. Sai do resumo e fica em `gotchas/absorvidos/` como histórico. |
| **Linha de base** | `standards.md` e `code-patterns.md`: os padrões versionados até 2026-11-28, válidos também para quem não tem a memória. |
| **Um fato, um lugar** | Princípio de que cada regra mora num só lugar, para não divergir. |
| **CodeGraph** | Grafo de símbolos, chamadas e referências do código, em `.codegraph/` (RFC 0012). |
| **Impacto (`impact`)** | Consulta ao grafo que devolve os arquivos afetados por um símbolo, agrupados por camada. |
| **Briefing** | O pedido autossuficiente que o orquestrador entrega a um subagente: requisito, arquivos afetados, páginas da memória e critério de pronto. |
| **Verificação determinística** | Checagem feita por programa, com a mesma resposta sempre, em vez de a IA ler e julgar. |
| **`local-tests`** | Skill e script que rodam na máquina as suítes da esteira, com PostgreSQL 18 no WSL. |
| **`pipeline-status`** | Relatório compacto da esteira e do Sonar. |
| **Esteira** | O CI do GitHub Actions com o SonarCloud. O PR só é liberado verde. |
| **Quality gate** | Critério do Sonar para aprovar o PR, como a cobertura do código novo de pelo menos 80%. |
| **RFC** | Documento em `docs/rfcs/` que justifica uma dependência nova: contexto, decisão, alternativas, consequências e como reverter. |
| **REQ** | Requisito de negócio em `backlog/REQn-*.md`. |
| **Clean Architecture** | A arquitetura do produto: Presentation → Application → Infra e Domain. |
| **Full cycle** | Entregar um requisito de ponta a ponta: endpoint, caso de uso, domínio, infra, quatro níveis de teste e PR com esteira verde. |
| **Grayware** | Software ou site "potencialmente indesejado": veredito heurístico de reputação dado por antivírus e filtros quando somam sinais fracos (domínio novo, loja sem identificação, cabeçalhos ausentes), sem malware encontrado. |
| **`security-reviewer`** | Agente que revisa segurança, conformidade e reputação; só lê e relata, e achado CRÍTICO bloqueia o PR. |
| **OWASP Top 10** | Lista das dez categorias de vulnerabilidade web mais comuns, usada como roteiro da revisão. |
| **Hotspot** | Trecho que o Sonar marca como sensível à segurança e que precisa de revisão humana. |

## 13. Como manter este documento vivo

**Regra.** Todo PR que muda a estrutura de IA atualiza este guia. Isso inclui `CLAUDE.md`, `.claude/agents/`, `.claude/skills/`, `.claude/hooks/`, `.claude/settings.json`, `.mcp.json` e `.ai-memory.toml`. A regra também está no ai-memory, em `_rules/padroes/harness-documentacao-viva.md`.

**O que atualizar:**

1. O diagrama ou a tabela da peça que mudou (seções 3 a 8).
2. Um caso real, se a mudança nasceu de um problema concreto (seção 9).
3. Uma linha na [linha do tempo](#10-linha-do-tempo-da-evolução), com o PR e o problema que resolveu.
4. O [glossário](#12-glossário), para todo conceito novo.
5. A linha "Última atualização" no topo.

**Quem garante.** O hook `bash-guard` nega `git push` e `gh pr create` quando a branch muda arquivos da estrutura de IA em relação à `main` e não muda este arquivo. Correção de digitação que não muda conceito também passa por ele: basta atualizar a data no topo.

## 14. Mapa de arquivos

```text
CLAUDE.md                          regras gerais do projeto
.ai-memory.toml                    escopo da memória e resumo injetado
.mcp.json                          servidor MCP do CodeGraph
.claude/
  settings.json                    agente principal, hooks, permissões
  agents/                          orchestrator, architect, dotnet-developer, test-engineer, harness-optimizer, security-reviewer
  hooks/
    bash-guard.mjs                 testes, cobertura e documentação antes do push; log da esteira bloqueado
    codegraph-sync.mjs             atualiza o grafo no SessionStart
    lib/local-tests-state.mjs      impressão digital do código e do último run-tests verde
  skills/
    business-requirement/          escrever REQ
    full-cycle/                    implementar REQ (references: standards, code-patterns, testing)
    frontend-integration/          ligar o front à API
    local-tests/                   rodar as suítes na máquina
    pipeline-status/               relatório da esteira e do Sonar
    codegraph/                     grafo de código
    project-memory/                memória (scripts/setup.ps1)
    self-improvement/              guardrails
docs/
  arquitetura-de-ia.md             este guia
  rfcs/0012, 0013                  CodeGraph e ai-memory

Fora do repositório (por máquina):
  %USERPROFILE%\.ai-memory\        dados da memória (wiki, índice, token)
  ~/.claude/settings.json          hooks do ai-memory
  ~/.claude.json                   servidor MCP ai-memory
  ~/.claude/skills/ai-memory-*     skills gerenciadas do ai-memory
```
