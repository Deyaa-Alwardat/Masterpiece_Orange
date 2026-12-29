/* Native WebGL first-person illustrative workspace. Unit positions come from the same
   floor renderer as the map; no images, invented physical building claims or network calls. */
(() => {
  "use strict";
  const NX = window.NX;
  const t = (en, ar) => document.documentElement.lang === "ar" ? ar : en;
  const clamp = (n, a, b) => Math.max(a,Math.min(b,n));
  const rgb = hex => [1,3,5].map(i=>parseInt(hex.slice(i,i+2),16)/255);
  const tint = (v,k) => v.map(x=>clamp(x*k,0,1));
  // Interior materials stay architectural even in dark UI; branding lives in the interface and accents.
  const palette = () => ({
    floor:rgb("#c5a581"), wall:rgb("#e7e2d9"), ceiling:rgb("#f6f0e8"), line:rgb("#907452"),
    frame:rgb("#343b48"), glass:rgb("#a2d8ed"), desk:rgb("#dcb68a"), trim:rgb("#7e8790"),
    chair:rgb("#425956"), panel:rgb("#e8e4dc"), screen:rgb("#26323d"), cyan:rgb("#29d6f0"), violet:rgb("#7c5cff"),
    blue:rgb("#3e8bff"), green:rgb("#34d6a0"), gray:rgb("#8b93a7"), red:rgb("#ff5e9c"), leaf:rgb("#428469"),
    white:rgb("#fff9e9"), sky:rgb("#e6f4fa"), exterior:rgb("#9aafbd"), rug:rgb("#a19d94"), shadow:rgb("#90765c")
  });
  function mount(host, opt) {
    const {width:W,depth:D,units} = opt.scene;
    const canvas=document.createElement("canvas");canvas.className="bw-canvas";canvas.tabIndex=0;
    canvas.setAttribute("aria-label",t("Illustrative walkthrough. W A S D or arrows move and turn. Use Tab for unit buttons.","جولة توضيحية. استخدم مفاتيح الحركة والأسهم للتنقل والدوران، وTab لأزرار الوحدات."));
    host.append(canvas);host.classList.add("bw-walk");
    const gl=canvas.getContext("webgl",{alpha:false,antialias:true,preserveDrawingBuffer:true});
    if(!gl)throw Error("WebGL unavailable");
    const shader=(type,source)=>{const s=gl.createShader(type);gl.shaderSource(s,source);gl.compileShader(s);if(!gl.getShaderParameter(s,gl.COMPILE_STATUS))throw Error(gl.getShaderInfoLog(s));return s};
    const program=gl.createProgram();
    gl.attachShader(program,shader(gl.VERTEX_SHADER,`
      attribute vec3 aPos;attribute vec3 aColor;uniform vec3 eye;uniform vec2 angles;uniform float aspect;varying vec3 color;varying vec3 world;varying float dist;
      void main(){ vec3 p=aPos-eye;float c=cos(angles.x),s=sin(angles.x);float fw=p.x*s+p.z*c;float xx=p.x*c-p.z*s;
        float zz=fw*cos(angles.y)+p.y*sin(angles.y);float yy=p.y*cos(angles.y)-fw*sin(angles.y);
        float n=.065,f=180.0,k=1.28;gl_Position=vec4(xx*k/aspect,yy*k,((f+n)/(f-n))*zz-(2.0*f*n/(f-n)),zz);color=aColor;world=aPos;dist=zz;
      }`));
    gl.attachShader(program,shader(gl.FRAGMENT_SHADER,`
      precision highp float;varying vec3 color;varying vec3 world;varying float dist;uniform vec3 fog;uniform float opacity;uniform vec2 room;
      void main(){float edge=max(abs(world.x)/room.x,abs(world.z)/room.y);
        float daylight=.88+.16*smoothstep(.18,1.04,edge);
        float bounce=.97+.03*sin(world.x*.4+world.z*.3);
        // Project light through the actual positive-X window bays.
        float reach=max(room.x-world.x,0.0);
        float height=world.y+reach*.48;
        float bay=2.0*room.y/ceil(2.0*room.y/3.1);
        float pane=abs(fract((world.z+room.y+reach*.56)/bay)-.5);
        float sun=smoothstep(.86,1.1,height)*(1.0-smoothstep(2.45,2.76,height))
          *(1.0-smoothstep(.425,.5,pane))*smoothstep(.0,.035,pane);
        float grain=sin(124.0*world.z+sin(world.x*4.0+world.z*17.0)*1.3);
        float wood=step(.13,color.r-color.b)*step(.45,color.r);
        vec3 lit=color*(daylight*bounce+.026*wood*grain);
        lit*=.90+.10*smoothstep(0.0,.34,world.y);
        lit+=vec3(1.0,.86,.63)*sun*(.07+.26*color);
        lit+=vec3(.09,.08,.06)*exp(-reach*.52);
        gl_FragColor=vec4(mix(lit,fog,clamp((dist-12.0)/70.0,0.0,.45)),opacity);}`));
    gl.linkProgram(program);if(!gl.getProgramParameter(program,gl.LINK_STATUS))throw Error(gl.getProgramInfoLog(program));
    const buffer=gl.createBuffer(),glassBuffer=gl.createBuffer();
    const aPos=gl.getAttribLocation(program,"aPos"),aColor=gl.getAttribLocation(program,"aColor");
    const eyeLoc=gl.getUniformLocation(program,"eye"),anglesLoc=gl.getUniformLocation(program,"angles"),aspectLoc=gl.getUniformLocation(program,"aspect"),fogLoc=gl.getUniformLocation(program,"fog"),opacityLoc=gl.getUniformLocation(program,"opacity"),roomLoc=gl.getUniformLocation(program,"room");
    gl.enable(gl.DEPTH_TEST);
    const labelLayer=document.createElement("div");labelLayer.className="bw-labels";
    const tools=document.createElement("div");tools.className="bw-controls";tools.setAttribute("role","group");tools.setAttribute("aria-label",t("Walkthrough navigation","التنقل في الجولة"));
    const hint=document.createElement("div");hint.className="bw-hud";hint.textContent=t("01 / WALK INSIDE • ILLUSTRATIVE","01 / جولة داخلية توضيحية");
    const compass=document.createElement("span");compass.className="bw-compass";
    const cross=document.createElement("div");cross.className="bw-cross";cross.setAttribute("aria-hidden","true");
    const legend=document.createElement("div");legend.className="bw-legend";
    for(const [state,label,ar] of [["available","Available","متوفرة"],["selected","Selected","محددة"],["unavailable","Unavailable","غير متوفرة"]]){
      const item=document.createElement("span");item.dataset.state=state;item.textContent=t(label,ar);legend.append(item);
    }
    host.append(labelLayer,tools,hint,compass,cross,legend);
    let positions=new Map(units.map(e=>[e.unit.id,e.unit])),selected=opt.picked||[],verified=opt.verified!==false,inspected=opt.inspected||null;
    let verts=[],glassVerts=[],colliders=[],count=0,glassCount=0,labels=new Map(),raf=0,destroyed=false,P=palette();
    let eye={x:0,z:0},yaw=0,pitch=-.035;
    const faceIndices=[[0,1,2,3],[4,7,6,5],[0,4,5,1],[3,2,6,7],[0,3,7,4],[1,5,6,2]];
    const shade=[1,.87,.91,.99,.89,.95];
    function quad(a,b,c,d,color){for(const v of [a,b,c,a,c,d])verts.push(...v,...color)}
    function box(x,y,z,w,h,d,color,collision=false,unitId=null){
      const X=x-w/2,Y=y+h,Z=z-d/2,X2=x+w/2,Z2=z+d/2;
      const p=[[X,y,Z],[X2,y,Z],[X2,Y,Z],[X,Y,Z],[X,y,Z2],[X2,y,Z2],[X2,Y,Z2],[X,Y,Z2]];
      faceIndices.forEach((f,i)=>quad(...f.map(j=>p[j]),tint(color,shade[i])));
      if(collision)colliders.push({x0:X,x1:X2,z0:Z,z1:Z2,y0:y,y1:Y,unitId});
    }
    function ellipse(x,y,z,w,d,color){
      const n=16;for(let i=0;i<n;i++){const a=i*2*Math.PI/n,b=(i+1)*2*Math.PI/n;
        for(const v of [[x,y,z],[x+Math.cos(a)*w/2,y,z+Math.sin(a)*d/2],[x+Math.cos(b)*w/2,y,z+Math.sin(b)*d/2]])verts.push(...v,...color);
      }
    }
    function chair(x,z,sign,id){
      ellipse(x,.029,z,.78,.73,tint(P.rug,.78));
      box(x,0,z,.07,.44,.07,P.frame);box(x,.045,z,.58,.045,.065,P.frame);box(x,.045,z,.065,.045,.58,P.frame);
      for(const [dx,dz] of [[.27,0],[-.27,0],[0,.27],[0,-.27]])box(x+dx,.009,z+dz,.08,.07,.08,P.frame);
      box(x,.43,z,.54,.09,.50,P.chair,true,id);box(x,.51,z+sign*.24,.54,.44,.06,P.chair,true,id);
      for(const side of [-1,1]){box(x+side*.25,.50,z,.035,.17,.035,P.frame);box(x+side*.25,.66,z,.075,.045,.26,P.chair);}
    }
    function glass(x,y,z,w,h,d){
      const opaque=verts;verts=glassVerts;box(x,y,z,w,h,d,P.glass);glassVerts=verts;verts=opaque;
    }
    // Seeded variation means identical inventory always gets the same illustrative materials.
    const hash=(x,z)=>{const n=Math.sin(x*12.9898+z*78.233)*43758.5453;return n-Math.floor(n)};
    const current=e=>positions.get(e.unit.id)||e.unit;
    const status=u=>!verified||u.busy||u.blocked?(u.blocked&&verified?P.red:P.gray):selected.includes(u.id)?P.violet:P.green;
    const plant=(x,z)=>{box(x,0,z,.38,.38,.38,P.trim,true);box(x,.37,z,.055,.65,.055,P.leaf);
      for(let i=0;i<4;i++){const xx=x+Math.cos(i*1.57)*.14,zz=z+Math.sin(i*1.57)*.14;for(let j=0;j<5;j++){
        const a=i*1.57+j*.31,h=.65+j*.11,dx=Math.cos(a),dz=Math.sin(a);
        quad([x,h,z],[xx-dz*.11,h+.18,zz+dx*.11],[x+dx*.44,h+.33,z+dz*.44],[xx+dz*.11,h+.18,zz-dx*.11],tint(P.leaf,.66+j*.14));
      }}};
    function build(){
      P=palette();verts=[];glassVerts=[];colliders=[];
      // Original floor dimensions/positions only. Architecture and materials are illustrative.
      box(0,-.12,0,W,.12,D,P.floor);box(0,3.25,0,W,.08,D,P.ceiling);
      const hw=W/2,hd=D/2, thick=.14;
      // Real apertures, solid lower wall and lintel, mullions and lightly tinted transparent panes.
      function outsideWall(length,side,alongX){
        const fixed=side*(alongX?hd:hw),n=Math.max(1,Math.ceil(length/3.1)),bay=length/n;
        const piece=(along,y,w,h,d,color)=>alongX?box(along,y,fixed,w,h,d,color):box(fixed,y,along,d,h,w,color);
        piece(0,0,length,.86,thick,P.wall);piece(0,2.72,length,.53,thick,P.wall);
        for(let i=0;i<n;i++){
          const c=-length/2+(i+.5)*bay;
          const frame=(along,y,w,h,d,color)=>alongX?box(along,y,fixed-side*.06,w,h,d,color):box(fixed-side*.06,y,along,d,h,w,color);
          frame(c-bay/2,.86,.18,1.86,.18,P.frame);
          frame(c,.85,bay,.085,.22,P.frame);frame(c,2.65,bay,.075,.18,P.frame);
          frame(c,1.78,bay,.055,.12,P.frame);frame(c,.93,.045,1.72,.12,P.frame);
          if(alongX)glass(c,.94,fixed,bay-.20,1.70,.015);else glass(fixed,.94,c,.015,1.70,bay-.20);
          // Staggered silhouettes outside the illustrative windows, no claimed real-world view.
          const buildingH=.5+hash(c,side)*1.9, far=fixed+side*3.2;
          if(alongX)box(c,-.3,far,bay*.64,buildingH,1.2,tint(P.exterior,.82+hash(c,side+1)*.25));
          else box(far,-.3,c,1.2,buildingH,bay*.64,tint(P.exterior,.82+hash(c,side+1)*.25));
        }
        piece(length/2,.86,.18,1.86,thick,P.frame);
      }
      for(const side of [-1,1]){outsideWall(W,side,true);outsideWall(D,side,false);box(side*(hw-.10),.03,0,.06,.085,D,P.frame);box(0,.03,side*(hd-.10),W,.085,.06,P.frame);}
      // Staggered wood boards and subtle wood grain, capped for large layouts.
      const plank=Math.max(.25,D/85),run=Math.max(1.65,W/34);
      for(let row=0,z=-hd;z<hd;row++,z+=plank){
        let x=-hw;
        for(let col=0;x<hw;col++){
          const len=Math.min(hw-x,col===0?run*(row%2?.5:1):run);
          const dep=Math.min(plank,hd-z);
          box(x+len/2,.001,z+dep/2,Math.max(.01,len-.008),.003,Math.max(.01,dep-.007),tint(P.floor,.88+hash(row,col)*.23));
          if(len>.5&&dep>.12)box(x+len/2,.005,z+dep*.27,len*.75,.002,.009,tint(P.floor,.82+hash(col,row)*.11));
          x+=len;
        }
      }
      // Slim ceiling fixtures, structural beams and natural daylight instead of neon strips.
      for(let z=-hd+1.5;z<hd-1;z+=3.8)for(let x=-hw+1.6;x<hw-1;x+=4.2){
        box(x,3.19,z,.18,.06,2.16,P.trim);
        box(x,3.16,z,.15,.035,2.11,P.white);
        for(let j=-2;j<=2;j++)box(x+.30+j*.09,3.17,z,.045,.08,2.16,P.desk);
      }
      for(const e of units){
        const u=current(e),{x,z}=e, id=u.id, accent=status(u);
        if(e.kind==="desk"){
          box(x,.009,z+.18,1.88,.017,1.74,tint(P.rug,.92+hash(x,z)*.13));ellipse(x,.028,z,1.62,.85,tint(P.rug,.80));
          for(const dx of [-.68,.68])for(const dz of [-.28,.28])box(x+dx,0,z+dz,.07,.75,.07,P.frame);
          box(x,.75,z,1.6,.08,.84,P.desk,true,id);
          box(x,.832,z+.36,1.6,.025,.035,P.frame);box(x+.60,.835,z+.30,.21,.014,.095,accent);
          box(x,.84,z-.2,.065,.16,.07,P.frame);box(x,1.03,z-.22,.68,.38,.05,P.screen,false,id);
          box(x,1.07,z-.248,.6,.29,.012,tint(P.screen,1.3));box(x,.84,z+.13,.46,.018,.15,P.trim);
          box(x-.55,.84,z-.18,.18,.025,.25,P.white);box(x-.55,.865,z-.17,.15,.008,.015,P.blue);
          box(x+.43,.84,z+.13,.11,.025,.15,P.frame);box(x+.61,.84,z-.22,.075,.13,.075,P.white);
          chair(x,z+.72,1,id);
          if(u.zone==="quiet"){box(x,0,z-.52,1.74,1.18,.07,P.panel,true,id);box(x,.9,z-.52,1.77,.06,.09,P.violet)}
        }else{
          const team=u.type==="team",rw=team?4.9:3.7,rd=team?4.3:3.7,door=Math.min(1.35,rw*.42),side=(rw-door)/2;
          // Glass-look side and back walls (opaque low panels + tall open upper frame), front door stays open.
          box(x-rw/2,0,z,.11,1.08,rd,P.panel,true,id);box(x+rw/2,0,z,.11,1.08,rd,P.panel,true,id);
          box(x,0,z+rd/2,rw,1.08,.11,P.panel,true,id);
          box(x-rw/2,2.35,z,.12,.13,rd,P.frame);box(x+rw/2,2.35,z,.12,.13,rd,P.frame);
          box(x,2.35,z+rd/2,rw,.13,.12,P.frame);
          glass(x-rw/2,1.08,z,.02,1.27,rd);glass(x+rw/2,1.08,z,.02,1.27,rd);glass(x,1.08,z+rd/2,rw,1.27,.02);
          for(const sx of [-1,1])for(const sz of [-1,1])box(x+sx*rw/2,0,z+sz*rd/2,.14,2.45,.14,P.trim,true,id);
          for(const sx of [-1,1])box(x+sx*(door/2+side/2),0,z-rd/2,side,1.08,.11,P.panel,true,id);
          for(const sx of [-1,1])glass(x+sx*(door/2+side/2),1.08,z-rd/2,side,1.22,.02);
          box(x,2.30,z-rd/2,rw,.16,.14,P.frame);box(x,2.20,z-rd/2-.07,door,.075,.06,accent);
          box(x,.012,z-rd/2+.1,door,.02,.25,accent);box(x,.76,z,team?2.35:1.65,.09,team?.95:.76,P.desk,true,id);
          for(const dx of [-.63,.63])for(const dz of [-.27,.27])box(x+dx,0,z+dz,.07,.76,.07,P.frame);
          let seats=Math.min(team?8:2,Math.max(1,u.capacity||1));
          for(let i=0;i<seats;i++){const n=Math.ceil(seats/2),dx=(i%n-(n-1)/2)*.54,sgn=i<n?-1:1,dz=sgn*.86;
            chair(x+dx,z+dz,sgn,id);}
          box(x,1.35,z+rd/2-.12,1.32,.7,.065,P.screen);box(x,1.39,z+rd/2-.16,1.2,.58,.018,P.blue);
        }
      }
      for(const x of [-hw+.55,hw-.55])for(const z of [-hd+.55,0,hd-.55])if(!collides(x,z,.25))plant(x,z);
      gl.bindBuffer(gl.ARRAY_BUFFER,buffer);gl.bufferData(gl.ARRAY_BUFFER,new Float32Array(verts),gl.STATIC_DRAW);count=verts.length/6;gl.bindBuffer(gl.ARRAY_BUFFER,glassBuffer);gl.bufferData(gl.ARRAY_BUFFER,new Float32Array(glassVerts),gl.STATIC_DRAW);glassCount=glassVerts.length/6;
    }
    function collides(x,z,r=.2){
      if(x < -W/2+r+.12||x > W/2-r-.12||z < -D/2+r+.12||z > D/2-r-.12)return true;
      return colliders.some(c=>x+r>c.x0&&x-r<c.x1&&z+r>c.z0&&z-r<c.z1);
    }
    function reset(){
      const candidates=[[0,-D/2+.55],[0,-D/2+1.2],[-W/2+.55,0],[W/2-.55,0],[0,0]];
      for(let z=-D/2+.45;z<D/2-.4;z+=.6)for(let x=-W/2+.45;x<W/2-.4;x+=.6)candidates.push([x,z]);
      const pos=candidates.find(([x,z])=>!collides(x,z));if(!pos)throw Error("No safe walkthrough aisle");
      eye={x:pos[0],z:pos[1]};yaw=.36;pitch=-.16;
      if(Math.abs(eye.x)>W*.35)yaw=eye.x>0?-Math.PI/2:Math.PI/2;
      redraw();
    }
    function move(dx,dz){
      const s=Math.sin(yaw),c=Math.cos(yaw),nx=eye.x+s*dz+c*dx,nz=eye.z+c*dz-s*dx;
      if(!collides(nx,eye.z))eye.x=nx;
      if(!collides(eye.x,nz))eye.z=nz;
      redraw();
    }
    function rotate(amount){yaw+=amount;redraw()}
    function rayBox(origin,dir,box){
      let near=0,far=1e9;
      for(const [i,lo,hi] of [[0,box.x0,box.x1],[1,box.y0,box.y1],[2,box.z0,box.z1]]){
        if(Math.abs(dir[i])<1e-8){if(origin[i]<lo||origin[i]>hi)return Infinity;continue}
        let a=(lo-origin[i])/dir[i],b=(hi-origin[i])/dir[i];if(a>b)[a,b]=[b,a];near=Math.max(near,a);far=Math.min(far,b);if(far<near)return Infinity;
      }return near;
    }
    function project(x,y,z){const dx=x-eye.x,dz=z-eye.z,dy=y-1.62,s=Math.sin(yaw),c=Math.cos(yaw),fw=dx*s+dz*c,xx=dx*c-dz*s,zz=fw*Math.cos(pitch)+dy*Math.sin(pitch),yy=dy*Math.cos(pitch)-fw*Math.sin(pitch);
      return zz>.12?{x:.5+xx*1.28/(zz*(canvas.width/canvas.height))*.5,y:.5-yy*1.28/zz*.5,z:zz}:null}
    function pickUnit(e,anchor=null){const u=current(e);opt.onInspect?.(u.id,anchor);if(!opt.inspectOnly&&verified&&!u.busy&&!u.blocked)opt.onPick?.(u.id,e.kind);}
    function refreshLabels(){
      const visible=[];
      for(const e of units){
        const u=current(e),y=e.kind==="desk"?1.62:1.82,z=e.kind==="desk"?e.z:e.z-(u.type==="team"?2.15:1.85)-.2;
        const p=project(e.x,y,z);if(!p||p.z>28||p.x<.06||p.x>.94||p.y<.12||p.y>.83)continue;
        const origin=[eye.x,1.62,eye.z],dir=[e.x-eye.x,y-1.62,z-eye.z];
        // A marker never appears through another physical partition or desk.
        if(colliders.some(b=>b.unitId!==u.id&&rayBox(origin,dir,b)<.97))continue;
        visible.push({e,u,p});
      }
      visible.sort((a,b)=>Number(b.u.id===inspected)-Number(a.u.id===inspected)||Number(selected.includes(b.u.id))-Number(selected.includes(a.u.id)) || a.p.z-b.p.z);
      const occupied=[],shown=new Set(),anchors=[];
      for(const {e,u,p} of visible.slice(0,16)){
        const width=Math.max(1,host.clientWidth);
        if(p.x*width<50||(1-p.x)*width<50||occupied.some(q=>Math.abs(q.x-p.x)*width<100&&Math.abs(q.y-p.y)*host.clientHeight<40))continue;
        occupied.push(p);shown.add(u.id);let b=labels.get(u.id);
        if(!b){b=document.createElement("button");b.type="button";b.className="bw-label";b.addEventListener("click",()=>pickUnit(e,b));labels.set(u.id,b);labelLayer.append(b);}
        b.hidden=false;b.style.left=(p.x*100)+"%";b.style.top=(p.y*100)+"%";b.dataset.inspected=String(u.id===inspected);anchors.push({id:u.id,x:p.x,y:p.y,depth:p.z});
        b.dataset.state=!verified||u.busy||u.blocked?"unavailable":selected.includes(u.id)?"selected":"available";
        b.textContent=u.name||u.id;
        b.title=(u.name||u.id)+" · "+(!verified?t("Check availability","تحقق من التوفر"):u.blocked&&verified?t("Blocked","محجوبة"):u.busy?t("Unavailable","غير متوفرة"):selected.includes(u.id)?t("Selected","محددة"):t("Available","متوفرة"));
        b.setAttribute('aria-label',b.title);b.setAttribute('aria-pressed',String(u.id===inspected));
      }
      for(const [id,b] of labels) b.hidden=!shown.has(id);opt.onAnchors?.(anchors);
    }
    function frame(){
      raf=0;if(destroyed)return;
      gl.viewport(0,0,canvas.width,canvas.height);gl.clearColor(...P.sky,1);gl.clear(gl.COLOR_BUFFER_BIT|gl.DEPTH_BUFFER_BIT);gl.useProgram(program);
      gl.bindBuffer(gl.ARRAY_BUFFER,buffer);gl.enableVertexAttribArray(aPos);gl.vertexAttribPointer(aPos,3,gl.FLOAT,false,24,0);gl.enableVertexAttribArray(aColor);gl.vertexAttribPointer(aColor,3,gl.FLOAT,false,24,12);
      gl.uniform3f(eyeLoc,eye.x,1.62,eye.z);gl.uniform2f(anglesLoc,yaw,pitch);gl.uniform1f(aspectLoc,canvas.width/canvas.height);gl.uniform3fv(fogLoc,P.sky);gl.uniform2f(roomLoc,W/2,D/2);gl.uniform1f(opacityLoc,1);gl.drawArrays(gl.TRIANGLES,0,count);
      // Blend panes over solid geometry; glass does not block navigation or selection.
      gl.bindBuffer(gl.ARRAY_BUFFER,glassBuffer);gl.vertexAttribPointer(aPos,3,gl.FLOAT,false,24,0);gl.vertexAttribPointer(aColor,3,gl.FLOAT,false,24,12);
      gl.enable(gl.BLEND);gl.blendFunc(gl.SRC_ALPHA,gl.ONE_MINUS_SRC_ALPHA);gl.depthMask(false);gl.uniform1f(opacityLoc,.20);gl.drawArrays(gl.TRIANGLES,0,glassCount);gl.depthMask(true);gl.disable(gl.BLEND);
      refreshLabels();compass.textContent=t("Position","الموقع")+" "+Math.round((eye.x+W/2)*10)/10+" · "+Math.round((eye.z+D/2)*10)/10+" · "+(["N","NE","E","SE","S","SW","W","NW"][((Math.round(yaw/(Math.PI/4))%8)+8)%8]);
    }
    function redraw(){if(!destroyed&&!raf)raf=requestAnimationFrame(frame)}
    const action=k=>{switch(k){case "forward":move(0,.35);break;case "back":move(0,-.35);break;case "left":move(-.35,0);break;case "right":move(.35,0);break;case "turnLeft":rotate(-.20);break;case "turnRight":rotate(.20);break;case "reset":reset();break;}};
    for(const [k,label,arLabel,glyph] of [["turnLeft","Look left","انظر يساراً","↶"],["forward","Forward","إلى الأمام","↑"],["turnRight","Look right","انظر يميناً","↷"],["left","Move left","تحرك يساراً","←"],["back","Back","إلى الخلف","↓"],["right","Move right","تحرك يميناً","→"],["reset","Return to entrance","العودة إلى المدخل","⌂"]]){
      const b=document.createElement("button");b.type="button";b.dataset.walk=k;b.textContent=k==="reset"?t("⌂ Entrance","⌂ المدخل"):glyph;b.title=t(label,arLabel);b.setAttribute("aria-label",b.title);b.addEventListener("click",()=>action(k));tools.append(b);
    }
    // Member navigation stays outside the picture, with visible labels.
    const memberDock=(document.body.dataset.cardRole==="user"||document.body.dataset.serverPage==="company-booking") && host.parentElement?.classList.contains("bx-stage");
    if(memberDock){
      tools.classList.add("bw-docked");
      for(const b of tools.querySelectorAll("button")){
        const icon=document.createElement("span");icon.className="bw-nav-icon";icon.setAttribute("aria-hidden","true");icon.textContent=b.dataset.walk==="reset"?"\u2302":b.textContent;
        const label=document.createElement("span");label.className="bw-nav-label";label.textContent=b.dataset.walk==="reset"?t("Entrance","\u0627\u0644\u0645\u062f\u062e\u0644"):b.title;
        b.replaceChildren(icon,label);
      }
      const help=document.createElement("p");help.className="bw-nav-help";help.textContent=t("Drag the view to look around. Click a desk or room to inspect it.","\u0627\u0633\u062d\u0628 \u0627\u0644\u0645\u0634\u0647\u062f \u0644\u0644\u0646\u0638\u0631 \u062d\u0648\u0644\u0643. \u0627\u0636\u063a\u0637 \u0639\u0644\u0649 \u0645\u0643\u062a\u0628 \u0623\u0648 \u063a\u0631\u0641\u0629 \u0644\u0645\u0639\u0627\u064a\u0646\u062a\u0647\u0627.");
      tools.prepend(help);
    }
    canvas.addEventListener("keydown",e=>{const k={w:"forward",a:"left",s:"back",d:"right",ArrowUp:"forward",ArrowDown:"back",ArrowLeft:"turnLeft",ArrowRight:"turnRight",Home:"reset"}[e.key.length===1?e.key.toLowerCase():e.key];if(k){e.preventDefault();action(k)}});
    let down=null;
    canvas.addEventListener("pointerdown",e=>{canvas.focus({preventScroll:true});canvas.setPointerCapture?.(e.pointerId);down={x:e.clientX,y:e.clientY,yaw,pitch,moved:false};});
    canvas.addEventListener("pointermove",e=>{if(!down)return;const dx=e.clientX-down.x,dy=e.clientY-down.y;if(Math.hypot(dx,dy)>5)down.moved=true;if(down.moved){yaw=down.yaw-dx*.006;pitch=clamp(down.pitch+dy*.005,-.55,.4);redraw()}});
    canvas.addEventListener("pointerup",e=>{
      if(down&&!down.moved){
        const r=canvas.getBoundingClientRect(),sx=(e.clientX-r.left)/r.width*2-1,sy=1-(e.clientY-r.top)/r.height*2;
        const xx=sx*(canvas.width/canvas.height)/1.28,yy=sy/1.28,fw=Math.cos(pitch)-yy*Math.sin(pitch),dy=yy*Math.cos(pitch)+Math.sin(pitch),origin=[eye.x,1.62,eye.z],dir=[xx*Math.cos(yaw)+fw*Math.sin(yaw),dy,-xx*Math.sin(yaw)+fw*Math.cos(yaw)];
        let hit=null,best=Infinity;for(const b of colliders){const d=rayBox(origin,dir,b);if(d<best){best=d;hit=b;}}
        if(hit?.unitId){const e=units.find(x=>x.unit.id===hit.unitId);if(e)pickUnit(e);}
      }down=null;
    });
    canvas.addEventListener("pointercancel",()=>{down=null});
    const size=()=>{const r=host.getBoundingClientRect(),dpr=Math.min(2,window.devicePixelRatio||1);canvas.width=Math.max(1,Math.round(r.width*dpr));canvas.height=Math.max(1,Math.round(r.height*dpr));redraw()};
    build();reset();size();
    if(memberDock)host.after(tools);
    const ro=new ResizeObserver(size);ro.observe(host);const mo=new MutationObserver(()=>{build();redraw()});mo.observe(document.documentElement,{attributes:true,attributeFilter:["data-theme"]});
    return {setInspected(id){inspected=id;redraw()},set(ds,rs,np,v){positions=new Map([...ds,...rs].map(u=>[u.id,u]));selected=np;verified=v;build();redraw()},
      camera(){return {x:eye.x,z:eye.z,yaw,pitch}}, restore(c){if(c&&Number.isFinite(c.x)&&Number.isFinite(c.z)&&!collides(c.x,c.z)){eye={x:c.x,z:c.z};yaw=c.yaw;pitch=c.pitch;redraw()}},
      destroy(){destroyed=true;tools.remove();ro.disconnect();mo.disconnect();if(raf)cancelAnimationFrame(raf);gl.deleteBuffer(buffer);gl.deleteBuffer(glassBuffer);gl.deleteProgram(program);gl.getExtension("WEBGL_lose_context")?.loseContext();host.replaceChildren();host.classList.remove("bw-walk");}};
  }
  NX.BookingWalkthrough={mount};
})();
