---
name: grayware-check
description: Verifica se um domínio da Ntix tem os sinais que levam antivírus e filtros de reputação a classificá-lo como grayware, suspeito ou PUP (cabeçalhos de segurança, soft-404, HTML vazio, modo demonstração, SPF/DMARC, superfície administrativa). Use ao revisar segurança de gateway, front ou DNS, depois de um deploy, quando alguém disser que o site aparece como "suspeito", "grayware" ou "bloqueado", e antes de pedir reclassificação a um motor.
---

# Verificação de grayware

"Grayware" é um veredito heurístico de reputação, não um malware encontrado: motores somam sinais fracos até passar de um limiar. O REQ15 (`backlog/REQ15-reputacao-do-dominio-e-classificacao-como-grayware.md`) lista os sinais S1–S10 da Ntix.

## 1. Sinais verificáveis (determinístico)

```bash
bash .claude/skills/grayware-check/scripts/check.sh ntix.com.br
bash .claude/skills/grayware-check/scripts/check.sh produtores.ntix.com.br
```

Uma linha por sinal (`OK`, `AVISO`, `FALHA`); sai 1 se houver falha. Leia só as linhas de `FALHA`.

## 1b. Cabeçalhos no arquivo do gateway (sem HTTP)

```bash
bash .claude/skills/grayware-check/scripts/headers-conf.sh gateway/ntix-web.conf
```

Lista os `add_header` efetivos de cada `location`, com os `include /etc/nginx/ntix/X.inc` resolvidos em `gateway/snippets/X.inc`. Linha `NÃO VERIFICADO` = include que não resolveu: não conclua ausência. Sai 1 nesse caso.

## 2. Veredito dos motores (manual, pelo navegador)

O script não consulta motores de terceiros (exigiria chave de API e dependência nova). Para confirmar o veredito:

| Serviço | O que olhar |
|---|---|
| VirusTotal (URL e domínio) | Aba *Detection*: motores com "suspicious", "grayware", "PUP", "riskware"; aba *Details*: categorias atribuídas |
| Google Safe Browsing (Transparency Report) e Search Console | Problemas de segurança |
| Microsoft SmartScreen | *Report a site* / status do domínio |
| urlscan.io | Veredito, recursos carregados, capturas |
| Sucuri SiteCheck | Lista negra e malware conhecido |
| Mozilla Observatory, securityheaders.com | Nota de cabeçalhos |

Registre data, motor e rótulo em `docs/seguranca/reputacao-do-dominio.md` (REQ15 RN1).

## 3. Pedido de reclassificação

Só depois de o script ficar sem `FALHA`: formulário de falso positivo de cada fornecedor que acusou, Search Console e SmartScreen. Registre protocolo e data no mesmo documento.
