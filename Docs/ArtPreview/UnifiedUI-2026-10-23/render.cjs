// Static design preview of WorkshopView.cs. Does not launch Unity or run game code.
// Example state: stage 1 entered; initial resources/equipment; daily gifts unclaimed.
// Canvas text metrics approximate Unity's legacy Text; this is not a game capture.
const fs = require('node:fs');
const path = require('node:path');
const { createCanvas, loadImage, GlobalFonts } = require(path.join(process.argv[2], '@napi-rs/canvas'));
const root = path.resolve(__dirname, '../../..');
const resources = path.join(root, 'Assets/RailwayAnimals/Resources');
const SCALE = 2;
const C = { cream: '#f6eacf', muted: '#b0c3ba', mint: '#a8d8b8', gold: '#e7be77',
  brass: '#b8955b', ink: '#272b21', backdrop: '#0d1d20' };
const plates = { panel: [42,35,574,552], primary: [638,35,576,552],
  selected: [42,609,574,554], card: [638,609,576,554] };
const sprites = [[50,115,333,311],[501,63,261,363],[891,100,324,329],
  [47,482,361,360],[481,525,321,305],[900,550,298,281],
  [26,953,435,179],[476,865,367,312],[911,909,315,274]];
const giftCells = [[24,40,724,670],[752,40,682,670],[1438,40,724,670]];
const names = ['비버','곰','너구리'];
const gearNames = ['기본 장갑','작업 도구','운반 가방','레일 가방'];
const effects = ['기본 능력치','작업 효율 +15%','자원 운반량 +2','레일 운반량 +1'];
const giftNames = ['목재 50','광석 30','코인 150'];
let art;

function rounded(g, x,y,w,h,r) {
  g.beginPath(); g.moveTo(x+r,y); g.lineTo(x+w-r,y); g.quadraticCurveTo(x+w,y,x+w,y+r);
  g.lineTo(x+w,y+h-r); g.quadraticCurveTo(x+w,y+h,x+w-r,y+h);
  g.lineTo(x+r,y+h); g.quadraticCurveTo(x,y+h,x,y+h-r);
  g.lineTo(x,y+r); g.quadraticCurveTo(x,y,x+r,y); g.closePath();
}
function slice(g, role, x,y,w,h) {
  const [sx,sy,sw,sh] = plates[role], b = 108, d = b/8;
  const xs = [sx,sx+b,sx+sw-b], ys = [sy,sy+b,sy+sh-b];
  const ws = [b,sw-2*b,b], hs = [b,sh-2*b,b];
  const dx = [x,x+d,x+w-d], dy = [y,y+d,y+h-d];
  const dw = [d,w-2*d,d], dh = [d,h-2*d,d];
  for(let row=0;row<3;row++) for(let col=0;col<3;col++)
    g.drawImage(art.skin,xs[col],ys[row],ws[col],hs[row],dx[col],dy[row],dw[col],dh[row]);
}
function panel(g, role, x,y,w,h, disabled=false) {
  if(!disabled) { slice(g,role,x,y,w,h); return; }
  const layer=createCanvas(Math.round(w*SCALE),Math.round(h*SCALE));
  const lg=layer.getContext('2d'); lg.scale(SCALE,SCALE); slice(lg,role,0,0,w,h);
  const mask=createCanvas(layer.width,layer.height); mask.getContext('2d').drawImage(layer,0,0);
  lg.globalCompositeOperation='multiply'; lg.fillStyle='rgb(140,153,145)'; lg.fillRect(0,0,w,h);
  lg.globalCompositeOperation='destination-in'; lg.drawImage(mask,0,0,w,h);
  g.save(); g.globalAlpha=0.82; g.drawImage(layer,x,y,w,h); g.restore();
}
function selection(g,x,y,w,h) {
  g.save(); rounded(g,x-1,y-1,w+2,h+2,16); g.strokeStyle=C.mint; g.lineWidth=2.5; g.stroke(); g.restore();
}
function imageFit(g,img,cell,x,y,w,h,sourceW=img.width,sourceH=img.height) {
  const [rx,ry,rw,rh]=cell;
  const sx=img.width/sourceW, sy=img.height/sourceH;
  const aw=rw*sx, ah=rh*sy, s=Math.min(w/aw,h/ah);
  g.drawImage(img,rx*sx,ry*sy,aw,ah,x+(w-aw*s)/2,y+(h-ah*s)/2,aw*s,ah*s);
}
function animal(g,index,x,y,w,h) { imageFit(g,art.animals,sprites[index],x,y,w,h,1254,1254); }
function gear(g,index,x,y,w,h) {
  const iw=art.gear.width/2, ih=art.gear.height/2;
  imageFit(g,art.gear,[(index%2)*iw,Math.floor(index/2)*ih,iw,ih],x,y,w,h);
}
function wrap(g,text,width) {
  const result=[];
  for(const paragraph of text.split('\n')) {
    let current='';
    for(const ch of [...paragraph]) {
      if(current && g.measureText(current+ch).width>width) { result.push(current.trimEnd()); current=ch.trimStart(); }
      else current+=ch;
    }
    result.push(current);
  }
  return result;
}
function label(g,text,x,y,w,h,size=24,opts={}) {
  const {align='center',bold=false,color=C.cream,shadow=true,min=Math.max(14,size-4)}=opts;
  let lines=[],fontSize=size;
  for(;fontSize>=min;fontSize--) {
    g.font=`${bold?'bold':'normal'} ${fontSize}px GameKorean`;
    lines=wrap(g,text,w);
    if(lines.length*fontSize*1.448<=h+0.1) break;
  }
  fontSize=Math.max(min,fontSize); g.font=`${bold?'bold':'normal'} ${fontSize}px GameKorean`;
  lines=wrap(g,text,w);
  const lineHeight=fontSize*1.448;
  const lineCount=Math.min(lines.length,Math.max(1,Math.floor((h+0.1)/lineHeight)));
  const top=y+(h-lineCount*lineHeight)/2;
  g.save(); g.beginPath(); g.rect(x,y,w,h); g.clip();
  g.textAlign=align; g.textBaseline='alphabetic';
  const px=align==='left'?x:align==='right'?x+w:x+w/2;
  for(let i=0;i<lineCount;i++) {
    const py=top+fontSize*1.16+i*lineHeight;
    if(shadow) { g.fillStyle='rgba(4,9,8,.55)'; g.fillText(lines[i],px,py+1); }
    g.fillStyle=color; g.fillText(lines[i],px,py);
  }
  g.restore();
}
function heading(g,text,x,y,w,h,size=28) { label(g,text,x,y,w,h,size,{align:'left',bold:true}); }
function action(g,text,x,y,w,h,role='card',opts={}) {
  panel(g,role,x,y,w,h,opts.disabled);
  if(text) label(g,text,x+8,y+4,w-16,h-8,opts.size||25,{bold:true,min:21,
    color:opts.color||(role==='primary'?C.ink:C.cream),shadow:role!=='primary'});
}
function divider(g,x,y,width) {
  g.fillStyle='rgba(184,149,91,.45)'; g.fillRect(x,y,width,1);
}
function wallet(g,title,icon,value,x,y) {
  panel(g,'card',x,y,204,44);
  if(icon===null) label(g,'●',x+10,y+8,28,28,24,{color:C.gold});
  else imageFit(g,art.animals,sprites[icon],x+10,y+8,28,28,1254,1254);
  label(g,title,x+44,y+6,46,32,18,{color:C.muted});
  label(g,value,x+92,y+6,100,32,22,{align:'right',bold:true});
}
function workshop() {
  const canvas=createCanvas(720*SCALE,1280*SCALE),g=canvas.getContext('2d');
  g.scale(SCALE,SCALE); g.imageSmoothingEnabled=true; g.imageSmoothingQuality='high';
  g.fillStyle=C.backdrop; g.fillRect(0,0,720,1280); g.drawImage(art.bg,0,0,720,1280);
  panel(g,'panel',24,24,672,160);
  heading(g,'숲속 정비소',44,38,392,42,32);
  label(g,'친구들과 다음 여행을 준비해요',44,82,392,30,20,{align:'left',color:C.muted});
  action(g,'1단계 이어가기',456,36,220,80);
  wallet(g,'코인',null,'300',44,124); wallet(g,'목재',8,'60',258,124); wallet(g,'광석',4,'30',472,124);
  const x=24,y=510; panel(g,'panel',x,y,672,616);
  heading(g,'동물 성장',x+24,y+16,240,36);
  label(g,'친구를 눌러 업그레이드',x+280,y+20,368,30,20,{align:'right',color:C.muted});
  for(let i=0;i<3;i++) {
    const cx=x+20+i*216,cy=y+60;
    action(g,'',cx,cy,200,136); animal(g,i,cx+12,cy+8,64,72);
    heading(g,names[i],cx+88,cy+12,100,34,26);
    label(g,'Lv.1',cx+88,cy+48,100,30,22,{align:'left',color:C.muted});
    label(g,'성장 가능 ↑',cx+12,cy+84,176,30,22,{color:C.mint});
    g.fillStyle=C.backdrop; g.fillRect(cx+16,cy+120,168,5);
  }
  divider(g,x+24,y+212,624); heading(g,'장비 교체',x+24,y+226,240,36);
  label(g,'도구 · 가방  /  교체 무료',x+280,y+230,368,30,20,{align:'right',color:C.muted});
  for(let i=0;i<4;i++) {
    const cx=x+20+i*160,cy=y+270;
    action(g,'',cx,cy,152,112); gear(g,i,cx+52,cy+4,48,48);
    label(g,gearNames[i],cx+8,cy+54,136,30,22);
    label(g,i===0?'3마리 장착':'장비 보기 ›',cx+8,cy+84,136,24,20,{color:C.muted});
  }
  divider(g,x+24,y+396,624); heading(g,'일일 선물',x+24,y+410,360,38);
  label(g,'자정 갱신 · 12:00:00 후',x+24,y+452,384,28,19,{align:'left',color:C.muted});
  action(g,'모두 받기 (3)',x+432,y+404,220,80,'selected');
  for(let i=0;i<3;i++) {
    const cx=x+20+i*216,cy=y+488;
    action(g,'',cx,cy,200,112,'selected');
    imageFit(g,art.gifts,giftCells[i],cx+8,cy+6,64,64,2172,724);
    label(g,names[i],cx+80,cy+10,108,30,24,{bold:true});
    label(g,giftNames[i],cx+76,cy+42,112,30,21);
    label(g,'선물 받기 ›',cx+12,cy+78,176,30,22,{bold:true,min:18});
  }
  label(g,'정비소 재료는 동물 성장에 사용해요',24,1138,672,28,20,{color:C.mint});
  action(g,'난이도 선택  ▶',24,1170,672,88,'primary',{size:32});
  return canvas;
}
function equipment() {
  const canvas=workshop(),g=canvas.getContext('2d');
  g.fillStyle='rgba(6.375,15.3,16.575,.88)'; g.fillRect(0,0,720,1280);
  const x=40,y=56;
  panel(g,'panel',x,y,640,1168); heading(g,'장비 교체',x+28,y+20,480,56,30);
  action(g,'닫기',x+524,y+12,88,80); divider(g,x+28,y+100,584);
  heading(g,'1. 장착할 친구 선택',x+28,y+108,584,34,24);
  for(let i=0;i<3;i++) {
    const cx=x+28+i*198,cy=y+152,active=i===0;
    action(g,'',cx,cy,188,176,active?'selected':'card'); if(active) selection(g,cx,cy,188,176);
    animal(g,i,cx+12,cy+12,56,64); label(g,names[i],cx+76,cy+12,100,32,24);
    label(g,active?'선택됨 ✓':'선택하기',cx+76,cy+49,100,28,20,{color:active?C.mint:C.cream});
    label(g,'도구: 기본 장갑',cx+12,cy+94,164,28,20);
    label(g,'가방: 없음',cx+12,cy+132,164,28,20);
  }
  heading(g,'2. 슬롯과 장비 선택 · 교체 무료',x+28,y+344,584,34,24);
  for(let i=0;i<2;i++) {
    const tx=x+28+i*302,ty=y+388;
    action(g,i===0?'도구':'가방 ✓',tx,ty,282,72,i===1?'selected':'card');
    if(i===1) selection(g,tx,ty,282,72);
    const cx=tx,cy=y+476,item=i+2;
    action(g,'',cx,cy,282,156,i===0?'selected':'card');
    if(i===0) selection(g,cx,cy,282,156);
    gear(g,item,cx+14,cy+14,72,80);
    label(g,gearNames[item],cx+98,cy+12,170,34,25);
    label(g,effects[item],cx+98,cy+50,170,54,22);
    label(g,i===0?'선택한 장비 ✓':'눌러서 선택',cx+16,cy+112,250,28,22,{color:i===0?C.mint:C.muted});
  }
  const px=x+28,py=y+648; panel(g,'card',px,py,584,180);
  label(g,'비버 · 가방 교체 미리보기',px+16,py+8,552,32,24);
  label(g,'없음  →  운반 가방',px+16,py+44,552,40,25);
  label(g,'추가 효과 없음 → 자원 운반량 +2',px+16,py+88,552,38,22);
  label(g,'도구: 기본 장갑 유지',px+16,py+132,552,32,21,{color:C.muted});
  action(g,'비버 · 운반 가방 장착',x+28,y+888,380,88,'primary');
  action(g,'현재 가방 해제',x+420,y+888,192,88,'card',{disabled:true,color:C.muted});
  label(g,'새 여행부터 적용됩니다.\n진행 중인 판에 적용하려면 난이도 선택 → 새로 시작',x+28,y+984,584,56,20,{color:C.muted});
  action(g,'정비소로',x+28,y+1052,584,88);
  return canvas;
}
(async()=>{
  GlobalFonts.registerFromPath(path.join(resources,'Fonts/NotoSansCJKkr-Regular.otf'),'GameKorean');
  const files={bg:'Workshop-Night-v1',skin:'ForestWorkshop-UI-v3',animals:'WoodlandSprites-v1',gear:'Workshop-Equipment-v1',gifts:'Workshop-Gifts-v2'};
  art=Object.fromEntries(await Promise.all(Object.entries(files).map(async([key,name])=>[key,await loadImage(path.join(resources,'Art',name+'.png'))])));
  const lobby=workshop(),detail=equipment();
  fs.writeFileSync(path.join(__dirname,'workshop-full.png'),lobby.toBuffer('image/png'));
  fs.writeFileSync(path.join(__dirname,'equipment-full.png'),detail.toBuffer('image/png'));
  console.log(JSON.stringify({kind:'static source-layout preview; not Unity capture',example:'Initial resources; stage 1 in progress; Beaver / carry bag selected',files:['workshop-full.png','equipment-full.png'],size:[1440,2560]}));
})().catch(e=>{ console.error(e); process.exitCode=1; });
