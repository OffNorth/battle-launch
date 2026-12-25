"""
Extrait des captures de Carnegie Mellon (usage libre) du jeu de données public de dm_control, par lecture partielle du fichier distant.
Usage : python3 cmu.py <humanoid_CMU_V2020.xml> <sortie.npz> [captures…]
"""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from quat import frommat
URL = 'https://storage.googleapis.com/dm_control/cmu_2020_dfe3e9e0.h5'
# nom dans le jeu, capture, extrait (s), durée de boucle (s), avance, inclinaison du tronc (bassin, taille, buste, cou, tête), pose au sol
W, I, N = (2, 2, 3, 2, 0), (0, 0, 1, 1, 0), None
TAKES = [('walk2', 'CMU_016_22', 0, 99, .9, 1.5, True, W, 'each'), ('walk3', 'CMU_035_28', 0, 99, .9, 1.5, True, W, 'each'), ('walk4', 'CMU_008_02', 0, 99, .9, 1.5, True, W, 'each'), ('walk5', 'CMU_049_01', 0, 99, 1, 1.6, True, W, 'each'),
         ('walk6', 'CMU_091_57', 0, 99, .9, 1.5, True, (2, 2, 1, 1, -1), 'each'), ('walk7', 'CMU_091_17', 0, 99, .9, 1.6, True, (1, 2, 0, 1, -1), 'each'), ('walk8', 'CMU_105_29', 0, 99, .9, 1.6, True, W, 'each'), ('old', 'CMU_029_01', 0, 99, 1.2, 1.7, True, (4, 7, 9, 8, 4), 'each'),
         ('jog', 'CMU_035_17', 0, 99, .5, 1.1, True, (5, 6, 6, 3, 0), 'min'), ('run', 'CMU_016_45', 0, 99, .5, 1.1, True, (6, 7, 6, 3, -2), 'min'),
         ('idle1', 'CMU_040_10', 0, 99, 7, 14, False, I, 'each'), ('idle2', 'CMU_040_11', 0, 99, 7, 14, False, I, 'each'), ('idle3', 'CMU_040_12', 0, 35, 8, 16, False, I, 'each'), ('idle4', 'CMU_041_10', 0, 99, 8, 16, False, I, 'each'), ('idle5', 'CMU_041_11', 0, 99, 8, 16, False, I, 'each'), ('idle6', 'CMU_040_12', 35, 70, 8, 16, False, I, 'each'), ('look', 'CMU_077_03', 2, 99, 5, 13, False, I, 'each'),
         ('talk1', 'CMU_026_05', 0, 9, 4, 8, False, I, 'each'), ('talk2', 'CMU_026_05', 11.5, 27, 7, 14, False, I, 'each'), ('talk3', 'CMU_014_24', 5.4, 11.6, 3, 5.6, False, I, 'each'), ('talk4', 'CMU_015_12', 0, 10.8, 4, 9.5, False, I, 'each'), ('direct', 'CMU_014_24', 11, 31, 7, 14, False, I, 'each'),
         ('jacks', 'CMU_014_06', .3, 4, .7, 1.4, False, N, 'min'), ('squat', 'CMU_014_06', 8.4, 13.2, 1.5, 2.6, False, N, 'each'), ('knees', 'CMU_014_06', 13, 19.2, 1.4, 3, False, N, 'each'), ('bends', 'CMU_014_06', 19.2, 27, 4, 7, False, N, 'each'), ('twist', 'CMU_014_06', 36.6, 43.8, 1.8, 3.6, False, N, 'each'),
         ('dance1', 'CMU_061_01', 8, 20, 3.5, 8, False, N, 'each'), ('dance2', 'CMU_061_01', 24, 33.5, 3.5, 8, False, N, 'each'), ('dance3', 'CMU_060_12', 13, 21.6, 3.5, 7, False, N, 'each')]
# Gestes joués une fois : nom dans le jeu, capture, extrait (s), vitesse de lecture (négative : à l'envers), image qui donne le cap (0 début, 1 fin), pose au sol
CUTS = [('leap', 'CMU_049_04', 1.08, 1.92, 1.0, 0, 'each'), ('getupf', 'CMU_140_02', 1.6, 5.35, 2.1, 1, 'body'), ('downf', 'CMU_140_02', .9, 5.2, -3.6, 1, 'body')]
NAMES = ['root', 'lowerback', 'thorax', 'lowerneck', 'head'] + [f'{s}{b}' for s in 'lr' for b in ('clavicle', 'humerus', 'radius', 'hand')] + [f'{s}{b}' for s in 'lr' for b in ('femur', 'tibia', 'foot', 'toes')]
if __name__ == '__main__':
    import fsspec, h5py, mujoco
    from concurrent.futures import ThreadPoolExecutor
    m = mujoco.MjModel.from_xml_path(sys.argv[1]); d = mujoco.MjData(m); d.qpos[:] = 0; d.qpos[3] = 1; mujoco.mj_kinematics(m, d); body = [mujoco.mj_id2name(m, mujoco.mjtObj.mjOBJ_BODY, i) for i in range(m.nbody)]; ids = [body.index(n) for n in NAMES]; print(m.nbody, body[:4], len(body))
    # Au repos le mannequin est en (gauche, haut, avant) ; dans les captures le monde a z vers le haut. Le jeu veut (droite, haut, arrière).
    print('repos', {n: d.xpos[body.index(n)].round(2).tolist() for n in ('root', 'head', 'lhand', 'rhand', 'ltoes', 'lfoot')})
    M = np.diag([-1., 1, -1]); C = np.array([[1, 0, 0], [0, 0, 1], [0, -1, 0]], float); at = lambda n: M @ d.xpos[body.index(n)]
    def mats(q): w, x, y, z = np.moveaxis(q / np.linalg.norm(q, axis=-1, keepdims=True), -1, 0); return np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - w * z), 2 * (x * z + w * y), 2 * (x * y + w * z), 1 - 2 * (x * x + z * z), 2 * (y * z - w * x), 2 * (x * z - w * y), 2 * (y * z + w * x), 1 - 2 * (x * x + y * y)], -1).reshape(q.shape[:-1] + (3, 3))
    foot = np.array([0, .03 - at('ltoes')[1], 0]); out = dict(rest_q=frommat(M @ mats(d.xquat[ids])), rest_p=d.xpos[ids] @ M.T + foot, fps=1 / .03, knuckle=np.array([[at(s + 'fingers'), at(s + 'thumb'), 2 * at(s + 'fingers') - at(s + 'thumb')] for s in 'lr']) + foot)
    def read(c):
        with fsspec.open(URL, 'rb', block_size=1 << 18, cache_type='blockcache') as fh, h5py.File(fh, 'r') as h5: 
            # Dans le fichier (mannequin agrandi de 1,2) la racine est à part, et les corps qui la suivent sont décalés d'un rang jusqu'à la tête.
            w = h5[c]['walkers/walker_0']; r = lambda f, g, n: np.concatenate([w[g][:].T[:, None], w[f][:].T.reshape(-1, 31, n)[:, :16], w[f][:].T.reshape(-1, 31, n)[:, 17:]], 1); return c, r('body_quaternions', 'quaternion', 4), r('body_positions', 'position', 3)
    with ThreadPoolExecutor(7) as ex:
        for c, q, p in ex.map(read, sys.argv[3:] or sorted({t[1] for t in TAKES + CUTS})): k = [i - 1 for i in ids]; out[c + '_q'] = frommat(C @ mats(q[:, k])); out[c + '_p'] = p[:, k] @ C.T / 1.2; print(c, q.shape, 'déplacement', (out[c + '_p'][-1, 0] - out[c + '_p'][0, 0]).round(2))
    np.savez_compressed(sys.argv[2], **out)
