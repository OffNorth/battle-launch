"""
Fabrique les habitants réalistes à partir des données MakeHuman (CC0) : corps, têtes, vêtements, chaussures, coiffures, yeux.
Usage : python3 people.py <dossier MakeHuman « system assets »> <dossier « data » de MPFB> <dossier assets du jeu> [mesh|tex|swim|more] [dossier des « asset packs » ouverts]
Les étapes « swim » et « more » ajoutent leurs modèles au people.bin existant ; « tex » a besoin des paquets pour refaire toute la planche.
Produit people.bin (maillages allégés, avec niveaux de détail), people_color.jpg et people_normal.jpg (planches de matières).
"""
import ctypes, os, struct, sys
import numpy as np
from PIL import Image
import meshoptimizer as mo
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mh import Clo, Obj, rig, target
from meshoptimizer.simplifier import lib as _lib
_p, _n = ctypes.c_void_p, ctypes.c_size_t
_lib.meshopt_simplifyWithAttributes.argtypes = [_p, _p, _n, _p, _n, _n, _p, _n, _p, _n, _p, _n, ctypes.c_float, ctypes.c_uint, _p]

MH, DATA, OUT = sys.argv[1:4]; STEP = (sys.argv + [''])[4]; PACKS = (sys.argv + [''] * 2)[5]; TEX, GEO = STEP not in ('mesh', 'swim', 'more'), STEP != 'tex'; T = DATA + '/targets/'; L = 1024
BONES = ['hips', 'spine', 'chest', 'neck', 'head', 'clavL', 'armL', 'foreL', 'handL', 'clavR', 'armR', 'foreR', 'handR', 'thighL', 'shinL', 'footL', 'toeL', 'thighR', 'shinR', 'footR', 'toeR']
JOINT = ['pelvis', 'spine-4', 'spine-2', 'neck', 'head', 'l-clavicle', 'l-shoulder', 'l-elbow', 'l-hand', 'r-clavicle', 'r-shoulder', 'r-elbow', 'r-hand', 'l-upper-leg', 'l-knee', 'l-ankle', 'l-foot-1', 'r-upper-leg', 'r-knee', 'r-ankle', 'r-foot-1']


def rule(b):
    s = 5 if b.endswith('.L') else 9; t = 13 if b.endswith('.L') else 17; n = b.split('.')[0]
    if n in ('root', 'pelvis', 'spine05'): return 0
    if n in ('spine04', 'spine03'): return 1
    if n in ('spine02', 'spine01', 'breast'): return 2
    if n in ('neck01', 'neck02'): return 3
    if n in ('clavicle', 'shoulder01'): return s
    if n.startswith('upperarm'): return s + 1
    if n.startswith('lowerarm'): return s + 2
    if n.startswith(('wrist', 'finger', 'metacarpal')): return s + 3
    if n.startswith('upperleg'): return t
    if n.startswith('lowerleg'): return t + 1
    if n == 'foot': return t + 2
    if n.startswith('toe'): return t + 3
    return 4


base = Obj(DATA + '/3dobjs/base.obj'); G = {g: i for i, g in enumerate(base.groups)}
bodyF = base.f[base.fg == G['body']]; bodyT = base.ft[base.fg == G['body']]; W = rig(DATA + '/rigs/standard/weights.default.json', len(base.v), 21, rule)
cube = {g: np.unique(base.f[base.fg == G['joint-' + g]]) for g in set(JOINT) | {'l-eye', 'r-eye', 'l-foot-2', 'r-foot-2', 'head-2', 'l-hand-3', 'r-hand-3'} | {f'{s}-finger-{i}-{j}' for s in 'lr' for i in range(1, 6) for j in range(1, 5)}}
at = lambda V, g: V[cube[g]].mean(0)

# ---- Corps -----------------------------------------------------------------------------------------------------------
_t = {}
def add(V, name, k):
    if k == 0: return
    if name not in _t: _t[name] = target(T + name + '.target.gz')
    i, d = _t[name]; V[i] += d * k

def morph(sex, races, age=0.0, weight=0.0, muscle=0.0):
    """races : poids africain, asiatique, caucasien ; age 0 (jeune) à 1 (âgé) ; weight et muscle de -1 à 1."""
    V = base.v.copy()
    for a, ka in (('young', 1 - age), ('old', age)):
        for r, kr in zip(('african', 'asian', 'caucasian'), races): add(V, f'macrodetails/{r}-{sex}-{a}', ka * kr)
        for m, km in (('min', max(-muscle, 0)), ('average', 1 - abs(muscle)), ('max', max(muscle, 0))):
            for w, kw in (('min', max(-weight, 0)), ('average', 1 - abs(weight)), ('max', max(weight, 0))): add(V, f'macrodetails/universal-{sex}-{a}-{m}muscle-{w}weight', ka * km * kw)
    return V

def spin(p, o, axis, deg):
    a = np.radians(deg); axis = axis / np.linalg.norm(axis); q = p - o
    return o + q * np.cos(a) + np.cross(axis, q) * np.sin(a) + axis * (q @ axis)[:, None] * (1 - np.cos(a))

import json
FW = json.load(open(DATA + '/rigs/standard/weights.default.json'))['weights']
def relax(V):
    """Doigts légèrement repliés, comme une main au repos."""
    V = V.copy()
    for s, S in (('l', '.L'), ('r', '.R')):
        J = {(i, j): at(V, f'{s}-finger-{i}-{j}') for i in range(1, 6) for j in range(1, 5)}; along = J[3, 4] - J[3, 1]; across = J[2, 1] - J[5, 1]; palm = np.cross(along, across); hinge = np.cross(palm, along); sgn = 1
        # Le bon sens de pliage rapproche le bout du doigt de la paume : côté du pouce.
        if np.dot(np.cross(hinge, along), J[1, 4] - J[3, 1]) < 0: sgn = -1
        for i, angs in ((2, (20, 26, 16)), (3, (24, 30, 18)), (4, (28, 33, 20)), (5, (32, 34, 22)), (1, (6, 10, 14))):
            for j in (3, 2, 1):
                m = np.zeros(len(V)); [m.__setitem__(np.array([x for x, _ in FW[f'finger{i}-{q}{S}']], int), np.array([w for _, w in FW[f'finger{i}-{q}{S}']]) + m[np.array([x for x, _ in FW[f'finger{i}-{q}{S}']], int)]) for q in range(j, 4)]
                k = np.minimum(m, 1)[:, None]; h = hinge if i > 1 else along * .4 + hinge * .6; V = V * (1 - k) + spin(V, J[i, j], h * sgn, angs[j - 1]) * k
    return V

GEN = {s: relax(morph(s, (1 / 3, 1 / 3, 1 / 3))) for s in ('male', 'female')}
# Raccord tête / corps : la couture du cou garde la même forme pour toutes les variantes.
par = np.arange(len(base.t))
def root(x):
    while par[x] != x: par[x] = par[par[x]]; x = par[x]
    return x
for a in bodyT:
    r = root(a[0])
    for q in a[1:]: par[root(q)] = r
isl = np.array([root(i) for i in range(len(base.t))])[bodyT[:, 0]]; order = {i: n for n, i in enumerate(np.unique(isl))}
def kind(i):
    m = isl == i; u = base.t[bodyT[m]].reshape(-1, 2); c = (u.min(0) + u.max(0)) / 2; n = m.sum()
    return 'body' if n > 7000 else 'head' if n > 5000 else 'handR' if n > 3000 and c[0] < .55 else 'handL' if n > 3000 else ('footR' if c[0] < .2 else 'footL') if n > 2000 else 'mouth' if n > 700 else 'eyeR' if c[0] < .08 else 'eyeL'
part = np.array([kind(i) for i in np.unique(isl)])[[order[i] for i in isl]]
headF = np.isin(part, ('head', 'mouth', 'eyeL', 'eyeR')); ring = np.intersect1d(bodyF[headF], bodyF[~headF]); print('couture du cou :', len(ring), 'sommets')
def soft(x): x = np.clip(x, 0, 1); return x * x * (3 - 2 * x)
near = {s: np.sqrt(((GEN[s][:, None] - GEN[s][ring][None]) ** 2).sum(-1)).min(1) for s in GEN}
blend = {s: soft((near[s] - .03) / .75)[:, None] for s in GEN}
SKULL = {s: np.array([i for i in np.unique(bodyF[part == 'head']) if near[s][i] > .35]) for s in GEN}
_child = [1, 2, 3, 4, None, 6, 7, 8, None, 10, 11, 12, None, 14, 15, 16, None, 18, 19, 20, None]; _tip = {4: 'head-2', 8: 'l-hand-3', 12: 'r-hand-3', 16: 'l-foot-2', 20: 'r-foot-2'}
def settle(V, sex):
    """Ramène une variante de corps sur le squelette commun : seule la silhouette change, pas la longueur des os."""
    g = GEN[sex]; d = np.zeros_like(V)
    for b, j in enumerate(JOINT):
        c = JOINT[_child[b]] if _child[b] else _tip[b]; o, e = at(V, j), at(V, c); a = e - o; t = np.clip((V - o) @ a / (a @ a), 0, 1)[:, None]; d += W[:, b:b + 1] * ((1 - t) * (o - at(g, j)) + t * (e - at(g, c)))
    return V - d
def shape(sex, face=False, **k):
    """Corps ou tête d'une variante. Les têtes sont mises à la taille commune et gardent un même crâne : coiffures et chapeaux vont à tous."""
    V = relax(morph(sex, **k)); g = GEN[sex]
    if face:
        i = SKULL[sex]; a, b = V[i], g[i]; ca, cb = a.mean(0), b.mean(0); q = ((a - ca) * (b - cb)).sum() / ((a - ca) ** 2).sum(); V = (V - ca) * q + cb; ly = at(g, 'l-eye'); c = np.array([0, ly[1] + .2, ly[2] - .75])
        u = soft((g[:, 1] - ly[1] - .30 - np.clip(g[:, 2] - ly[2] + .5, -1.2, .6) * .42) / .30)[:, None]; V = V * (1 - u) + (c + (g - c) * .985) * u
    else: V = settle(V, sex)
    return g + (V - g) * blend[sex]

# ---- Mise à l'échelle : mètres, repère Godot (avant = -z), 1,80 m de haut comme les modèles d'origine --------------------
shoeRef = Clo(MH + '/clothes/shoes05'); SC, DY = {}, {}
for s in GEN: lo = shoeRef.fit(GEN[s])[:, 1].min(); hi = GEN[s][np.unique(bodyF), 1].max(); SC[s] = 1.795 / (hi - lo); DY[s] = -lo
def world(P, s): Q = np.empty_like(P); Q[:, 0] = -P[:, 0] * SC[s]; Q[:, 1] = (P[:, 1] + DY[s]) * SC[s]; Q[:, 2] = -P[:, 2] * SC[s]; return Q

# ---- Planches de matières -------------------------------------------------------------------------------------------
COLS, ROWS = 8, 8; sheet = np.zeros((ROWS * L, COLS * L, 3), np.uint8); NC, NR = 4, 4; nsheet = np.zeros((NR * L, NC * L, 3), np.uint8); nsheet[...] = (128, 128, 255)
lin = lambda c: np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
srgb = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.clip(c, 0, None) ** (1 / 2.4) - .055)
LATER = []  # (feuille, couche, calcul) : exécutés en parallèle à la fin
def put(layer, img): sheet[layer // COLS * L:(layer // COLS + 1) * L, layer % COLS * L:(layer % COLS + 1) * L] = img
def putn(layer, img): nsheet[layer // NC * L:(layer // NC + 1) * L, layer % NC * L:(layer % NC + 1) * L] = img
def pic(p, mode='RGB'): return Image.open(p).convert(mode)

# Peau : la tête prend la moitié de la planche, le reste du corps est réduit. (x, y, échelle) par morceau.
BOX = {'head': (.641, .149, .480, .010, 1.465), 'body': (.009, .138, .004, .468, .625), 'handR': (.361, .012, .004, .275, .95), 'handL': (.570, .011, .200, .275, .95), 'footR': (.023, .010, .004, .165, .62), 'footL': (.198, .010, .115, .165, .62), 'mouth': (.758, .012, .230, .165, .75), 'eyeR': (.012, .547, .004, .060, 1.0), 'eyeL': (.086, .547, .080, .060, 1.0)}
def skinuv(t, k): x, y, X, Y, s = BOX[k]; return np.stack([(t[:, 0] - x) * s + X, (t[:, 1] - y) * s + Y], 1)
def skinmap(im):
    """Redistribue l'image d'origine selon BOX. Les morceaux sont posés du moins au plus important."""
    n = im.size[0]; res = Image.new('RGB', (L, L), tuple(int(x) for x in np.asarray(im.resize((64, 64))).reshape(-1, 3).mean(0)))
    cover = coverage()
    for k in ('eyeR', 'eyeL', 'mouth', 'footR', 'footL', 'handR', 'handL', 'body', 'head'):
        x, y, X, Y, s = BOX[k]; w, h = EXT[k]; pad = .006; w += pad * 2; h += pad * 2; x -= pad; y -= pad; X -= pad * s; Y -= pad * s
        src = im.crop((int(x * n), int((1 - y - h) * n), int((x + w) * n), int((1 - y) * n))).resize((round(w * s * L), round(h * s * L)), Image.LANCZOS); m = cover[k].crop((0, 0, L, L)); full = Image.new('RGB', (L, L)); full.paste(src, (round(X * L), round((1 - Y - h * s) * L))); res.paste(full, mask=m)
    return res
EXT = {}
for k in BOX: u = base.t[bodyT[part == k]].reshape(-1, 2); EXT[k] = tuple(u.max(0) - (BOX[k][0], BOX[k][1]))
from PIL import ImageDraw, ImageFilter
_cov = {}
def coverage():
    if not _cov:
        for k in BOX:
            m = Image.new('L', (L, L)); d = ImageDraw.Draw(m)
            for t in bodyT[part == k]: d.polygon([(float(x) * L, (1 - float(y)) * L) for x, y in skinuv(base.t[t], k)], fill=255)
            _cov[k] = m.filter(ImageFilter.MaxFilter(9))
    return _cov
RACES, AGES = ('african', 'asian', 'caucasian'), ('young', 'middleage', 'old'); SKIN = {}; tones = []
LUM = np.array((.2126, .7152, .0722))
def flesh(y): t = np.clip(y / .45, 0, 1); return np.array((1.62, .87, .56)) * (1 - t) + np.array((1.36, .92, .69)) * t
def tan(im, m):
    a = lin(np.asarray(im).astype(np.float32) / 255); hue = flesh(m @ LUM); a = a * (hue * (m @ LUM) / m) ** .85; y = a @ LUM; a = y[..., None] * hue * .42 + a * .58
    return Image.fromarray((srgb(a) * 255 + .5).clip(0, 255).astype(np.uint8))
def skinlayer(race, sex, age): return RACES.index(race) * 6 + (3 if sex == 'male' else 0) + AGES.index(age)
for r in RACES:
    for s in ('female', 'male'):
        for a in AGES:
            d = f'{MH}/skins/{a}_{r}_{s}'; f = [x for x in sorted(os.listdir(d)) if 'diffuse' in x][0]; im = pic(d + '/' + f); q = im.size[0]; face_ = lambda i: lin(np.asarray(i.crop((int(.859 * q), int(.462 * q), int(.941 * q), int(.571 * q)))).astype(float) / 255).reshape(-1, 3).mean(0); m0 = face_(im); tones.append(face_(tan(im, m0)))
            if TEX: LATER.append((put, skinlayer(r, s, a), lambda im=im, m0=m0: np.asarray(skinmap(tan(im, m0)))))
print('teintes de peau :', len(tones))

# Tissus : ramenés à des nuances neutres (à multiplier par la teinte choisie) ; les logos et liserés sont remplacés par le tissu voisin.
def clean(a, bad):
    m = np.asarray(Image.fromarray((bad * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(3)).filter(ImageFilter.MaxFilter(33))) > 0; out = a.copy(); left = m.copy()
    for dx, dy in ((0, -210), (0, -260), (0, -330), (0, -420), (90, 0), (-90, 0), (0, 90), (180, 0), (-180, 0), (0, 180), (300, 0), (-300, 0)):
        src = np.roll(a, (dy, dx), (0, 1)); ok = left & ~np.roll(m, (dy, dx), (0, 1)); out[ok] = src[ok]; left &= ~ok
    return out
def neutral(a, mask, pct=60, power=.8, top=1.9):
    lum = lin(a) @ (.2126, .7152, .0722); ref = np.percentile(lum[mask], pct); return np.clip((lum / max(ref, 1e-3)) ** power, .05, top) * .25
CLOTHES = ['male_casualsuit01', 'male_casualsuit02', 'male_casualsuit03', 'male_casualsuit04', 'male_casualsuit05', 'male_elegantsuit01', 'male_worksuit01', 'female_casualsuit01', 'female_casualsuit02', 'female_elegantsuit01', 'female_sportsuit01']
CL0, HR0, SH0, MK = 18, 29, 39, 41; HAIRS = ['afro01', 'bob01', 'bob02', 'braid01', 'long01', 'ponytail01', 'short01', 'short02', 'short03', 'short04']
clo = {n: Clo(f'{MH}/clothes/{n}') for n in CLOTHES + [f'shoes0{i}' for i in range(1, 7)] + ['fedora01']}

def pieces(o):
    """Pièces de tissu d'un vêtement : îlots de sa texture."""
    p = np.arange(len(o.t))
    def r(x):
        while p[x] != x: p[x] = p[p[x]]; x = p[x]
        return x
    for a, b, c in o.ft: p[r(b)] = r(a); p[r(c)] = r(a)
    return np.array([r(i) for i in range(len(o.t))])[o.ft[:, 0]]
def raster(o, sel, n):
    m = Image.new('L', (n, n)); d = ImageDraw.Draw(m)
    for t in o.ft[sel]: d.polygon([(float(x) * n, (1 - float(y)) * n) for x, y in o.t[t]], fill=255)
    return np.asarray(m.filter(ImageFilter.MaxFilter(5))) > 0

REGION = {}  # par vêtement : 1 haut teinté, 2 bas teinté, 3 couleur d'origine, 4 chaussures
for n in CLOTHES:
    c = clo[n]; o = c.obj; V = c.fit(GEN['male' if n[0] == 'm' else 'female']); w = c.weights(W); leg = w[:, [0, 13, 14, 17, 18]].sum(1); foot = w[:, [15, 16, 19, 20]].sum(1); comp = pieces(o); reg = np.zeros(len(o.f), int); y = V[:, 1]
    im = pic([f'{c.dir}/{x}' for x in os.listdir(c.dir) if 'diffuse' in x][0]); a = np.asarray(im).astype(float) / 255; N = im.size[0]
    for k in np.unique(comp):
        m = comp == k; v = np.unique(o.f[m]); lf, ft, hi = leg[v].mean(), foot[v].mean(), y[v].max(); reg[m] = 4 if ft > .5 and hi < -6 else 2 if lf > .5 else 1
    uvc = o.t[o.ft].mean(1); px = a[np.clip(((1 - uvc[:, 1]) * N).astype(int), 0, N - 1), np.clip((uvc[:, 0] * N).astype(int), 0, N - 1)]; sat = px.max(1) - px.min(1); val = px.max(1)
    if n == 'male_worksuit01': reg[(sat < .1) & (val > .7)] = 3; reg[reg == 1] = 2
    if n == 'male_casualsuit05': reg[(px[:, 0] > px[:, 1] + .06) & (reg == 1)] = 3
    if n == 'male_elegantsuit01': reg[(uvc[:, 0] > .3) & (uvc[:, 0] < .5) & (uvc[:, 1] > .5) & ((val > .35) | (px[:, 2] > px[:, 0] + .05))] = 3
    REGION[n] = reg; print(n, 'pièces', len(np.unique(comp)), 'zones', {k: int((reg == k).sum()) for k in range(1, 5)})
    if not TEX: continue
    def cloth(n=n, c=c, o=o, reg=reg, a=a, N=N):
        out = lin(a).copy(); blue = (a[..., 0] > a[..., 2] * .8) | (a.max(-1) - a.min(-1) < .16)
        for k in (1, 2, 4):
            if not (reg == k).any(): continue
            m = raster(o, reg == k, N); q = a
            if k == 1 and n in ('male_casualsuit02', 'male_casualsuit04', 'female_casualsuit01', 'female_casualsuit02', 'female_sportsuit01'): q = clean(a, blue & m)
            stripes = n in ('male_casualsuit03', 'female_elegantsuit01') and k == 1; v = neutral(q, m, 88 if stripes else 60, .42 if stripes else .75, 1.7); out[m] = v[m][:, None]
        fill = np.any(np.stack([raster(o, reg == k, N) for k in (1, 2, 3, 4) if (reg == k).any()]), 0); out[~fill] = out[fill].mean(0)
        img = np.asarray(Image.fromarray((srgb(out) * 255 + .5).clip(0, 255).astype(np.uint8)).resize((L, L), Image.LANCZOS))
        nm = [x for x in os.listdir(c.dir) if 'normal' in x]; ao = [x for x in os.listdir(c.dir) if x.endswith('_ao.png')]; z = np.zeros((L, L, 3), np.uint8); z[...] = (128, 128, 255)
        if nm: z[..., :2] = np.asarray(pic(f'{c.dir}/{nm[0]}').resize((L, L), Image.LANCZOS))[..., :2]
        if ao: z[..., 2] = np.asarray(pic(f'{c.dir}/{ao[0]}', 'L').resize((L, L), Image.LANCZOS))
        return img, z
    LATER.append((lambda k, r: (put(CL0 + k, r[0]), putn(k, r[1])), CLOTHES.index(n), cloth))

# Chaussures, chapeau et yeux : quatre images par couche.
QUAD = {n: (SH0 + i // 4, i % 4) for i, n in enumerate(['shoes01', 'shoes02', 'shoes03', 'shoes04', 'shoes05', 'shoes06', 'fedora01', 'eyes'])}
def quad(img, layer, q, sub=2, dest=None): n = L // sub; x, y = q % sub * n, q // sub * n; (sheet if dest is None else dest)[layer // COLS * L + y:layer // COLS * L + y + n, layer % COLS * L + x:layer % COLS * L + x + n] = np.asarray(img.resize((n, n), Image.LANCZOS))
for n, (lay, q) in QUAD.items() if TEX else ():
    if n == 'eyes':
        for i, c in enumerate(('brown', 'brownlight', 'blue', 'green')):
            e = pic(f'{MH}/eyes/materials/{c}_eye.png').resize((256, 256), Image.LANCZOS); x, y = q % 2 * 512 + i % 2 * 256, q // 2 * 512 + i // 2 * 256; sheet[lay // COLS * L + y:lay // COLS * L + y + 256, lay % COLS * L + x:lay % COLS * L + x + 256] = np.asarray(e)
        continue
    c = clo[n]; im = pic([f'{c.dir}/{x}' for x in os.listdir(c.dir) if 'diffuse' in x][0]); a = np.asarray(im).astype(float) / 255; m = raster(c.obj, np.ones(len(c.obj.f), bool), im.size[0]); v = neutral(a, m, 65, .8, 1.8); sat = a.max(-1) - a.min(-1); col = lin(a); mix = np.repeat(v[..., None], 3, -1)
    quad(Image.fromarray((srgb(mix) * 255).clip(0, 255).astype(np.uint8)), lay, q)
# Cheveux : rouge = nuance, vert = transparence.
hair = {n: Clo(f'{MH}/hair/{n}') for n in HAIRS}
for n, c in hair.items() if TEX else ():
    im = Image.open([f'{c.dir}/{x}' for x in os.listdir(c.dir) if 'diffuse' in x][0]).convert('RGBA'); a = np.asarray(im).astype(float) / 255; al = a[..., 3]; lum = lin(a[..., :3]) @ (.2126, .7152, .0722); ref = np.percentile(lum[al > .6], 70); v = np.clip((lum / ref) ** .7, .08, 2.2) * .4
    v = np.where(al > .15, v, .4 * .7); z = srgb(np.stack([v, al, v], -1)); put(HR0 + HAIRS.index(n), np.asarray(Image.fromarray((z * 255).clip(0, 255).astype(np.uint8)).resize((L, L), Image.LANCZOS)))
def masks():
    # Masques du visage, communs à toutes les peaux : sourcils, barbe, crâne.
    mask = np.zeros((L, L, 3)); vuv = {}
    for t, f in zip(bodyT[part == 'head'], bodyF[part == 'head']):
        for i, j in zip(t, f): vuv[j] = skinuv(base.t[i][None], 'head')[0]
    g = GEN['male']; HV = np.array(sorted(vuv)); hp = g[HV]; eye = at(g, 'l-eye'); mouth = g[HV][:, :]; ly = eye[1]
    def paint(val, ch):
        m = Image.new('F', (L, L)); d = ImageDraw.Draw(m); look = dict(zip(HV, val))
        for t, f in zip(bodyT[part == 'head'], bodyF[part == 'head']): d.polygon([(float(x) * L, (1 - float(y)) * L) for x, y in skinuv(base.t[t], 'head')], fill=float(np.mean([look[i] for i in f])))
        mask[..., ch] = np.asarray(Image.fromarray(np.asarray(m)).resize((L, L))); mask[..., ch] = np.asarray(Image.fromarray((mask[..., ch] * 255).clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(5))) / 255.
    print('œil', eye.round(2), 'tête', hp.min(0).round(2), hp.max(0).round(2))
    lip = target(T + 'expression/units/caucasian/mouth-open.target.gz'); chin = g[HV][np.argmin(np.where((np.abs(hp[:, 0]) < .1) & (hp[:, 2] > 1.0), hp[:, 1], 99))]; lips = np.array([0, ly - .72, 1.6])
    front = soft((hp[:, 2] - .15) / .5); under = soft((ly - .42 - hp[:, 1]) / .12); low = soft((hp[:, 1] - (chin[1] - .35)) / .2); mouthy = 1 - soft(1.35 - np.hypot(hp[:, 0] / .27, (hp[:, 1] - lips[1]) / .10)); side = soft((hp[:, 2] - .05 - soft((ly - .5 - hp[:, 1]) / .4) * -.1) / .3)
    paint(np.clip(front * under * low * mouthy * side, 0, 1), 1); paint(soft((hp[:, 1] - (ly + .55) - (hp[:, 2] - .4) * .35) / .18) * 1.0, 2)
    br = Clo(f'{MH}/eyebrows/eyebrow001'); bi = Image.open([f'{br.dir}/{x}' for x in os.listdir(br.dir) if x.endswith('.png') and 'thumb' not in x][0]).convert('RGBA'); ba = np.asarray(bi).astype(float)[..., 3] / 255; bu = np.array([sum(w * vuv.get(i, vuv[HV[0]]) for i, w in zip(I, ww)) for I, ww in zip(br.idx, br.w)]); acc = np.zeros((L, L))
    for t, f in zip(br.obj.ft, br.obj.f):
        P = bu[f] * (L, -L) + (0, L); Q = br.obj.t[t]; lo, hi = np.floor(P.min(0)).astype(int) - 1, np.ceil(P.max(0)).astype(int) + 2
        if (hi - lo).max() > 200 or (lo < 0).any(): continue
        X, Y = np.meshgrid(np.arange(lo[0], hi[0]) + .5, np.arange(lo[1], hi[1]) + .5); d = (P[1, 0] - P[0, 0]) * (P[2, 1] - P[0, 1]) - (P[2, 0] - P[0, 0]) * (P[1, 1] - P[0, 1])
        if abs(d) < 1e-6: continue
        a1 = ((X - P[0, 0]) * (P[2, 1] - P[0, 1]) - (P[2, 0] - P[0, 0]) * (Y - P[0, 1])) / d; a2 = ((P[1, 0] - P[0, 0]) * (Y - P[0, 1]) - (X - P[0, 0]) * (P[1, 1] - P[0, 1])) / d; ins = (a1 >= -.05) & (a2 >= -.05) & (a1 + a2 <= 1.05); u = Q[0] + a1[..., None] * (Q[1] - Q[0]) + a2[..., None] * (Q[2] - Q[0]); s = ba[np.clip(((1 - u[..., 1]) * ba.shape[0]).astype(int), 0, ba.shape[0] - 1), np.clip((u[..., 0] * ba.shape[1]).astype(int), 0, ba.shape[1] - 1)]
        ys, xs = slice(lo[1], hi[1]), slice(lo[0], hi[0]); acc[ys, xs] = np.maximum(acc[ys, xs], np.where(ins, s, 0))
    # Grain de poil : la barbe et le crâne rasé ne sont pas des aplats.
    g_ = np.random.default_rng(4).random((L, L)).astype(np.float32); g_ = (g_ + np.roll(g_, 1, 1) + np.roll(g_, 2, 1)) / 3; g_ = np.clip((g_ - .5) * 2.2 + .72, .25, 1.15); mask[..., 1] = np.clip(mask[..., 1] ** 1.3 * g_, 0, 1); mask[..., 2] = np.clip(mask[..., 2] * (g_ * .5 + .55), 0, 1)
    mask[..., 0] = np.asarray(Image.fromarray((acc * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(.8))) / 255.; put(MK, (srgb(mask) * 255).clip(0, 255).astype(np.uint8))

if TEX: masks()
def texture_job(i): return LATER[i][2]()
if TEX:
    from multiprocessing import get_context
    coverage()
    with get_context('fork').Pool(max(2, os.cpu_count() or 2)) as pool:
        for (f, k, _), r in zip(LATER, pool.imap(texture_job, range(len(LATER)))): f(k, r)

# ---- Maillages -------------------------------------------------------------------------------------------------------
def normals(P, F):
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); r = np.zeros_like(P); [np.add.at(r, F[:, i], n) for i in range(3)]; return r / np.maximum(np.linalg.norm(r, axis=1, keepdims=True), 1e-12)
class Mesh:
    def __init__(s, sex): s.sex = sex; s.parts = []
    def add(s, P, N, F, UV, FT, w, layer, region, ao=None, sway=None):
        """P, N : sommets en unités MakeHuman ; F / FT : triangles (position / texture) ; region : par triangle."""
        k = np.stack([F.ravel(), FT.ravel(), np.repeat(np.broadcast_to(region, len(F)), 3)], 1); u, inv = np.unique(k, axis=0, return_inverse=True); z = np.zeros(len(P))
        s.parts.append(dict(p=world(P[u[:, 0]], s.sex), n=N[u[:, 0]] * (-1, 1, -1), uv=np.clip(UV[u[:, 1]], 0, .9995) * (1, -1) + (0, 1), w=np.pad(w, ((0, 0), (0, 23 - w.shape[1])))[u[:, 0]], layer=np.full(len(u), layer), region=u[:, 2], ao=(np.ones(len(P)) if ao is None else ao)[u[:, 0]], sway=(z if sway is None else sway)[u[:, 0]], f=inv.reshape(-1, 3)))
    def bake(s, limit, lods=5, lock=None, loose=False):
        """Réunit les morceaux, allège à `limit` triangles, puis prépare les niveaux de détail."""
        o = 0; F = []
        for q in s.parts: F.append(q['f'] + o); o += len(q['p'])
        c = {k: np.concatenate([q[k] for q in s.parts]) for k in s.parts[0] if k != 'f'}; F = np.concatenate(F).astype(np.uint32).ravel(); c['uv'] = np.clip(c['uv'], 0, .9995)
        pos = np.ascontiguousarray(c['p'], np.float32); att = np.ascontiguousarray(np.concatenate([c['n'] * .5, c['uv'] * 1.5, c['region'][:, None] * 2.], 1), np.float32); aw = np.array([.15, .15, .15, .5, .5, 1] if loose else [.6, .6, .6, 1, 1, 1], np.float32); lk = np.zeros(len(pos), np.uint8) if lock is None else lock(c).astype(np.uint8)
        def simp(ix, n, err):
            d = np.zeros(len(ix), np.uint32); e = np.zeros(1, np.float32); k = mo.simplify_with_attributes(d, ix, pos, att, aw, vertex_lock=lk, target_index_count=int(n) * 3, target_error=err, options=mo.SIMPLIFY_ERROR_ABSOLUTE | (mo.SIMPLIFY_PRUNE if loose is True else 0), result_error=e); return d[:k].copy(), float(e[0])
        cur, e0 = (F, 0) if len(F) // 3 <= limit else simp(F, limit, .05 if loose else .02); out = [(0., cur)]
        for i in range(1, lods):
            nx, e = simp(cur, len(cur) // 3 * .5, .25)
            if len(nx) > len(cur) * .8 or len(nx) < 60: break
            out.append((max(e, out[-1][0] * 1.5, .0012 * 2 ** i), nx)); cur = nx
        use = np.unique(out[0][1]); re = np.zeros(len(pos), int); re[use] = np.arange(len(use)); s.v = {k: x[use] for k, x in c.items()}; s.lod = []
        for e, ix in out: r = re[ix].astype(np.uint32); d = np.zeros_like(r); mo.optimize_vertex_cache(d, r, len(r), len(use)); s.lod.append((e, d))
        return s

FN = {}
def face_target(n): i, d = target(T + 'expression/units/caucasian/' + n + '.target.gz'); z = np.zeros((len(base.v), 3)); z[i] = d; return z
LID = face_target('eye-left-closure') + face_target('eye-right-closure'); JAW = face_target('mouth-open'); eyes = Clo(f'{MH}/eyes/low-poly')
# Paupières : un os commun qui descend ; le poids suit l'amplitude de la fermeture. Mâchoire : rotation autour de l'articulation, devant l'oreille.
_l = np.linalg.norm(LID, axis=1); LIDW = np.clip(_l / np.percentile(_l[_l > _l.max() * .5], 80), 0, 1); LIDT = (LID * LIDW[:, None]).sum(0) / (LIDW ** 2).sum()
JAWP = at(GEN['male'], 'l-eye') * (0, 1, 1) + (0, -.42, -.85); _r = GEN['male'] - JAWP; _d = np.hypot(_r[:, 1], _r[:, 2]); _j = np.linalg.norm(JAW, axis=1); _k = np.argmax(_j); JAWW = np.clip(_j / np.maximum(_d, .2) / (_j[_k] / _d[_k]), 0, 1) * (_r[:, 2] > .1)
print('paupière', LIDT.round(3), 'mâchoire', np.degrees(_j[_k] / _d[_k]).round(1), 'degrés au plus')
def facew(w): w = np.pad(w, ((0, 0), (0, 2))); k = np.minimum(LIDW + JAWW, 1)[:, None]; w = w * (1 - k); w[:, 21] = LIDW * np.minimum(1, 1 / np.maximum(LIDW + JAWW, 1e-9)); w[:, 22] = JAWW * np.minimum(1, 1 / np.maximum(LIDW + JAWW, 1e-9)); return w
allN = lambda V: normals(V, bodyF)
def collar(V, idx, cloth):
    """Ombre de la peau au bord des vêtements."""
    d = np.full(len(V), 9.); q = V[idx]
    for i in range(0, len(q), 1500): d[idx[i:i + 1500]] = np.sqrt(((q[i:i + 1500, None] - cloth[None]) ** 2).sum(-1)).min(1)
    return .45 + .55 * soft(d / .55)

meshes = []
def tuck(V, N, idx, cloth):
    """Recule sous le tissu les sommets de peau couverts (ou qui dépassent)."""
    V = V.copy(); q = V[idx]
    for i in range(0, len(q), 1500):
        d = cloth[None] - q[i:i + 1500, None]; l = np.sqrt((d ** 2).sum(-1)); j = np.argsort(l, 1)[:, :4]; r = np.arange(len(j))[:, None]; out = np.einsum('ijk,ik->ij', d[r, j], N[idx[i:i + 1500]]); near_ = l[r, j]
        side = np.linalg.norm(d[r, j] - out[..., None] * N[idx[i:i + 1500]][:, None], axis=-1); hit = side < .16; most = np.where(hit, out, 9).min(1); k = np.where(hit.sum(1) >= 2, np.clip(.13 - most, 0, .32), 0); V[idx[i:i + 1500]] -= N[idx[i:i + 1500]] * k[:, None]
    return V
def body(name, sex, wear, shoe, limit=4200, cut=None, **k):
    V = shape(sex, **k); N = allN(V); m = Mesh(sex); gone = set(); cloth = []; items = list(wear) + ([shoe] if shoe else [])
    for n in items:
        c = clo[n]; P = c.fit(V); o = c.obj; F, FT = o.f, o.ft; w = c.weights(W); keep = np.ones(len(F), bool); lay = CL0 + CLOTHES.index(n) if n in CLOTHES else QUAD[n][0]; reg = REGION[n] if n in CLOTHES else np.full(len(F), 4); UV = o.t; g_ = c.gone
        if n not in CLOTHES: q = QUAD[n][1]; UV = np.clip(UV % 1.0001, .002, .998) * .5 + (q % 2 * .5, .5 - q // 2 * .5)
        else: g_ = np.array(g_, int)
        if cut is not None and n in CLOTHES:
            knee = V[cube['l-knee'], 1].mean() + cut; keep = ~((P[F][:, :, 1].mean(1) < knee) & (REGION[n] == 2)); flare = (REGION[n] == 2)[:, None] * 1.; vv = np.unique(F[(REGION[n] == 2) & keep]); t = soft((V[cube['l-upper-leg'], 1].mean() - P[vv, 1]) / 4)[:, None]
            for side in (-1, 1): s_ = np.sign(P[vv, 0]) == side; cen = P[vv][s_].mean(0) * (1, 0, 1); P[vv[s_]] += (P[vv[s_]] - cen) * (1, 0, 1) * .16 * t[s_]
            g_ = [i for i in g_ if V[i, 1] > knee + .3]
        gone |= set(int(i) for i in g_); cloth.append(P[np.unique(F[keep])]); sway = np.zeros(len(P))
        if n == 'female_elegantsuit01': sway = soft((V[cube['pelvis'], 1].mean() - P[:, 1]) / 4) * (w[:, 13:].sum(1) > .3)
        m.add(P, normals(P, F), F[keep], UV, FT[keep], w, lay, reg[keep], sway=sway)
    gone = np.array(sorted(gone), int); mk = np.zeros(len(V), bool); mk[gone] = True; sel = ~headF & ~mk[bodyF].all(1); idx = np.unique(bodyF[sel]); ao = collar(V, idx, np.concatenate(cloth)); arm = W[:, [8, 12]].sum(1) < .5; free = idx[(near[sex][idx] > .12) & arm[idx]]; V = tuck(V, N, free, np.concatenate(cloth)); lim = soft(near[sex] / .4); ao = 1 - (1 - ao) * np.where(near[sex] < .4, lim, 1)
    for p in ('body', 'handL', 'handR', 'footL', 'footR'):
        q = sel & (part == p)
        if p == 'body' and 'female_sportsuit01' in wear:
            t_ = q & (W[:, :3].sum(1)[bodyF].mean(1) > .6) & (V[bodyF][:, :, 1].mean(1) < V[cube['spine-2'], 1].mean() + .9); q = q & ~t_
            if t_.any(): ids = bodyT[t_]; m.add(V, N, bodyF[t_], np.full((len(base.t), 2), .5), ids, W, 254, 1, ao=np.maximum(ao, .8))
        if q.any(): ids = bodyT[q]; u = np.zeros_like(base.t); a = np.unique(ids); u[a] = skinuv(base.t[a], p); m.add(V, N, bodyF[q], u, ids, W, 255, 0, ao=ao)
    rp = world(V, sex)[ring]; m.bake(limit, lock=lambda c: np.array([np.abs(c['p'][i] - rp).sum(1).min() < 1e-5 if c['region'][i] == 0 and c['p'][i, 1] > 1.3 else False for i in range(len(c['p']))])); m.name = name; meshes.append(m); print(name, 'triangles', [len(x) // 3 for _, x in m.lod], 'sommets', len(m.v['p']))

# ---- Maillots de bain : le tissu suit le corps, lissé et décollé ; ses bords sont coupés net dans les triangles. ----------
def split(P, F, s):
    """Coupe les triangles le long de s = 0. Rend les mélanges de sommets (a, b, t), puis les triangles du dedans et ceux du dehors."""
    mix = {}; ins, out = [], []; n = len(P); extra = []
    def cut_(a, b):
        k = (min(a, b), max(a, b))
        if k not in mix: mix[k] = n + len(extra); extra.append((*k, s[k[0]] / (s[k[0]] - s[k[1]])))
        return mix[k]
    for tri in F:
        up = [s[i] > 0 for i in tri]
        if all(up): ins.append(tri); continue
        if not any(up): out.append(tri); continue
        j = up.index(True) if sum(up) == 1 else up.index(False); a, b, c = tri[j], tri[(j + 1) % 3], tri[(j + 2) % 3]; ab, ac = cut_(a, b), cut_(a, c); one, two = (ins, out) if sum(up) == 1 else (out, ins); one.append((a, ab, ac)); two += [(ab, b, c), (ab, c, ac)]
    return extra, np.array(ins, int).reshape(-1, 3), np.array(out, int).reshape(-1, 3)
W0_ = W
def finer(F, n, A):
    """Coupe chaque triangle en quatre ; les tableaux `A` (un rang par sommet) gagnent les milieux."""
    e = np.sort(np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1); u, inv = np.unique(e, axis=0, return_inverse=True); q = n + inv.reshape(3, -1); a, b, c = F.T; ab, bc, ca = q
    return np.concatenate([np.stack(t, 1) for t in ((a, ab, ca), (ab, b, bc), (ca, bc, c), (ab, bc, ca))]), [np.concatenate([x, (x[u[:, 0]] + x[u[:, 1]]) / 2]) for x in A]
def swim(name, sex, kind, limit=4400, **k):
    V0 = shape(sex, **k); N0 = allN(V0); m = Mesh(sex); F0 = bodyF[part == 'body']; n0 = len(V0); V, N, W = V0, N0, W0_
    for _ in range(2): F0, (V, N, W) = finer(F0, len(V), (V, N, W))
    arm = W[:, 5:13].sum(1); high = W[:, [6, 7, 8, 10, 11, 12]].sum(1); foot = W[:, [15, 16, 19, 20]].sum(1); leg = W[:, 13:].sum(1); x, y, z = V.T; ax = np.abs(x); body_ = np.unique(bodyF[part == 'body']); hipj = at(V0, 'l-upper-leg'); knee = at(V0, 'l-knee'); pel = at(V0, 'pelvis'); body_ = np.unique(F0)
    mid = body_[(ax[body_] < .12) & (y[body_] < hipj[1] + .6) & (y[body_] > knee[1] + 1)]; crotch = y[mid].min(); waist = pel[1] + (.75 if sex == 'male' else .55); zc = pel[2]
    bust = np.zeros(3)
    if sex == 'female': i_, w_ = map(np.array, zip(*FW['breast.L'])); i_ = i_.astype(int); bust = (V[i_] * w_[:, None]).sum(0) / w_.sum()
    if kind == 'trunks': low = knee[1] + (crotch - knee[1]) * .46; s = np.minimum(waist - y, y - low)
    else:
        front = soft((z - zc) / 1.2 + .5); line = crotch - .32 + (ax ** 1.25) * (.62 * front + .42 * (1 - front)); bottom = np.minimum(waist - y, y - line)
        strap = np.minimum(.19 - np.abs(ax - (np.abs(bust[0]) + .02)), y - bust[1]); top_ = np.minimum(bust[1] + .78 - y, y - (bust[1] - .86)); upper = np.maximum(np.minimum(top_, 9), strap)
        s = np.maximum(bottom, upper) if kind == 'bikini' else np.maximum(np.minimum(bust[1] + .78 - y, y - line), strap)
    s = np.where(s == strap, np.minimum(s, (.5 - high) * 2.2), np.minimum(s, (.3 - high) * 2.2)) if kind != 'trunks' else s; s = np.minimum(s, (.5 - foot) * 9); s = np.where(np.isin(np.arange(len(V)), body_), s, -1.); s[np.abs(s) < 1e-4] = 1e-4
    extra, inF, _ = split(V, F0, s); E = np.array([(a, b) for a, b, _ in extra], int).reshape(-1, 2); t = np.array([q for *_, q in extra])[:, None]; join = lambda A: np.concatenate([A, A[E[:, 0]] * (1 - t) + A[E[:, 1]] * t]); P, Nn, w = join(V), join(N), join(W); used = np.unique(inF)
    # Lissage du tissu : il tend sur les creux au lieu de coller à la peau.
    ed_ = np.unique(np.sort(np.concatenate([inF[:, [0, 1]], inF[:, [1, 2]], inF[:, [2, 0]]]), 1), axis=0); deg = np.zeros(len(P)); np.add.at(deg, ed_.ravel(), 1); rim = used[used >= len(V)]; Q = P.copy()
    for _ in range(160 if kind == 'trunks' else 70):
        A = np.zeros_like(Q); np.add.at(A, ed_[:, 0], Q[ed_[:, 1]]); np.add.at(A, ed_[:, 1], Q[ed_[:, 0]]); R_ = Q.copy(); R_[used] = A[used] / deg[used][:, None]; R_[rim] = Q[rim]; Q = Q * .45 + R_ * .55
    Q += np.maximum(((P - Q) * Nn).sum(1), 0)[:, None] * Nn; Q += Nn * (.085 if kind == 'trunks' else .05)
    if kind == 'trunks':
        fl = soft((crotch + .8 - Q[:, 1]) / (crotch + .8 - low))[:, None]
        for side in (-1, 1): g_ = used[np.sign(Q[used, 0]) == side]; cen = np.array([hipj[0] * side * np.sign(hipj[0]), 0, zc]) * .35 + Q[g_].mean(0) * (.65, 0, .65); Q[g_] += (Q[g_] - cen) * (1, 0, 1) * .15 * fl[g_]
    reg = np.full(len(inF), 2 if kind == 'trunks' else 1); 
    if kind == 'bikini': reg[P[inF][:, :, 1].mean(1) < (waist + bust[1]) / 2] = 2
    m.add(Q, normals(Q, inF), inF, np.full((1, 2), .5), np.zeros_like(inF), w, 254, reg, ao=np.full(len(Q), .97))
    s = s[:n0]; V, N, W, y, z, foot = V0, N0, W0_, V0[:, 1], V0[:, 2], W0_[:, [15, 16, 19, 20]].sum(1)
    # Peau : tout ce que le tissu ne cache pas, avec un peu de marge sous l'ourlet.
    hide = s > (.22 if kind == 'trunks' else .1); ao = np.ones(len(V)); rimP = P[rim]
    idx = np.unique(bodyF[~headF])
    for i in range(0, len(idx), 1500): ao[idx[i:i + 1500]] = .62 + .38 * soft(np.sqrt(((V[idx[i:i + 1500], None] - rimP[None]) ** 2).sum(-1)).min(1) / .4)
    for p in ('body', 'handL', 'handR', 'footL', 'footR'):
        q = (part == p) & ~hide[bodyF].all(1); ids = bodyT[q]; u = np.zeros_like(base.t); a = np.unique(ids); u[a] = skinuv(base.t[a], p); m.add(V, N, bodyF[q], u, ids, W, 255, 0, ao=ao)
    # Claquettes : une semelle au contour du pied et une bride.
    ground = -DY[sex]
    for side, b0 in ((1, 15), (-1, 19)):
        ft = np.unique(bodyF[part == ('footL' if side > 0 else 'footR')]); ft = ft[y[ft] < y[ft].min() + .9]; pts = V[ft][:, [0, 2]]; c = (pts.max(0) + pts.min(0)) / 2; ang = np.linspace(0, 2 * np.pi, 28, endpoint=False); d = np.stack([np.cos(ang), np.sin(ang)], 1); r = ((pts - c) @ d.T).max(0); r = (r + np.roll(r, 1) + np.roll(r, -1)) / 3; lim = np.array([min((h - q_ @ c for q_, h in zip(d, ((pts @ d.T).max(0))) if q_ @ e > .3), key=lambda v: v) for e in d]) ; r = np.minimum(r, lim * 1.35) + .05; ring_ = c + d * r[:, None]; under = V[ft, 1].min(); hi, lo = under + .04, ground
        n_ = len(d); Pp = np.concatenate([np.c_[ring_[:, 0], np.full(n_, lo), ring_[:, 1]], np.c_[ring_[:, 0], np.full(n_, hi), ring_[:, 1]], [[c[0], hi, c[1]], [c[0], lo, c[1]]]]); i = np.arange(n_); j = (i + 1) % n_; Ff = np.concatenate([np.stack([i, i + n_, j], 1), np.stack([j, i + n_, j + n_], 1), np.stack([np.full(n_, 2 * n_), j + n_, i + n_], 1), np.stack([np.full(n_, 2 * n_ + 1), i, j], 1)]); ww = np.zeros((len(Pp), 21)); toe = soft((Pp[:, 2] - at(V, 'l-foot-1')[2]) / .6 + .5); ww[:, b0] = 1 - toe; ww[:, b0 + 1] = toe; idn = Ff
        m.add(Pp, normals(Pp, Ff), Ff, np.full((1, 2), .5), np.zeros_like(Ff), ww, 254, 4, ao=np.full(len(Pp), .9))
        bz = at(V, 'l-foot-1')[2] - .15; sb = np.where(foot > .5, .32 - np.abs(z - bz), -1.); sb = np.minimum(sb, y - hi - .02); sb[np.abs(sb) < 1e-4] = 1e-4; ex, bf, _ = split(V, bodyF[part == ('footL' if side > 0 else 'footR')], sb)
        if len(bf): e_ = np.array([(a, b) for a, b, _ in ex], int); tt = np.array([q_ for *_, q_ in ex])[:, None]; jo = lambda A: np.concatenate([A, A[e_[:, 0]] * (1 - tt) + A[e_[:, 1]] * tt]); pp = jo(V) + jo(N) * .06; m.add(pp, normals(pp, bf), bf, np.full((1, 2), .5), np.zeros_like(bf), jo(W), 254, 4)
    rp = world(V, sex)[ring]; m.bake(limit, lock=lambda c: np.array([np.abs(c['p'][i] - rp).sum(1).min() < 1e-5 if c['region'][i] == 0 and c['p'][i, 1] > 1.3 else False for i in range(len(c['p']))])); m.name = name; meshes.append(m); print(name, 'triangles', [len(x) // 3 for _, x in m.lod], 'sommets', len(m.v['p']))

def head(name, sex, limit=3000, **k):
    V = shape(sex, True, **k); N = allN(V); m = Mesh(sex)
    for p in ('head', 'mouth', 'eyeL', 'eyeR'):
        q = part == p; ids = bodyT[q]; u = np.zeros_like(base.t); a = np.unique(ids); u[a] = skinuv(base.t[a], p); ao = np.ones(len(V)) * (.35 if p == 'mouth' else .6 if p != 'head' else 1); m.add(V, N, bodyF[q], u, ids, facew(W), 255, 0, ao=ao)
    P = eyes.fit(V); w = np.zeros((len(P), 21)); w[:, 4] = 1; UV = np.clip(eyes.obj.t, 0, 1) * .25 + (.5, .25); m.add(P, normals(P, eyes.obj.f), eyes.obj.f, UV, eyes.obj.ft, w, QUAD['eyes'][0], 5)
    rp = world(V, sex)[ring]; m.bake(limit, lock=lambda c: np.array([np.abs(x - rp).sum(1).min() < 1e-5 if 1.3 < x[1] < 1.6 else False for x in c['p']])); m.name = name; meshes.append(m); print(name, [len(x) // 3 for _, x in m.lod], len(m.v['p']))

def hat(name, sex, n, layer, region, limit, sway=None):
    c = hair.get(n) or clo[n]; V = GEN[sex]; P = c.fit(V); o = c.obj; w = c.weights(W); UV = o.t
    if n in QUAD: q = QUAD[n][1]; UV = np.clip(UV, 0, 1) * .5 + (q % 2 * .5, .5 - q // 2 * .5)
    m = Mesh(sex); hy = at(V, 'head')[1]; drop = soft((hy + .3 - P[:, 1]) / 3.0); w = w.copy(); long_ = P[:, 1] < hy - .2
    if n in ('long01', 'braid01', 'ponytail01'): k = soft((hy + .2 - P[:, 1]) / 1.6)[:, None]; tgt = np.zeros((len(P), 21)); tgt[:, 2] = .7; tgt[:, 3] = .3; head_ = np.zeros((len(P), 21)); head_[:, 4] = 1; w = head_ * (1 - k) + tgt * k
    else: w = np.zeros((len(P), 21)); w[:, 4] = 1
    m.add(P, normals(P, o.f), o.f, UV, o.ft, w, layer, region, sway=drop); m.bake(limit, 4); m.name = name; meshes.append(m); print(name, [len(x) // 3 for _, x in m.lod], len(m.v['p']))

# ---- Accessoires -----------------------------------------------------------------------------------------------------
def patch(Q, closed=False):
    """Triangles d'une grille de points (lignes × colonnes)."""
    r, c = Q.shape[:2]; i = np.arange(r * c).reshape(r, c); n = c if closed else c - 1; a = i[:-1, :n]; b = np.roll(i, -1, 1)[:-1, :n]; d = i[1:, :n]; e = np.roll(i, -1, 1)[1:, :n]; return Q.reshape(-1, 3), np.concatenate([np.stack([a, b, e], -1).reshape(-1, 3), np.stack([a, e, d], -1).reshape(-1, 3)])
def outward(P, F, c):
    n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); k = (n * (P[F].mean(1) - c)).sum(1); return F[:, ::-1] if k.sum() < 0 else F
def tube(path, r, sides=5, flat=None):
    """Tube (ou ruban si flat = (largeur, épaisseur, normales)) le long d'un chemin."""
    p = np.array(path, float); t = unit_(np.gradient(p, axis=0)); up = np.array([0, 1, .01]) if flat is None else flat[2]; s = unit_(np.cross(t, up)); u = unit_(np.cross(s, t)); a = np.arange(sides) / sides * 2 * np.pi + (np.pi / 4 if sides == 4 else 0); rx, ry = (r, r) if flat is None else flat[:2]
    Q = p[:, None] + s[:, None] * (np.cos(a) * rx)[None, :, None] + u[:, None] * (np.sin(a) * ry)[None, :, None]; P, F = patch(Q, True); return P, F if np.einsum('ij,ij->i', np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), P[F].mean(1) - np.repeat(p, sides, 0)[F[:, 0]]).sum() > 0 else F[:, ::-1]
unit_ = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
def pillow(c, h, e=.45, n=14, m=10):
    """Boîte arrondie (superellipsoïde)."""
    f = lambda w, e: np.sign(w) * np.abs(w) ** e; v = np.linspace(-np.pi / 2, np.pi / 2, m)[:, None]; u = (np.arange(n) / n * 2 * np.pi)[None]; Q = np.stack([f(np.cos(v), e) * f(np.cos(u), e), f(np.sin(v), e) * np.ones_like(u), f(np.cos(v), e) * f(np.sin(u), e)], -1) * h + c; P, F = patch(Q, True); return P, outward(P, F, np.array(c))
class Radius:
    """Distance de la surface à un centre, selon la direction."""
    def __init__(s, pts, c): s.c = np.array(c, float); q = pts - s.c; s.r = np.linalg.norm(q, axis=1); s.d = q / s.r[:, None]
    def __call__(s, d): d = unit_(np.asarray(d, float)); g = d.reshape(-1, 3) @ s.d.T; i = np.argsort(-g, 1)[:, :10]; w = np.exp((np.take_along_axis(g, i, 1) - 1) * 160) + 1e-9; return ((s.r[i] * w).sum(1) / w.sum(1)).reshape(d.shape[:-1])
class Gear:
    def __init__(s, name, sex): s.name, s.m, s.sex = name, Mesh(sex), sex
    def add(s, PF, region, bones, ao=1.): P, F = PF; w = np.zeros((len(P), 21)); [w.__setitem__((slice(None), b), k) for b, k in bones.items()]; s.m.add(P, normals(P, F), F, np.full((len(P), 2), .5), F, w, 254, region, ao=np.full(len(P), ao)); return s
    def done(s, limit): s.m.bake(limit, 3); s.m.name = s.name; meshes.append(s.m); print(s.name, [len(x) // 3 for _, x in s.m.lod], len(s.m.v['p']))
def gear(sex, tag):
    V = GEN[sex]; H = V[np.unique(bodyF[headF])]; ey = at(V, 'l-eye'); C = np.array([0, ey[1] + .22, (H[H[:, 1] > ey[1]][:, 2].max() + H[H[:, 1] > ey[1]][:, 2].min()) / 2]); R = Radius(H[H[:, 1] > ey[1] - .1], C); th = np.arange(28) / 28 * 2 * np.pi; X, Z = np.sin(th), np.cos(th); HEAD = {4: 1.}
    def dome(off, edge, rows=7, puff=lambda x, y, z: 0):
        """Calotte : suit le crâne à distance off, bord à la hauteur edge(z)."""
        Q = []
        for k in range(rows):
            f = k / (rows - 1); row = []
            for x, z in zip(X, Z):
                r = 1.; y0 = edge(z) - C[1]
                for _ in range(4): e = np.arctan2(y0, r); a = e + (np.pi / 2 * .995 - e) * f; d = np.array([x * np.cos(a), np.sin(a), z * np.cos(a)]); rr = R(d) + off; r = R(np.array([x * np.cos(e), np.sin(e), z * np.cos(e)])) + off
                row.append(C + d * (rr + puff(*d)))
            Q.append(row)
        return np.array(Q)
    def visor(edge, out, droop, side, span=60, n=13):
        """Visière : part du bord avant de la calotte."""
        a = np.radians(np.linspace(-span, span, n)); rows = []
        for s_ in (0, .35, .7, 1.): t = a / np.radians(span); i = np.array([np.interp(q % (2 * np.pi), np.append(th, 2 * np.pi), np.append(edge[:, k], edge[0, k])) for q in a for k in range(3)]).reshape(-1, 3); rows.append(i + np.stack([0 * a, -droop * s_ - side * t ** 2 * s_, out * s_ * np.cos(t * np.pi / 2 * .96) ** .6], -1))
        return patch(np.array(rows)[::-1])
    e = ey[1]; q = dome(.10, lambda z: e + .36 + .16 * max(z, 0), puff=lambda x, y, z: .10 * max(z, 0) * max(y, 0) ** .5); g = Gear(tag + '_cap', sex).add((patch(q, True)[0], outward(*patch(q, True), C)), 7, HEAD); g.add(visor(q[0], .72, .10, .20), 7, HEAD); g.done(340)
    q = dome(.20, lambda z: e + .40 + .08 * z, puff=lambda x, y, z: .05 * np.exp(-(x / .10) ** 2) * max(y, 0) ** .5 + .03 * np.exp(-((abs(x) - .3) / .07) ** 2) * max(y, 0)); rim = np.stack([q[0] + np.stack([X * k, -np.abs(k) * .25 * np.ones_like(X), Z * k + np.maximum(Z, 0) ** 3 * k * 2.2], -1) for k in (.0, .13)]); P, F = patch(rim[::-1], True); g = Gear(tag + '_hardhat', sex).add((patch(q, True)[0], outward(*patch(q, True), C)), 7, HEAD); g.add((P, F), 7, HEAD); g.done(420)
    b = dome(.05, lambda z: e + .46 + .1 * z, rows=2)[0]; ring = lambda k, y, p=0: np.stack([b[:, 0] * k * (1 + p * np.cos(th * 14)), np.full(28, y), (b[:, 2] - C[2]) * k * (1 + p * np.cos(th * 14)) + C[2]], -1); q = np.stack([b, ring(1.0, e + .95), ring(1.02, e + 1.0, .02), ring(1.28, e + 1.35, .03), ring(1.36, e + 1.7, .03), ring(1.12, e + 1.98, .03), ring(.5, e + 2.05, .02), ring(.02, e + 2.02)]); P, F = patch(q, True); Gear(tag + '_toque', sex).add((P, outward(P, F, C + (0, .8, 0))), 7, HEAD).done(330)
    b = dome(.06, lambda z: e + .40 + .1 * z, rows=2)[0]; lift = .16 * Z; ring = lambda k, y: np.stack([b[:, 0] * k, y + lift, (b[:, 2] - C[2]) * k + C[2]], -1); q = np.stack([b, ring(1.0, e + .72), ring(1.03, e + .76), ring(1.34, e + 1.05), ring(1.36, e + 1.12), ring(1.2, e + 1.2), ring(.6, e + 1.25), ring(.02, e + 1.26)]); P, F = patch(q, True); g = Gear(tag + '_police', sex).add((P, outward(P, F, C + (0, .3, 0))), 7, HEAD); g.add(visor(b, .52, .30, .16, 55), 9, HEAD); P, F = pillow((0, e + .93, ring(1.2, 0)[0, 2] + .02), (.13, .15, .03), .8, 10, 6); g.add((P, F), 10, HEAD); g.done(420)
    for n in ('glasses', 'shades'):
        g = Gear(f'{tag}_{n}', sex); w, h, zf = .25, (.185 if n == 'glasses' else .20), ey[2] + .30; a = np.arange(16) / 16 * 2 * np.pi; sq = lambda t: np.sign(t) * np.abs(t) ** .72
        for s_ in (-1, 1):
            cx = s_ * abs(ey[0]) * 1.04; rim = np.stack([cx + sq(np.cos(a)) * w, e - .015 + sq(np.sin(a)) * h, zf - .10 * np.abs(cx + sq(np.cos(a)) * w) ** 2 / .3], -1)
            if n == 'glasses': rr = np.concatenate([rim, rim[:2]]); g.add(tube(rr, .017, 4), 9, HEAD)
            else: c = rim.mean(0) + (0, 0, .025); P = np.concatenate([rim, c[None]]); F = np.array([[i, (i + 1) % 16, 16] for i in range(16)]); g.add((P, F), 9, HEAD)
            o = np.array([s_ * (abs(ey[0]) * 1.04 + w), e + .06, zf - .10 * (abs(ey[0]) * 1.04 + w) ** 2 / .3]); g.add(tube([o, (s_ * .70, e + .07, ey[2] - .35), (s_ * .76, e + .05, ey[2] - .95), (s_ * .74, e - .12, ey[2] - 1.12)], .016, 4), 9, HEAD)
        g.add(tube([(-.10, e + .05, zf + .01), (0, e + .07, zf + .03), (.10, e + .05, zf + .01)], .016, 4), 9, HEAD); g.done(300)
    # Sac à dos et sac en bandoulière, posés sur le tronc habillé.
    c = clo['male_casualsuit02']; P = c.fit(V); w = c.weights(W); T_ = P[(w[:, [0, 1, 2]].sum(1) > .75)]; ch, sh, hp = at(V, 'spine-2'), at(V, 'neck'), at(V, 'pelvis'); O = np.array([0, ch[1] + .4, T_[np.abs(T_[:, 1] - ch[1]) < .6][:, 2].mean()]); B = Radius(T_, O); on = lambda d, off: O + unit_(np.array(d, float)) * (B(np.array(d, float)) + off); back = T_[(np.abs(T_[:, 0]) < .6) & (T_[:, 1] > ch[1] - 1) & (T_[:, 1] < ch[1] + 1.6)][:, 2].min(); CH = {2: .8, 1: .2}
    g = Gear(tag + '_pack', sex); mid = ch[1] + .15; g.add(pillow((0, mid, back - .62), (1.4, 2.0, .72)), 8, CH); g.add(pillow((0, mid - .75, back - 1.32), (1.05, .85, .28)), 8, CH, .8); g.add(tube([(-.3, mid + 1.9, back - .5), (-.2, mid + 2.25, back - .5), (.2, mid + 2.25, back - .5), (.3, mid + 1.9, back - .5)], .05, 4), 8, CH, .7)
    def ribbon(dirs_, off, width, region, bones, closed=False):
        d = np.array(dirs_, float); t = np.linspace(0, len(d) - 1, 22); d = np.stack([np.interp(t, np.arange(len(d)), d[:, k]) for k in range(3)], -1); p = np.array([on(x, off) for x in d]); p[1:-1] = (p[:-2] + p[1:-1] * 2 + p[2:]) / 4; g.add(tube(p, 0, 4, (width, .035, unit_(p - O))), region, bones, .85)
    for s_ in (-1, 1): ribbon([(s_ * .62, 1.25, -1.0), (s_ * .72, 1.5, -.2), (s_ * .74, 1.25, .65), (s_ * .78, .35, 1.0), (s_ * .95, -.45, .85), (s_ * 1.15, -.9, .0), (s_ * .95, -1.0, -.8)], .05, .26, 8, CH)
    g.done(700)
    g = Gear(tag + '_bag', sex); loop_ = [(-.66, 1.45, 0), (-.45, 1.0, .7), (.1, .1, 1.0), (.75, -.9, .8), (1.05, -1.5, .1), (.75, -.9, -.8), (.1, .1, -1.0), (-.45, 1.0, -.7), (-.66, 1.45, 0)]; ribbon(loop_, .05, .13, 8, {2: .5, 1: .3, 0: .2}); o = on((1.05, -1.5, .05), .30); g.add(pillow(o, (.32, .95, 1.25), .5), 8, {0: 1.}); g.add(pillow(o + (.14, .35, 0), (.24, .62, 1.27), .5), 8, {0: 1.}, .85); g.done(520)

def beach():
    """Maillots : short de bain, une pièce, deux pièces."""
    for fat, big in (('', 0.0), ('_big', .75)):
        A = dict(races=(1 / 3,) * 3, weight=big); JOBS.append((swim, ('m_trunks' + fat, 'male', 'trunks'), dict(A, muscle=0.0 if big else .15))); JOBS.append((swim, ('f_swimsuit' + fat, 'female', 'swimsuit'), dict(A, muscle=0.0))); JOBS.append((swim, ('f_bikini' + fat, 'female', 'bikini'), dict(A, muscle=0.0)))
def everyone():
    """Prépare la liste des maillages, puis les fabrique sur plusieurs cœurs."""
    body, head, hat, gear = (lambda *a, _f=f, **k: JOBS.append((_f, a, k)) for f in (globals()['body'], globals()['head'], globals()['hat'], globals()['gear']))
    for sex, tag in (('male', 'm'), ('female', 'f')):
        for fat, big in (('', 0.0), ('_big', .75)):
            A = dict(races=(1 / 3,) * 3, weight=big, muscle=.15 if sex == 'male' and not big else 0.0)
            body(tag + '_shirt' + fat, sex, ['male_casualsuit01'], 'shoes06', 4800, **A); body(tag + '_sweat' + fat, sex, ['male_casualsuit02'], 'shoes05', **A); body(tag + '_jacket' + fat, sex, ['male_casualsuit05'], 'shoes02', 4800, **A); body(tag + '_suit' + fat, sex, ['male_elegantsuit01'], 'shoes01', 4800, **A); body(tag + '_work' + fat, sex, ['male_worksuit01'], 'shoes03', 4600, **A)
            if sex == 'male': body('m_stripe' + fat, sex, ['male_casualsuit03'], 'shoes01', **A); body('m_tee' + fat, sex, ['male_casualsuit04'], 'shoes05', **A); body('m_shorts' + fat, sex, ['male_casualsuit04'], 'shoes06', cut=.6, **A)
            else: body('f_tee' + fat, sex, ['female_casualsuit01'], 'shoes05', **A); body('f_shorts' + fat, sex, ['female_casualsuit02'], 'shoes06', **A); body('f_skirt' + fat, sex, ['female_elegantsuit01'], 'shoes04', **A); body('f_sport' + fat, sex, ['female_sportsuit01'], 'shoes06', **A)
        for r, race in enumerate(RACES):
            R = [.06] * 3; R[r] = .88
            for a, age in enumerate((0, .5, 1)): head(f'{tag}_head_{race}_{AGES[a]}', sex, races=R, age=float(age), weight=(-.2, .25, .1)[a], muscle=(.1, 0, -.2)[a])
        for n in HAIRS: hat(f'{tag}_hair_{n}', sex, n, HR0 + HAIRS.index(n), 6, 1500)
        hat(f'{tag}_fedora', sex, 'fedora01', QUAD['fedora01'][0], 7, 500); gear(sex, tag)

JOBS = []
def work(i): meshes.clear(); f, a, k = JOBS[i]; f(*a, **k); return [(m.name, m.v, m.lod) for m in meshes]
def build():
    from multiprocessing import get_context
    if STEP not in ('swim', 'more'): everyone()
    if STEP != 'more': beach()
    if PACKS: more()
    out = []
    with get_context('fork').Pool(max(2, os.cpu_count() or 2)) as pool: done = pool.map(work, range(len(JOBS)), chunksize=1)
    for r in done:
        for name, v, lod in r: m = Mesh(''); m.name, m.v, m.lod = name, v, lod; out.append(m)
    return out

if PACKS: exec(compile(open(os.path.dirname(os.path.abspath(__file__)) + '/skins.py', encoding='utf8').read(), 'skins.py', 'exec'))
# ---- Écriture --------------------------------------------------------------------------------------------------------
if GEO:
    meshes = build(); names = {m.name for m in meshes}; old = b''
    if STEP in ('swim', 'more'):  # ajoute les maillots au catalogue existant, sans refaire le reste
        old = open(OUT + '/people.bin', 'rb').read(); n = struct.unpack_from('<i', old, 4)[0]; o = first = 8 + 2 * 21 * 12 + len(tones) * 12 + 2 * 36; keep = []
        for _ in range(n):
            a = o; b = old[o]; nm = old[o + 1:o + 1 + b].decode(); o += 1 + b; c, l = struct.unpack_from('<ii', old, o); o += 32 + c * 25
            for _ in range(l): o += 8 + struct.unpack_from('<i', old, o + 4)[0] * 2
            if nm not in names: keep.append(old[a:o])
        old = b''.join(keep)
    with open(OUT + '/people.bin', 'wb') as f:
        f.write(b'MBP2'); f.write(struct.pack('<i', len(meshes) + (len(keep) if old else 0)))
        for s in ('male', 'female'): P = world(np.array([at(GEN[s], j) for j in JOINT]), s); f.write(P.astype('<f4').tobytes())
        f.write(np.array(tones, '<f4').tobytes())
        for s in ('male', 'female'): e = GEN[s]; f.write(np.concatenate([LIDT * (-1, 1, -1) * SC[s], world(JAWP[None] + at(e, 'l-eye') - at(GEN['male'], 'l-eye'), s)[0] * (0, 1, 1), world(at(e, 'l-eye')[None], s)[0]]).astype('<f4').tobytes())
        f.write(old)
        for m in meshes:
            v = m.v; n = len(v['p']); lo, hi = v['p'].min(0), v['p'].max(0); b = m.name.encode(); f.write(struct.pack('<B', len(b)) + b + struct.pack('<ii', n, len(m.lod)) + np.concatenate([lo, hi]).astype('<f4').tobytes())
            f.write(((v['p'] - lo) / np.maximum(hi - lo, 1e-9) * 65535 + .5).astype('<u2').tobytes()); f.write((v['n'] * 127).round().astype('i1').tobytes()); f.write((v['uv'] * 65535).astype('<u2').tobytes()); f.write(v['layer'].astype('u1').tobytes()); f.write(v['region'].astype('u1').tobytes())
            i = np.argsort(-v['w'], 1)[:, :4]; w = np.take_along_axis(v['w'], i, 1); w /= w.sum(1, keepdims=True); q = (w * 255).round().astype(int); q[:, 0] += 255 - q.sum(1); f.write(i.astype('u1').tobytes()); f.write(q.astype('u1').tobytes()); f.write((v['ao'] * 255).astype('u1').tobytes()); f.write((v['sway'] * 255).astype('u1').tobytes())
            for e, ix in m.lod: f.write(struct.pack('<fi', e, len(ix))); f.write(ix.astype('<u2').tobytes())
    H = GEN['male']; json.dump([world(np.array([at(H, f'{s}-finger-3-1'), at(H, f'{s}-finger-2-1'), at(H, f'{s}-finger-5-1')]), 'male').tolist() for s in 'lr'], open(OUT + '/hands.json', 'w'))
    print('people.bin', os.path.getsize(OUT + '/people.bin') // 1000, 'ko,', len(meshes), 'maillages')
if TEX:
    if PACKS: more_textures()
    Image.fromarray(sheet).save(OUT + '/people_color.jpg', quality=90, subsampling=0); Image.fromarray(nsheet).save(OUT + '/people_normal.jpg', quality=90, subsampling=0)
    print('planches', os.path.getsize(OUT + '/people_color.jpg') // 1000, os.path.getsize(OUT + '/people_normal.jpg') // 1000, 'ko')
