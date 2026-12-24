"""Quaternions (x, y, z, w) en tableaux numpy."""
import numpy as np


def mul(a, b):
    ax, ay, az, aw = np.moveaxis(a, -1, 0); bx, by, bz, bw = np.moveaxis(b, -1, 0)
    return np.stack([aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx, aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz], -1)
inv = lambda q: q * (-1, -1, -1, 1)
unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)
def turn(q, v): return mul(mul(q, np.concatenate([v, np.zeros(v.shape[:-1] + (1,))], -1)), inv(q))[..., :3]
def frommat(m):
    q = np.empty(m.shape[:-2] + (4,)); t = np.trace(m, axis1=-2, axis2=-1)
    for i in np.ndindex(m.shape[:-2]):
        a = m[i]; w, v = np.linalg.eigh(np.array([[a[0, 0] - a[1, 1] - a[2, 2], 0, 0, 0], [a[0, 1] + a[1, 0], a[1, 1] - a[0, 0] - a[2, 2], 0, 0], [a[0, 2] + a[2, 0], a[1, 2] + a[2, 1], a[2, 2] - a[0, 0] - a[1, 1], 0], [a[2, 1] - a[1, 2], a[0, 2] - a[2, 0], a[1, 0] - a[0, 1], a[0, 0] + a[1, 1] + a[2, 2]]]) / 3); q[i] = v[:, 3] * np.sign(v[3, 3] or 1)
    return q
def frame(d, side):
    """Rotation dont l'axe y suit d et dont l'axe x est au plus près de side."""
    y = unit(d); z = unit(np.cross(side, y)); x = np.cross(y, z); return frommat(np.stack([x, y, z], -1))
def smooth(q, axis=0):
    """Signe continu d'une image à l'autre."""
    q = q.copy()
    for i in range(1, len(q)): s = np.sign((q[i] * q[i - 1]).sum(-1, keepdims=True)); q[i] *= np.where(s == 0, 1, s)
    return q
def slerp(a, b, t): d = (a * b).sum(-1, keepdims=True); b = np.where(d < 0, -b, b); return unit(a * (1 - t) + b * t)
