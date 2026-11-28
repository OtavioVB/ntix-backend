#!/usr/bin/env bash
# Instala as dependências do frontend e publica dois builds (REQ16): o de produção em /var/www/ntix-web
# (ntix.com.br e produtores.ntix.com.br, sempre na API real) e o de demonstração, com VITE_DEMO=true,
# em /var/www/ntix-demo (demo.ntix.com.br). Uso: deploy-web.sh <pasta do web/>
set -euo pipefail

WEB_DIR="${1:?Informe a pasta do frontend}"
if [ "$(id -u)" -eq 0 ]; then SUDO=(); else SUDO=(sudo -n); fi

cd "$WEB_DIR"

echo "[ntix] Node $(node --version), npm $(npm --version)"
npm ci --no-audit --no-fund

# Troca a pasta publicada de uma vez: o nginx nunca serve um build pela metade.
publish() {
    local source="$1" target="$2"
    "${SUDO[@]}" rm -rf "$target.new" "$target.old"
    "${SUDO[@]}" cp -r "$source" "$target.new"
    "${SUDO[@]}" chmod -R a+rX "$target.new"
    if [ -d "$target" ]; then
        "${SUDO[@]}" mv "$target" "$target.old"
    fi
    "${SUDO[@]}" mv "$target.new" "$target"
    "${SUDO[@]}" rm -rf "$target.old"
}

# Os dois builds antes de publicar qualquer um: uma falha não deixa produção e demonstração em versões diferentes.
npm run build
npm run build:demo

publish dist /var/www/ntix-web
echo "[ntix] Frontend publicado."
publish dist-demo /var/www/ntix-demo
echo "[ntix] Demonstração publicada."
