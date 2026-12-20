# Cabeçalhos das respostas de redirecionamento (301) do front: HSTS e nosniff. Sem a CSP: um 301 não tem corpo HTML.
# `always` é necessário: sem ele o Nginx não envia add_header em respostas 301. Mesmo valor de security-headers.inc.
add_header Strict-Transport-Security "max-age=31536000; includeSubDomains" always;
add_header X-Content-Type-Options "nosniff" always;
