// Static artwork/layout illustration only; does not launch Unity or simulate gameplay.
const fs = require('fs');
const path = require('path');
const { chromium } = require('playwright');
const root = path.resolve(__dirname, '../..');
const image = name => 'data:image/png;base64,' + fs.readFileSync(path.join(root, 'Assets/RailwayAnimals/Resources/Art', name)).toString('base64');
const stages = JSON.parse(fs.readFileSync(path.join(root, 'Assets/RailwayAnimals/Resources/CampaignStages.json'), 'utf8')).stages;
const html = `<!doctype html><meta charset="utf-8"><title>큰 바위 적용 소재 미리보기</title>
<style>body{margin:0;background:#17251f}canvas{display:block}</style><canvas width="1600" height="1320"></canvas>
<script>
const stages=${JSON.stringify([stages[1], stages[2]])};
const atlas=new Image(), rock=new Image();
atlas.src=${JSON.stringify(image('WoodlandSprites-v1.png'))};rock.src=${JSON.stringify(image('LargeBoulder-v2.png'))};
const c=document.querySelector('canvas'),g=c.getContext('2d');
const key=(x,y)=>x+','+y;
function label(text,x,y,size=22,color='#e5eadc'){g.fillStyle=color;g.font=size+'px "Malgun Gothic",sans-serif';g.fillText(text,x,y);}
function art(region,x,y,w,h){const s=Math.min(w/region[2],h/region[3]);g.drawImage(atlas,...region,x-region[2]*s/2,y-region[3]*s/2,region[2]*s,region[3]*s);}
const old=[900,550,298,281],tree=[47,482,361,360],ore=[481,525,321,305];
function cellsFor(s){const cells=new Set();for(const o of s.obstacles)for(let dx=0;dx<o.width;dx++)for(let dy=0;dy<o.height;dy++){
let u=dx,v=dy,w=o.width,h=o.height;for(let r=0;r<(o.rotation||0);r++){[u,v,w,h]=[v,w-1-u,h,w];}
const arm=Math.max(1,Math.min(o.thickness||1,w,h)),mid=Math.floor((w-arm)/2);
let fill=Math.min(dx+dy,o.width-1-dx+dy,dx+o.height-1-dy,o.width-1-dx+o.height-1-dy)>=o.cornerCut;
if(o.shape===1)fill=u<arm||v<arm;if(o.shape===2)fill=v>=h-arm||(u>=mid&&u<mid+arm);
if(o.shape===3)fill=(u>=mid&&u<mid+arm)||(v>=Math.floor((h-arm)/2)&&v<Math.floor((h-arm)/2)+arm);
if(o.shape===4)fill=Math.abs((2*u-w+1)*h-(2*v-h+1)*w)<=arm*Math.max(w,h);
if(o.shape===5)fill=Math.abs(2*u-w+1)*h+Math.abs(2*v-h+1)*w<=w*h;
if(fill)cells.add(key(o.x+dx,o.y+dy));}return cells;}
function clusters(cells){const seen=new Set(),out=[];for(const seed of [...cells].map(k=>k.split(',').map(Number)).sort((a,b)=>a[1]-b[1]||a[0]-b[0])){
if(seen.has(key(...seed)))continue;const queue=[seed],group=[];seen.add(key(...seed));for(let i=0;i<queue.length;i++){const [x,y]=queue[i];group.push([x,y]);for(const [dx,dy]of [[1,0],[-1,0],[0,1],[0,-1]]){const k=key(x+dx,y+dy);if(cells.has(k)&&!seen.has(k)){seen.add(k);queue.push([x+dx,y+dy]);}}}out.push(group);}return out;}
let alpha;
function sampleAlpha(u,v){const x=Math.max(0,Math.min(rock.width-1,u*rock.width-.5)),y=Math.max(0,Math.min(rock.height-1,(1-v)*rock.height-.5));
const x0=Math.floor(x),y0=Math.floor(y),x1=Math.min(x0+1,rock.width-1),y1=Math.min(y0+1,rock.height-1),tx=x-x0,ty=y-y0;
const a=(xx,yy)=>alpha[(yy*rock.width+xx)*4+3]/255;return (a(x0,y0)*(1-tx)+a(x1,y0)*tx)*(1-ty)+(a(x0,y1)*(1-tx)+a(x1,y1)*tx)*ty;}
function covers(b,x,y){return sampleAlpha((x-b.x+.5)/b.w,(y-b.y+.5)/b.h)>=.85;}
function placements(group){const set=new Set(group.map(p=>key(...p))),ordered=group.slice().sort((a,b)=>a[1]-b[1]||a[0]-b[0]),candidates=[];
for(const[x,y]of ordered){let width=Infinity;for(let h=1;set.has(key(x,y+h-1));h++){let rw=0;while(rw<width&&set.has(key(x+rw,y+h-1)))rw++;width=Math.min(width,rw);const w=Math.min(width,h*2);if(w>=2&&h>=2&&h<=w*2)candidates.push({x,y,w,h});}}
candidates.sort((a,b)=>b.w*b.h-a.w*a.h||a.y-b.y||a.x-b.x||b.w-a.w);const covered=new Set(),chosen=[];
for(const b of candidates){const visible=[];for(let y=b.y;y<b.y+b.h;y++)for(let x=b.x;x<b.x+b.w;x++)if(!covered.has(key(x,y))&&covers(b,x,y))visible.push(key(x,y));
if(visible.length<Math.max(2,Math.ceil(b.w*b.h*.3)))continue;chosen.push(b);visible.forEach(k=>covered.add(k));}
return [...ordered.filter(p=>!covered.has(key(...p))).map(([x,y])=>({x,y,w:1,h:1})),...chosen.reverse()];}
function panel(stage,box,view,title){const [l,t,w,h]=box,[x0,y0,cols,rows]=view,s=Math.min(w/cols,h/rows),ox=l+(w-cols*s)/2,oy=t+(h-rows*s)/2;
g.fillStyle='#23382a';g.fillRect(l-1,t-1,w+2,h+2);g.save();g.beginPath();g.rect(ox,oy,cols*s,rows*s);g.clip();g.fillStyle='rgb(56,87,66)';g.fillRect(ox,oy,cols*s,rows*s);
for(let i=0;i<400;i++){const x=ox+((i*197)%997)/997*cols*s,y=oy+((i*317)%991)/991*rows*s;g.fillStyle=i%3?'#33513d':'#556345';g.fillRect(x,y,2,4);}
const pos=(x,y)=>[ox+(x-x0+.5)*s,oy+(rows-y+y0-.5)*s],cells=cellsFor(stage);
for(const group of clusters(cells)){if(group.length<4){for(const[x,y]of group){const[p,q]=pos(x,y);art(old,p,q,s*1.02,s*.94);}continue;}
for(const b of placements(group)){const[p,q]=pos(b.x,b.y+b.h-1);g.drawImage(rock,p-s/2,q-s/2,b.w*s,b.h*s);}}
for(const r of stage.resources){const[p,q]=pos(r.x,r.y+.1);art(r.kind===1?tree:ore,p,q,s*.96,s*1.04);}
g.restore();label(title,l,t-18,24);label('저장된 지형·자원 좌표의 일부 확대',l,t+h+32,18,'#a8bba6');}
Promise.all([atlas.decode(),rock.decode()]).then(()=>{const a=document.createElement('canvas');a.width=rock.width;a.height=rock.height;const ac=a.getContext('2d');ac.drawImage(rock,0,0);alpha=ac.getImageData(0,0,a.width,a.height).data;
g.fillStyle='#17251f';g.fillRect(0,0,1600,1320);label('기존 그림체를 따른 큰 바위',40,61,38);label('프로젝트에 적용한 PNG · 아래 배치는 소재와 좌표를 이용한 미리보기이며 Unity 실행 화면이 아닙니다.',42,103,21,'#b6c6b0');
g.fillStyle='#385742';g.fillRect(40,135,1520,405);label('기존 게임 소재',70,174,23);art(old,173,342,155,155);art(tree,355,327,175,220);art(ore,540,346,155,155);
label('새 큰 바위',731,174,23);g.drawImage(rock,775,185,410,340);art(tree,1275,385,120,160);art(ore,1420,411,100,110);
panel(stages[0],[40,625,735,570],[12,1,23,15],'02단계 · 가로 바위와 목재·광석');
panel(stages[1],[825,625,735,570],[14,5,19,18],'03단계 · 사선 바위와 목재·광석');
label('큰 바위는 여러 칸을 덮으며, 바위 배치·자원 위치·통로 판정은 기존 데이터를 유지합니다.',42,1285,21,'#b6c6b0');window.artReady=true;});
</script>`;
fs.writeFileSync(path.join(__dirname,'large-boulder-preview.html'),html);
(async()=>{const browser=await chromium.launch({headless:true});try{const page=await browser.newPage({viewport:{width:1600,height:1320},deviceScaleFactor:1});await page.goto('file:///'+path.join(__dirname,'large-boulder-preview.html').replace(/\\/g,'/'));await page.waitForFunction(()=>window.artReady===true);await page.locator('canvas').screenshot({path:path.join(__dirname,'large-boulder-preview.png')});console.log('Saved static art preview: Docs/ArtPreview/large-boulder-preview.png');}finally{await browser.close();}})();
