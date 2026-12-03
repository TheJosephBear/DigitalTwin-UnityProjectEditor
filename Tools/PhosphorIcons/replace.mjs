// Replaces the project's icons with Phosphor icons, as listed in replacements.txt,
// and writes replacements.html: a sheet of every old -> new pair to check and iterate on.
//
// Usage:   node replace.mjs             apply replacements.txt, then write the sheet
//          node replace.mjs --dry-run   only write the sheet (Assets is not touched)
//
// How it works
// - Each PNG is overwritten in place, so its GUID stays and no prefab, scene, USS or UXML needs editing.
// - Before the first overwrite, the PNG and its .meta are copied to originals/ (keep that folder in git).
//   Setting an entry back to "keep" restores the original.
// - Every icon is rendered white, so Unity tints it to any color: uGUI icons through ThemedIcon, the survey
//   through IconTheme.uss, both set from Resources/IconTheme.asset. color=#rrggbb is only for a real exception.
// - Size: 64×64 px (size=N to change). Always square, so all icons share the same padding;
//   Images showing them should use Preserve Aspect (sizes.mjs sets it).
// - For sprites, Pixels Per Unit is scaled with the pixel size, so native size (SetNativeSize,
//   SpriteRenderer world size) doesn't change.
// - Files are only written when their bytes change, so Unity reimports just what changed.
// - custom/<name>.svg is used before a Phosphor icon of that name: for icons Phosphor lacks, drawn in its style.

import { readFileSync, writeFileSync, existsSync, mkdirSync, copyFileSync, readdirSync, statSync } from 'node:fs';
import { join, dirname, basename, relative } from 'node:path';
import { PNG } from 'pngjs';
import { toolDir, projectRoot, phosphorIcons, suggest, createRenderer, writeWithRetry } from './lib.mjs';

const DEFAULT_SIZE = 64;
const args = process.argv.slice(2);
const dryRun = args.includes('--dry-run');
for (const a of args) if (a !== '--dry-run') fail(`Unknown option ${a}. Usage: node replace.mjs [--dry-run]`);

let icons;
try { icons = phosphorIcons('regular'); } catch (e) { fail(e.message); }
const render = await createRenderer();
const originalsDir = join(toolDir, 'originals');
const entries = parseMapping(readFileSync(join(toolDir, 'replacements.txt'), 'utf8'));

// ---------- apply ----------
const results = [];
for (const e of entries) {
  const r = { ...e, problems: [] };
  results.push(r);
  const assetPath = join(projectRoot, e.path);
  const metaPath = assetPath + '.meta';
  const origPath = join(originalsDir, e.path);
  const origMetaPath = origPath + '.meta';

  if (!existsSync(assetPath) || !existsSync(metaPath)) { r.status = 'error'; r.problems.push('File or its .meta not found'); continue; }

  let hasOriginal = existsSync(origPath) && existsSync(origMetaPath);
  r.guid = readGuid(readFileSync(metaPath, 'utf8'));

  if (e.target === 'keep') {
    r.oldBytes = readFileSync(hasOriginal ? origPath : assetPath);
    r.status = 'kept';
    if (hasOriginal && !dryRun) {
      const restoredPng = writeIfChanged(assetPath, r.oldBytes);
      const restoredMeta = writeIfChanged(metaPath, withPPU(readFileSync(metaPath, 'utf8'), readFileSync(origMetaPath, 'utf8'), 1));
      if (restoredPng || restoredMeta) r.status = 'restored';
    }
    continue;
  }

  const customSvg = join(toolDir, 'custom', `${e.target}.svg`);
  const svgFile = existsSync(customSvg) ? customSvg : icons.names.has(e.target) ? icons.svgPath(e.target) : null;
  if (!svgFile) {
    r.status = 'error';
    const close = suggest(e.target, icons.list);
    r.problems.push(`No Phosphor icon "${e.target}"${close.length ? ` (maybe: ${close.join(', ')})` : ''}`);
    r.oldBytes = readFileSync(hasOriginal ? origPath : assetPath);
    continue;
  }

  if (!hasOriginal && !dryRun) {
    mkdirSync(dirname(origPath), { recursive: true });
    copyFileSync(assetPath, origPath);
    copyFileSync(metaPath, origMetaPath);
    hasOriginal = true;
  }
  r.oldBytes = readFileSync(hasOriginal ? origPath : assetPath);
  const origMeta = readFileSync(hasOriginal ? origMetaPath : metaPath, 'utf8');

  let orig;
  try { orig = PNG.sync.read(r.oldBytes); } catch (err) { r.status = 'error'; r.problems.push(`Can't read the original PNG: ${err.message}`); continue; }

  r.autoColor = !e.color;
  r.color = e.color ?? [255, 255, 255];
  // Always square, so every icon has the same padding and the same visual size in an equal rect.
  const w = e.size ?? DEFAULT_SIZE, h = w;
  r.newSize = [w, h];
  r.oldSize = [orig.width, orig.height];
  r.newBytes = render(readFileSync(svgFile, 'utf8'), { width: w, height: h, color: r.color });

  if (dryRun) { r.status = 'preview'; continue; }
  const pngChanged = writeIfChanged(assetPath, r.newBytes);
  const metaChanged = writeIfChanged(metaPath, withPPU(readFileSync(metaPath, 'utf8'), origMeta, w / orig.width));
  r.status = pngChanged || metaChanged ? 'replaced' : 'unchanged';
}

// ---------- references (for the sheet) ----------
const refs = findReferences(new Set(results.map(r => r.guid).filter(Boolean)));
for (const r of results) r.usedIn = refs.get(r.guid) ?? [];

writeFileSync(join(toolDir, 'replacements.html'), sheet(results));

// ---------- report ----------
const count = s => results.filter(r => r.status === s).length;
const parts = dryRun
  ? [`${count('preview')} previewed`]
  : [`${count('replaced')} replaced`, `${count('unchanged')} unchanged`, `${count('restored')} restored`];
console.log(`${parts.join(', ')}, ${count('kept')} kept, ${count('error')} errors`);
console.log(`Sheet: ${relative(process.cwd(), join(toolDir, 'replacements.html')) || 'replacements.html'}`);
for (const r of results.filter(r => r.status === 'error')) console.error(`  ${r.path}: ${r.problems.join('; ')}`);
if (count('error')) process.exitCode = 1;

// ---------- helpers ----------
function parseMapping(text) {
  const out = [];
  const seen = new Set();
  text.split(/\r?\n/).forEach((line, i) => {
    const noteAt = line.search(/(^|\s)#(\s|$)/);
    const note = noteAt >= 0 ? line.slice(noteAt).replace(/^\s*#/, '').trim() : '';
    const body = (noteAt >= 0 ? line.slice(0, noteAt) : line).trim();
    if (!body) return;
    const m = body.match(/^(.+?)\s+->\s+(\S+)((?:\s+\w+=\S+)*)$/);
    if (!m) fail(`replacements.txt line ${i + 1}: expected "<path> -> <phosphor name | keep>"`);
    const entry = { path: m[1].trim().replace(/\\/g, '/'), target: m[2].toLowerCase().replace(/^ph[-:]/, ''), note, line: i + 1 };
    for (const [, key, value] of m[3].matchAll(/(\w+)=(\S+)/g)) {
      if (key === 'size') {
        entry.size = parseInt(value, 10);
        if (!(entry.size > 0 && entry.size <= 1024)) fail(`replacements.txt line ${i + 1}: bad size "${value}"`);
      } else if (key === 'color') {
        const c = value.match(/^#?([0-9a-f]{6})$/i);
        if (!c) fail(`replacements.txt line ${i + 1}: color must look like #1f2937`);
        entry.color = [0, 2, 4].map(k => parseInt(c[1].slice(k, k + 2), 16));
      } else fail(`replacements.txt line ${i + 1}: unknown option "${key}" (use size= or color=)`);
    }
    if (seen.has(entry.path)) fail(`replacements.txt line ${i + 1}: ${entry.path} is listed twice`);
    seen.add(entry.path);
    out.push(entry);
  });
  return out;
}

function readGuid(meta) {
  return meta.match(/^guid: ([0-9a-f]{32})/m)?.[1];
}

/** Copies the original sprite Pixels Per Unit, multiplied by `ratio`, into `meta`. Non-sprites are left alone. */
function withPPU(meta, origMeta, ratio) {
  if (!/^\s*textureType: 8\s*$/m.test(origMeta)) return meta;
  const ppu = parseFloat(origMeta.match(/^(\s*)spritePixelsToUnits: (\S+)/m)?.[2]);
  if (!(ppu > 0)) return meta;
  const value = +(ppu * ratio).toFixed(4);
  // LF like the repository (and Unity) store metas; some working copies have CRLF, which would show as whole-file diffs.
  return meta.replace(/\r\n/g, '\n').replace(/^([ \t]*)spritePixelsToUnits: \S+/m, `$1spritePixelsToUnits: ${value}`);
}

function writeIfChanged(path, data) {
  const bytes = Buffer.isBuffer(data) ? data : Buffer.from(data, 'utf8');
  if (existsSync(path) && readFileSync(path).equals(bytes)) return false;
  writeWithRetry(path, bytes);
  return true;
}

/** Map of guid -> project files (scenes, prefabs, USS, UXML, ...) that reference it. */
function findReferences(guids) {
  const exts = /\.(unity|prefab|asset|mat|uss|uxml|tss|controller|anim|preset)$/;
  const found = new Map();
  const walk = dir => {
    for (const name of readdirSync(dir)) {
      const full = join(dir, name);
      if (statSync(full).isDirectory()) { walk(full); continue; }
      if (!exts.test(name)) continue;
      const text = readFileSync(full, 'latin1');
      for (const m of text.matchAll(/guid[:=] ?([0-9a-f]{32})/g)) {
        if (!guids.has(m[1])) continue;
        const rel = relative(projectRoot, full).replace(/\\/g, '/');
        const list = found.get(m[1]) ?? [];
        if (!list.includes(rel)) list.push(rel);
        found.set(m[1], list);
      }
    }
  };
  walk(join(projectRoot, 'Assets'));
  return found;
}

function sheet(results) {
  const esc = s => String(s).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
  const uri = b => `data:image/png;base64,${b.toString('base64')}`;
  const hex = c => '#' + c.map(v => v.toString(16).padStart(2, '0')).join('');
  const shortPath = p => p.replace(/^Assets\/_Features\/RuntimeCore\/Features\/(SpecificFeatures|RuntimeUtilites)\//, '…/').replace(/^Assets\//, '');

  const card = r => {
    const name = basename(r.path);
    const changed = r.newBytes;
    const badges = [];
    if (r.status === 'error') badges.push('<span class="badge bad">error</span>');
    if (r.status === 'restored') badges.push('<span class="badge">restored</span>');
    if (!r.usedIn.length) badges.push('<span class="badge muted">unused</span>');
    const used = r.usedIn.length
      ? `<details><summary>Used in ${r.usedIn.length} file${r.usedIn.length > 1 ? 's' : ''}</summary><ul>${r.usedIn.map(u => `<li title="${esc(u)}">${esc(shortPath(u))}</li>`).join('')}</ul></details>`
      : '';
    const target = r.target === 'keep'
      ? '<span class="muted">kept as is</span>'
      : `<a href="https://phosphoricons.com/?q=${encodeURIComponent(r.target)}" target="_blank" rel="noopener">${esc(r.target)}</a>`;
    const meta = changed
      ? `<div class="meta">${r.oldSize.join('×')} → ${r.newSize.join('×')} px · <span class="swatch" style="background:${hex(r.color)}"></span>${hex(r.color)}${r.autoColor ? '' : ' (set)'}</div>`
      : '';
    return `<article class="card${r.status === 'error' ? ' error' : ''}" data-search="${esc((name + ' ' + r.target + ' ' + r.path + ' ' + r.note).toLowerCase())}">
  <div class="pair">
    <div class="tile">${r.oldBytes ? `<img src="${uri(r.oldBytes)}" alt="">` : ''}</div>
    ${changed ? `<span class="arrow">→</span><div class="tile"><img src="${uri(r.newBytes)}" alt=""></div>
    <div class="smalls"><div class="tile s32"><img src="${uri(r.newBytes)}" alt=""></div><div class="tile s20"><img src="${uri(r.newBytes)}" alt=""></div></div>` : ''}
  </div>
  <div class="name" title="${esc(r.path)}">${esc(name)} ${badges.join(' ')}</div>
  <div class="target">${target}</div>
  ${meta}
  ${r.note ? `<div class="note">${esc(r.note)}</div>` : ''}
  ${r.problems.map(p => `<div class="problem">${esc(p)}</div>`).join('')}
  <div class="where">line ${r.line} · ${esc(dirname(r.path).replace(/^Assets\//, ''))}</div>
  ${used}
</article>`;
  };

  const errors = results.filter(r => r.status === 'error');
  const swapped = results.filter(r => r.newBytes);
  const kept = results.filter(r => r.target === 'keep');
  const section = (title, list, hint) => list.length
    ? `<section><h2>${title} <span class="count">${list.length}</span></h2>${hint ? `<p class="hint">${hint}</p>` : ''}<div class="grid">${list.map(card).join('\n')}</div></section>`
    : '';

  return `<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Icon Replacements</title>
<style>
  :root { --bg:#f6f7f9; --card:#fff; --text:#1f2937; --muted:#6b7280; --line:#e5e7eb; --accent:#2563eb; --bad:#dc2626; --tile:#8b95a5; }
  body[data-bg="light"] { --tile:#ffffff; }
  body[data-bg="dark"] { --tile:#1f2937; }
  * { box-sizing:border-box; }
  body { margin:0; background:var(--bg); color:var(--text); font:14px/1.4 system-ui, -apple-system, "Segoe UI", sans-serif; }
  header { position:sticky; top:0; z-index:1; background:rgba(246,247,249,.95); backdrop-filter:blur(6px); border-bottom:1px solid var(--line); padding:12px 16px; display:flex; flex-wrap:wrap; gap:12px; align-items:center; }
  h1 { font-size:17px; margin:0 12px 0 0; }
  .stats { color:var(--muted); }
  .controls { margin-left:auto; display:flex; gap:8px; align-items:center; flex-wrap:wrap; }
  input[type=search] { padding:6px 10px; border:1px solid var(--line); border-radius:6px; min-width:200px; font:inherit; }
  .bgs button { border:1px solid var(--line); background:#fff; padding:5px 10px; border-radius:6px; cursor:pointer; font:inherit; }
  .bgs button[aria-pressed=true] { border-color:var(--accent); color:var(--accent); }
  main { padding:16px; max-width:1500px; margin:0 auto; }
  h2 { font-size:15px; margin:20px 0 6px; } .count { color:var(--muted); font-weight:normal; }
  .hint { color:var(--muted); margin:0 0 10px; }
  .grid { display:grid; grid-template-columns:repeat(auto-fill, minmax(240px, 1fr)); gap:12px; }
  .card { background:var(--card); border:1px solid var(--line); border-radius:8px; padding:12px; min-width:0; }
  .card.error { border-color:var(--bad); }
  .pair { display:flex; align-items:center; gap:8px; margin-bottom:8px; }
  .tile { width:72px; height:72px; border-radius:6px; background:var(--tile); display:grid; place-items:center; padding:6px; flex:none; }
  .tile img { max-width:100%; max-height:100%; display:block; }
  .smalls { display:flex; flex-direction:column; gap:4px; }
  .tile.s32 { width:40px; height:40px; padding:4px; } .tile.s32 img { width:32px; height:32px; object-fit:contain; }
  .tile.s20 { width:28px; height:28px; padding:4px; } .tile.s20 img { width:20px; height:20px; object-fit:contain; }
  .arrow { color:var(--muted); font-size:18px; }
  .name { font-weight:600; overflow-wrap:anywhere; }
  .target a { color:var(--accent); text-decoration:none; } .target a:hover { text-decoration:underline; }
  .meta, .where, .muted { color:var(--muted); font-size:12px; }
  .swatch { display:inline-block; width:10px; height:10px; border-radius:2px; border:1px solid var(--line); margin-right:4px; vertical-align:-1px; }
  .note { margin-top:4px; font-size:12px; }
  .problem { margin-top:4px; color:var(--bad); font-size:12px; }
  .badge { font-size:11px; font-weight:normal; padding:1px 6px; border-radius:10px; background:#e0e7ff; color:#3730a3; }
  .badge.bad { background:#fee2e2; color:var(--bad); } .badge.muted { background:#f3f4f6; color:var(--muted); }
  details { margin-top:6px; font-size:12px; } summary { cursor:pointer; color:var(--muted); }
  details ul { margin:4px 0 0; padding-left:16px; } details li { overflow-wrap:anywhere; }
  .hidden { display:none; }
  @media (max-width:600px) { .controls { margin-left:0; width:100%; } input[type=search] { flex:1; min-width:0; } }
</style>
</head>
<body data-bg="mid">
<header>
  <h1>Icon Replacements</h1>
  <span class="stats">${swapped.length} replaced · ${kept.length} kept${errors.length ? ` · <b style="color:var(--bad)">${errors.length} errors</b>` : ''} · ${dryRun ? 'preview only, Assets not changed' : 'applied'} · ${new Date().toLocaleString('en-GB')}</span>
  <div class="controls">
    <input type="search" id="q" placeholder="Filter by name, icon, path…">
    <div class="bgs" role="group" aria-label="Tile background">
      <button data-bg="mid" aria-pressed="true">Mid</button><button data-bg="light" aria-pressed="false">Light</button><button data-bg="dark" aria-pressed="false">Dark</button>
    </div>
  </div>
</header>
<main>
${section('Errors', errors, 'Fix these lines in replacements.txt.')}
${section('Replaced', swapped, 'Old → new at 64 px, then the new icon at 32 and 20 px. Edit Tools/PhosphorIcons/replacements.txt and run <code>node replace.mjs</code> again.')}
${section('Kept', kept, 'Not icons, or no Phosphor equivalent. Give one a Phosphor name to replace it.')}
</main>
<script>
  const q = document.getElementById('q');
  q.addEventListener('input', () => {
    const t = q.value.trim().toLowerCase();
    document.querySelectorAll('.card').forEach(c => c.classList.toggle('hidden', !!t && !c.dataset.search.includes(t)));
  });
  document.querySelectorAll('.bgs button').forEach(b => b.addEventListener('click', () => {
    document.body.dataset.bg = b.dataset.bg;
    document.querySelectorAll('.bgs button').forEach(x => x.setAttribute('aria-pressed', x === b));
  }));
</script>
</body>
</html>
`;
}

function fail(msg) {
  console.error(msg);
  process.exit(1);
}
