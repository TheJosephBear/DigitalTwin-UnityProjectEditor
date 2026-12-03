// Renders Phosphor icons to white, transparent PNGs for Unity.
//
// Setup (once):   cd Tools/PhosphorIcons && npm install
// Usage:          node render.mjs [options] [icon names...]
//
//   (no names)        render the names listed in icons.txt
//   --all             render every icon of the chosen weight
//   --size 64         output size in px; several sizes: --size 32,64  (files get an @32 / @64 suffix)
//   --weight regular  thin | light | regular | bold | fill | duotone
//   --out <dir>       output folder (default: Assets/Media/Sprites/Phosphor)
//   --prefix ph-      file-name prefix, so sprites are easy to find in Unity's object picker
//
// Every pixel's RGB is forced to white and only the alpha (anti-aliased coverage) is kept.
// The icons tint correctly in Unity, and filtered edges never pick up dark fringes.
// Files whose bytes haven't changed are not rewritten, so Unity doesn't reimport them.

import { readFileSync, writeFileSync, mkdirSync, existsSync } from 'node:fs';
import { join, resolve, relative } from 'node:path';
import { fileURLToPath } from 'node:url';
import { toolDir, projectRoot, phosphorIcons, suggest, createRenderer } from './lib.mjs';

// ---------- arguments ----------
const opts = {
  all: false,
  sizes: [64],
  weight: 'regular',
  out: join(projectRoot, 'Assets', 'Media', 'Sprites', 'Phosphor'),
  prefix: 'ph-',
};
const names = [];
const argv = process.argv.slice(2);
for (let i = 0; i < argv.length; i++) {
  const a = argv[i];
  const next = () => {
    if (i + 1 >= argv.length) fail(`Missing value after ${a}`);
    return argv[++i];
  };
  switch (a) {
    case '--all': opts.all = true; break;
    case '--size':
    case '--sizes':
      opts.sizes = next().split(',').map(s => parseInt(s, 10));
      if (opts.sizes.some(s => !(s > 0 && s <= 1024))) fail('--size needs positive numbers, e.g. --size 32,64');
      break;
    case '--weight': opts.weight = next(); break;
    case '--out': opts.out = resolve(process.cwd(), next()); break;
    case '--prefix': opts.prefix = next(); break;
    case '-h':
    case '--help':
      console.log(readFileSync(fileURLToPath(import.meta.url), 'utf8').split('\n').filter(l => l.startsWith('//')).map(l => l.slice(3)).join('\n'));
      process.exit(0);
    default:
      if (a.startsWith('--')) fail(`Unknown option ${a} (see --help)`);
      names.push(a);
  }
}

let icons;
try { icons = phosphorIcons(opts.weight); } catch (e) { fail(e.message); }

let wanted;
if (opts.all) wanted = icons.list;
else if (names.length) wanted = names;
else wanted = readFileSync(join(toolDir, 'icons.txt'), 'utf8')
  .split(/\r?\n/)
  .map(l => l.replace(/#.*/, '').trim())
  .filter(Boolean);
wanted = [...new Set(wanted.map(n => n.toLowerCase().replace(/^ph[-:]/, '')))];

const render = await createRenderer();

// ---------- render ----------
mkdirSync(opts.out, { recursive: true });
let written = 0, unchanged = 0;
const missing = [];

for (const name of wanted) {
  if (!icons.names.has(name)) { missing.push(name); continue; }
  const svg = readFileSync(icons.svgPath(name), 'utf8');
  for (const size of opts.sizes) {
    const file = `${opts.prefix}${name}${opts.sizes.length > 1 ? `@${size}` : ''}.png`;
    const png = render(svg, { width: size });
    const target = join(opts.out, file);
    if (existsSync(target) && readFileSync(target).equals(png)) { unchanged++; continue; }
    writeFileSync(target, png);
    written++;
  }
}

console.log(`${written} written, ${unchanged} unchanged -> ${relative(process.cwd(), opts.out) || '.'}`);
if (missing.length) {
  console.error(`\nNot found in Phosphor ${opts.weight} (${missing.length}):`);
  for (const m of missing) {
    const close = suggest(m, icons.list);
    console.error(`  ${m}${close.length ? `   maybe: ${close.join(', ')}` : ''}`);
  }
  process.exitCode = 1;
}

function fail(msg) {
  console.error(msg);
  process.exit(1);
}
