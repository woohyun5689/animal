// Produces an illustrated pose study, without opening or building the game.
// This is a hand-authored 3D joint rig, not motion capture or OpenPose inference.
const fs = require('fs');
const path = require('path');
const sharp = require('sharp');

const ROOT = path.resolve(__dirname, '../../..');
const N = 12, W = 1080, H = 660;
const TAU = Math.PI * 2;
const radians = d => d * Math.PI / 180;
const yaw = radians(36), elevation = radians(14);
const sx = Math.sin(yaw), sy = Math.cos(yaw);
const near = '#f4ae65', far = '#73c7e7', ink = '#e8e5d8';
const mod = (n, m) => ((n % m) + m) % m;
const clamp = (v, a, b) => Math.max(a, Math.min(b, v));
const mix = (a, b, t) => a + (b - a) * t;
const smooth = t => t * t * (3 - 2 * t);
const fmt = n => Number(n.toFixed(3));

// Positive X is forward. Negative Y is the side nearest the camera.
function project(p, view) {
  const [x, y, z] = p;
  return [view.x + view.scale * (sx * x + sy * y),
    view.y + view.scale * (Math.sin(elevation) * (sy * x - sx * y) - Math.cos(elevation) * z)];
}
const xy = p => p.map(fmt).join(',');
function poly(points, attrs, view) {
  return `<polygon points="${points.map(p => xy(project(p, view))).join(' ')}" ${attrs}/>`;
}
function line(a, b, colour, width, view, extra = '') {
  const p = project(a, view), q = project(b, view);
  return `<path d="M${xy(p)}L${xy(q)}" fill="none" stroke="${colour}" stroke-width="${width}" stroke-linecap="round" ${extra}/>`;
}
function dot(p, colour, radius, view, extra = '') {
  const q = project(p, view);
  return `<circle cx="${fmt(q[0])}" cy="${fmt(q[1])}" r="${radius}" fill="${colour}" ${extra}/>`;
}
function bone(a, b, colour, width, view) {
  return line(a, b, colour, width, view, 'opacity=".20"') + line(a, b, colour, Math.max(2, width * .19), view)
    + dot(a, colour, width * .25, view, 'stroke="#1a302c" stroke-width="1.6"')
    + dot(b, colour, width * .25, view, 'stroke="#1a302c" stroke-width="1.6"');
}
function text(x, y, label, size = 18, colour = ink, extra = '') {
  return `<text x="${x}" y="${y}" font-size="${size}" fill="${colour}" ${extra}>${label}</text>`;
}
function svg(inner, width = W, height = H) {
  return `<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="${width}" height="${height}">
    <defs><linearGradient id="head" x1="0" y1="0" x2=".8" y2="1"><stop stop-color="#efe9d8"/><stop offset="1" stop-color="#a8b8a5"/></linearGradient></defs>
    <g font-family="Malgun Gothic, Noto Sans CJK KR, sans-serif">${inner}</g></svg>`;
}

// A stance lasts 60% of a cycle, including double support at step changes.
// Constant root travel cancels stance foot travel: the support foot stays
// attached to the ground in world space. The preview camera follows the root.
const stride = .30 / .60;
function foot(phase, side) {
  const stance = phase < .60;
  const swing = clamp((phase - .60) / .40, 0, 1);
  let baseX, angle, lift = 0, pivot;
  if (stance) {
    baseX = .15 - stride * phase;
    if (phase < .10) {
      angle = radians(14 * (1 - smooth(phase / .10)));
      pivot = -.065;
    } else if (phase > .44) {
      angle = radians(-25 * smooth((phase - .44) / .16));
      pivot = .17;
    } else { angle = 0; pivot = 0; }
  } else {
    const q = swing, q2 = q * q, q3 = q2 * q;
    // Hermite swing joins the stance with matching fore/aft speed.
    baseX = (2*q3 - 3*q2 + 1) * -.15 + (-2*q3 + 3*q2) * .15
      + (q3 - 2*q2 + q + q3 - q2) * (-stride * .4);
    angle = radians(mix(-25, 14, smooth(q)));
    lift = .09 * Math.sin(Math.PI * q);
    pivot = mix(.17, -.065, smooth(q));
  }
  const c = Math.cos(angle), s = Math.sin(angle), y = side * .22;
  const xOffset = baseX + pivot * (1 - c);
  const zOffset = lift - Math.min(-.065 * s, .17 * s);
  const transform = (x, dy = 0, z = 0) => [xOffset + x*c - z*s, y + dy, zOffset + x*s + z*c];
  return { phase, stance, swing, angle, lift, transform,
    ankle: transform(0, 0, .075), heel: transform(-.065),
    toe: transform(.17), bigToe: transform(.17, side * -.042), smallToe: transform(.15, side * .048) };
}

function knee(hip, ankle) {
  const thigh = .225, shin = .215;
  const dx = ankle[0] - hip[0], dz = ankle[2] - hip[2];
  const distance = Math.hypot(dx, dz);
  const along = (thigh*thigh - shin*shin + distance*distance) / (2*distance);
  const bend = Math.sqrt(Math.max(0, thigh*thigh - along*along));
  // Anatomical knee flexion is forward; lengths do not change between poses.
  return [hip[0] + dx/distance * along - dz/distance * bend, hip[1],
    hip[2] + dz/distance * along + dx/distance * bend];
}

const pelvisHeights = [.467, .447, .457, .478, .490, .482];
function pose(frame) {
  const t = frame / N, height = pelvisHeights[frame % 6];
  const hipSway = -.012 * Math.sin(TAU * t);
  const limbs = [-1, 1].map(side => {
    const phase = mod(t + (side > 0 ? .5 : 0), 1);
    const f = foot(phase, side);
    const hip = [0, side * .22, height];
    const shoulder = [.012, side * .40 + hipSway, height + .57];
    const swing = -.31 * Math.cos(TAU * phase);
    const elbow = [shoulder[0] + .27 * Math.sin(swing), shoulder[1], shoulder[2] - .27 * Math.cos(swing)];
    const foreAngle = swing + .25;
    const wrist = [elbow[0] + .24 * Math.sin(foreAngle), elbow[1], elbow[2] - .24 * Math.cos(foreAngle)];
    return { side, phase, foot: f, hip, knee: knee(hip, f.ankle), shoulder, elbow, wrist };
  });
  return { frame, t, height, hipSway, limbs };
}

function footDrawing(limb, view) {
  const f = limb.foot, colour = limb.side < 0 ? near : far;
  let out = '';
  if (f.stance) {
    const contact = f.angle > .02 ? f.heel : f.angle < -.02 ? f.toe : f.transform(.055);
    const ground = [contact[0], contact[1], 0];
    const points = Array.from({length:24}, (_, i) => {
      const a = i / 24 * TAU;
      return [ground[0] + .095 * Math.cos(a), ground[1] + .09 * Math.sin(a), .001];
    });
    out += poly(points, `fill="${colour}" opacity=".22"`, view);
  }
  const outline = Array.from({length:24}, (_, i) => {
    const a = i/24 * TAU;
    return f.transform(.0525 + .1175*Math.cos(a), .075*Math.sin(a));
  });
  out += poly(outline, `fill="${colour}" fill-opacity=".32" stroke="${colour}" stroke-width="2" stroke-linejoin="round"`, view);
  out += line(f.heel, f.ankle, colour, 2.5, view) + line(f.ankle, f.bigToe, colour, 2.5, view)
    + line(f.ankle, f.smallToe, colour, 2, view);
  for (const p of [f.heel, f.bigToe, f.smallToe]) out += dot(p, colour, view.scale * .013, view);
  return out;
}
function legsDrawing(p, view) {
  let out = '';
  for (const limb of [...p.limbs].reverse()) {
    const colour = limb.side < 0 ? near : far;
    out += bone(limb.hip, limb.knee, colour, view.scale*.13, view)
      + bone(limb.knee, limb.foot.ankle, colour, view.scale*.115, view)
      + footDrawing(limb, view);
  }
  return out + line(p.limbs[0].hip, p.limbs[1].hip, ink, 3, view, 'opacity=".75"');
}

function groundDrawing(p, view, id, wide = false) {
  const extent = wide ? 1.07 : .63;
  const corners = [[-extent,-.60,0],[extent,-.60,0],[extent,.60,0],[-extent,.60,0]];
  let out = `<defs><clipPath id="${id}">${poly(corners, '', view)}</clipPath></defs>`;
  out += poly(corners, 'fill="#142c28" stroke="#486257" stroke-opacity=".45" stroke-width="1"', view);
  out += `<g clip-path="url(#${id})">`;
  const offset = mod(p.t * stride, stride / 2);
  for (let i=-6; i<=6; i++) out += line([i*stride/2-offset,-.8,0], [i*stride/2-offset,.8,0], '#476758', 1, view, 'opacity=".52"');
  for (const y of [-.4, -.2, 0, .2, .4]) out += line([-2,y,0], [2,y,0], '#476758', 1, view, 'opacity=".35"');
  return out + '</g>';
}

function ellipsoid(center, radii, colour, view, opacity = 1) {
  const p = project(center, view);
  const rx = Math.hypot(sx*radii[0], sy*radii[1]) * view.scale;
  const ry = Math.hypot(Math.cos(elevation)*radii[2], Math.sin(elevation)*Math.hypot(sy*radii[0], sx*radii[1])) * view.scale;
  return `<ellipse cx="${fmt(p[0])}" cy="${fmt(p[1])}" rx="${fmt(rx)}" ry="${fmt(ry)}" fill="${colour}" fill-opacity="${opacity}" stroke="#d4dec9" stroke-opacity=".5" stroke-width="1.5"/>`;
}

function mannequin(p, view, head = true) {
  const farArm = p.limbs[1], nearArm = p.limbs[0];
  const arm = limb => {
    const colour = limb.side < 0 ? near : far;
    return bone(limb.shoulder, limb.elbow, colour, view.scale*.12, view)
      + bone(limb.elbow, limb.wrist, colour, view.scale*.11, view);
  };
  let out = arm(farArm) + legsDrawing(p, view);
  if (!head) return out;
  const body = [.015,p.hipSway,p.height+.29];
  out += ellipsoid(body, [.43,.44,.48], '#d0d2b7', view, .13);
  out += line([0,p.hipSway,p.height+.02], [.025,p.hipSway,p.height+.68], ink, 3, view, 'opacity=".7"');
  out += line(nearArm.shoulder, farArm.shoulder, ink, 3, view, 'opacity=".7"');
  out += arm(nearArm);
  const h = [.03,p.hipSway,p.height+1.03];
  // Both eyes and the forward muzzle marker establish the same front-right view.
  for (const side of [1,-1]) out += ellipsoid([h[0]-.08,h[1]+side*.365,h[2]+.335], [.105,.105,.115], '#a6b7a5', view, 1);
  out += ellipsoid(h, [.405,.485,.455], 'url(#head)', view);
  const meridian = Array.from({length:20}, (_, i) => {
    const a = -.95 + i / 19 * 2.05;
    return [h[0]+.410*Math.cos(a), h[1], h[2]+.455*Math.sin(a)];
  });
  out += `<polyline points="${meridian.map(q => xy(project(q,view))).join(' ')}" fill="none" stroke="#596f62" stroke-width="1.4" stroke-dasharray="4 5" opacity=".45"/>`;
  for (const side of [-1,1]) out += dot([h[0]+.18,h[1]+side*.20,h[2]+.045], '#253d36', view.scale*.027, view);
  out += ellipsoid([h[0]+.30,h[1],h[2]-.13], [.085,.115,.075], '#8a9f8f', view);
  out += dot([h[0]+.38,h[1],h[2]-.108], '#425c4e', view.scale*.024, view);
  return out;
}

function status(limb) {
  if (!limb.foot.stance) return limb.foot.swing < .53 ? '발 들고 통과' : '앞으로 내딛기';
  if (limb.phase < .10) return '뒤꿈치 착지';
  if (limb.phase > .44) return '발끝으로 밀기';
  return '바닥 지지';
}
const titles = ['가까운 발 착지', '체중 싣기', '먼 발 들기', '먼 발 통과', '몸 올라오기', '다음 착지 준비',
  '먼 발 착지', '체중 싣기', '가까운 발 들기', '가까운 발 통과', '몸 올라오기', '다음 착지 준비'];

function preview(p, reference, slow = false) {
  let out = '<rect width="1080" height="660" rx="24" fill="#10251f"/>';
  out += text(28,46,'걷기 포즈 · 12프레임',29,ink,'font-weight="700"');
  out += text(1050,43,slow ? '느리게 보기 · 한 주기 2.4초' : '한 주기 1.2초 · 무한 반복',17,'#a9bba8','text-anchor="end"');
  out += text(28,73,'기존 오른쪽 3/4 시점 · 작은 보폭 · 양발 교대',16,'#a9bba8');
  for (const [x,w] of [[20,260],[296,450],[762,298]]) out += `<rect x="${x}" y="94" width="${w}" height="492" rx="18" fill="#1b342d" stroke="#3d594b"/>`;
  out += text(40,131,'원본 구도',20,ink,'font-weight="600"');
  out += text(40,158,'비버 기준 · 두 눈이 보이는 각도',14,'#a8bba9');
  out += `<image x="37" y="224" width="226" height="204" xlink:href="data:image/png;base64,${reference}"/>`;
  out += text(40,472,'관절 색상',15,'#a8bba9');
  out += `<circle cx="47" cy="501" r="5" fill="${near}"/>` + text(61,507,'가까운 팔·다리',17,near);
  out += `<circle cx="47" cy="534" r="5" fill="${far}"/>` + text(61,540,'먼 팔·다리',17,far);
  out += text(318,131,`${String(p.frame+1).padStart(2,'0')} / 12`,20,ink,'font-weight="600"');
  out += text(724,130,titles[p.frame],16,'#c3d1ba','text-anchor="end"');
  const mainView = {x:505,y:520,scale:182};
  out += groundDrawing(p,mainView,'main',true) + mannequin(p,mainView);
  out += text(520,566,'시점 · 크기 · 다리 길이 고정',14,'#a8bba9','text-anchor="middle"');
  out += text(782,131,'발 움직임 확대',20,ink,'font-weight="600"');
  out += text(782,158,'같은 3/4 시점',14,'#a8bba9');
  const legsView = {x:900,y:425,scale:365};
  out += '<defs><clipPath id="leg-panel"><rect x="774" y="180" width="274" height="300" rx="8"/></clipPath></defs>';
  out += '<g clip-path="url(#leg-panel)">' + groundDrawing(p,legsView,'legs') + legsDrawing(p,legsView) + '</g>';
  out += text(784,506,`가까운 발  ${status(p.limbs[0])}`,16,near);
  out += text(784,539,`먼 발      ${status(p.limbs[1])}`,16,far);
  for (let i=0;i<N;i++) {
    const x=318+i*36;
    out += `<rect x="${x}" y="610" width="29" height="28" rx="7" fill="${i===p.frame?'#e7bc79':'#284338'}"/>`;
    out += text(x+14.5,629,String(i+1),13,i===p.frame?'#20372e':'#a8bba9','text-anchor="middle" font-weight="600"');
  }
  out += text(30,630,'포즈 검토용',14,'#a8bba9');
  out += text(1050,630,'12 → 1 연결',14,'#a8bba9','text-anchor="end"');
  return svg(out);
}

async function main() {
  const frameDir = path.join(__dirname,'frames');
  fs.mkdirSync(frameDir,{recursive:true});
  const source=path.join(ROOT,'Assets/RailwayAnimals/Resources/Art/BeaverActions-v1.png');
  const reference=await sharp(source).extract({left:35,top:71,width:258,height:225}).png().toBuffer();
  fs.writeFileSync(path.join(__dirname,'composition-reference.png'),reference);
  const data=reference.toString('base64');
  const poses=Array.from({length:N},(_,i)=>pose(i));
  const pages=[], slowPages=[], contact=[];
  for (const p of poses) {
    const src=preview(p,data);
    const buffer=await sharp(Buffer.from(src)).ensureAlpha().raw().toBuffer();
    pages.push(buffer);
    slowPages.push(await sharp(Buffer.from(preview(p,data,true))).ensureAlpha().raw().toBuffer());
    fs.writeFileSync(path.join(frameDir,`pose-${String(p.frame+1).padStart(2,'0')}.svg`),src);
    const view={x:137,y:264,scale:106};
    let tile='<rect width="270" height="306" fill="#1b342d" stroke="#4b6555"/>';
    tile+=text(16,28,`${String(p.frame+1).padStart(2,'0')}  ${titles[p.frame]}`,15,ink,'font-weight="600"');
    tile+=groundDrawing(p,view,'tile'+p.frame,true)+mannequin(p,view);
    tile+=text(135,294,`${status(p.limbs[0])} / ${status(p.limbs[1])}`,11,'#bdcbb4','text-anchor="middle"');
    const png=await sharp(Buffer.from(svg(tile,270,306))).png().toBuffer();
    fs.writeFileSync(path.join(frameDir,`pose-${String(p.frame+1).padStart(2,'0')}.png`),png);
    contact.push({input:png,left:p.frame%4*270,top:Math.floor(p.frame/4)*306});
  }
  for (const [name,frames,delay] of [['WalkPose-12Frames.gif',pages,100],['WalkPose-12Frames-slow.gif',slowPages,200]]) {
    await sharp(Buffer.concat(frames),{raw:{width:W,height:H*N,channels:4,pageHeight:H}})
      .gif({loop:0,delay:Array(N).fill(delay),colours:192,dither:0,effort:7,interFrameMaxError:0,interPaletteMaxError:0,keepDuplicateFrames:true})
      .toFile(path.join(__dirname,name));
  }
  await sharp({create:{width:1080,height:918,channels:4,background:'#1b342d'}}).composite(contact).png()
    .toFile(path.join(__dirname,'WalkPose-12Frames-contact.png'));
  await sharp(pages[0],{raw:{width:W,height:H,channels:4}}).png().toFile(path.join(__dirname,'WalkPose-poster.png'));
  const serializable=poses.map(p=>({frame:p.frame+1,phase:p.t,pelvisHeight:p.height,
    limbs:p.limbs.map(l=>({side:l.side<0?'near':'far',phase:l.phase,hip:l.hip,knee:l.knee,ankle:l.foot.ankle,
      heel:l.foot.heel,bigToe:l.foot.bigToe,smallToe:l.foot.smallToe,shoulder:l.shoulder,elbow:l.elbow,wrist:l.wrist,
      grounded:l.foot.stance,footPitchDegrees:l.foot.angle*180/Math.PI}))}));
  const info=await sharp(path.join(__dirname,'WalkPose-12Frames.gif'),{animated:true}).metadata();
  fs.writeFileSync(path.join(__dirname,'pose-data.json'),JSON.stringify({
    description:'Hand-authored 12-frame short-legged walking pose diagram for composition review.',
    method:'Fixed orthographic projection of a 3D joint rig, analytic two-bone IK and heel/toe foot roll. SVG rendered and encoded with sharp. No image generation, OpenPose detection or motion capture.',
    reference:'Assets/RailwayAnimals/Resources/Art/BeaverActions-v1.png (first sprite)',
    viewpoint:{yawDegrees:36,elevationDegrees:14,note:'Visually matched to the existing painted front-right 3/4 composition; camera numbers are an art-direction approximation.'},
    playback:{uniqueFrames:N,normalDelaysMs:info.delay,normalCycleMs:1200,slowCycleMs:2400,loop:'forever'},
    rig:{upperLeg:.225,lowerLeg:.215,stanceFraction:.6,strideTravel:stride,footForward:.17,footHeel:.065,maximumSwingClearance:.09},
    request:'Preserve the existing 3/4 view; show a twelve-frame walking pose GIF before character artwork.',
    scope:'Preview files only. Game assets and runtime code are unchanged. Unity, Play mode, tests and builds were not run.',
    frames:serializable},null,2)+'\n');
  console.log(JSON.stringify({output:__dirname,frames:info.pages,width:info.width,height:info.pageHeight,delay:info.delay,loop:info.loop},null,2));
}
main().catch(error=>{console.error(error);process.exitCode=1;});
