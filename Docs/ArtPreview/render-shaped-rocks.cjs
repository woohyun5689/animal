// Render a static art sheet. This never starts Unity, a game, or a test runner.
const fs=require('fs'), path=require('path'), {chromium}=require('playwright');
const root=path.resolve(__dirname,'../..');
const image=name=>'data:image/png;base64,'+fs.readFileSync(path.join(root,'Assets/RailwayAnimals/Resources/Art',name)).toString('base64');
const stages=JSON.parse(fs.readFileSync(path.join(root,'Assets/RailwayAnimals/Resources/CampaignStages.json'),'utf8')).stages;
const previous=fs.readFileSync(path.join(__dirname,'render-large-boulder.cjs'),'utf8');
// Same coordinate-only helpers as the earlier sheet, with a different renderer.
const coordinates=previous.slice(previous.indexOf('function cellsFor(s)'),previous.indexOf('let alpha;'));
const geometry=fs.readFileSync(path.join(__dirname,'rock-mass-geometry.js'),'utf8');
const html=`<!doctype html><meta charset="utf-8"><title>장애물 외곽을 따르는 큰 바위</title>
<style>body{margin:0;background:#17251f}canvas{display:block}</style><canvas id="sheet" width="1600" height="1420"></canvas><script>
const stages=${JSON.stringify([stages[1],stages[2]])};
const atlas=new Image(),rock=new Image();atlas.src=${JSON.stringify(image('WoodlandSprites-v1.png'))};rock.src=${JSON.stringify(image('LargeBoulder-v2.png'))};
const g=document.querySelector('#sheet').getContext('2d'),key=(x,y)=>x+','+y;
function label(text,x,y,size=22,color='#e5eadc'){g.fillStyle=color;g.font=size+'px "Malgun Gothic",sans-serif';g.fillText(text,x,y);}
function art(region,x,y,w,h){const s=Math.min(w/region[2],h/region[3]);g.drawImage(atlas,...region,x-region[2]*s/2,y-region[3]*s/2,region[2]*s,region[3]*s);}
const tree=[47,482,361,360],ore=[481,525,321,305];
${coordinates}
${geometry}
const paint=document.createElement('canvas');const gl=paint.getContext('webgl',{alpha:true,premultipliedAlpha:false,antialias:true,preserveDrawingBuffer:true});
function shader(type,source){const s=gl.createShader(type);gl.shaderSource(s,source);gl.compileShader(s);return s;}
const program=gl.createProgram();
gl.attachShader(program,shader(gl.VERTEX_SHADER,'attribute vec2 p;attribute vec2 uv;attribute vec3 tint;uniform vec4 view;varying vec2 vuv;varying vec3 color;void main(){gl_Position=vec4((p-view.xy)/view.zw*2.0-1.0,0.0,1.0);vuv=uv;color=tint;}'));
gl.attachShader(program,shader(gl.FRAGMENT_SHADER,'precision mediump float;uniform sampler2D image;varying vec2 vuv;varying vec3 color;void main(){gl_FragColor=vec4(texture2D(image,vuv).rgb*color,1.0);}'));
gl.linkProgram(program);gl.useProgram(program);
const viewLocation=gl.getUniformLocation(program,'view');
function buffer(name,data,size){const b=gl.createBuffer();gl.bindBuffer(gl.ARRAY_BUFFER,b);gl.bufferData(gl.ARRAY_BUFFER,new Float32Array(data),gl.STATIC_DRAW);const a=gl.getAttribLocation(program,name);gl.enableVertexAttribArray(a);gl.vertexAttribPointer(a,size,gl.FLOAT,false,0,0);return b;}
function massLayer(groups,view,width,height){paint.width=Math.round(width);paint.height=Math.round(height);gl.viewport(0,0,paint.width,paint.height);gl.clearColor(0,0,0,0);gl.clear(gl.COLOR_BUFFER_BIT);gl.uniform4fv(viewLocation,view);
for(const group of groups){const m=rockMassGeometry(group),buffers=[buffer('p',m.vertices,2),buffer('uv',m.uv,2),buffer('tint',m.colors,3)];gl.drawArrays(gl.TRIANGLES,0,m.vertices.length/2);buffers.forEach(b=>gl.deleteBuffer(b));}return paint;}
function panel(stage,box,view,title){const[l,t,w,h]=box,[x0,y0,cols,rows]=view,s=Math.min(w/cols,h/rows),ox=l+(w-cols*s)/2,oy=t+(h-rows*s)/2;
g.fillStyle='#23382a';g.fillRect(l,t,w,h);g.save();g.beginPath();g.rect(ox,oy,cols*s,rows*s);g.clip();g.fillStyle='#385742';g.fillRect(ox,oy,cols*s,rows*s);
for(let i=0;i<300;i++){g.fillStyle=i%3?'#33513d':'#556345';g.fillRect(ox+((i*197)%997)/997*cols*s,oy+((i*317)%991)/991*rows*s,2,4);}
g.drawImage(massLayer(clusters(cellsFor(stage)),[x0-.5,y0-.5,cols,rows],cols*s,rows*s),ox,oy,cols*s,rows*s);
for(const r of stage.resources){const px=ox+(r.x-x0+.5)*s,py=oy+(rows-r.y+y0-.6)*s;art(r.kind===1?tree:ore,px,py,s*.96,s*1.04);}g.restore();label(title,l,t-19,25);label('실제 고정 좌표 · 목재·광석 포함',l,t+h+30,18,'#b6c6b0');}
Promise.all([atlas.decode(),rock.decode()]).then(()=>{const texture=gl.createTexture();gl.bindTexture(gl.TEXTURE_2D,texture);gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL,true);gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,rock);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.LINEAR);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
g.fillStyle='#17251f';g.fillRect(0,0,1600,1420);label('장애물 모양 그대로, 하나의 큰 바위',40,60,38);label('작은 돌로 메우기 제거 · 바위 외곽을 따라 이어지는 표면과 명암',42,104,24,'#b6c6b0');
const forms=[{title:'긴 바위',obstacles:[{x:1,y:2,width:10,height:4,cornerCut:1,shape:0}]},{title:'사선 바위',obstacles:[{x:1,y:0,width:9,height:8,cornerCut:0,shape:4,thickness:3}]},{title:'꺾인 바위',obstacles:[{x:1,y:0,width:9,height:8,cornerCut:0,shape:1,thickness:3}]}];
for(let i=0;i<3;i++){const x=40+i*515;g.fillStyle='#385742';g.fillRect(x,145,490,360);label(forms[i].title,x+20,180,23);g.drawImage(massLayer(clusters(cellsFor(forms[i])),[-.5,-1,12,10],460,300),x+15,190,460,300);}
panel(stages[0],[40,595,735,690],[12,1,23,15],'02단계 · 가로 바위');panel(stages[1],[825,595,735,690],[14,5,19,18],'03단계 · 사선 바위');
label('실제 소재·좌표·표면 생성 규칙으로 그린 정적 미리보기입니다. Unity 실행 화면은 아닙니다.',42,1370,21,'#b6c6b0');window.artReady=true;});
</script>`;
fs.writeFileSync(path.join(__dirname,'shaped-rock-preview.html'),html);
(async()=>{const browser=await chromium.launch({headless:true});try{const page=await browser.newPage({viewport:{width:1600,height:1420},deviceScaleFactor:1});page.on('pageerror',e=>console.error(e.message));await page.goto('file:///'+path.join(__dirname,'shaped-rock-preview.html').replace(/\\/g,'/'));await page.waitForFunction(()=>window.artReady===true);await page.locator('#sheet').screenshot({path:path.join(__dirname,'shaped-rock-preview.png')});console.log('Saved Docs/ArtPreview/shaped-rock-preview.png');}finally{await browser.close();}})();
