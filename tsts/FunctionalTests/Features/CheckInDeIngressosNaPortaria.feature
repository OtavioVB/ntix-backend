# language: pt
Funcionalidade: Check-in de ingressos na portaria
  Para confirmar a entrada de cada participante no dia do evento
  Como equipe da produtora na portaria
  Quero validar o ingresso lido na porta e ver quem é o dono dele

  Contexto:
    Dado a produtora "Maré Portaria" com o evento "Noite Horizonte" em andamento
    E o pedido "PRTNX7K2QH" pago de Maria com 2 ingressos

  Cenário: Entrada liberada mostra o dono do ingresso
    Quando a portaria da "Maré Portaria" valida o primeiro ingresso do pedido "PRTNX7K2QH"
    Então a entrada é liberada para "Maria da Silva"
    E o ingresso fica como utilizado
    E fica registrada a entrada com quem validou

  Cenário: Entrada liberada sem dados do aparelho
    Quando a portaria da "Maré Portaria" valida o primeiro ingresso do pedido "PRTNX7K2QH" sem dados do aparelho
    Então a entrada é liberada para "Maria da Silva"

  Cenário: Ingresso já utilizado não entra de novo
    Dado que o primeiro ingresso do pedido "PRTNX7K2QH" já entrou
    Quando a portaria da "Maré Portaria" valida o primeiro ingresso do pedido "PRTNX7K2QH"
    Então a entrada é recusada porque o ingresso já foi utilizado
    E a recusa mostra quando entrou e quem validou

  Cenário: Ingresso de outro evento da mesma produtora é recusado
    Dado o evento "Festival Antigo" da "Maré Portaria" com o pedido "PRTOUT0001" pago de Paulo
    Quando a portaria da "Maré Portaria" valida o ingresso do pedido "PRTOUT0001" no evento "Noite Horizonte"
    Então a entrada é recusada porque o ingresso é do evento "Festival Antigo"

  Cenário: Evento que ainda não começou recusa a entrada
    Dado que o evento "Noite Horizonte" começa amanhã
    Quando a portaria da "Maré Portaria" valida o primeiro ingresso do pedido "PRTNX7K2QH"
    Então a entrada é recusada porque o evento ainda não começou

  Cenário: Evento encerrado recusa a entrada
    Dado que o evento "Noite Horizonte" já terminou
    Quando a portaria da "Maré Portaria" valida o primeiro ingresso do pedido "PRTNX7K2QH"
    Então a entrada é recusada porque o evento já foi encerrado

  Cenário: Evento em rascunho recusa a entrada
    Dado que o evento "Noite Horizonte" está em rascunho
    Quando a portaria da "Maré Portaria" valida o primeiro ingresso do pedido "PRTNX7K2QH"
    Então a entrada é recusada porque o evento não está publicado

  Cenário: Ingresso de outra produtora não é encontrado
    Dado a produtora "Outra Portaria" com o evento "Show Vizinho" em andamento
    E o pedido "PRTOTH0001" pago de João
    Quando a portaria da "Maré Portaria" valida o ingresso do pedido "PRTOTH0001"
    Então a entrada é recusada porque o ingresso não pertence à produtora

  Cenário: Resumo da portaria mostra emitidos e entradas
    Dado que o primeiro ingresso do pedido "PRTNX7K2QH" já entrou
    Quando a portaria da "Maré Portaria" consulta o resumo do evento "Noite Horizonte"
    Então vê 2 ingressos emitidos e 1 entrada

  Cenário: Entrada liberada sem a localização de quem lê
    Quando a portaria da "Maré Portaria" valida o primeiro ingresso do pedido "PRTNX7K2QH" sem a localização de quem lê
    Então a entrada é liberada para "Maria da Silva"
    E a entrada fica registrada sem localização

  Cenário: Entrada liberada registra a localização de quem leu
    Quando a portaria da "Maré Portaria" valida o primeiro ingresso do pedido "PRTNX7K2QH" com a localização de quem lê
    Então a entrada é liberada para "Maria da Silva"
    E a entrada fica registrada com a localização de quem leu

  Cenário: Recusa de ingresso já utilizado fica registrada na portaria
    Dado que o primeiro ingresso do pedido "PRTNX7K2QH" já entrou
    Quando a portaria da "Maré Portaria" valida o primeiro ingresso do pedido "PRTNX7K2QH"
    Então a entrada é recusada porque o ingresso já foi utilizado
    E a recusa fica registrada na portaria

  Cenário: Código com caractere de controle é recusado e não fica registrado
    Quando a portaria da "Maré Portaria" valida o primeiro ingresso do pedido "PRTNX7K2QH" com caractere de controle no código
    Então a entrada é recusada porque o código do ingresso não é válido
    E o código lido não fica registrado na portaria

  Cenário: Leitura grande demais é recusada
    Quando a portaria da "Maré Portaria" envia uma leitura de 5 KB para o primeiro ingresso do pedido "PRTNX7K2QH"
    Então a leitura é recusada por ser grande demais
