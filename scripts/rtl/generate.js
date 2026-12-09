/* Generate mirrored stylesheets for Arabic. Run: node scripts/rtl/generate.js */
const fs = require('node:fs');
const path = require('node:path');

const swapSides = value => value.replace(/left|right/g, side => side === 'left' ? 'right' : 'left');

function splitOutside(value, separator = ' ') {
  const parts = [];
  let depth = 0, current = '';
  for (const character of value) {
    if (character === '(') depth++;
    if (character === ')') depth--;
    if (character === separator && depth === 0) {
      if (current) parts.push(current);
      current = '';
    } else current += character;
  }
  if (current) parts.push(current);
  return parts;
}

function negate(value) {
  value = value.trim();
  if (['0', '0px', '0%', '0rem', '0em', 'auto'].includes(value)) return value;
  if (/^(calc|var)\(/.test(value)) return 'calc(-1 * ' + value + ')';
  if (value.startsWith('-')) return value.slice(1);
  return '-' + value.replace(/^\+/, '');
}

function mirrorRadius(value) {
  if (value.includes('/')) return value;
  let parts = splitOutside(value);
  if (parts.length === 1) return value;
  if (parts.length === 2) parts = [parts[0], parts[1], parts[0], parts[1]];
  if (parts.length === 3) parts = [parts[0], parts[1], parts[2], parts[1]];
  return [parts[1], parts[0], parts[3], parts[2]].join(' ');
}

function mirrorShadow(value) {
  return splitOutside(value, ',').map(shadow => {
    const parts = splitOutside(shadow.trim());
    const index = parts.findIndex(part => /^[-+]?[\d.]+(px|rem|em)?$/.test(part));
    if (index >= 0) parts[index] = negate(parts[index]);
    return parts.join(' ');
  }).join(', ');
}

function mirrorTransform(value) {
  return value.replace(/(translateX|translate3d|translate)\(([^()]*(?:\([^()]*\)[^()]*)*)\)/g,
    (_, name, args) => {
      const parts = splitOutside(args, ',').map(part => part.trim());
      parts[0] = negate(parts[0]);
      return name + '(' + parts.join(', ') + ')';
    });
}

function mirrorGradient(value) {
  return value.replace(/((?:repeating-)?linear-gradient)\(([^()]*(?:\([^()]*\)[^()]*)*)\)/g,
    (_, name, inner) => {
      inner = inner.replace(/^(\s*)(to\s+[a-z ]+|-?[\d.]+deg)(\s*,)/, (_, space, direction, comma) => {
        const flipped = direction.startsWith('to') ? swapSides(direction) : ((360 - parseFloat(direction)) % 360 + 360) % 360 + 'deg';
        return space + flipped + comma;
      });
      return name + '(' + inner + ')';
    });
}

function mirrorDeclaration(property, value) {
  const low = property.toLowerCase();
  if (low.startsWith('--')) return [property, value];
  const important = /!\s*important\s*$/.test(value) ? ' !important' : '';
  value = value.replace(/!\s*important\s*$/, '').trimEnd();
  let mirrored = property;
  if (/(^|-)(left|right)(-|$)/.test(low) && !['text-align', 'float', 'clear'].includes(low)) mirrored = swapSides(property);
  if (['text-align', 'text-align-last', 'float', 'clear'].includes(low)) value = swapSides(value);
  else if (/^(margin|padding|border-width|border-color|border-style|inset|scroll-margin|scroll-padding)$/.test(low)) {
    const parts = splitOutside(value);
    if (parts.length === 4) value = [parts[0], parts[3], parts[2], parts[1]].join(' ');
  } else if (low === 'border-radius') value = mirrorRadius(value);
  else if (low === 'box-shadow') value = mirrorShadow(value);
  else if (['transform-origin', 'perspective-origin', 'background-position', 'object-position', 'mask-position', '-webkit-mask-position'].includes(low)) value = swapSides(value);
  else if (low === 'transform') value = mirrorTransform(value);
  else if (low === 'translate') {
    const parts = splitOutside(value);
    if (parts.length) parts[0] = negate(parts[0]);
    value = parts.join(' ');
  }
  if (/gradient/.test(value) && ['background', 'background-image', 'mask', 'mask-image', '-webkit-mask', '-webkit-mask-image'].includes(low)) value = mirrorGradient(value);
  if (low === 'cursor' && !/[ew]-resize/.test(value)) value = swapSides(value);
  return [mirrored, value + important];
}

function mirrorCss(css) {
  const saved = [];
  // Protect comments, URLs and quoted content before reading CSS declarations.
  const protectedCss = css.replace(/\/\*[\s\S]*?\*\/|url\([^)]*\)|"(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*'/g, value => {
    saved.push(value);
    return '\0' + (saved.length - 1) + '\0';
  });
  const mirrored = protectedCss.replace(/([a-zA-Z\-]+)(\s*:\s*)([^;{}]+?)(\s*(?:;|(?=\})))/g,
    (_, property, colon, value, end) => {
      const [key, result] = mirrorDeclaration(property, value);
      return key + colon + result + end;
    });
  return mirrored.replace(/\0(\d+)\0/g, (_, index) => saved[Number(index)]);
}

if (require.main === module) {
  const root = path.resolve(__dirname, '../..');
  for (const directory of ['wwwroot/shared/css', 'wwwroot/shared/components', 'wwwroot/css']) {
    for (const name of fs.readdirSync(path.join(root, directory)).sort()) {
      if (!name.endsWith('.css') || name.endsWith('.rtl.css') || name === 'rtl-extra.css') continue;
      const source = path.join(root, directory, name);
      const target = source.replace(/\.css$/, '.rtl.css');
      fs.writeFileSync(target, '/* generated by scripts/rtl/generate.js */\n' + mirrorCss(fs.readFileSync(source, 'utf8')));
      console.log('Wrote ' + path.relative(root, target));
    }
  }
}
module.exports = { mirrorCss };
