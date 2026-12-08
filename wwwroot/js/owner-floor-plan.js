/* Each marker edits a real unit's normalised SQL position; the image is not interpreted by AI. */
document.addEventListener('DOMContentLoaded',()=>{
 const NX=window.NX,t=s=>NX.i18n.t(s),page=NX.Portal.init({role:'owner',page:'owner-inventory',title:'Floor layout',sub:'Arrange your actual desks and rooms.'});
 if(!page)return;const content=document.getElementById('floorPlanContent');page.replaceChildren(...Array.from(content.childNodes));content.remove();
 const form=document.getElementById('floorPlanForm');if(!form)return;
 const state=JSON.parse(document.getElementById('floorPlanData').textContent),units=state.units.map(u=>({...u}));
 const stage=document.getElementById('floorStage'),markers=document.getElementById('floorMarkers'),width=document.getElementById('floorWidth'),depth=document.getElementById('floorDepth'),save=document.getElementById('floorSave'),status=document.getElementById('floorStatus'),saveState=document.getElementById('floorSaveState');
 const half=u=>u.type==='team'?[2.45,2.15]:u.type==='private'?[1.85,1.85]:[1.05,1.5];
 let selected=null,dirty=false,submitting=false,preview=null;
 const placed=u=>Number.isFinite(u.x)&&Number.isFinite(u.y);
 const dimensions=()=>[Number(width.value),Number(depth.value)];
 const validDimensions=()=>width.validity.valid&&depth.validity.valid&&width.value!==''&&depth.value!=='';
 function issues(){
  if(!validDimensions())return t('Check the floor dimensions.');const [w,d]=dimensions();
  if(units.some(u=>!placed(u)))return t('Place every unit before saving.');
  for(const u of units){const [x,y]=half(u);if(u.x*w<x-0.000001||(1-u.x)*w<x-0.000001||u.y*d<y-0.000001||(1-u.y)*d<y-0.000001)return t('Keep every unit fully inside the floor boundaries.');}
  for(let i=0;i<units.length;i++)for(let j=i+1;j<units.length;j++){const a=units[i],b=units[j],sa=half(a),sb=half(b);if(Math.abs(a.x-b.x)*w<sa[0]+sb[0]-.01&&Math.abs(a.y-b.y)*d<sa[1]+sb[1]-.01)return t('Desks and rooms overlap. Separate them before saving.');}
  return '';
 }
 function clampPoint(u,x,y){const [w,d]=dimensions(),h=half(u);return [Math.max((h[0]+.001)/w,Math.min(1-(h[0]+.001)/w,x)),Math.max((h[1]+.001)/d,Math.min(1-(h[1]+.001)/d,y))].map(v=>Math.round(v*1e6)/1e6);}
 function choose(id){selected=units.find(u=>u.id===id);render();if(selected)status.textContent=t('Click the plan to place the selected unit.')+' '+selected.code;}
 function move(u,x,y){if(!validDimensions())return;[u.x,u.y]=clampPoint(u,x,y);dirty=true;render();}
 function pointerPoint(event){const box=stage.getBoundingClientRect();return [(event.clientX-box.left)/box.width,(event.clientY-box.top)/box.height];}
 function markerFor(u){let button=markers.querySelector('[data-marker="'+u.id+'"]');if(button)return button;
  button=document.createElement('button');button.type='button';button.className='of-marker';button.dataset.marker=u.id;button.dataset.kind=u.type;button.setAttribute('aria-label',u.code+' '+u.name);const code=document.createElement('span');code.textContent=u.code;button.append(code);markers.append(button);let dragging=null;
  button.addEventListener('pointerdown',event=>{if(event.button!==0)return;event.preventDefault();selected=u;dragging=event.pointerId;button.setPointerCapture(event.pointerId);render();});
  button.addEventListener('pointermove',event=>{if(dragging===event.pointerId){const [x,y]=pointerPoint(event);move(u,x,y);}});
  const end=event=>{if(dragging===event.pointerId){dragging=null;if(button.hasPointerCapture(event.pointerId))button.releasePointerCapture(event.pointerId);}};button.addEventListener('pointerup',end);button.addEventListener('pointercancel',end);
  button.addEventListener('keydown',event=>{const delta=event.shiftKey ? .02 : .005;const map={ArrowLeft:[-delta,0],ArrowRight:[delta,0],ArrowUp:[0,-delta],ArrowDown:[0,delta]};if(map[event.key]){event.preventDefault();selected=u;move(u,u.x+map[event.key][0],u.y+map[event.key][1]);}});button.addEventListener('click',event=>{event.stopPropagation();choose(u.id);});return button;
 }
 function render(){
  const [rawW,rawD]=dimensions(),w=Math.max(10,Math.min(100,rawW||state.width)),d=Math.max(8,Math.min(100,rawD||state.depth));stage.style.aspectRatio=w+'/'+d;
  for(const u of units){const on=placed(u),card=document.querySelector('[data-floor-unit="'+u.id+'"]'),button=card.querySelector('[data-select-unit]');button.setAttribute('aria-pressed',String(selected?.id===u.id));card.querySelector('[data-position-state]').textContent=t(on?'Placed':'Not placed');
   document.querySelector('[data-floor-x="'+u.id+'"]').value=on?u.x:'';document.querySelector('[data-floor-y="'+u.id+'"]').value=on?u.y:'';
   for(const axis of ['x','y']){const field=document.querySelector('[data-percent-'+axis+'="'+u.id+'"]');if(field!==document.activeElement)field.value=on?Math.round(u[axis]*10000)/100:'';}
   if(on){const marker=markerFor(u),h=half(u);marker.style.left=(u.x*100)+'%';marker.style.top=(u.y*100)+'%';marker.style.width=(h[0]*2/w*100)+'%';marker.style.height=(h[1]*2/d*100)+'%';marker.setAttribute('aria-pressed',String(selected?.id===u.id));}else markers.querySelector('[data-marker="'+u.id+'"]')?.remove();
  }
  const error=issues();save.disabled=state.conflict||!!error||!dirty||submitting;saveState.textContent=state.conflict?t('Reload the latest layout before saving.'):error||t(dirty?'Ready to save your layout.':'Saved layout.');status.textContent=units.filter(placed).length+' / '+units.length+' '+t('units placed');
 }
 stage.addEventListener('click',event=>{if(!selected||event.target.closest('.of-marker'))return;const [x,y]=pointerPoint(event);move(selected,x,y);});
 document.querySelectorAll('[data-select-unit]').forEach(button=>button.addEventListener('click',()=>choose(Number(button.dataset.selectUnit))));
 document.querySelectorAll('[data-unplace]').forEach(button=>button.addEventListener('click',()=>{const u=units.find(u=>u.id===Number(button.dataset.unplace));u.x=null;u.y=null;dirty=true;render();}));
 for(const axis of ['x','y'])document.querySelectorAll('[data-percent-'+axis+']').forEach(input=>input.addEventListener('change',()=>{const u=units.find(u=>u.id===Number(input.getAttribute('data-percent-'+axis)));const value=input.value===''?NaN:Number(input.value);if(!Number.isFinite(value)||value<0||value>100){u.x=null;u.y=null;dirty=true;render();return;}selected=u;const x=axis==='x'?value/100:(u.x??.5),y=axis==='y'?value/100:(u.y??.5);move(u,x,y);input.value=Math.round(u[axis]*10000)/100;}));
 for(const field of [width,depth])field.addEventListener('input',()=>{dirty=true;render();});
 document.getElementById('floorArrange').addEventListener('click',()=>{
  if(!validDimensions()){status.textContent=t('Check the floor dimensions.');return;}const [w,d]=dimensions();const ordered=units.slice().sort((a,b)=>half(b)[1]-half(a)[1]||a.id-b.id);let x=.25,y=.25,row=0;const positions=[];
  for(const u of ordered){const h=half(u),uw=h[0]*2,uh=h[1]*2;if(x+uw>w-.25){x=.25;y+=row+.25;row=0;}if(y+uh>d-.25){status.textContent=t('Not enough room. Increase the floor dimensions or place units manually.');return;}positions.push([u,(x+h[0])/w,(y+h[1])/d]);x+=uw+.25;row=Math.max(row,uh);}
  for(const [u,x,y] of positions){u.x=Math.round(x*1e6)/1e6;u.y=Math.round(y*1e6)/1e6;}dirty=true;render();
 });
 const dialog=document.getElementById('floorPreviewDialog');document.getElementById('floorPreviewButton').addEventListener('click',()=>{
  if(!validDimensions()){status.textContent=t('Check the floor dimensions.');return;}const [w,d]=dimensions(),counts={desk:0,private:0,team:0},layout={w,d,plan:state.image,desks:{},rooms:{}},desks=[],rooms=[];
  for(const u of units){const n=++counts[u.type],id=u.type==='desk'?'T'+String(n).padStart(2,'0'):(u.type==='private'?'P':'M')+n;const visual={id,name:u.name,zone:u.zone||'social',type:u.type,capacity:u.capacity,blocked:u.blocked};(u.type==='desk'?desks:rooms).push(visual);if(placed(u))(u.type==='desk'?layout.desks:layout.rooms)[id]=[u.x,u.y];}
  preview?.destroy();dialog.showModal();preview=NX.Room3D.mount(document.getElementById('floorOwnerPreview'),{desks,rooms,picked:[],layout,label:t('Owner floor-plan preview')});
 });
 document.getElementById('floorPreviewClose').addEventListener('click',()=>dialog.close());dialog.addEventListener('close',()=>{preview?.destroy();preview=null;document.getElementById('floorPreviewButton').focus();});
 form.addEventListener('submit',event=>{if(issues()||state.conflict||submitting){event.preventDefault();render();return;}submitting=true;save.disabled=true;save.textContent=t('Saving…');});
 window.addEventListener('beforeunload',event=>{if(dirty&&!submitting){event.preventDefault();event.returnValue='';}});render();
});
