"""
Station de métro et rame : le modèle « Metro » d'Elbolillo réduit à un seul fichier.
Usage : python3 -I metro.py <metro.glb> <dossier assets du jeu>
Les affiches, le plan du réseau, l'enseigne des automates et les paquets du distributeur d'origine ne sont pas repris : ils sont
redessinés pour des marques et une ligne inventées. Produit metro.bin (images JPEG, puis pièces par matière). Auteur et licence : README.
Repère du jeu : quai à y = 0, milieu de la station à z = 0, voie du côté des x négatifs.
"""
import io, os, struct, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from guests import Glb
SRC, OUT = sys.argv[1:3]; font = lambda n: ImageFont.truetype(OUT + '/fonts/barlow-700.woff2', n); SHIFT = np.array([0, 4.05, -26.])
def text(d, x, y, t, n, c, a='mm'): d.text((x, y), t, fill=c, font=font(n), anchor=a)
STOPS = ['Marlow Campus', 'Orchard Rows', 'Old Quay', 'Ledger Hill', 'The Foundry', 'Gull Harbor', 'Lantern Strip', 'Market Mile']
def plan():
    im = Image.new('RGB', (512, 512), (244, 243, 238)); d = ImageDraw.Draw(im); d.rectangle((0, 0, 512, 64), fill=(22, 92, 104)); text(d, 256, 33, 'MARLOW BAY METRO', 40, (255, 255, 255)); d.polygon([(400, 64), (512, 64), (512, 512), (360, 512), (430, 330)], fill=(176, 214, 224)); text(d, 462, 470, 'BAY', 26, (70, 130, 150))
    P = [(80, 250), (110, 130), (220, 110), (240, 215), (330, 130), (400, 200), (370, 300), (230, 360)]; d.line(P + [P[0]], fill=(232, 92, 60), width=14, joint='curve')
    for (x, y), n in zip(P, STOPS): d.ellipse((x - 12, y - 12, x + 12, y + 12), fill=(255, 255, 255), outline=(30, 34, 38), width=4); text(d, x, y + 26, n, 19, (30, 34, 38))
    text(d, 180, 460, 'LOOP LINE', 34, (232, 92, 60)); text(d, 180, 490, 'every few minutes, day and night', 18, (60, 66, 70)); return im
def posters():
    W, H = 256, 384; s = Image.new('RGB', (W * 4, H * 2)); d = ImageDraw.Draw(s)
    A = [((250, 206, 92), (60, 34, 22), 'BIG GULL', 'BURGERS', 'burger'), ((30, 60, 90), (240, 244, 248), 'GANNET', 'FLYING CLUB', 'plane'), ((232, 92, 60), (255, 246, 230), 'CAPE', 'SPEEDWAY', 'flag'), ((40, 132, 150), (244, 250, 250), 'TIDE BEACH', 'ALL SUMMER', 'sun'), ((34, 28, 48), (240, 120, 200), 'LANTERN', 'STRIP NIGHTS', 'moon'), ((226, 232, 222), (40, 70, 52), 'HERON', 'GARDENS', 'leaf'), ((190, 40, 44), (255, 240, 220), 'GILDED TERN', 'CASINO', 'dia'), ((236, 236, 232), (30, 34, 38), 'RAVEN PASS', 'DRIVE SAFE', 'road')]
    for i, (bg, ink, a, b, k) in enumerate(A):
        x, y = i % 4 * W, i // 4 * H; c, m = x + W // 2, y + 235; d.rectangle((x, y, x + W, y + H), fill=bg); text(d, c, y + 48, a, 40, ink); text(d, c, y + 92, b, 34, ink)
        if k == 'burger': d.pieslice((c - 80, m - 80, c + 80, m + 50), 180, 360, fill=(214, 140, 58)); d.rectangle((c - 84, m - 14, c + 84, m), fill=(98, 160, 58)); d.rectangle((c - 78, m, c + 78, m + 24), fill=(96, 52, 30)); d.rounded_rectangle((c - 80, m + 26, c + 80, m + 58), 12, fill=(214, 140, 58))
        if k == 'plane': d.polygon([(c - 100, m + 30), (c + 100, m - 60), (c + 20, m + 60)], fill=ink); d.polygon([(c - 100, m + 30), (c + 100, m - 60), (c - 10, m + 20)], fill=(170, 190, 210))
        if k == 'flag': [d.rectangle((c - 90 + u * 30, m - 60 + v * 30, c - 60 + u * 30, m - 30 + v * 30), fill=(20, 20, 22) if (u + v) % 2 else (250, 250, 250)) for u in range(6) for v in range(4)]
        if k == 'sun': d.ellipse((c - 62, m - 80, c + 62, m + 44), fill=(255, 206, 92)); [d.arc((x - 30 + q * 64, m + 40, x + 50 + q * 64, m + 90), 180, 360, fill=ink, width=8) for q in range(5)]
        if k == 'moon': d.ellipse((c - 70, m - 70, c + 70, m + 70), fill=(250, 226, 150)); d.ellipse((c - 30, m - 86, c + 98, m + 44), fill=bg)
        if k == 'leaf': [d.ellipse((c - 24 + dx, m - 80 + dy, c + 24 + dx, m + 30 + dy), fill=col) for dx, dy, col in ((-46, 10, (70, 130, 84)), (46, 10, (70, 130, 84)), (0, -16, (46, 104, 66)))]; d.line((c, m - 10, c, m + 80), fill=ink, width=8)
        if k == 'dia': d.polygon([(c, m - 90), (c + 66, m), (c, m + 90), (c - 66, m)], fill=(240, 196, 92))
        if k == 'road': d.polygon([(c - 90, m + 80), (c + 90, m + 80), (c + 16, m - 80), (c - 16, m - 80)], fill=(70, 74, 80)); [d.rectangle((c - 6 + q, m - 56 + q * 34, c + 6 - q, m - 34 + q * 34), fill=(250, 250, 250)) for q in range(4)]
    return s
def snacks(im):
    d = ImageDraw.Draw(im); w, h = im.size; x0, x1, y0, y1 = .115 * w, .485 * w, .285 * h, .795 * h; d.rectangle((x0, y0, x1, y1), fill=(16, 18, 22)); col = [(232, 92, 60), (250, 206, 92), (40, 132, 150), (98, 160, 58), (184, 80, 138), (236, 236, 232)]
    for r in range(5):
        y = y0 + (r + 1) * (y1 - y0) / 5; d.line((x0, y - 2, x1, y - 2), fill=(90, 94, 100))
        for q in range(7): a = x0 + 4 + q * (x1 - x0 - 6) / 7; d.rectangle((a, y - h * .078, a + w * .036, y - 4), fill=col[(r * 3 + q) % 6]); d.rectangle((a, y - h * .05, a + w * .036, y - h * .035), fill=(250, 250, 246))
    return im
def tickets(im):
    d = ImageDraw.Draw(im); w, h = im.size; s = Image.new('RGB', (int(h * .37), int(w * .17)), (250, 250, 248)); q = ImageDraw.Draw(s); q.rectangle((0, 0, s.width, s.height * .3), fill=(232, 92, 60)); q.text((s.width / 2, s.height * .64), 'TICKETS', fill=(24, 40, 90), font=font(int(s.height * .52)), anchor='mm'); im.paste(s.rotate(-90, expand=True), (int(w * .815), 2)); d.rectangle((w * .125, h * .335, w * .28, h * .37), fill=(230, 230, 226)); d.rectangle((w * .155, h * .4, w * .285, h * .525), fill=(22, 92, 104)); d.text((w * .22, h * .462), '$3', fill=(255, 255, 255), font=font(int(h * .08)), anchor='mm'); return im
def main():
    g = Glb(SRC); mats, imgs, parts = [], {}, {}
    def put(group, mat, P, N, U): parts.setdefault(group, {}).setdefault(mat, []).append(np.concatenate([P, N, U], 1))
    def quad(group, mat, a, b, c, d, uv=None, tile=.42):
        p = np.array([a, b, c, d], float); n = np.cross(p[1] - p[0], p[3] - p[0]); n /= np.linalg.norm(n); w, h = np.linalg.norm(p[1] - p[0]) * tile, np.linalg.norm(p[3] - p[0]) * tile; u = np.array(uv or [(0, h), (w, h), (w, 0), (0, 0)], float); i = [0, 1, 2, 0, 2, 3]; put(group, mat, p[i], np.tile(n, (6, 1)), u[i])
    lower = {}
    for n, q in enumerate(g.j['nodes']):
        if 'mesh' not in q: continue
        name = q.get('name', ''); M = g.at(n)
        for p in g.j['meshes'][q['mesh']]['primitives']:
            at = p['attributes']; m = g.j['materials'][p['material']]; mat = m['name']; P = g.read(at['POSITION']).astype(float) @ M[:3, :3].T + M[:3, 3]; N = g.read(at['NORMAL']).astype(float) @ np.linalg.inv(M[:3, :3]); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9); U = g.read(at['TEXCOORD_0']).astype(float); F = g.read(p['indices']).ravel(); lo, hi = P.min(0), P.max(0)
            if name.startswith('Railing.001'): continue
            if mat in ('Posters', 'metro_map'):  # panneau redessiné, à la même place
                k = 0 if mat == 'metro_map' else int(name[7:9]) - 1; cell = (0, 0, 1, 1) if mat == 'metro_map' else (k % 4 / 4, k // 4 / 2, (k % 4 + 1) / 4, (k // 4 + 1) / 2); e = [(cell[0], cell[3]), (cell[2], cell[3]), (cell[2], cell[1]), (cell[0], cell[1])]; y0, y1 = lo[1], hi[1]; r = .06
                if hi[0] - lo[0] < .2: side = -1 if lo[0] > 0 else 1; x = lo[0] if side < 0 else hi[0]; z0, z1 = (lo[2], hi[2]) if side < 0 else (hi[2], lo[2]); f = lambda y, z, o=0: (x + side * o, y, z); t = np.sign(z1 - z0); quad('station', 'material_0', f(y0, z0), f(y0, z1), f(y1, z1), f(y1, z0)); quad('station', mat, f(y0 + r, z0 + t * r, .012), f(y0 + r, z1 - t * r, .012), f(y1 - r, z1 - t * r, .012), f(y1 - r, z0 + t * r, .012), e)
                else: z = lo[2]; quad('station', 'material_0', (hi[0], y0, z), (lo[0], y0, z), (lo[0], y1, z), (hi[0], y1, z)); quad('station', mat, (hi[0] - r, y0 + r, z - .012), (lo[0] + r, y0 + r, z - .012), (lo[0] + r, y1 - r, z - .012), (hi[0] - r, y1 - r, z - .012), e)
            else:
                num = int(name[5:8]) if name.startswith('Door.') else 0
                if 22 <= num <= 27: group = 'door' + str(num % 2)
                elif name.startswith(('subway', 'seats', 'Railing_V')) or num or name.startswith('Glass.') and int(name[6:9]) >= 14: group = 'train'
                elif name.startswith('automatic_ticket_gate_D'): group = 'bar' + str(int(np.floor((lo[0] + 2.6) / 1.15 + .3)))
                else: group = 'station'
                f = F.reshape(-1, 3)[:, ::-1].ravel() if np.linalg.det(M[:3, :3]) < 0 else F; put(group, mat, P[f], N[f], U[f])
            if mat not in imgs:
                t = m.get('pbrMetallicRoughness', {}).get('baseColorTexture'); imgs[mat] = None if t is None else g.image(g.j['textures'][t['index']]['source'])
    # Haut de l'escalier refermé en édicule, et tunnels sombres au bout du quai.
    z0, z1, x0, x1, t = 54.68, 59.58, 2.0, 12.54, 8.3; quad('station', 'tile_tile', (x0, 4.5, z1), (x1, 4.5, z1), (x1, t, z1), (x0, t, z1)); quad('station', 'tile_tile', (x1, 4.5, z0), (x0, 4.5, z0), (x0, t, z0), (x1, t, z0)); quad('station', 'tile_tile', (x0, 4.6, z0), (x0, 4.6, z1), (x0, t, z1), (x0, t, z0)); quad('station', 'ConcreteBare', (x0, t, z0), (x1, t, z0), (x1, t, z1), (x0, t, z1)); quad('station', 'tile_tile', (x1 + .1, 5.8, z1), (x1 + .1, 5.8, z0), (x1 + .1, t, z0), (x1 + .1, t, z1))
    for a, b in ((-7.3, -14), (39.4, 52)):
        s = 1 if b > a else -1; quad('station', 'dark', (-10.1, -5.5, b), (-3.5, -5.5, b), (-3.5, 1.3, b), (-10.1, 1.3, b)); [quad('station', 'dark', (x, -5.5, a), (x, -5.5, b), (x, 1.3, b), (x, 1.3, a)) for x in (-10.1, -5.2)]; quad('station', 'dark', (-10.1, -5.45, a), (-3.5, -5.45, a), (-3.5, -5.45, b), (-10.1, -5.45, b)); quad('station', 'dark', (-10.1, 1.2, a), (-3.5, 1.2, a), (-3.5, 1.2, b), (-10.1, 1.2, b))
    imgs['dark'] = None; imgs['metro_map'] = plan(); imgs['Posters'] = posters(); imgs['Vending_machine'] = snacks(imgs['Vending_machine']); imgs['ticket_machine'] = tickets(imgs['ticket_machine']); mats = sorted(imgs); b = b'MBM1' + struct.pack('<i', len(mats)); word = lambda s: struct.pack('<B', len(s)) + s.encode()
    for m in mats:
        j = b''
        if imgs[m] is not None: o = io.BytesIO(); imgs[m].convert('RGB').save(o, 'JPEG', quality=90); j = o.getvalue()
        b += word(m) + struct.pack('<i', len(j)) + j
    b += struct.pack('<i', len(parts))
    for name, sub in sorted(parts.items()):
        b += word(name) + struct.pack('<i', len(sub)); n = 0; lo = np.full(3, 1e9); hi = -lo
        for m, v in sorted(sub.items()): v = np.concatenate(v); v[:, :3] += SHIFT; lo = np.minimum(lo, v[:, :3].min(0)); hi = np.maximum(hi, v[:, :3].max(0)); r, inv = np.unique(v.round(4), axis=0, return_inverse=True); n += len(v) // 3; b += struct.pack('<iii', mats.index(m), len(r), len(v)) + r.astype('<f4').tobytes() + inv.ravel().astype('<u2').tobytes(); assert len(r) < 65536
        print(name, n, 'triangles', lo.round(2), hi.round(2))
    open(OUT + '/metro.bin', 'wb').write(b); print(len(b) // 1000, 'ko'); imgs['Posters'].save('/tmp/x.png') if False else None
if __name__ == '__main__': main()
