const fs = require('fs');
const path = require('path');
const sharp = require('sharp');
const root = path.resolve(__dirname, '../../..');
const draft = path.join(root,'Docs/ArtDrafts/BeaverWalk-12Frames-2026-10-26');
async function main() {
  fs.mkdirSync(draft,{recursive:true});
  const original='C:/Users/admin/.codex/generated_images/01a176aa-e1c0-76a0-bae6-731004543f75/exec-3938d6f7-363c-4203-9dd4-0eda2ca47ea6.png';
  fs.copyFileSync(original,path.join(draft,'BeaverWalk-sheet-candidate.png'));
  const cell = await sharp(original).extract({left:0,top:771,width:340,height:385}).png().toBuffer();
  await sharp(cell).trim({threshold:5}).png().toFile(path.join(draft,'BeaverWalk-frame09-reference.png'));
  console.log(draft);
}
main().catch(e=>{console.error(e);process.exitCode=1});
