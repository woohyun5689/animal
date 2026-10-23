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
  panel(g,'card',x,y,216,48);
  if(icon===null) label(g,'●',x+10,y+8,28,28,24,{color:C.gold});
  else imageFit(g,art.animals,sprites[icon],x+10,y+8,28,28,1254,1254);
  label(g,title,x+44,y+6,46,32,18,{color:C.muted});
  label(g,value,x+92,y+6,112,32,22,{align:'right',bold:true});
}
function badge(g,count,x,y) {
  g.fillStyle=C.gold; rounded(g,x,y,32,32,7); g.fill();
  label(g,String(count),x,y,32,32,18,{bold:true,color:C.ink,shadow:false});
}
function rail(g,x,y,w,h) {
  g.save(); g.translate(x,y); g.scale(w/64,h/64);
  g.fillStyle='rgb(175,118,65)';
  for(let i=0;i<3;i++) g.fillRect(8,12+i*16,48,8);
  g.fillStyle='rgb(187,205,205)'; g.fillRect(17,5,7,54); g.fillRect(40,5,7,54);
  g.fillStyle=C.cream; g.fillRect(18,5,1,54); g.fillRect(41,5,1,54);
  g.restore();
}
function workshop(activeMenu=2) {
  const canvas=createCanvas(720*SCALE,1280*SCALE),g=canvas.getContext('2d');
  g.scale(SCALE,SCALE); g.imageSmoothingEnabled=true; g.imageSmoothingQuality='high';
  g.fillStyle=C.backdrop; g.fillRect(0,0,720,1280); g.drawImage(art.bg,0,0,720,1280);
  wallet(g,'코인',null,'300',24,24); wallet(g,'목재',8,'60',252,24); wallet(g,'광석',4,'30',480,24);
  label(g,'숲속 정비소',144,94,432,56,38,{bold:true});
  label(g,'친구들과 떠나는 다음 여행',144,154,432,32,20);
  label(g,'첫 출발 · 여행을 준비해요',112,868,496,44,28,{bold:true});
  label(g,'성장 · 장비 · 선물은 아래 메뉴에서',88,914,544,28,20,{color:C.muted});
  action(g,'1단계 이어가기',232,944,256,80);
  action(g,'난이도 선택  ▶',152,1036,416,92,'primary',{size:30});
  g.fillStyle='rgba(13,29,32,.84)'; g.fillRect(0,1142,720,138);
  const titles=['동물 성장','장비 교체','정비소','일일 선물','철도 지도'];
  for(let i=0;i<5;i++) {
    const home=i===2,x=12+i*140,y=home?1144:1160;
    action(g,'',x,y,136,home?112:96,i===activeMenu?'selected':'card');
    if(i===0) animal(g,0,x+42,y+8,52,52);
    if(i===1) gear(g,1,x+42,y+8,52,52);
    if(i===2) imageFit(g,art.animals,sprites[6],x+32,y+8,72,64,1254,1254);
    if(i===3) imageFit(g,art.gifts,giftCells[2],x+42,y+8,52,52,2172,724);
    if(i===4) rail(g,x+42,y+8,52,52);
    label(g,titles[i],x+4,y+(home?78:64),128,28,20,{bold:true,min:17,color:i===activeMenu?C.mint:C.cream});
    if(i===0 || i===3) badge(g,3,x+100,y-8);
  }
  return canvas;
}
function menu(title,height,active,back=false) {
  const canvas=workshop(active),g=canvas.getContext('2d'),x=40,y=(1280-height)/2;
  g.fillStyle='rgba(6.375,15.3,16.575,.88)'; g.fillRect(0,0,720,1280);
  panel(g,'panel',x,y,640,height); heading(g,title,x+28,y+20,480,56,30);
  action(g,back?'뒤로':'닫기',x+524,y+12,88,80); divider(g,x+28,y+100,584);
  return {canvas,g,x,y};
}
function crew() {
  const {canvas,g,x,y}=menu('동물 성장',824,0);
  label(g,'보유  코인 300 · 목재 60 · 광석 30',x+28,y+112,584,36,22,{color:C.muted});
  label(g,'성장시킬 친구를 선택하세요',x+28,y+156,584,34,24);
  for(let i=0;i<3;i++) {
    const cx=x+28,cy=y+208+i*168;
    action(g,'',cx,cy,584,148); animal(g,i,cx+16,cy+12,96,112);
    heading(g,names[i],cx+132,cy+16,276,38,28);
    label(g,'Lv.1',cx+428,cy+16,132,34,24,{color:C.muted,align:'right'});
    label(g,'성장 가능 ↑',cx+132,cy+62,428,34,24,{color:C.mint,align:'left'});
    g.fillStyle=C.backdrop; g.fillRect(cx+132,cy+118,428,8);
  }
  action(g,'정비소로',x+28,y+708,584,88);
  return canvas;
}
function gifts() {
  const {canvas,g,x,y}=menu('일일 선물',876,3);
  label(g,'친구들이 오늘의 선물을 준비했어요',x+28,y+112,584,40,26);
  label(g,'자정 갱신 · 12:00:00 후',x+28,y+160,584,30,20,{color:C.muted});
  for(let i=0;i<3;i++) {
    const cx=x+28,cy=y+208+i*136;
    panel(g,'card',cx,cy,584,128);
    imageFit(g,art.gifts,giftCells[i],cx+12,cy+8,112,112,2172,724);
    heading(g,names[i],cx+140,cy+18,224,38,28);
    label(g,giftNames[i],cx+140,cy+64,224,36,26,{align:'left'});
    action(g,'받기',cx+384,cy+20,176,88,'selected');
  }
  label(g,'동물마다 하루에 한 번 받을 수 있어요',x+28,y+616,584,32,20,{color:C.muted});
  action(g,'모두 받기 (3)',x+28,y+656,584,88,'primary');
  action(g,'정비소로',x+28,y+760,584,88);
  return canvas;
}
function equipment(selected=true,bag=true) {
  const canvas=workshop(1),g=canvas.getContext('2d');
  g.fillStyle='rgba(6.375,15.3,16.575,.88)'; g.fillRect(0,0,720,1280);
  const x=40,y=56;
  panel(g,'panel',x,y,640,1168); heading(g,'장비 교체',x+28,y+20,480,56,30);
  action(g,'닫기',x+524,y+12,88,80); divider(g,x+28,y+100,584);
  heading(g,'1. 장착할 친구 선택',x+28,y+108,584,34,24);
  for(let i=0;i<3;i++) {
    const cx=x+28+i*198,cy=y+152,active=selected && i===0;
    action(g,'',cx,cy,188,176,active?'selected':'card'); if(active) selection(g,cx,cy,188,176);
    animal(g,i,cx+12,cy+12,56,64); label(g,names[i],cx+76,cy+12,100,32,24);
    label(g,active?'선택됨 ✓':'선택하기',cx+76,cy+49,100,28,20,{color:active?C.mint:C.cream});
    label(g,'도구: 기본 장갑',cx+12,cy+94,164,28,20);
    label(g,'가방: 없음',cx+12,cy+132,164,28,20);
  }
  heading(g,'2. 슬롯과 장비 선택 · 교체 무료',x+28,y+344,584,34,24);
  for(let i=0;i<2;i++) {
    const tx=x+28+i*302,ty=y+388;
    const activeSlot=i===(bag?1:0);
    action(g,(i===0?'도구':'가방')+(activeSlot?' ✓':''),tx,ty,282,72,activeSlot?'selected':'card');
    if(activeSlot) selection(g,tx,ty,282,72);
    const cx=tx,cy=y+476,item=i+(bag?2:0);
    action(g,'',cx,cy,282,156,i===0?'selected':'card');
    if(i===0) selection(g,cx,cy,282,156);
    gear(g,item,cx+14,cy+14,72,80);
    label(g,gearNames[item],cx+98,cy+12,170,34,25);
    label(g,effects[item],cx+98,cy+50,170,54,22);
    label(g,i===0?'선택한 장비 ✓':'눌러서 선택',cx+16,cy+112,250,28,22,{color:i===0?C.mint:C.muted});
  }
  const px=x+28,py=y+648; panel(g,'card',px,py,584,180);
  label(g,selected?'비버 · 가방 교체 미리보기':'위에서 장착할 친구를 선택하세요',px+16,py+8,552,32,24);
  label(g,selected?'없음  →  운반 가방':'친구마다 도구와 가방을 따로 관리해요',px+16,py+44,552,40,25);
  label(g,selected?'추가 효과 없음 → 자원 운반량 +2':'도구 1개 + 가방 1개를 함께 장착할 수 있어요',px+16,py+88,552,38,22);
  label(g,selected?'도구: 기본 장갑 유지':'친구 선택 후 ‘장착’을 눌러야 변경돼요',px+16,py+132,552,32,21,{color:C.muted});
  action(g,selected?'비버 · 운반 가방 장착':'친구를 먼저 선택하세요',x+28,y+888,bag?380:584,88,selected?'primary':'card',selected?{}:{disabled:true,color:C.muted});
  if(bag) action(g,'현재 가방 해제',x+420,y+888,192,88,'card',{disabled:true,color:C.muted});
  label(g,'새 여행부터 적용됩니다.\n진행 중인 판에 적용하려면 난이도 선택 → 새로 시작',x+28,y+984,584,56,20,{color:C.muted});
  action(g,'정비소로',x+28,y+1052,584,88);
  return canvas;
}
function upgrade() {
  const {canvas,g,x,y}=menu('비버 업그레이드',940,0,true);
  animal(g,0,x+28,y+112,136,136);
  heading(g,'Lv.1  →  Lv.2',x+184,y+112,428,48,32);
  label(g,'작업 효율 +0% → +10%\n장비 보너스 포함',x+184,y+168,428,80,24,{color:C.mint});
  const px=x+28,py=y+264; panel(g,'card',px,py,584,252);
  label(g,'재료',px+20,py+12,100,36,24);
  label(g,'보유 / 필요',px+130,py+12,250,36,24);
  label(g,'상태',px+396,py+12,164,36,24);
  ['코인','목재','광석'].forEach((name,i)=>{
    const ry=py+62+i*62;
    label(g,name,px+20,ry,100,50,24);
    label(g,['300 / 100','60 / 10','30 / 5'][i],px+130,ry,250,50,24);
    label(g,'충분',px+396,ry,164,50,22,{color:C.mint});
  });
  label(g,'재료가 준비됐어요. 한 단계 성장시킬 수 있어요.',x+28,y+532,584,64,24,{color:C.mint});
  action(g,'업그레이드',x+28,y+614,584,88,'primary');
  label(g,'새 여행부터 적용됩니다.\n진행 중인 판에 적용하려면 난이도 선택 → 새로 시작',x+28,y+718,584,70,22,{color:C.muted});
  action(g,'친구 목록으로',x+28,y+820,584,88);
  return canvas;
}
function stageMap() {
  const canvas=createCanvas(720*SCALE,1280*SCALE),g=canvas.getContext('2d');
  g.scale(SCALE,SCALE); g.imageSmoothingEnabled=true; g.imageSmoothingQuality='high';
  g.fillStyle=C.backdrop; g.fillRect(0,0,720,1280); g.drawImage(art.map,0,0,720,1280);
  panel(g,'panel',24,24,672,144);
  heading(g,'난이도 선택',44,38,520,42,32);
  label(g,'철도 지도 · 여행할 역을 골라요',44,84,520,30,20,{align:'left',color:C.muted});
  action(g,'닫기',588,44,88,88);
  label(g,'완료 0 / 60  ·  전체 개방',44,130,520,28,19,{align:'left',color:C.muted});
  panel(g,'panel',24,190,272,168);
  label(g,'첫 숲길',40,202,240,44,26,{bold:true});
  label(g,'1 / 6',120,276,80,40,22);
  action(g,'◀',40,258,80,80,'card',{disabled:true}); action(g,'▶',200,258,80,80);
  const stops=[[200,858],[430,728],[500,650],[515,570],[320,505],[457,440],[541,366],[377,314],[485,260],[598,211]];
  stops.forEach(([sx,sy],i)=>{
    const x=sx-38,y=sy-38; panel(g,i===0?'selected':'card',x,y,76,76);
    if(i===0) selection(g,x,y,76,76);
    label(g,String(i+1),x+6,y+4,64,45,31,{bold:true});
    label(g,i===0?'선택됨':'출발',x+4,y+47,68,22,14,{color:i===0?C.mint:C.muted});
  });
  const x=24,y=962; panel(g,'panel',x,y,672,294);
  imageFit(g,art.animals,sprites[6],x+24,y+24,112,74,1254,1254);
  heading(g,'첫 출발',x+150,y+12,494,50,32);
  label(g,'1단계 · 튜토리얼',x+150,y+64,494,36,22,{align:'left',color:C.mint});
  label(g,'돌아간 뒤 ‘출발·재개’를 누르면 이어서 진행해요.\n‘새로 시작’은 현재 판을 초기화합니다.',x+28,y+104,616,72,20,{color:C.muted});
  action(g,'플레이 화면으로',x+20,y+186,416,88,'primary',{size:30});
  action(g,'새로 시작',x+448,y+186,204,88);
  return canvas;
}
(async()=>{
  GlobalFonts.registerFromPath(path.join(resources,'Fonts/NotoSansCJKkr-Regular.otf'),'GameKorean');
  const files={bg:'Workshop-Home-v4',skin:'ForestWorkshop-UI-v3',animals:'WoodlandSprites-v1',gear:'Workshop-Equipment-v1',gifts:'Workshop-Gifts-v2',map:'StageSelection-NightRailway-v1'};
  art=Object.fromEntries(await Promise.all(Object.entries(files).map(async([key,name])=>[key,await loadImage(path.join(resources,'Art',name+'.png'))])));
  const views={'workshop-full':workshop(),'crew-full':crew(),'gifts-full':gifts(),'equipment-full':equipment(),
    'equipment-entry-full':equipment(false,false),'upgrade-full':upgrade(),'stage-map-full':stageMap()};
  for(const [name,canvas] of Object.entries(views)) fs.writeFileSync(path.join(__dirname,name+'.png'),canvas.toBuffer('image/png'));
  console.log(JSON.stringify({kind:'static source-layout preview; not Unity capture',example:'Initial resources; stage 1 in progress; Beaver / carry bag selected',files:Object.keys(views).map(name=>name+'.png'),size:[1440,2560]}));
})().catch(e=>{ console.error(e); process.exitCode=1; });
