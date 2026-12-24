#!/usr/bin/env python3
"""Compose la planche de feuillage 2048 x 2048 (couleur + découpe) à partir des feuilles scannées d'ambientCG (CC0).

Usage : python3 foliage.py <cache de fetch.py> <image de sortie .png>
Cases (pixels) : palme 0,0 2048x512 | rameau foncé 0,512 1024x1024 | rameau clair 1024,512 1024x1024
                 conifère 0,1536 512x512 | herbe 512,1536 | fleurs 1024,1536 | haie 1536,1536
"""
import glob, sys
import numpy as np
from PIL import Image, ImageDraw
rng = np.random.default_rng(7)

def sheet(cache, name):
    d = f"{cache}/{name}/{name}_2K-JPG_"; a = Image.open(d + "Opacity.jpg").convert("L"); return Image.merge("RGBA", (*Image.open(d + "Color.jpg").convert("RGB").split(), a))
def cells(im, nx, ny):
    """Découpe une grille de feuilles, chacune recadrée au plus juste."""
    w, h = im.size; out = []
    for j in range(ny):
        for i in range(nx):
            c = im.crop((i * w // nx, j * h // ny, (i + 1) * w // nx, (j + 1) * h // ny)); b = c.getchannel("A").point(lambda v: 255 if v > 100 else 0).getbbox(); out.append(c.crop(b))
    return out
def tone(im, k, warm=0.0):
    a = np.asarray(im, np.float32).copy(); a[..., :3] *= np.array([k * (1 + warm), k, k * (1 - warm)]); return Image.fromarray(a.clip(0, 255).astype(np.uint8), "RGBA")
def put(canvas, im, at, angle, length, width=None, k=1.0, warm=0.0, wrap=False):
    """Colle une feuille, pied au point `at`, pointe dans la direction `angle` (0 = haut, sens horaire)."""
    w, h = im.size; s = length / h; im = tone(im, k, warm).resize((max(2, round(width or w * s)), max(2, round(length))), Image.LANCZOS); w, h = im.size
    box = Image.new("RGBA", (w, h * 2), (*[int(v) for v in np.asarray(im)[..., :3].reshape(-1, 3).mean(0)], 0)); box.paste(im, (0, 0)); r = box.rotate(-angle, Image.BICUBIC, expand=True); x, y = round(at[0] - r.width / 2), round(at[1] - r.height / 2)
    W, H = canvas.size
    for dx in ((-W, 0, W) if wrap else (0,)):
        for dy in ((-H, 0, H) if wrap else (0,)):
            X, Y = x + dx, y + dy
            if X < W and Y < H and X + r.width > 0 and Y + r.height > 0: canvas.alpha_composite(r.crop((max(0, -X), max(0, -Y), r.width, r.height)), (max(0, X), max(0, Y)))
def box(z, r):
    for ax in (0, 1):
        c = np.cumsum(np.pad(z, [(r + 1, r) if i == ax else (0, 0) for i in range(3)]).astype(np.float64), ax); n = z.shape[ax]; z = (np.take(c, range(2 * r + 1, 2 * r + 1 + n), ax) - np.take(c, range(n), ax)) / (2 * r + 1)
    return z
def bleed(im):
    """Étend la couleur sous les zones transparentes : pas de liseré quand l'image est réduite."""
    a = np.asarray(im, np.float32) / 255; al = a[..., 3:]; acc = a[..., :3] * al; w = al.copy(); out = np.where(al > .02, a[..., :3], 0); done = al > .02
    for r in (2, 6, 18, 54, 160):
        m, n = box(acc, r), box(w, r); ok = (n > 1e-3) & ~done; out = np.where(ok, m / np.maximum(n, 1e-3), out); done |= ok
    out = np.where(done, out, (acc.sum((0, 1)) / max(w.sum(), 1))); return Image.fromarray((np.concatenate([out, al], 2) * 255 + .5).clip(0, 255).astype(np.uint8), "RGBA")

def branch(leaves, size, leaf, n1, seed, warm):
    """Rameau : tige courbe, brindilles, feuilles. L'arrière est posé d'abord, plus sombre."""
    r = np.random.default_rng(seed); im = Image.new("RGBA", (size, size), (0, 0, 0, 0)); twigs = []; stem = []; x, y, a = size * .5, size * .985, r.uniform(-6, 6)
    for i in range(26): stem.append((x, y)); x += np.sin(np.radians(a)) * size * .031; y -= np.cos(np.radians(a)) * size * .031; a += r.uniform(-5, 5) - a * .06
    for i in range(3, 26):
        for side in (-1, 1):
            if r.random() < .12: continue
            L = size * (.37 - .62 * abs(i / 25 - .36) ** 1.35) * r.uniform(.8, 1.12); t = [stem[i]]; b = side * r.uniform(48, 72) * (1 - .5 * i / 26); px, py = stem[i]
            for k in range(9): px += np.sin(np.radians(b)) * L / 9; py -= np.cos(np.radians(b)) * L / 9; b *= .955; b += r.uniform(-5, 5); t.append((px, py))
            twigs.append((t, r.random(), b))
    twigs.append((stem[-8:], .9, a)); twigs.sort(key=lambda q: q[1]); dr = ImageDraw.Draw(im)
    for q, (t, depth, b) in enumerate(twigs):
        if q == len(twigs) // 3:
            for i in range(25): dr.line([stem[i], stem[i + 1]], fill=(74, 58, 42, 255), width=max(3, round(size * .014 * (1 - i / 30))))
        dr.line(t, fill=(84, 74, 46, 255), width=max(2, size // 340)); k0 = .50 + .50 * depth
        for k in range(1, len(t)):
            for s in (-1, 1): put(im, leaves[r.integers(len(leaves))], t[k], b + s * r.uniform(25, 75) + r.uniform(-14, 14), size * leaf * r.uniform(.72, 1.12), None, k0 * r.uniform(.84, 1.14), warm + r.uniform(-.05, .07))
        put(im, leaves[r.integers(len(leaves))], t[-1], b + r.uniform(-20, 20), size * leaf * r.uniform(.85, 1.15), None, k0 * r.uniform(.9, 1.15), warm)
    return im

def palm(blades, W=2048, H=512):
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(im); n = 74
    for layer in range(2):
        for i in range(n):
            u = (i + .5 * layer + rng.uniform(-.2, .2)) / n; x = W * (.07 + .90 * u); L = (H * .54) * (np.sin(np.pi * min(1, .20 + .86 * u)) ** .7 + .10)
            for s in (-1, 1):
                lean = 32 + 40 * (1 - u) + rng.uniform(-7, 7); put(im, blades[rng.integers(len(blades))], (x, H / 2 + s * 2), 90 + s * lean, L * rng.uniform(.88, 1.06), rng.uniform(15, 22), (.72 if layer == 0 else 1.02) * rng.uniform(.88, 1.12), .03 + .06 * rng.random())
    for i in range(60): a, b = i / 60, (i + 1) / 60; d.line([(W * a * .985, H / 2), (W * b * .985, H / 2)], fill=(150 - int(40 * a), 160 - int(20 * a), 84, 255), width=max(3, round(22 * (1 - a) ** .8 + 3)))
    return im

def grass(blades, size=512):
    im = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    for i in range(46):
        f = i / 46; a = rng.normal(0, 22); put(im, blades[rng.integers(len(blades))], (size * (.5 + rng.normal(0, .13)), size * .995), a, size * rng.uniform(.45, .98) * (1 - abs(a) / 120), rng.uniform(11, 19), .5 + .55 * f, rng.uniform(0, .12))
    return im
def flowers(size=512):
    """Têtes de fleurs blanches, que le jeu teinte ; feuillage vert à part."""
    im = Image.new("RGBA", (size, size), (0, 0, 0, 0)); q = 4; petal = Image.new("RGBA", (60 * q, 90 * q), (255, 255, 255, 0)); d = ImageDraw.Draw(petal); d.ellipse((4 * q, 2 * q, 56 * q, 86 * q), fill=(236, 236, 236, 255))
    for i in range(9): d.line([(30 * q, 88 * q), ((8 + 5.5 * i) * q, 10 * q)], fill=(205, 205, 205, 255), width=q)
    for i in range(26):
        x, y, R = rng.uniform(.13, .87) * size, rng.uniform(.13, .87) * size, size * rng.uniform(.075, .115); k = .68 + .32 * i / 26; n = rng.integers(5, 8); a0 = rng.uniform(0, 360)
        for ring in range(2):
            for j in range(n): put(im, petal, (x, y), a0 + (j + .5 * ring) * 360 / n, R * (1 - .28 * ring), R * .72, k * (.86 + .14 * ring) * rng.uniform(.93, 1.03))
        e = ImageDraw.Draw(im); e.ellipse((x - R * .2, y - R * .2, x + R * .2, y + R * .2), fill=(int(214 * k), int(170 * k), int(70 * k), 255))
    return im
def hedge(leaves, size=512):
    im = Image.new("RGBA", (size, size), (0, 0, 0, 0)); N = 420
    for i in range(N): put(im, leaves[rng.integers(len(leaves))], rng.uniform(0, size, 2), rng.uniform(0, 360), size * rng.uniform(.085, .13), None, .30 + .75 * (i / N) ** 1.4 * rng.uniform(.85, 1.15), rng.uniform(-.04, .08), wrap=True)
    return im

if __name__ == "__main__":
    cache, out = sys.argv[1:3]; dark, light, heart = cells(sheet(cache, "LeafSet024"), 3, 3), cells(sheet(cache, "LeafSet014"), 3, 2), cells(sheet(cache, "LeafSet023"), 2, 3)
    blades = cells(sheet(cache, "Foliage001"), 9, 1); blades = [blades[i] for i in (0, 1, 3, 5, 7)]
    pine = sheet(cache, "LeafSet019"); w, h = pine.size; p = pine.crop((0, round(h * .63), w, h)); p = p.crop(p.getchannel("A").point(lambda v: 255 if v > 100 else 0).getbbox()).rotate(-90, expand=True)
    atlas = Image.new("RGBA", (2048, 2048), (0, 0, 0, 0)); atlas.paste(bleed(palm(blades)), (0, 0)); atlas.paste(bleed(branch(dark, 1024, .082, 0, 3, .02)), (0, 512)); atlas.paste(bleed(branch(light, 1024, .094, 0, 11, .0)), (1024, 512))
    c = Image.new("RGBA", (512, 512), (0, 0, 0, 0)); p.thumbnail((300, 506), Image.LANCZOS)
    for x, a, k in ((150, -26, .62), (362, 26, .62), (200, -12, .8), (312, 12, .8), (256, 0, 1.0)): put(c, p.transpose(Image.FLIP_LEFT_RIGHT) if x > 256 else p, (256, 508), a, 480 if a == 0 else 430, None, k)
    atlas.paste(bleed(c), (0, 1536)); atlas.paste(bleed(grass(blades)), (512, 1536)); atlas.paste(bleed(flowers()), (1024, 1536)); atlas.paste(bleed(hedge(dark)), (1536, 1536)); atlas.save(out, optimize=True); a = np.asarray(atlas, np.float32)
    for n, b in dict(palme=(0, 0, 2048, 512), fonce=(0, 512, 1024, 1536), clair=(1024, 512, 2048, 1536), pin=(0, 1536, 512, 2048), herbe=(512, 1536, 1024, 2048), fleurs=(1024, 1536, 1536, 2048), haie=(1536, 1536, 2048, 2048)).items(): q = a[b[1]:b[3], b[0]:b[2]]; m = q[..., 3] > 128; print(n, "plein %.2f" % m.mean(), "couleur", q[m][:, :3].mean(0).astype(int))
