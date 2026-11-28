---
name: self-improvement
description: Auto-aperfeiçoamento da IA no ntix-backend. A cada desvio que o usuário corrigir no chat (algo feito errado, fora do padrão, esquecido, contra uma instrução, ou refeito a pedido), registra um guardrail do que não fazer em references/guardrails.md e, quando o erro for recorrente ou mecânico, cria ou ajusta uma skill ou script para que ele não se repita. Use sempre que o usuário corrigir, reclamar, desfizer ou refazer algo que a IA fez, mesmo sem pedir o registro ("não era isso", "de novo isso", "eu já falei", "volta", "errado"). Consulte também os guardrails no início de todo trabalho.
---

# Auto-aperfeiçoamento

Cada correção do usuário é um defeito do processo da IA, não só do código. O objetivo é que o mesmo desvio não aconteça duas vezes: corrigir o caso, registrar a regra e, quando valer, mudar a ferramenta.

## 1. No início de todo trabalho

Leia [references/guardrails.md](references/guardrails.md) antes de planejar. Os guardrails valem tanto quanto `standards.md`; em conflito, vence o mais recente e o outro é ajustado no mesmo turno.

## 2. Ao receber uma correção

No mesmo turno em que corrigir o desvio, antes de encerrar:

1. **Corrija o caso concreto** que o usuário apontou.
2. **Ache a causa**, não o sintoma: o que levou ao desvio? Instrução ausente, instrução ambígua numa skill, passo pulado, suposição não confirmada, padrão de outro projeto trazido sem pedido.
3. **Classifique e registre** no lugar certo (um fato, um lugar só):

   | O desvio foi sobre... | Onde registrar |
   |---|---|
   | Padrão de código, arquitetura, negócio, tecnologia | `full-cycle/references/standards.md` (regra do CLAUDE.md) |
   | Comportamento da IA: processo, comunicação, ordem de passos, suposições, verificação | `self-improvement/references/guardrails.md` |
   | Instrução de uma skill que estava errada, obsoleta ou ambígua | Refatore a própria skill e anote o guardrail apontando para ela |

4. **Escreva o guardrail** no formato abaixo, na negativa e verificável ("Não abrir PR sem rodar `local-tests all`", não "ter mais cuidado com testes").
5. **Avalie a escalada** (seção 3).
6. **Avise o usuário** em uma linha: o guardrail registrado e, se houver, a skill ou script criado.

Se o desvio já tiver guardrail, não duplique: incremente `Ocorrências`, reescreva a regra para fechar a brecha que deixou passar e escale.

## 3. Escalada: quando a regra não basta

Uma regra em texto depende de ser lida. Prefira o mecanismo mais forte que caiba:

| Situação | Ação |
|---|---|
| Primeira ocorrência, erro de julgamento | Guardrail |
| Segunda ocorrência do mesmo guardrail | Mover a regra para dentro da skill do fluxo onde o erro acontece (ex.: um passo explícito no checklist do `full-cycle`) |
| Erro mecânico (comando esquecido, arquivo não atualizado, ordem de passos) | Script em `.claude/skills/<skill>/scripts/` que faça ou verifique o passo |
| Família de erros num tipo de trabalho sem skill | Nova skill em `.claude/skills/<nome>/SKILL.md`, ligada no `CLAUDE.md` |

Não crie skill ou script por antecipação: só quando a escalada pedir (regra do `CLAUDE.md` de não introduzir estrutura desnecessária). Skill ou script novo é avisado ao usuário.

## 4. Formato do guardrail

```markdown
### G<n> — <título curto na negativa>
- **Não:** <o que não fazer, verificável>
- **Em vez disso:** <o que fazer>
- **Por quê:** <a correção do usuário e o dano evitado>
- **Origem:** <data AAAA-MM-DD, trabalho/REQ/PR>
- **Ocorrências:** 1
- **Escalada:** <nenhuma | skill X passo Y | script Z>
```

Numeração sequencial, nunca reutilizada. Guardrail que deixar de valer (o usuário mudou a regra) é removido, não comentado.

## 5. Manutenção

Quando `guardrails.md` passar de ~30 entradas, consolide: guardrails já absorvidos por skill ou script viram uma linha em "Absorvidos", e os parecidos são fundidos.
