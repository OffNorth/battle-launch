"""
Voitures : la collection de Daniel Zhabotinsky et la « V12 Goblin » d'ollitei, avec le pack de Comrade1280 (cars.py).
Usage : python3 -I rides.py <pack.glb> <dossier des GLB> <dossier assets du jeu> [véhicule…]
Écrit cars.bin et cars.jpg. Chaque modèle garde son échelle réelle, sa tôle, ses vitres, ses feux, son habitacle, son volant et ses jantes ; ses
plaques et ses insignes laissent place aux nôtres ou à rien. Les facettes invisibles de l'extérieur sont retirées. Auteurs et licences : README.
Familles de sommets : 1 peinture du véhicule, 17 couche nuance/peinture/chrome, 19 texture mate, 20 texture métallique, 21 texture satinée,
22 livrée vernie, 25 à 27 feux texturés (blancs, rouges, orange), 28 à 30 gyrophares.
"""
import glob, os, struct, sys
import numpy as np
from concurrent.futures import ProcessPoolExecutor
PACK, SRC, OUT = sys.argv[1:4]; ONLY = sys.argv[4:]; sys.argv = [sys.argv[0], PACK, OUT]; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cars
from cars import SIDE, unit, ray, mould, mesh, slim, lin
from guests import Glb
from PIL import Image
# véhicule du jeu, fichier, échelle, largeur imposée (0 : celle du modèle)
RIDES = [('sable', 'tiara', 1.03), ('kestrel', 'jdm', .97), ('vesper', 'saba', 1), ('cab', 'taxi', .97), ('warden', 'cruiser', .97), ('mercy', 'shvan', 1.06), ('mule', 'lct', 1.14), ('consul', 'trinity', 1.02),
         ('stinger', 'stinger', 1), ('bolt', 'thunderbolt', 1), ('kiri', 'kiri', 1), ('tozzo', 'tozzo', 1), ('caracal', 'cheetah', 1), ('goblin', 'goblin', 1)]
# Couches communes, à la suite de celles du pack.
BASE = 1 + len(cars.ORDER); SHARED = ['UCB_Lights_and_Glass', 'UCB_BOTTOM', 'UCB_BOTTOM_LT', 'UCB_Interiors_1', 'UCB_Interiors_2', 'RB1c_Tire_1k']; OWN = {'cab': 0, 'warden': 1, 'mercy': 2, 'goblin': 3}; LAYER = {n: BASE + i for i, n in enumerate(SHARED)}; OWNED = BASE + len(SHARED)
LENS = ('headlight', 'taillight', 'rearlight', 'foglight', 'backlight', 'reverse', 'blinker', 'brakelight')


def views():
    for el, n in ((-4, 12), (18, 12), (42, 8), (89, 1)):
        for i in range(n): a = 2 * np.pi * (i + .5 * (el == 42)) / n; e = np.radians(el); yield np.array([np.sin(a) * np.cos(e), np.sin(e), np.cos(a) * np.cos(e)])


def seen(P, F, px=90):
    """Facettes visibles d'au moins un des points de vue extérieurs (tampon de profondeur, faces avant seulement)."""
    hit = np.zeros(len(F), bool)
    for d in views():
        r = unit(np.cross([0, 1, 0] if abs(d[1]) < .95 else [0, 0, 1], d)); u = np.cross(d, r); X, Y, Z = (P @ r) * px, (P @ u) * px, P @ d; x0, y0 = X.min() - 1, Y.min() - 1; w, h = int(np.ptp(X)) + 4, int(np.ptp(Y)) + 4; zb = np.full((h, w), -1e9); ib = np.full((h, w), -1); x, y, z = (X - x0)[F], (Y - y0)[F], Z[F]
        det = (x[:, 1] - x[:, 0]) * (y[:, 2] - y[:, 0]) - (x[:, 2] - x[:, 0]) * (y[:, 1] - y[:, 0]); lo = np.floor(np.stack([x.min(1), y.min(1)], 1)).astype(int); hi = np.ceil(np.stack([x.max(1), y.max(1)], 1)).astype(int) + 1
        for i in np.nonzero(det > 1e-7)[0]:
            a, b = lo[i]; c, e = hi[i]; gx = np.arange(a, c + 1)[None]; gy = np.arange(b, e + 1)[:, None]; k = 1 / det[i]; b1 = ((gx - x[i, 0]) * (y[i, 2] - y[i, 0]) - (x[i, 2] - x[i, 0]) * (gy - y[i, 0])) * k; b2 = ((x[i, 1] - x[i, 0]) * (gy - y[i, 0]) - (gx - x[i, 0]) * (y[i, 1] - y[i, 0])) * k; m = min(.5, .35 * (abs(x[i]).max() * 0 + 1)); t = -m / max(1, np.sqrt(det[i])); q = (b1 >= t) & (b2 >= t) & (b1 + b2 <= 1 - t); zz = z[i, 0] + b1 * (z[i, 1] - z[i, 0]) + b2 * (z[i, 2] - z[i, 0]); s = zb[b:e + 1, a:c + 1]; q = q[:s.shape[0], :s.shape[1]] & (zz[:s.shape[0], :s.shape[1]] > s + 1e-5); s[q] = zz[:s.shape[0], :s.shape[1]][q]; ib[b:e + 1, a:c + 1][q] = i
        hit[np.unique(ib[ib >= 0])] = True
    # Les voisines d'une facette visible restent : un liseré trop fin pour le tampon laisserait un trou.
    spot = np.unique(np.round(P, 4), axis=0, return_inverse=True)[1].ravel()[F]
    for _ in range(2): v = np.zeros(spot.max() + 1, bool); v[spot[hit].ravel()] = True; hit = v[spot].any(1)
    return hit


def distant(P, N, U, F, n=1500):
    """Version lointaine : sans les petites pièces, puis réduite tant que l'écart reste discret."""
    spot = np.unique(np.round(P, 3), axis=0, return_inverse=True)[1].ravel()[F]; lab = np.arange(spot.max() + 1)
    while True:
        m = lab[spot].min(1); new = lab.copy(); np.minimum.at(new, spot.ravel(), np.repeat(m, 3)); new = new[new]
        if (new == lab).all(): break
        lab = new
    c = lab[spot[:, 0]]; keep = np.zeros(len(F), bool)
    for u in np.unique(c): q = c == u; keep[q] = np.linalg.norm(np.ptp(P[F[q]].reshape(-1, 3), axis=0)) > .45
    for e in (.02, .035, .05, .07, .1, .14):
        r, got = slim(P, N, U, F[keep], n, (.12, .12, .12, .08, .08), 0, e)
        if len(r) <= n * 1.15: break
    return r, got


def weld(P, N, U, K, F):
    """Une texture ne se répète pas dans une couche : chaque facette est ramenée dans le carré unité. K : une famille par facette."""
    off = np.floor(U[F].min(1) + 1e-3); t = np.concatenate([F.reshape(-1, 1), np.repeat(off, 3, 0), np.repeat(K, 3)[:, None]], 1); us, inv = np.unique(t, axis=0, return_inverse=True); v = us[:, 0].astype(int); return P[v], N[v], np.clip(U[v] - us[:, 1:3], .001, .999), us[:, 3].astype(int), inv.reshape(-1, 3)


def load(name, key, k):
    path = next(p for p in sorted(glob.glob(SRC + '/*.glb')) if key in os.path.basename(p)); g = Glb(path); J = g.j; tex = {}
    def pic(m, kind):
        q = m.get('pbrMetallicRoughness', {}); s = m.get('extensions', {}).get('KHR_materials_pbrSpecularGlossiness', {}); t = {'c': q.get('baseColorTexture') or s.get('diffuseTexture'), 'm': q.get('metallicRoughnessTexture'), 's': s.get('specularGlossinessTexture'), 'o': m.get('occlusionTexture')}[kind]
        if t is None: return None
        i = J['textures'][t['index']]['source']; tex.setdefault(i, np.asarray(g.image(i).resize((SIDE, SIDE), Image.LANCZOS)).astype(float) / 255); return tex[i]
    flip = np.array([[0, 0, 1], [0, 1, 0], [1, 0, 0]], float) if name != 'goblin' else np.array([[1, 0, 0], [0, 1, 0], [0, 0, -1]], float); bits = []
    for i, n in enumerate(J['nodes']):
        if 'mesh' not in n: continue
        for q in J['meshes'][n['mesh']]['primitives']:
            m = J['materials'][q['material']]; a = q['attributes']; M = g.world[i]; P = (g.read(a['POSITION']).astype(float) @ M[:3, :3].T + M[:3, 3]) @ flip.T; N = unit(g.read(a['NORMAL']).astype(float) @ np.linalg.inv(M[:3, :3])) @ flip.T; F = g.read(q['indices']).reshape(-1, 3).astype(int); f = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])
            if (np.einsum('ij,ij->i', f, N[F].sum(1)) > 0).mean() < .5: F = F[:, ::-1]
            bits.append([n['name'], m, P, N, g.read(a['TEXCOORD_0']).astype(float), F])
    return bits, pic


def at(T, uv): z = SIDE - 1; return T[(uv[:, 1] % 1 * z).astype(int), (uv[:, 0] % 1 * z).astype(int)]


def facets(T, U, F):
    """Teinte moyenne de chaque facette."""
    c = 0
    for a, b in ((.6, .2), (.2, .6), (.2, .2), (.34, .33)): c = c + at(T, U[F[:, 0]] * a + U[F[:, 1]] * b + U[F[:, 2]] * (1 - a - b)) / 4
    return c


def ride(c):
    name, key, k = c; bits, pic = load(name, key, k)
    if name == 'tozzo':  # livré sans volant : le même habitacle existe avec, sur la Trinity
        more, _ = load('consul', 'trinity', 1); box = lambda x: next((b[2].min(0) + b[2].max(0)) / 2 for b in x if 'nterior' in b[0]); w = next(b for b in more if 'Steering' in b[0]); w[2] = w[2] + box(bits) - box(more); bits.append(w)
    gob = name == 'goblin'; low = lambda s: s.lower(); is_wheel = lambda b: 'wheel' in low(b[0]) and 'steering' not in low(b[0]) or 'caliper' in low(b[0]) or 'car_brake' in b[0]; mat = lambda b: b[1]['name']
    bits = [b for b in bits if not any(x in mat(b) for x in ('badges', 'shadow', 'clearcoat'))]; plates = [b for b in bits if 'Numberplates' in mat(b)]; wheels = [b for b in bits if is_wheel(b)]; rest = [b for b in bits if b not in plates and not is_wheel(b)]
    cx = np.concatenate([b[2] for b in rest if 'ody' in mat(b)])[:, 0]; cx = (cx.min() + cx.max()) / 2 if gob else 0
    for b in bits: b[2] = b[2] - (cx, 0, 0)
    hubs = {}
    for b in wheels:
        if 'caliper' in low(b[0]) or 'brake' in low(b[0]) or gob and 'tire' not in b[0]: continue
        m = (b[2].min(0) + b[2].max(0)) / 2; hubs[(m[0] > 0, m[2] > 0)] = (m, np.ptp(b[2][:, 1]) / 2)
    hc = np.array([h[0] for h in hubs.values()]); rr = np.mean([h[1] for h in hubs.values()]); front = hc[hc[:, 2] > hc[:, 2].mean()][:, 2].mean(); rear = hc[hc[:, 2] < hc[:, 2].mean()][:, 2].mean(); g0 = hc[:, 1].mean() - rr
    if gob: k = 39.8  # fichier en unités arbitraires
    allp = np.concatenate([b[2] for b in rest]); zlo, zhi = allp[:, 2].min(), allp[:, 2].max(); L = (zhi - zlo) * k; body = np.concatenate([b[2] for b in rest if 'ody' in mat(b)]); W = 2 * np.abs(body[body[:, 1] < g0 + .5 * (body[:, 1].max() - g0)][:, 0]).max() * k; mid = (np.abs(body[:, 0]) < .3 * W / k) & (np.abs(body[:, 2] - (front + rear) / 2) < (.2 if name != 'mule' else 1) * L / k); H = (body[mid][:, 1].max() - g0) * k; R = rr * k
    g_ = min(1.25 * rr, (zhi - front) * .97, (rear - zlo) * .97); za = [zlo, rear - g_, rear + g_, front - g_, front + g_, zhi]; e = .31 * L; zb = [-L / 2, -e - g_ * k, -e + g_ * k, e - g_ * k, e + g_ * k, L / 2]
    if zb[1] <= zb[0] + .01 or zb[4] >= zb[5] - .01: za = [zlo, rear, front, zhi]; zb = [-L / 2, -e, e, L / 2]
    def place(P, N): X = np.stack([P[:, 0] * k, (P[:, 1] - g0) * k, np.interp(P[:, 2], za, zb)], 1); s = (np.interp(P[:, 2] + 1e-3, za, zb) - np.interp(P[:, 2] - 1e-3, za, zb)) / 2e-3 / k; return X, unit(N / np.stack([np.ones(len(P)), np.ones(len(P)), np.maximum(s, .3)], 1))
    for b in rest + plates: b[2], b[3] = place(b[2], b[3])
    lay = OWNED + OWN.get(name, 0); out, glass, cover, inner, helm = [], [], [], [], None
    for nm, m, P, N, U, F in rest:
        mt = m['name']; l = low(nm); f0 = F
        if gob:
            if mt == 'car_glass': glass.append((P, N, F)); continue
            c = facets(pic(m, 'c'), U, F); lum = c.max(1); K = np.full(len(F), 17); lamp = lum > .45; K[lamp & (c[:, 0] > 1.8 * c[:, 1])] = 26; K[lamp & (c[:, 0] > 1.25 * c[:, 2]) & (c[:, 0] <= 1.8 * c[:, 1])] = 25; plate_ = (facets(pic(m, 's'), U, F)[:, 2] > .5) & (c[:, 2] > .5) & (np.abs(P[F].mean(1)[:, 0]) < .3); out.append((P, N, U + (0, 0), F, K, np.where(K >= 25, lay + 1, lay))); continue
        if 'Steering' in nm: helm = (P, N, U, F, np.full(len(F), 19), np.full(len(F), LAYER[mt])); continue
        if 'Interiors' in mt: inner.append((P, N, U, F, np.full(len(F), 19), np.full(len(F), LAYER[mt]))); continue
        if mt.startswith('UCB_Lights'):
            c = facets(pic(m, 'c'), U, F); red = c[:, 0] > 1.9 * np.maximum(c[:, 1], c[:, 2]) + .05; amber = ~red & (c[:, 0] > c[:, 2] * 1.8 + .06); clear = c.max(1) < .22; trans = 'Transperent' in mt; ly = np.full(len(F), LAYER['UCB_Lights_and_Glass'])
            if 'lightbar' in l:
                blue = c[:, 2] > 1.5 * c[:, 0] + .05; x = P[F].mean(1)[:, 0]; K = np.where(red, np.where(x < 0, 28, 30) if name == 'mercy' else 28, np.where(blue, 29, 21)); out.append((P, N, U, F, K, ly)); continue
            lens = any(q in l for q in LENS)
            if trans and not lens: glass.append((P, N, F)); continue
            if trans:
                q = clear & ~red & ~amber
                if q.any(): cover.append((P, N, F[q])); F = F[~q]; red, amber, ly = red[~q], amber[~q], ly[~q]
                if len(F) == 0: continue
            z = P[F].mean(1)[:, 2]; K = np.where(red, 26, np.where(amber, 27, np.where(z > 0, 25, 21)))
            if 'brakelight' in l or 'backlight' in l: K[~amber] = 26
            if 'headlight' in l: K[~amber] = 25
            if 'blinker' in l: K[:] = 27
            if 'reverse' in l: K[:] = 21
            out.append((P, N, U, F, K, ly)); continue
        if mt.startswith('UCB_BOTTOM') or mt.startswith('RB1c'):
            r = facets(pic(m, 'm'), U, F); K = np.where(r[:, 2] > .5, 20, np.where(r[:, 1] < .45, 21, 19)); out.append((P, N, U, F, K, np.full(len(F), LAYER[mt]))); continue
        T = pic(m, 'c'); out.append((P, N, U, F, np.full(len(F), 1 if T is None else 22), np.full(len(F), lay)))
    def join(xs):
        o = 0; r = [[], [], [], [], [], []]
        for x in xs:
            for i in range(6): r[i].append(x[i] + o if i == 3 else x[i])
            o += len(x[0])
        return [np.concatenate(x) for x in r]
    def shell(x): P, N, U, F, K, ly = x; ly = np.where(K == 1, 0, ly); U = np.where(False, U, U); Pv, Nv, Uv, Kv, Fv = weld(P, N, U, K + 100 * ly, F); lv = Kv // 100; Kv = Kv % 100; Uv = np.where(Kv[:, None] == 1, .5, Uv); return Pv, Nv, Uv + np.stack([lv, 0 * lv], 1), Kv, Fv
    J_ = join(out); v = seen(J_[0], J_[3]); e3 = J_[0][J_[3]]; tot = len(v); J_ = J_[:3] + [J_[3][v], J_[4][v], J_[5][v]]; P, N, U, K, F = shell(J_)
    GP = np.concatenate([x[0] for x in glass]); GN = np.concatenate([x[1] for x in glass]); o = np.cumsum([0] + [len(x[0]) for x in glass]); GF = np.concatenate([x[2] + a for x, a in zip(glass, o)])
    cut = GP[GF].mean(1)[:, 1]; keep = cut > (.7 if gob else .56) * GP[:, 1].max(); GF, low_ = GF[keep], GF[~keep]
    # Habitacle, d'après les vitres.
    fn = unit(np.cross(GP[GF[:, 1]] - GP[GF[:, 0]], GP[GF[:, 2]] - GP[GF[:, 0]])); area = np.linalg.norm(np.cross(GP[GF[:, 1]] - GP[GF[:, 0]], GP[GF[:, 2]] - GP[GF[:, 0]]), axis=1); gm = GP[GF].mean(1); side = np.abs(fn[:, 0]) > .7; ahead = fn[:, 2] > .2; ahead &= ~side & (np.abs(gm[:, 0]) < .8 * W / 2); behind = ~side & (gm[:, 1] > gm[ahead][:, 1].min()) & (fn[:, 2] < -.12) & (gm[:, 2] < gm[ahead][:, 2].mean() - .5); pt = lambda m: GP[GF[m]].reshape(-1, 3)
    w = pt(ahead); big = w[:, 1] > w[:, 1].max() - .7; w = w[big]; Zb1 = w[:, 2].max(); Zt1 = w[w[:, 1] > w[:, 1].max() - .04][:, 2].min(); s = pt(side); near = s[(s[:, 2] > Zt1 - .9)]; Yb, Yt = np.percentile(near[:, 1], 4), near[:, 1].max()
    if behind.any(): b_ = pt(behind); Zb0 = b_[:, 2].min(); Zt0 = b_[b_[:, 1] > b_[:, 1].max() - .05][:, 2].max()
    else: Zb0 = s[:, 2].min() - (.35 if name == 'mule' else .1); Zt0 = Zb0 + .05
    Ab = np.median(np.abs(near[near[:, 1] < Yb + .1][:, 0])); At = np.median(np.abs(near[near[:, 1] > Yt - .08][:, 0])); f0 = near[near[:, 1] < Yb + .1][:, 2].max(); f1 = near[near[:, 1] > Yt - .08][:, 2].max(); CfB, CfT = np.clip(Zb1 - f0, .08, .8), np.clip(Zt1 - f1, .05, .6)
    drv = [x for x, b in zip(glass, [b for b in rest if 'Transperent' in mat(b) and not any(q in low(b[0]) for q in LENS)]) if 'glass_driver' in low(b[0])] if not gob else []
    back = drv[0][0][:, 2].min() - .05 if drv else (min(-.2, Zt1 - .95) if gob else near[:, 2].min() - .05)
    print(name, key, 'L %.2f W %.2f H %.2f R %.3f' % (L, W, H, R), 'cabine', [round(float(x), 2) for x in (Zb1, Zt1, Zt0, Zb0, Ab, At, Yb, Yt, CfB, CfT)], 'portière', round(float(back), 2), 'facettes', tot, '→', len(F), flush=True)
    paint = np.isin(K[F[:, 0]], (1, 17, 19, 20, 21, 22)); head = mould(name, L, W, R, P, F[paint], Zb1, Zt1, Zt0, Zb0, Ab, At, Yb, Yt, CfB, CfT, back)
    near_, e0 = (F, 0) if len(F) <= 15000 else slim(P, N, U, F, 15000, (.3, .3, .3, .2, .2)); mid_, e1 = slim(P, N, U, F, 5200, (.3, .3, .3, .3, .3)); far, e2 = distant(P, N, U, F); print('   ', name, 'niveaux', len(near_), len(mid_), len(far), 'écarts', round(e1, 3), round(e2, 3), flush=True)
    c0 = len(GF); GF = np.concatenate([GF, low_])
    for x in cover: GF = np.concatenate([GF, x[2] + len(GP)]); GP = np.concatenate([GP, x[0]]); GN = np.concatenate([GN, x[1]])
    gfar, _ = slim(GP, GN, np.zeros((len(GP), 2)), GF[:c0], 130)
    # Teinte unie par facette de la vue lointaine, pour la qualité la plus basse.
    kk = K[far[:, 0]]; plain = np.select([np.isin(kk, (1, 22)), kk == 20, kk == 25, np.isin(kk, (26, 28, 30)), kk == 27, kk == 29], [0, 2, 5, 6, 7, 4], 1).astype('u1'); img = pic(next(b[1] for b in rest if 'ody' in mat(b)), 'c')
    if name == 'mercy': c = facets(img, U - np.floor(U), far); plain[(kk == 22) & (c[:, 0] > 2 * c[:, 1])] = 3
    if name == 'warden': c = facets(img, U - np.floor(U), far); plain[(kk == 22) & (c.max(1) < .35 * (255 if c.max() > 2 else 1))] = 1
    if gob: sm = facets(goblin(pic, next(b[1] for b in rest if mat(b) == 'car_body')), U - np.floor(U), far); plain[kk == 17] = np.where(sm[kk == 17][:, 1] > .5, 0, 1)
    r_ = [head, mesh(P, N, U, K, near_, mid_, far), mesh(GP, GN, np.zeros((len(GP), 2)), np.zeros(len(GP)), GF, gfar), struct.pack('<i', len(plain)) + plain.tobytes()]
    # Habitacle, volant, place du conducteur.
    if gob:  # habitacle moulé dans la carrosserie, sans volant ni assises : volant de la Trinity, assises ajoutées par le jeu
        more, _ = load('consul', 'trinity', 1); w = next(b for b in more if 'Steering' in b[0]); q = w[2] - (w[2].min(0) + w[2].max(0)) / 2 + (-.39, .72, .42); helm = (q, w[3], w[4], w[5], np.full(len(w[5]), 19), np.full(len(w[5]), LAYER[w[1]['name']])); inner = [(np.array([[0, .2, 0], [0, .2, .001], [.001, .2, 0]]), np.tile([0., 1, 0], (3, 1)), np.full((3, 2), .5), np.array([[0, 1, 2]]), np.array([19]), np.array([LAYER[w[1]['name']]]))]
    if inner:
        I = join(inner); m = I[0][I[3]].mean(1)
        T = I[0][I[3]]; hc_ = (helm[0].min(0) + helm[0].max(0)) / 2; hp = helm[0] - hc_; ev, ax = np.linalg.eigh(hp.T @ hp); nrm = ax[:, 0] * np.sign(ax[2, 0]); tilt = float(np.arctan2(-nrm[1], nrm[2])); hr = np.linalg.norm(hp, axis=1).max(); hx = hc_[0]
        t = ray(T, np.array([hx, hc_[1] + .1, hc_[2] - .42]), np.array([1e-6, -1, 1e-6]), True); cush = hc_[1] + .1 - t if t else .45; t = ray(T, np.array([hx, cush + .32, hc_[2] - .2]), np.array([1e-6, 1e-6, -1.]), True); zb_ = hc_[2] - .2 - t if t else hc_[2] - .8; print('   ', name, 'volant', hc_.round(2), 'incliné', round(tilt, 2), 'rayon', round(float(hr), 3), 'assise', round(float(cush), 2), 'dossier', round(float(zb_), 2), flush=True)
        if gob: cush, zb_ = .34, -.16; t = ray(P[F], np.array([hx, .6, .3]), np.array([1e-6, -1, 1e-6]), True); Tf = P[F]
        if name in ('mercy', 'mule'): I[3], I[4], I[5] = (x[m[:, 2] > zb_ - .5] for x in I[3:])
        T = P[F] if gob else T; t = ray(T, np.array([hx, cush + .1, hc_[2] + .12]), np.array([1e-6, -1, 1e-6]), True); floor = cush + .1 - t if t else cush - .3; t = ray(T, np.array([hx, floor + .12, hc_[2] + .05]), np.array([1e-6, 1e-6, 1.]), True); wall = np.clip(hc_[2] + .05 + t if t else hc_[2] + .5, hc_[2] + .42, hc_[2] + .72); print('   ', name, 'plancher', round(float(floor), 2), 'cloison', round(float(wall), 2))
        q = np.array([[1, 0, 0], [0, np.cos(tilt), np.sin(tilt)], [0, -np.sin(tilt), np.cos(tilt)]]); ip = shell(I); hs = shell([hp @ q.T, helm[1] @ q.T] + list(helm[2:])); r_ += [struct.pack('<i', 1), mesh(*ip[:4], ip[4]), mesh(*hs[:4], hs[4]), np.array([*hc_, tilt, hr, cush, zb_, floor, wall], '<f4').tobytes()]
    else: r_ += [struct.pack('<i', 0)]
    # Roue avant droite, centrée sur son moyeu.
    ws = [b for b in wheels if ('FR' in b[0] if not gob else 'FR' in b[0] and 'brake' not in b[0])]; hub = next(h[0] for q, h in hubs.items() if h[0][0] > 0 and h[0][2] > (front + rear) / 2); xs = []
    for nm, m, Pw, Nw, U, F in ws:
        Pw = (Pw - hub) * k
        if gob and m['name'] == 'car_tire': K = np.full(len(F), 24); U = U * 0 + .5; ly = np.zeros(len(F), int)
        elif gob: K = np.full(len(F), 17); ly = np.full(len(F), lay)
        else: r = facets(pic(m, 'm'), U, F); K = np.where(r[:, 2] > .5, 20, 19); ly = np.full(len(F), LAYER[m['name']])
        xs.append((Pw, Nw, U, F, K, ly))
    if gob:
        x = join(xs); x[3], x[4], x[5] = x[3], x[4], x[5]; wv = shell(x); wn, _ = slim(wv[0], wv[1], wv[2], wv[4], 1500)
    else: wv = shell(join(xs)); wn = wv[4]
    used, inv = np.unique(wn, return_inverse=True); r_ += [struct.pack('<i', 1), mesh(wv[0][used], wv[1][used], wv[2][used], wv[3][used], inv.reshape(-1, 3))]
    pf = [(b[2].min(0) + b[2].max(0)) / 2 for b in plates]; f_ = next((p + (0, 0, 0) for p in pf if p[2] > 0), None); b_ = next((p for p in pf if p[2] < 0), None); r_ += [np.array([*(f_ if f_ is not None else (0, 0, 0)), *(b_ if b_ is not None else (0, 0, 0))], '<f4').tobytes()]; return name, (L, W, H, R), b''.join(r_)


def goblin(pic, m):
    """Couche de la Goblin : nuance (ombre peinte), peinture (reflet vert), chrome."""
    s, c, o = pic(m, 's'), pic(m, 'c'), pic(m, 'o'); green = np.clip((s[..., 1] - s[..., 0] * 1.5) / .15, 0, 1); white = (s.min(2) > .75) & (c.max(2) > .4); return np.stack([np.where(green > .5, .55 + .45 * o[..., 0], np.clip(lin(c).max(2) * 1.4, 0, 1) ** (1 / 2.2)), green, white * 1.], 2)


def sheets():
    """Couches communes et livrées."""
    r = {}
    for name, key, k in RIDES:
        bits, pic = load(name, key, k)
        for b in bits:
            n = b[1]['name']
            if n in LAYER and LAYER[n] not in r:
                T = pic(b[1], 'c').copy()
                if n.startswith('RB1c'): y, x = np.mgrid[:SIDE, :SIDE] / SIDE; d = np.hypot(x - .415, y - .605); q = (d > .29) & (d < .415); T[q] = np.median(T[q], 0)  # flanc du pneu sans inscriptions
                r[LAYER[n]] = T
            if 'ody' in n and name in OWN and OWNED + OWN[name] not in r: r[OWNED + OWN[name]] = goblin(pic, b[1]) if name == 'goblin' else pic(b[1], 'c')
            if n == 'car_body' and name == 'goblin': r[OWNED + OWN[name] + 1] = pic(b[1], 'c')
    return [r[i] for i in range(BASE, OWNED + 5)]


if __name__ == '__main__':
    todo = [c for c in RIDES if not ONLY or c[0] in ONLY]
    with ProcessPoolExecutor(4) as ex: got = list(ex.map(ride, todo))
    for n, d, b in got: print('fiche', n, '%.2f %.2f %.2f %.3f' % d, len(b) // 1024, 'Ko')
    if ONLY: sys.exit()
    recs, top = cars.pack(); recs += [b for _, _, b in got]; open(OUT + '/cars.bin', 'wb').write(struct.pack('<i', len(recs)) + b''.join(recs)); top += sheets(); print(len(top), 'couches'); rows = (len(top) + 3) // 4; sheet = np.zeros((SIDE * rows, SIDE * 4, 3))
    for i, t in enumerate(top): y, x = divmod(i, 4); sheet[y * SIDE:(y + 1) * SIDE, x * SIDE:(x + 1) * SIDE] = t
    Image.fromarray((sheet * 255 + .5).clip(0, 255).astype('u1')).save(OUT + '/cars.jpg', quality=90, subsampling=0)
