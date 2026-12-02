---
name: self-improvement
description: Auto-aperfeiçoamento da IA no ntix-backend. A cada desvio que o usuário corrigir no chat (algo feito errado, fora do padrão, esquecido, contra uma instrução, ou refeito a pedido), registra um guardrail do que não fazer no ai-memory (_rules/guardrails/, pela skill project-memory) e, quando o erro for recorrente ou mecânico, cria ou ajusta uma skill ou script para que ele não se repita. Use sempre que o usuário corrigir, reclamar, desfizer ou refazer algo que a IA fez, mesmo sem pedir o registro ("não era isso", "de novo isso", "eu já falei", "volta", "errado").
---

# Auto-aperfeiçoamento

Cada correção do usuário é um defeito do processo da IA, não só do código. O objetivo é que o mesmo desvio não aconteça duas vezes: corrigir o caso, registrar a regra e, quando valer, mudar a ferramenta.

Os guardrails moram no ai-memory, em `_rules/guardrails/` (skill `project-memory`). Eles entram sozinhos no resumo do início da sessão e de cada subagente, então não há arquivo para ler antes do trabalho: confira só se o bloco "ai-memory: project brief" está no contexto. Se não estiver (servidor fora, máquina sem o ai-memory), consulte `memory_query` com `path_prefix: "_rules/"` ou, sem MCP, `ai-memory call memory_query '{"query":"guardrail","path_prefix":"_rules/guardrails/"}'`.

## 1. Ao receber uma correção

No mesmo turno em que corrigir o desvio, antes de encerrar:

1. **Corrija o caso concreto** que o usuário apontou.
2. **Ache a causa**, não o sintoma: o que levou ao desvio? Instrução ausente, instrução ambígua numa skill, passo pulado, suposição não confirmada, padrão de outro projeto trazido sem pedido.
3. **Classifique e registre** no lugar certo (um fato, um lugar só):

   | O desvio foi sobre... | Onde registrar |
   |---|---|
   | Comportamento da IA: processo, comunicação, ordem de passos, suposições, verificação | Guardrail em `_rules/guardrails/` |
   | Padrão de código, arquitetura, negócio, tecnologia | Regra em `_rules/padroes/` (skill `project-memory`); se ela muda algo do `standards.md`, ajuste o trecho lá no mesmo turno |
   | Instrução de uma skill que estava errada, obsoleta ou ambígua | Refatore a própria skill e grave o guardrail apontando para ela |

4. **Procure antes de criar**: `memory_query` pelo tema com `path_prefix: "_rules/guardrails/"`. Se o desvio já tiver guardrail, não duplique: incremente `Ocorrências`, reescreva a regra para fechar a brecha que deixou passar (`memory_patch_page`) e escale.
5. **Grave o guardrail** no formato da seção 3, na negativa e verificável ("Não abrir PR sem rodar `local-tests all`", não "ter mais cuidado com testes").
6. **Avalie a escalada** (seção 2). Na squad, o supervisor grava o guardrail (único com MCP) e, em paralelo, dispara o `harness-optimizer` em segundo plano para escalar, sem parar as outras frentes.
7. **Avise o usuário** em uma linha: o caminho do guardrail e, se houver, a skill ou script criado.

## 2. Escalada: quando a regra não basta

Uma regra em texto depende de ser lida. Prefira o mecanismo mais forte que caiba:

| Situação | Ação |
|---|---|
| Primeira ocorrência, erro de julgamento | Guardrail |
| Segunda ocorrência do mesmo guardrail | Mover a regra para dentro da skill do fluxo onde o erro acontece (ex.: um passo explícito no checklist do `full-cycle`) e marcar o guardrail como absorvido |
| Erro mecânico (comando esquecido, arquivo não atualizado, ordem de passos) | Script em `.claude/skills/<skill>/scripts/` ou hook em `.claude/hooks/` que faça ou verifique o passo |
| Tarefa repetida que um programa faz (rodar testes, compilar, checar raia) | Hook em `.claude/hooks/`, ligado em `.claude/settings.json` |
| Família de erros num tipo de trabalho sem skill | Nova skill em `.claude/skills/<nome>/SKILL.md`, ligada no `CLAUDE.md` |

Antes de criar, consulte o catálogo do harness (`memory_query` com `path_prefix: "procedures/harness/"`): se um hook ou skill já cobre o tema, ajuste-o. Criou ou mudou peça: atualize a página do catálogo (skill `project-memory`).

Não crie skill ou script por antecipação: só quando a escalada pedir (regra do `CLAUDE.md` de não introduzir estrutura desnecessária). Skill ou script novo é avisado ao usuário.

Guardrail absorvido por skill, script ou hook sai do resumo automático: regrave-o em `gotchas/absorvidos/g<n>-<slug>.md` (o histórico continua consultável) e apague a página de `_rules/guardrails/`.

## 3. Formato do guardrail

`memory_write_page` com `path: "_rules/guardrails/g<n>-<slug>.md"`, `kind: "rule"`, `tags: ["guardrail", "<área>"]`, `abstract` igual à linha **Não**, `entities` com skills, agentes e símbolos envolvidos e, se ele nascer de outro, `relations: {"causes": [...]}` ou `{"fixes": [...]}`.

```markdown
# G<n> — <título curto na negativa>

Não <o que não fazer, verificável>.

- **Em vez disso:** <o que fazer>
- **Por quê:** <a correção do usuário e o dano evitado>
- **Origem:** <data AAAA-MM-DD, trabalho/REQ/PR>
- **Ocorrências:** 1
- **Escalada:** <nenhuma | skill X passo Y | script Z>
```

Numeração sequencial, nunca reutilizada: o próximo `<n>` é o maior número em `_rules/guardrails/` e `gotchas/absorvidos/` mais um (`memory_query` com `path_prefix` em cada um). Guardrail que deixar de valer (o usuário mudou a regra) é apagado com `memory_delete_page`, não comentado.

## 4. Manutenção

O resumo automático tem 9.000 caracteres para todas as páginas de `_rules/` e as fixadas. Quando ele começar a cortar as páginas no excerto, consolide: funda guardrails parecidos, escale os recorrentes e rode `memory_lint` para achar contradições e regras velhas.
