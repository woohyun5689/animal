// Crops, uniformly scales, aligns and packages ImageGen artwork as previews.
// Does not draw, warp or interpolate the character. Does not run Unity.
const fs=require('fs'),path=require('path'),sharp=require('sharp');
const {PNG}=require('pngjs');
const root=path.resolve(__dirname,'../../..');
const draft=path.join(root,'Docs/ArtDrafts/BeaverWalk-12Frames-2026-10-26');
const cell=400,W=600,H=520,count=12;
const bob=[0,3.4,1.7,-1.85,-3.9,-2.52,0,3.4,1.7,-1.85,-3.9,-2.52];
const labels=['가까운 발 착지','체중 싣기','먼 발 들기','먼 발 통과','먼 발 내딛기','다음 착지 준비',
  '먼 발 착지','체중 싣기','가까운 발 들기','가까운 발 통과','가까운 발 내딛기','다음 착지 준비'];

function noseAnchor(png) {
  const {width:w,height:h,data}=png;
  let sum=0,xsum=0,ysum=0;
  // The dark nose is isolated inside this relative muzzle region.
  for(let y=Math.floor(h*.205);y<h*.29;y++) for(let x=Math.floor(w*.705);x<w*.845;x++) {
    const i=(y*w+x)*4;
    if(data[i+3]<180) continue;
    const light=(data[i]+data[i+1]+data[i+2])/3;
    if(light>70) continue;
    const weight=70-light;
    sum+=weight;xsum+=x*weight;ysum+=y*weight;
  }
  if(!sum) throw new Error('Nose landmark not present in expected region');
  return {x:xsum/sum,y:ysum/sum};
}
function background(active,slow=false) {
  const dots=Array.from({length:count},(_,i)=>`<rect x="${92+i*35}" y="477" width="28" height="27" rx="7" fill="${i===active?'#e6b96f':'#2b4638'}"/><text x="${106+i*35}" y="496" text-anchor="middle" font-size="13" fill="${i===active?'#1c3025':'#a9bba4'}">${i+1}</text>`).join('');
  return Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="${W}" height="${H}">
    <rect width="${W}" height="${H}" rx="22" fill="#142b22"/>
    <rect x="18" y="89" width="564" height="374" rx="18" fill="#213b2d" stroke="#3f5b43"/>
    <g font-family="Malgun Gothic, Noto Sans CJK KR, sans-serif">
      <text x="26" y="40" font-size="26" font-weight="700" fill="#f0e7cc">비버 · 걷기 12프레임</text>
      <text x="574" y="39" text-anchor="end" font-size="17" fill="#b9c7ae">${slow?'0.5배속':'기본 속도'}</text>
      <text x="27" y="69" font-size="16" fill="#b3c1a6">기존 3/4 구도 · 캐릭터 이미지 시안</text>
      <text x="574" y="69" text-anchor="end" font-size="15" fill="#b3c1a6">${slow?'2.4초':'1.2초'} / 주기</text>
      ${dots}
    </g></svg>`);
}

async function main() {
  const individual=path.join(__dirname,'frames');fs.mkdirSync(individual,{recursive:true});
  const normal=[],slow=[],frames=[],alignment=[];
  for(let i=0;i<count;i++) {
    const rawPath=path.join(__dirname,'raw-frames',`frame-${String(i+1).padStart(2,'0')}.png`);
    const source=PNG.sync.read(fs.readFileSync(rawPath)),anchor=noseAnchor(source);
    const scale=i<9?1:.48;
    const width=Math.round(source.width*scale),height=Math.round(source.height*scale);
    const sprite=await sharp(rawPath).resize(width,height).png().toBuffer();
    const left=Math.round(285-anchor.x*width/source.width);
    const top=Math.round(120+bob[i]-anchor.y*height/source.height);
    const packed=await sharp({create:{width:cell,height:cell,channels:4,background:{r:0,g:0,b:0,alpha:0}}})
      .composite([{input:sprite,left,top}]).png().toBuffer();
    const output=path.join(individual,`BeaverWalk-${String(i+1).padStart(2,'0')}.png`);
    fs.writeFileSync(output,packed);frames.push(packed);
    const layers=[{input:packed,left:100,top:80}];
    normal.push(await sharp(background(i)).composite(layers).ensureAlpha().raw().toBuffer());
    slow.push(await sharp(background(i,true)).composite(layers).ensureAlpha().raw().toBuffer());
    alignment.push({frame:i+1,source:path.relative(root,rawPath).replaceAll('\\','/'),sourceNose:anchor,scale,
      left,top,width,height,verticalBobPixels:bob[i]});
  }
  const sheet=path.join(draft,'BeaverWalk-12Frames-v1.png');
  await sharp({create:{width:cell*4,height:cell*3,channels:4,background:{r:0,g:0,b:0,alpha:0}}})
    .composite(frames.map((input,i)=>({input,left:i%4*cell,top:Math.floor(i/4)*cell}))).png().toFile(sheet);
  for(const [name,pages,delay] of [['BeaverWalk-12Frames.gif',normal,100],['BeaverWalk-12Frames-slow.gif',slow,200]]) {
    await sharp(Buffer.concat(pages),{raw:{width:W,height:H*count,channels:4,pageHeight:H}})
      .gif({loop:0,delay:Array(count).fill(delay),colours:256,dither:.5,effort:7,interFrameMaxError:0,interPaletteMaxError:0,keepDuplicateFrames:true})
      .toFile(path.join(__dirname,name));
  }
  const cards=[];
  for(let i=0;i<count;i++) {
    const bg=Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="400" height="420"><rect width="400" height="420" fill="#213b2d" stroke="#4b6347"/><text x="20" y="30" fill="#f0e7cc" font-size="18" font-family="Malgun Gothic, sans-serif">${String(i+1).padStart(2,'0')} · ${labels[i]}</text></svg>`);
    cards.push({input:await sharp(bg).composite([{input:frames[i],left:0,top:20}]).png().toBuffer(),left:i%4*cell,top:Math.floor(i/4)*420});
  }
  await sharp({create:{width:1600,height:1260,channels:4,background:'#213b2d'}}).composite(cards).png()
    .toFile(path.join(__dirname,'BeaverWalk-12Frames-contact.png'));
  await sharp(normal[0],{raw:{width:W,height:H,channels:4}}).png().toFile(path.join(__dirname,'BeaverWalk-poster.png'));
  const meta=await sharp(path.join(__dirname,'BeaverWalk-12Frames.gif'),{animated:true}).metadata();
  fs.writeFileSync(path.join(__dirname,'manifest.json'),JSON.stringify({
    date:'2026-10-26',animal:'Beaver',status:'Character artwork draft for user review',
    sourceMethod:'Built-in ImageGen. Twelve-frame sheet with separately regenerated final three poses.',
    preparation:'Connected-alpha extraction, uniform scaling, nose-anchor registration and GIF encoding. No character redrawing, warping or synthesized intermediate frames.',
    spriteSheet:path.relative(root,sheet).replaceAll('\\','/'),cellSize:cell,columns:4,rows:3,
    normal:{file:'BeaverWalk-12Frames.gif',frames:meta.pages,width:meta.width,height:meta.pageHeight,delaysMs:meta.delay,loop:meta.loop},
    slow:{file:'BeaverWalk-12Frames-slow.gif',delaysMs:Array(count).fill(200)},
    scope:'Artwork preview only; no game integration, Unity, Play mode, tests or builds.',
    alignment},null,2)+'\n');
  console.log(JSON.stringify({sheet,frames:meta.pages,delay:meta.delay,preview:path.join(__dirname,'BeaverWalk-12Frames.gif')},null,2));
}
main().catch(e=>{console.error(e);process.exitCode=1;});
