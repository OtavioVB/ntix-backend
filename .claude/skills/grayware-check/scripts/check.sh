#!/usr/bin/env bash
# Sinais de grayware/reputação de um domínio, verificáveis por HTTP, TLS e DNS (REQ15).
# Uso: check.sh [dominio]   (padrão ntix.com.br). Uma linha por sinal; sai 1 se houver FALHA.
set -u
D="${1:-ntix.com.br}"; U="https://$D"; FAIL=0
ok(){ echo "OK    $1"; }; ko(){ echo "FALHA $1"; FAIL=1; }; warn(){ echo "AVISO $1"; }

H=$(curl -sSIL --max-time 15 "$U/" 2>/dev/null | tr -d '\r')
[ -n "$H" ] || { echo "FALHA sem resposta de $U"; exit 1; }
for h in content-security-policy x-content-type-options referrer-policy permissions-policy; do
  echo "$H" | grep -qi "^$h:" && ok "S6 cabeçalho $h" || ko "S6 cabeçalho $h ausente"
done
echo "$H" | grep -qiE "^strict-transport-security:.*includesubdomains" && ok "S6 HSTS com includeSubDomains" || ko "S6 HSTS sem includeSubDomains"
echo "$H" | grep -qiE "^content-security-policy:.*frame-ancestors|^x-frame-options:" && ok "S6 proteção contra clickjacking" || ko "S6 sem frame-ancestors/X-Frame-Options"
echo "$H" | grep -qiE "^server:.*[0-9]+\.[0-9]+" && ko "S7 versão do servidor exposta: $(echo "$H" | grep -i '^server:' | head -1)" || ok "S7 banner sem versão"

for p in robots.txt sitemap.xml .well-known/security.txt; do
  r=$(curl -s -o /dev/null -w '%{http_code} %{content_type}' --max-time 10 "$U/$p")
  case "$r" in 200\ text/html*|404*|000*) ko "S4 /$p inválido ($r)";; 200*) ok "S4 /$p ($r)";; *) ko "S4 /$p ($r)";; esac
done
r=$(curl -s -o /dev/null -w '%{http_code}' --max-time 10 "$U/nao-existe-$RANDOM.txt")
[ "$r" = 404 ] && ok "S4 caminho inexistente dá 404" || ko "S4 soft-404: caminho inexistente dá $r"

B=$(curl -s --max-time 15 "$U/")
echo "$B" | grep -qi '<meta name="description"' && ok "S3 meta description" || ko "S3 sem meta description"
echo "$B" | grep -qi '<noscript' && ok "S3 conteúdo sem JS (noscript)" || ko "S3 HTML vazio sem JS"
echo "$B" | grep -qiE 'privacidade|termos' && ok "S5 links legais no HTML" || warn "S5 links legais não aparecem no HTML estático (confira renderizado)"
# S1/S2 (demonstração por padrão e troca por ?api=) não aparecem por HTTP de forma confiável: o teste unitário
# "usa a API real em produção mesmo com ?api=demo" (web/src/api/api.test.ts) garante o comportamento do build.
echo "$B" | grep -q '/theme-init.js' && ok "S6 sem script inline no HTML" || warn "S6 script inline no HTML (CSP precisa de hash)"

dnstxt(){ nslookup -type=txt "$1" 2>/dev/null | tr -d '\r'; }
dnstxt "$D" | grep -qi 'v=spf1' && ok "S9 SPF" || ko "S9 sem SPF"
dnstxt "_dmarc.$D" | grep -qi 'v=dmarc1' && ok "S9 DMARC" || ko "S9 sem DMARC"
for s in database pgadmin admin; do
  r=$(curl -s -o /dev/null -w '%{http_code}' --max-time 8 "https://$s.$D/")
  [ "$r" = 000 ] && ok "S8 $s.$D não responde" || ko "S8 $s.$D público (HTTP $r)"
done
SAN=$(echo | openssl s_client -connect "$D:443" -servername "$D" 2>/dev/null | openssl x509 -noout -ext subjectAltName 2>/dev/null)
echo "$SAN" | grep -qiE 'database|admin' && ko "S8 certificado expõe subdomínio administrativo" || ok "S8 certificado sem subdomínio administrativo"

exit $FAIL
