# Cabeçalhos de segurança da API (REQ15 RN8): respostas JSON não carregam script, então a CSP é a mínima.
# A CSP do SPA (security-headers.inc) não serve aqui: quebraria o Swagger UI, que usa script inline.
add_header Strict-Transport-Security "max-age=31536000; includeSubDomains" always;
add_header X-Content-Type-Options "nosniff" always;
add_header X-Frame-Options "DENY" always;
add_header Referrer-Policy "strict-origin-when-cross-origin" always;
add_header Content-Security-Policy "frame-ancestors 'none'" always;
