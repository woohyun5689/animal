// Prepare the selected sprite artwork for Resources.Load without invoking Unity.
// The same silhouette extraction and foot anchors were used in the shown GIFs.
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const { PNG } = require('pngjs');
const { silhouettes, extractSprite } = require('./render-gifs.cjs');

const root = path.resolve(__dirname, '../../..');
const artDir = path.join(root, 'Assets/RailwayAnimals/Resources/Art');
const preview = JSON.parse(fs.readFileSync(path.join(__dirname, 'manifest.json'), 'utf8'));
const cell = 400, footX = 188, footY = 336;
// Match the neutral body height to the unchanged walking/idle artwork.
// Use one scale for all fifteen work poses, regardless of the tool's extent.
const pixelsPerUnit = { Beaver: 262, Bear: 265, Raccoon: 257 };
const textureMeta = fs.readFileSync(path.join(artDir, 'BeaverActions-v1.png.meta'), 'utf8');
const textMeta = fs.readFileSync(path.join(artDir, 'BeaverActions-v1-frames.json.meta'), 'utf8');

function writeMeta(filename, template) {
  if (fs.existsSync(filename + '.meta')) return;
  const guid = crypto.randomUUID().replaceAll('-', '');
  fs.writeFileSync(filename + '.meta', template.replace(/^guid: [a-f0-9]+/m, `guid: ${guid}`));
}

const records = [];
for (const animal of preview.animals) {
  const source = path.join(root, animal.sourceFile);
  const png = PNG.sync.read(fs.readFileSync(source));
  const regions = silhouettes(png);
  const atlas = new PNG({ width: cell * 5, height: cell * 3 });
  atlas.data.fill(0);
  const frames = [];
  for (let i = 0; i < 15; i++) {
    const row = Math.floor(i / 5), column = i % 5;
    const sprite = extractSprite(png, regions, regions.parts[i]);
    const cellX = column * cell, cellY = row * cell;
    const anchorX = animal.footAnchors[row][column], anchorY = animal.groundLines[row];
    const left = Math.round(cellX + footX - (anchorX - sprite.left));
    const top = Math.round(cellY + footY - (anchorY - sprite.top));
    if (left < cellX + 4 || top < cellY + 4 ||
        left + sprite.width > cellX + cell - 4 || top + sprite.height > cellY + cell - 4)
      throw new Error(`${animal.animal} frame ${i}: sprite needs a larger transparent gutter`);
    // Copy the source RGBA pixels without scaling, warping or recolouring.
    for (let y = 0; y < sprite.height; y++) {
      const begin = y * sprite.width * 4;
      sprite.pixels.copy(atlas.data, ((top + y) * atlas.width + left) * 4,
        begin, begin + sprite.width * 4);
    }
    frames.push({ x: cellX, y: cellY, width: cell, height: cell,
      anchorX: left + anchorX - sprite.left, anchorY: top + anchorY - sprite.top });
  }
  const name = `${animal.animal}Work-v1`;
  const pngPath = path.join(artDir, name + '.png');
  const jsonPath = path.join(artDir, name + '-frames.json');
  fs.writeFileSync(pngPath, PNG.sync.write(atlas));
  fs.writeFileSync(jsonPath, JSON.stringify({ width: atlas.width, height: atlas.height,
    pixelsPerUnit: pixelsPerUnit[animal.animal], frames }, null, 2) + '\n');
  writeMeta(pngPath, textureMeta);
  writeMeta(jsonPath, textMeta);
  const record = { animal: animal.animal, source: animal.sourceFile,
    texture: path.relative(root, pngPath).replaceAll('\\', '/'),
    metadata: path.relative(root, jsonPath).replaceAll('\\', '/'),
    width: atlas.width, height: atlas.height, frames: frames.length,
    pixelsPerUnit: pixelsPerUnit[animal.animal] };
  records.push(record);
  console.log(JSON.stringify(record));
}
fs.writeFileSync(path.join(__dirname, 'runtime-assets.json'), JSON.stringify({
  date: '2026-10-26', layout: '5 columns x 3 rows: chop, mine, build',
  sourcePixelPolicy: 'Original sheets preserved. Same silhouette crops as the GIF previews, repacked at native pixel size with transparent gutters and unchanged source RGBA.',
  walking: 'Existing four-frame walking and idle sprites remain in use.',
  workTimingFractions: [0.18, 0.22, 0.10, 0.20, 0.30],
  validation: 'Asset preparation only; no Unity, gameplay, tests, compilation validation or builds.',
  assets: records
}, null, 2) + '\n');
