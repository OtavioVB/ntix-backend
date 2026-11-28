# Arquivos públicos do front (REQ15 RN6), incluídos em cada server do SPA antes do location /.
# Existem de verdade em web/public/; o que não existe responde 404, em vez do index.html com 200 (soft-404),
# que faz o domínio parecer gerado ou estacionado para robôs e filtros de reputação.
location = /robots.txt { try_files $uri =404; include /etc/nginx/ntix/security-headers.inc; }
location = /sitemap.xml { try_files $uri =404; include /etc/nginx/ntix/security-headers.inc; }
location ^~ /.well-known/ { try_files $uri =404; default_type text/plain; include /etc/nginx/ntix/security-headers.inc; }

# Extensões de arquivo estático: sem o arquivo, 404. Lista fechada para não pegar rota do SPA com ponto (slug "show-2.0").
location ~* \.(js|mjs|css|map|json|txt|xml|ico|png|jpe?g|gif|svg|webp|avif|woff2?|ttf|webmanifest)$ {
    try_files $uri =404;
    add_header Cache-Control "no-cache";
    include /etc/nginx/ntix/security-headers.inc;
}
