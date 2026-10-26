// Prepares editing references from the actual game artwork; no Unity execution.
const fs=require('fs'),path=require('path'),sharp=require('sharp');
const root=path.resolve(__dirname,'../../..');
const draft=path.join(root,'Docs/ArtDrafts/AnimalWalk-OriginalMatch-2026-10-26');
const animals=[
  {key:'Bear',name:'곰',source:'BearActions-v2',anchorX:210},
  {key:'Raccoon',name:'너구리',source:'RaccoonActions-v2',anchorX:235}
];
const map=[0,0,1,1,1,2,2,2,3,3,3,0];
async function main(){
  const records=[];
  for(const animal of animals){
    const dir=path.join(draft,animal.key);fs.mkdirSync(dir,{recursive:true});
    const art=path.join(root,'Assets/RailwayAnimals/Resources/Art');
    const original=path.join(art,animal.source+'.png');
    const metadata=JSON.parse(fs.readFileSync(path.join(art,animal.source+'-frames.json'),'utf8'));
    const scale=264/metadata.pixelsPerUnit,cells=[];
    for(let k=0;k<4;k++){
      const f=metadata.frames[k];
      const sprite=await sharp(original).extract({left:f.x,top:f.y,width:f.width,height:f.height})
        .resize(Math.round(f.width*scale),Math.round(f.height*scale)).png().toBuffer();
      const left=Math.round(animal.anchorX-(f.anchorX-f.x)*scale),top=Math.round(290-(f.anchorY-f.y)*scale);
      cells.push(await sharp({create:{width:400,height:330,channels:4,background:{r:0,g:0,b:0,alpha:0}}})
        .composite([{input:sprite,left,top}]).png().toBuffer());
      fs.writeFileSync(path.join(dir,`original-key-${k+1}.png`),cells[k]);
    }
    await sharp({create:{width:1600,height:990,channels:4,background:{r:0,g:0,b:0,alpha:0}}})
      .composite(map.map((k,i)=>({input:cells[k],left:i%4*400,top:Math.floor(i/4)*330})))
      .png().toFile(path.join(dir,`Original${animal.key}-12Frame-EditTemplate.png`));
    const f=metadata.frames[1];
    await sharp(original).extract({left:f.x,top:f.y,width:f.width,height:f.height}).png().toFile(path.join(dir,`Original${animal.key}-Idle.png`));
    const record={...animal,sourceFile:`Assets/RailwayAnimals/Resources/Art/${animal.source}.png`,scale,
      cellWidth:400,cellHeight:330,columns:4,rows:3,ground:290,originalKeysAt:[1,4,7,10],map,
      note:'Template consists of repeated existing artwork. Only the later ImageGen intermediate poses are newly authored.'};
    records.push(record);fs.writeFileSync(path.join(dir,'template.json'),JSON.stringify(record,null,2)+'\n');
  }
  fs.writeFileSync(path.join(__dirname,'animals.json'),JSON.stringify(records,null,2)+'\n');
  console.log(JSON.stringify(records,null,2));
}
main().catch(e=>{console.error(e);process.exitCode=1});
