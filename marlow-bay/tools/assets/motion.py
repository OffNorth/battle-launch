"""
Mouvements des habitants. Transfère sur le squelette du jeu (21 os, voir people.py) :
- les bibliothèques « Universal Animation Library » 1 et 2 de Quaternius (CC0), fichiers .glb ;
- des captures de marche et d'attente de l'université Carnegie Mellon (mocap.cs.cmu.edu, usage libre), extraites par cmu.py.
Usage : python3 motion.py <UAL1.glb> <UAL2.glb> <cmu.npz> <dossier contenant people.bin et hands.json> <motion.bin>
"""
import json, os, struct, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from quat import frame, frommat, inv, mul, slerp, smooth, turn, unit

BONES = ['hips', 'spine', 'chest', 'neck', 'head', 'clavL', 'armL', 'foreL', 'handL', 'clavR', 'armR', 'foreR', 'handR', 'thighL', 'shinL', 'footL', 'toeL', 'thighR', 'shinR', 'footR', 'toeR']
UP = [-1, 0, 1, 2, 3, 2, 5, 6, 7, 2, 9, 10, 11, 0, 13, 14, 15, 0, 17, 18, 19]
UAL1 = ['hips', 'spine.001', 'spine.003', 'neck', 'head'] + [f'{b}.{s}' for s in 'LR' for b in ('shoulder', 'upper_arm', 'forearm', 'hand')] + [f'{b}.{s}' for s in 'LR' for b in ('thigh', 'shin', 'foot', 'toe')]
UAL2 = ['pelvis', 'spine_01', 'spine_03', 'neck_01', 'Head'] + [f'{b}_{s}' for s in 'lr' for b in ('clavicle', 'upperarm', 'lowerarm', 'hand')] + [f'{b}_{s}' for s in 'lr' for b in ('thigh', 'calf', 'foot', 'ball')]
FWD, UPV = np.array([0., 0, -1]), np.array([0., 1, 0])

# ---- Sources ---------------------------------------------------------------------------------------------------------
FLIP = np.array([-1., 1, -1]); FLIPQ = np.array([-1., 1, -1, 1])  # avant +z -> avant -z (demi-tour autour de y)
class Glb:
    fps = 30
    def __init__(s, p, names, pre):
        b = open(p, 'rb').read(); n = struct.unpack_from('<I', b, 12)[0]; s.j = json.loads(b[20:20 + n]); s.b = b[28 + n:]; j = s.j; s.up = {c: i for i, x in enumerate(j['nodes']) for c in x.get('children', [])}; ids = {x.get('name'): i for i, x in enumerate(j['nodes'])}
        s.node = [ids[pre + x] for x in names]; sk = j['skins'][0]; ibm = s.acc(sk['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1); rest = {k: np.linalg.inv(m) for k, m in zip(sk['joints'], ibm)}
        R = np.array([rest[i] for i in s.node]); s.rq = frommat(np.stack([x[:3, :3] / np.linalg.norm(x[:3, :3], axis=0) for x in R])) * FLIPQ; s.rp = R[:, :3, 3] * FLIP
        f = lambda a: rest[ids[pre + a]][:3, 3] * FLIP; s.knuckle = [[f(x) for x in q] for q in ((('f_middle.01.L', 'f_index.01.L', 'f_pinky.01.L'), ('f_middle.01.R', 'f_index.01.R', 'f_pinky.01.R')) if pre else (('middle_01_l', 'index_01_l', 'pinky_01_l'), ('middle_01_r', 'index_01_r', 'pinky_01_r')))]
        s.clips = {a['name']: a for a in j['animations']}
    def acc(s, i):
        a = s.j['accessors'][i]; v = s.j['bufferViews'][a['bufferView']]; t = {5126: 'f4', 5123: 'u2', 5121: 'u1', 5122: 'i2', 5120: 'i1'}[a['componentType']]; k = {'SCALAR': 1, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}[a['type']]
        r = np.frombuffer(s.b, t, a['count'] * k, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, k).astype(float); return r / np.iinfo(np.dtype(t)).max if a.get('normalized') else r
    def play(s, name, fps):
        """Rotations globales et positions des os utiles, image par image."""
        a = s.clips[name]; ch = {}; end = 0
        for c in a['channels']: q = a['samplers'][c['sampler']]; t = s.acc(q['input'])[:, 0]; end = max(end, t[-1]); ch[c['target']['node'], c['target']['path']] = (t, s.acc(q['output']))
        T = np.arange(int(round(end * fps)) + 1) / fps; memo = {}
        def get(i, path, d):
            if (i, path) not in ch: return np.repeat(np.array(s.j['nodes'][i].get(path, d), float)[None], len(T), 0)
            t, v = ch[i, path]; k = np.clip(np.searchsorted(t, T, 'right') - 1, 0, max(len(t) - 2, 0)); n = np.minimum(k + 1, len(t) - 1); u = np.clip((T - t[k]) / np.maximum(t[n] - t[k], 1e-9), 0, 1)[:, None]; return slerp(v[k], v[n], u) if path == 'rotation' else v[k] * (1 - u) + v[n] * u
        def world(i):
            if i in memo: return memo[i]
            q, p = get(i, 'rotation', [0, 0, 0, 1]), get(i, 'translation', [0, 0, 0]); z = s.up.get(i)
            if z is not None and z in s.up or z is not None and 'mesh' not in s.j['nodes'][z]: Q, P = world(z); p = P + turn(Q, p); q = mul(Q, q)
            memo[i] = (q, p); return memo[i]
        r = [world(i) for i in s.node]; return np.stack([q for q, _ in r], 1) * FLIPQ, np.stack([p for _, p in r], 1) * FLIP
class Cap:
    """Captures préparées par cmu.py : repère du jeu, positions et rotations globales de 21 os."""
    def __init__(s, p): z = np.load(p); s.z = {k: z[k] for k in z.files}; s.rq, s.rp, s.knuckle = z['rest_q'], z['rest_p'], z['knuckle']; s.fps = float(z['fps'])
    def play(s, name, fps):
        q, p = smooth(s.z[name + '_q']), s.z[name + '_p']; T = np.arange(0, (len(q) - 1) / s.fps, 1 / fps) * s.fps; k = np.minimum(T.astype(int), len(q) - 2); u = (T - k)[:, None, None]; return slerp(q[k], q[k + 1], u), p[k] * (1 - u) + p[k + 1] * u

# ---- Transfert -------------------------------------------------------------------------------------------------------
class Rig:
    """Squelette du jeu au repos (bras écartés, jambes droites)."""
    def __init__(s, folder):
        b = open(folder + '/people.bin', 'rb').read(); s.p = np.frombuffer(b, '<f4', 63, 8).reshape(21, 3).astype(float); s.f = dirs(s.p, np.array(json.load(open(folder + '/hands.json')))); s.hip = s.p[0, 1]
        # Points de la semelle : talon et avant du pied (os du pied), bout du pied (os des orteils).
        s.sole = [(k, np.array(v) - s.p[k]) for a, t in ((15, 16), (19, 20)) for k, v in ((a, (s.p[a, 0], 0, s.p[a, 2] + .055)), (a, (s.p[t, 0], 0, s.p[t, 2])), (t, (s.p[t, 0], 0, s.p[t, 2] - .085)))]
    def pose(s, g, h):
        """Positions des articulations pour des rotations globales g et un décalage du bassin h."""
        X = np.zeros((len(g), 21, 3))
        for k in range(21): X[:, k] = s.p[0] + h if UP[k] < 0 else X[:, UP[k]] + turn(g[:, UP[k]], np.broadcast_to(s.p[k] - s.p[UP[k]], (len(g), 3)))
        return X
    def soles(s, g, h): X = s.pose(g, h); return np.stack([X[:, k] + turn(g[:, k], np.broadcast_to(v, (len(g), 3))) for k, v in s.sole], 1)

def dirs(p, knuckle):
    """Repère de chaque os au repos : direction et axe de pliage. Le tronc garde ses axes."""
    out = []
    for i, n in enumerate(BONES):
        if n[:3] in ('arm', 'for'): c = i + 1; d = p[c] - p[i]; up, el, wr = (p[i], p[c], p[c + 1]) if n[:3] == 'arm' else (p[i - 1], p[i], p[c]); h = np.cross(el - up, wr - el); g = np.cross(el - up, FWD); h = h if np.linalg.norm(h) > .12 * np.linalg.norm(el - up) * np.linalg.norm(wr - el) else g; out.append(frame(d, h))
        elif n[:4] == 'hand': m, ix, pk = knuckle[0 if n[-1] == 'L' else 1]; out.append(frame(np.array(m) - p[i], np.array(ix) - np.array(pk)))
        elif n[:4] in ('thig', 'shin'): d = p[i + 1] - p[i]; out.append(frame(d, np.cross(d, FWD)))
        elif n[:4] == 'foot': d = p[i + 1] - p[i]; out.append(frame(d, np.cross(d, UPV)))
        else: out.append(np.array([0, 0, 0, 1.]))
    return np.array(out)
def pitch(g):
    """Inclinaison moyenne vers l'avant (degrés) des cinq os du tronc."""
    r = []
    for i in range(5): u = turn(g[:, i], np.broadcast_to(UPV, (len(g), 3))); f = turn(g[:, i], np.broadcast_to(FWD, (len(g), 3))) * (1, 0, 1); r.append(np.degrees(np.arctan2((u * unit(f)).sum(1), u[:, 1])).mean())
    return np.array(r)
def tilt(d): a = np.radians(d) / 2; return np.array([np.sin(a), 0, 0, np.cos(a)])  # redresse de d degrés
def convert(rig, src, name, neutral=None, lean=None, fps=30):
    """Mouvement transféré. neutral : inclinaison du tronc à retirer ; lean : inclinaison moyenne voulue (sinon celle de la source)."""
    q, p = src.play(name, fps); A = mul(dirs(src.rp, src.knuckle), inv(rig.f)); g = mul(mul(q, inv(src.rq)), A); fix = np.zeros(5) if neutral is None else np.array(neutral, float)
    if lean is not None: fix = pitch(g) - np.array(lean, float)
    for i in range(5): g[:, i] = mul(g[:, i], np.broadcast_to(tilt(fix[i]), (len(g), 4)))
    return smooth(unit(g)), (p[:, 0] - src.rp[0]) * rig.hip / src.rp[0, 1]
def yaw(q, a): r = np.array([0, np.sin(a / 2), 0, np.cos(a / 2)]); return mul(np.broadcast_to(r, q.shape), q)
def spun(v, a): c, s = np.cos(a), np.sin(a); return np.stack([v[..., 0] * c + v[..., 2] * s, v[..., 1], -v[..., 0] * s + v[..., 2] * c], -1)
def heading(d): return np.arctan2(d[0], -d[2])
def loop(g, h, lo, hi, fps, travel, mix=.2):
    """Plus belle boucle de durée comprise entre lo et hi secondes, tournée vers -z, raccordée en fondu."""
    keys = [0, 1, 2, 6, 7, 10, 11, 13, 14, 15, 17, 18, 19]; best = (9e9, 0, 0, 0); v = np.gradient(h, axis=0) * fps
    for n in range(int(lo * fps), min(int(hi * fps), len(g) - 3) + 1):
        for i in range(0, len(g) - n - 1, 1 if travel else 5):
            a = 0.
            if travel:
                d = h[i + n] - h[i]; l = np.hypot(d[0], d[2])
                if l < .45 * n / fps: continue
                d0, d1 = turn(g[i, 0][None], FWD[None])[0], turn(g[i + n, 0][None], FWD[None])[0]
                if abs((heading(d1) - heading(d0) + np.pi) % (2 * np.pi) - np.pi) > .14: continue
            e = 1 - np.abs((g[i, keys] * g[i + n, keys]).sum(-1)); c = e.sum() * 3 + abs(h[i, 1] - h[i + n, 1]) * 3 + np.linalg.norm(v[i] - v[i + n]) * .12
            if not travel: c += np.hypot(*(h[i + n] - h[i])[[0, 2]]) * 1.5; c /= n ** .3
            if c < best[0]: best = (c, i, n, a)
    if best[2] == 0: return None
    c, s, n, _ = best; m = max(2, min(int(n * mix), len(g) - s - n - 1, int(fps * .7))); drift = (h[s + n] - h[s]) * (1, 0, 1) / n; a = heading(drift) if travel else heading(turn(g[s:s + n, 0], np.broadcast_to(FWD, (n, 3))).mean(0))
    G, H = yaw(g, a), spun(h, a); drift = spun(drift, a); H = H - drift * (np.arange(len(H)) - s)[:, None]; A, B = G[s:s + n].copy(), H[s:s + n].copy()
    for i in range(m): t = .5 + .5 * np.cos(np.pi * (i + .5) / m); A[i] = slerp(A[i], G[s + n + i], t); B[i] = B[i] * (1 - t) + H[s + n + i] * t
    B -= B.mean(0) * (1, 0, 1); return smooth(A), B, np.linalg.norm(drift) * fps, c
def ground(rig, g, h, how):
    """Pose les semelles au sol : à chaque image (marche, attente), au plus bas du mouvement (course), ou pas du tout."""
    if how is None: return h
    y = rig.soles(g, h)[..., 1].min(1); h = h.copy()
    if how == 'body':  # corps couché ou roulé : dos, tête, mains et genoux touchent aussi le sol
        X = rig.pose(g, h); X = np.concatenate([X, X[:, 4:5] + turn(g[:, 4], np.broadcast_to(np.array([0, .13, 0.]), (len(g), 3)))[:, None]], 1); r = np.zeros(22); r[[0, 1, 2]] = .11; r[[3, 4, 21]] = .08; r[[6, 7, 10, 11, 14, 18]] = .05; r[[8, 12]] = .03; y = np.minimum(y, (X[..., 1] - r).min(1)); how = 'each'
    if how == 'each':
        k = np.array([1, 2, 3, 2, 1.]) / 9; y = sum(np.roll(y, i - 2) * w for i, w in enumerate(k)) if len(y) > 9 else y
        h[:, 1] -= y
    else: h[:, 1] -= np.percentile(y, 4)
    return h
def pace(rig, g, h, fps):
    """Vitesse d'avance d'une marche sur place : recul moyen de la semelle posée."""
    S = rig.soles(g, h); v = (np.roll(S, -1, 0) - np.roll(S, 1, 0))[..., 2] * fps / 2; low = S[..., 1] < S[..., 1].min(1, keepdims=True) + .012; low &= S[..., 1] < S[..., 1].min() + .03; return float(np.median(v[low]))

# nom dans le jeu, source, animation, allure (vitesse à mesurer), inclinaison voulue du tronc, pose au sol
MOVES = [('walk0', 1, 'Walk_Loop', 1, None, 'each'), ('walk1', 1, 'Walk_Formal_Loop', 1, None, 'each'), ('sprint', 1, 'Sprint_Loop', 1, None, 'min'), ('carry', 2, 'Walk_Carry_Loop', 1, None, 'each'),
         ('idle0', 1, 'Idle_Loop', 0, None, 'each'), ('talk0', 1, 'Idle_Talking_Loop', 0, None, 'each'), ('phone', 2, 'Idle_TalkingPhone_Loop', 0, None, 'each'), ('arms', 2, 'Idle_FoldArms_Loop', 0, None, 'each'), ('rail', 2, 'Idle_Rail_Loop', 0, None, 'each'), ('no', 2, 'Idle_No_Loop', 0, None, 'each'),
         ('sit', 1, 'Sitting_Idle_Loop', 0, None, 'min'), ('sittalk', 1, 'Sitting_Talking_Loop', 0, None, 'min'), ('drive', 1, 'Driving_Loop', 0, None, 'min'), ('dance0', 1, 'Dance_Loop', 0, None, 'each'), ('swim', 1, 'Swim_Fwd_Loop', 0, None, None), ('float', 1, 'Swim_Idle_Loop', 0, None, None), ('cower', 1, 'Crouch_Idle_Loop', 0, None, 'each'), ('fix', 1, 'Fixing_Kneeling', 0, None, 'each'), ('fall', 1, 'Jump_Loop', 0, None, 'each'), ('aim', 1, 'Pistol_Idle_Loop', 0, None, 'each'), ('push', 1, 'Push_Loop', 0, None, 'each')]
SHOTS = [('jump', 1, 'Jump_Start', 'each'), ('land', 1, 'Jump_Land', 'each'), ('down', 1, 'Death01', None), ('getup', 2, 'LayToIdle', None), ('drink', 2, 'Consume', 'each'), ('yes', 2, 'Yes', 'each'), ('pick', 1, 'PickUp_Table', 'each'), ('use', 1, 'Interact', 'each'), ('water', 2, 'Farm_Watering', 'each'), ('hit', 1, 'Hit_Chest', 'each'), ('sitdown', 1, 'Sitting_Enter', 'min'), ('standup', 1, 'Sitting_Exit', 'min'), ('stagger', 2, 'Hit_Knockback', None), ('shoot', 1, 'Pistol_Shoot', 'each'), ('reload', 1, 'Pistol_Reload', 'each'), ('roll', 1, 'Roll', 'body'), ('hithead', 1, 'Hit_Head', 'each')]

def build(rig, ual1, ual2, cap, takes, out=None, cuts=()):
    out = [] if out is None else out
    def put(name, g, h, speed=0., loops=True, fps=30):
        if speed > 0: k = int(np.argmin(rig.pose(g, h)[:, 15, 2] - h[:, 2])); g, h = np.roll(g, -k, 0), np.roll(h, -k, 0)
        loc = np.stack([g[:, i] if u < 0 else mul(inv(g[:, u]), g[:, i]) for i, u in enumerate(UP)], 1); out.append((name, fps, loops, speed, smooth(unit(loc)), h)); print(f'{name:8s} {len(g):4d} images {len(g) / fps:5.2f} s {speed:5.2f} m/s bassin {h[:, 1].min():+.2f} {h[:, 1].max():+.2f} tronc', pitch(g).round().astype(int))
    if ual1:
        src = {1: ual1, 2: ual2}; base = {}
        for k in src: q, _ = convert(rig, src[k], 'Idle_Loop' if k == 1 else 'Idle_FoldArms_Loop'); base[k] = pitch(q) - (1, 0, 1, 0, 0)
        for name, k, clip, gait, lean, floor in MOVES: g, h = convert(rig, src[k], clip, base[k], lean); g, h = g[:-1], h[:-1] * ((0, 1, 1) if gait else (1, 1, 1)); h = ground(rig, g, h, floor); put(name, g, h, pace(rig, g, h, 30) if gait else 0)
        for name, k, clip, floor in SHOTS: g, h = convert(rig, src[k], clip, base[k]); put(name, g, ground(rig, g, h, floor), 0, False)
    for name, clip, t0, t1, lo, hi, travel, lean, floor in takes:
        g, h = convert(rig, cap, clip); a, b = int(t0 * 30), int(t1 * 30); g, h = g[a:b], h[a:b]; z = loop(g, h, lo, hi, 30, travel)
        if z is None: print(name, clip, 'pas de boucle'); continue
        G, H, sp, c = z; fix = pitch(G) - np.array(lean, float) if lean is not None else pitch(convert(rig, cap, clip)[0][:12]) - (0, 0, 1, 1, 0)
        for i in range(5): G[:, i] = mul(G[:, i], np.broadcast_to(tilt(fix[i]), (len(G), 4)))
        H = ground(rig, G, H, floor); put(name, G, H, pace(rig, G, H, 30) if travel else 0); out[-1] += (clip, c, sp)
    for name, clip, t0, t1, rate, face, floor in cuts:
        # Le corps est déplacé par le jeu : l'avance est retirée, le bassin reste au-dessus de l'origine.
        g, h = convert(rig, cap, clip); g, h = g[int(t0 * 30):int(t1 * 30)], h[int(t0 * 30):int(t1 * 30)]; k = -1 if face else 0; a = heading(turn(g[k:k + 1 or None, 0], FWD[None])[0]); g, h = yaw(g, a), spun(h, a); h = h * (0, 1, 0)
        if rate < 0: g, h = g[::-1], h[::-1]
        T = np.arange(0, len(g) - 1, abs(rate)); i = T.astype(int); u = T - i; g = slerp(g[i], g[i + 1], u[:, None, None]); h = h[i] * (1 - u[:, None]) + h[i + 1] * u[:, None]; put(name, smooth(unit(g)), ground(rig, g, h, floor), 0, False)
    return out
def write(path, out):
    with open(path, 'wb') as f:
        f.write(b'MBM1' + struct.pack('<i', len(out)))
        for o in out: n, fps, lp, sp, q, h = o[:6]; e = n.encode(); f.write(struct.pack('<B', len(e)) + e + struct.pack('<fBfi', fps, lp, sp, len(q))); f.write((np.clip(h, -3.2, 3.2) * 10000).round().astype('<i2').tobytes()); f.write((q * 32767).round().astype('<i2').tobytes())
    print('total', sum(len(o[4]) for o in out), 'images,', os.path.getsize(path) // 1000, 'ko')
if __name__ == '__main__':
    import cmu
    write(sys.argv[5], build(Rig(sys.argv[4]), Glb(sys.argv[1], UAL1, 'DEF-'), Glb(sys.argv[2], UAL2, ''), Cap(sys.argv[3]), cmu.TAKES, None, cmu.CUTS))
