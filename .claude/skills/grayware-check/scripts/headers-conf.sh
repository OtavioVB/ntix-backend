#!/usr/bin/env bash
# Cabeçalhos add_header efetivos de cada location de um .conf do gateway, com os includes
# /etc/nginx/ntix/X.inc resolvidos para gateway/snippets/X.inc. Uma linha por location; sai 1 se houver NÃO VERIFICADO.
# Uso: headers-conf.sh gateway/ntix-web.conf
set -u
ROOT="$(cd "$(dirname "$0")/../../../.." && pwd)"
CONF="${1:?uso: headers-conf.sh <arquivo.conf>}"
[ -f "$CONF" ] || { echo "NÃO VERIFICADO: $CONF não existe"; exit 1; }
awk -v snip="$ROOT/gateway/snippets" '
function addh(n) { if (inloc) hdrs = hdrs (hdrs == "" ? "" : ", ") n; else srvh = srvh (srvh == "" ? "" : ", ") n }
function scan(file,   l, n) {
  n = 0
  while ((getline l < file) > 0) {
    n++; sub(/#.*/, "", l)
    if (match(l, /add_header[ \t]+[^ \t]+/)) { x = substr(l, RSTART, RLENGTH); sub(/add_header[ \t]+/, "", x); addh(x) }
  }
  close(file)
  return n
}
function inc(name) {
  if (scan(snip "/" name) == 0) unres = unres " " name
}
function flush() {
  if (!inloc) return
  if (hdrs == "") hdrs = "NENHUM na location (herda do server: " (srvh == "" ? "nenhum" : srvh) ")"
  print "location " cur ": " hdrs
  if (unres != "") print "  NÃO VERIFICADO: include não resolvido em gateway/snippets:" unres
  if (unres != "") bad = 1
  inloc = 0
}
{
  l = $0; sub(/#.*/, "", l)
  if (l ~ /^[ \t]*location[ \t]/ && l ~ /\{/) {
    cur = l; sub(/^[ \t]*location[ \t]+/, "", cur); sub(/[ \t]*\{.*/, "", cur)
    inloc = 1; hdrs = ""; unres = ""; startdepth = depth + 1
  }
  if (l ~ /^[ \t]*server[ \t].*\{/ || l ~ /^[ \t]*server[ \t]*\{/) { srvh = ""; print "--- server"; }
  if (l ~ /^[ \t]*add_header[ \t]/) { match(l, /add_header[ \t]+[^ \t]+/); x = substr(l, RSTART, RLENGTH); sub(/add_header[ \t]+/, "", x); addh(x) }
  if (l ~ /^[ \t]*include[ \t]+\/etc\/nginx\/ntix\//) { x = l; sub(/^[ \t]*include[ \t]+\/etc\/nginx\/ntix\//, "", x); sub(/[ \t;]*$/, "", x); inc(x) }
  o = gsub(/\{/, "{", l); c = gsub(/\}/, "}", l); depth += o - c
  if (inloc && depth < startdepth) flush()
}
END { exit bad }
' "$CONF"
