# REQ16 - Ambiente de Demonstração

- **Status**: Em implementação
- **Área**: plataforma / comercial (gateway, `web/`, implantação)
- **Depende de**: REQ15 (produção sem demonstração, `VITE_DEMO` em `web/src/api/mode.ts`)

## Objetivo de Negócio

**O que entrega**: `https://demo.ntix.com.br`, a vitrine, a compra e o painel do produtor com dados fictícios, publicados a cada deploy da `main` junto com o site real, num endereço próprio e claramente identificado como demonstração.

**Para quem**: o comercial e a operação Ntix, que mostram a plataforma a produtores interessados; o produtor, que experimenta o painel antes de se cadastrar.

**O que impacta**:
- **Venda**: a demonstração é o argumento de venda da Ntix (REQ14). O REQ15 a tirou de `ntix.com.br` para o domínio não parecer loja falsa; sem um endereço novo, o comercial fica sem ela.
- **Reputação**: separa o que é fictício do que é real, sem voltar a pôr eventos inventados no domínio público.

**Por que é positivo**: o produtor vê a plataforma completa, com vendas e gráficos, sem depender de um evento real cadastrado, e o domínio público continua só com dados reais.

## Problema de Negócio

Depois do REQ15, o build de produção ignora `?api=demo` e sempre usa a API real. A demonstração só roda na máquina do desenvolvedor (`npm run dev`), o que não serve para uma reunião comercial nem para enviar um link a um produtor.

## Riscos

### Da ausência
- **Comercial sem vitrine**. *Impacto*: demonstração depende de evento real ou de um dev rodando local. *Mitigação*: este requisito.

### De negócio no requisito
- **Comprador confundir a demonstração com a loja real** e tentar comprar. *Impacto*: frustração, reclamação. *Mitigação*: faixa fixa em toda página (RN3); nenhuma chamada à API real (RN2); o PIX exibido é fictício.
- **Reputação do domínio pai**. Filtros avaliam subdomínios e podem herdar o veredito para `ntix.com.br`. *Impacto*: voltar ao bloqueio do REQ15. *Mitigação*: `noindex` (RN4), faixa explícita, sem coleta real de dados (RN2), mesmos cabeçalhos de segurança do site real (RN5). Se `grayware-check` ou um filtro acusar o subdomínio, a demonstração sai do ar até a correção.

### De tecnologia no requisito
- **Build duplicado no deploy**. *Impacto*: deploy do front alguns segundos mais lento. *Mitigação*: os dois builds rodam em sequência no mesmo `npm ci`.
- **Certificado**. Um nome novo no certificado exige reemissão. *Mitigação*: `apply-gateway.sh` já reemite (`--expand`) quando um domínio de `CERT_DOMAINS` não está coberto, com o DNS apontado (feito pelo usuário).

## Implementação de Tecnologia

### Contrato
Sem endpoint novo. Endereço novo `https://demo.ntix.com.br` (DNS já aponta para a VPS).

### Regras de negócio e validações
- **RN1** — O deploy do front gera dois builds: o de produção (`/var/www/ntix-web`) e o de demonstração com `VITE_DEMO=true` (`/var/www/ntix-demo`), cada um trocado de uma vez.
- **RN2** — O build de demonstração usa sempre o modo `demo`: `?api=real` é ignorado, e nenhuma requisição vai para `api.ntix.com.br` (CSP `connect-src 'self'`).
- **RN3** — Toda página da demonstração mostra uma faixa fixa: "Ambiente de demonstração: eventos, pedidos e pagamentos são fictícios. Nada aqui é vendido.", com link para `https://ntix.com.br`.
- **RN4** — A demonstração não é indexada: cabeçalho `X-Robots-Tag: noindex, nofollow` e `robots.txt` com `Disallow: /`.
- **RN5** — Mesmos cabeçalhos de segurança do site real (`gateway/snippets/security-headers.inc`), com `connect-src 'self'`.
- **RN6** — `demo.ntix.com.br` entra no certificado (`CERT_DOMAINS` de `devops/vps/apply-gateway.sh`) e na verificação pós-deploy da esteira.

### Camadas
- **Domain, Application, Infra, WebApi**: sem mudança.
- **Front**: `mode.ts` (demonstração forçada no build com `VITE_DEMO=true`), faixa `DemoBanner` no `App`.
- **Gateway**: `gateway/ntix-demo.conf`, `gateway/snippets/demo-headers.inc`.
- **DevOps**: `deploy-web.sh` (segundo build), `apply-gateway.sh` (certificado), `.github/workflows/github-workflows.yml` (verificação).

### Observabilidade
Nenhuma métrica nova; a demonstração não chama a API.

### Testes
- **Unitário (Vitest)**: modo forçado em produção (real) e no build de demonstração (demo); faixa só aparece no build de demonstração.
- **Integrado, funcional, carga**: não se aplicam.

### Dependências
Nenhuma nova.

### Fora do escopo
- Dados de demonstração editáveis pelo comercial.
- Demonstração da API (Swagger com dados fictícios).

## Critérios de Aceite

```gherkin
Funcionalidade: Ambiente de demonstração

  Cenário: Demonstração publicada
    Quando eu acesso "https://demo.ntix.com.br"
    Então vejo eventos fictícios e a faixa "Ambiente de demonstração"

  Cenário: Sem API real
    Dado que estou em "https://demo.ntix.com.br/?api=real"
    Então o modo continua "demo"
    E nenhuma requisição vai para "api.ntix.com.br"

  Cenário: Fora dos buscadores
    Quando eu peço "https://demo.ntix.com.br/robots.txt"
    Então recebo "Disallow: /"
    E toda resposta tem "X-Robots-Tag: noindex, nofollow"

  Cenário: Produção intacta
    Quando eu acesso "https://ntix.com.br"
    Então não vejo a faixa nem dados fictícios
```

## Decisões em aberto

1. **Link para a demonstração no site real** (ex.: "Veja a demonstração" na página de produtores)? Provisório: não, para não misturar fictício e real no domínio público; o comercial envia o link.
