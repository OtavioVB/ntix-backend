// Hook SubagentStop (dotnet-developer|react-developer): o agente só termina com a raia compilando/verde.
// Sem arquivo alterado na raia desde a main, não roda nada.
import { spawnSync } from "node:child_process";
import { readFileSync } from "node:fs";
import { changedFiles } from "./lib/local-tests-state.mjs";

const input = JSON.parse(readFileSync(0, "utf8"));
if (input.stop_hook_active) process.exit(0);
const root = process.env.CLAUDE_PROJECT_DIR ?? input.cwd ?? process.cwd();

// WebApi referencia Application, que referencia Infra e Domain: compilar ela cobre todo o src/.
const CHECKS = {
  "dotnet-developer": {
    paths: ["src", "data"],
    cmd: ["dotnet", ["build", "src/WebApi/WebApi.csproj", "-nologo", "-v", "q", "-clp:NoSummary;ErrorsOnly"]],
    pick: (out) => [...new Set(out.split("\n").map((l) => l.trim()).filter((l) => /\berror\b/i.test(l)))],
  },
  "react-developer": {
    paths: ["web"],
    cmd: ["bash", [".claude/skills/local-tests/scripts/run-tests.sh", "web"]],
    pick: (out) => [...new Set(out.split("\n").map((l) => l.trim()).filter((l) => /error|fail|FAIL|×|Test Files|Tests\s/.test(l)))],
  },
};

const check = CHECKS[input.agent_type];
if (!check) process.exit(0);
let changed = [];
try { changed = changedFiles(root, check.paths); } catch { process.exit(0); }
if (changed.length === 0) process.exit(0);

const r = spawnSync(check.cmd[0], check.cmd[1], { cwd: root, encoding: "utf8", maxBuffer: 1 << 28, timeout: 900_000 });
if (r.status === 0) process.exit(0);
const lines = check.pick(`${r.stdout ?? ""}\n${r.stderr ?? ""}`).slice(0, 20);
if (lines.length === 0) lines.push(r.error ? String(r.error.message) : `saída ${r.status}, sem linha de erro reconhecida`);
process.stdout.write(JSON.stringify({
  decision: "block",
  reason: `[ntix] A raia do ${input.agent_type} está vermelha. Corrija antes de terminar:\n${lines.join("\n")}`,
}));
process.exit(0);
