// Hook SessionStart do ntix-backend: cria ou atualiza o índice do CodeGraph ao abrir a sessão (inclusive depois de
// `git pull` ou troca de branch) e põe uma linha de status no contexto. Nunca bloqueia a sessão. Ver RFC 0012.
import { sync } from "../skills/codegraph/scripts/codegraph.mjs";

sync();
