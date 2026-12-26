"""
Quartier néon : la ville « Cyberpunk City » (1,4 million de triangles, 12 images géantes) ramenée à ce qu'un téléphone peut afficher.
Usage : python3 -I neon.py <cyberpunk_city.glb> <dossier assets du jeu>
- le petit mobilier et les véhicules posés dans la rue sont ôtés (le jeu a les siens), le reste est allégé avec niveaux de détail ;
- toutes les publicités, enseignes et marques réelles sont remplacées par des affiches inventées, dessinées ici ;
- la lueur des enseignes sur les rues et les murs est calculée une fois pour toutes, sommet par sommet.
Produit neon.bin, neon_color.jpg (4 couches de 2048 points) et neon_low.jpg (512 points). Auteur et licence : README.
"""
import os, random, struct, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from guests import Glb, mo
Image.MAX_IMAGE_PIXELS = None
SRC, OUT = sys.argv[1:3]; L = 2048; FONT = OUT + '/fonts/barlow-700.woff2'
FACADE, GLASS, ADS, ROAD = range(4)                       # couches de la planche
WALL, SCREEN, BLIND, PLAIN, TUBE, FLOOR = range(6)        # genres : façade, affiche lumineuse, mur nu à fenêtres, uni, néon, sol
DIAG = len(sys.argv) > 3; font = lambda n: ImageFont.truetype(FONT, n)

# ---- Affiches inventées ------------------------------------------------------------------------------------------------
WIDE = [('HALO COLA', 'TASTE THE GLOW'), ('MARLOW AIR', 'FLY PAST THE CAPE'), ('NEON QUARTER', 'OPEN ALL NIGHT'), ('VESPER GT', 'BORN AFTER DARK'), ('GULL RADIO', 'TURN THE NIGHT UP'), ('PULSE ARCADE', 'INSERT COIN')]
SQUARE = [('ORBIT', 'NOODLES'), ('KIRO', 'ROBOTICS'), ('LUMEN', 'PHONES'), ('9TH WAVE', 'RECORDS')]
TALL = ['ARCADE', 'HOTEL', 'KARAOKE', 'DRIFT', 'RAMEN', 'CINEMA']; PORTRAIT = ('NIGHT', 'RUNNERS')
INKS = [((16, 8, 44), (255, 40, 150), (70, 240, 255)), ((4, 22, 44), (60, 220, 255), (255, 230, 90)), ((40, 4, 30), (255, 210, 60), (255, 70, 120)), ((6, 34, 34), (90, 255, 170), (255, 255, 255)), ((30, 10, 60), (190, 110, 255), (255, 150, 60)), ((50, 10, 8), (255, 110, 50), (255, 240, 200))]
def grad(w, h, a, b): t = np.linspace(0, 1, h)[:, None, None]; return Image.fromarray((np.array(a) * (1 - t) + np.array(b) * t + np.zeros((h, w, 1))).clip(0, 255).astype(np.uint8))
def fit(text, w, h):
    n = h
    while n > 8:
        b = font(n).getbbox(text)
        if b[2] - b[0] <= w and b[3] - b[1] <= h: return n
        n -= 4
    return n
def neon(im, xy, text, n, c, glow=9):
    g = Image.new('RGB', im.size); ImageDraw.Draw(g).text(xy, text, fill=c, font=font(n), anchor='mm'); a = np.asarray(im).astype(float) + np.asarray(g.filter(ImageFilter.GaussianBlur(glow))).astype(float) * 1.5; im = Image.fromarray(a.clip(0, 255).astype(np.uint8)); ImageDraw.Draw(im).text(xy, text, fill=tuple(int(x + (255 - x) * .65) for x in c), font=font(n), anchor='mm'); return im
def skyline(d, w, h, base, c, k):
    x = 0; r = random.Random(k)
    while x < w: b = r.randint(w // 26 + 6, w // 12 + 10); t = r.uniform(.12, .55) * h; d.rectangle((x, base - t, x + b, base), fill=c); x += b + r.randint(0, 8)
def poster(w, h, title, line, k):
    dark, hot, cold = INKS[k % 6]; im = grad(w, h, dark, tuple(int(x * .55) for x in hot)); d = ImageDraw.Draw(im); s = min(w, h); kind = k % 5
    if kind == 0: d.ellipse((w * .72 - s * .42, h * .5 - s * .42, w * .72 + s * .42, h * .5 + s * .42), fill=hot); [d.rectangle((0, h * (.52 + i * .07), w, h * (.535 + i * .07)), fill=dark) for i in range(7)]
    elif kind == 1: [d.line((w * .5, h * .62, w * (i / 12 * 3 - 1), h), fill=cold, width=3) for i in range(13)]; [d.line((0, h * (.62 + .38 * (i / 6) ** 2), w, h * (.62 + .38 * (i / 6) ** 2)), fill=cold, width=3) for i in range(7)]
    elif kind == 2: skyline(d, w, h, h, tuple(int(x * .3) for x in cold), k); skyline(d, w, h, h, dark, k + 9)
    elif kind == 3: [d.ellipse((w * .5 - r, h * .5 - r, w * .5 + r, h * .5 + r), outline=tuple(int(x * .7) for x in hot), width=max(4, s // 40)) for r in range(s // 8, w, s // 7)]
    else: [d.polygon([(i * s * .36 - s * .3, h), (i * s * .36 - s * .12, h), (i * s * .36 + s * .4, 0), (i * s * .36 + s * .22, 0)], fill=tuple(int(x * (.35 + .1 * (i % 3))) for x in hot)) for i in range(int(w / s * 3) + 3)]
    im = neon(im, (w / 2, h * .42), title, fit(title, w * .88, h * .42), cold); im = neon(im, (w / 2, h * .80), line, fit(line, w * .7, h * .16), hot, 5); d = ImageDraw.Draw(im); d.rectangle((3, 3, w - 4, h - 4), outline=cold, width=5); return im
def tall(w, h, text, k):
    dark, hot, cold = INKS[k % 6]; im = grad(w, h, dark, tuple(x // 2 for x in dark)); s = h * .9 / len(text)
    for i, c in enumerate(text): im = neon(im, (w / 2, h * .05 + s * (i + .5)), c, int(min(s * 1.05, w * .85)), hot if k % 2 else cold)
    ImageDraw.Draw(im).rectangle((5, 5, w - 6, h - 6), outline=cold if k % 2 else hot, width=8); return im
ads = Image.new('RGB', (L, L)); SLOTS = []
def put(im, x, y): ads.paste(im, (x, y)); a = np.asarray(im).astype(float) / 255; SLOTS.append((im.size[0] / im.size[1], ((x + 3) / L, (y + 3) / L, (im.size[0] - 6) / L, (im.size[1] - 6) / L), (a ** 2.2).mean((0, 1))))
for i, (a, b) in enumerate(WIDE): put(poster(1024, 256, a, b, i), i % 2 * 1024, i // 2 * 256)
for i, (a, b) in enumerate(SQUARE): put(poster(512, 512, a, b, i + 1), i * 512, 768)
for i, a in enumerate(TALL): put(tall(256, 768, a, i), i * 256, 1280)
put(poster(512, 768, *PORTRAIT, 7), 1536, 1280)

def shopfront(w, h, k):
    """Rez-de-chaussée inventé : vitrines allumées sous une enseigne."""
    r = random.Random(k); im = grad(w, h, (26, 27, 34), (14, 14, 18)); d = ImageDraw.Draw(im); names = ['BYTE BAR', 'KIOSK 24', 'SODA LAB', 'RETRO', 'NOODLE', 'VINYL', 'TEA HOUSE', 'GADGETS', 'SNEAKERS', 'COMICS']; n = max(1, round(w / h / 1.1)); s = w / n
    for i in range(n):
        warm = r.choice([(255, 196, 120), (150, 220, 255), (255, 140, 190), (190, 255, 200)]); x0, x1 = i * s + s * .06, (i + 1) * s - s * .06; pane = grad(int(x1 - x0), int(h * .55), tuple(int(c * .55) for c in warm), tuple(int(c * .28) for c in warm)); im.paste(pane, (int(x0), int(h * .42)))
        for j in range(r.randint(3, 6)): a = r.uniform(x0, x1 - s * .1); t = h * r.uniform(.55, .85); d.rectangle((a, t, a + s * r.uniform(.05, .12), h * .97), fill=tuple(int(c * .12) for c in warm))
        for j in range(1, 4): d.line((x0 + (x1 - x0) * j / 4, h * .42, x0 + (x1 - x0) * j / 4, h * .97), fill=(18, 18, 22), width=max(2, int(h / 60)))
        t = r.choice(names); im = neon(im, ((x0 + x1) / 2, h * .24), t, fit(t, (x1 - x0) * .85, h * .24), r.choice(INKS)[1], max(2, h // 40)); d = ImageDraw.Draw(im)
    return im
def sheet(g):
    out = Image.new('RGB', (L * 2, L * 2)); f = g.image(7).resize((L, L), Image.LANCZOS); q = L / 1932
    for k, (x0, y0, x1, y1) in enumerate([(255, 118, 645, 249), (930, 98, 1463, 174), (693, 174, 1463, 236), (970, 712, 1352, 788), (1700, 616, 1916, 681), (582, 1174, 928, 1315), (1688, 1290, 1906, 1348)]): b = [round(v * q) for v in (x0, y0, x1, y1)]; f.paste(shopfront(b[2] - b[0], b[3] - b[1], k), b[:2])
    for x0, y0, x1, y1, c in [(1483, 140, 1537, 258, (40, 46, 58)), (745, 680, 896, 706, (60, 58, 70)), (745, 886, 896, 938, (34, 36, 48)), (1204, 680, 1233, 711, (56, 62, 60)), (1100, 858, 1136, 926, (74, 80, 90)), (1574, 829, 1776, 928, (52, 46, 48)), (1200, 976, 1280, 1017, (70, 70, 78)), (1660, 1176, 1907, 1290, (86, 110, 122)), (1177, 1682, 1470, 1713, (120, 114, 104)), (384, 1544, 430, 1558, (60, 58, 44)), (437, 1126, 509, 1291, (30, 32, 40))]: ImageDraw.Draw(f).rectangle([round(v * q) for v in (x0, y0, x1, y1)], fill=c)
    # Façades plus froides et plus sombres : le quartier vit de ses néons. Les fonds noirs des images sont remplis par leurs voisins.
    def tone(im, k, blue): a = np.asarray(im).astype(float); g = a.mean(2, keepdims=True); return Image.fromarray(((a * .6 + g * .4) * k * np.array(blue)).clip(0, 255).astype(np.uint8))
    v = g.image(10).resize((L, L), Image.LANCZOS); b = [round(z * 2.56) for z in (706, 708, 796, 778)]; v.paste(shopfront(b[2] - b[0], b[3] - b[1], 11), b[:2])
    r = g.image(5).resize((L, L), Image.LANCZOS); out.paste(tone(f, .95, (.94, .98, 1.1)), (0, 0)); out.paste(tone(v, 1, (.92, 1, 1.12)), (L, 0)); out.paste(ads, (0, L)); out.paste(tone(r, .75, (.96, .98, 1.08)), (L, L)); return out

# ---- Géométrie ---------------------------------------------------------------------------------------------------------
KIND = {0: SCREEN, 1: SCREEN, 12: SCREEN, 14: SCREEN, 9: WALL, 10: WALL, 13: WALL, 6: FLOOR, 15: TUBE}; LAYER = {9: FACADE, 10: FACADE, 13: GLASS, 6: ROAD}
INK = {2: (.30, .34, .41), 3: (.16, .24, .36), 4: (.09, .10, .16), 5: (.030, .032, .042), 7: (.022, .022, .032), 8: (.12, .14, .175), 11: (.09, .10, .13), 15: (1, .16, .62)}; SCALE = 10.
def pieces(P, F):
    _, u = np.unique(np.round(P, 4), axis=0, return_inverse=True); u = u.ravel(); G = u[F]; n = u.max() + 1; a = np.concatenate([G[:, 0], G[:, 1]]); b = np.concatenate([G[:, 1], G[:, 2]]); return connected_components(coo_matrix((np.ones(len(a), 'i1'), (a, b)), (n, n)), directed=False)[1][G[:, 0]]
def bounds(P, F, lab): n = lab.max() + 1; lo = np.full((n, 3), 1e9); hi = -lo; [(np.minimum.at(lo, lab, P[F[:, k]]), np.maximum.at(hi, lab, P[F[:, k]])) for k in range(3)]; return lo, hi
def main():
    g = Glb(SRC); V = {k: [] for k in ('p', 'n', 'uv', 'lay', 'kind', 'ink')}; lights = []; hard = []; dropped = 0
    for i, x in enumerate(g.j['nodes']):
        if 'mesh' not in x: continue
        for q in g.j['meshes'][x['mesh']]['primitives']:
            m = q['material']; at = q['attributes']; M = g.at(i); P = (g.read(at['POSITION']).astype(float) @ M[:3, :3].T + M[:3, 3]) * SCALE; N = g.read(at['NORMAL']).astype(float) @ np.linalg.inv(M[:3, :3]); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9); U = g.read(at['TEXCOORD_0']).astype(float) if 'TEXCOORD_0' in at else np.zeros((len(P), 2)); F = g.read(q['indices']).reshape(-1, 3).astype(int); lab = pieces(P, F); lo, hi = bounds(P, F, lab); size = np.linalg.norm(hi - lo, axis=1); kind = KIND.get(m, PLAIN)
            if kind != FLOOR: keep = (size > (2.2 if kind in (SCREEN, WALL) else 3.2)) & ~((hi[:, 1] < 6.5) & (size < 16) & (kind != WALL)); ok = keep[lab]; dropped += (~ok).sum(); F = F[ok]; lab = lab[ok]
            if not len(F): continue
            if DIAG: t = np.bincount(lab); b = np.argsort(-t)[:3]; print(i, m, kind, len(F), 'morceaux', (t > 0).sum(), [(int(t[z]), size[z].round(1), (hi - lo)[z].round(1).tolist(), ((lo + hi) / 2)[z].round(0).tolist()) for z in b])
            if kind == PLAIN:  # pièces unies (barres, corniches, antennes) : la forme seule compte, normales à plat ensuite
                w, inv = np.unique(P[F].reshape(-1, 3).round(3), axis=0, return_inverse=True); ix = inv.ravel().astype(np.uint32); d = np.zeros(len(ix), np.uint32); was = len(F)
                n = mo.simplify(d, ix, np.ascontiguousarray(w, np.float32), target_index_count=max(36, len(ix) // 9), target_error=.45, options=mo.SIMPLIFY_ERROR_ABSOLUTE | mo.SIMPLIFY_PRUNE); ix = d[:n]
                if n > 2400 * 3: d = np.zeros(n, np.uint32); n = mo.simplify_sloppy(d, ix, np.ascontiguousarray(w, np.float32), target_index_count=n // 2, target_error=.02); ix = d[:n] if n else ix
                F = ix.reshape(-1, 3).astype(int); P = w; F = F[np.linalg.norm(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]), axis=1) > 1e-4]; lab = pieces(P, F); lo, hi = bounds(P, F, lab); size = np.linalg.norm(hi - lo, axis=1); c = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); c /= np.linalg.norm(c, axis=1, keepdims=True); P = P[F].reshape(-1, 3); N = np.repeat(c, 3, 0); U = np.zeros((len(P), 2)); F = np.arange(len(P)).reshape(-1, 3)
                if DIAG: print('   uni', was, '->', len(F))
            Fn = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); area = np.linalg.norm(Fn, axis=1) / 2; vn = N[F].mean(1); Fn = Fn / np.maximum(area[:, None] * 2, 1e-12); Fn *= np.where((Fn * vn).sum(1) < 0, -1, 1)[:, None]
            tri = dict(p=P[F], n=N[F], uv=U[F], lay=np.full(len(F), LAYER.get(m, ADS)), kind=np.full(len(F), kind), ink=np.tile(INK.get(m, (1, 1, 1)), (len(F), 1)).astype(float))
            if kind == PLAIN:  # grands murs nus : le jeu y dessine des fenêtres
                tall_ = (hi - lo)[lab]; tri['kind'][(tall_[:, 1] > 14) & (np.minimum(tall_[:, 0], tall_[:, 2]) > 6) & (np.abs(Fn[:, 1]) < .3)] = BLIND
            if kind == SCREEN:  # chaque pan d'affiche reçoit une affiche inventée, à l'endroit
                ang = np.round(np.arctan2(Fn[:, 2], Fn[:, 0]) / (np.pi / 4)).astype(int) % 8; ang[np.abs(Fn[:, 1]) > .75] = 9
                for l in np.unique(lab):
                    for a in np.unique(ang[lab == l]):
                        s = np.where((lab == l) & (ang == a))[0]; n = (Fn[s] * area[s, None]).sum(0); w = P[F[s]].reshape(-1, 3); r = np.cross((0, 1, 0), n); r[1] = 0
                        if a == 9 or np.linalg.norm(r) < 1e-6: tri['kind'][s] = PLAIN; tri['ink'][s] = (.03, .03, .045); continue
                        r /= np.linalg.norm(r); h = w @ r; y = w[:, 1]; o = U[F[s]].reshape(-1, 2); W_, H_ = np.ptp(h), np.ptp(y)
                        if min(W_, H_) < .7 or area[s].sum() < 1.5: tri['kind'][s] = PLAIN; tri['ink'][s] = (.03, .03, .045); continue
                        c = np.linalg.lstsq(np.stack([h - h.mean(), y - y.mean()], 1), o - o.mean(0), rcond=None)[0].T
                        if np.linalg.det(c) > 1e-12: h = -h  # l'image d'origine dit de quel côté on la lit
                        near = sorted(range(len(SLOTS)), key=lambda t: abs(np.log(SLOTS[t][0] / (W_ / H_))) + .35 * random.Random(f'{l}/{a}/{t}/{m}').random())[0]; _, (u0, v0, du, dv), col = SLOTS[near]; tri['uv'][s] = np.stack([u0 + (h - h.min()) / W_ * du, v0 + (y.max() - y) / H_ * dv], 1).reshape(-1, 3, 2); lights.append((w.mean(0), n / np.linalg.norm(n), col * area[s].sum()))
            if kind == TUBE: [lights.append((P[F[lab == l]].reshape(-1, 3).mean(0), None, np.array(INK[15]) * min(area[lab == l].sum(), 8) * .5)) for l in np.unique(lab)]
            if kind == FLOOR: p = tri['p']; p[..., 1] = np.where(p[..., 1] < .35, 0, p[..., 1])  # à plat : on marche et on roule sur le sol du jeu
            if kind == FLOOR:  # sol : plat, et assez fin pour porter la lueur des enseignes
                for _ in range(8):
                    p = tri['p']; e = np.linalg.norm(p - p[:, [1, 2, 0]], axis=2); k = e.argmax(1); big = e.max(1) > 6
                    if not big.any(): break
                    rest = {z: v[~big] for z, v in tri.items()}; o = np.stack([k, (k + 1) % 3, (k + 2) % 3], 1)[big]; R = np.arange(big.sum())[:, None]; new = {}
                    for z, v in tri.items():
                        v = v[big]
                        if v.ndim == 3: v = v[R, o]; mid = (v[:, 0] + v[:, 1]) / 2; new[z] = np.concatenate([np.stack([v[:, 0], mid, v[:, 2]], 1), np.stack([mid, v[:, 1], v[:, 2]], 1)])
                        else: new[z] = np.concatenate([v, v])
                    tri = {z: np.concatenate([rest[z], new[z]]) for z in tri}
            if kind in (WALL, PLAIN, SCREEN): b = (size[lab] > 12); hard.append(P[F[b]])
            for z, v in tri.items(): V[z].append(v)
    V = {z: np.concatenate(v) for z, v in V.items()}; print('gardés', len(V['p']), 'ôtés', dropped, 'enseignes', len(lights)); print('sol', np.percentile(V['p'][V['kind'] == FLOOR][..., 1], [0, 5, 50, 95, 100]).round(2))
    c = (V['p'].reshape(-1, 3).min(0) + V['p'].reshape(-1, 3).max(0)) / 2; c[1] = 0; V['p'] = V['p'] - c; H = np.concatenate(hard) - c; pts = [(p - c, n, k) for p, n, k in lights]; print('emprise', V['p'].reshape(-1, 3).min(0).round(1), V['p'].reshape(-1, 3).max(0).round(1))
    cent = V['p'].mean(1); cell = np.clip((cent[:, 0] + 150) // 50, 0, 5).astype(int) * 2 + (cent[:, 2] > 0); out = []; tot = np.zeros(6, int)
    for k in range(12):
        s = cell == k
        if not s.any(): continue
        n3 = s.sum() * 3; row = np.concatenate([V['p'][s].reshape(-1, 3).round(3), V['uv'][s].reshape(-1, 2).round(5), V['n'][s].reshape(-1, 3).round(1), np.repeat(np.stack([V['lay'][s], V['kind'][s]], 1), 3, 0), np.repeat(V['ink'][s], 3, 0)], 1); row, inv = np.unique(row, axis=0, return_inverse=True); ix = inv.ravel().astype(np.uint32); P, U, N, lk, ink = row[:, :3], row[:, 3:5], row[:, 5:8], row[:, 8:10], row[:, 10:]; N = N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
        tiled = np.isin(lk[:, 1], (PLAIN, BLIND, TUBE)); U = np.where(tiled[:, None], 0, U); pos = np.ascontiguousarray(P, np.float32); att = np.ascontiguousarray(np.concatenate([N * .5, U * 60, lk[:, 1:2] * 3], 1), np.float32); aw = np.array([.5, .5, .5, 1, 1, 1], np.float32); lock = (lk[:, 1] == FLOOR).astype(np.uint8); lods = []; cur = ix; fl = lk[:, 1] == FLOOR
        def simp(ix, n, err, soft=1.): d = np.zeros(len(ix), np.uint32); e = np.zeros(1, np.float32); j = mo.simplify_with_attributes(d, ix, pos, att, aw * soft, vertex_lock=lock if soft == 1 else lock * 0, target_index_count=int(n) * 3, target_error=err, options=mo.SIMPLIFY_ERROR_ABSOLUTE | mo.SIMPLIFY_PRUNE, result_error=e); return d[:j].copy(), float(e[0])
        for t, err, soft in ((11000, .35, 1.), (11000, .8, .999), (11000, 1.6, .5), (4500, 1.6, .3), (1500, 4, .12), (500, 9, .05)):
            if t == 11000 and lods and len(lods[-1][1]) <= 14000 * 3: continue
            nx, e = simp(cur, t, err, soft)
            if t == 11000 and lods: lods.clear()  # encore trop lourd : on recommence, moins fin
            e = max(e, lods[-1][0] * 1.6 if lods else 0)
            if lods and len(nx) > len(lods[-1][1]) * .85: continue
            lods.append((e, nx)); cur = nx
        use = np.unique(lods[0][1]); re = np.zeros(len(P), int); re[use] = np.arange(len(use)); assert len(use) < 65536; P, U, N, lk, ink = P[use], U[use], N[use], lk[use], ink[use]; glow = np.zeros((len(P), 3))
        for p, n, col in pts:
            d = p - P; r2 = (d ** 2).sum(1) + 6; near = r2 < 90 ** 2; dd = d / np.sqrt(r2)[:, None]; w = np.clip((dd * N).sum(1) * .85 + .15, 0, 1) / r2 * near
            if n is not None: w = w * np.clip(-(dd @ n) * .9 + .1, 0, 1)
            glow += w[:, None] * col
        glow = np.sqrt(np.clip(glow * 1.6, 0, 1)); lit = np.isin(lk[:, 1], (SCREEN, TUBE)); lo, hi = P.min(0), P.max(0); b = struct.pack('<ii', len(P), len(lods)) + np.concatenate([lo, hi]).astype('<f4').tobytes() + ((P - lo) / (hi - lo) * 65535 + .5).astype('<u2').tobytes() + (N * 127).round().astype('i1').tobytes() + (np.clip(U, 0, 1) * 65535).astype('<u2').tobytes() + (lk[:, 0] + 8 * lk[:, 1]).astype('u1').tobytes() + (np.sqrt(np.clip(ink, 0, 1)) * 255).astype('u1').tobytes() + (np.where(lit[:, None], 0, glow) * 255).astype('u1').tobytes()
        for e, ix in lods: r = re[ix].astype(np.uint32); d = np.zeros_like(r); mo.optimize_vertex_cache(d, r, len(r), len(P)); b += struct.pack('<fi', e, len(r)) + d.astype('<u2').tobytes()
        tot[:len(lods)] += [len(x) // 3 for _, x in lods]; print(k, 'sommets', len(P), 'triangles', [len(x) // 3 for _, x in lods], [round(e, 2) for e, _ in lods]); out.append(b)
    # Volumes durs : murs et grands panneaux, très simplifiés.
    p, inv = np.unique(H.reshape(-1, 3).round(1), axis=0, return_inverse=True); ix = inv.ravel().astype(np.uint32); pos = np.ascontiguousarray(p, np.float32); d = np.zeros(len(ix), np.uint32); e = np.zeros(1, np.float32); n = mo.simplify(d, ix, pos, target_index_count=6000 * 3, target_error=.8, options=mo.SIMPLIFY_ERROR_ABSOLUTE | mo.SIMPLIFY_PRUNE, result_error=e); T = p[d[:n]].reshape(-1, 3, 3); T = T[np.linalg.norm(np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]), axis=1) > .3]; print('volumes durs', len(T), 'triangles, écart', e[0])
    with open(OUT + '/neon.bin', 'wb') as f: f.write(b'MBN1' + struct.pack('<ii', len(out), len(T)) + b''.join(out) + T.astype('<f4').tobytes())
    im = sheet(g); im.save(OUT + '/neon_color.jpg', quality=86); im.resize((1024, 1024), Image.LANCZOS).save(OUT + '/neon_low.jpg', quality=86); print('total', tot, os.path.getsize(OUT + '/neon.bin') // 1000, 'ko', os.path.getsize(OUT + '/neon_color.jpg') // 1000, 'ko')
if __name__ == '__main__': main()
