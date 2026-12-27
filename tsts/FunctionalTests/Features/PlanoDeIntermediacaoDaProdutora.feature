# language: pt
Funcionalidade: Plano de intermediação da produtora
  Para saber desde o início qual taxa incide sobre as vendas
  Como produtora cadastrada na Ntix
  Quero ter um plano de intermediação vigente, com taxa e prazo definidos

  Cenário: Produtora recém-cadastrada nasce com o plano padrão
    Quando cadastro a produtora "Ação Eventos & Shows" com o e-mail "contato@acao.com" e o administrador "Maria da Silva"
    Então a produtora é cadastrada aguardando o envio para aprovação
    E a produtora tem um plano de intermediação
    E a taxa do plano é de 6% sobre todas as compras
    E o plano começa no dia do cadastro e vale por 365 dias

  Cenário: O plano não tem faixas
    Quando cadastro a produtora "Ação Eventos & Shows" com o e-mail "contato@acao.com" e o administrador "Maria da Silva"
    Então o plano tem uma única taxa, sem limite de valor

  Cenário: E-mail já cadastrado não cria outro plano
    Dado que já existe a produtora "Ação Eventos & Shows" com o e-mail "contato@acao.com"
    Quando cadastro a produtora "Outra Produtora" com o e-mail "CONTATO@acao.com" e o administrador "Joana Souza"
    Então nenhum plano de intermediação é criado a mais
    E sou avisado de que "Já existe um cadastro de produtora com o e-mail informado."

  Cenário: Falha ao criar o plano desfaz o cadastro
    Dado que a gravação do plano de intermediação falha
    Quando cadastro a produtora "Ação Eventos & Shows" com o e-mail "contato@acao.com" e o administrador "Maria da Silva"
    Então a produtora não fica gravada
    E o administrador não fica gravado

  Cenário: A administradora consulta o plano vigente da própria produtora
    Dado que já existe a produtora "Ação Eventos & Shows" com o e-mail "contato@acao.com"
    E que estou conectada como administradora da produtora "Ação Eventos & Shows"
    Quando consulto o plano de intermediação da produtora "Ação Eventos & Shows"
    Então vejo a taxa de 6% sobre todas as compras
    E vejo que o plano começou no dia do cadastro e vale por 365 dias
    E vejo que ainda faltam 365 dias para o fim do plano

  Cenário: Consulta do plano sem sessão é recusada
    Dado que já existe a produtora "Ação Eventos & Shows" com o e-mail "contato@acao.com"
    Quando consulto o plano de intermediação da produtora "Ação Eventos & Shows" sem estar conectada
    Então a consulta é recusada por falta de sessão

  Cenário: Administradora não consulta o plano de outra produtora
    Dado que já existe a produtora "Ação Eventos & Shows" com o e-mail "contato@acao.com"
    E que já existe a produtora "Outra Produtora" com o e-mail "outra@produtora.com"
    E que estou conectada como administradora da produtora "Ação Eventos & Shows"
    Quando consulto o plano de intermediação da produtora "Outra Produtora"
    Então o acesso ao plano de outra produtora é proibido

  Cenário: Produtora sem plano vigente é avisada
    Dado que já existe a produtora "Ação Eventos & Shows" com o e-mail "contato@acao.com"
    E que o plano de intermediação da produtora "Ação Eventos & Shows" venceu
    E que estou conectada como administradora da produtora "Ação Eventos & Shows"
    Quando consulto o plano de intermediação da produtora "Ação Eventos & Shows"
    Então sou avisada de que não há plano de intermediação vigente
