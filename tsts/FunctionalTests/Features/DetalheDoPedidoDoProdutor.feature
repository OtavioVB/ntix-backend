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

  Cenário: Pedido pago aparece como pago
    Quando o usuário da "Maré Cultural" abre o pedido "NX7K2QH9MP"
    Então vê o pedido como "Pago" em verde

  Cenário: Canal da venda aparece com o nome da plataforma
    Quando o usuário da "Maré Cultural" abre o pedido "NX7K2QH9MP"
    Então vê o canal da venda como "Hub da Plataforma"

  Cenário: Bloco financeiro não cobra taxa nesta versão
    Quando o usuário da "Maré Cultural" abre o pedido "NX7K2QH9MP"
    Então vê o financeiro com subtotal R$ 390,00, taxas de R$ 0,00 e líquido R$ 390,00

  Cenário: Situação financeira aparece como não disponível
    Quando o usuário da "Maré Cultural" abre o pedido "NX7K2QH9MP"
    Então vê a situação financeira como "Não disponível" em vermelho

  Cenário: Pagamento mostra o método e a situação
    Quando o usuário da "Maré Cultural" abre o pedido "NX7K2QH9MP"
    Então vê o pagamento do pedido "NX7K2QH9MP" feito com "Pix" e "Pago"

  Cenário: Integração mostra o fornecedor e o nome dado pelo produtor
    Quando o usuário da "Maré Cultural" abre o pedido "NX7K2QH9MP"
    Então vê a integração do pagamento com código "ABACATEPAY", fornecedor "AbacatePay" e nome "Conta principal"

  Cenário: Ingressos vendidos aparecem com o código e o identificador de cada um
    Quando o usuário da "Maré Cultural" abre o pedido "NX7K2QH9MP"
    Então vê os 3 ingressos do pedido "NX7K2QH9MP" com código e identificador

  Cenário: Detalhe aponta para o evento do pedido pelo identificador
    Quando o usuário da "Maré Cultural" abre o pedido "NX7K2QH9MP"
    Então vê o pedido ligado ao evento do produtor pelo identificador

  Cenário: Venda de outra produtora é negada
    Quando um usuário da "Outra Produtora" abre o pedido "NX7K2QH9MP" da "Maré Cultural"
    Então o acesso é negado

  Cenário: Pedido de outra produtora não é encontrado
    Quando o usuário da "Maré Cultural" abre o pedido "NXJQAB7Z3M"
    Então o pedido não é encontrado
    E é avisado de que o pedido não foi encontrado

  Cenário: Código de pedido com formato inválido é recusado
    Quando o usuário da "Maré Cultural" abre o pedido "NX7K!"
    Então é avisado de que o código do pedido é inválido
