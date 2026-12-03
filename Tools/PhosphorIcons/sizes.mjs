// Makes icon sizes consistent across uGUI prefabs and scenes.
//
// Usage:   node sizes.mjs            apply
//          node sizes.mjs --dry-run  only print what would change
//
// Rules (for every Image that shows an icon replaced via replacements.txt):
// - In a button: the icon is a child of a GameObject with a Button and a background Image, and that
//   button has no label and no layout group. The icon then fills SQUARE_SHARE (or ROUND_SHARE on a
//   circle) of the button, centered (anchors at (1-share)/2 .. (1+share)/2, zero offsets, scale 1),
//   so it scales with the button.
// - Bare: any other icon with a fixed size up to MAX_BARE px gets the nearest SCALE size (ties go up).
// - Every icon Image gets Preserve Aspect, so the square Phosphor glyphs never stretch.
// - Everything else (stretched bare icons, icons beside text, nested-prefab objects) is reported, not changed.
// - Prefab instances that override a changed icon's size or anchors get the new values too.
//
// Edits are text edits on Unity YAML that keep each file's line endings. Save open scenes first.

import { readFileSync, readdirSync, statSync } from 'node:fs';
import { join, relative } from 'node:path';
import { toolDir, projectRoot, writeWithRetry } from './lib.mjs';

// Share of the button the icon box fills. Phosphor glyphs keep ~10% padding inside their square,
// so on a square button 0.84 leaves ~2.5 px around the box on a 30 px HUD button and the glyph
// itself ends up ~70% of the button. Round buttons need more room so the glyph clears the curve.
const SQUARE_SHARE = 0.84;
const ROUND_SHARE = 0.74;
const ROUND_BACKGROUNDS = ['5934c1e690b9da64788bf744abac22b5']; // Assets/Media/Sprites/Circle.png
const SCALE = [16, 20, 24, 32, 40, 48];
const MAX_BARE = 48;
// Objects to leave alone, matched against the end of "file › hierarchy path".
const EXCLUDE = [
  ['AddImageButton/Icon', 'gallery "add image" tile, not an icon button'],
];

const SCRIPT = {
  image: 'fe87c0e1cc204ed48ad3b37840f39efc',
  rawImage: '1344c3c82d62a2a41a3576d8abb8e3ea',
  button: '4e29b1a8efbd4b44bb3f3716e73f07ff',
  toggle: '9085046f02f69544eb97fd06b6048fe2',
  hLayout: '30649d3a9faa99c48a7b1166b86bf2a0',
  vLayout: '59f8146938fff824cb5fd77236b75775',
  gLayout: '8a8695521f0d02e499659fee002a26c2',
  tmp: 'f4688fdb7df04437aeb418b961361dc5',
  text: '5f7201a12d95ffc409449d95f23cf332',
};

const dryRun = process.argv.includes('--dry-run');
const iconGuids = readIconGuids();
const bounds = share => [+((1 - share) / 2).toFixed(4), +((1 + share) / 2).toFixed(4)];

// ---------- pass 1: edit icons defined directly in each prefab/scene ----------
const files = [];
walk(join(projectRoot, 'Assets'), f => /\.(prefab|unity)$/.test(f) && !/[\\/]Plugins[\\/]/.test(f) && files.push(f));
const fileGuid = new Map(files.map(f => [f, readFileSync(f + '.meta', 'utf8').match(/^guid: (\w+)/m)?.[1]]));

const report = [];
const changedRects = new Map(); // prefab guid -> Map(rectFileID -> {prop: value})
const edited = new Map();       // file -> new text

for (const file of files) {
  let text = readFileSync(file, 'utf8');
  if (![...iconGuids.keys()].some(g => text.includes(g))) continue;
  const y = parse(text);
  const rel = relative(projectRoot, file).replace(/\\/g, '/');
  const edits = []; // [docId, prop, newValueText]

  for (const [id, d] of y.docs) {
    const sprite = iconOf(d);
    if (!sprite) continue;
    const isRaw = scriptOf(d) === SCRIPT.rawImage; // RawImage has no Preserve Aspect; the rules below keep its rect square
    const go = ref(d.body, 'm_GameObject');
    const name = y.name(go);
    const icon = iconGuids.get(sprite);
    const where = `${rel} › ${y.path(go)}`;
    const excluded = EXCLUDE.find(([suffix]) => where.endsWith(suffix));
    if (excluded) { report.push({ where, icon, action: 'skip', why: `excluded: ${excluded[1]}` }); continue; }
    const rectId = y.rectOf.get(go);
    if (!rectId) { report.push({ where, icon, action: 'skip', why: 'object comes from a nested prefab (edit it there)' }); continue; }
    const rect = y.docs.get(rectId);
    const anchorMin = vec(rect.body, 'm_AnchorMin'), anchorMax = vec(rect.body, 'm_AnchorMax'), size = vec(rect.body, 'm_SizeDelta');

    const parentGo = y.parentGo(go);
    const parentComps = parentGo ? y.components(parentGo) : [];
    if (parentComps.some(iconOf)) { report.push({ where, icon, action: 'skip', why: `badge drawn on another icon (${size.x}×${size.y}), left as is` }); continue; }

    if (!isRaw && !/^\s*m_PreserveAspect: 1/m.test(d.body)) edits.push([id, 'm_PreserveAspect', '1']);

    const ownComps = y.components(go);
    const has = (comps, s) => comps.some(c => scriptOf(c) === s);
    const parentBg = parentComps.some(c => scriptOf(c) === SCRIPT.image && /m_Sprite: \{fileID: [1-9]/.test(c.body));
    const parentIsButton = has(parentComps, SCRIPT.button) || has(parentComps, SCRIPT.toggle);
    const parentLayout = has(parentComps, SCRIPT.hLayout) || has(parentComps, SCRIPT.vLayout) || has(parentComps, SCRIPT.gLayout);
    const label = parentGo && y.descendants(parentGo).some(g => g !== go && y.components(g).some(c => [SCRIPT.tmp, SCRIPT.text].includes(scriptOf(c))));

    if (parentIsButton && parentBg && !has(ownComps, SCRIPT.button) && !label && !parentLayout) {
      const round = parentComps.some(c => scriptOf(c) === SCRIPT.image && ROUND_BACKGROUNDS.some(g => c.body.includes(`m_Sprite: {fileID: 21300000, guid: ${g}`)));
      const share = round ? ROUND_SHARE : SQUARE_SHARE;
      const [lo, hi] = bounds(share);
      // Scale 1 so the anchors alone decide the size (old icons were padded by scaling them down).
      // A negative x scale mirrors an arrow, so keep its sign.
      const sx = vec(rect.body, 'm_LocalScale').x < 0 ? -1 : 1;
      const target = {
        m_LocalScale: `{x: ${sx}, y: 1, z: 1}`,
        m_AnchorMin: `{x: ${lo}, y: ${lo}}`, m_AnchorMax: `{x: ${hi}, y: ${hi}}`,
        m_AnchoredPosition: '{x: 0, y: 0}', m_SizeDelta: '{x: 0, y: 0}',
      };
      const before = `${fmtRect(anchorMin, anchorMax, size)}`;
      let changed = false;
      for (const [prop, value] of Object.entries(target)) if (field(rect.body, prop) !== value) { edits.push([rectId, prop, value]); changed = true; }
      record(file, rectId, {
        'm_LocalScale.x': sx, 'm_LocalScale.y': 1, 'm_LocalScale.z': 1,
        'm_AnchorMin.x': lo, 'm_AnchorMin.y': lo, 'm_AnchorMax.x': hi, 'm_AnchorMax.y': hi,
        'm_AnchoredPosition.x': 0, 'm_AnchoredPosition.y': 0, 'm_SizeDelta.x': 0, 'm_SizeDelta.y': 0,
      });
      report.push({ where, icon, action: changed ? 'button' : 'ok', why: `${before} → ${Math.round(share * 100)}% of ${round ? 'round' : 'square'} "${y.name(parentGo)}"` });
      continue;
    }

    const stretched = anchorMin.x !== anchorMax.x || anchorMin.y !== anchorMax.y;
    if (stretched) { report.push({ where, icon, action: 'skip', why: `stretched (${fmtRect(anchorMin, anchorMax, size)})${label ? ', has a label' : ''}${parentLayout ? ', parent has a layout group' : ''}` }); continue; }
    const side = Math.max(size.x, size.y);
    if (side > MAX_BARE) { report.push({ where, icon, action: 'skip', why: `${size.x}×${size.y} is larger than ${MAX_BARE} px (probably scaled by its container)` }); continue; }
    const snapped = snap(side);
    if (size.x !== snapped || size.y !== snapped) {
      edits.push([rectId, 'm_SizeDelta', `{x: ${snapped}, y: ${snapped}}`]);
      report.push({ where, icon, action: 'bare', why: `${size.x}×${size.y} → ${snapped}×${snapped}` });
    } else report.push({ where, icon, action: 'ok', why: `${snapped}×${snapped}` });
    record(file, rectId, { 'm_SizeDelta.x': snapped, 'm_SizeDelta.y': snapped });
  }

  // Icons drawn on a child of a scaled icon (e.g. a small "+" badge) keep their ratio: not handled, report only.
  if (edits.length) edited.set(file, applyEdits(text, y, edits));
}

// ---------- pass 2: prefab instances that override a changed icon's rect ----------
for (const file of files) {
  let text = edited.get(file) ?? readFileSync(file, 'utf8');
  if (![...changedRects.keys()].some(g => text.includes(g))) continue;
  let count = 0;
  text = text.replace(/(- target: \{fileID: (-?\d+), guid: (\w+), type: 3\}\r?\n\s+propertyPath: ([\w.]+)\r?\n\s+value: )([^\r\n]*)/g, (all, head, fid, guid, prop, value) => {
    const props = changedRects.get(guid)?.get(fid);
    if (!props || !(prop in props) || String(props[prop]) === value) return all;
    count++;
    return head + props[prop];
  });
  if (count) {
    edited.set(file, text);
    report.push({ where: relative(projectRoot, file).replace(/\\/g, '/'), icon: '', action: 'override', why: `${count} overridden icon rect value(s) updated` });
  }
}

// ---------- output ----------
const order = { button: 0, bare: 1, override: 2, ok: 3, skip: 4 };
report.sort((a, b) => order[a.action] - order[b.action] || a.where.localeCompare(b.where));
for (const r of report) console.log(`${r.action.padEnd(8)} ${r.where}${r.icon ? `  [${r.icon}]` : ''}\n         ${r.why}`);
const n = a => report.filter(r => r.action === a).length;
console.log(`\n${n('button')} in-button icons, ${n('bare')} bare icons, ${n('override')} files with overrides, ${n('ok')} already right, ${n('skip')} skipped`);
if (dryRun) console.log('Dry run: nothing written.');
else {
  for (const [file, text] of edited) writeWithRetry(file, text); // edits keep each file's own line endings
  console.log(`${edited.size} files written.`);
}

// ---------- helpers ----------
function readIconGuids() {
  const map = new Map();
  for (const line of readFileSync(join(toolDir, 'replacements.txt'), 'utf8').split(/\r?\n/)) {
    const m = line.replace(/(^|\s)#(\s|$).*/, '').trim().match(/^(.+?)\s+->\s+(\S+)/);
    if (!m || m[2] === 'keep') continue;
    const guid = readFileSync(join(projectRoot, m[1]) + '.meta', 'utf8').match(/^guid: (\w+)/m)?.[1];
    if (guid) map.set(guid, m[1].split('/').pop());
  }
  return map;
}

function record(file, rectId, props) {
  const guid = fileGuid.get(file);
  if (!guid) return;
  if (!changedRects.has(guid)) changedRects.set(guid, new Map());
  changedRects.get(guid).set(rectId, props);
}

function snap(v) {
  let best = SCALE[0];
  for (const s of SCALE) if (Math.abs(s - v) <= Math.abs(best - v)) best = s; // "<=" lets ties go up
  return best;
}

function walk(dir, visit) {
  for (const name of readdirSync(dir)) {
    const full = join(dir, name);
    if (statSync(full).isDirectory()) walk(full, visit); else visit(full);
  }
}

function parse(text) {
  const docs = new Map();
  const heads = [...text.matchAll(/^--- !u!(\d+) &(-?\d+)( stripped)?[^\n]*\n/gm)];
  heads.forEach((h, i) => {
    const start = h.index + h[0].length;
    const end = i + 1 < heads.length ? heads[i + 1].index : text.length;
    docs.set(h[2], { cls: h[1], stripped: !!h[3], start, end, body: text.slice(start, end) });
  });
  const rectOf = new Map(), goOfRect = new Map(), compsOf = new Map();
  for (const [id, d] of docs) {
    const go = ref(d.body, 'm_GameObject');
    if (!go) continue;
    if (d.cls === '224' && !d.stripped) { rectOf.set(go, id); goOfRect.set(id, go); }
    if (!compsOf.has(go)) compsOf.set(go, []);
    compsOf.get(go).push(d);
  }
  const name = go => docs.get(go)?.body.match(/^\s*m_Name: (.*)$/m)?.[1]?.trim() ?? '?';
  const parentGo = go => goOfRect.get(ref(docs.get(rectOf.get(go))?.body ?? '', 'm_Father'));
  const children = go => [...(docs.get(rectOf.get(go))?.body.matchAll(/^\s*- \{fileID: (-?\d+)\}/gm) ?? [])].map(m => goOfRect.get(m[1])).filter(Boolean);
  const descendants = go => children(go).flatMap(c => [c, ...descendants(c)]);
  const path = go => { const parts = []; for (let g = go, i = 0; g && i < 30; g = parentGo(g), i++) parts.unshift(name(g)); return parts.join('/'); };
  return { docs, rectOf, name, parentGo, descendants, path, components: go => compsOf.get(go) ?? [] };
}

function applyEdits(text, y, edits) {
  // Apply from the end of the file so earlier offsets stay valid.
  const byDoc = new Map();
  for (const [id, prop, value] of edits) {
    if (!byDoc.has(id)) byDoc.set(id, []);
    byDoc.get(id).push([prop, value]);
  }
  const ids = [...byDoc.keys()].sort((a, b) => y.docs.get(b).start - y.docs.get(a).start);
  for (const id of ids) {
    const d = y.docs.get(id);
    let body = text.slice(d.start, d.end);
    for (const [prop, value] of byDoc.get(id)) {
      const re = new RegExp(`^(\\s*${prop}: )[^\\r\\n]*`, 'm');
      if (!re.test(body)) throw new Error(`${prop} not found in object ${id}`);
      body = body.replace(re, `$1${value}`);
    }
    text = text.slice(0, d.start) + body + text.slice(d.end);
  }
  return text;
}

/** The icon GUID an Image (m_Sprite) or RawImage (m_Texture) shows, if it is one of the replaced icons. */
function iconOf(d) {
  if (d.cls !== '114') return null;
  const s = scriptOf(d);
  const prop = s === SCRIPT.image ? 'm_Sprite' : s === SCRIPT.rawImage ? 'm_Texture' : null;
  const guid = prop && d.body.match(new RegExp(`^\\s*${prop}: \\{fileID: -?\\d+(?:, guid: (\\w+))?`, 'm'))?.[1];
  return guid && iconGuids.has(guid) ? guid : null;
}

function scriptOf(d) { return d.body.match(/^\s*m_Script: \{fileID: \d+, guid: (\w+)/m)?.[1]; }
function ref(body, prop) { return body.match(new RegExp(`^\\s*${prop}: \\{fileID: (-?\\d+)\\}`, 'm'))?.[1]; }
function field(body, prop) { return body.match(new RegExp(`^\\s*${prop}: ([^\\r\\n]*)`, 'm'))?.[1]?.trim(); }
function vec(body, prop) {
  const v = field(body, prop) ?? '';
  return { x: parseFloat(v.match(/x: (-?[\d.e-]+)/)?.[1] ?? 'NaN'), y: parseFloat(v.match(/y: (-?[\d.e-]+)/)?.[1] ?? 'NaN') };
}
function fmtRect(min, max, size) {
  return min.x === max.x && min.y === max.y ? `${size.x}×${size.y}` : `anchors ${min.x},${min.y}–${max.x},${max.y} +${size.x}×${size.y}`;
}
