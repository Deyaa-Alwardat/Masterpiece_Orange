/* A fixed acrylic sculpture and four independently lit wall projections. */
(() => {
  const roles = ['user', 'expert', 'owner', 'company'];
  const colors = ['#36cfe4', '#8162df', '#eaaa48', '#e56499'];

  function canvas(parent, className) {
    const surface = document.createElement('canvas');
    surface.className = className;
    surface.width = 1120;
    surface.height = 840;
    parent.append(surface);
    const ctx = surface.getContext('2d');
    ctx.scale(2, 2);
    return ctx;
  }

  function figure(ctx, x, y, size) {
    ctx.save();
    ctx.translate(x, y);
    ctx.scale(size, size);
    ctx.beginPath();
    ctx.arc(0, -30, 8, 0, Math.PI * 2);
    ctx.fill();
    ctx.fill(new Path2D('M-12 7 Q-14 -19 -6 -19 Q0 -22 6 -19 Q14 -18 13 7 L9 7 L7 31 H2 L0 10 L-2 31 H-8 L-10 7Z'));
    ctx.restore();
  }

  function projection(ctx, role) {
    ctx.translate(371, 173);
    ctx.transform(1, -.16, .12, 1, 0, 0);
    ctx.fillStyle = ctx.strokeStyle = '#52405c';
    ctx.lineWidth = 4;
    if (role === 'user') {
      ctx.strokeRect(-28, -54, 51, 87);
      ctx.fill(new Path2D('M-28 -54 L-48 -44 V43 L-28 33Z'));
      figure(ctx, 0, 10, .74);
    } else if (role === 'owner') {
      ctx.strokeRect(-51, -37, 100, 72);
      ctx.stroke(new Path2D('M-11 -37 V-5 H15 M30 -5 H49 M-11 35 V13 M-51 2 H-27'));
      [[-44,-30],[-44,13],[23,12]].forEach(([x,y]) => ctx.fillRect(x,y,17,9));
    } else if (role === 'company') {
      figure(ctx, -29, 5, .79);
      figure(ctx, 29, 5, .79);
      figure(ctx, 0, 2, 1);
    } else {
      figure(ctx, -26, 9, .78);
      figure(ctx, 25, 9, .78);
      ctx.fill(new Path2D('M-12 -46 H21 Q27 -46 27 -40 V-32 Q27 -27 21 -27 H4 L-4 -20 V-27 H-12 Q-18 -27 -18 -33 V-40 Q-18 -46 -12 -46Z'));
    }
  }

  function sculpture(ctx) {
    ctx.save();
    ctx.translate(225, 330);
    ctx.scale(1, .15);
    const shade = ctx.createRadialGradient(0,0,2,0,0,143);
    shade.addColorStop(0,'#37204866');
    shade.addColorStop(1,'#37204800');
    ctx.fillStyle = shade;
    ctx.fillRect(-145,-145,290,290);
    ctx.restore();
    // Polished parallel arches, each with a bevel, translucent face and refracted edge.
    colors.forEach((color, i) => {
      ctx.save();
      ctx.translate(126 + 23*i, 312 - 3*i);
      ctx.transform(1, .15, 0, 1, 0, 0);
      const arch = new Path2D('M0 0 V-96 C0 -189 110 -199 110 -105 V0 H88 V-105 C88 -165 22 -157 22 -96 V0 Z');
      ctx.translate(7,-5);
      ctx.fillStyle = color+'b0';
      ctx.fill(arch);
      ctx.translate(-7,5);
      const glass = ctx.createLinearGradient(0,-155,97,-20);
      [[0,'#ffffffc0'],[.14,color+'ba'],[.37,'#ffffff66'],[.68,color+'75'],[1,color+'ce']].forEach(([p,c])=>glass.addColorStop(p,c));
      ctx.fillStyle = glass;
      ctx.fill(arch);
      ctx.strokeStyle = '#fff9';
      ctx.lineWidth = 1.3;
      ctx.stroke(arch);
      ctx.restore();
    });
  }

  function create(root) {
    const art = root.querySelector('.optics');
    const layers = new Map();
    for (const role of roles) {
      const ctx = canvas(art, 'projection');
      projection(ctx, role);
      layers.set(role, ctx.canvas);
    }
    sculpture(canvas(art, 'sculpture'));
    return { setRole(role) {
      for (const [key, surface] of layers) surface.classList.toggle('lit', key === role);
      art.style.setProperty('--light-x', (65 + 5 * roles.indexOf(role)) + '%');
    }};
  }
  (window.NX ||= {}).RegisterScene = {create};
})();
