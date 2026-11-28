// Relatório compacto da esteira de um PR: estado de cada check, só as linhas de erro dos jobs que falharam e o
// quality gate do SonarCloud com as issues e hotspots do PR. Feito para a IA ler poucas linhas em vez do log inteiro.
//
// Uso: node .claude/skills/pipeline-status/scripts/ci-report.mjs [número do PR]   (sem número: o PR da branch atual)
// Saída: 0 tudo verde, 1 alguma falha, 3 ainda rodando.
import { execFileSync } from "node:child_process";

const SONAR = "https://sonarcloud.io/api";
const MAX_LOG_LINES = 40;
const MAX_ISSUES = 30;
const ERROR_LINE = /##\[error\]|error|erro|falha|failed|exception|assert|expected|esperado|actual:|real:/i;
const NOISE = /^\s*$|Process completed with exit code|warning/i;

const gh = (...args) => execFileSync("gh", args, { encoding: "utf8", maxBuffer: 1 << 28, stdio: ["ignore", "pipe", "pipe"] });
const ghSafe = (...args) => { try { return gh(...args); } catch (error) { return error.stdout ?? ""; } };

const pr = process.argv[2] ?? JSON.parse(gh("pr", "view", "--json", "number")).number;
const checks = JSON.parse(ghSafe("pr", "checks", String(pr), "--json", "name,bucket,link") || "[]")
  .filter((check) => check.bucket !== "skipping");

const icon = { pass: "OK  ", fail: "FALHA", pending: "...  ", cancel: "CANC" };
console.log(`[ntix] Esteira do PR #${pr}`);
for (const check of checks) console.log(`  ${icon[check.bucket] ?? check.bucket}  ${check.name}`);

let failed = checks.some((check) => check.bucket === "fail" || check.bucket === "cancel");
const pending = checks.some((check) => check.bucket === "pending");

// Linhas de erro dos jobs do GitHub Actions que falharam.
for (const check of checks.filter((c) => c.bucket === "fail")) {
  const job = check.link?.match(/\/actions\/runs\/\d+\/job\/(\d+)/)?.[1];
  if (!job) continue;
  const lines = ghSafe("run", "view", "--job", job, "--log-failed")
    .split("\n")
    .map((line) => line.split("\t").pop().replace(/^﻿?\d{4}-\d{2}-\d{2}T[\d:.]+Z\s?/, "").trim())
    .filter((line) => ERROR_LINE.test(line) && !NOISE.test(line));
  const unique = [...new Set(lines)].slice(-MAX_LOG_LINES);
  console.log(`\n[${check.name}] ${unique.length} linhas de erro`);
  for (const line of unique) console.log(`  ${line.slice(0, 300)}`);
}

// SonarCloud: só depois que a análise do PR terminou.
const sonarCheck = checks.find((check) => /sonar/i.test(check.name));
if (sonarCheck && sonarCheck.bucket !== "pending") {
  let projectKey;
  try { projectKey = gh("variable", "get", "SONAR_PROJECT_KEY").trim(); } catch { projectKey = "OtavioVB_ntix-backend"; }
  const sonar = async (path) => {
    const response = await fetch(`${SONAR}/${path}`);
    return response.ok ? response.json() : null;
  };
  const gate = await sonar(`qualitygates/project_status?projectKey=${projectKey}&pullRequest=${pr}`);
  if (!gate) {
    console.log("\n[Sonar] sem análise do PR");
  } else {
    const status = gate.projectStatus.status;
    console.log(`\n[Sonar] quality gate: ${status}`);
    for (const c of gate.projectStatus.conditions.filter((c) => c.status !== "OK"))
      console.log(`  ${c.metricKey}: ${c.actualValue} (limite ${c.comparator} ${c.errorThreshold})`);
    if (status !== "OK") failed = true;

    const issues = await sonar(`issues/search?componentKeys=${projectKey}&pullRequest=${pr}&resolved=false&ps=${MAX_ISSUES}&s=SEVERITY&asc=false`);
    if (issues?.total) {
      console.log(`  ${issues.total} issues abertas no PR:`);
      // Agrupa a mesma regra no mesmo arquivo numa linha só, com as linhas afetadas.
      const groups = new Map();
      for (const i of issues.issues) {
        const key = `${i.severity} ${i.rule} ${i.component.split(":").pop()}`;
        const group = groups.get(key) ?? { lines: [], message: i.message };
        group.lines.push(i.line ?? "-");
        groups.set(key, group);
      }
      for (const [key, group] of groups)
        console.log(`  ${key} [linhas ${group.lines.sort((a, b) => a - b).join(", ")}] ${group.message}`);
    }
    const hotspots = await sonar(`hotspots/search?projectKey=${projectKey}&pullRequest=${pr}&status=TO_REVIEW`);
    if (hotspots?.paging?.total) {
      console.log(`  ${hotspots.paging.total} security hotspots a revisar:`);
      for (const h of hotspots.hotspots) console.log(`  ${h.component.split(":").pop()}:${h.line ?? "-"} ${h.message}`);
    }
  }
}

process.exit(failed ? 1 : pending ? 3 : 0);
