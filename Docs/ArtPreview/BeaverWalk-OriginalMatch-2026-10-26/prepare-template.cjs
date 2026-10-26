// Copy the actual game sprites into a twelve-cell editing template.
// No character drawing or game execution; this is image asset preparation.
const fs=require('fs'),path=require('path'),sharp=require('sharp');
const root=path.resolve(__dirname,'../../..');
const draft=path.join(root,'Docs/ArtDrafts/BeaverWalk-OriginalMatch-2026-10-26');
async function main(){
  fs.mkdirSync(draft,{recursive:true});
  const art=path.join(root,'Assets/RailwayAnimals/Resources/Art');
  const source=path.join(art,'BeaverActions-v1.png');
  const metadata=JSON.parse(fs.readFileSync(path.join(art,'BeaverActions-v1-frames.json'),'utf8'));
  const cells=[]; const scale=1.1;
  for(let i=0;i<4;i++){
    const f=metadata.frames[i];
    const sprite=await sharp(source).extract({left:f.x,top:f.y,width:f.width,height:f.height})
      .resize(Math.round(f.width*scale),Math.round(f.height*scale)).png().toBuffer();
    const left=Math.round(235-(f.anchorX-f.x)*scale);
    const top=Math.round(290-(f.anchorY-f.y)*scale);
    cells.push(await sharp({create:{width:400,height:330,channels:4,background:{r:0,g:0,b:0,alpha:0}}})
      .composite([{input:sprite,left,top}]).png().toBuffer());
    fs.writeFileSync(path.join(draft,`original-key-${i+1}.png`),cells[i]);
  }
  const map=[0,0,1,1,1,2,2,2,3,3,3,0];
  await sharp({create:{width:1600,height:990,channels:4,background:{r:0,g:0,b:0,alpha:0}}})
    .composite(map.map((k,i)=>({input:cells[k],left:i%4*400,top:Math.floor(i/4)*330})))
    .png().toFile(path.join(draft,'OriginalBeaver-12Frame-EditTemplate.png'));
  await sharp({create:{width:1600,height:330,channels:4,background:{r:0,g:0,b:0,alpha:0}}})
    .composite(cells.map((input,i)=>({input,left:i*400,top:0}))).png().toFile(path.join(draft,'OriginalBeaver-4WalkKeys.png'));
  const idle=metadata.frames[1];
  await sharp(source).extract({left:idle.x,top:idle.y,width:idle.width,height:idle.height}).png()
    .toFile(path.join(draft,'OriginalBeaver-Idle.png'));
  fs.writeFileSync(path.join(draft,'template.json'),JSON.stringify({source:'Assets/RailwayAnimals/Resources/Art/BeaverActions-v1.png',
    cellWidth:400,cellHeight:330,columns:4,rows:3,scale,originalKeyAtFrames:{1:0,4:1,7:2,10:3},templateMap:map,
    note:'The existing four game poses are copied into twelve cells to constrain identity. This file is an editing template, not twelve newly authored poses.'},null,2)+'\n');
  console.log(draft);
}
main().catch(e=>{console.error(e);process.exitCode=1});
