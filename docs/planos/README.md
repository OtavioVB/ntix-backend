# Planos de trabalho

Cada trabalho aprovado tem um plano aqui, com o identificador `RQ<NNNN>` e o título do PR.

## Numeração

- `RQ` seguido de **quatro dígitos** incrementais: `RQ0001`, `RQ0002`, e assim por diante. O número é o próximo livre; nunca se reaproveita.
- O arquivo é `docs/planos/RQ<NNNN>-<slug-do-titulo>.md`, e a branch do trabalho é `feat/rq<nnnn>-<slug>` (o hook usa o `rq<NNNN>` da branch para achar o plano).
- O título do PR é `RQ#<NNNN> <Título>`.

Esta numeração é separada da de `backlog/` (`REQ<n>`), que é o requisito de negócio. Um plano `RQ` pode implementar um ou mais requisitos.

## Conteúdo

- **Resumo do plano aprovado**: objetivo, escopo, o que fica fora e a ordem das entregas.
- **Uso de IA**: seção gerada pelo hook `ai-usage` (modo `stop`) ao fim de cada turno, no mesmo formato da descrição do PR: sessões, modelos, tokens e custo estimado. Não edite à mão entre os marcadores `<!-- ai-usage:start -->` e `<!-- ai-usage:end -->`.

## Como o plano é criado

Quem cria o arquivo é o `harness-optimizer`, a pedido do supervisor, com o plano já aprovado pelo usuário. O hook só atualiza a seção de uso de IA; sem arquivo para a branch, ele não cria nada.
