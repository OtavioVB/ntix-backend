# REQ15 - Reputação do Domínio e Classificação como Grayware

- **Status**: Em implementação
- **Área**: plataforma / segurança e conformidade (gateway, `web/`, DNS)
- **Depende de**: nenhum (toca o que REQ11 e REQ12 entregaram na vitrine e no login do cliente)

## Objetivo de Negócio

**O que entrega**: `https://ntix.com.br` e seus subdomínios deixam de ser classificados como *grayware* (aplicação potencialmente indesejada, "suspeito", "PUP", "risky") por antivírus, filtros de navegação, proxies corporativos e serviços de reputação, e passam a ter uma verificação contínua e determinística que avisa antes de um motor de reputação reclassificar o domínio.

**Para quem**: o comprador (que hoje pode ver um alerta ou ter a página bloqueada pelo antivírus), a produtora (que divulga o link do evento) e a operação Ntix (que responde pela marca).

**O que impacta**:
- **Receita**: link bloqueado ou com alerta é compra que não acontece. Em venda de ingresso, o tráfego vem de link compartilhado (WhatsApp, Instagram); um alerta no primeiro clique mata a conversão.
- **Parceiros**: produtora que recebe reclamação de "site suspeito" troca de plataforma.
- **Pagamento**: provedores de pagamento e adquirentes consultam reputação de domínio; classificação ruim pode travar credenciamento.
- **E-mail**: domínio de baixa reputação leva os e-mails transacionais (pedido, ingresso) ao spam.

**Por que é positivo**: confiança é o produto de uma ticketeira. A correção é barata (configuração de gateway, conteúdo público e DNS) frente ao custo de cada venda perdida por alerta.

## Problema de Negócio

"Grayware" não é um vírus encontrado no site: é um **veredito heurístico de reputação**. Motores como os da VirusTotal, Google Safe Browsing, Microsoft SmartScreen, Kaspersky, ESET, Fortinet e Bitdefender somam sinais fracos (domínio novo, conteúdo que imita uma loja sem identificação, coleta de credencial e pagamento, configuração frouxa) e, passado um limiar, rotulam o domínio. Não há um alarme único a desligar: é preciso tirar os sinais.

A investigação feita em 2026-11-28 (`curl` no domínio, leitura de `gateway/` e `web/`) encontrou estes sinais, em ordem de peso provável:

| # | Sinal encontrado | Por que pesa para um motor de reputação |
|---|---|---|
| S1 | **Vitrine em demonstração por padrão** (`web/src/api/mode.ts`: sem `?api=real`, o modo é `demo`). O público vê eventos fictícios, carrinho, checkout com PIX e formulários de login e cadastro que "funcionam" sem backend. | É exatamente o desenho de um **golpe de ingresso falso** ou kit de phishing: loja com produtos inventados que coleta e-mail, senha e leva a um pagamento. Os rastreadores não usam `?api=real`. |
| S2 | **Comportamento muda por parâmetro escondido** (`?api=demo` / `?api=real`, guardado em `sessionStorage`). | Conteúdo diferente para quem conhece a chave é a definição de *cloaking*, sinal clássico de site malicioso. |
| S3 | **HTML vazio sem JavaScript**: `<div id="root"></div>`, título só "Ntix", sem `meta description`, sem conteúdo indexável. | O rastreador sem JS vê uma página em branco que carrega um bundle minificado: perfil comum de página de *redirect* ou *dropper*. Nada identifica o negócio. |
| S4 | **Soft-404 em todo caminho**: `try_files ... /index.html` devolve **200 `text/html`** para `/robots.txt`, `/sitemap.xml`, `/.well-known/security.txt`, `/favicon.ico` e qualquer URL inventada. | Site que responde 200 para tudo parece gerado ou estacionado; robôs não acham `robots.txt` nem `security.txt` válidos; impossibilita reporte de vulnerabilidade. |
| S5 | **Sem identificação legal**: nenhuma página de termos de uso, política de privacidade (LGPD), razão social, CNPJ, endereço ou canal de contato. | Loja que cobra sem dizer quem é: sinal forte em motores de fraude e exigido pelo Código de Defesa do Consumidor (Decreto 7.962/2013) e pela LGPD. |
| S6 | **Cabeçalhos de segurança ausentes**: só há HSTS. Faltam `Content-Security-Policy`, `X-Content-Type-Options`, `X-Frame-Options`/`frame-ancestors`, `Referrer-Policy`, `Permissions-Policy`. HSTS sem `includeSubDomains`. | Scanners (Mozilla Observatory, securityheaders.com, motores de URL) dão nota baixa; sem `frame-ancestors` o site pode ser emoldurado por terceiros para *clickjacking*. |
| S7 | **Versão do servidor exposta**: `Server: nginx/1.18.0 (Ubuntu)`, versão antiga com CVEs públicas. | Banner de software desatualizado entra no score de risco e facilita reconhecimento. |
| S8 | **Superfície administrativa pública**: `database.ntix.com.br` (pgAdmin) responde 403 na internet e está no certificado, logo nos logs públicos de Certificate Transparency. | Painel de banco num subdomínio público é marcado por scanners de exposição; o 403 confirma que existe. |
| S9 | **Domínio jovem com certificado DV gratuito** (Let's Encrypt, emitido em 2026-11-21) e **sem SPF, DKIM e DMARC** no DNS. | Idade do domínio e ausência de autenticação de e-mail são entradas diretas dos modelos de reputação; qualquer um pode enviar e-mail "da Ntix". |
| S10 | **Login e cadastro em subdomínio separado** (`produtores.ntix.com.br`) servido pelo mesmo SPA, também em demonstração por padrão. | Formulário de credencial em página sem conteúdo institucional reforça S1. |

Hipótese principal: **S1 + S2 + S5** fazem o domínio parecer uma loja falsa; **S3, S4, S6–S9** baixam a nota geral e empurram o veredito para o limiar de "grayware/suspeito".

**Onde foi acusado (relato do usuário, 2026-11-28)**: o filtro de conteúdo da rede Wi-Fi de uma faculdade bloqueava `https://ntix.com.br` para todos os usuários da rede. Filtros de rede institucionais (FortiGuard/Fortinet, Palo Alto, Cisco Umbrella, Sophos, Check Point) bloqueiam por **categoria** e costumam negar por padrão "Newly Registered Domain", "Newly Observed Domain", "Uncategorized" e "Suspicious/Grayware". Um domínio de dias (S9) cai aí antes de qualquer outro sinal. Por isso, além de tirar os sinais, o requisito exige **pedir a categorização** do domínio a cada fornecedor (RN11): é o que destrava a rede da faculdade.

## Riscos

### Da ausência
- **Bloqueio crescente**: motores compartilham listas; um veredito vira vários. *Impacto*: queda de conversão e de e-mails entregues. *Mitigação*: este requisito, com a verificação contínua (RN9).
- **Golpe real em nome da Ntix**: sem DMARC e com uma vitrine de demonstração idêntica à real, um golpista copia o front e envia e-mail como `@ntix.com.br`. *Impacto*: fraude contra compradores e dano à marca. *Mitigação*: RN6 e RN7.

### De negócio no requisito
- **A demonstração deixa de ser o argumento de venda no endereço público**. *Impacto*: o comercial perde a vitrine fictícia. *Mitigação*: a demonstração continua em endereço próprio e identificado (RN1 de Decisões em aberto), com faixa fixa "Ambiente de demonstração — nada aqui é vendido".
- **Texto legal incorreto** (termos, privacidade). *Impacto*: risco jurídico. *Mitigação*: o conteúdo é fornecido e aprovado pelo usuário; a IA só estrutura as páginas.

### De tecnologia no requisito
- **CSP quebrar o front** (script inline do tema em `web/index.html`, fontes, `wa.me`). *Impacto*: tela branca. *Mitigação*: CSP primeiro em `Content-Security-Policy-Report-Only`, um ciclo de validação, depois aplicada; o script inline vai para arquivo ou recebe *hash*.
- **HSTS `includeSubDomains`/`preload`** é difícil de desfazer. *Impacto*: subdomínio sem HTTPS fica inacessível. *Mitigação*: todos os subdomínios já têm TLS; `preload` fica fora do escopo.
- **Pedido de revisão negado** pelo motor. *Impacto*: veredito permanece. *Mitigação*: só pedir revisão depois que a verificação (RN9) estiver verde.

## Implementação de Tecnologia

### Contrato
Não há endpoint novo na WebApi. As mudanças são de gateway (`gateway/*.conf`), conteúdo estático do front (`web/`) e DNS. A API (`api.ntix.com.br`) recebe os mesmos cabeçalhos de segurança aplicáveis a JSON.

### Regras de negócio e validações
- **RN1 — Diagnóstico registrado.** Antes de corrigir, consultar e registrar em `docs/seguranca/reputacao-do-dominio.md` o veredito de cada serviço: VirusTotal (aba *Detection* e *Details* da URL e do domínio), Google Safe Browsing (Transparency Report), Microsoft SmartScreen, urlscan.io, Sucuri SiteCheck, Mozilla Observatory e securityheaders.com, com data, motor e rótulo.
- **RN2 — Demonstração fora do domínio público.** `ntix.com.br` e `produtores.ntix.com.br` usam a API real por padrão (`getApiMode` retorna `real` quando não há parâmetro). A demonstração só existe em endereço próprio e identificado, com faixa fixa e `noindex`, e nunca coleta credencial nem gera cobrança.
- **RN3 — Sem conteúdo condicionado a parâmetro oculto em produção.** O parâmetro `?api=` não troca o comportamento no build de produção.
- **RN4 — Identificação da empresa.** Rodapé em toda página pública com razão social, CNPJ, contato e links para `/termos`, `/privacidade` e `/contato`; as três páginas existem e respondem 200.
- **RN5 — Conteúdo sem JavaScript.** `web/index.html` tem `title` descritivo, `meta description`, Open Graph e um bloco `<noscript>` com a descrição do negócio e os links legais.
- **RN6 — Arquivos públicos reais.** `robots.txt`, `sitemap.xml`, `/.well-known/security.txt` (RFC 9116, com `Contact` e `Expires`) e `favicon.ico` existem em `web/public/` e respondem com o `Content-Type` certo; caminho inexistente que não é rota do SPA responde 404.
- **RN7 — Autenticação de e-mail.** Registros SPF (`v=spf1 ... -all`), DKIM do provedor de envio e DMARC (`p=quarantine` evoluindo para `p=reject`, com `rua`).
- **RN8 — Cabeçalhos e banner.** Em todos os `server` de `gateway/`: `server_tokens off`; `Strict-Transport-Security "max-age=31536000; includeSubDomains"`; `X-Content-Type-Options nosniff`; `Referrer-Policy strict-origin-when-cross-origin`; `Permissions-Policy` negando câmera, microfone e geolocalização; `Content-Security-Policy` com `default-src 'self'`, `frame-ancestors 'none'`, `object-src 'none'`, `base-uri 'self'` e as origens realmente usadas (`api.ntix.com.br`). Os cabeçalhos ficam num `include` (`gateway/security-headers.conf`) repetido por `location`, porque `add_header` na `location` descarta os herdados.
- **RN9 — Superfície administrativa fechada.** `database.ntix.com.br` sai do DNS público e do certificado; o pgAdmin passa a ser acessado por túnel SSH ou VPN. Nginx do servidor atualizado para versão suportada.
- **RN10 — Verificação contínua.** A esteira roda o script `.claude/skills/grayware-check/scripts/check.sh` contra produção depois do deploy e falha se algum sinal S1–S9 verificável por HTTP/DNS voltar.
- **RN11 — Categorização e pedido de revisão.** Com RN2–RN8 entregues em produção e a verificação verde, pedir a categorização de `ntix.com.br` e `produtores.ntix.com.br` como "Business" / "Entertainment" / "Shopping" nos filtros de rede (FortiGuard Web Filter *Request a review*, Palo Alto *Test A Site*, Cisco Talos *Reputation Center*, Cisco Umbrella, Sophos, Check Point *URL Categorization*), e a reclassificação a cada motor que acusou (VirusTotal: contato do fornecedor; Google Search Console > Problemas de segurança; Microsoft *Report a site*). Registrar data e protocolo em `docs/seguranca/reputacao-do-dominio.md`. Se a TI da faculdade informar o fornecedor do filtro, ele é o primeiro.

### Camadas
- **Domain, Application, Infra**: sem mudança.
- **Presentation (WebApi)**: só cabeçalhos via gateway; nada em `src/`.
- **Front (`web/`)**: `mode.ts` (padrão `real`, RN2/RN3), páginas `/termos`, `/privacidade`, `/contato`, rodapé (RN4), `index.html` (RN5), `public/` (RN6). Segue a skill `frontend-integration`.
- **Gateway (`gateway/`)**: `security-headers.conf`, `server_tokens off`, `location` exatas para arquivos públicos antes do `try_files` do SPA (RN6, RN8).
- **DevOps**: `devops/vps/apply-gateway.sh` remove `database` do certificado; DNS com SPF/DKIM/DMARC (manual, pelo usuário).

### Configuração e implantação
- Build de produção do front sem modo demonstração; endereço da demonstração definido pelo usuário.
- CSP entra como `Report-Only` em um deploy e como bloqueante no seguinte.

### Observabilidade
- Violações de CSP reportadas (`report-to`) contadas por diretiva.
- O relatório de `check.sh` sai enxuto: uma linha por sinal, `OK` ou `FALHA`.

### Testes
- **Unitário (Vitest)**: `getApiMode` retorna `real` sem parâmetro no build de produção; rodapé renderiza os links legais.
- **Integrado/funcional**: não se aplica à WebApi; o `check.sh` cobre o gateway contra o ambiente.
- **Carga (k6)**: não se aplica.

### Dependências
Nenhuma nova. O `check.sh` usa `curl`, `openssl` e `nslookup`/`dig`, já presentes na esteira e na máquina.

### Fora do escopo
- HSTS `preload`, certificado EV/OV, WAF ou CDN pago.
- Redação jurídica dos termos e da política (o usuário fornece).

## Critérios de Aceite

```gherkin
Funcionalidade: Reputação do domínio ntix.com.br

  Cenário: A vitrine pública usa dados reais
    Dado que um visitante acessa "https://ntix.com.br" sem parâmetros
    Então nenhum evento fictício é exibido
    E nenhum formulário de login ou pagamento funciona sem a API

  Cenário: Arquivos públicos existem
    Quando eu peço "/robots.txt", "/sitemap.xml" e "/.well-known/security.txt"
    Então cada um responde 200 com Content-Type de texto ou XML
    E "/caminho-que-nao-existe.txt" responde 404

  Cenário: Cabeçalhos de segurança
    Quando eu peço "https://ntix.com.br/"
    Então a resposta tem Content-Security-Policy, X-Content-Type-Options, Referrer-Policy e Permissions-Policy
    E o cabeçalho Server não informa a versão do nginx

  Cenário: Identificação da empresa
    Quando eu acesso qualquer página pública
    Então o rodapé mostra razão social, CNPJ e links para termos, privacidade e contato

  Cenário: Superfície administrativa
    Quando eu resolvo "database.ntix.com.br" no DNS público
    Então não há resposta

  Cenário: E-mail autenticado
    Quando eu consulto o TXT de "ntix.com.br" e de "_dmarc.ntix.com.br"
    Então existem registros SPF e DMARC válidos

  Cenário: Reputação limpa
    Dado que RN2 a RN10 foram entregues
    Quando eu consulto VirusTotal, Google Safe Browsing e SmartScreen
    Então nenhum motor classifica o domínio como grayware, suspeito ou malicioso
```

## Entrega (2026-11-28)

| RN | Situação |
|---|---|
| RN2, RN3 | Entregue: `web/src/api/mode.ts` força `real` no build de produção; demonstração só em build com `VITE_DEMO=true` |
| RN4 | Entregue: `/termos`, `/privacidade`, `/contato` e rodapé; razão social, CNPJ e e-mail vêm de `legal` no `whitelabel.json` (vazios até o usuário informar) |
| RN5 | Entregue: `web/index.html` com título, descrição, Open Graph e `noscript`; script de tema em `/theme-init.js` |
| RN6 | Entregue: `robots.txt`, `sitemap.xml`, `/.well-known/security.txt`; `gateway/snippets/static-files.inc` dá 404 a arquivo inexistente |
| RN8 | Entregue: `gateway/snippets/security-headers.inc` e `gateway/hardening.conf` (`server_tokens off`) |
| RN7 | Pendente do usuário: SPF/DKIM/DMARC no DNS |
| RN9 | Mantido: o pgAdmin em `database.ntix.com.br` foi decisão anterior do usuário, já restrito por lista de IPs (403); fica como decisão em aberto |
| RN1, RN10, RN11 | Pendentes: diagnóstico nos motores, verificação na esteira e categorização, depois do deploy |

## Decisões em aberto

1. **Onde fica a demonstração?** Provisório: nenhum endereço público; build com `VITE_DEMO=true` quando você quiser publicá-la (sugestão `demo.ntix.com.br`, com `noindex`).
2. **Fornecedor do filtro da faculdade**: se a TI informar (FortiGuard, Palo Alto, Umbrella...), a categorização começa por ele.
3. **Dados legais (razão social, CNPJ, e-mail de contato e revisão jurídica dos textos)**: preencher `legal` no `whitelabel.json`.
4. **Provedor de e-mail transacional** para o DKIM.
5. **pgAdmin**: manter com lista de IPs (provisório) ou tirar do DNS e do certificado e usar túnel SSH.
