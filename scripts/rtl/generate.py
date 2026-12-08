#!/usr/bin/env python3
"""NEXUS — builds the right-to-left copy of every stylesheet (x.css -> x.rtl.css).
Run from the project root:  python scripts/rtl/generate.py
It mirrors left/right in properties and values (margins, paddings, borders, radii, offsets, shadows,
translateX, gradients, text-align, float...). The language switcher swaps the stylesheets when Arabic is on.
Re-run it after editing any CSS file."""
import re, glob, os, sys

def swap_lr(s):
    return re.sub(r'left|right', lambda m: 'right' if m.group(0) == 'left' else 'left', s)

def split_top(v):
    parts, depth, cur = [], 0, ''
    for ch in v:
        if ch == '(': depth += 1
        if ch == ')': depth -= 1
        if ch == ' ' and depth == 0:
            if cur: parts.append(cur); cur = ''
        else: cur += ch
    if cur: parts.append(cur)
    return parts

def neg(x):
    x = x.strip()
    if x in ('0', '0px', '0%', '0rem', '0em', 'auto'): return x
    if x.startswith('calc('): return 'calc(-1 * ' + x + ')'
    if x.startswith('var('): return 'calc(-1 * ' + x + ')'
    if x.startswith('-'): return x[1:]
    if x.startswith('+'): return '-' + x[1:]
    return '-' + x

def flip4(v):
    p = split_top(v)
    if len(p) == 4: return ' '.join([p[0], p[3], p[2], p[1]])
    return v

def flip_radius(v):
    if '/' in v: return v
    p = split_top(v)
    if len(p) == 1: return v
    if len(p) == 2: p = [p[0], p[1], p[0], p[1]]
    if len(p) == 3: p = [p[0], p[1], p[2], p[1]]
    tl, tr, br, bl = p
    return ' '.join([tr, tl, bl, br])

def flip_shadow(v):
    out = []
    depth, cur = 0, ''
    for ch in v:
        if ch == '(': depth += 1
        if ch == ')': depth -= 1
        if ch == ',' and depth == 0: out.append(cur); cur = ''
        else: cur += ch
    out.append(cur)
    res = []
    for sh in out:
        toks = split_top(sh.strip())
        done = False
        for i, t in enumerate(toks):
            if not done and re.match(r'^[-+]?[\d.]+(px|rem|em)?$', t) :
                toks[i] = neg(t) if t not in ('0',) else t
                done = True
        res.append(' '.join(toks))
    return ', '.join(res)

def flip_transform(v):
    def tx(m):
        name, args = m.group(1), m.group(2)
        a = [x.strip() for x in re.split(r',(?![^(]*\))', args)]
        if name == 'translateX': a[0] = neg(a[0])
        elif name in ('translate', 'translate3d'): a[0] = neg(a[0])
        return f'{name}({", ".join(a)})'
    return re.sub(r'(translateX|translate3d|translate)\(([^()]*(?:\([^()]*\)[^()]*)*)\)', tx, v)

def flip_gradient(v):
    def g(m):
        inner = m.group(2)
        lead = re.match(r'\s*(to\s+[a-z ]+|-?[\d.]+deg)\s*,', inner)
        if lead:
            l = lead.group(1)
            if l.startswith('to'): nl = swap_lr(l)
            else: nl = f'{(360 - float(l[:-3])) % 360:g}deg'
            inner = nl + inner[lead.end(1):]
        return m.group(1) + '(' + inner + ')'
    return re.sub(r'((?:repeating-)?linear-gradient)\(([^()]*(?:\([^()]*\)[^()]*)*)\)', g, v)

def flip_decl(prop, val):
    p = prop.strip()
    low = p.lower()
    v = val
    if low.startswith('--'):
        return p, v
    imp = ''
    if re.search(r'!\s*important\s*$', v):
        imp = ' !important'; v = re.sub(r'!\s*important\s*$', '', v).rstrip()
    np = p
    if re.search(r'(^|-)(left|right)(-|$)', low) and low not in ('text-align', 'float', 'clear'):
        np = swap_lr(p)
    if low in ('text-align', 'float', 'clear', 'text-align-last'):
        v = swap_lr(v)
    elif re.fullmatch(r'(margin|padding|border-width|border-color|border-style|inset|scroll-margin|scroll-padding)', low):
        v = flip4(v)
    elif low == 'border-radius':
        v = flip_radius(v)
    elif low in ('box-shadow',):
        v = flip_shadow(v)
    elif low in ('transform-origin', 'perspective-origin', 'background-position', 'object-position', 'mask-position', '-webkit-mask-position'):
        v = swap_lr(v)
    elif low == 'transform':
        v = flip_transform(v)
    elif low == 'translate':
        parts = split_top(v)
        if parts: parts[0] = neg(parts[0]); v = ' '.join(parts)
    if re.search(r'gradient', v) and low in ('background', 'background-image', 'mask', 'mask-image', '-webkit-mask', '-webkit-mask-image'):
        v = flip_gradient(v)
    if low == 'cursor': v = swap_lr(v) if re.search(r'[ew]-resize', v) is None else v
    return np, v + imp

DECL = re.compile(r'([a-zA-Z\-]+)(\s*:\s*)([^;{}]+?)(\s*(?:;|(?=\})))')

def process(css):
    # protect url(...) and strings so their ; : { } never confuse the declaration matcher
    keep = []
    def stash(m):
        keep.append(m.group(0)); return f'\x00{len(keep)-1}\x00'
    css2 = re.sub(r'url\([^)]*\)|"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])*\'', stash, css)
    def decl(m):
        prop, colon, val, end = m.groups()
        # skip things that are selectors (pseudo classes) — they never end with ; or } directly, but guard anyway
        np, nv = flip_decl(prop, val)
        return f'{np}{colon}{nv}{end}'
    out = DECL.sub(decl, css2)
    return re.sub(r'\x00(\d+)\x00', lambda m: keep[int(m.group(1))], out)

def main():
    files = glob.glob('wwwroot/shared/css/*.css') + glob.glob('wwwroot/shared/components/*.css') + glob.glob('wwwroot/css/*.css')
    files = [f for f in files if not f.endswith('.rtl.css') and not f.endswith('rtl-extra.css')]
    for f in sorted(files):
        src = open(f, encoding='utf-8').read()
        out = process(src)
        dst = f[:-4] + '.rtl.css'
        open(dst, 'w', encoding='utf-8').write('/* generated by scripts/rtl/generate.py — do not edit */\n' + out)
        print('wrote', dst)

if __name__ == '__main__':
    os.chdir(os.path.join(os.path.dirname(__file__), '..', '..'))
    main()
