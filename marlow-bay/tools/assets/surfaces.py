#!/usr/bin/env python3
"""Assemble les deux planches 8192 x 4096 (32 matières de 1024 px) lues par game/surface.gdshader.

Usage : python3 surfaces.py <cache de fetch.py> <dossier assets du jeu> <fichier C# de sortie>
  surf_color.jpg  : couleur divisée par sa moyenne (0,25 en lumière linéaire = « neutre ») ; le jeu la multiplie par la teinte voulue.
  surf_relief.jpg : normale x, normale y, rugosité.
"""
import glob, multiprocessing as mp, os, sys
import numpy as np
from PIL import Image
from fetch import SURFACES
N = 1024

def lin(a): return np.where(a <= .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4)
def srgb(a): return np.where(a <= .0031308, a * 12.92, 1.055 * np.clip(a, 0, None) ** (1 / 2.4) - .055)
def load(d, k, mode="RGB"):
    f = glob.glob(f"{d}/*_{k}.jpg")
    return np.asarray(Image.open(f[0]).convert(mode), np.float32) / 255 if f else None
def square(a):
    """Réduit de moitié par moyenne ; une image 2:1 est répétée pour rester carrée."""
    h, w = a.shape[:2]; f = w // N; a = a[:h // f * f, :w // f * f].reshape(h // f, f, w // f, f, -1).mean((1, 3))
    return np.concatenate([a] * (N // a.shape[0]), 0)

def build(job):
    i, (name, asset, size), cache = job; d = f"{cache}/{asset}"
    c = lin(load(d, "Color")); n = load(d, "NormalGL") * 2 - 1; r = load(d, "Roughness", "L"); ao = load(d, "AmbientOcclusion", "L")
    if name == "plain": c = np.full_like(c, .5) * (1 + (r[..., None] - r.mean()) * .25)      # peinture lisse : seule la brillance varie
    if name == "corrugated": c = .5 + (c - c.mean((0, 1))) * .9
    if name == "paint_metal": c = c.mean((0, 1)) + (c - c.mean((0, 1))) * .5
    if ao is not None: c = c * (ao[..., None] ** .8)
    c = square(c); n = square(n); r = square(r)[..., 0]
    mean = c.mean((0, 1)); det = c / mean
    # Une normale moyennée raccourcit : la surface paraît plus mate, comme dans la réalité vue de loin.
    ln = np.linalg.norm(n, axis=2, keepdims=True); n = n / ln; r = np.clip(np.sqrt(r * r + (1 - np.clip(ln[..., 0], 0, 1)) * .35), .04, 1)
    if name == "sand": n[..., :2] *= 1.3
    col = (srgb(np.clip(det * .25, 0, 1)) * 255 + .5).astype(np.uint8); rel = (np.stack([n[..., 0] * .5 + .5, n[..., 1] * .5 + .5, r], 2) * 255 + .5).astype(np.uint8)
    return i, name, size, srgb(mean), float(r.mean()), col, rel

if __name__ == "__main__":
    cache, out, cs = sys.argv[1:4]; os.makedirs(out, exist_ok=True); W, H = 8, 4
    color = np.zeros((H * N, W * N, 3), np.uint8); relief = np.zeros_like(color); rows = []
    with mp.Pool(4) as p:
        for i, name, size, mean, rough, a, b in p.imap(build, [(i, s, cache) for i, s in enumerate(SURFACES)]):
            y, x = i // W * N, i % W * N; color[y:y + N, x:x + N] = a; relief[y:y + N, x:x + N] = b
            rows.append((i, name, size, (np.clip(mean, 0, 1) * 255 + .5).astype(int), rough)); print(i, name, size, rows[-1][3], round(rough, 2))
    Image.fromarray(color).save(f"{out}/surf_color.jpg", quality=88, subsampling=0); Image.fromarray(relief).save(f"{out}/surf_relief.jpg", quality=86, subsampling=0)
    pas = lambda s: "".join(p.capitalize() for p in s.split("_"))
    with open(cs, "w") as f:
        f.write("namespace MarlowBay\n{\n    /// <summary>Matières scannées. Fichier produit par tools/assets/surfaces.py : ne pas modifier à la main.</summary>\n    public enum Surf : byte { " + ", ".join(pas(r[1]) for r in rows) + " }\n    public static class SurfTable\n    {\n")
        f.write("        /// <summary>Côté du carreau, en mètres.</summary>\n        public static readonly float[] Size = { " + ", ".join(f"{r[2]:g}f" for r in rows) + " };\n")
        f.write("        /// <summary>Couleur moyenne d'origine de chaque matière.</summary>\n        public static readonly int[] Natural = { " + ", ".join("0x%02X%02X%02X" % tuple(r[3]) for r in rows) + " };\n    }\n}\n")
