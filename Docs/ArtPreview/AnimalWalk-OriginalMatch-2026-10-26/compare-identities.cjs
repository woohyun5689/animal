// Displays unmodified source sprites at a common world-to-pixel scale.
const fs=require('fs'),path=require('path'),sharp=require('sharp');
const root=path.resolve(__dirname,'../../..');
const art=path.join(root,'Assets/RailwayAnimals/Resources/Art');
async function main(){
  const layers=[];
  for(const [row,animal] of ['Bear','Raccoon'].entries()){
    for(const [column,name] of [`${animal}Work-v1`,`${animal}Actions-v2`].entries()){
      const sheet=JSON.parse(fs.readFileSync(path.join(art,name+'-frames.json'),'utf8')),f=sheet.frames[0];
      const scale=240/sheet.pixelsPerUnit;
      const raw=await sharp(path.join(art,name+'.png')).extract({left:f.x,top:f.y,width:f.width,height:f.height}).png().toBuffer();
      const refName=`${animal}-${column===0?'approved-work':'existing-walk'}-reference.png`;
      fs.writeFileSync(path.join(__dirname,refName),raw);
      const resized=await sharp(raw).resize(Math.round(f.width*scale),Math.round(f.height*scale)).png().toBuffer();
      layers.push({input:resized,left:Math.round(235+column*420-(f.anchorX-f.x)*scale),top:Math.round(350+row*330-(f.anchorY-f.y)*scale)});
    }
  }
  const bg=Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="880" height="720"><rect width="880" height="720" rx="20" fill="#142b22"/><g font-family="Malgun Gothic, sans-serif" fill="#f0e6ce"><text x="36" y="42" font-size="24" font-weight="700">A · 확정한 작업 이미지</text><text x="456" y="42" font-size="24" font-weight="700">B · 기존 걷기 이미지</text><text x="24" y="92" font-size="20">곰</text><text x="24" y="422" font-size="20">너구리</text></g><path d="M440 60V700M20 382H860" stroke="#47604a"/></svg>`);
  await sharp(bg).composite(layers).png().toFile(path.join(__dirname,'OriginalIdentity-Comparison.png'));
  console.log(path.join(__dirname,'OriginalIdentity-Comparison.png'));
}
main().catch(e=>{console.error(e);process.exitCode=1});
