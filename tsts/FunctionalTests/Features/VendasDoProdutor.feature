# language: pt
Funcionalidade: Consulta paginada de vendas do produtor
  Para localizar uma venda e conferir o que cada comprador pagou
  Como produtora de eventos
  Quero ver os pedidos pagos da minha produtora, filtrar pelo número do pedido e paginar a lista

  Contexto:
    Dado a produtora "Maré Cultural" com o evento "Festival Horizonte"
    E o pedido "NX7K2QH9MP" pago de Marina com 3 ingressos a R$ 130,00
    E o pedido "NXJQAB7Z3M" pago de João de outra produtora

  Cenário: Listar vendas da produtora
    Quando o usuário da "Maré Cultural" lista as vendas
    Então vê "NX7K2QH9MP" com valor unitário R$ 130,00 e total R$ 390,00
    E o cabeçalho "X-Total-Items" é 1
    E não vê "NXJQAB7Z3M"

  Cenário: Buscar pelo número do pedido
    Quando o usuário lista as vendas com o número de pedido "NX7K"
    Então vê só "NX7K2QH9MP"

  Cenário: Paginação
    Quando o usuário lista as vendas com 1 venda por página
    Então recebe 1 venda
    E o cabeçalho "X-Total-Pages" é 1

  Cenário: Filtro inválido
    Quando o usuário lista as vendas com 100 vendas por página
    Então é avisado de que o filtro de vendas é inválido

  Cenário: Venda de outra produtora
    Quando um usuário da "Outra Produtora" lista as vendas da "Maré Cultural"
    Então o acesso é negado

  Cenário: Pedido de outra produtora não aparece
    Quando o usuário da "Maré Cultural" busca o pedido "NXJQAB7Z3M"
    Então a lista de vendas vem vazia
    E o cabeçalho "X-Total-Items" é 0

  Cenário: Sem login
    Quando a lista de vendas é pedida sem login
    Então é pedido o login
