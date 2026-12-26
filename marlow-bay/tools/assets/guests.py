"""
Personnages invités : modèles 3D complets (corps, visage, coiffure, tenue) fournis en GLB, portés comme une tenue entière.
Usage : python3 -I guests.py <dossier des GLB> <dossier assets du jeu>
Chaque modèle est remis dans la pose de repos du squelette du jeu (21 os), allégé avec niveaux de détail, puis ajouté à people.bin ;
ses images vont dans people_guest.jpg (4 couches de 2048 points) et people_guest_low.jpg (512 points). Auteurs et licences : README.
"""
import ctypes, glob, io, json, os, struct, sys
import numpy as np
from PIL import Image
import meshoptimizer as mo
from meshoptimizer.simplifier import lib as _lib
_p, _n = ctypes.c_void_p, ctypes.c_size_t
_lib.meshopt_simplifyWithAttributes.argtypes = [_p, _p, _n, _p, _n, _n, _p, _n, _p, _n, _p, _n, ctypes.c_float, ctypes.c_uint, _p]
SRC, OUT = sys.argv[1:3]; L = 2048
HIPS, SPINE, CHEST, NECK, HEAD, CLAV, ARM, FORE, HAND, THIGH, SHIN, FOOT, TOE = 0, 1, 2, 3, 4, 5, 6, 7, 8, 13, 14, 15, 16
FINGERS, PALM = np.array([-.134, -.632, -.764]), np.array([.640, -.643, .420])  # main gauche au repos, comme People.cs
unit = lambda v: v / np.linalg.norm(v)


class Glb:
    def __init__(s, path):
        b = open(path, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; s.j = json.loads(b[20:20 + n]); s.bin = b[28 + n:]; N = s.j['nodes']; s.up = {c: i for i, x in enumerate(N) for c in x.get('children', [])}; s.world = {}
        for i in range(len(N)): s.at(i)
    def at(s, i):
        if i in s.world: return s.world[i]
        x = s.j['nodes'][i]
        if 'matrix' in x: m = np.array(x['matrix'], float).reshape(4, 4).T
        else:
            a, b, c, d = x.get('rotation', [0, 0, 0, 1]); r = np.array([[1 - 2 * (b * b + c * c), 2 * (a * b - c * d), 2 * (a * c + b * d)], [2 * (a * b + c * d), 1 - 2 * (a * a + c * c), 2 * (b * c - a * d)], [2 * (a * c - b * d), 2 * (b * c + a * d), 1 - 2 * (a * a + b * b)]]); m = np.eye(4); m[:3, :3] = r * np.array(x.get('scale', [1, 1, 1])); m[:3, 3] = x.get('translation', [0, 0, 0])
        s.world[i] = m = s.at(s.up[i]) @ m if i in s.up else m; return m
    def read(s, i):
        a = s.j['accessors'][i]; v = s.j['bufferViews'][a['bufferView']]; t = {5120: 'i1', 5121: 'u1', 5122: '<i2', 5123: '<u2', 5125: '<u4', 5126: '<f4'}[a['componentType']]; k = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}[a['type']]; w = np.dtype(t).itemsize * k; st = v.get('byteStride', w); o = v.get('byteOffset', 0) + a.get('byteOffset', 0)
        r = np.lib.stride_tricks.as_strided(np.frombuffer(s.bin, 'u1', st * (a['count'] - 1) + w, o), (a['count'], w), (st, 1)); return np.ascontiguousarray(r).reshape(-1).view(t).reshape(-1, k)
    def image(s, i): v = s.j['bufferViews'][s.j['images'][i]['bufferView']]; o = v.get('byteOffset', 0); return Image.open(io.BytesIO(s.bin[o:o + v['byteLength']])).convert('RGB')


def rule(n):
    """Os du jeu pour un os d'origine, d'après son nom (Mixamo, Rigify ou squelette maison)."""
    l = n.lower().replace('mixamorig', ''); s = 0
    if l.startswith('left') or '.l' in l or l.startswith(('ls', 'lu', 'ld', 'lh', 'lw', 'lf')): s = 1
    elif l.startswith('right') or '.r' in l or l.startswith(('rs', 'ru', 'rd', 'rh', 'rw', 'rf')): s = 2
    o = 4 if s == 2 else 0
    if 'foot' in l or 'heel' in l: return FOOT + o
    if 'toe' in l: return TOE + o
    if 'upleg' in l or 'thigh' in l: return THIGH + o
    if 'downleg' in l or 'shin' in l or l.startswith(('leftleg', 'rightleg')): return SHIN + o
    if 'waste' in l or 'hips' in l: return HIPS
    if 'forearm' in l or 'downarm' in l: return FORE + o
    if 'hand' in l or l.startswith(('f_', 'thumb')): return HAND + o
    if 'uparm' in l or 'upper_arm' in l or l.startswith(('leftarm', 'rightarm')): return ARM + o
    if 'sho' in l or 'shoulder' in l: return CLAV + o
    if 'head' in l or 'spine.005' in l: return HEAD
    if 'neck' in l or 'spine.004' in l: return NECK
    if 'spine2' in l or 'chest' in l or 'spine.003' in l: return CHEST
    if 'spine_01' in l: return HIPS
    if 'spine' in l: return SPINE
    return HIPS


def arc(a, b):
    a, b = unit(a), unit(b); v = np.cross(a, b); c = a @ b; k = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]]); return np.eye(3) + k + k @ k / (1 + c)
def axes(d, p): d = unit(d); p = unit(p - d * (p @ d)); return np.stack([d, p, np.cross(d, p)], 1)
def turn(ax, a): ax = unit(ax); k = np.array([[0, -ax[2], ax[1]], [ax[2], 0, -ax[0]], [-ax[1], ax[0], 0]]); return np.eye(3) + np.sin(a) * k + (1 - np.cos(a)) * k @ k


def pose(path, J, slots, head=1.0, curl=True):
    """Sommets, normales, images et poids du modèle, dans la pose de repos du jeu. `slots` : par matière, (coin u, coin v, taille) dans la couche."""
    g = Glb(path); PP, NN, UV, WW, FF = [], [], [], [], []; base = 0; src = {}
    for i, x in enumerate(g.j['nodes']):
        if 'mesh' not in x: continue
        sk = g.j['skins'][x['skin']]; ib = g.read(sk['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1).astype(float); M = np.stack([g.at(k) for k in sk['joints']]); T = M @ ib; bone = [rule(g.j['nodes'][k]['name']) for k in sk['joints']]
        for k, b in zip(sk['joints'], bone):
            if g.j['nodes'][k]['name'].lower().endswith('rootjoint'): continue
            src.setdefault(b, g.at(k)[:3, 3])  # premier os rencontré : la tête de la chaîne
        for q in g.j['meshes'][x['mesh']]['primitives']:
            a = q['attributes']; P = g.read(a['POSITION']).astype(float); N = g.read(a['NORMAL']).astype(float); ji = g.read(a['JOINTS_0']).astype(int); w = g.read(a['WEIGHTS_0']).astype(float); w /= np.maximum(w.sum(1, keepdims=True), 1e-9); m = np.einsum('ij,ijkl->ikl', w, T[ji])
            PP.append(np.einsum('ikl,il->ik', m[:, :3, :3], P) + m[:, :3, 3]); n = np.einsum('ikl,il->ik', m[:, :3, :3], N); wig = np.ptp(P[:, 1]) > 50  # coiffure livrée à l'envers et cent fois trop grande : reposée sur la tête
            if wig: X = P * (1, -1, -1) * .0088; a0, a1 = X.min(0), X.max(0); PP[-1] = X + (-(a0[0] + a1[0]) / 2, 2.40 - a1[1], .05 - (a0[2] + a1[2]) / 2); n = N * (1, -1, -1); w = np.ones((len(P), 4)) / 4; ji = np.full((len(P), 4), bone.index(HEAD))
            NN.append(n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9))
            W = np.zeros((len(P), 21)); np.add.at(W, (np.repeat(np.arange(len(P)), 4), np.array(bone)[ji].ravel()), w.ravel()); WW.append(W); u = g.read(a['TEXCOORD_0']).astype(float) if 'TEXCOORD_0' in a else np.full((len(P), 2), .5); s = slots[q['material']]; UV.append(np.array(s[:2]) + np.clip(u, .001, .999) * s[2]); FF.append(g.read(q['indices']).reshape(-1, 3).astype(int) + base); base += len(P)
    P, N, UV, W, F = (np.concatenate(z) for z in (PP, NN, UV, WW, FF)); flip = (-1, 1, -1) if src[ARM][0] > 0 else (1, 1, 1); S = {k: v * flip for k, v in src.items()}; P = P * flip; N = N * flip  # le jeu regarde vers -Z
    assert S[ARM][0] < 0 < S[ARM + 4][0], 'gauche et droite inversées'; floor = P[:, 1].min(); P[:, 1] -= floor
    for v in S.values(): v[1] -= floor
    for o in (0, 4):
        if TOE + o not in S: c = P[W[:, FOOT + o] > .8]; tip = c[:, 2].min(); S[TOE + o] = np.array([S[FOOT + o][0], c[:, 1].min() + .3 * S[FOOT + o][1], S[FOOT + o][2] + (tip - S[FOOT + o][2]) * .6])
    if SPINE not in S:  # torse d'un seul os : il est partagé en deux, en douceur
        a = S[CHEST]; S[SPINE] = a.copy(); S[CHEST] = a + (S[NECK] - a) * .4; k = np.clip((P[:, 1] - a[1]) / (S[CHEST][1] - a[1]) / 1.6, 0, 1); W[:, SPINE] += W[:, CHEST] * (1 - k); W[:, CHEST] *= k
    for v in (HIPS, SPINE, CHEST, NECK, HEAD): S[v][0] = 0
    s = J[HEAD][1] / S[HEAD][1]; tail = {HIPS: SPINE, SPINE: CHEST, CHEST: NECK, NECK: HEAD, CLAV: ARM, ARM: FORE, FORE: HAND, THIGH: SHIN, SHIN: FOOT}; A = [np.eye(3) * s] * 21; print(os.path.basename(path)[:30], 'échelle', round(s, 3), end=' ')
    # Buste : une seule échelle en hauteur, du bassin au cou ; les os y sont replacés aux mêmes proportions que ceux du jeu.
    k = (J[NECK][1] - J[HIPS][1]) / (S[NECK][1] - S[HIPS][1])
    for b in (SPINE, CHEST): f = (J[b][1] - J[HIPS][1]) / (J[NECK][1] - J[HIPS][1]); S[b] = S[HIPS] + (S[NECK] - S[HIPS]) * f
    for b in (HIPS, SPINE, CHEST): A[b] = np.diag([s, k, s])
    d = S[HEAD][1] - S[NECK][1]; n = np.clip((J[HEAD][1] - J[NECK][1]) / d, s * .8, s * 1.1); A[NECK] = np.diag([s, n, s]); to_head = J[HEAD] + (0, J[NECK][1] + d * n - J[HEAD][1], 0)
    A[HEAD] = np.eye(3) * s * head
    for o, m in ((0, 1), (4, -1)):
        for b in (CLAV, ARM, FORE, THIGH, SHIN):
            d, e = S[tail[b] + o] - S[b + o], J[tail[b] + o] - J[b + o]; k = np.linalg.norm(e) / np.linalg.norm(d); u = unit(d); R = arc(d, e)
            if b == FORE:  # l'avant-bras prend la moitié de la torsion du poignet
                pal = np.array([m, -1., 0]); pal = unit(pal - u * (pal @ u)); hand = axes(FINGERS * (m, 1, 1), PALM * (m, 1, 1)) @ axes(d, pal).T; f = unit(e); x, y = R @ pal, hand @ pal; x -= f * (x @ f); y -= f * (y @ f); a = np.arctan2(np.cross(x, y) @ f, x @ y); R = turn(f, a * .5) @ R; A[HAND + o] = hand * s; print('torsion', round(np.degrees(a)), end=' ')
            A[b + o] = R @ (np.eye(3) * s + np.outer(u, u) * (k - s))
        lift = J[FOOT + o][1] / S[FOOT + o][1]; A[FOOT + o] = A[TOE + o] = np.diag([s, lift, s])
    # Orteils : ce qui dépasse l'articulation, à plat.
    for o in (0, 4):
        t = W[:, FOOT + o] + W[:, TOE + o]; k = np.clip((S[TOE + o][2] - P[:, 2]) / (.05 / s) + .5, 0, 1); W[:, FOOT + o] = t * (1 - k); W[:, TOE + o] = t * k
    Q = np.zeros_like(P); M = np.zeros_like(P)
    for b in range(21):
        w = W[:, b:b + 1]
        if not w.any(): continue
        h, to = (b - 1, b - 1) if b in (TOE, TOE + 4) else (b, b); Q += w * ((to_head if b == HEAD else J[to]) + (P - S[h]) @ A[b].T); M += w * (N @ np.linalg.inv(A[b]))
    N = M / np.maximum(np.linalg.norm(M, axis=1, keepdims=True), 1e-9)
    if curl:  # doigts à demi refermés (même calcul que People.Curl)
        for o, m in ((0, 1), (4, -1)):
            d, p = unit(FINGERS * (m, 1, 1)), unit(PALM * (m, 1, 1)); side = np.cross(PALM, FINGERS) * (m, 1, 1); r = Q - J[HAND + o]; u, q = r @ d, r @ p; on = (W[:, HAND + o] > .5) & (u > .085) & (r @ side <= u * .5); a = np.minimum((u - .085) * 14, 1.15); rest = u - .085 - a / 14; k = 1 / 14; c, z = np.cos(a), np.sin(a); u2 = .085 + (k - q) * z + rest * c; q2 = k - (k - q) * c + rest * z
            Q[on] += (d * (u2 - u)[:, None] + p * (q2 - q)[:, None])[on]; nu, nq = N @ d, N @ p; N[on] += (d * (nu * c - nq * z - nu)[:, None] + p * (nu * z + nq * c - nq)[:, None])[on]
    e = Q[F]; f = np.cross(e[:, 1] - e[:, 0], e[:, 2] - e[:, 0]); print('sens des faces', round(float((np.einsum('ij,ij->i', f, N[F[:, 0]]) > 0).mean()), 2), 'taille', Q[:, 1].min().round(3), Q[:, 1].max().round(3)); return Q, N, UV, W, F


def bake(P, N, UV, W, F, limit, lods=5):
    pos = np.ascontiguousarray(P, np.float32); att = np.ascontiguousarray(np.concatenate([N * .5, UV * 3], 1), np.float32); aw = np.array([.4, .4, .4, 1, 1], np.float32); lk = np.zeros(len(P), np.uint8)
    def simp(ix, n, err): d = np.zeros(len(ix), np.uint32); e = np.zeros(1, np.float32); k = mo.simplify_with_attributes(d, ix, pos, att, aw, vertex_lock=lk, target_index_count=int(n) * 3, target_error=err, options=mo.SIMPLIFY_ERROR_ABSOLUTE, result_error=e); return d[:k].copy(), float(e[0])
    ix = F.astype(np.uint32).ravel(); cur = ix if len(F) <= limit else simp(ix, limit, .05)[0]; out = [(0., cur)]
    for i in range(1, lods):
        nx, e = simp(cur, len(cur) // 3 * .5, .25)
        if len(nx) > len(cur) * .85 or len(nx) < 200: break
        out.append((max(e, out[-1][0] * 1.5, .0012 * 2 ** i), nx)); cur = nx
    use = np.unique(out[0][1]); re = np.zeros(len(P), int); re[use] = np.arange(len(use)); lod = []
    for e, ix in out: r = re[ix].astype(np.uint32); d = np.zeros_like(r); mo.optimize_vertex_cache(d, r, len(r), len(use)); lod.append((e, d))
    return P[use], N[use], UV[use], W[use], lod


def record(name, layer, P, N, UV, W, lod):
    n = len(P); assert n < 65536; lo, hi = P.min(0), P.max(0); b = name.encode(); r = [struct.pack('<B', len(b)) + b + struct.pack('<ii', n, len(lod)) + np.concatenate([lo, hi]).astype('<f4').tobytes(), ((P - lo) / np.maximum(hi - lo, 1e-9) * 65535 + .5).astype('<u2').tobytes(), (N * 127).round().astype('i1').tobytes(), (UV * 65535).astype('<u2').tobytes(), np.full(n, layer, 'u1').tobytes(), np.full(n, 3, 'u1').tobytes()]
    i = np.argsort(-W, 1)[:, :4]; w = np.take_along_axis(W, i, 1); w /= w.sum(1, keepdims=True); q = (w * 255).round().astype(int); q[:, 0] += 255 - q.sum(1); r += [i.astype('u1').tobytes(), q.astype('u1').tobytes(), np.full(n, 255, 'u1').tobytes(), np.zeros(n, 'u1').tobytes()]
    for e, ix in lod: r += [struct.pack('<fi', e, len(ix)), ix.astype('<u2').tobytes()]
    print(name, 'triangles', [len(x) // 3 for _, x in lod], 'sommets', n); return b''.join(r)


# nom, début du fichier, couche, place de chaque matière dans la couche, triangles au plus, taille de tête, doigts à refermer
GUESTS = [('f_neon', '*cyber_detective*', 0, [(0, 0, 1)], 11000, .86, True), ('f_brawler', '*street_brawler*', 1, [(0, 0, 1)], 11000, .86, False), ('f_anime', '*anime_character*', 2, [(0, 0, .5), (.52, .02, .1)], 6000, .84, True), ('f_casual', '*casual_girl*', 2, [(0, .5, .5), (.5, .5, .5)], 6000, .92, True)]
if __name__ == '__main__':
    path = OUT + '/people.bin'; old = open(path, 'rb').read(); J = np.frombuffer(old, '<f4', 126, 8).reshape(2, 21, 3)[1].astype(float); new = {}; sheet = Image.new('RGB', (L * 2, L * 2), (128, 128, 128))
    for name, pat, layer, slots, limit, head, curl in GUESTS:
        f = glob.glob(f'{SRC}/{pat}')[0]; new[name] = record(name, layer, *bake(*pose(f, J, slots, head, curl), limit)); g = Glb(f)
        for m, (u, v, k) in zip(g.j['materials'], slots):
            t = m['pbrMetallicRoughness']; at = (int((layer % 2 + u) * L), int((layer // 2 + v) * L)); size = (round(k * L),) * 2
            if 'baseColorTexture' in t: im = g.image(g.j['textures'][t['baseColorTexture']['index']]['source'])
            else: c = np.array(t['baseColorFactor'][:3]); im = Image.new('RGB', (8, 8), tuple(int(255 * (1.055 * x ** (1 / 2.4) - .055 if x > .0031 else x * 12.92)) for x in c))
            sheet.paste(im.resize(size, Image.LANCZOS), at)
    n = struct.unpack_from('<i', old, 4)[0]; o = first = 8 + 2 * 21 * 12 + 18 * 12 + 2 * 36; keep = []
    for _ in range(n):
        a = o; b = old[o]; nm = old[o + 1:o + 1 + b].decode(); o += 1 + b; c, l = struct.unpack_from('<ii', old, o); o += 32 + c * 25
        for _ in range(l): o += 8 + struct.unpack_from('<i', old, o + 4)[0] * 2
        if nm not in new: keep.append(old[a:o])
    assert o == len(old); open(path, 'wb').write(old[:4] + struct.pack('<i', len(keep) + len(new)) + old[8:first] + b''.join(keep) + b''.join(new.values()))
    sheet.save(OUT + '/people_guest.jpg', quality=88); sheet.resize((1024, 1024), Image.LANCZOS).save(OUT + '/people_guest_low.jpg', quality=88); print('people.bin', os.path.getsize(path) // 1000, 'ko', os.path.getsize(OUT + '/people_guest.jpg') // 1000, 'ko')
