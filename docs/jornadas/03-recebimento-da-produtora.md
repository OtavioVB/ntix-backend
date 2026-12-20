# Jornada 3: Recebimento da produtora (integrações e rotas de pagamento)

> A produtora liga a própria conta de pagamento à Ntix e escolhe por qual conta cada forma de pagamento deve passar, para o dinheiro das vendas cair direto nela.

**Status: Implementada.** A produtora cadastra e atualiza as integrações e as rotas de pagamento pelo painel, e a compra usa essas configurações. Ficam de fora a troca de chave de segurança e as formas de pagamento além do Pix.

## Por que é crítica

Sem uma conta de pagamento ligada, nenhuma venda consegue cobrar. É o pré-requisito técnico e comercial da jornada 1: o dinheiro só chega à produtora se ela estiver conectada aqui.

## Personas que compõem a jornada

- **Produtora**: cadastra a conta do fornecedor de pagamento (por exemplo, a conta AbacatePay) e escolhe qual conta usa para cada forma de pagamento. Quem faz isso é um usuário da produtora, pelo painel.
- **Plataforma**: mantém o catálogo de fornecedores (quais existem, quais formas aceitam e quais dados pedem) e guarda as credenciais de forma cifrada.

## Domínios e subdomínios

| Domínio | Subdomínio e papel na jornada |
|---|---|
| Pagamentos | Catálogo de fornecedores, integrações da produtora, rotas de pagamento (qual conta usa para cada forma), cifragem das credenciais |
| Sessão de autenticação do usuário da produtora | Garante que só um usuário da produtora mexe nas integrações dela |

## Passo a passo da experiência

1. A produtora entra no painel e abre **Integrações**.
2. Vê a lista de fornecedores disponíveis, com as formas de pagamento que cada um aceita.
3. Escolhe um fornecedor, informa as credenciais pedidas e salva. O painel mostra só o final da chave, nunca a chave inteira.
4. Pode atualizar a integração depois, sem reinformar tudo.
5. Na aba de rotas, escolhe, para cada forma de pagamento, qual integração deve cobrar. Se houver mais de uma, a Ntix usa a melhor colocada.
6. Quando a configuração está pronta, as vendas passam a ser cobradas nessa conta.

### Mensagens

| Situação | O que a produtora vê |
|---|---|
| Integração salva | A integração aparece na lista, com o fornecedor e o status. |
| Credencial inválida ou faltando | O cadastro é recusado, com a mensagem do campo que precisa ser corrigido. |
| Forma de pagamento sem integração | A compra não oferece essa forma ao comprador. |

## Sequência

```mermaid
sequenceDiagram
    autonumber
    actor Produtora
    participant Web as Painel Integrações (web)
    participant API as API Ntix
    participant DB as Banco
    participant Cof as Cofre de credenciais

    Produtora->>Web: Abre Integrações
    Web->>API: GET /api/v1/payment-providers
    Web->>API: GET /api/v1/producers/{slug}/payment-integrations
    Produtora->>Web: Informa a credencial do fornecedor
    Web->>API: POST /api/v1/producers/{slug}/payment-integrations
    API->>Cof: Cifra a credencial
    API->>DB: Grava a integração (só o final da chave fica visível)
    API-->>Web: Integração criada
    Produtora->>Web: Escolhe a integração de cada forma de pagamento
    Web->>API: PUT /api/v1/producers/{slug}/payment-routes/{paymentMethod}
    API->>DB: Grava a rota
    API-->>Web: Rota salva
```

## Visão de arquitetura

```mermaid
flowchart LR
    Produtora([Produtora]) --> Painel[Painel Integrações - web]
    Painel --> API[API Ntix]
    API --> Catalogo[Catálogo de fornecedores - mantido pela Ntix]
    API --> Integr[Integrações da produtora]
    API --> Rotas[Rotas de pagamento]
    Integr --> Cifra[Cifragem das credenciais]
    Rotas --> Ranking[Ranqueamento de integrações]
    Cifra --> DB[(Banco)]
    Integr --> DB
    Rotas --> DB
```

## Mapa de telas e endpoints

| Tela (`web/`) | Endpoint | Funcionalidade |
|---|---|---|
| Painel > Integrações (`IntegrationsPage`) | `GET /api/v1/payment-providers` | [REQ4](../../backlog/REQ4-integracoes-de-pagamento-do-produtor.md) |
| Painel > Integrações | `POST` e `GET /api/v1/producers/{slug}/payment-integrations` | [REQ4](../../backlog/REQ4-integracoes-de-pagamento-do-produtor.md) |
| Painel > Integrações > Editar | `PUT /api/v1/producers/{slug}/payment-integrations/{id}` | [REQ4](../../backlog/REQ4-integracoes-de-pagamento-do-produtor.md) |
| Painel > Integrações > Rotas | `GET /api/v1/producers/{slug}/payment-routes` | [REQ4](../../backlog/REQ4-integracoes-de-pagamento-do-produtor.md) |
| Painel > Integrações > Rotas | `PUT /api/v1/producers/{slug}/payment-routes/{paymentMethod}` | [REQ4](../../backlog/REQ4-integracoes-de-pagamento-do-produtor.md) |

## Regras de negócio

| Regra | Comportamento |
|---|---|
| Credencial secreta | Guardada de forma cifrada. Nunca volta para a tela inteira; só o final aparece. |
| Ranqueamento | Quando há mais de uma integração para a mesma forma, a Ntix escolhe a melhor colocada para cobrar. |
| Catálogo | Só a Ntix altera a lista de fornecedores e as formas que cada um aceita. |
| Acesso | Só usuários da própria produtora alteram as integrações dela. |

## Detalhes técnicos

- As credenciais são cifradas com uma chave guardada em segredo no servidor. Se essa chave for trocada ou perdida, as credenciais gravadas ficam ilegíveis e nenhuma cobrança sai até a produtora cadastrar tudo de novo.
- A rotação dessa chave ainda não existe.

## Pontos faltantes

- **Rotação da chave de cifragem**: hoje, trocar a chave deixa as credenciais antigas ilegíveis.
- **Outras formas de pagamento**: boleto e cartão aparecem no catálogo, mas não têm integração na Ntix. Só Pix funciona.
- **Teste de conexão** das credenciais com o fornecedor no momento de salvar.
- **Integração padrão da Ntix** para produtora que não configurou nada: não existe. Sem configuração, a produtora não vende.
- **Taxas, divisão do valor e repasse**: fora desta jornada (jornada 10).

## Histórico

Entregue pelo REQ4, que também preparou o ranqueamento usado pela jornada 1. Veja [REQ4](../../backlog/REQ4-integracoes-de-pagamento-do-produtor.md).
