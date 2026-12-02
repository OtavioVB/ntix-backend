// Hook SessionStart do ntix-backend: garante que o MCP do ai-memory conecte em toda sessão (RFC 0013).
// 1. O MCP global (~/.claude.json) precisa de --data-dir/--config fixos: no Claude Desktop (MSIX) o %LOCALAPPDATA%
//    é virtualizado, o mcp-bridge lê outro token e o servidor recusa (CONNECTION_CLOSED). Corrige se faltar.
// 2. O servidor HTTP precisa responder em 127.0.0.1:49374; se não responder, sobe o service-host em segundo plano.
// Uma linha de status no contexto, só quando algo foi corrigido ou falhou. Nunca bloqueia a sessão.
import fs from "node:fs";
import path from "node:path";
import { spawn } from "node:child_process";

const home = process.env.USERPROFILE || process.env.HOME;
const dataDir = path.join(home, ".ai-memory");
const config = path.join(dataDir, "config.toml");
const claudeJson = path.join(home, ".claude.json");
const url = "http://127.0.0.1:49374";
const notes = [];

try {
  const json = JSON.parse(fs.readFileSync(claudeJson, "utf8"));
  const server = json.mcpServers?.["ai-memory"];
  if (server && !(server.args || []).includes("--data-dir")) {
    server.args = ["--data-dir", dataDir, "--config", config, "mcp-bridge", "--server-url", `${url}/mcp`];
    // Backup e escrita atômica: outra sessão pode estar gravando o mesmo arquivo.
    fs.copyFileSync(claudeJson, `${claudeJson}.bak`);
    const tmp = `${claudeJson}.${process.pid}.tmp`;
    fs.writeFileSync(tmp, JSON.stringify(json, null, 2));
    fs.renameSync(tmp, claudeJson);
    notes.push("MCP do ai-memory corrigido (--data-dir); reinicie a sessão para conectar");
  }
} catch (error) {
  notes.push(`não foi possível conferir o MCP em ~/.claude.json: ${error.message}`);
}

async function up() {
  try {
    await fetch(url, { signal: AbortSignal.timeout(2000) });
    return true;
  } catch {
    return false;
  }
}

if (!(await up())) {
  const exe = server_exe();
  if (exe) {
    spawn(exe, ["--data-dir", dataDir, "--config", config, "service-host", "--supervise"], {
      detached: true,
      stdio: "ignore",
      windowsHide: true,
    }).unref();
    await new Promise((r) => setTimeout(r, 3000));
    notes.push((await up()) ? "servidor do ai-memory iniciado; se o MCP falhou, reinicie a sessão" : "servidor do ai-memory não subiu: rode setup.ps1 da skill project-memory");
  } else {
    notes.push("ai-memory não instalado: rode .claude/skills/project-memory/scripts/setup.ps1");
  }
}

function server_exe() {
  const exe = path.join(process.env.LOCALAPPDATA || "", "Programs", "ai-memory", "ai-memory.exe");
  return fs.existsSync(exe) ? exe : null;
}

if (notes.length) console.log(`[ntix] ai-memory: ${notes.join("; ")}.`);

// Catálogo do harness: todo hook (.claude/hooks/*.mjs, fora lib/) e toda skill tem página em procedures/harness/.
// Uma consulta só, timeout curto, falha silenciosa.
try {
  const root = path.resolve(path.dirname((await import("node:url")).fileURLToPath(import.meta.url)), "..", "..");
  const hooks = fs.readdirSync(path.join(root, ".claude", "hooks")).filter((f) => f.endsWith(".mjs")).map((f) => `hooks/${f.slice(0, -4)}`);
  const skills = fs.readdirSync(path.join(root, ".claude", "skills"), { withFileTypes: true })
    .filter((d) => d.isDirectory() && fs.existsSync(path.join(root, ".claude", "skills", d.name, "SKILL.md")))
    .map((d) => `skills/${d.name}`);
  const { execFileSync } = await import("node:child_process");
  const out = execFileSync(server_exe() || "ai-memory", ["call", "memory_query", JSON.stringify({ query: "", path_prefix: "procedures/harness/", limit: 500 })], {
    cwd: root, encoding: "utf8", stdio: ["ignore", "pipe", "ignore"], timeout: 5000, windowsHide: true,
  });
  const have = new Set(JSON.parse(out).hits.map((h) => h.path));
  const missing = [...hooks, ...skills].filter((k) => !have.has(`procedures/harness/${k}.md`)).map((k) => k.split("/")[1]);
  if (missing.length) console.log(`[ntix] catálogo do harness: sem página para ${missing.join(", ")} (skill project-memory).`);
} catch {}
