// Package the generated button: alpha crop and uniform resize only.
const fs=require('fs'),path=require('path'),crypto=require('crypto'),sharp=require('sharp');
const root=path.resolve(__dirname,'../../..');
const raw=path.join(__dirname,'PauseMenu-Button-original.png');
const source='C:/Users/admin/.codex/generated_images/01a176aa-e1c0-76a0-bae6-731004543f75/exec-58b49c3e-3845-4fea-9d75-e3e061a01520.png';
const out=path.join(root,'Assets/RailwayAnimals/Resources/Art/PauseMenu-Button-v1.png');
async function main(){
  fs.copyFileSync(source,raw);
  const cropped=await sharp(raw).trim({threshold:4}).png().toBuffer();
  await sharp(cropped).resize(256,256,{fit:'contain',background:{r:0,g:0,b:0,alpha:0}}).png().toFile(out);
  const template=fs.readFileSync(path.join(root,'Assets/RailwayAnimals/Resources/Art/ForestWorkshop-UI-v3.png.meta'),'utf8');
  if(!fs.existsSync(out+'.meta'))fs.writeFileSync(out+'.meta',template.replace(/^guid: .*$/m,'guid: '+crypto.randomUUID().replaceAll('-','')).replaceAll('maxTextureSize: 2048','maxTextureSize: 256'));
  await sharp(out).resize(88,88).png().toFile(path.join(__dirname,'PauseMenu-Button-88px.png'));
  const m=await sharp(out).metadata();console.log(JSON.stringify({asset:out,width:m.width,height:m.height,alpha:m.hasAlpha}));
}
main().catch(e=>{console.error(e);process.exitCode=1});
