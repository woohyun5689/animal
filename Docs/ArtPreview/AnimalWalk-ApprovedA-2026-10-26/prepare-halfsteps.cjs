// Prepare each leg's half-cycle separately, retaining the selected A identity.
const fs=require('fs'),path=require('path'),sharp=require('sharp');
const root=path.resolve(__dirname,'../../..'),draft=path.join(root,'Docs/ArtDrafts/AnimalWalk-ApprovedA-2026-10-26');
const animals=JSON.parse(fs.readFileSync(path.join(__dirname,'animals.json'),'utf8'));
const sources={Bear:'exec-4159d64b-d108-427d-882c-644dcb7234a1.png',Raccoon:'exec-3dbcda17-5194-437a-8f7a-aba63fea9664.png'};
const blank=(w,h)=>sharp({create:{width:w,height:h,channels:4,background:{r:0,g:0,b:0,alpha:0}}});
async function main(){
  for(const half of ['Far','Near']){
    const offset=half==='Far'?0:6,layers=[];
    for(let i=0;i<6;i++){
      const file=path.join(root,'Docs/ArtPreview/WalkPose-12Frames-2026-10-26/frames',`pose-${String(offset+i+1).padStart(2,'0')}.svg`);
      const page=await sharp(file).png().toBuffer();
      const crop=await sharp(page).extract({left:774,top:180,width:274,height:300}).png().toBuffer();
      const label=Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="274" height="300"><text x="14" y="25" font-size="20" fill="#eee5cf" font-family="Arial">${offset+i+1}</text></svg>`);
      layers.push({input:await sharp(crop).composite([{input:label,left:0,top:0}]).png().toBuffer(),left:i%3*274,top:Math.floor(i/3)*300});
    }
    await blank(822,600).composite(layers).png().toFile(path.join(draft,`Feet-${half}Half-Guide.png`));
  }
  for(const a of animals){
    const dir=path.join(draft,a.key),source=path.join('C:/Users/admin/.codex/generated_images/01a176aa-e1c0-76a0-bae6-731004543f75',sources[a.key]);
    fs.copyFileSync(source,path.join(dir,`${a.key}-Rejected-OneLeg-12Frames.png`));
    const meta=await sharp(source).metadata();
    for(const half of ['Far','Near']){
      const k=half==='Far'?0:6,col=k%4,row=Math.floor(k/4);
      const x0=Math.round(col*meta.width/4),x1=Math.round((col+1)*meta.width/4),y0=Math.round(row*meta.height/3),y1=Math.round((row+1)*meta.height/3);
      const region=await sharp(source).extract({left:x0,top:y0,width:x1-x0,height:y1-y0}).png().toBuffer();
      const trim=await sharp(region).trim({threshold:5}).png().toBuffer(),info=await sharp(trim).metadata();
      const height=260,width=Math.round(info.width*height/info.height);
      const sprite=await sharp(trim).resize(width,height).png().toBuffer();
      const cell=await blank(400,330).composite([{input:sprite,left:Math.round(a.anchorX-width*a.anchorFraction),top:30}]).png().toBuffer();
      fs.writeFileSync(path.join(dir,`${a.key}-${half}Half-Start.png`),cell);
      await blank(1200,660).composite(Array.from({length:6},(_,i)=>({input:cell,left:i%3*400,top:Math.floor(i/3)*330})))
        .png().toFile(path.join(dir,`${a.key}-${half}Half-EditTemplate.png`));
    }
  }
  console.log('Prepared two six-pose half-cycle templates for each animal.');
}
main().catch(e=>{console.error(e);process.exitCode=1});
