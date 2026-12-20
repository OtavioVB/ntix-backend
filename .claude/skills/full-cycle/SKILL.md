---
name: full-cycle
description: Desenvolvimento end-to-end de um requisito de negócio no ntix-backend (.NET 10): endpoint, presentation, casos de uso, infraestrutura, domínio, RFC de dependência nova e testes unitários, integrados, funcionais (Reqnroll) e de carga (k6). Use sempre que o usuário pedir uma funcionalidade, regra de negócio, endpoint, caso de uso ou alteração de comportamento neste repositório, mesmo que ele não fale em "end-to-end" ou mencione só uma das camadas ou só parte dos testes.
---

# Full cycle: do requisito de negócio à entrega

O usuário define as regras de negócio e as definições de tecnologia. Você implementa, de ponta a ponta, seguindo os padrões que ele estipula. Uma entrega só está completa quando todas as etapas abaixo foram cobertas.

## 1. Antes de escrever código

1. Leia [references/standards.md](references/standards.md), a linha de base dos padrões e das decisões ainda em aberto, e [references/code-patterns.md](references/code-patterns.md), a forma do código esperada em cada camada. As regras estipuladas depois deles estão no resumo do ai-memory já injetado na sessão; consulte também a memória da área do requisito (`memory_query`, skill `project-memory`) atrás de decisões e armadilhas.
2. Releia o requisito e o código existente nas áreas afetadas, partindo do impacto mapeado pela skill `codegraph` (`codegraph.mjs impact` no caso de uso mais parecido) em vez de varrer o repositório. O que já existe no código é precedente a seguir.
3. Veja se o requisito depende de alguma decisão em aberto ou de alguma regra de negócio ambígua. Se depender, pergunte tudo de uma vez, antes de implementar, e grave as respostas no ai-memory (skill `project-memory`); se a decisão estava em aberto no `standards.md`, tire-a da lista.

Siga os padrões à risca. Não introduza por conta própria arquitetura, biblioteca, abstração ou convenção que o usuário não tenha estipulado: quem decide isso é ele. Antes de adicionar qualquer estrutura, avalie se o requisito realmente precisa dela, mesmo que ela exista no projeto de referência. Detalhes pequenos, sem impacto nos padrões, você decide e menciona na entrega.

## 1.1 Execução paralela (Supervisor Pattern)

O supervisor (`orchestrator`) conduz o requisito com frentes em paralelo, cada uma na sua raia:

1. **Contrato primeiro**: o `architect` devolve o desenho e o Contrato v1 (rotas, payloads, códigos de notificação, UseCase/Input/Output, tipos do front), derivado da tela de demonstração quando houver.
2. **Quatro frentes em segundo plano**, numa só mensagem: `dotnet-developer` (`src/`, `data/`), `test-engineer` (`tsts/`, escreve contra o contrato e só roda as suítes quando o código estiver pronto), `react-developer` (`web/`, quando há tela) e `docs-writer` (`docs/funcionalidades/`).
3. **Mediação**: lacuna de contrato vira Contrato v2, reenviado a quem ele afeta. A experiência manda; regra de negócio nova é pergunta ao usuário.
4. **Integração**: suítes rodadas, falhas devolvidas ao dono, consonância da documentação com o diff final.

## 2. Dependência nova

Você tem autonomia para adicionar uma dependência (pacote NuGet, imagem de contêiner, serviço externo, extensão do k6), desde que nesta ordem:

1. Explique ao usuário, em poucas linhas, qual é a necessidade e por que essa dependência.
2. Escreva a RFC em `docs/rfcs/NNNN-titulo-em-kebab-case.md`, a partir de [docs/rfcs/0000-template.md](../../../docs/rfcs/0000-template.md), com o próximo número livre.
3. Só então adicione a dependência, com versão exata, como nos `.csproj` atuais.

Se ela contrariar uma definição de tecnologia já registrada em `standards.md`, pare e peça a decisão do usuário antes de adicionar. Referência entre projetos da própria solução (`ProjectReference`) não exige RFC, mas segue a direção definida em `standards.md`.

## 3. Implementação

Comece pelo domínio, de que as demais camadas dependem. Cubra todas as camadas que o requisito exigir, respeitando a direção Presentation -> Application -> Infra e Domain:

| Camada | Projeto | Responsabilidade |
|---|---|---|
| Domain | `src/Domain` | Informações de domínio, objetos de valor, entidades e as regras de cada conceito do domínio, reutilizáveis por outras regras de negócio |
| Infra | `src/Infra` | Configurações de dependências externas, repositórios, integrações |
| Application | `src/Application` | Casos de uso: regras de negócio de orquestração, chamando serviços de domínio, de infraestrutura e externos |
| Presentation | `src/WebApi` (endpoints), workers, console | Apresentação: traduz a entrada para o caso de uso e o resultado para a saída |

Todo caso de uso recebe o `AuditableInfoValueObject` como parâmetro secundário, além do input, e registra logs semânticos com dados pessoais ofuscados.

Se o requisito criar uma dependência de execução (banco, fila etc.), inclua-a em `devops/docker-compose.yml`. Se criar uma nova aplicação de apresentação, ela referencia apenas `Application` e entra na solução; o Dockerfile dela copia os `.csproj` de que depende.

Compile com `dotnet build ntix.slnx`, incluindo os projetos de teste, para não entregar código que não compila. Trate os avisos `NU190x` de vulnerabilidade, inclusive de pacotes transitivos: fixe uma versão corrigida e registre na RFC da dependência que os trouxe.

## 4. Testes

Escreva os quatro níveis, seguindo [references/testing.md](references/testing.md):

- **Unitários**: `tsts/UnitTests`
- **Integrados**: `tsts/IntegratedTests`
- **Funcionais**: `tsts/FunctionalTests` (Reqnroll + Gherkin)
- **Carga**: `tsts/LoadTests` (k6)

## 4.2 Testes locais: obrigatório antes do PR

Nenhum PR com código do produto (`src/`, `tsts/`, `web/`, `data/`) é aberto ou atualizado sem antes passar, na máquina, por todas as suítes, pela skill `local-tests` (`.claude/skills/local-tests/SKILL.md`). PR só de estruturação ou refatoração do uso de IA (`.claude/`, `CLAUDE.md`, `.mcp.json`, `.ai-memory.toml` e a documentação deles) não roda os testes:

```bash
bash .claude/skills/local-tests/scripts/run-tests.sh all
```

- Rode em segundo plano e leia o resumo de cada suíte: unitários, integrados, funcionais e front. O `all` já coleta a cobertura e mostra os arquivos e linhas descobertos do que mudou.
- O hook `.claude/hooks/bash-guard.mjs` bloqueia `git push` e `gh pr create` com código alterado (`src`, `tsts`, `web`, `data`) sem um `all` verde para esse mesmo código, ou com cobertura do código alterado abaixo de 80% (o limite do quality gate do Sonar). Bloqueado, rode `all` e escreva os testes que faltam; não contorne o hook.
- Corrija toda falha antes do push. Se o erro é do código, corrija o código; se é do teste, corrija o teste. Nunca afrouxe uma asserção só para passar.
- Rode `all` de novo depois da correção, porque uma correção pode quebrar outra suíte.
- Os testes de carga (`k6 run`) não entram aqui: precisam da API no ar e dos números do usuário. A entrega diz que eles não foram executados.

## 4.3 Esteira: obrigatória antes de liberar o PR

Depois do push, acompanhe a execução da esteira do PR até o fim, pelo status do PR (`ccd_pr`) e, para ver o resultado, pela skill `pipeline-status` (`node .claude/skills/pipeline-status/scripts/ci-report.mjs <n>`), que traz só as linhas de erro e o quality gate do Sonar:

- Falha de teste: leia as linhas de erro do relatório, reproduza com `local-tests` usando o filtro do teste, corrija, rode `all` de novo e envie.
- Falha de análise estática ou de build: corrija da mesma forma, sem desligar regra nem excluir arquivo da análise sem o usuário pedir.
- O PR só é liberado para o usuário mergear com todos os checks do PR verdes. O deploy, que só roda na `main`, não conta.

## 4.1 Front

Se o requisito tiver tela em `web/` ou o usuário pedir a integração, siga a skill `frontend-integration` (`.claude/skills/frontend-integration/SKILL.md`). O `react-developer` trabalha em paralelo ao endpoint, a partir do contrato.

## 4.4 Documentação de negócio

Todo requisito ganha `docs/funcionalidades/REQ<n>-titulo.md`, no modelo de `docs/funcionalidades/README.md` (objetivo, impacto para o cliente, experiência, regras, Mermaid de sequência e de arquitetura), com a linha no índice de `docs/README.md`. É do `docs-writer`: primeira passada pelo requisito e contrato, segunda de consonância com o diff final.

Requisito que expõe ou altera endpoint, ou muda o status de uma jornada (`docs/jornadas/`: personas, status Implementada / Implementada Parcialmente / Não implementada, endpoints, funcionalidades e pontos faltantes), atualiza a jornada afetada no mesmo PR, também pelo `docs-writer`.

## 5. Entrega

Reporte de forma curta:

- o que foi implementado em cada camada e os cenários cobertos em cada nível de teste;
- as RFCs criadas e as decisões menores que você tomou;
- o resultado do build, o total de cada suíte local e o estado da esteira do PR, com o aviso de que os testes de carga não foram executados.

A seção de uso de IA da descrição do PR (entre `<!-- ai-usage:start -->` e `<!-- ai-usage:end -->`) é preenchida pelo hook `ai-usage`: não a escreva nem a apague à mão.

Commit, push e PR seguem o ciclo do `CLAUDE.md` (um trabalho, um PR), sempre depois dos testes locais (4.2), e o PR só é dado como pronto com a esteira verde (4.3).

## 6. Evolução da skill

Antes de encerrar, pergunte-se o que este requisito ensinou e acelere o próximo:

- **O usuário estipulou ou corrigiu um padrão?** Grave no ai-memory pela skill `project-memory` e, se a decisão estava em aberto no `standards.md`, tire-a da lista. Faça isso no mesmo turno, porque instrução não registrada se perde na próxima conversa.
- **O trabalho revelou uma armadilha ou um conhecimento de negócio que o código não mostra?** Grave em `gotchas/` ou `concepts/` pela mesma skill.
- **Uma instrução desta skill atrapalhou ou ficou obsoleta?** Refatore-a ou remova-a.
- **Você repetiu um trabalho mecânico já feito em outro requisito?** Transforme-o em referência, script em `scripts/` ou nova skill em `.claude/skills/`, e diga ao usuário o que criou.

Mantenha este arquivo como o fluxo geral; padrões e exemplos ficam em `references/`.
