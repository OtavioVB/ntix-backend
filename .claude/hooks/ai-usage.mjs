// Hook de uso de IA do ntix-backend: mede sessões, modelos, subagentes, linhas e tokens e publica no PR.
// Uso: node .claude/hooks/ai-usage.mjs <start|subagent|stop|pr|render|record <n>|ledger>, com o JSON do hook no stdin.
// O modo stop (Stop e SessionEnd) também atualiza docs/planos/RQ<NNNN>-*.md quando a branch é rq<NNNN>-...
// Histórico versionado em .claude/ai-usage/history.json: { pricesAsOf, totals, sessions, prs }.
//   sessions[id]: custo cumulativo real da sessão (principal + subagentes), recalculado do transcript.
//   totals: soma de sessions (sem duplicar). prs: uma entrada por PR criado (ou por `record <n>`), preservada.
//   `ledger` varre todos os transcripts do projeto e recalcula sessions e totals (sem stdin).
// Estado em .claude/.state/ai-usage/<session_id>.json. Só contagens: nunca texto de prompt ou mensagem.
// Falha silenciosa: qualquer erro sai 0 sem bloquear nada.
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { execFileSync } from "node:child_process";

const MARK_START = "<!-- ai-usage:start -->";
const MARK_END = "<!-- ai-usage:end -->";
const AT_COMMAND = String.raw`(?:^|[;&|(]\s*)`;
const EDIT_TOOLS = new Set(["Edit", "Write", "NotebookEdit", "MultiEdit"]);
// Preço de API em US$ por milhão de tokens. Fonte: referência oficial da API da Claude, tabela de 2026-11-03.
const PRICES = {
  "claude-opus-5-5": { input: 4, output: 20, cacheRead: 0.2, cacheCreate5m: 5, cacheCreate1h: 8 },
  "claude-sonnet-5-5": { input: 2, output: 10, cacheRead: 0.1, cacheCreate5m: 2.5, cacheCreate1h: 4 },
  "claude-haiku-5-5": { input: 0.1, output: 0.5, cacheRead: 0.01, cacheCreate5m: 0.125, cacheCreate1h: 0.2 },
};
const PRICES_AS_OF = "2026-11-03";
const TOKEN_KEYS = ["input", "output", "cacheRead", "cacheCreate5m", "cacheCreate1h"];

const mode = process.argv[2];
let input = {};
try {
  const raw = mode === "ledger" ? "" : fs.readFileSync(0, "utf8");
  input = raw.trim() ? JSON.parse(raw) : {};
} catch {}
if (!input || typeof input !== "object") input = {};

function git(args, cwd) {
  return execFileSync("git", args, { cwd: cwd || repo, encoding: "utf8", stdio: ["ignore", "pipe", "ignore"], timeout: 10000 });
}
let repo = path.resolve(input.cwd || process.cwd());
try { repo = path.resolve(git(["rev-parse", "--show-toplevel"], repo).trim()); } catch {}
const stateDir = path.join(repo, ".claude", ".state", "ai-usage");

const branch = () => { try { return git(["rev-parse", "--abbrev-ref", "HEAD"]).trim(); } catch { return null; } };
const safeId = (id) => String(id || "").replace(/[^\w.-]/g, "");
const statePath = (id) => path.join(stateDir, `${safeId(id)}.json`);
function load(id) {
  try { return JSON.parse(fs.readFileSync(statePath(id), "utf8")); } catch { return { session_id: id, branches: [], subagents: {} }; }
}
function save(s) {
  fs.mkdirSync(stateDir, { recursive: true });
  const file = statePath(s.session_id);
  fs.writeFileSync(`${file}.tmp`, JSON.stringify(s, null, 2));
  fs.renameSync(`${file}.tmp`, file);
}

// Lê o transcript JSONL linha a linha: tokens por modelo (dedupe por message.id), tempos e arquivos editados.
function scan(file) {
  const out = { models: {}, first: null, last: null, files: new Set() };
  let text = "";
  try { text = fs.readFileSync(file, "utf8"); } catch { return out; }
  const seen = new Set();
  for (const line of text.split("\n")) {
    let row;
    try { row = JSON.parse(line); } catch { continue; }
    if (row.timestamp) {
      if (!out.first || row.timestamp < out.first) out.first = row.timestamp;
      if (!out.last || row.timestamp > out.last) out.last = row.timestamp;
    }
    const msg = row.type === "assistant" ? row.message : null;
    if (!msg) continue;
    for (const c of Array.isArray(msg.content) ? msg.content : []) {
      if (c?.type === "tool_use" && EDIT_TOOLS.has(c.name)) {
        const rel = relInRepo(c.input?.file_path || c.input?.notebook_path);
        if (rel) out.files.add(rel);
      }
    }
    if (!msg.id || seen.has(msg.id) || !msg.model || msg.model === "<synthetic>" || !msg.usage) continue;
    seen.add(msg.id);
    const m = (out.models[msg.model] ||= { input: 0, output: 0, cacheRead: 0, cacheCreate5m: 0, cacheCreate1h: 0 });
    m.input += msg.usage.input_tokens || 0;
    m.output += msg.usage.output_tokens || 0;
    m.cacheRead += msg.usage.cache_read_input_tokens || 0;
    // Cache criado por TTL; sem detalhamento, o total conta como 5 min.
    const cc = msg.usage.cache_creation;
    if (cc && (cc.ephemeral_5m_input_tokens != null || cc.ephemeral_1h_input_tokens != null)) {
      m.cacheCreate5m += cc.ephemeral_5m_input_tokens || 0;
      m.cacheCreate1h += cc.ephemeral_1h_input_tokens || 0;
    } else m.cacheCreate5m += msg.usage.cache_creation_input_tokens || 0;
  }
  return out;
}
// Caminho relativo ao repo; fora dele, descarta (nunca expõe caminho externo).
function relInRepo(p) {
  if (!p) return null;
  const rel = path.relative(repo.toLowerCase(), path.resolve(repo, p).toLowerCase());
  if (!rel || rel.startsWith("..") || path.isAbsolute(rel)) return null;
  return path.relative(repo, path.resolve(repo, p)).split(path.sep).join("/");
}
// Tokens exibidos = entrada + saída; cache só entra no custo em US$.
const total = (m) => (m.input || 0) + (m.output || 0);
// Custo estimado em US$ com cache; null para modelo sem preço. Estado antigo (cacheCreate) conta como 5 min.
function cost(model, m) {
  const p = PRICES[model];
  if (!p) return null;
  const v = { ...m, cacheCreate5m: (m.cacheCreate5m || 0) + (m.cacheCreate || 0) };
  return TOKEN_KEYS.reduce((acc, k) => acc + (v[k] || 0) * p[k], 0) / 1e6;
}
const usd = (v) => (v == null ? "—" : v > 0 && v < 0.01 ? "< US$ 0,01" : `US$ ${v.toLocaleString("pt-BR", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`);
// Nome da sessão: último custom-title do transcript, senão último agent-name.
function sessionName(file) {
  let title = null, agent = null;
  try {
    for (const line of fs.readFileSync(file, "utf8").split("\n")) {
      if (!line.includes('"custom-title"') && !line.includes('"agent-name"')) continue;
      let row;
      try { row = JSON.parse(line); } catch { continue; }
      if (row.type === "custom-title" && row.customTitle) title = row.customTitle;
      else if (row.type === "agent-name" && row.agentName) agent = row.agentName;
    }
  } catch {}
  return title || agent || null;
}
const cell = (v) => String(v).replace(/\r?\n/g, " ").replace(/\|/g, "\\|");

function recordSubagent(s, agentId, file, type) {
  const scanned = scan(file);
  let meta = {};
  try { meta = JSON.parse(fs.readFileSync(file.replace(/\.jsonl$/, ".meta.json"), "utf8")); } catch {}
  const models = Object.keys(scanned.models);
  // Execuções internas do Claude Code disparam SubagentStop sem transcript: não contam como subagente.
  if (!models.length && !scanned.files.size) { delete s.subagents[agentId]; return; }
  s.subagents[agentId] = {
    type: type || meta.agentType || "desconhecido",
    model: models[0] || meta.model || "?",
    files: [...scanned.files],
    models: scanned.models,
  };
}

function stop(s, transcript) {
  const t = transcript || s.transcript_path;
  if (t) s.transcript_path = t;
  const scanned = scan(t);
  if (scanned.first && (!s.startedAt || scanned.first < s.startedAt)) s.startedAt = scanned.first;
  if (scanned.last) s.endedAt = scanned.last;
  s.models = scanned.models;
  const nm = sessionName(t);
  if (nm) s.name = nm;
  s.files = [...scanned.files];
  const b = branch();
  if (b && !s.branches.includes(b)) s.branches.push(b);
  // Reconcilia subagentes cujo SubagentStop se perdeu.
  try {
    const dir = path.join(t.replace(/\.jsonl$/, ""), "subagents");
    for (const f of fs.readdirSync(dir)) {
      const m = /^agent-(.+)\.jsonl$/.exec(f);
      if (m) recordSubagent(s, m[1], path.join(dir, f), s.subagents[m[1]]?.type);
    }
  } catch {}
  if (input.hook_event_name === "SessionEnd" || input.reason) s.closed = true;
  return s;
}

// Formatação pt-BR.
const n = (v) => Number(v || 0).toLocaleString("pt-BR");
function fmtDate(iso) {
  const p = Object.fromEntries(new Intl.DateTimeFormat("pt-BR", { timeZone: "America/Sao_Paulo", year: "numeric", month: "2-digit", day: "2-digit", hour: "2-digit", minute: "2-digit", hourCycle: "h23" }).formatToParts(new Date(iso)).map((x) => [x.type, x.value]));
  return `${p.year}-${p.month}-${p.day} ${p.hour}:${p.minute}`;
}
const fmtDur = (ms) => { const m = Math.max(0, Math.round(ms / 60000)); return `${Math.floor(m / 60)}h ${m % 60}m`; };
const AREAS = ["src", "tsts", "web", "data", "docs", ".claude"];
const area = (f) => (AREAS.includes(f.split("/")[0]) ? f.split("/")[0] : "outros");

// Linhas alteradas desde o merge-base com origin/main, incluindo arquivos não rastreados.
function lines() {
  const areas = {};
  const add = (f, a, r) => { const x = (areas[area(f)] ||= { add: 0, del: 0, files: 0 }); x.add += a; x.del += r; x.files++; };
  try {
    const base = git(["merge-base", "origin/main", "HEAD"]).trim();
    for (const l of git(["diff", "--numstat", base]).split("\n")) {
      const [a, r, f] = l.split("\t");
      if (f) add(f, Number(a) || 0, Number(r) || 0);
    }
  } catch {}
  try {
    for (const f of git(["ls-files", "--others", "--exclude-standard"]).split("\n").filter(Boolean)) {
      let c = 0;
      try { const t = fs.readFileSync(path.join(repo, f), "utf8"); c = t ? t.split("\n").length - (t.endsWith("\n") ? 1 : 0) : 0; } catch {}
      add(f, c, 0);
    }
  } catch {}
  return areas;
}

// Só a sessão corrente (sid): o PR e o plano mostram o uso desta sessão, não de outras que tocaram a branch.
function sessionsOf(b, sid) {
  const out = [];
  const own = sid ? path.basename(statePath(sid)) : null;
  try {
    for (const f of fs.readdirSync(stateDir)) {
      if (!f.endsWith(".json") || (own && f !== own)) continue;
      try { const s = JSON.parse(fs.readFileSync(path.join(stateDir, f), "utf8")); if (s.branches?.includes(b)) out.push(s); } catch {}
    }
  } catch {}
  return out.sort((a, c) => String(a.startedAt).localeCompare(String(c.startedAt)));
}

// Dados estruturados do uso de IA da branch: fonte única da seção do PR e do histórico.
const sumInto = (dst, src) => { for (const k of [...TOKEN_KEYS, "cacheCreate"]) dst[k] = (dst[k] || 0) + (src[k] || 0); };
const modelOut = (k, v) => ({ input: v.input || 0, output: v.output || 0, cacheRead: v.cacheRead || 0, cacheCreate5m: (v.cacheCreate5m || 0) + (v.cacheCreate || 0), cacheCreate1h: v.cacheCreate1h || 0, tokens: total(v), costUsd: round4(cost(k, v)) });
const round4 = (v) => (v == null ? null : Number(v.toFixed(4)));
const subOut = (x) => ({ type: x.type, model: x.model, runs: x.runs, files: x.files.size, tokens: x.tokens, costUsd: x.known ? round4(x.cost) : null });
function usage(sessions) {
  const models = {};
  const subs = {};
  let dur = 0;
  const addSub = (bag, a) => {
    const x = (bag[`${a.type}|${a.model}`] ||= { type: a.type, model: a.model, runs: 0, files: new Set(), tokens: 0, cost: 0, known: false });
    x.runs++;
    (a.files || []).forEach((f) => x.files.add(f));
    for (const [k, v] of Object.entries(a.models || {})) { x.tokens += total(v); const c = cost(k, v); if (c != null) { x.cost += c; x.known = true; } }
  };
  const list = sessions.map((s) => {
    const ms = s.startedAt && s.endedAt ? new Date(s.endedAt) - new Date(s.startedAt) : 0;
    dur += ms;
    const mine = {};
    for (const [k, v] of Object.entries(s.models || {})) sumInto((models[k] ||= {}), v);
    for (const a of Object.values(s.subagents || {})) {
      if (!Object.keys(a.models || {}).length && !(a.files || []).length) continue;
      addSub(subs, a);
      addSub(mine, a);
      for (const [k, v] of Object.entries(a.models || {})) sumInto((models[k] ||= {}), v);
    }
    return {
      id: String(s.session_id), name: s.name || null, startedAt: s.startedAt || null, endedAt: s.endedAt || null, closed: !!s.closed,
      durationMinutes: Math.max(0, Math.round(ms / 60000)),
      models: Object.fromEntries(Object.entries(s.models || {}).map(([k, v]) => [k, modelOut(k, v)])),
      subagents: Object.values(mine).map(subOut),
    };
  });
  let tok = 0, usdTotal = 0;
  const unpriced = [];
  for (const [k, v] of Object.entries(models)) { tok += total(v); const c = cost(k, v); if (c == null) unpriced.push(k); else usdTotal += c; }
  return {
    sessions: list,
    models: Object.fromEntries(Object.entries(models).map(([k, v]) => [k, modelOut(k, v)])),
    subagents: Object.values(subs).map(subOut),
    lines: lines(),
    unpriced,
    totals: { sessions: sessions.length, durationMinutes: Math.max(0, Math.round(dur / 60000)), tokens: tok, costUsd: round4(usdTotal), pricesAsOf: PRICES_AS_OF },
  };
}

function render(sessions) {
  const u = usage(sessions);
  const md = [MARK_START, "### Uso de IA", "_Custo estimado pelo preço de API por modelo, incluindo cache; não é a fatura._", "", "| Sessão | Nome | Início | Fim | Duração |", "|---|---|---|---|---|"];
  for (const s of u.sessions) md.push(`| \`${s.id.slice(0, 8)}\` | ${s.name ? cell(s.name) : "—"} | ${s.startedAt ? fmtDate(s.startedAt) : "?"} | ${s.closed && s.endedAt ? fmtDate(s.endedAt) : "em andamento"} | ${fmtDur(s.durationMinutes * 60000)} |`);
  md.push("", "| Modelo | Entrada | Saída | Total | Custo estimado (US$) |", "|---|---:|---:|---:|---:|");
  for (const [k, v] of Object.entries(u.models)) md.push(`| ${k} | ${n(v.input)} | ${n(v.output)} | ${n(v.tokens)} | ${usd(v.costUsd)} |`);
  if (u.unpriced.length) md.push("", `_Sem preço para ${u.unpriced.map(cell).join(", ")}._`);
  if (u.subagents.length) {
    md.push("", "| Subagente | Modelo | Execuções | Arquivos alterados | Tokens | Custo estimado (US$) |", "|---|---|---:|---:|---:|---:|");
    for (const x of u.subagents) md.push(`| ${x.type} | ${x.model} | ${x.runs} | ${x.files} | ${n(x.tokens)} | ${usd(x.costUsd)} |`);
  }
  md.push("", "| Área | Linhas alteradas |", "|---|---|");
  for (const [k, v] of Object.entries(u.lines).sort()) md.push(`| ${k} | +${n(v.add)} / −${n(v.del)} em ${v.files} ${v.files === 1 ? "arquivo" : "arquivos"} |`);
  const t = u.totals;
  md.push("", `**Totais:** ${t.sessions} ${t.sessions === 1 ? "sessão" : "sessões"}, ${fmtDur(t.durationMinutes * 60000)} de duração, ${n(t.tokens)} tokens, ${usd(t.costUsd)} estimados.`);
  const acc = accumulated();
  if (acc) md.push(acc);
  md.push(MARK_END);
  return md.join("\n");
}

// Histórico versionado: sessions (custo cumulativo por sessão) e prs (uma entrada por PR, preservada como foi gravada).
const HISTORY_REL = ".claude/ai-usage/history.json";
const historyFile = path.join(repo, ...HISTORY_REL.split("/"));
// Pasta de transcripts do Claude Code para este repo (o caminho com não alfanuméricos vira "-").
const projectDir = () => path.join(os.homedir(), ".claude", "projects", repo.replace(/[^A-Za-z0-9]/g, "-"));
function readHistory() {
  const empty = { pricesAsOf: PRICES_AS_OF, totals: null, sessions: {}, prs: [] };
  if (!fs.existsSync(historyFile)) return empty;
  const raw = JSON.parse(fs.readFileSync(historyFile, "utf8")); // erro sobe ao chamador, que sai em silêncio
  if (Array.isArray(raw)) return { ...empty, prs: raw }; // migração: o array antigo vira prs
  if (!raw || typeof raw !== "object") throw new Error("history.json inválido");
  return { ...empty, ...raw, sessions: raw.sessions || {}, prs: raw.prs || [] };
}
// Recalcula totals a partir de sessions e grava só se o conteúdo mudou (ignora updatedAt).
const sameContent = (h) => JSON.stringify({ ...h, totals: { ...h.totals, updatedAt: null } });
function writeHistory(h) {
  const ids = Object.keys(h.sessions);
  h.totals = {
    sessions: ids.length,
    tokens: ids.reduce((a, id) => a + (h.sessions[id].tokens || 0), 0),
    costUsd: round4(ids.reduce((a, id) => a + (h.sessions[id].costUsd || 0), 0)),
    updatedAt: new Date().toISOString(),
  };
  if (fs.existsSync(historyFile) && sameContent(readHistory()) === sameContent(h)) return false;
  fs.mkdirSync(path.dirname(historyFile), { recursive: true });
  fs.writeFileSync(`${historyFile}.tmp`, `${JSON.stringify(h, null, 2)}\n`);
  fs.renameSync(`${historyFile}.tmp`, historyFile);
  return true;
}
// Entrada cumulativa da sessão: transcript principal + todos os subagentes (dedupe por message.id em cada arquivo).
function sessionEntry(transcript, id, prev) {
  const main = scan(transcript);
  const models = {};
  let mainTokens = 0, mainCost = 0;
  for (const [k, v] of Object.entries(main.models)) {
    models[k] = modelOut(k, v);
    mainTokens += total(v);
    mainCost += cost(k, v) || 0;
  }
  const sub = { runs: 0, tokens: 0, costUsd: 0 };
  let agents = [];
  try { agents = fs.readdirSync(path.join(transcript.replace(/\.jsonl$/, ""), "subagents")).filter((f) => /^agent-.+\.jsonl$/.test(f)); } catch {}
  for (const f of agents) {
    const a = scan(path.join(transcript.replace(/\.jsonl$/, ""), "subagents", f));
    if (!Object.keys(a.models).length && !a.files.size) continue; // execução interna, sem custo
    sub.runs++;
    for (const [k, v] of Object.entries(a.models)) { sub.tokens += total(v); sub.costUsd += cost(k, v) || 0; }
  }
  sub.costUsd = round4(sub.costUsd);
  return {
    name: sessionName(transcript) || prev?.name || null,
    startedAt: main.first || prev?.startedAt || null,
    endedAt: main.last || prev?.endedAt || null,
    prs: prev?.prs || [],
    models,
    subagents: sub,
    tokens: mainTokens + sub.tokens,
    costUsd: round4(mainCost + sub.costUsd),
  };
}
const addPr = (h, sid, pr) => {
  const e = h.sessions[sid];
  if (e) e.prs = [...new Set([...(e.prs || []), pr])].sort((a, b) => a - b);
};
// Atualiza só a sessão corrente (a partir do transcript dela) e grava o histórico.
function refreshCurrent(s) {
  if (!s.session_id || !s.transcript_path || !fs.existsSync(s.transcript_path)) return;
  const h = readHistory();
  const sid = safeId(s.session_id);
  h.sessions[sid] = sessionEntry(s.transcript_path, sid, h.sessions[sid]);
  writeHistory(h);
}
// Linha de acumulado do projeto para a seção do PR, a partir de totals.
function accumulated() {
  try {
    const t = readHistory().totals;
    return t ? `Acumulado do projeto: ${t.sessions} ${t.sessions === 1 ? "sessão" : "sessões"}, ${usd(t.costUsd)} estimados.` : null;
  } catch { return null; }
}
function prUrl(pr) {
  try {
    const m = /github\.com[:/]([^/]+\/[^/]+?)(?:\.git)?$/.exec(git(["remote", "get-url", "origin"]).trim());
    if (m) return `https://github.com/${m[1]}/pull/${pr}`;
  } catch {}
  return null;
}
function appendHistory(pr, url, b, sessions) {
  const h = readHistory();
  let commit = null;
  try { commit = git(["rev-parse", "--short", "HEAD"]).trim(); } catch {}
  if (h.prs.some((e) => e && e.pr === pr && e.commit === commit)) return false;
  const u = usage(sessions);
  h.prs.push({ pr, url: url || prUrl(pr), branch: b, recordedAt: new Date().toISOString(), commit, sessions: u.sessions, lines: u.lines, totals: u.totals });
  for (const s of sessions) {
    const sid = safeId(s.session_id);
    if (s.transcript_path && fs.existsSync(s.transcript_path)) h.sessions[sid] = sessionEntry(s.transcript_path, sid, h.sessions[sid]);
    addPr(h, sid, pr);
  }
  writeHistory(h);
  return true;
}

const current = () => stop(load(input.session_id), input.transcript_path);

// Plano do trabalho: a branch rq<NNNN>-... atualiza docs/planos/RQ<NNNN>-*.md com a mesma seção do PR.
// Só atualiza plano que já existe (o plano é criado à mão); sem plano para a branch, sai calado.
const PLAN_DIR = path.join(repo, "docs", "planos");
function syncPlan(b) {
  const m = /(?:^|\/)rq(\d{4})(?:-|$)/i.exec(b || "");
  if (!m) return;
  let file;
  try { file = fs.readdirSync(PLAN_DIR).find((f) => new RegExp(`^RQ${m[1]}-.*\\.md$`).test(f)); } catch { return; }
  if (!file) return;
  const full = path.join(PLAN_DIR, file);
  const body = fs.readFileSync(full, "utf8");
  const section = render(sessionsOf(b, input.session_id));
  const i = body.indexOf(MARK_START);
  const j = body.indexOf(MARK_END);
  const next = i >= 0 && j > i ? body.slice(0, i) + section + body.slice(j + MARK_END.length) : `${body.trimEnd()}\n\n${section}\n`;
  if (next === body) return;
  fs.writeFileSync(`${full}.tmp`, next);
  fs.renameSync(`${full}.tmp`, full);
}

try {
  if (mode === "ledger") {
    // Varre todos os transcripts do projeto: custo cumulativo por sessão e PRs associados. Uso manual, sem stdin.
    const h = readHistory();
    const dir = projectDir();
    for (const f of fs.readdirSync(dir).filter((x) => x.endsWith(".jsonl"))) {
      const sid = safeId(f.replace(/\.jsonl$/, ""));
      h.sessions[sid] = sessionEntry(path.join(dir, f), sid, h.sessions[sid]);
    }
    for (const e of h.prs) for (const s of e.sessions || []) addPr(h, safeId(s.id), e.pr);
    writeHistory(h);
    console.log(`[ntix] ledger: ${Object.keys(h.sessions).length} sessões, ${usd(h.totals.costUsd)} em ${HISTORY_REL}.`);
    process.exit(0);
  }
  if (!input.session_id) process.exit(0);
  if (mode === "start") {
    const s = load(input.session_id);
    s.transcript_path ||= input.transcript_path;
    s.startedAt ||= new Date().toISOString();
    const nm = (input.session_title && String(input.session_title)) || sessionName(input.transcript_path);
    if (nm) s.name = nm;
    const b = branch();
    if (b && !s.branches.includes(b)) s.branches.push(b);
    save(s);
  } else if (mode === "subagent") {
    const s = load(input.session_id);
    if (input.agent_id && input.agent_transcript_path) recordSubagent(s, safeId(input.agent_id), input.agent_transcript_path, input.agent_type);
    save(s);
  } else if (mode === "stop") {
    // Fim de turno (Stop) e fim de sessão (SessionEnd): grava o estado e atualiza o plano da branch.
    const s = current();
    save(s);
    refreshCurrent(s);
    syncPlan(branch());
  } else if (mode === "render") {
    // Só imprime a seção, sem gh.
    save(current());
    console.log(render(sessionsOf(branch(), input.session_id)));
  } else if (mode === "record") {
    // Registro manual de um PR já aberto: só acrescenta ao histórico, sem commit nem push.
    const pr = Number(process.argv[3]);
    if (!Number.isInteger(pr) || pr <= 0) process.exit(0);
    save(current());
    const b = branch();
    if (appendHistory(pr, null, b, sessionsOf(b, input.session_id))) console.log(`[ntix] Uso de IA do PR #${pr} registrado em ${HISTORY_REL}.`);
  } else if (mode === "pr") {
    const cmd = String(input.tool_input?.command || "");
    if (!new RegExp(AT_COMMAND + String.raw`(?:gh\s+pr\s+(?:create|edit)|git\s+push)\b`, "m").test(cmd)) process.exit(0);
    if (/--body-file\s+\S*ai-usage-/.test(cmd)) process.exit(0); // a própria edição não dispara de novo
    const r = input.tool_response;
    if (r && typeof r === "object" && (r.interrupted || r.is_error || (typeof r.exitCode === "number" && r.exitCode !== 0))) process.exit(0);
    save(current());
    const b = branch();
    let pr;
    try {
      pr = JSON.parse(execFileSync("gh", ["pr", "view", b, "--json", "number,body,state,url"], { cwd: repo, encoding: "utf8", stdio: ["ignore", "pipe", "ignore"], timeout: 20000 }));
    } catch { process.exit(0); }
    if (!pr || pr.state !== "OPEN") process.exit(0);
    // PR novo: acrescenta ao histórico e publica só esse arquivo, em commit próprio.
    if (new RegExp(AT_COMMAND + String.raw`gh\s+pr\s+create\b`, "m").test(cmd) && appendHistory(pr.number, pr.url, b, sessionsOf(b, input.session_id))) {
      const run = (args) => { try { execFileSync("git", args, { cwd: repo, stdio: "ignore", timeout: 30000 }); return true; } catch { return false; } };
      const msg = `Registro de uso de IA do PR #${pr.number}\n\nCo-Authored-By: Claude Haiku 5.5 <noreply@anthropic.com>`;
      if (run(["add", "--", HISTORY_REL]) && run(["commit", "-m", msg, "--", HISTORY_REL])) run(["push", "origin", "HEAD"]);
    }
    const section = render(sessionsOf(b, input.session_id));
    const body = pr.body || "";
    const i = body.indexOf(MARK_START);
    const j = body.indexOf(MARK_END);
    const next = i >= 0 && j > i ? body.slice(0, i) + section + body.slice(j + MARK_END.length) : `${body.trimEnd()}\n\n${section}\n`;
    const tmp = path.join(os.tmpdir(), `ai-usage-${process.pid}.md`);
    fs.writeFileSync(tmp, next);
    try {
      execFileSync("gh", ["pr", "edit", String(pr.number), "--body-file", tmp], { cwd: repo, stdio: "ignore", timeout: 30000 });
      console.log(`[ntix] Uso de IA atualizado no PR #${pr.number}.`);
    } finally { try { fs.unlinkSync(tmp); } catch {} }
  }
} catch {}
process.exit(0);
