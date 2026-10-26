// Packages unchanged original key poses and ImageGen in-betweens for review.
// Only cropping, uniform scaling, registration and atlas/GIF encoding occur here.
const fs=require('fs'),path=require('path'),sharp=require('sharp');
const {PNG}=require('pngjs');
const root=path.resolve(__dirname,'../../..');
const draft=path.join(root,'Docs/ArtDrafts/BeaverWalk-OriginalMatch-2026-10-26');
const CW=400,CH=330,W=840,H=430,N=12;
const keys=new Map([[0,0],[3,1],[6,2],[9,3]]);

function bounds(png) {
  let x0=png.width,y0=png.height,x1=0,y1=0;
  for(let y=0;y<png.height;y++)for(let x=0;x<png.width;x++) {
    if(png.data[(y*png.width+x)*4+3]<12)continue;
    x0=Math.min(x0,x);x1=Math.max(x1,x);y0=Math.min(y0,y);y1=Math.max(y1,y);
  }
  x0=Math.max(0,x0-2);y0=Math.max(0,y0-2);x1=Math.min(png.width-1,x1+2);y1=Math.min(png.height-1,y1+2);
  return {left:x0,top:y0,width:x1-x0+1,height:y1-y0+1};
}
function noseX(png) {
  let total=0,xsum=0;
  for(let y=Math.floor(png.height*.20);y<png.height*.37;y++)for(let x=Math.floor(png.width*.70);x<png.width*.90;x++) {
    const p=(y*png.width+x)*4;if(png.data[p+3]<160)continue;
    const light=(png.data[p]+png.data[p+1]+png.data[p+2])/3;
    if(light>=65)continue;
    const weight=65-light;total+=weight;xsum+=x*weight;
  }
  if(!total)throw new Error('Muzzle anchor unavailable');
  return xsum/total;
}
function blank(w,h,bg={r:0,g:0,b:0,alpha:0}){return sharp({create:{width:w,height:h,channels:4,background:bg}});}
function backdrop(frame,slow=false){
  let dots='';for(let i=0;i<N;i++)dots+=`<circle cx="${315+i*19}" cy="405" r="${i===frame?5:3}" fill="${i===frame?'#e9bc78':'#526e55'}"/>`;
  return Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="${W}" height="${H}"><rect width="${W}" height="${H}" rx="20" fill="#142b22"/>
    <rect x="14" y="60" width="400" height="322" rx="16" fill="#233d2f" stroke="#48604b"/><rect x="426" y="60" width="400" height="322" rx="16" fill="#233d2f" stroke="#48604b"/>
    <g font-family="Malgun Gothic, Noto Sans CJK KR, sans-serif"><text x="34" y="38" font-size="22" fill="#f0e6ce" font-weight="700">현재 게임 원본 · 4프레임</text>
    <text x="446" y="38" font-size="22" fill="#f0e6ce" font-weight="700">외형 수정 · 12프레임</text>
    <text x="24" y="410" font-size="14" fill="#b3c2a7">기존 3/4 구도</text><text x="816" y="410" text-anchor="end" font-size="14" fill="#b3c2a7">${slow?'0.5배속 · 2.4초':'기본 속도 · 1.2초'}</text>${dots}</g></svg>`);
}

async function main(){
  fs.mkdirSync(path.join(__dirname,'frames'),{recursive:true});
  const input='C:/Users/admin/.codex/generated_images/01a176aa-e1c0-76a0-bae6-731004543f75/exec-d2610891-951f-4966-b729-ffa4a5fdf030.png';
  const generated=path.join(draft,'BeaverWalk-inbetweens-generated.png');fs.copyFileSync(input,generated);
  const generatedMeta=await sharp(generated).metadata();
  const art=path.join(root,'Assets/RailwayAnimals/Resources/Art');
  const original=path.join(art,'BeaverActions-v1.png');
  const metadata=JSON.parse(fs.readFileSync(path.join(art,'BeaverActions-v1-frames.json'),'utf8'));
  const originalCells=[],landmarks=[];
  for(let k=0;k<4;k++){
    originalCells.push(fs.readFileSync(path.join(draft,`original-key-${k+1}.png`)));
    const f=metadata.frames[k];
    const raw=await sharp(original).extract({left:f.x,top:f.y,width:f.width,height:f.height}).png().toBuffer();
    const nx=noseX(PNG.sync.read(raw));
    landmarks.push({height:f.height*1.1,noseX:235-(f.anchorX-f.x)*1.1+nx*1.1});
  }
  const packed=[],records=[],normal=[],slow=[];
  for(let i=0;i<N;i++){
    let output,record;
    if(keys.has(i)){
      const k=keys.get(i);output=originalCells[k];
      record={frame:i+1,type:'original-game-key',originalFrame:k+1,note:'Same prepared original key sprite, no AI redraw.'};
    }else{
      const col=i%4,row=Math.floor(i/4);
      const x0=Math.round(col*generatedMeta.width/4),x1=Math.round((col+1)*generatedMeta.width/4);
      const y0=Math.round(row*generatedMeta.height/3),y1=Math.round((row+1)*generatedMeta.height/3);
      const region=await sharp(generated).extract({left:x0,top:y0,width:x1-x0,height:y1-y0}).png().toBuffer();
      const rect=bounds(PNG.sync.read(region));
      const sprite=await sharp(region).extract(rect).png().toBuffer();
      const png=PNG.sync.read(sprite),nx=noseX(png);
      const k=Math.floor(i/3),next=(k+1)%4,t=(i%3)/3;
      const targetHeight=landmarks[k].height*(1-t)+landmarks[next].height*t;
      const targetNose=landmarks[k].noseX*(1-t)+landmarks[next].noseX*t;
      const height=Math.round(targetHeight),width=Math.round(png.width*height/png.height);
      const scaled=await sharp(sprite).resize(width,height).png().toBuffer();
      const left=Math.round(targetNose-nx*width/png.width),top=290-height;
      output=await blank(CW,CH).composite([{input:scaled,left,top}]).png().toBuffer();
      record={frame:i+1,type:'imagegen-inbetween',sourceCell:{x:x0,y:y0,width:x1-x0,height:y1-y0},crop:rect,left,top,width,height};
    }
    packed.push(output);records.push(record);
    fs.writeFileSync(path.join(__dirname,'frames',`BeaverWalk-${String(i+1).padStart(2,'0')}.png`),output);
    const layers=[{input:originalCells[Math.floor(i/3)],left:14,top:54},{input:output,left:426,top:54}];
    normal.push(await sharp(backdrop(i)).composite(layers).ensureAlpha().raw().toBuffer());
    slow.push(await sharp(backdrop(i,true)).composite(layers).ensureAlpha().raw().toBuffer());
  }
  const sheet=path.join(draft,'BeaverWalk-12Frames-v2.png');
  await blank(CW*4,CH*3).composite(packed.map((input,i)=>({input,left:i%4*CW,top:Math.floor(i/4)*CH}))).png().toFile(sheet);
  for(const [file,pages,delay]of[['BeaverWalk-OriginalComparison.gif',normal,100],['BeaverWalk-OriginalComparison-slow.gif',slow,200]]){
    await sharp(Buffer.concat(pages),{raw:{width:W,height:H*N,channels:4,pageHeight:H}})
      .gif({loop:0,delay:Array(N).fill(delay),colours:256,dither:.6,effort:7,interFrameMaxError:0,interPaletteMaxError:0,keepDuplicateFrames:true}).toFile(path.join(__dirname,file));
  }
  const contact=[];
  for(let i=0;i<N;i++){
    const bg=Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="400" height="360"><rect width="400" height="360" fill="#233d2f" stroke="#4b624b"/><g font-family="Malgun Gothic, sans-serif"><text x="20" y="28" font-size="18" fill="#f0e6ce">${String(i+1).padStart(2,'0')}</text><text x="380" y="28" text-anchor="end" font-size="13" fill="#b9c9ac">${keys.has(i)?'게임 원본':'추가 프레임'}</text></g></svg>`);
    contact.push({input:await sharp(bg).composite([{input:packed[i],left:0,top:24}]).png().toBuffer(),left:i%4*400,top:Math.floor(i/4)*360});
  }
  await blank(1600,1080,'#233d2f').composite(contact).png().toFile(path.join(__dirname,'BeaverWalk-12Frames-contact.png'));
  // Compare the same contact direction; use new frame 2 so the right panel
  // demonstrates a generated in-between rather than a copied original key.
  await sharp(normal[1],{raw:{width:W,height:H,channels:4}}).png().toFile(path.join(__dirname,'BeaverWalk-original-comparison.png'));
  const gifInfo=await sharp(path.join(__dirname,'BeaverWalk-OriginalComparison.gif'),{animated:true}).metadata();
  fs.writeFileSync(path.join(__dirname,'manifest.json'),JSON.stringify({date:'2026-10-26',status:'Original-proportion correction for review',
    source:'Assets/RailwayAnimals/Resources/Art/BeaverActions-v1.png',
    keyframePolicy:'Frames 1, 4, 7 and 10 use the actual game sprites. Eight intervening frames use ImageGen edits of the original-art template.',
    preparation:'Whole-sprite alpha cropping, uniform scaling, horizontal registration and atlas/GIF packaging; no character warping or body-part compositing.',
    sheet:path.relative(root,sheet).replaceAll('\\','/'),width:CW*4,height:CH*3,columns:4,rows:3,
    preview:{file:'BeaverWalk-OriginalComparison.gif',frames:gifInfo.pages,width:gifInfo.width,height:gifInfo.pageHeight,delay:gifInfo.delay,loop:gifInfo.loop},
    scope:'Preview only. No runtime asset replacement, game code changes, Unity, Play mode, tests or builds.',frames:records},null,2)+'\n');
  console.log(JSON.stringify({sheet,frames:gifInfo.pages,delay:gifInfo.delay,generatedDimensions:[generatedMeta.width,generatedMeta.height]},null,2));
}
main().catch(e=>{console.error(e);process.exitCode=1});
