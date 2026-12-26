"""
Voitures : le « Generic passenger car pack » de Comrade1280 (dix voitures sans marque) remis aux cotes du jeu.
Usage : python3 -I cars.py <pack.glb> <dossier assets du jeu>
Chaque voiture est tournée, mise à l'échelle de sa fiche (longueur, largeur, hauteur, rayon et place des roues), débarrassée du couvercle
noir qui ferme l'habitacle, puis rangée dans cars.bin avec une version lointaine et un moulage de sa tôle (pour y poser plaques, bandes et
pièces de préparation). cars.jpg : une couche par voiture ; rouge = nuance, vert = part peinte à la couleur du véhicule, bleu = métal ;
première couche : les optiques. Les roues du pack ne sont pas reprises (celles du jeu se changent à l'atelier). Auteur et licence : README.
Repère écrit : x à droite, y en haut, z vers l'avant.
"""
import os, struct, sys
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from guests import Glb, mo
SRC, OUT = sys.argv[1:3]; SIDE = 1024
# véhicule du jeu, voiture du pack, longueur, largeur, hauteur, rayon des roues (mêmes valeurs que core/Economy.cs)
CARS = [('minnow', 'Hatchback', 3.9, 1.70, 1.45, .31), ('vesper', 'Sport', 4.5, 1.98, 1.12, .34), ('ridgeback', 'SUV', 4.8, 2.0, 1.85, .40), ('drover', 'Pickup', 5.2, 1.98, 1.80, .41), ('cab', 'Sedan', 4.6, 1.82, 1.50, .33), ('warden', 'Sedan', 4.8, 1.90, 1.45, .34), ('sentry', 'Offroad', 4.8, 2.05, 1.90, .44), ('sable', 'Coupe', 4.42, 1.73, 1.29, .315),
        ('pip', 'Compact', 3.5, 1.62, 1.40, .27), ('consul', 'Sedan', 4.55, 1.80, 1.42, .32), ('meadow', 'Wagon', 4.6, 1.80, 1.47, .32), ('haven', 'minivan', 4.7, 1.85, 1.80, .33), ('badger', 'Offroad', 4.1, 1.90, 1.66, .375)]
FLIP = {'Offroad', 'SUV'}  # feux blancs arrière plus nombreux que les phares : l'avant se devine mal
ORDER = ['Compact', 'Coupe', 'Hatchback', 'minivan', 'Offroad', 'Pickup', 'Sedan', 'Sport', 'SUV', 'Wagon']
g = Glb(SRC); J = g.j; lin = lambda c: np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


def prims():
    for i, n in enumerate(J['nodes']):
        if 'mesh' not in n: continue
        q = J['meshes'][n['mesh']]['primitives'][0]; a = q['attributes']; M = g.world[i]; P = g.read(a['POSITION']).astype(float); P = P @ M[:3, :3].T + M[:3, 3]
        yield n['name'], P, unit(g.read(a['NORMAL']).astype(float) @ np.linalg.inv(M[:3, :3])), g.read(a['TEXCOORD_0']).astype(float) if 'TEXCOORD_0' in a else np.zeros((len(P), 2)), g.read(q['indices']).reshape(-1, 3).astype(int), J['materials'][q['material']]


ALL = list(prims()); SHEET = {}
def source(m, k): t = m['pbrMetallicRoughness'].get(k); return None if t is None else J['textures'][t['index']]['source']


def layer(m):
    """Couche d'une carrosserie : la peinture se reconnaît à la carte de matière (lisse et non métallique, rouge vif) ou, pour la voiture de sport, au rose vif."""
    c = lin(np.asarray(g.image(source(m, 'baseColorTexture')).resize((SIDE, SIDE), Image.LANCZOS)).astype(float) / 255).max(2); r = np.asarray(g.image(source(m, 'metallicRoughnessTexture')).convert('RGB').resize((SIDE, SIDE), Image.BOX)).astype(float) / 255
    ro, me = r[..., 1], r[..., 2]; sport = np.median(me[ro < .2]) > .4; paint = np.clip((.33 - ro) / .12, 0, 1) * (np.clip((.9 - me) / .1, 0, 1) if sport else np.clip((.45 - me) / .2, 0, 1)); chrome = np.clip((me - .9) / .08, 0, 1) * (ro < .5) if sport else np.clip((me - .75) / .2, 0, 1) * (ro < .5)
    ref = np.percentile(c[paint > .9], 88); shade = np.where(paint > .5, np.clip(c / ref, 0, 1) ** .6, np.clip(c * 1.6, 0, 1)); print('  peinture', round(paint.mean(), 2), 'chrome', round(chrome.mean(), 3), 'teinte de référence', round(ref, 3)); return np.stack([shade ** (1 / 2.2), paint, chrome], 2)


def ray(T, o, d, first=False):
    """Distances des points touchés par le rayon o + t d (t > 0) : la plus lointaine, ou None."""
    a = T[:, 0]; e1 = T[:, 1] - a; e2 = T[:, 2] - a; h = np.cross(d, e2); k = np.einsum('ij,ij->i', e1, h); ok = np.abs(k) > 1e-10; f = np.where(ok, 1 / np.where(ok, k, 1), 0); s = o - a; u = f * np.einsum('ij,ij->i', s, h); q = np.cross(s, e1); v = f * (q @ d); t = f * np.einsum('ij,ij->i', e2, q); t = t[ok & (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6) & (t > 1e-4)]; return None if len(t) == 0 else (t.min() if first else t.max())


def knots(x, a, b): return np.interp(x, a, b) + np.where(x < a[0], x - a[0], 0) + np.where(x > a[-1], x - a[-1], 0)


def build(name, key, L, W, H, R):
    body = next(x for x in ALL if x[0].startswith(key) and 'ody_Body' in x[0]); rest = [x for x in ALL if x[0].startswith(key) and x is not body]; glass = next(x for x in rest if 'Glass' in x[0]); opt = next(x for x in rest if 'Optics' in x[0]); c = (body[1].min(0) + body[1].max(0)) / 2
    wh = sorted([x for x in ALL if x[0].startswith('Wheel') and 'Body' not in x[0]], key=lambda x: np.linalg.norm(((x[1].min(0) + x[1].max(0)) / 2 - c)[[0, 2]]))[:4]; wc = np.array([(x[1].min(0) + x[1].max(0)) / 2 for x in wh]); r = np.ptp(wh[0][1][:, 1]) / 2
    T = np.asarray(g.image(source(opt[5], 'baseColorTexture'))).astype(float); z = T.shape[0] - 1; col = T[(opt[3][:, 1] % 1 * z).astype(int), (opt[3][:, 0] % 1 * z).astype(int)]; red = col[:, 0] > col[:, 2] * 2 + 20
    q = wc[:, [0, 2]] - wc[:, [0, 2]].mean(0); ax = np.linalg.eigh(q.T @ q)[1][:, 1]; s = (opt[1] - c)[:, [0, 2]] @ ax
    if (s[~red].mean() < s[red].mean()) != (key in FLIP): ax = -ax
    # x à droite, z vers l'avant : repère indirect, comme celui de MeshKit.
    M = np.array([[-ax[1], 0, ax[0]], [0, 1, 0], [ax[0], 0, ax[1]]]); mid = wc.mean(0) * (1, 0, 1); rot = lambda P: (P - mid) @ M.T; B = rot(body[1]); w = np.sort(rot(wc)[:, 2]); rear, front = w[:2].mean(), w[2:].mean(); k = R / r
    low = np.abs(B[B[:, 1] < .5 * np.ptp(B[:, 1])][:, 0]).max(); roof = B[(np.abs(B[:, 2]) < .5) & (np.abs(B[:, 0]) < .3)][:, 1].max(); g0 = 1.25 * r; za = [B[:, 2].min(), rear - g0, rear + g0, front - g0, front + g0, B[:, 2].max()]; e = .31 * L; zb = [-L / 2, -e - g0 * k, -e + g0 * k, e - g0 * k, e + g0 * k, L / 2]; ya, yb = [0, 2.35 * r, roof], [0, 2.35 * r * k, H - .012]
    if yb[1] > yb[2] * .8: ya, yb = [0, roof], [0, H - .012]
    slope = lambda x, a, b: (np.interp(np.clip(x, a[0], a[-1]) + 1e-3, a, b) - np.interp(np.clip(x, a[0], a[-1]) - 1e-3, a, b)) / 2e-3
    def place(P, N):
        X = rot(P); n = N @ M.T; d = np.stack([np.full(len(X), W / 2 / low), np.maximum(slope(X[:, 1], ya, yb), .3), np.maximum(slope(X[:, 2], za, zb), .3)], 1); return np.stack([X[:, 0] * W / 2 / low, knots(X[:, 1], ya, yb), knots(X[:, 2], za, zb)], 1), unit(n / d)
    def order(P, N, F): f = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); return F if (np.einsum('ij,ij->i', f, N[F].sum(1)) > 0).mean() > .5 else F[:, ::-1]
    P, N = place(*body[1:3]); F = order(P, N, body[4]); GP, GN = place(*glass[1:3]); GF = order(GP, GN, glass[4]); OP, ON = place(*opt[1:3]); OF = order(OP, ON, opt[4])
    # Morceaux de vitre reliés entre eux ; les verres de phares sont mis de côté.
    up = np.arange(len(GP)); key3 = np.unique(np.round(GP, 4), axis=0, return_inverse=True)[1].ravel(); lead = {}
    def root(i):
        while up[i] != i: up[i] = up[up[i]]; i = up[i]
        return i
    for i, k3 in enumerate(key3): up[root(i)] = root(lead.setdefault(k3, i))
    for t in GF: up[root(t[1])] = root(t[0]); up[root(t[2])] = root(t[0])
    comp = np.array([root(i) for i in range(len(GP))]); cab_ = np.zeros(len(GP), bool)
    for u in np.unique(comp): cab_[comp == u] = GP[comp == u][:, 1].max() > .74 * H
    # Habitacle, d'après les vitres.
    side = cab_ & (np.abs(GN[:, 0]) > .6); side &= GP[:, 2] > -.42 * L; Yb, Yt = np.percentile(GP[side][:, 1], 3), GP[side][:, 1].max(); c0 = np.abs(GP[:, 0]) < .5 * W / 2; fr = cab_ & (GN[:, 2] > .15) & (GP[:, 2] > 0) & (np.abs(GN[:, 0]) < .6); Zb1 = GP[fr][:, 2].max(); Zt1 = GP[fr][GP[fr][:, 1] > GP[fr][:, 1].max() - .03][:, 2].min(); re_ = cab_ & (GN[:, 2] < -.15) & (GP[:, 2] < -.12 * L) & (np.abs(GN[:, 0]) < .6)
    if re_.any(): Zb0 = GP[re_][:, 2].min(); Zt0 = GP[re_][GP[re_][:, 1] > GP[re_][:, 1].max() - .04][:, 2].max()
    else: Zb0 = GP[side][:, 2].min() - .05; Zt0 = Zb0 + .1
    S = GP[side]; Ab = np.percentile(np.abs(S[S[:, 1] < Yb + .1][:, 0]), 50); At = np.percentile(np.abs(S[S[:, 1] > Yt - .08][:, 0]), 50); f0 = S[S[:, 1] < Yb + .1][:, 2].max(); f1 = S[S[:, 1] > Yt - .08][:, 2].max(); CfB, CfT = np.clip(Zb1 - f0, .08, .8), np.clip(Zt1 - f1, .05, .6)
    # Portière avant : jusqu'au bord arrière de la première vitre latérale.
    panes = []
    for u in np.unique(comp):
        m = (comp == u) & cab_; p = GP[m]
        if not m.any(): continue
        if np.abs(GN[m][:, 0]).mean() > .7 and p[:, 0].mean() > 0 and np.ptp(p[:, 2]) > .35: panes.append((p[:, 2].max(), p[:, 2].min()))
    panes.sort(reverse=True); print(name, key, 'vitres latérales', [(round(a, 2), round(b, 2)) for a, b in panes]); back = panes[0][1] - .05 if panes else -.1
    # Le couvercle noir et les silhouettes de sièges s'en vont : tout ce qui est à l'intérieur, loin des vitres et du pavillon.
    m = P[F].mean(1); v = np.clip((m[:, 1] - Yb) / (Yt - Yb), 0, 1); fz, bz, hw = Zb1 + (Zt1 - Zb1) * v, Zb0 + (Zt0 - Zb0) * v, Ab + (At - Ab) * v; nf = unit(np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]])); inside = (np.abs(m[:, 0]) < hw - .07) & (m[:, 2] < fz - .12) & (m[:, 2] > bz + .08) & (m[:, 1] > Yb - .16) & (m[:, 1] < Yt - .07); lid = (nf[:, 1] > .8) & (m[:, 1] > Yb - .16) & (m[:, 1] < Yb + .09) & (np.abs(m[:, 0]) < hw + .02) & (m[:, 2] < fz + .03) & (m[:, 2] > bz - .03)
    e3 = P[F]; big = (e3[:, :, 1].min(1) > Yb - .2) & (nf[:, 1] > .9) & (np.ptp(e3[:, :, 0], 1) > .5) & (m[:, 1] < Yb + .09) & (m[:, 2] < fz + .05) & (m[:, 2] > bz - .05); out = inside | lid | big; print('  triangles', len(F), 'ôtés', out.sum(), 'cabine', [round(float(x), 2) for x in (Zb1, Zt1, Zt0, Zb0, Ab, At, Yb, Yt, CfB, CfT)], 'portière jusqu\'à', round(back, 2)); F = F[~out]
    # Optiques : phares, feux rouges, clignotants, feux de recul.
    kind = np.zeros(len(OF), int); cc = np.zeros((len(OF), 3))
    for a, b in ((.6, .2), (.2, .6), (.2, .2), (.34, .33)): uv = opt[3][opt[4]]; u = (uv[:, 0] * a + uv[:, 1] * b + uv[:, 2] * (1 - a - b)) % 1; cc += T[(u[:, 1] * z).astype(int), (u[:, 0] * z).astype(int)] / 4
    isred = cc[:, 0] > 1.9 * np.maximum(cc[:, 1], cc[:, 2]) + 12; amber = ~isred & (cc[:, 0] > cc[:, 2] * 1.8 + 15); ahead = OP[OF].mean(1)[:, 2] > 0; amber |= isred & ahead; isred &= ~ahead; kind[:] = np.where(isred, 6, np.where(amber, 7, np.where(OP[OF].mean(1)[:, 2] > 0, 5, 2)))
    lay = ORDER.index(key) + 1; VP, VN, VU, VK, VF, base = [P], [N], [np.clip(body[3], .001, .999) + (lay, 0)], [np.full(len(P), 17)], [F], len(P)
    for t in (5, 6, 7, 2):
        f = OF[kind == t]
        if len(f) == 0: continue
        us, inv = np.unique(f, return_inverse=True); VP.append(OP[us]); VN.append(ON[us]); VU.append(np.clip(opt[3][us] % 1, .001, .999)); VK.append(np.full(len(us), t)); VF.append(inv.reshape(-1, 3) + base); base += len(us)
    VP, VN, VU, VK, VF = (np.concatenate(x) for x in (VP, VN, VU, VK, VF)); us, inv = np.unique(VF, return_inverse=True); VP, VN, VU, VK, VF = VP[us], VN[us], VU[us], VK[us], inv.reshape(-1, 3)
    def slim(P, N, U, F, n):
        a = np.ascontiguousarray(np.concatenate([N * .35, U * 1.2], 1), np.float32); ix = np.ascontiguousarray(F.ravel(), np.uint32); d = np.zeros(len(ix), np.uint32); e = np.zeros(1, np.float32); q = mo.simplify_with_attributes(d, ix, np.ascontiguousarray(P, np.float32), a, np.array([.3, .3, .3, .5, .5], np.float32), vertex_lock=np.zeros(len(P), np.uint8), target_index_count=n * 3, target_error=1., options=mo.SIMPLIFY_ERROR_ABSOLUTE, result_error=e); return d[:q].reshape(-1, 3), float(e[0])
    far, e1 = slim(VP, VN, VU, VF, 900); gfar, e2 = slim(GP, GN, np.zeros((len(GP), 2)), GF, 130); print('  loin', len(far), round(e1, 3), len(gfar), round(e2, 3))
    # Une matière par facette de la version lointaine, pour la qualité la plus basse : 0 peinture, 1 noir, 2 chrome, 5 à 7 feux.
    img = SHEET[key]; uv = VU[far].mean(1); tx = img[(uv[:, 1] % 1 * (SIDE - 1)).astype(int), (uv[:, 0] % 1 * (SIDE - 1)).astype(int)]; fk = VK[far[:, 0]]; mat = np.where(fk == 17, np.where(tx[:, 1] > .5, 0, np.where(tx[:, 2] > .5, 2, 1)), np.where(fk == 2, 2, fk)).astype('u1')
    # Moulage de la tôle : flancs (u, h), puis dessus (u, t).
    n0 = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); TR = P[F]; Cn = .52 if L > 4.2 else .45; Z1, Z0 = L / 2 - Cn, -L / 2 + Cn; NU, NH, NT = 97, 21, 13; US = np.linspace(0, 3, NU); half = W / 2; skin = np.zeros((NU, NH, 3)); lidg = np.zeros((NU, NT, 3)); belt = Yb - .015
    def spot(u):  # point du plan et direction, comme Hull.Skin
        if u < 1: a = (1 - u) * np.pi / 2; return np.array([0, 0, Z1]), np.array([half * np.cos(a) ** .77, 0, Cn * np.sin(a) ** .77])
        if u <= 2: return np.array([0, 0, Z1 + (Z0 - Z1) * (u - 1)]), np.array([half, 0, 0])
        a = (u - 2) * np.pi / 2; return np.array([0, 0, Z0]), np.array([half * np.cos(a) ** .7, 0, -Cn * np.sin(a) ** .7])
    for i, u in enumerate(US):
        o, d = spot(u); d = d + 1e-7; ln = np.linalg.norm(d); dn = d / ln; edge = o + d * .86; cabin = Zb0 + .05 < edge[2] < Zb1 - .05 and 1 <= u <= 2; top = None
        t = ray(TR, np.array([edge[0], 3., edge[2]]), np.array([1e-6, -1, 1e-6]), True); top = belt if cabin or t is None else min(3 - t, belt + .12); sill = .19 * R / .32 + .02; ys = np.linspace(0, 1, NH) * (top - sill) + sill; row = [None] * NH
        for j, y in enumerate(ys):
            t = ray(TR, o + (0, y if j < NH - 1 else y - .03, 0), dn); row[j] = None if t is None or t < ln * .55 else o + dn * min(t, ln * 1.05) + (0, y, 0)
        good = [j for j in range(NH) if row[j] is not None]
        for j in range(NH):
            if row[j] is None: n = min(good, key=lambda x: abs(x - j)) if good else None; row[j] = (row[n] * (1, 0, 1) if n is not None else o + d * .97) + (0, ys[j], 0)
        skin[i] = row
        for j in range(NT): x = row[-1][0] * (1 - j / (NT - 1)); t = ray(TR, np.array([x + 1e-6, 3., row[-1][2] * (1 - .04 * j / (NT - 1))]), np.array([1e-6, -1, 1e-6]), True); lidg[i, j] = (x, top if t is None or cabin else 3 - t, row[-1][2])
    sk = skin.copy(); skin[1:-1, :, 0] = np.where(np.abs(sk[1:-1, :, 0] - (sk[2:, :, 0] + sk[:-2, :, 0]) / 2) > .05, (sk[2:, :, 0] + sk[:-2, :, 0]) / 2, sk[1:-1, :, 0])
    b = name.encode(); r_ = [struct.pack('<B', len(b)) + b, np.array([Zb1, Zt1, Zt0, Zb0, Ab, At, Yb, Yt, CfB, CfT, back, Cn], '<f4').tobytes(), struct.pack('<iii', NU, NH, NT), skin.astype('<f4').tobytes(), lidg.astype('<f4').tobytes()]
    def mesh(P, N, U, K, *idx):
        assert len(P) < 65536; o = struct.pack('<i', len(P)) + P.astype('<f4').tobytes() + (N * 127).round().astype('i1').tobytes() + U.astype('<f4').tobytes() + K.astype('u1').tobytes() + struct.pack('<i', len(idx))
        for f in idx: o += struct.pack('<i', f.size) + f.astype('<u2').tobytes()
        return o
    r_ += [mesh(VP, VN, VU, VK, VF, far), mesh(GP, GN, np.zeros((len(GP), 2)), np.zeros(len(GP)), GF, gfar), struct.pack('<i', len(mat)) + mat.tobytes()]; print('  taille', VP.min(0).round(2), VP.max(0).round(2)); return b''.join(r_)


if __name__ == '__main__':
    for k in ORDER: print(k); SHEET[k] = layer(next(x for x in ALL if x[0].startswith(k) and 'ody_Body' in x[0])[5])
    recs = [build(*c) for c in CARS]; open(OUT + '/cars.bin', 'wb').write(struct.pack('<i', len(recs)) + b''.join(recs)); sheet = np.zeros((SIDE * 3, SIDE * 4, 3))
    opt = next(x for x in ALL if 'Optics' in x[0]); o = lin(np.asarray(g.image(source(opt[5], 'baseColorTexture')).resize((SIDE, SIDE), Image.LANCZOS)).astype(float) / 255).max(2); sheet[:SIDE, :SIDE, 0] = np.clip(o * 1.4, 0, 1) ** (1 / 2.2)
    for i, k in enumerate(ORDER): y, x = divmod(i + 1, 4); sheet[y * SIDE:(y + 1) * SIDE, x * SIDE:(x + 1) * SIDE] = SHEET[k]
    Image.fromarray((sheet * 255 + .5).astype('u1')).save(OUT + '/cars.jpg', quality=90, subsampling=0)
