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
  return changedFiles(root, CODE_PATHS);
}

// Estrutura de IA documentada em docs/arquitetura-de-ia.md: mudança nela exige atualizar o guia no mesmo PR.
export const AI_HARNESS_PATHS = ["CLAUDE.md", ".claude/agents", ".claude/skills", ".claude/hooks", ".claude/settings.json", ".mcp.json", ".ai-memory.toml"];
export const AI_HARNESS_DOC = "docs/arquitetura-de-ia.md";

// Arquivos alterados desde a saída da main (commitados, não commitados e novos) dentro dos caminhos dados.
export function changedFiles(root, paths) {
  const tracked = git(root, "diff", "--name-only", base(root), "--", ...paths).split("\n").filter(Boolean);
  const fresh = git(root, "ls-files", "-o", "--exclude-standard", "--", ...paths).split("\n").filter(Boolean);
  return [...new Set([...tracked, ...fresh])];
}

// Pastas de caso de uso criadas pela branch: arquivo novo (commitado ou não rastreado) em
// src/Application/UseCases/<Nome>/ cujo <Nome> não existe na base.
export function newUseCaseFolders(root) {
  const dir = "src/Application/UseCases";
  const lines = (out) => out.split(/\r?\n/).filter(Boolean);
  const added = lines(git(root, "diff", "--name-only", "--diff-filter=A", base(root), "--", dir));
  const fresh = lines(git(root, "ls-files", "-o", "--exclude-standard", "--", dir));
  const names = new Set([...added, ...fresh].map((f) => f.slice(dir.length + 1).split("/")).filter((p) => p.length > 1).map((p) => p[0]));
  let existing = new Set();
  try { existing = new Set(lines(git(root, "ls-tree", "-d", "--name-only", `${base(root)}:${dir}`))); } catch { /* pasta nova na base */ }
  return [...names].filter((n) => !existing.has(n));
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
