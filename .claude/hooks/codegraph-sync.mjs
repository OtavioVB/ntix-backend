// Hook do CodeGraph do ntix-backend (RFC 0012). Nunca bloqueia nem falha.
// Sem argumento (SessionStart): cria ou atualiza o índice e põe uma linha de status no contexto.
// `end` (SessionEnd): dispara o sync num processo filho destacado, que termina mesmo depois de a sessão fechar, sem saída.
import { spawn } from "node:child_process";
import { fileURLToPath } from "node:url";

if (process.argv[2] === "end") {
  try {
    const script = fileURLToPath(new URL("../skills/codegraph/scripts/codegraph.mjs", import.meta.url));
    spawn(process.execPath, [script, "sync"], { detached: true, stdio: "ignore", windowsHide: true }).unref();
  } catch {}
} else {
  const { sync } = await import("../skills/codegraph/scripts/codegraph.mjs");
  sync();
}
