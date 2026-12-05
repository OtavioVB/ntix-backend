# language: pt
Funcionalidade: Ingresso emitido para o produtor
  Para conferir a entrada de um participante no evento
  Como produtora de eventos
  Quero abrir um ingresso vendido da minha produtora e ver a situação e o comprador

  Contexto:
    Dado a produtora "Maré Cultural" com o evento "Festival Horizonte"
    E o pedido "NX7K2QH9MP" pago de Marina com 3 ingressos a R$ 130,00
    E o pedido "NXJQAB7Z3M" pago de João de outra produtora

  Cenário: Ver um ingresso válido da própria produtora
    Quando o usuário da "Maré Cultural" abre o ingresso número 1 do pedido "NX7K2QH9MP"
    Então vê o ingresso como "Válido" em verde
    E vê o comprador do ingresso do pedido "NX7K2QH9MP" com e-mail completo e CPF ofuscado

  Cenário: Ingresso aponta para o evento do produtor pelo identificador
    Quando o usuário da "Maré Cultural" abre o ingresso número 1 do pedido "NX7K2QH9MP"
    Então vê o ingresso ligado ao evento do produtor pelo identificador

  Cenário: Ingresso já utilizado aparece como utilizado
    Dado que o ingresso número 1 do pedido "NX7K2QH9MP" já foi utilizado
    Quando o usuário da "Maré Cultural" abre o ingresso número 1 do pedido "NX7K2QH9MP"
    Então vê o ingresso como "Utilizado" em cinza

  Cenário: Ingresso de outra produtora não é encontrado
    Quando o usuário da "Maré Cultural" abre o ingresso número 1 do pedido "NXJQAB7Z3M"
    Então o ingresso não é encontrado
    E é avisado de que o ingresso não foi encontrado

  Cenário: Código de ingresso com formato inválido é recusado
    Quando o usuário da "Maré Cultural" abre o ingresso "abc"
    Então é avisado de que o identificador do ingresso é inválido
