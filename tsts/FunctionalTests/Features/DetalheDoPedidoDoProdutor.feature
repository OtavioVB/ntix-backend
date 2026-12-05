# language: pt
Funcionalidade: Detalhe do pedido pago do produtor
  Para conferir uma venda com o comprador, os ingressos e o pagamento
  Como produtora de eventos
  Quero abrir um pedido pago da minha produtora e ver os dados do comprador

  Contexto:
    Dado a produtora "Maré Cultural" com o evento "Festival Horizonte"
    E o pedido "NX7K2QH9MP" pago de Marina com 3 ingressos a R$ 130,00
    E o pedido "NXJQAB7Z3M" pago de João de outra produtora

  Cenário: Ver o pedido da própria produtora
    Quando o usuário da "Maré Cultural" abre o pedido "NX7K2QH9MP"
    Então vê o detalhe do pedido "NX7K2QH9MP" com 3 ingressos e total R$ 390,00
    E vê os dados do comprador do pedido "NX7K2QH9MP"

  Cenário: CPF completo nunca aparece
    Quando o usuário da "Maré Cultural" abre o pedido "NX7K2QH9MP"
    Então o CPF completo do comprador do pedido "NX7K2QH9MP" não aparece na resposta

  Cenário: Venda de outra produtora é negada
    Quando um usuário da "Outra Produtora" abre o pedido "NX7K2QH9MP" da "Maré Cultural"
    Então o acesso é negado

  Cenário: Pedido de outra produtora não é encontrado
    Quando o usuário da "Maré Cultural" abre o pedido "NXJQAB7Z3M"
    Então o pedido não é encontrado
