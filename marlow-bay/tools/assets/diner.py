"""
Mobilier de restauration rapide : le lot « part 2 » de PepeGames réduit à une planche et un fichier.
Usage : python3 -I diner.py <lot.glb> <dossier assets du jeu>
Les écrans, logos et sacs de la vraie chaîne ne sont pas repris : écrans et affiches sont redessinés pour une enseigne inventée, Big Gull.
Produit diner.bin (pièces : pied au sol, centrées) et diner_color.jpg (planche de 4 × 4 cases). Auteur et licence : README.
"""
import os, struct, sys
import numpy as np
from scipy.ndimage import uniform_filter
from PIL import Image, ImageDraw, ImageFont
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from guests import Glb
SRC, OUT = sys.argv[1:3]; C = 512; font = lambda n: ImageFont.truetype(OUT + '/fonts/barlow-700.woff2', n)
PIECES = {'sofa': (20,), 'table': (30,), 'wide': (28,), 'bar': (32,), 'chair': (34,), 'round': (38, 40), 'stool': (42,), 'pay': (44, 46, 48), 'kiosk': (50, 52, 54), 'rack': (56, 57, 59, 60), 'till': (62, 64, 65), 'queue': (67, 69, 70), 'board1': (72, 73), 'board2': (75, 76), 'board3': (78, 79), 'tray': (83,), 'bag': (85,), 'lamp': (7, 8, 9, 11, 13)}
CELL = {8: 0, 10: 2, 11: 3, 12: 4, 13: 5, 14: 6, 15: 7, 17: 8, 25: 9, 21: 10, 22: 11, 24: 12}; IMG = {0: 8, 2: 14, 3: 17, 4: 20, 5: 23, 6: 26, 7: 29, 8: 32, 9: 41}
FLAT = {1: (255, 244, 224), 2: (232, 232, 228), 3: (255, 226, 178), 4: (30, 86, 122), 5: (150, 152, 154), 16: (30, 30, 33), 18: (150, 152, 154), 19: (165, 167, 170), 20: (22, 22, 25), 23: (26, 26, 29)}; LIT = {1, 3, 21, 22, 24}
def text(d, x, y, t, n, c, a='mm'): d.text((x, y), t, fill=c, font=font(n), anchor=a)
def burger(d, x, y, s):
    d.pieslice((x - s, y - s * .95, x + s, y + s * .55), 180, 360, fill=(214, 140, 58)); d.rectangle((x - s * 1.02, y - s * .2, x + s * 1.02, y - s * .08), fill=(98, 160, 58)); d.rectangle((x - s, y - s * .08, x + s, y + s * .12), fill=(96, 52, 30)); d.polygon([(x - s, y + .1 * s), (x + s, y + .1 * s), (x + s * .4, y + s * .3), (x - s * .1, y + s * .14), (x - s * .6, y + s * .3)], fill=(246, 190, 60)); d.rounded_rectangle((x - s, y + s * .22, x + s, y + s * .5), s * .16, fill=(205, 130, 52)); [d.ellipse((x + a * s - 2, y - b * s - 2, x + a * s + 2, y - b * s + 2), fill=(250, 230, 190)) for a, b in ((-.5, .5), (-.1, .65), (.35, .55), (.6, .35))]
def fries(d, x, y, s): [d.rectangle((x - s * .5 + i * s * .15, y - s * (.75 + .2 * ((i * 7) % 3)), x - s * .4 + i * s * .15, y), fill=(248, 206, 84)) for i in range(7)]; d.polygon([(x - s * .6, y - s * .25), (x + s * .6, y - s * .25), (x + s * .42, y + s * .6), (x - s * .42, y + s * .6)], fill=(32, 110, 130))
def cup(d, x, y, s): d.polygon([(x - s * .42, y - s * .5), (x + s * .42, y - s * .5), (x + s * .3, y + s * .6), (x - s * .3, y + s * .6)], fill=(232, 92, 60)); d.rectangle((x - s * .48, y - s * .6, x + s * .48, y - s * .48), fill=(245, 245, 240)); d.line((x + s * .05, y - s * .6, x + s * .2, y - s * 1.1), fill=(245, 245, 240), width=max(2, int(s * .08)))
def screens():
    r = Image.new('RGB', (C, C), (24, 34, 40)); d = ImageDraw.Draw(r); d.rectangle((0, 0, C, 70), fill=(232, 92, 60)); text(d, C / 2, 36, 'BIG GULL BURGERS', 44, (255, 246, 230))
    for i, (n, f) in enumerate([('HOUSE BURGER', burger), ('FRIES', fries), ('LEMONADE', cup), ('DOUBLE', burger), ('SHAKE', cup), ('BIG FRIES', fries)]): x, y = 90 + i % 3 * 166, 180 + i // 3 * 210; d.rounded_rectangle((x - 74, y - 90, x + 74, y + 100), 12, fill=(44, 58, 66)); f(d, x, y - 8, 46); text(d, x, y + 74, n, 22, (240, 240, 235))
    q = Image.new('RGB', (C, C), (226, 238, 240)); d = ImageDraw.Draw(q); d.rectangle((0, 0, C // 2, 80), fill=(58, 70, 82)); d.rectangle((C // 2, 0, C, 80), fill=(32, 120, 96)); text(d, C / 4, 40, 'COOKING', 48, (255, 255, 255)); text(d, C * .75, 40, 'READY', 48, (255, 255, 255)); [text(d, C / 4, 130 + i * 72, str(41 + i * 3), 58, (58, 70, 82)) for i in range(5)]; [text(d, C * .75, 160 + i * 130, str(33 + i * 2), 110, (32, 120, 96)) for i in range(3)]
    b = Image.new('RGB', (C * 3, C * 2)); d = ImageDraw.Draw(b)
    for i, (bg, t, u) in enumerate([((250, 206, 92), 'THE HOUSE', 'BURGER  $15'), ((34, 40, 46), 'MENU', ''), ((40, 132, 150), 'STAY', 'COOL')]):
        x = C * i; d.rectangle((x, 0, x + C, C * 2), fill=bg); ink = (60, 34, 22) if i == 0 else (255, 250, 240); text(d, x + C / 2, 110, t, 100, ink)
        if i == 0: text(d, x + C / 2, 220, u, 84, (190, 50, 34)); burger(d, x + C / 2, 620, 190)
        if i == 2: text(d, x + C / 2, 220, u, 100, ink); cup(d, x + 170, 640, 200); cup(d, x + 360, 700, 160)
        if i == 1: [(text(d, x + 40, 250 + k * 118, n, 50, (255, 250, 240), 'lm'), text(d, x + C - 40, 250 + k * 118, p, 50, (250, 206, 92), 'rm')) for k, (n, p) in enumerate([('House burger', '$15'), ('Tomato pasta', '$14'), ('Soup', '$9'), ('Brownie', '$7'), ('Lemonade', '$4')])]
    return {10: r, 11: q, 12: b.resize((C, C), Image.LANCZOS)}
def main():
    g = Glb(SRC); sheet = Image.new('RGB', (C * 4, C * 4), (40, 40, 42)); own = screens(); cell = lambda k: (k % 4 * C, k // 4 * C)
    used = {}
    for x in g.j['meshes']:
        for q in x['primitives']:
            if CELL.get(q['material']) in IMG: k = CELL[q['material']]; m = used.setdefault(k, Image.new('L', (C, C))); d = ImageDraw.Draw(m); U = g.read(q['attributes']['TEXCOORD_0']).astype(float) * C; [d.polygon([tuple(p) for p in U[t]], fill=255, outline=255) for t in g.read(q['indices']).reshape(-1, 3).astype(int)]
    for k, i in IMG.items():
        im = g.image(i).convert('RGB').resize((C, C), Image.LANCZOS); a = np.asarray(im).astype(float); ok = (np.asarray(used[k]) > 0)[..., None].astype(float)
        if k == 7: d = ImageDraw.Draw(im); d.rectangle((C * .36, C * .42, C * .535, C * .575), fill=(24, 60, 72)); text(d, C * .448, C * .497, 'TAP', 30, (240, 250, 250))
        elif k == 8: im.paste(own[10].resize((int(C * .24) + 4, int(C * .31) + 4), Image.LANCZOS), (int(C * .32) - 1, int(C * .693) - 1))
        else:  # le vide entre les morceaux est rempli par leurs voisins : pas de liseré de loin
            f = a * ok; w = ok.copy()
            for r in (2, 5, 12, 40): n = 2 * r + 1; bf = uniform_filter(f, (n, n, 1)); bw = uniform_filter(w, (n, n, 1)); new = (w < .5) & (bw > .02); f = np.where(new, bf / np.maximum(bw, .02), f); w = np.where(new, 1, w)
            im = Image.fromarray(f.clip(0, 255).astype('u1'))
        sheet.paste(im, cell(k))
    for k in (10, 11, 12): sheet.paste(own[k], cell(k))
    tone = {m: i for i, m in enumerate(FLAT)}; d = ImageDraw.Draw(sheet)
    for m, i in tone.items(): x, y = cell(13); x += i % 4 * 128; y += i // 4 * 128; d.rectangle((x, y, x + 127, y + 127), fill=FLAT[m])
    out = []
    for name, nodes in PIECES.items():
        parts = {0: [], 1: []}
        for n in nodes:
            for q in g.j['meshes'][g.j['nodes'][n]['mesh']]['primitives']:
                at = q['attributes']; M = g.at(n); m = q['material']; P = g.read(at['POSITION']).astype(float) @ M[:3, :3].T + M[:3, 3]; N = g.read(at['NORMAL']).astype(float) @ np.linalg.inv(M[:3, :3]); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9); U = g.read(at['TEXCOORD_0']).astype(float); F = g.read(q['indices']).reshape(-1, 3).astype(int)
                if m == 18: continue
                lit = np.full(len(F), m in LIT)
                if m == 17: c = U[F].mean(1); lit = (c[:, 0] > .32) & (c[:, 0] < .56) & (c[:, 1] > .69)
                if m in CELL: x, y = cell(CELL[m]); T = (np.clip(U, .003, .997) * C + (x, y)) / (C * 4)
                else: x, y = cell(13); i = tone[m]; T = np.tile(((x + i % 4 * 128 + 64) / (C * 4), (y + i // 4 * 128 + 64) / (C * 4)), (len(P), 1))
                for k in (0, 1):
                    f = F[lit == bool(k)].ravel()
                    if len(f): parts[k].append(np.concatenate([P[f], N[f], T[f]], 1))
        A = np.concatenate([v for p in parts.values() for v in p]); lo, hi = A[:, :3].min(0), A[:, :3].max(0); o = np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2]); b = struct.pack('<B', len(name)) + name.encode() + (hi - lo).astype('<f4').tobytes(); say = []
        for k in (0, 1):
            v = np.concatenate(parts[k]) if parts[k] else np.zeros((0, 8)); v[:, :3] -= o; r, inv = np.unique(v.round(4), axis=0, return_inverse=True); b += struct.pack('<ii', len(r), len(v)) + r.astype('<f4').tobytes() + inv.ravel().astype('<u2').tobytes(); say.append(len(v) // 3)
        print(name, (hi - lo).round(2), say); out.append(b)
    open(OUT + '/diner.bin', 'wb').write(b'MBD1' + struct.pack('<i', len(out)) + b''.join(out)); sheet.save(OUT + '/diner_color.jpg', quality=88); print(os.path.getsize(OUT + '/diner.bin') // 1000, 'ko', os.path.getsize(OUT + '/diner_color.jpg') // 1000, 'ko')
if __name__ == '__main__': main()
