// Static layout illustration using the same UI atlas and geometry as GameHud.
// This does not launch Unity or run gameplay, tests, compilation, or a build.
const fs=require('fs'),path=require('path'),sharp=require('sharp');
const root=path.resolve(__dirname,'../../..');
const atlas=path.join(root,'Assets/RailwayAnimals/Resources/Art/ForestWorkshop-UI-v3.png');
const regions={Panel:{left:42,top:35,width:574,height:552},Primary:{left:638,top:35,width:576,height:552},Card:{left:638,top:609,width:576,height:554}};
const blank=(w,h,bg)=>sharp({create:{width:w,height:h,channels:4,background:bg||{r:0,g:0,b:0,alpha:0}}});
async function panel(role,w,h){
  const r=regions[role],input=await sharp(atlas).extract(r).png().toBuffer();
  const sx=[0,108,r.width-108,r.width],sy=[0,108,r.height-108,r.height];
  const dx=[0,14,w-14,w],dy=[0,14,h-14,h],parts=[];
  for(let y=0;y<3;y++)for(let x=0;x<3;x++){
    const part=await sharp(input).extract({left:sx[x],top:sy[y],width:sx[x+1]-sx[x],height:sy[y+1]-sy[y]}).png().toBuffer();
    parts.push({input:await sharp(part).resize(dx[x+1]-dx[x],dy[y+1]-dy[y],{fit:'fill'}).png().toBuffer(),left:dx[x],top:dy[y]});
  }
  return blank(w,h).composite(parts).png().toBuffer();
}
async function main(){
  const layers=[{input:await panel('Panel',592,456),left:64,top:52},
    {input:await panel('Card',88,88),left:556,top:64}];
  for(let i=0;i<3;i++)layers.push({input:await panel(i===0?'Primary':'Card',536,88),left:92,top:184+i*104});
  const labels=Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="720" height="560"><g font-family="Malgun Gothic, Noto Sans CJK KR, sans-serif" text-anchor="middle"><text x="360" y="110" font-size="32" font-weight="700" fill="#f6eacf">일시정지</text><text x="360" y="151" font-size="20" fill="#b0c3ba">22단계 · 00:00</text><text x="360" y="237" font-size="24" font-weight="700" fill="#272b21">계속하기</text><text x="360" y="341" font-size="24" font-weight="700" fill="#f6eacf">다시 시작</text><text x="360" y="445" font-size="24" font-weight="700" fill="#f6eacf">정비소로</text><text x="360" y="544" font-size="15" fill="#b0c3ba">정적 배치 미리보기 · 게임 실행 화면 아님</text></g><g stroke="#f6eacf" stroke-width="5"><path d="M584.4 92.4 L615.6 123.6 M584.4 123.6 L615.6 92.4"/></g></svg>`);
  layers.push({input:labels,left:0,top:0});
  const out=path.join(__dirname,'PauseMenu-Compact-preview.png');
  await blank(720,560,'#0d1d20').composite(layers).png().toFile(out);
  fs.writeFileSync(path.join(__dirname,'layout.json'),JSON.stringify({kind:'Static UI layout preview, not a game screenshot',source:'GameHud.BuildGameplayMenu',card:{width:592,height:456},buttons:['계속하기','다시 시작','정비소로'],buttonHeight:88,buttonTop:[132,236,340],image:'PauseMenu-Compact-preview.png'},null,2)+'\n');
  console.log(out);
}
main().catch(e=>{console.error(e);process.exitCode=1});
