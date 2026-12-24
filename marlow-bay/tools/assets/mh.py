"""Lecture des données MakeHuman (CC0) : maillages .obj, vêtements .mhclo, déformations .target, poids d'os."""
import gzip, json, os, re
import numpy as np


class Obj:
    """Sommets, coordonnées de texture et triangles (indices de sommet, indices de texture)."""
    def __init__(self, path):
        v, t, f, g, cur, self.groups = [], [], [], [], 0, []
        for l in open(path, encoding='utf8', errors='ignore'):
            p = l.split()
            if not p: continue
            if p[0] == 'v': v.append([float(x) for x in p[1:4]])
            elif p[0] == 'vt': t.append([float(x) for x in p[1:3]])
            elif p[0] in ('g', 'o'):
                if p[1] not in self.groups: self.groups.append(p[1])
                cur = self.groups.index(p[1])
            elif p[0] == 'f':
                c = [[int(x or 0) - 1 for x in (q.split('/') + ['0'])[:2]] for q in p[1:]]
                f.append(c); g.append(cur)
        self.v = np.array(v); self.t = np.array(t) if t else np.zeros((1, 2)); self.poly = f; tri, tt, tg = [], [], []
        for c, k in zip(f, g):
            for i in range(1, len(c) - 1): tri.append([c[0][0], c[i][0], c[i + 1][0]]); tt.append([c[0][1], c[i][1], c[i + 1][1]]); tg.append(k)
        self.f = np.array(tri); self.ft = np.array(tt); self.fg = np.array(tg)


def target(path):
    ids, d = [], []
    for l in gzip.open(path, 'rt'):
        p = l.split()
        if len(p) == 4 and p[0][0] != '#': ids.append(int(p[0])); d.append([float(x) for x in p[1:]])
    return np.array(ids, int), np.array(d, float).reshape(-1, 3)


class Clo:
    """Vêtement, cheveux ou yeux : chaque sommet suit trois sommets du corps."""
    def __init__(self, folder):
        name = [x for x in os.listdir(folder) if x.endswith('.mhclo')][0]; self.dir = folder; self.idx, self.w, self.off, self.gone, self.scale = [], [], [], [], {}; mode = ''
        for l in open(os.path.join(folder, name), encoding='utf8', errors='ignore'):
            p = l.split()
            if not p or p[0][0] == '#': continue
            if p[0] == 'verts': mode = 'v'; continue
            if p[0] == 'delete_verts': mode = 'd'; continue
            if re.match(r'^[a-zA-Z]', p[0]):
                if mode == 'd': mode = ''
                if p[0] == 'obj_file': self.obj = Obj(os.path.join(folder, p[1]))
                if p[0] in ('x_scale', 'y_scale', 'z_scale'): self.scale[p[0][0]] = (int(p[1]), int(p[2]), float(p[3]))
                continue
            if mode == 'v':
                if len(p) == 1: self.idx.append([int(p[0])] * 3); self.w.append([1, 0, 0]); self.off.append([0, 0, 0])
                else: self.idx.append([int(x) for x in p[:3]]); self.w.append([float(x) for x in p[3:6]]); self.off.append([float(x) for x in p[6:9]] if len(p) >= 9 else [0, 0, 0])
            elif mode == 'd':
                i = 0
                while i < len(p):
                    if i + 2 < len(p) and p[i + 1] == '-': self.gone += range(int(p[i]), int(p[i + 2]) + 1); i += 3
                    else: self.gone.append(int(p[i])); i += 1
        self.idx = np.array(self.idx); self.w = np.array(self.w); self.off = np.array(self.off)

    def fit(self, base):
        s = np.array([abs(base[self.scale[a][0], k] - base[self.scale[a][1], k]) / self.scale[a][2] if a in self.scale else 1 for k, a in enumerate('xyz')])
        return (base[self.idx] * self.w[..., None]).sum(1) + self.off * s

    def weights(self, W): return (W[self.idx] * self.w[..., None]).sum(1)


def rig(path, count, bones, rule):
    """Matrice sommets × os du jeu ; `rule` associe un os MakeHuman à un os du jeu."""
    W = np.zeros((count, bones))
    for b, l in json.load(open(path))['weights'].items():
        k = rule(b)
        for i, w in l: W[i, k] += w
    s = W.sum(1, keepdims=True); return W / np.where(s > 0, s, 1)
