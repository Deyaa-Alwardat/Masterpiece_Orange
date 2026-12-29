(()=>{'use strict';
// Independent scene accents only; the approved character art is never deformed.
const roles=new Set(['user','expert','owner','company','admin']);

window.NX.createLoginCharacterMotion = function createLoginCharacterMotion(art, image, reducedMotion){
let motionFrame=0, motionTimer=0, renderer;
const characterCanvas=document.createElement('canvas');
characterCanvas.className='nx-character-motion';
characterCanvas.width=720;
characterCanvas.height=720;
characterCanvas.setAttribute('aria-hidden','true');
art.append(characterCanvas);
const ns='http://www.w3.org/2000/svg';
const overlay=document.createElementNS(ns,'svg');
overlay.setAttribute('viewBox','0 0 1254 1254');
overlay.setAttribute('aria-hidden','true');
overlay.classList.add('nx-scene-elements');
art.append(overlay);
let elementAnimations=[];
const scenes={
  user:'<defs><linearGradient id="nx-desk-light" x1="0" y1="0" x2="0" y2="1"><stop stop-color="#ffe5a0" stop-opacity=".20"/><stop offset="1" stop-color="#ffe5a0" stop-opacity="0"/></linearGradient></defs><ellipse cx="872" cy="266" rx="55" ry="13" fill="#ffe5a0" opacity=".65"/><path d="M840 280 L743 409 L992 409 L921 282" fill="url(#nx-desk-light)"/><path d="M733 438 L884 431" stroke="#67cfc6" stroke-width="7" stroke-linecap="round"/>',
  expert:'<path d="M788 435 C853 435 807 347 879 347 M788 441 C853 441 808 513 879 513" fill="none" stroke="#509f99" stroke-width="7"/><rect x="659" y="410" width="114" height="50" rx="17" fill="#509f99" opacity=".3"/><rect x="893" y="310" width="132" height="58" rx="18" fill="#509f99" opacity=".35"/><rect x="893" y="485" width="132" height="56" rx="18" fill="#509f99" opacity=".35"/>',
  company:'<path d="M322 207 Q505 95 698 223 M729 226 Q844 119 985 224" fill="none" stroke="#b68ac3" stroke-width="5" stroke-linecap="round"/><circle cx="322" cy="207" r="10" fill="#9677df"/><circle cx="711" cy="218" r="10" fill="#55aaa5"/><circle cx="985" cy="224" r="10" fill="#c5a56a"/>',
  admin:'<path d="M612 415 L634 393 L660 402 L692 376 L721 385 L756 368" fill="none" stroke="#606fb2" stroke-width="8" stroke-linecap="round" stroke-linejoin="round"/><path d="M944 418 L961 437 L994 398" fill="none" stroke="#409d91" stroke-width="9" stroke-linecap="round" stroke-linejoin="round"/>'
};
function showElements(role){
  overlay.innerHTML=scenes[role]||'';
  overlay.dataset.role=role;
  [...overlay.children].filter(node=>node.tagName!=='defs').forEach((node,index)=>{
    const timing={duration:1100,delay:index*400,easing:'cubic-bezier(.22,.61,.36,1)',fill:'backwards'};
    if(node.tagName==='path'&&node.getAttribute('fill')==='none'){
      const length=node.getTotalLength();
      node.style.strokeDasharray=String(length);
      elementAnimations.push(node.animate([{strokeDashoffset:length},{strokeDashoffset:0}],timing));
    }else{
      const opacity=node.getAttribute('opacity')||1;
      elementAnimations.push(node.animate([{opacity:0},{opacity}],timing));
    }
  });
}

function createRenderer(){
  const gl=characterCanvas.getContext('webgl',{alpha:true,antialias:false,powerPreference:'low-power'});
  if(!gl)return null;
  function shader(type,source){
    const shader=gl.createShader(type);
    gl.shaderSource(shader,source);
    gl.compileShader(shader);
    if(!gl.getShaderParameter(shader,gl.COMPILE_STATUS))throw Error(gl.getShaderInfoLog(shader));
    return shader;
  }
  const program=gl.createProgram();
  gl.attachShader(program,shader(gl.VERTEX_SHADER,`
    attribute vec2 position;
    varying vec2 uv;
    void main(){ uv=vec2(position.x*.5+.5,.5-position.y*.5); gl_Position=vec4(position,0.,1.); }
  `));
  gl.attachShader(program,shader(gl.FRAGMENT_SHADER,`
    precision mediump float;
    uniform sampler2D picture;
    uniform float doorAngle;
    varying vec2 uv;
    void main(){
      // People and furniture are sampled unchanged. Only the isolated door leaf can move.
      vec2 samplePoint=uv;
      if(doorAngle>0.001&&uv.x>.6583&&uv.x<.888&&uv.y>.141&&uv.y<.812){
        // Project the glass leaf around its left hinge. The jamb stays in the source position.
        float leafX=(uv.x-.6583)/.2297;
        float top=mix(.160,.143,leafX);
        float bottom=mix(.788,.806,leafX);
        if(uv.y>top&&uv.y<bottom){
          float width=mix(1.,.40,doorAngle);
          float expandedX=leafX/width;
          if(expandedX>1.){
            gl_FragColor=vec4(0.);
            return;
          }
          float swing=doorAngle*expandedX;
          float sheetTop=mix(.160,.143,expandedX)+.061*swing;
          float sheetBottom=mix(.788,.806,expandedX)-.051*swing;
          if(uv.y<sheetTop||uv.y>sheetBottom){
            gl_FragColor=vec4(0.);
            return;
          }
          samplePoint=vec2(.6583+expandedX*.2297,
            mix(mix(.160,.143,expandedX),mix(.788,.806,expandedX),(uv.y-sheetTop)/(sheetBottom-sheetTop)));
        }
      }
      gl_FragColor=texture2D(picture,samplePoint);
    }
  `));
  gl.linkProgram(program);
  if(!gl.getProgramParameter(program,gl.LINK_STATUS))throw Error(gl.getProgramInfoLog(program));
  gl.useProgram(program);
  const points=gl.createBuffer();
  gl.bindBuffer(gl.ARRAY_BUFFER,points);
  gl.bufferData(gl.ARRAY_BUFFER,new Float32Array([-1,-1,1,-1,-1,1,1,1]),gl.STATIC_DRAW);
  const pos=gl.getAttribLocation(program,'position');
  gl.enableVertexAttribArray(pos);
  gl.vertexAttribPointer(pos,2,gl.FLOAT,false,0,0);
  const texture=gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D,texture);
  gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL,true);
  gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);
  gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
  gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR);
  gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.LINEAR);
  const door=gl.getUniformLocation(program,'doorAngle');
  return {
    set(image){
      gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,image);
    },
    paint(doorOpening){
      gl.uniform1f(door,doorOpening);
      gl.drawArrays(gl.TRIANGLE_STRIP,0,4);
    }
  };
}

  function stop(){
    clearTimeout(motionTimer);
    cancelAnimationFrame(motionFrame);
    elementAnimations.forEach(animation=>animation.cancel());
    elementAnimations=[];
    overlay.replaceChildren();
    art.classList.remove('nx-character-moving','nx-door-open','nx-elements-arriving');
  }

  function play(role,delay){
    stop();
    if(reducedMotion.matches||!roles.has(role))return;
    motionTimer=setTimeout(()=>{
      if(reducedMotion.matches)return;
      art.classList.add('nx-elements-arriving');
      showElements(role);
      if(role!=='owner')return;
      try{
        renderer??=createRenderer();
        if(!renderer)return;
        renderer.set(image);
        renderer.paint(0);
        art.classList.add('nx-character-moving');
        const started=performance.now();
        function tick(now){
          const seconds=(now-started)/1000;
          const smooth=t=>{t=Math.max(0,Math.min(1,t));return t*t*t*(t*(t*6-15)+10)};
          const doorOpening=role==='owner'?smooth((seconds-.42)/1.65):0;
          renderer.paint(doorOpening);
          if(seconds<3.45)motionFrame=requestAnimationFrame(tick);
          else if(role==='owner')art.classList.add('nx-door-open');
          else stop();
        }
        motionFrame=requestAnimationFrame(tick);
      }catch{
        stop();
      }
    },delay);
  }

  characterCanvas.addEventListener('webglcontextlost',stop);
  reducedMotion.addEventListener('change',stop);
  return {play,stop};
};
})();

