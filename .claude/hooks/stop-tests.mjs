// Hook Stop da sessão principal: com código alterado e sem estado verde para ele, roda run-tests.sh all
// (saída em .claude/.state/stop-tests.log) e devolve só resumos e falhas.
import { spawnSync } from "node:child_process";
import { mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { changedCodeFiles, fingerprint, readState } from "./lib/local-tests-state.mjs";

const input = JSON.parse(readFileSync(0, "utf8"));
if (input.stop_hook_active) process.exit(0);
// Frentes ainda escrevendo em segundo plano: testar agora seria ler estado pela metade.
const bg = input.background_tasks;
if (Array.isArray(bg) ? bg.length > 0 : bg && typeof bg === "object" && Object.keys(bg).length > 0) process.exit(0);
const root = process.env.CLAUDE_PROJECT_DIR ?? input.cwd ?? process.cwd();

try {
  if (changedCodeFiles(root).length === 0) process.exit(0);
  if (readState(root)?.fingerprint === fingerprint(root)) process.exit(0);
} catch { process.exit(0); }

const r = spawnSync("bash", [".claude/skills/local-tests/scripts/run-tests.sh", "all"], {
  cwd: root, encoding: "utf8", maxBuffer: 1 << 28, timeout: 1_700_000,
});
const out = `${r.stdout ?? ""}\n${r.stderr ?? ""}`;
const log = join(root, ".claude/.state/stop-tests.log");
mkdirSync(join(root, ".claude/.state"), { recursive: true });
writeFileSync(log, out);

// Resumos do dotnet test (Passed!/Failed!), do vitest (Test Files/Tests), testes falhos e erros de compilação.
const keep = /^(Passed!|Failed!|\s*Failed |\[ntix\]|.*\berror\b|\s*Test Files|\s*Tests\s|.*FAIL|.*×)/i;
const lines = [...new Set(out.split("\n").filter((l) => keep.test(l)).map((l) => l.trim()))].slice(0, 40);

if (r.status === 0) {
  process.stdout.write(JSON.stringify({ systemMessage: "[ntix] Testes locais verdes (run-tests.sh all); push e PR liberados." }));
  process.exit(0);
}
process.stdout.write(JSON.stringify({
  decision: "block",
  reason: `[ntix] run-tests.sh all vermelho${r.error ? ` (${r.error.message})` : ""}. Delegue a correção ao dono de cada raia. Log: .claude/.state/stop-tests.log\n${lines.join("\n")}`,
}));
process.exit(0);
