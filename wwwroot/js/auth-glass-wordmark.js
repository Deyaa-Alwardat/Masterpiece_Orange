/* Presentation-only adapter. Authentication remains in login.js and AccountController. */
(()=>{window.NX.LoginScene={create(scene,options){
const $=s=>document.querySelector(s),ids=['user','expert','owner','company','admin'];
const roles=[{color:'#a78bfa'},{color:'#5ce1d4'},{color:'#ffc46d'},{color:'#f49acd'},{color:'#8cacf9'}];
let selected=0,changed=performance.now(),result='idle',resultTime=0,paused=false;
const nav=$('#orbitNav'),card=$('#authCard'),motion=$('#motion');
const ar=()=>document.documentElement.lang.startsWith('ar');
nav.setAttribute('role','radiogroup');nav.setAttribute('aria-labelledby','sceneCap');
for(const id of options.roles){const b=document.createElement('button');b.type='button';b.dataset.r=id;b.setAttribute('role','radio');b.innerHTML=options.icons[id]+'<span>'+options.labels[id]+'</span>';b.onclick=()=>options.onPick(id);nav.append(b)}
nav.onkeydown=e=>{let i=options.roles.indexOf(document.body.dataset.role),delta={ArrowRight:ar()?-1:1,ArrowLeft:ar()?1:-1,ArrowDown:1,ArrowUp:-1}[e.key];if(delta===undefined&&!['Home','End'].includes(e.key))return;e.preventDefault();i=e.key==='Home'?0:e.key==='End'?options.roles.length-1:(i+delta+options.roles.length)%options.roles.length;options.onPick(options.roles[i]);nav.children[i].focus()};
function setRole(id){selected=Math.max(0,ids.indexOf(id));changed=performance.now();result=document.getElementById('authServerState')?.dataset.error?'error':'idle';card.style.setProperty('--role-color',roles[selected].color);card.classList.toggle('glass-rim');for(const b of nav.children){const active=b.dataset.r===id;b.setAttribute('aria-checked',String(active));b.tabIndex=active?0:-1}}
function tools(){motion.textContent=paused?'▷':'Ⅱ';motion.setAttribute('aria-label',paused?(ar()?'تشغيل الحركة':'Play motion'):(ar()?'إيقاف الحركة':'Pause motion'));motion.hidden=matchMedia('(prefers-reduced-motion: reduce)').matches}
motion.onclick=()=>{paused=!paused;tools()};tools();matchMedia('(prefers-reduced-motion: reduce)').addEventListener('change',tools);
$('#art canvas').tabIndex=-1;$('#art canvas').setAttribute('aria-label',ar()?'مجسّم NEXUS ومساحة عمل تتغير حسب الدور':'NEXUS glass wordmark and role workspace');
function drawWord(accent){
 const light=document.documentElement.dataset.theme==='light',size=Math.min(W*.074,H*.11),ink=light?'#252b49':'#eceef8';
 ctx.save();ctx.translate(W*.40,H*.26);ctx.font='600 '+size+'px IBM Plex Sans, sans-serif';ctx.textBaseline='middle';ctx.textAlign='left';
 const letters=[...'NEXUS'],tracking=size*.055,wordWidth=letters.reduce((n,c)=>n+ctx.measureText(c).width,0)+tracking*4;
 const markW=size*.53,markH=size*.77,gap=size*.31,total=markW+gap+wordWidth,left=-total/2;
 // The original connected N monogram carries the four brand colors. No frame or floating decoration.
 const x1=left,x2=left+markW,y1=-markH/2,y2=markH/2;
 ctx.lineCap='round';ctx.lineJoin='round';ctx.lineWidth=size*.105;ctx.strokeStyle=ink;ctx.beginPath();ctx.moveTo(x1,y2);ctx.lineTo(x1,y1);ctx.lineTo(x2,y2);ctx.lineTo(x2,y1);ctx.stroke();
 for(const [x,y,c] of [[x1,y1,'#f4bc48'],[x2,y1,'#ee5a96'],[x1,y2,'#8965e6'],[x2,y2,'#22c4d4']]){ctx.beginPath();ctx.arc(x,y,size*.102,0,Math.PI*2);ctx.fillStyle=c;ctx.fill()}
 let cursor=left+markW+gap;ctx.fillStyle=ink;for(const letter of letters){ctx.fillText(letter,cursor,size*.025);cursor+=ctx.measureText(letter).width+tracking}
 ctx.restore();
}
const canvas=$('#art canvas'),ctx=canvas.getContext('2d'),reduced=matchMedia('(prefers-reduced-motion: reduce)');
let W=560,H=416,scale=65,polys=[],lines=[],time=0;
function resize(){const b=canvas.getBoundingClientRect();W=b.width;H=b.height;canvas.width=W*devicePixelRatio;canvas.height=H*devicePixelRatio;ctx.setTransform(devicePixelRatio,0,0,devicePixelRatio,0,0);scale=Math.min(W/7.8,H/5.8)}resize();addEventListener('resize',resize);
const yaw=-.32,pitch=.30;
function P(p){const [x,y,z]=p,a=x*Math.cos(yaw)-z*Math.sin(yaw),d=x*Math.sin(yaw)+z*Math.cos(yaw),pers=1+d*.025;return [W*.54+a*scale*pers,H*.79+(-y*Math.cos(pitch)+d*Math.sin(pitch))*scale*pers,d+y*.13]}
function poly(points,fill,stroke='#b7d7fa28',width=.8){polys.push({p:points.map(P),fill,stroke,width,depth:points.reduce((a,p)=>a+P(p)[2],0)/points.length})}
function line(points,color,width=1,glow=0){lines.push({p:points.map(P),color,width,glow})}
function box(x,y,z,w,h,d,c=['#253451','#3b4e70','#17233e'],edge='#9bb9e93b'){let a=[x-w/2,y,z-d/2],b=[x+w/2,y,z-d/2],cc=[x+w/2,y,z+d/2],dd=[x-w/2,y,z+d/2],top=p=>[p[0],p[1]+h,p[2]];poly([a,b,top(b),top(a)],c[0],edge);poly([b,cc,top(cc),top(b)],c[2],edge);poly([cc,dd,top(dd),top(cc)],c[0],edge);poly([dd,a,top(a),top(dd)],c[2],edge);poly([top(a),top(b),top(cc),top(dd)],c[1],edge)}
function table(x,z,w,d,h=1.03){box(x,h-.08,z,w,.12,d,['#a6a5a6','#e4e1dc','#858991'],'#d0d0cf66');for(let dx of [-w*.4,w*.4])for(let dz of [-d*.36,d*.36])box(x+dx,.1,z+dz,.055,h-.15,.055,['#525d78','#7786a8','#273148'])}
function chair(x,z,rotation=0){box(x,.38,z,.43,.11,.46,['#465363','#75818f','#303c4b']);box(x,.48,z+(rotation?-.2:.2),.43,.49,.07,['#465363','#86919b','#303c4b']);box(x,.1,z,.06,.28,.06);box(x,.1,z,.49,.035,.35)}
function screen(x,y,z,w,h,color){box(x,y,z,w,h,.065,['#12263f','#6f8ca9','#243652']);poly([[x-w*.45,y+.06,z+.04],[x+w*.45,y+.06,z+.04],[x+w*.45,y+h-.04,z+.04],[x-w*.45,y+h-.04,z+.04]],'#12283e',color,1.1);for(let i=0;i<4;i++){let bh=(.15+i*.07)*(1+.25*Math.sin(time*2+i));poly([[x-w*.3+i*w*.17,y+.1,z+.05],[x-w*.21+i*w*.17,y+.1,z+.05],[x-w*.21+i*w*.17,y+.1+bh,z+.05],[x-w*.3+i*w*.17,y+.1+bh,z+.05]],color,'transparent')}box(x,y-.14,z,.04,.14,.04);box(x,y-.17,z,.3,.03,.2)}
function orb(p,color,r=6){const a=P(p);const g=ctx.createRadialGradient(a[0],a[1],0,a[0],a[1],r*4);g.addColorStop(0,color+'88');g.addColorStop(1,color+'00');ctx.fillStyle=g;ctx.beginPath();ctx.arc(a[0],a[1],r*4,0,Math.PI*2);ctx.fill();ctx.fillStyle=color;ctx.shadowColor=color;ctx.shadowBlur=12;ctx.beginPath();ctx.arc(a[0],a[1],r,0,Math.PI*2);ctx.fill();ctx.shadowBlur=0;ctx.fillStyle='#ffffffa0';ctx.beginPath();ctx.arc(a[0]-r*.24,a[1]-r*.3,r*.25,0,Math.PI*2);ctx.fill()}

// Small architectural figures: adult proportions, restrained clothing and one purposeful gesture.
function limb(points,color,width){for(let i=1;i<points.length;i++){const a=points[i-1],b=points[i],dx=b[0]-a[0],dy=b[1]-a[1],len=Math.hypot(dx,dy)||1,w=width/scale/2,ox=-dy/len*w,oy=dx/len*w;poly([[a[0]+ox,a[1]+oy,a[2]],[b[0]+ox,b[1]+oy,b[2]],[b[0]-ox,b[1]-oy,b[2]],[a[0]-ox,a[1]-oy,a[2]]],color,'transparent')}}
function person(x,z,{seated=false,coat='#637384',skin='#c9a18b',point=false,turn=false}={}){ return; // Rejected placeholder figures removed; replacement requires visual review.
 const base=seated?.52:.15, shoulder=base+.70, head=base+.94;
 const contour=Array.from({length:20},(_,i)=>{let a=i*Math.PI/10;return[x+Math.cos(a)*.105,head+Math.sin(a)*.14,z]});poly(contour,turn?'#3b3d42':skin,'#b28d7a',.4);
 const hair=Array.from({length:11},(_,i)=>{let a=i*Math.PI/10;return[x+Math.cos(a)*.108,head+.035+Math.sin(a)*.115,z+.005]});poly(hair,'#30343b','transparent');
 poly([[x-.18,shoulder,z],[x+.18,shoulder,z],[x+.12,base+.2,z+.02],[x-.13,base+.2,z+.02]],coat,'#2b36453a');
 poly([[x-.045,shoulder,z+.015],[x+.045,shoulder,z+.015],[x,shoulder-.18,z+.02]],turn?coat:'#e6e0d7','transparent');
 const knee=seated?base-.05:base-.22, foot=seated?.13:.08;
 for(const dx of [-.075,.075]){limb([[x+dx,base+.23,z],[x+dx,knee,z+(seated?.2:0)],[x+dx,foot,z+(seated?.2:0)]],'#344254',Math.max(3,scale*.085));box(x+dx,foot-.03,z+(seated?.26:.04),.12,.055,.22,['#26303c','#3d4855','#26303c'])}
 const swing=point?Math.sin(time*1.6)*.055:0;
 limb([[x-.15,shoulder-.035,z+.015],[x-.28,shoulder-.2,z+.035],[x-(point?.64:.22),point?shoulder+.09+swing:shoulder-.35,z+.04]],coat,Math.max(4,scale*.09));
 limb([[x-(point?.64:.22),point?shoulder+.09+swing:shoulder-.35,z+.04],[x-(point?.72:.23),point?shoulder+.11+swing:shoulder-.4,z+.04]],skin,Math.max(3,scale*.06));
 limb([[x+.15,shoulder-.035,z+.015],[x+.24,shoulder-.24,z+.04],[x+.14,shoulder-.35,z+(seated?-.12:.06)]],coat,Math.max(4,scale*.09));
}
function whiteboard(x,z){box(x,1.03,z,1.48,1.08,.07,['#dde1e4','#f8f8f5','#a5afbb'],'#929dab');poly([[x-.68,1.1,z+.045],[x+.68,1.1,z+.045],[x+.68,2.05,z+.045],[x-.68,2.05,z+.045]],'#f5f4ef','#d8dadd');for(const dx of [-.53,.53]){box(x+dx,.1,z,.035,.94,.035);box(x+dx,.1,z,.12,.04,.45)}line([[x-.48,1.85,z+.05],[x+.38,1.85,z+.05]],'#7c6f9e',2);for(let i=0;i<3;i++){let w=.22+i*.16;line([[x-.47,1.64-i*.16,z+.05],[x-.47+w,1.64-i*.16,z+.05]],'#58697d',1.7)}line([[x+.12,1.25,z+.05],[x+.28,1.43,z+.05],[x+.39,1.38,z+.05],[x+.55,1.68,z+.05]],'#648c85',2)}

const ease=x=>1-Math.pow(1-Math.max(0,Math.min(1,x)),3);
function frame(now){const reduce=reduced.matches||paused;time=reduce?0:Math.min((now-changed)/1000,4);ctx.clearRect(0,0,W,H);polys=[];lines=[];const age=(now-changed)/1000,t=reduce?1:ease(age/1.25),r=roles[selected],accent=result==='error'?'#ff809c':result==='success'?'#79e5b6':r.color;
// The entire scene is projected from 3D geometry. The camera and form stay fixed.
const shadow=ctx.createRadialGradient(W*.49,H*.86,10,W*.49,H*.86,W*.43);shadow.addColorStop(0,'#8e94b80b');shadow.addColorStop(1,accent+'00');ctx.fillStyle=shadow;ctx.fillRect(0,H*.55,W,H*.45);
box(0,-.12,.05,5.2,.18,3.15,['#333e50','#414c5f','#263144'],'#9aa9bd44');
for(let i=-2;i<=2;i++)line([[i,.065,-1.45],[i,.065,1.5]],'#a8c2e20b');for(let z=-1;z<=1;z+=.5)line([[-2.5,.065,z],[2.5,.065,z]],'#a8c2e20b');
line([[-2.6,0,1.64],[2.6,0,1.64],[2.6,0,-1.6]],accent,1,2);
const float=reduce?0:.035*Math.sin(time*1.1),shake=!reduce&&result==='error'&&now-resultTime<550?Math.sin((now-resultTime)*.06)*.055:0;
// A different functional workspace animates into the same glass N for each portal.
const rise=(1-t)*-.55;
if(selected===0){table(-.45,.75,1.85,.82,1.02+rise);screen(-.44,1.23+rise,.49,.79,.53,accent);chair(-.45,1.55-(t*.25));box(.2,1.1+rise,.9,.28,.035,.24,['#a1c2c7','#a6c7da','#718caa']);line([[-1.13,1.1+rise,.54],[-1.13,1.89+rise,.54],[-.9,2+rise,.54]],'#e4cf8e',3,1);if(t>.3){poly([[-.9,1.95,.54],[-1.3,1.1,.9],[-.45,1.1,.9]],'#f9dd8b15','transparent');line([[-1.2,1.1,.92],[-.5,1.1,.92]],'#ffdc83',1.5,8)}}
if(selected===1){whiteboard(-.75,.02);person(.48,.12,{coat:'#647485',point:true});chair(-.65,1.3);person(-.65,1.24,{seated:true,coat:'#a38c7c'});box(.5,.1,.12,.02,.01,.02)}
if(selected===2){box(-1.35,.1,.8,1.25,1.12,.65,['#514c76','#a59bb9','#3a3657']);screen(-1.4,1.35,.65,.48,.34,accent);box(.48,.1,.87,.12,2.15,.12);box(1.88,.1,.87,.12,2.15,.12);box(1.18,2.2,.87,1.52,.12,.12);const a=t*1.05,gate=[[.53,.2,.87],[.53+1.2*Math.cos(a),.2,.87-1.2*Math.sin(a)],[.53+1.2*Math.cos(a),2.17,.87-1.2*Math.sin(a)],[.53,2.17,.87]];poly(gate,'#9cecdf20','#b5f8ed99',1.2);line([[.56,2.18,.87],[1.85,2.18,.87]],accent,3,12)}
if(selected===3){table(-.35,.65,2.25,1.1,1.03);for(const [i,x] of [-1.05,.42].entries()){chair(x,1.45);chair(x,-.12,1);person(x,-.08,{seated:true,coat:i?'#8d7b70':'#667c78',skin:i?'#b88b71':'#cda68d'});person(x,1.31,{seated:true,turn:true,coat:i?'#6d7385':'#89909b',skin:i?'#d6ae96':'#ab806b'})}screen(-.8,1.24,.61,.43,.3,'#a49ac7');box(.1,1.09,.8,.34,.025,.28,['#c8cccd','#f1efeb','#c8cccd']);line([[-.05,1.12,.82],[.2,1.12,.82]],'#7a80a5',1);}
if(selected===4){table(0,.7,1.6,.82,1.03+rise);chair(0,1.4);for(let i=0;i<3;i++)screen((i-1)*.92,1.34+rise+(i===1?.22:0),.3,.75,.65,accent);for(let x of [-1.5,1.5])line([[x,.3,.4],[x,1.8,.4],[x*.6,2.2,.4]],accent,1,6)}
// Small plant, grounding the hologram in a welcoming physical workspace.
box(2.12,.1,1.1,.33,.33,.33,['#54476d','#a59ab8','#3c3658']);for(let i=0;i<4;i++)line([[2.12,.43,1.1],[2.12+Math.cos(i*1.6)*.21,.85+i*.03,1.1+Math.sin(i*1.6)*.18]],'#70c9b3',3,1);
polys.sort((a,b)=>a.depth-b.depth).forEach(o=>{ctx.beginPath();o.p.forEach((p,i)=>i?ctx.lineTo(p[0],p[1]):ctx.moveTo(p[0],p[1]));ctx.closePath();ctx.fillStyle=o.fill;ctx.fill();ctx.strokeStyle=o.stroke;ctx.lineWidth=o.width;ctx.stroke()});
lines.forEach(o=>{ctx.beginPath();o.p.forEach((p,i)=>i?ctx.lineTo(p[0],p[1]):ctx.moveTo(p[0],p[1]));ctx.strokeStyle=o.color;ctx.lineWidth=o.width;ctx.shadowBlur=o.glow;ctx.shadowColor=o.color;ctx.stroke();ctx.shadowBlur=0});
drawWord(accent);
if(result==='success'&&!reduce){const age2=(now-resultTime)/1000;ctx.strokeStyle='#80eac4'+Math.round(Math.max(0,1-age2/2)*110).toString(16).padStart(2,'0');ctx.lineWidth=2;ctx.beginPath();ctx.ellipse(W*.49,H*.82,Math.min(W*.47,age2*110+30),Math.min(43,age2*22+7),0,0,Math.PI*2);ctx.stroke()}
requestAnimationFrame(frame)}

new ResizeObserver(resize).observe(canvas);document.fonts.ready.then(resize);
if($('#authServerState')?.dataset.error){result='error';resultTime=performance.now();card.classList.add('glass-error');setTimeout(()=>card.classList.remove('glass-error'),600)}
requestAnimationFrame(frame);
return {setRole,surge(){result='loading';resultTime=performance.now()}};
}}})();
