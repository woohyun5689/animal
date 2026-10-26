// Atlas preparation only: preserves generated artwork and original alpha.
const fs=require('fs'), path=require('path'), sharp=require('sharp');
const {PNG}=require('pngjs');
const {extractSprite}=require('../AnimalWork-5Frames-2026-10-26/render-gifs.cjs');
const root=path.resolve(__dirname,'../../..');
const draft=path.join(root,'Docs/ArtDrafts/BeaverWalk-12Frames-2026-10-26');
const rawDir=path.join(__dirname,'raw-frames');

function regions(png,count,rows) {
  const {width:w,height:h,data}=png;
  const labels=new Int32Array(w*h),queue=new Int32Array(w*h),parts=[];
  let id=0;
  for(let seed=0;seed<labels.length;seed++) {
    if(labels[seed]||data[seed*4+3]<12) continue;
    id++;let a=0,b=1,x0=w,y0=h,x1=0,y1=0;queue[0]=seed;labels[seed]=id;
    while(a<b) {
      const p=queue[a++],x=p%w,y=Math.floor(p/w);
      x0=Math.min(x0,x);x1=Math.max(x1,x);y0=Math.min(y0,y);y1=Math.max(y1,y);
      for(const n of [x>0?p-1:-1,x+1<w?p+1:-1,y>0?p-w:-1,y+1<h?p+w:-1]) {
        if(n>=0&&!labels[n]&&data[n*4+3]>=12){labels[n]=id;queue[b++]=n;}
      }
    }
    if(b>1000) parts.push({id,x0,y0,x1,y1,pixels:b});
  }
  parts.sort((a,b)=>Math.floor((a.y0+a.y1)/2/(h/rows))-Math.floor((b.y0+b.y1)/2/(h/rows))||a.x0-b.x0);
  if(parts.length!==count) throw new Error(`Expected ${count} silhouettes, found ${parts.length}`);
  return {labels,parts,largeIds:new Set(parts.map(p=>p.id))};
}

async function main() {
  fs.mkdirSync(rawDir,{recursive:true});
  const correctionSource='C:/Users/admin/.codex/generated_images/01a176aa-e1c0-76a0-bae6-731004543f75/exec-2813501d-7cd5-4df4-bd28-8483c2de5df5.png';
  const correction=path.join(draft,'BeaverWalk-frames10-12-corrected.png');
  fs.copyFileSync(correctionSource,correction);
  const results=[];
  for(const [source,count,rows,take,offset] of [[path.join(draft,'BeaverWalk-sheet-candidate.png'),12,3,9,0],[correction,3,1,3,9]]) {
    const png=PNG.sync.read(fs.readFileSync(source)),reg=regions(png,count,rows);
    for(let i=0;i<take;i++) {
      const part=reg.parts[i],sprite=extractSprite(png,reg,part),frame=offset+i+1;
      const file=path.join(rawDir,`frame-${String(frame).padStart(2,'0')}.png`);
      await sharp(sprite.pixels,{raw:{width:sprite.width,height:sprite.height,channels:4}}).png().toFile(file);
      results.push({frame,file:path.relative(__dirname,file).replaceAll('\\','/'),source:path.relative(root,source).replaceAll('\\','/'),sourceRect:{x:sprite.left,y:sprite.top,width:sprite.width,height:sprite.height},silhouette:part});
    }
  }
  fs.writeFileSync(path.join(__dirname,'extraction.json'),JSON.stringify(results,null,2)+'\n');
  console.log(JSON.stringify(results.map(r=>({frame:r.frame,...r.sourceRect})),null,2));
}
main().catch(e=>{console.error(e);process.exitCode=1;});
