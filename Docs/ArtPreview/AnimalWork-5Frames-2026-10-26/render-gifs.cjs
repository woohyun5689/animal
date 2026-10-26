// Converts the selected sprite artwork to GIF previews; never launches Unity.
// Uses the bundled sharp and pngjs packages via NODE_PATH.
const fs = require('fs');
const path = require('path');
const sharp = require('sharp');
const { PNG } = require('pngjs');

const root = path.resolve(__dirname, '../../..');
const sourceDir = path.join(root, 'Docs/ArtDrafts/AnimalWork-5Frames-2026-10-26');
const W = 1020, H = 460, scale = 0.82, ground = 372;
const delays = [180, 220, 100, 200, 300];
const animals = [
  { key: 'Beaver', title: '비버', baselines: [314, 627, 928],
    anchors: [[181, 499.5, 824.5, 1163.5, 1496.5], [180, 513, 840.5, 1147.5, 1497], [180.5, 507, 833.5, 1143.5, 1496.5]] },
  { key: 'Bear', title: '곰', baselines: [310, 628, 930],
    anchors: [[163, 500.5, 804.5, 1121.5, 1474.5], [166, 504, 807.5, 1114, 1475], [160, 501.5, 811.5, 1116.5, 1481.5]] },
  { key: 'Raccoon', title: '너구리', baselines: [321, 647, 939],
    anchors: [[196.5, 512, 815, 1130, 1478.5], [196.5, 520.5, 832, 1127, 1487], [199.5, 528, 837, 1140, 1488]] }
];

// Generated sprites slightly cross the nominal grid. Connected silhouettes
// preserve whole tools and prevent pieces of neighbouring frames appearing.
function silhouettes(png) {
  const { width: w, height: h, data } = png;
  const labels = new Int32Array(w * h), queue = new Int32Array(w * h), parts = [];
  let id = 0;
  for (let seed = 0; seed < labels.length; seed++) {
    if (labels[seed] || data[seed * 4 + 3] < 12) continue;
    id++;
    let head = 0, tail = 1, x0 = w, y0 = h, x1 = 0, y1 = 0;
    queue[0] = seed; labels[seed] = id;
    while (head < tail) {
      const p = queue[head++], x = p % w, y = Math.floor(p / w);
      x0 = Math.min(x0, x); x1 = Math.max(x1, x);
      y0 = Math.min(y0, y); y1 = Math.max(y1, y);
      const neighbors = [x > 0 ? p - 1 : -1, x + 1 < w ? p + 1 : -1,
        y > 0 ? p - w : -1, y + 1 < h ? p + w : -1];
      for (const n of neighbors) if (n >= 0 && !labels[n] && data[n * 4 + 3] >= 12) {
        labels[n] = id; queue[tail++] = n;
      }
    }
    if (tail > 1000) parts.push({ id, x0, y0, x1, y1 });
  }
  // Use feet/lowest extent to assign rows; raised tools extend above the grid.
  parts.sort((a, b) => Math.round((a.y1 - h * .3) / (h / 3)) -
    Math.round((b.y1 - h * .3) / (h / 3)) || a.x0 - b.x0);
  if (parts.length !== 15) throw new Error(`Expected fifteen separate sprites, found ${parts.length}`);
  return { labels, parts, largeIds: new Set(parts.map(p => p.id)) };
}

function extractSprite(png, regions, part) {
  const { width: w, height: h, data } = png;
  const left = Math.max(0, part.x0 - 3), top = Math.max(0, part.y0 - 3);
  const width = Math.min(w - 1, part.x1 + 3) - left + 1;
  const height = Math.min(h - 1, part.y1 + 3) - top + 1;
  const pixels = Buffer.alloc(width * height * 4);
  for (let y = 0; y < height; y++) for (let x = 0; x < width; x++) {
    const sx = left + x, sy = top + y, p = sy * w + sx;
    if (!data[p * 4 + 3]) continue;
    let belongs = regions.labels[p] === part.id;
    if (!belongs && !regions.largeIds.has(regions.labels[p])) {
      // Keep the original anti-aliased edge pixels and small attached details.
      for (let dy = -3; dy <= 3 && !belongs; dy++) for (let dx = -3; dx <= 3; dx++) {
        const nx = sx + dx, ny = sy + dy;
        if (nx >= 0 && nx < w && ny >= 0 && ny < h && regions.labels[ny * w + nx] === part.id) {
          belongs = true; break;
        }
      }
    }
    if (belongs) data.copy(pixels, (y * width + x) * 4, p * 4, p * 4 + 4);
  }
  return { pixels, left, top, width, height };
}

async function cropSprite(png, regions, part) {
  const { pixels, left, top, width, height } = extractSprite(png, regions, part);
  const outWidth = Math.round(width * scale), outHeight = Math.round(height * scale);
  const buffer = await sharp(pixels, { raw: { width, height, channels: 4 } })
    .resize(outWidth, outHeight).png().toBuffer();
  return { buffer, left, top, width, height, outWidth, outHeight };
}

function backdrop(title, active) {
  const actions = ['벌목', '채광', '시공'];
  const panels = actions.map((label, i) => {
    const left = 16 + i * 332, center = left + 162;
    return `<rect x="${left}" y="60" width="324" height="360" rx="18" fill="#213c32" stroke="#3a5547"/>
      <text x="${center}" y="94" text-anchor="middle" font-size="23" font-weight="600" fill="#f1dfb5">${label}</text>
      <path d="M${center - 97} 374h194" stroke="#526b58" stroke-width="1" opacity=".55"/>`;
  }).join('');
  const dots = Array.from({ length: 5 }, (_, i) =>
    `<circle cx="${478 + i * 16}" cy="443" r="${i === active ? 4 : 3}" fill="${i === active ? '#eac075' : '#4d6757'}"/>`).join('');
  return Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="${W}" height="${H}">
    <rect width="${W}" height="${H}" rx="22" fill="#14291f"/>
    <g font-family="Malgun Gothic, Noto Sans CJK KR, sans-serif">
      <text x="26" y="39" font-size="28" font-weight="700" fill="#f5ead2">${title}</text>
      <text x="994" y="37" text-anchor="end" font-size="17" fill="#a9bea8">작업 동작 · 5프레임</text>
      ${panels}${dots}
    </g></svg>`);
}

async function main() {
  const manifest = { date: '2026-10-26', kind: 'sprite artwork GIF previews',
    source: 'User-selected five-frame work sheets; walking excluded.',
    layout: 'One GIF per animal; chop, mine, build from left to right.',
    delaysMs: delays, loopDurationMs: delays.reduce((a, b) => a + b, 0), loop: 'forever',
    notes: 'Original PNGs are unchanged. GIFs use original artwork with cropping, foot-anchor alignment, a fixed scale and presentation labels. No Unity execution or gameplay capture.',
    animals: [] };
  for (const animal of animals) {
    const source = path.join(sourceDir, `${animal.key}Work-5Frames.png`);
    const png = PNG.sync.read(fs.readFileSync(source));
    const regions = silhouettes(png);
    const sprites = await Promise.all(regions.parts.map(p => cropSprite(png, regions, p)));
    const pages = [];
    for (let frame = 0; frame < 5; frame++) {
      const layers = [];
      for (let row = 0; row < 3; row++) {
        const sprite = sprites[row * 5 + frame];
        const anchorX = (animal.anchors[row][frame] - sprite.left) * sprite.outWidth / sprite.width;
        const anchorY = (animal.baselines[row] - sprite.top) * sprite.outHeight / sprite.height;
        layers.push({ input: sprite.buffer, left: Math.round(178 + row * 332 - anchorX), top: Math.round(ground - anchorY) });
      }
      pages.push(await sharp(backdrop(animal.title, frame)).composite(layers).ensureAlpha().raw().toBuffer());
    }
    const output = path.join(__dirname, `${animal.key}Work-5Frames.gif`);
    await sharp(Buffer.concat(pages), { raw: { width: W, height: H * 5, channels: 4, pageHeight: H } })
      .gif({ loop: 0, delay: delays, colours: 256, dither: .6, effort: 7, interFrameMaxError: 0,
        interPaletteMaxError: 0, keepDuplicateFrames: true }).toFile(output);
    // Static poster contact sheet for inspecting the exported artwork layout.
    await sharp(Buffer.concat(pages), { raw: { width: W, height: H * 5, channels: 4 } })
      .png().toFile(path.join(__dirname, `${animal.key}Work-contact.png`));
    const info = await sharp(output, { animated: true }).metadata();
    const record = { animal: animal.key, file: path.basename(output), width: info.width,
      frameHeight: info.pageHeight, pages: info.pages, delay: info.delay, loop: info.loop,
      sourceFile: path.relative(root, source).replaceAll('\\', '/'),
      footAnchors: animal.anchors, groundLines: animal.baselines,
      frames: regions.parts.map(p => ({ x: p.x0, y: p.y0, width: p.x1 - p.x0 + 1, height: p.y1 - p.y0 + 1 })) };
    manifest.animals.push(record);
    console.log(JSON.stringify({ file: output, pages: info.pages, delay: info.delay, loop: info.loop, bytes: fs.statSync(output).size }));
  }
  fs.writeFileSync(path.join(__dirname, 'manifest.json'), JSON.stringify(manifest, null, 2) + '\n');
}
module.exports = { silhouettes, extractSprite };
if (require.main === module) main().catch(error => { console.error(error); process.exitCode = 1; });
