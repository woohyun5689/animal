// Presentation geometry recipe mirrored by RockMassView.cs; no simulation.
function rockMassGeometry(group) {
    const has = new Set(group.map(([x,y]) => x+','+y));
    const contains = (x,y) => has.has(x+','+y);
    const minX = Math.min(...group.map(p=>p[0]))-.5, maxX = Math.max(...group.map(p=>p[0]))+.5;
    const minY = Math.min(...group.map(p=>p[1]))-.5, maxY = Math.max(...group.map(p=>p[1]))+.5;
    const raw=[], edges=[], corners=[], vertices=[], uv=[], colors=[];
    // Trace the whole connected outline, then round the outline rather than tiles.
    for (const [x,y] of group) {
        const l=x-.5,r=x+.5,b=y-.5,t=y+.5;
        const s=!contains(x,y-1),e=!contains(x+1,y),n=!contains(x,y+1),w=!contains(x-1,y);
        if(s)raw.push([[l,b],[r,b]]);if(e)raw.push([[r,b],[r,t]]);
        if(n)raw.push([[r,t],[l,t]]);if(w)raw.push([[l,t],[l,b]]);
    }
    const cross=(a,b)=>a[0]*b[1]-a[1]*b[0],sub=(a,b)=>[a[0]-b[0],a[1]-b[1]],pk=p=>p[0]+','+p[1];
    const starts=new Map();raw.forEach((e,i)=>{const k=pk(e[0]);if(!starts.has(k))starts.set(k,[]);starts.get(k).push(i);});
    const visited=new Set();
    for(let first=0;first<raw.length;first++){
        if(visited.has(first))continue;let i=first;const loop=[];
        while(!visited.has(i)){visited.add(i);const[a,b]=raw[i];loop.push(a);const next=(starts.get(pk(b))||[]).filter(j=>!visited.has(j));if(!next.length)break;
            const dir=sub(b,a);next.sort((j,k)=>cross(dir,sub(raw[k][1],b))-cross(dir,sub(raw[j][1],b)));i=next[0];}
        const simple=loop.filter((p,j)=>Math.abs(cross(sub(p,loop[(j+loop.length-1)%loop.length]),sub(loop[(j+1)%loop.length],p)))>.001);
        const convex=simple.map((p,j)=>cross(sub(p,simple[(j+simple.length-1)%simple.length]),sub(simple[(j+1)%simple.length],p))>0);
        const rounded=[];
        simple.forEach((v,j)=>{if(!convex[j]){rounded.push(v);return;}
            const prev=sub(simple[(j+simple.length-1)%simple.length],v),next=sub(simple[(j+1)%simple.length],v),lp=Math.hypot(...prev),ln=Math.hypot(...next);
            const a=prev.map(n=>n/lp),b=next.map(n=>n/ln),dp=Math.min(1.6,lp*(convex[(j+simple.length-1)%simple.length]?.45:.88)),dn=Math.min(1.6,ln*(convex[(j+1)%simple.length]?.45:.88));
            const before=[v[0]+a[0]*dp,v[1]+a[1]*dp],after=[v[0]+b[0]*dn,v[1]+b[1]*dn],points=[];
            const steps=lp<=1.01&&ln<=1.01?1:4;
            for(let k=0;k<=steps;k++){const t=k/steps;points.push(steps===1?(k?after:before):[before[0]*(1-t)*(1-t)+v[0]*2*t*(1-t)+after[0]*t*t,before[1]*(1-t)*(1-t)+v[1]*2*t*(1-t)+after[1]*t*t]);}
            rounded.push(...points);corners.push({v,a,b,dp,dn,points});});
        rounded.forEach((a,j)=>{const b=rounded[(j+1)%rounded.length];if(Math.hypot(...sub(b,a))>.0001)edges.push([a,b]);});
    }
    const shoulder=Math.max(.65,Math.min(2.4,Math.sqrt(group.length)*.16));
    function tint(p) {
        let best=Infinity,gx=0,gy=0;
        for(const [a,b] of edges){const dx=b[0]-a[0],dy=b[1]-a[1],len=dx*dx+dy*dy;
            const t=Math.max(0,Math.min(1,((p[0]-a[0])*dx+(p[1]-a[1])*dy)/len));
            const qx=p[0]-a[0]-t*dx,qy=p[1]-a[1]-t*dy,d=qx*qx+qy*qy;
            if(d<best){best=d;const distance=Math.sqrt(d);gx=distance>.00001?qx/distance:-dy/Math.sqrt(len);gy=distance>.00001?qy/distance:dx/Math.sqrt(len);}}
        const slope=2.2*Math.exp(-Math.sqrt(best)/shoulder),nz=1/Math.sqrt(slope*slope+1);
        const light=(-slope*gx*(-.42)-slope*gy*.58+.70)*nz;
        const shade=.42+.74*Math.max(0,light);
        return [shade,shade*.99,shade*.95];
    }
    function vertex(p,color){vertices.push(p[0],p[1]);
        // Opaque painted planes from inside the existing illustrated boulder.
        uv.push(.27+.46*(p[0]-minX)/(maxX-minX),.28+.38*(p[1]-minY)/(maxY-minY));
        colors.push(...color);}
    function triangle(a,b,c,color){for(const p of[a,b,c])vertex(p,color||tint(p));}
    function clip(input,a,b){const out=[];const side=p=>(b[0]-a[0])*(p[1]-a[1])-(b[1]-a[1])*(p[0]-a[0]);
        for(let i=0;i<input.length;i++){const p=input[i],q=input[(i+1)%input.length],dp=side(p),dq=side(q),ip=dp>=-.00001,iq=dq>=-.00001;
            if(ip)out.push(p);if(ip!==iq){const t=dp/(dp-dq);out.push([p[0]+(q[0]-p[0])*t,p[1]+(q[1]-p[1])*t]);}}return out;}
    for(const [x,y] of group){const local=corners.filter(c=>{const px=x-c.v[0],py=y-c.v[1],s=px*c.a[0]+py*c.a[1],t=px*c.b[0]+py*c.b[1];return s>=0&&t>=0&&s<c.dp+.5&&t<c.dn+.5;});
    for(let sy=0;sy<3;sy++)for(let sx=0;sx<3;sx++){
        const l=x-.5+sx/3,b=y-.5+sy/3;
        let q=[[l,b],[l+1/3,b],[l+1/3,b+1/3],[l,b+1/3]];
        for(const c of local)for(let i=0;i<c.points.length-1&&q.length;i++)q=clip(q,c.points[i],c.points[i+1]);
        for(let i=1;i<q.length-1;i++)triangle(q[0],q[i],q[i+1]);
    }}
    // Thin silhouette follows only the external contour, never tile boundaries.
    for(const[a,b]of edges){const dx=b[0]-a[0],dy=b[1]-a[1],len=Math.hypot(dx,dy),nx=-dy/len*.035,ny=dx/len*.035;
        const ai=[a[0]+nx,a[1]+ny],bi=[b[0]+nx,b[1]+ny];
        triangle(a,b,bi,[.30,.31,.28]);triangle(a,bi,ai,[.30,.31,.28]);}
    return {vertices,uv,colors};
}
