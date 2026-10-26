// Prepare approved-A identity references and cropped leg-only pose guides.
const fs=require('fs'),path=require('path'),sharp=require('sharp');
const root=path.resolve(__dirname,'../../..');
const draft=path.join(root,'Docs/ArtDrafts/AnimalWalk-ApprovedA-2026-10-26');
const previous=path.join(root,'Docs/ArtPreview/AnimalWalk-OriginalMatch-2026-10-26');
const animals=[
  {key:'Bear',name:'곰',base:'exec-3028febd-b4c4-445c-b0b9-385826a10449.png',anchorX:210,anchorFraction:.486},
  {key:'Raccoon',name:'너구리',base:'exec-a0989484-02f8-4a18-950d-c8fd4bc5aba2.png',anchorX:235,anchorFraction:.600}
];
const blank=(w,h)=>sharp({create:{width:w,height:h,channels:4,background:{r:0,g:0,b:0,alpha:0}}});
async function main(){
  fs.mkdirSync(draft,{recursive:true});
  const guide=[];
  for(let i=0;i<12;i++){
    const file=path.join(root,'Docs/ArtPreview/WalkPose-12Frames-2026-10-26/frames',`pose-${String(i+1).padStart(2,'0')}.svg`);
    const page=await sharp(file).png().toBuffer();
    const crop=await sharp(page).extract({left:774,top:180,width:274,height:300}).png().toBuffer();
    const label=Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="274" height="300"><text x="14" y="25" font-size="20" fill="#eee5cf" font-family="Arial">${String(i+1).padStart(2,'0')}</text></svg>`);
    guide.push({input:await sharp(crop).composite([{input:label,left:0,top:0}]).png().toBuffer(),left:i%4*274,top:Math.floor(i/4)*300});
  }
  await blank(1096,900).composite(guide).png().toFile(path.join(draft,'WalkingFeet-12Phase-Guide.png'));
  for(const a of animals){
    const dir=path.join(draft,a.key);fs.mkdirSync(dir,{recursive:true});
    const source=path.join('C:/Users/admin/.codex/generated_images/01a176aa-e1c0-76a0-bae6-731004543f75',a.base);
    const base=path.join(dir,`${a.key}-ApprovedA-NoTool.png`);fs.copyFileSync(source,base);
    fs.copyFileSync(path.join(previous,`${a.key}-approved-work-reference.png`),path.join(dir,`${a.key}-ApprovedA-Original.png`));
    const trimmed=await sharp(base).trim({threshold:5}).png().toBuffer();
    const meta=await sharp(trimmed).metadata();
    const height=260,width=Math.round(meta.width*height/meta.height);
    const scaled=await sharp(trimmed).resize(width,height).png().toBuffer();
    const left=Math.round(a.anchorX-width*a.anchorFraction),top=290-height;
    const cell=await blank(400,330).composite([{input:scaled,left,top}]).png().toBuffer();
    fs.writeFileSync(path.join(dir,`${a.key}-ApprovedA-BaseCell.png`),cell);
    await blank(1600,990).composite(Array.from({length:12},(_,i)=>({input:cell,left:i%4*400,top:Math.floor(i/4)*330})))
      .png().toFile(path.join(dir,`${a.key}-ApprovedA-12Cell-EditTemplate.png`));
    fs.writeFileSync(path.join(dir,'identity.json'),JSON.stringify({...a,choice:'A: user-approved five-frame work art',
      source:`Assets/RailwayAnimals/Resources/Art/${a.key}Work-v1.png`,
      policy:'The previous walking artwork B is not an appearance reference. The tool-free base is an ImageGen edit of A.',
      baseCell:{width:400,height:330,ground:290,left,top,spriteWidth:width,spriteHeight:height},
      template:'Twelve repeated A base images, an editing canvas only, not a completed walk.'},null,2)+'\n');
  }
  fs.writeFileSync(path.join(__dirname,'animals.json'),JSON.stringify(animals,null,2)+'\n');
  console.log(draft);
}
main().catch(e=>{console.error(e);process.exitCode=1});
