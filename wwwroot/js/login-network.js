/* NEXUS connected-workday scene. Bootstrap Icons are supplied by the local MIT sprite. */
(function () {
  'use strict';
  const nodes = [
    { key:'workspace', icon:'building', label:'Workspaces', x:.20, y:.24, rgb:[44,202,165], light:[10,127,98] },
    { key:'expert', icon:'briefcase', label:'Experts', x:.80, y:.24, rgb:[160,125,255], light:[106,63,189] },
    { key:'member', icon:'user', label:'Member', x:.20, y:.78, rgb:[41,214,240], light:[8,122,148] },
    { key:'team', icon:'users', label:'Teams', x:.80, y:.78, rgb:[91,151,255], light:[35,95,181] }
  ];
  const belongs = (key, role) => role === 'admin' || ({user:'member',expert:'expert',owner:'workspace',company:'team'})[role] === key;
  function create(root, options) {
    if (!document.body.classList.contains('login-arranged')) return null;
    const art = root.querySelector('.signin-art');
    if (!art) return null;
    let hovered = '', selectedRole = 'user';
    const elements = nodes.map(node => {
      const element = document.createElement('div');element.className = 'network-orbit-node';element.dataset.networkNode = node.key;
      // Physical coordinates keep each card centered on its canvas endpoint in both directions.
      element.style.left = `${node.x * 100}%`;element.style.top = `${node.y * 100}%`;element.style.transform = 'translate(-50%, -50%)';element.style.setProperty('--node-rgb', node.rgb.join(','));
      element.innerHTML = `<span class="network-node-icon">${NX.ic(node.icon)}</span>`;
      const label = document.createElement('span');label.className = 'network-node-label';label.textContent = NX.i18n.t(node.label);element.append(label);art.append(element);
      return element;
    });
    root.classList.add('has-workday-network');
    if (!options.reduced && matchMedia('(hover:hover) and (pointer:fine)').matches) {
      root.addEventListener('pointermove', event => {
        const bounds = root.getBoundingClientRect();
        root.style.setProperty('--network-x', `${((event.clientX - bounds.left) / bounds.width - .5) * 7}px`);
        root.style.setProperty('--network-y', `${((event.clientY - bounds.top) / bounds.height - .5) * 5}px`);
        hovered = event.target.closest('[data-network-node]')?.dataset.networkNode || '';
      });
      root.addEventListener('pointerleave', () => { hovered = '';root.style.setProperty('--network-x','0px');root.style.setProperty('--network-y','0px'); });
    }
    function setRole(role) {
      selectedRole = role;
      elements.forEach((element, i) => element.classList.toggle('is-current', belongs(nodes[i].key, role)));
    }
    const color = (rgb, opacity) => `rgba(${rgb.join(',')},${opacity})`;
    function point(a, b, c, d, p) {
      const q = 1 - p;
      return { x:q*q*q*a.x+3*q*q*p*b.x+3*q*p*p*c.x+p*p*p*d.x, y:q*q*q*a.y+3*q*q*p*b.y+3*q*p*p*c.y+p*p*p*d.y };
    }
    function draw(ctx, width, height, now, role, light, accent) {
      const time = options.reduced ? 0 : now / 1000, center = {x:width*.5,y:height*.5};
      const radius = Math.min(width*.24,height*.37);
      ctx.save();
      const glow = ctx.createRadialGradient(center.x,center.y,5,center.x,center.y,radius*1.6);
      glow.addColorStop(0,color(accent,light? .10:.19));glow.addColorStop(1,color(accent,0));
      ctx.fillStyle=glow;ctx.fillRect(0,0,width,height);
      // Two slow rings add depth behind the central logo.
      for(let i=0;i<2;i++) {
        ctx.save();ctx.translate(center.x,center.y);ctx.rotate(i ? -.35 : .38);
        ctx.beginPath();ctx.ellipse(0,0,radius*(i? .82:1),radius*.45,0,0,Math.PI*2);
        ctx.strokeStyle=color(accent,light? .14:.12);ctx.lineWidth=1;ctx.stroke();
        ctx.beginPath();ctx.ellipse(0,0,radius*(i? .82:1),radius*.45,0,time*.08+i*2.4,time*.08+i*2.4+.6);
        ctx.strokeStyle=color(accent,light? .55:.6);ctx.lineWidth=1.7;ctx.stroke();ctx.restore();
      }
      nodes.forEach((node,index) => {
        const active=belongs(node.key,role),highlight=active||hovered===node.key,rgb=active&&role==='admin'?accent:light?node.light:node.rgb;
        const end={x:width*node.x,y:height*node.y},dx=end.x-center.x,dy=end.y-center.y;
        const bend=index%2===0?-.12:.12;
        const b={x:center.x+dx*.35-dy*bend,y:center.y+dy*.35+dx*bend},c={x:center.x+dx*.78-dy*bend,y:center.y+dy*.78+dx*bend};
        ctx.beginPath();ctx.moveTo(center.x,center.y);ctx.bezierCurveTo(b.x,b.y,c.x,c.y,end.x,end.y);
        const gradient=ctx.createLinearGradient(center.x,center.y,end.x,end.y);
        gradient.addColorStop(0,color(rgb,light? .25:.18));gradient.addColorStop(1,color(rgb,highlight? .65:light? .27:.24));
        ctx.strokeStyle=gradient;ctx.lineWidth=highlight?1.7:1.1;ctx.stroke();
        // Light signals flow toward the hub; no blinking or random motion.
        for(let pulse=0;pulse<(highlight?2:1);pulse++) {
          const progress=options.reduced? .52:(time*.055+index*.21+pulse*.5)%1;
          if(!options.reduced){
            ctx.beginPath();for(let step=0;step<=12;step++){const p=point(end,c,b,center,Math.max(0,progress-.1)+Math.min(.1,progress)*step/12);if(step===0)ctx.moveTo(p.x,p.y);else ctx.lineTo(p.x,p.y);}
            ctx.strokeStyle=color(rgb,highlight? .7:.4);ctx.lineWidth=highlight?2:1.5;ctx.shadowColor=color(rgb,.5);ctx.shadowBlur=highlight?9:3;ctx.stroke();
          }
          const p=point(end,c,b,center,progress);ctx.beginPath();ctx.arc(p.x,p.y,highlight?2.4:1.7,0,Math.PI*2);
          ctx.fillStyle=color(rgb,light? .9:.95);ctx.fill();ctx.shadowBlur=0;
        }
        ctx.beginPath();ctx.arc(end.x,end.y,highlight?4:3,0,Math.PI*2);ctx.strokeStyle=color(rgb,.4);ctx.lineWidth=1;ctx.stroke();
      });
      ctx.restore();
    }
    setRole(selectedRole);
    return {draw,setRole};
  }
  (window.NX=window.NX||{}).LoginNetwork={create};
})();
