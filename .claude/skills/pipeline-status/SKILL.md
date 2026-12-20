---
name: pipeline-status
description: Status compacto da esteira de um PR do ntix-backend - checks do GitHub Actions, só as linhas de erro dos jobs que falharam e o quality gate do SonarCloud com issues e hotspots do PR. Use sempre que precisar saber se a esteira passou, por que falhou, ou o que o Sonar apontou, em vez de ler o log do gh run view.
---

# Status da esteira

Um comando, poucas linhas, sem log inteiro no contexto:

```bash
node .claude/skills/pipeline-status/scripts/ci-report.mjs [pr]
```

- Sem número, usa o PR da branch atual.
- Saída `0` tudo verde, `1` alguma falha, `3` ainda rodando.
- Falha de job: mostra só as linhas de erro (teste que falhou, mensagem, exceção, resumo), até 40.
- Sonar: estado do quality gate, condições reprovadas (ex.: `new_coverage: 72 (limite LT 80)`), issues do PR agrupadas por regra e arquivo, e hotspots a revisar. A API do SonarCloud do projeto é pública; não precisa de token.

## Regras

- `gh run view --log` e `--log-failed` são bloqueados pelo hook `.claude/hooks/bash-guard.mjs`. Precisou de mais contexto que o relatório dá: reproduza com `local-tests` e o filtro do teste.
- Não fique consultando a esteira em loop: a esteira leva minutos e o app avisa quando o PR muda. Rode o relatório quando o PR terminar ou quando o usuário pedir.
- Falha mostrada aqui segue a seção 4.3 do `full-cycle`: reproduza, corrija, rode `run-tests.sh all` e envie.
- Correção de issue do Sonar não introduz padrão novo. Sem saída dentro do padrão do repositório, a frente devolve a issue ao supervisor em vez de corrigir. Issue de manutenibilidade (ex.: S107 em action com headers auditáveis) é aceita se o quality gate não reprova por ela.
