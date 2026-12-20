# Cabeçalhos de segurança (REQ15 RN8), incluídos em cada location: um add_header na location descarta os herdados.
# Sem eles, scanners e filtros de reputação baixam a nota do domínio (um dos sinais de "grayware").
add_header Strict-Transport-Security "max-age=31536000; includeSubDomains" always;
add_header X-Content-Type-Options "nosniff" always;
add_header X-Frame-Options "DENY" always;
add_header Referrer-Policy "strict-origin-when-cross-origin" always;
# Hub (ntix.com.br) não usa câmera nem geolocalização: a portaria fica só no host do painel (produtores.ntix.com.br).
add_header Permissions-Policy "camera=(), microphone=(), geolocation=(), payment=(), usb=(), interest-cohort=()" always;
# Scripts só da própria origem (o script de tema saiu do index.html para /theme-init.js). Estilos inline ficam
# liberados: o React aplica style= em componentes. Imagens de evento podem vir de qualquer HTTPS.
add_header Content-Security-Policy "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob: https:; font-src 'self' data:; connect-src 'self' https://api.ntix.com.br; media-src 'self' blob:; worker-src 'self' blob:; frame-ancestors 'none'; object-src 'none'; base-uri 'self'; form-action 'self'; upgrade-insecure-requests" always;
