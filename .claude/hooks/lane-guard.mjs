// Hook PreToolUse (Edit|Write|NotebookEdit): cada subagente de execução só escreve na sua raia.
// Supervisor (orchestrator), sessão sem agent_type e agentes fora do mapa passam livres.
import { readFileSync } from "node:fs";
import { isAbsolute, relative, resolve } from "node:path";
import { pathToFileURL } from "node:url";

export const LANES = {
  "dotnet-developer": ["src/", "data/"],
  "test-engineer": ["tsts/"],
  "react-developer": ["web/"],
  "gateway-developer": ["gateway/"],
  "pipeline-creator": [".github/workflows/", "docs/pipeline/"],
  "docs-writer": ["docs/funcionalidades/", "docs/seguranca/", "docs/jornadas/", "docs/README.md"],
  "harness-optimizer": [".claude/", "CLAUDE.md", "docs/arquitetura-de-ia.md", "docs/rfcs/", "docs/planos/"],
};

// Caminho relativo à raiz com barras normais; null quando fica fora do repositório.
export function toRepoPath(root, file) {
  const norm = (p) => p.replace(/\\/g, "/");
  // /c/Users/... do Git Bash vira C:/Users/... no Windows.
  if (process.platform === "win32") file = file.replace(/^\/([A-Za-z])\//, "$1:/");
  const abs = resolve(root, file);
  const rel = norm(relative(root, abs));
  if (!rel || rel.startsWith("../") || rel === ".." || isAbsolute(rel) || /^[A-Za-z]:/.test(rel)) return null;
  return rel;
}

export const inLane = (lane, rel) => lane.some((p) => (p.endsWith("/") ? rel.startsWith(p) : rel === p));

if (import.meta.url === pathToFileURL(process.argv[1]).href) {
  const input = JSON.parse(readFileSync(0, "utf8"));
  const agent = input.agent_type;
  const lane = LANES[agent];
  const file = input.tool_input?.file_path ?? input.tool_input?.notebook_path;
  if (!lane || !file) process.exit(0);
  const root = process.env.CLAUDE_PROJECT_DIR ?? input.cwd ?? process.cwd();
  const rel = toRepoPath(root, file);
  if (rel && !inLane(lane, rel)) {
    process.stdout.write(JSON.stringify({
      hookSpecificOutput: {
        hookEventName: "PreToolUse", permissionDecision: "deny",
        permissionDecisionReason: `[ntix] ${rel} está fora da raia do ${agent} (${lane.join(", ")}). Não edite: descreva a mudança no seu retorno e o supervisor a delega ao dono.`,
      },
    }));
  }
  process.exit(0);
}
