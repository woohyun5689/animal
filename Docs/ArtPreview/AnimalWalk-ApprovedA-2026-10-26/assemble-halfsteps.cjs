// Art-only packaging: crop full sprites, uniformly scale and register, encode GIFs.
// No body-part warping, recoloring, game execution, compilation, or tests.
const fs=require('fs'),path=require('path'),sharp=require('sharp');
const {PNG}=require('pngjs');
const root=path.resolve(__dirname,'../../..');
const draft=path.join(root,'Docs/ArtDrafts/AnimalWalk-ApprovedA-2026-10-26');
const generated='C:/Users/admin/.codex/generated_images/01a176aa-e1c0-76a0-bae6-731004543f75';
const CW=400,CH=330,W=840,H=440,N=12;
const animals=[
  {key:'Bear',name:'곰',noseX:263,far:'exec-4a56fd3d-ea75-4028-808d-ed302017529a.png',
   repair:'exec-3ff8fba4-53bc-4233-80d6-16852657ea8d.png',near:'exec-82102364-5d1a-4447-a6a1-45025d159dcf.png',farOrder:[0,1,2,3,4,5]},
  {key:'Raccoon',name:'너구리',noseX:302,far:'exec-dd8a0900-ce6b-4bb3-8734-ce35516f9ea9.png',
   near:'exec-bdf58231-750b-4dc1-a1c2-861ff8d0963d.png',farOrder:[0,1,2,4,3,5]}
];
const blank=(w,h,bg={r:0,g:0,b:0,alpha:0})=>sharp({create:{width:w,height:h,channels:4,background:bg}});
function bounds(p){let x0=p.width,y0=p.height,x1=0,y1=0;
  for(let y=0;y<p.height;y++)for(let x=0;x<p.width;x++)if(p.data[(y*p.width+x)*4+3]>=12){x0=Math.min(x0,x);x1=Math.max(x1,x);y0=Math.min(y0,y);y1=Math.max(y1,y);}
  x0=Math.max(0,x0-2);y0=Math.max(0,y0-2);x1=Math.min(p.width-1,x1+2);y1=Math.min(p.height-1,y1+2);
  return {left:x0,top:y0,width:x1-x0+1,height:y1-y0+1};
}
function nose(p,key){const b=key==='Bear'?[.58,.90,.235,.36]:[.72,.93,.36,.50];let n=0,sx=0,sy=0;
  for(let y=Math.floor(b[2]*p.height);y<b[3]*p.height;y++)for(let x=Math.floor(b[0]*p.width);x<b[1]*p.width;x++){
    const i=(y*p.width+x)*4,l=(p.data[i]+p.data[i+1]+p.data[i+2])/3;
    if(p.data[i+3]<180||l>=65)continue;const w=65-l;n+=w;sx+=x*w;sy+=y*w;
  }
  if(!n)throw new Error('Missing nose registration: '+key);return {x:sx/n,y:sy/n};
}
async function cell(file,k){const m=await sharp(file).metadata(),x=Math.round(k%3*m.width/3),y=Math.round(Math.floor(k/3)*m.height/2);
  const x1=Math.round((k%3+1)*m.width/3),y1=Math.round((Math.floor(k/3)+1)*m.height/2);
  const region=await sharp(file).extract({left:x,top:y,width:x1-x,height:y1-y}).png().toBuffer();
  const crop=bounds(PNG.sync.read(region)),sprite=await sharp(region).extract(crop).png().toBuffer();
  return {sprite,crop,sourceCell:{x,y,width:x1-x,height:y1-y}};
}
function bg(a,i,slow){const half=i<6?'먼 쪽 발 →':'가까운 쪽 발 →',accent=i<6?'#80cde5':'#f2bc75';
  const dots=Array.from({length:N},(_,j)=>`<circle cx="${308+j*20}" cy="414" r="${i===j?5:3}" fill="${i===j?accent:'#536955'}"/>`).join('');
  return Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="${W}" height="${H}"><rect width="${W}" height="${H}" rx="20" fill="#142b22"/><rect x="14" y="58" width="400" height="328" rx="14" fill="#253d30"/><rect x="426" y="58" width="400" height="328" rx="14" fill="#253d30"/><g font-family="Malgun Gothic, sans-serif" fill="#eee7d4"><text x="32" y="36" font-size="20" font-weight="700">A · 확정한 작업 이미지</text><text x="446" y="36" font-size="20" font-weight="700">${a.name} · 양발 걷기 시안</text><text x="30" y="420" font-size="15">기존 3/4 구도</text><text x="810" y="420" text-anchor="end" font-size="15" fill="${accent}">${half} ${String(i+1).padStart(2,'0')}/12 · ${slow?'0.5배속':'기본 속도'}</text>${dots}</g></svg>`);
}
async function encode(file,pages,width,height,delay){await sharp(Buffer.concat(pages),{raw:{width,height:height*N,channels:4,pageHeight:height}})
  .gif({loop:0,delay:Array(N).fill(delay),colours:256,dither:.6,effort:7,interFrameMaxError:0,interPaletteMaxError:0,keepDuplicateFrames:true}).toFile(file);}
async function render(a){const dir=path.join(draft,a.key),framesDir=path.join(__dirname,a.key,'frames');fs.mkdirSync(framesDir,{recursive:true});
  for(const [stage,file]of Object.entries({Far:a.far,Near:a.near,...(a.repair?{FarRepair:a.repair}:{})}))fs.copyFileSync(path.join(generated,file),path.join(dir,`${a.key}-${stage}Half-generated.png`));
  const originalInput=fs.readFileSync(path.join(dir,`${a.key}-ApprovedA-Original.png`));
  const originalCrop=await sharp(originalInput).extract(bounds(PNG.sync.read(originalInput))).png().toBuffer();
  const op=PNG.sync.read(originalCrop),on=nose(op,a.key),oh=260,ow=Math.round(op.width*oh/op.height);
  const original=await blank(CW,CH).composite([{input:await sharp(originalCrop).resize(ow,oh).png().toBuffer(),
    left:Math.round(a.noseX-on.x*oh/op.height),top:290-oh}]).png().toBuffer();
  const packed=[],records=[],pages=[],slowPages=[],contacts=[];
  for(let i=0;i<N;i++){
    const k=i<6?a.farOrder[i]:i-6,filename=i<6?(a.repair&&k===1?a.repair:a.far):a.near;
    const raw=await cell(path.join(generated,filename),k),p=PNG.sync.read(raw.sprite),landmark=nose(p,a.key);
    const height=260,width=Math.round(p.width*height/p.height),scale=height/p.height;
    const left=Math.round(a.noseX-landmark.x*scale),top=290-height;
    const scaled=await sharp(raw.sprite).resize(width,height).png().toBuffer();
    const output=await blank(CW,CH).composite([{input:scaled,left,top}]).png().toBuffer();packed.push(output);
    fs.writeFileSync(path.join(framesDir,`${a.key}Walk-${String(i+1).padStart(2,'0')}.png`),output);
    records.push({frame:i+1,half:i<6?'far-foot swing / near-foot support':'near-foot swing / far-foot support',source:filename,sourceIndex:k+1,...raw,sprite:undefined,registration:{height,width,left,top,nose:landmark}});
    const layers=[{input:original,left:14,top:60},{input:output,left:426,top:60}];
    pages.push(await sharp(bg(a,i,false)).composite(layers).ensureAlpha().raw().toBuffer());
    slowPages.push(await sharp(bg(a,i,true)).composite(layers).ensureAlpha().raw().toBuffer());
    const label=Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="400" height="360"><rect width="400" height="360" fill="#253d30" stroke="#4a6251"/><text x="18" y="29" font-family="Malgun Gothic, sans-serif" font-size="17" fill="#f0e6ce">${String(i+1).padStart(2,'0')} · ${i<6?'먼 쪽 발':'가까운 쪽 발'}</text></svg>`);
    contacts.push({input:await sharp(label).composite([{input:output,left:0,top:22}]).png().toBuffer(),left:i%4*400,top:Math.floor(i/4)*360});
  }
  const basename=`${a.key}Walk-ApprovedA-TwoLegs-12Frames`;
  await blank(CW*4,CH*3).composite(packed.map((input,i)=>({input,left:i%4*CW,top:Math.floor(i/4)*CH}))).png().toFile(path.join(dir,basename+'.png'));
  await blank(1600,1080,'#253d30').composite(contacts).png().toFile(path.join(__dirname,basename+'-contact.png'));
  await encode(path.join(__dirname,basename+'.gif'),pages,W,H,100);await encode(path.join(__dirname,basename+'-slow.gif'),slowPages,W,H,200);
  const m=await sharp(path.join(__dirname,basename+'.gif'),{animated:true}).metadata();
  const result={animal:a.key,name:a.name,status:'Revision preview; user acceptance pending',identity:'A: approved five-frame work art',
    columns:4,rows:3,cellWidth:CW,cellHeight:CH,normalCycleMs:1200,slowCycleMs:2400,encodedPages:m.pages,delay:m.delay,
    changes:'Two separately authored six-frame foot swings; bear far-half frame 2 repaired; raccoon far frames ordered by lift/landing pose.',
    preparation:'Full-sprite crop, uniform scale, horizontal nose registration, atlas/GIF assembly. No body-part painting or warping.',frames:records};
  fs.writeFileSync(path.join(framesDir,'..','manifest.json'),JSON.stringify(result,null,2)+'\n');
  console.log(JSON.stringify({animal:a.key,gif:basename+'.gif',pages:m.pages,delay:m.delay}));
  return {result,packed};
}
async function main(){const output=[];for(const a of animals)output.push(await render(a));
  const joined=[];for(let i=0;i<N;i++){
    const back=Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="840" height="420"><rect width="840" height="420" rx="18" fill="#1c3428"/><g font-family="Malgun Gothic,sans-serif" fill="#eee6d1"><text x="210" y="36" text-anchor="middle" font-size="22">곰</text><text x="630" y="36" text-anchor="middle" font-size="22">너구리</text><text x="420" y="402" text-anchor="middle" font-size="16">${i<6?'먼 쪽 발을 내딛는 구간':'가까운 쪽 발을 내딛는 구간'} · ${String(i+1).padStart(2,'0')}/12 · 0.5배속</text></g></svg>`);
    joined.push(await sharp(back).composite([{input:output[0].packed[i],left:10,top:40},{input:output[1].packed[i],left:430,top:40}]).ensureAlpha().raw().toBuffer());
  }
  await encode(path.join(__dirname,'Bear-Raccoon-TwoLegs-slow.gif'),joined,840,420,200);
  fs.writeFileSync(path.join(__dirname,'manifest.json'),JSON.stringify({date:'2026-10-26',canonicalIdentity:'A',status:'Revised walk GIF previews, awaiting user evaluation',
    scope:'Image assets only; no runtime assets or code changed. No Unity, tests, Play mode, build or compilation was run.',
    rejectedFull12:{Bear:'exec-4159d64b-d108-427d-882c-644dcb7234a1.png',Raccoon:'exec-3dbcda17-5194-437a-8f7a-aba63fea9664.png'},animals:output.map(x=>x.result)},null,2)+'\n');
}
main().catch(e=>{console.error(e);process.exitCode=1});
