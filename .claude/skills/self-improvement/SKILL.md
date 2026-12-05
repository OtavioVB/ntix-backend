---
name: self-improvement
description: Auto-aperfeiçoamento da IA no ntix-backend. A cada desvio que o usuário corrigir no chat (algo feito errado, fora do padrão, esquecido, contra uma instrução, ou refeito a pedido), aplica a regra do que não fazer num artefato (hook, skill ou regra de arquivo) e grava o porquê no ai-memory (gotchas/, pela skill project-memory); quando o erro for recorrente ou mecânico, cria ou ajusta uma skill ou script para que ele não se repita. Use sempre que o usuário corrigir, reclamar, desfizer ou refazer algo que a IA fez, mesmo sem pedir o registro ("não era isso", "de novo isso", "eu já falei", "volta", "errado").
---

# Auto-aperfeiçoamento

Cada correção do usuário é um defeito do processo da IA, não só do código. O objetivo é que o mesmo desvio não aconteça duas vezes: corrigir o caso, registrar a regra e, quando valer, mudar a ferramenta.

A regra do que não fazer mora no artefato que a aplica: hook (se verificável), skill (se for procedimento) ou regra de arquivo (`CLAUDE.md`, `standards.md`). O ai-memory guarda só o porquê, em `gotchas/` (skill `project-memory`), consultado por `memory_query` quando a área importa. Nenhum guardrail é gravado no ai-memory sem o artefato que o aplica.

## 1. Ao receber uma correção

No mesmo turno em que corrigir o desvio, antes de encerrar:

1. **Corrija o caso concreto** que o usuário apontou.
2. **Ache a causa**, não o sintoma: o que levou ao desvio? Instrução ausente, instrução ambígua numa skill, passo pulado, suposição não confirmada, padrão de outro projeto trazido sem pedido.
3. **Classifique e registre** no lugar certo (um fato, um lugar só):

   | O desvio foi sobre... | Onde registrar |
   |---|---|
   | Comportamento da IA: processo, comunicação, ordem de passos, suposições, verificação | Artefato: hook se o desvio for verificável no comando ou no diff; skill se for procedimento; `CLAUDE.md` se for contexto permanente. O porquê vai para `gotchas/` no ai-memory |
   | Padrão de código, arquitetura, negócio, tecnologia | Regra de arquivo (`standards.md`, `code-patterns.md`) ou skill no mesmo turno; o porquê vai para `decisions/` ou `concepts/` no ai-memory |
   | Instrução de uma skill que estava errada, obsoleta ou ambígua | Refatore a própria skill e grave o guardrail apontando para ela |

4. **Procure antes de criar**: `memory_query` pelo tema com `path_prefix: "gotchas/"` e `Grep` em `.claude/` pelo tema, que acha o artefato que já aplica a regra. Se o desvio já tiver guardrail, não duplique: incremente `Ocorrências`, reescreva a regra para fechar a brecha que deixou passar (`memory_patch_page`) e escale.
5. **Aplique a regra no artefato** na negativa e verificável ("Não abrir PR sem rodar `local-tests all`", não "ter mais cuidado com testes"), e grave o porquê no ai-memory no formato da seção 3.
6. **Avalie a escalada** (seção 2). Na squad, o supervisor grava o porquê no ai-memory (único com MCP) e, em paralelo, dispara o `harness-optimizer` em segundo plano para criar ou escalar o artefato, sem parar as outras frentes.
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

`memory_write_page` com `path: "gotchas/<slug>.md"`, `kind: "gotcha"`, `tags: ["guardrail", "<área>"]`, `entities` com skills, agentes e o artefato que aplica a regra e, se ele nascer de outro, `relations: {"causes": [...]}` ou `{"fixes": [...]}`. Não há numeração: o nome é o slug do desvio.

```markdown
# <título curto do desvio>

- **Desvio:** <o que a IA fez, em uma linha>
- **Por quê:** <a correção do usuário e o dano evitado>
- **Origem:** <data AAAA-MM-DD, trabalho/REQ/PR>
- **Artefato que aplica:** <caminho do hook, skill ou regra de arquivo>
```

Quando a regra deixar de valer (o usuário mudou a regra), apague o artefato e a página do porquê com `memory_delete_page`, não comente.

## 4. Manutenção

O resumo automático tem 9.000 caracteres para todas as páginas de `_rules/` e as fixadas. Quando ele começar a cortar as páginas no excerto, consolide: funda guardrails parecidos, escale os recorrentes e rode `memory_lint` para achar contradições e regras velhas.
