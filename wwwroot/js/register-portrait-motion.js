/* Continuous, bounded portrait movement from ONE photographic pose.
   Faces never switch frames. The furniture and laptop region stays pixel-still. */
(function () {
  'use strict';
  function mount(canvas, options) {
    const ctx = canvas.getContext('2d'), image = new Image();
    if (!ctx) return {destroy() {}};
    const reduced = matchMedia('(prefers-reduced-motion: reduce)');
    let buffer, width=0, height=0, triangles=[], frame=0, last=0, ready=false, visible=true, stopped=false, paintedStill=false;
    const started = performance.now();
    const gaussian = (x,y,cx,cy,rx,ry) => Math.exp(-2*((x-cx)**2/rx**2+(y-cy)**2/ry**2));
    const cutoff = options.kind === 'member' ? .70 : .67;
    function displace(x,y,time) {
      const u=x/width,v=y/height;
      if (v>=cutoff) return [x,y];
      const edge=Math.min(1,Math.max(0,(cutoff-v)/.08));
      let dx=0,dy=0;
      const head=(cx,cy,px,py,phase) => {
        const weight=gaussian(u,v,cx,cy,.145,.15);
        const angle=.010*(Math.sin(time*.64+phase)+.2*Math.sin(time*1.1+phase));
        dx+=-(y-py*height)*angle*weight;
        dy+=(x-px*width)*angle*weight;
      };
      if (options.kind==='member') {
        // The desk, printer and laptop stay fixed; movement belongs to the person.
        if ((u<.43 && v>.45) || u>.86) return [x,y];
        head(.55,.18,.56,.33,.5);
        const breath=gaussian(u,v,.61,.43,.22,.17);
        dy+=Math.sin(time*.85)*.85*breath;
        const hand=gaussian(u,v,.52,.65,.12,.035);
        dx+=Math.sin(time*1.8)*.65*hand;dy+=Math.sin(time*2.1)*.35*hand;
      } else {
        head(.31,.30,.32,.425,0);head(.78,.34,.76,.44,1.5);
        dy+=Math.sin(time*.8)*.7*gaussian(u,v,.28,.48,.2,.13);
        dy+=Math.sin(time*.77+1.4)*.7*gaussian(u,v,.76,.51,.2,.12);
        const hand=gaussian(u,v,.68,.55,.12,.065);
        dx+=Math.sin(time*.9)*1.15*hand;dy+=Math.sin(time*.9+.3)*.65*hand;
        // The central laptop is not part of a gesture.
        if (u>.31 && u<.64 && v>.51) return [x,y];
      }
      const phase=time%18, start=options.kind==='member'?0:11;
      const progress=Math.max(0,Math.min(1,(phase-start)/6));
      const activity=.35+.65*Math.sin(progress*Math.PI)**2;
      return [x+dx*edge*activity,y+dy*edge*activity];
    }
    function triangle(source,target) {
      const [s0,s1,s2]=source,[d0,d1,d2]=target;
      const divisor=s0[0]*(s1[1]-s2[1])+s1[0]*(s2[1]-s0[1])+s2[0]*(s0[1]-s1[1]);
      const coefficient=(axis) => [
        (d0[axis]*(s1[1]-s2[1])+d1[axis]*(s2[1]-s0[1])+d2[axis]*(s0[1]-s1[1]))/divisor,
        (d0[axis]*(s2[0]-s1[0])+d1[axis]*(s0[0]-s2[0])+d2[axis]*(s1[0]-s0[0]))/divisor,
        (d0[axis]*(s1[0]*s2[1]-s2[0]*s1[1])+d1[axis]*(s2[0]*s0[1]-s0[0]*s2[1])+d2[axis]*(s0[0]*s1[1]-s1[0]*s0[1]))/divisor
      ];
      const a=coefficient(0),b=coefficient(1),cx=(d0[0]+d1[0]+d2[0])/3,cy=(d0[1]+d1[1]+d2[1])/3;
      ctx.save();ctx.beginPath();
      target.forEach((p,i)=>{const length=Math.hypot(p[0]-cx,p[1]-cy)||1;const px=p[0]+(p[0]-cx)/length*.28,py=p[1]+(p[1]-cy)/length*.28;if(i===0)ctx.moveTo(px,py);else ctx.lineTo(px,py);});
      ctx.closePath();ctx.clip();ctx.setTransform(a[0],b[0],a[1],b[1],a[2],b[2]);ctx.drawImage(buffer,0,0);ctx.restore();
    }
    function draw(now) {
      if (reduced.matches && paintedStill) return;
      ctx.setTransform(1,0,0,1,0,0);ctx.clearRect(0,0,width,height);
      if (reduced.matches) {ctx.drawImage(buffer,0,0);paintedStill=true;return;}
      paintedStill=false;
      // A full, fixed underlay prevents antialiasing seams between tiny mesh cells.
      ctx.drawImage(buffer,0,0);
      const time=options.clock ? options.clock() : (now-started)/1000,points=new Map();
      const point=p=>{const key=p[0]+','+p[1];if(!points.has(key))points.set(key,displace(p[0],p[1],time));return points.get(key);};
      triangles.forEach(source=>triangle(source,source.map(point)));
    }
    function tick(now) {
      frame=0;
      if(stopped||!ready||!visible||document.hidden)return;
      if(now-last>=1000/24){last=now;draw(now);}
      if(!reduced.matches)frame=requestAnimationFrame(tick);
    }
    function resume() {
      if(stopped||!ready)return;
      if(frame)cancelAnimationFrame(frame);frame=0;
      if(reduced.matches){draw(performance.now());return;}
      if(visible&&!document.hidden)frame=requestAnimationFrame(tick);
    }
    const observer=new IntersectionObserver(entries=>{visible=entries[0].isIntersecting;resume();});observer.observe(canvas);
    document.addEventListener('visibilitychange',resume);reduced.addEventListener('change',resume);
    image.onload=()=>{
      if(stopped)return;
      const sourceWidth=image.naturalWidth/(options.columns||1);
      width=Math.min(480,Math.round(sourceWidth));height=Math.round(width*image.naturalHeight/sourceWidth);
      canvas.width=width;canvas.height=height;
      buffer=document.createElement('canvas');buffer.width=width;buffer.height=height;
      buffer.getContext('2d').drawImage(image,0,0,sourceWidth,image.naturalHeight,0,0,width,height);
      const cols=16,rows=18,limit=Math.round(height*cutoff);
      for(let row=0;row<rows;row++)for(let col=0;col<cols;col++){
        const a=[col*width/cols,row*limit/rows],b=[(col+1)*width/cols,row*limit/rows],c=[col*width/cols,(row+1)*limit/rows],d=[(col+1)*width/cols,(row+1)*limit/rows];
        triangles.push([a,b,c],[b,d,c]);
      }
      ready=true;canvas.dataset.portraitReady='true';draw(performance.now());resume();
    };
    image.src=options.src;
    return {destroy(){stopped=true;if(frame)cancelAnimationFrame(frame);observer.disconnect();document.removeEventListener('visibilitychange',resume);reduced.removeEventListener('change',resume);}};
  }
  (window.NX=window.NX||{}).PortraitMotion={mount};
})();
