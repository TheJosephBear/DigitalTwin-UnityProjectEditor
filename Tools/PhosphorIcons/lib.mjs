// Shared helpers for render.mjs and replace.mjs.

import { existsSync, readdirSync, writeFileSync } from 'node:fs';

/** writeFileSync that retries for a few seconds while Unity holds the file during a reimport. */
export function writeWithRetry(path, data) {
  for (let attempt = 1; ; attempt++) {
    try { writeFileSync(path, data); return; }
    catch (err) {
      if (attempt >= 40 || !['UNKNOWN', 'EBUSY', 'EPERM'].includes(err.code)) throw err;
      Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, 250);
    }
  }
}
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import zlib from 'node:zlib';

export const toolDir = dirname(fileURLToPath(import.meta.url));
export const projectRoot = resolve(toolDir, '..', '..');
const coreAssets = join(toolDir, 'node_modules', '@phosphor-icons', 'core', 'assets');

/** Lists the Phosphor icons of one weight. Throws with a readable message when they aren't installed. */
export function phosphorIcons(weight = 'regular') {
  if (!existsSync(coreAssets)) throw new Error(`Phosphor icons not found. Run "npm install" in ${toolDir} first.`);
  const dir = join(coreAssets, weight);
  if (!existsSync(dir)) throw new Error(`Unknown weight "${weight}". Available: ${readdirSync(coreAssets).join(', ')}`);
  // Non-regular weights carry the weight in the file name: house-bold.svg
  const suffix = weight === 'regular' ? '' : `-${weight}`;
  const list = readdirSync(dir)
    .filter(f => f.endsWith('.svg'))
    .map(f => f.slice(0, -4 - suffix.length))
    .sort();
  return { list, names: new Set(list), svgPath: name => join(dir, `${name}${suffix}.svg`) };
}

/** Up to six icon names that look like the unknown one. */
export function suggest(name, list) {
  const parts = name.split('-');
  return list.filter(a => parts.some(p => p.length > 2 && (a.includes(p) || (a.length > 2 && p.includes(a))))).slice(0, 6);
}

/**
 * Returns render(svg, { width, height, color }) -> PNG bytes.
 * The icon is drawn as a square of min(width, height), centered on the canvas.
 * Every pixel gets `color` and only the alpha (anti-aliased coverage) is kept, so filtered edges
 * never pick up dark fringes. resvg is loaded lazily so --help works before npm install.
 */
export async function createRenderer() {
  const { Resvg } = await import('@resvg/resvg-js');
  return (svg, { width, height = width, color = [255, 255, 255] }) => {
    const side = Math.min(width, height);
    const img = new Resvg(svg, { fitTo: { mode: 'width', value: side } }).render();
    const src = Buffer.from(img.pixels); // RGBA
    const out = Buffer.alloc(width * height * 4);
    for (let i = 0; i < out.length; i += 4) { out[i] = color[0]; out[i + 1] = color[1]; out[i + 2] = color[2]; }
    const ox = (width - img.width) >> 1, oy = (height - img.height) >> 1;
    for (let y = 0; y < img.height; y++)
      for (let x = 0; x < img.width; x++)
        out[((y + oy) * width + x + ox) * 4 + 3] = src[(y * img.width + x) * 4 + 3];
    return encodePng(width, height, out);
  };
}

/** Minimal RGBA8 PNG encoder (no extra dependency). */
export function encodePng(w, h, rgba) {
  const stride = w * 4;
  const raw = Buffer.alloc((stride + 1) * h);
  for (let y = 0; y < h; y++) rgba.copy(raw, y * (stride + 1) + 1, y * stride, (y + 1) * stride); // filter byte 0 = None
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(w, 0);
  ihdr.writeUInt32BE(h, 4);
  ihdr[8] = 8; // bit depth
  ihdr[9] = 6; // colour type RGBA
  return Buffer.concat([
    Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]),
    chunk('IHDR', ihdr),
    chunk('IDAT', zlib.deflateSync(raw, { level: 9 })),
    chunk('IEND', Buffer.alloc(0)),
  ]);
}

function chunk(type, data) {
  const typed = Buffer.concat([Buffer.from(type, 'ascii'), data]);
  const out = Buffer.alloc(8 + data.length + 4);
  out.writeUInt32BE(data.length, 0);
  typed.copy(out, 4);
  out.writeUInt32BE(zlib.crc32(typed), 8 + data.length);
  return out;
}
