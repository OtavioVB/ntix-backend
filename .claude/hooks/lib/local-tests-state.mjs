// Estado da última execução verde de `run-tests.sh all`, usado pelo hook que bloqueia push e PR sem testes.
// A impressão digital cobre o código (src, tsts, web, data) em relação ao ponto em que a branch saiu da main,
// incluindo o que não foi commitado e os arquivos novos: commitar não invalida, editar código invalida.
import { execFileSync } from "node:child_process";
import { createHash } from "node:crypto";
import { existsSync, mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { dirname, join } from "node:path";

export const CODE_PATHS = ["src", "tsts", "web", "data"];
// Mesmo limite de cobertura do código novo no quality gate do SonarCloud.
export const MIN_NEW_COVERAGE = 80;

const git = (root, ...args) => execFileSync("git", args, { cwd: root, encoding: "utf8", maxBuffer: 1 << 28 });
const statePath = (root) => join(root, ".claude/.state/local-tests.json");

function base(root) {
  try { return git(root, "merge-base", "origin/main", "HEAD").trim(); } catch { return "HEAD"; }
}

const untracked = (root) => git(root, "ls-files", "-o", "--exclude-standard", "--", ...CODE_PATHS).split("\n").filter(Boolean).sort();

export function changedCodeFiles(root) {
  const tracked = git(root, "diff", "--name-only", base(root), "--", ...CODE_PATHS).split("\n").filter(Boolean);
  return [...new Set([...tracked, ...untracked(root)])];
}

export function fingerprint(root) {
  const hash = createHash("sha256");
  hash.update(git(root, "diff", "--binary", base(root), "--", ...CODE_PATHS));
  for (const file of untracked(root)) hash.update(file).update(readFileSync(join(root, file)));
  return hash.digest("hex");
}

export function readState(root) {
  try { return JSON.parse(readFileSync(statePath(root), "utf8")); } catch { return null; }
}

export function writeState(root, state) {
  mkdirSync(dirname(statePath(root)), { recursive: true });
  writeFileSync(statePath(root), JSON.stringify(state, null, 2));
}

// Chamado pelo run-tests.sh depois de `all` verde: node local-tests-state.mjs record <raiz>
if (process.argv[2] === "record") {
  const root = process.argv[3];
  const summaryFile = join(root, "TestResults/coverage/summary.json");
  const summary = existsSync(summaryFile) ? JSON.parse(readFileSync(summaryFile, "utf8")) : null;
  writeState(root, {
    fingerprint: fingerprint(root),
    newCoverage: summary ? Number(summary.changedPercentage) : null,
    recordedAt: new Date().toISOString(),
  });
  console.log(`[ntix] Testes verdes registrados para o push (cobertura do código alterado: ${summary?.changedPercentage ?? "?"}%).`);
}
