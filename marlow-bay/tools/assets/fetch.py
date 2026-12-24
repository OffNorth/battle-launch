#!/usr/bin/env python3
"""Télécharge les sources libres (CC0) utilisées pour fabriquer les textures du jeu.

Usage : python3 fetch.py <dossier de cache>
Sources : ambientCG (https://ambientcg.com, CC0 1.0). Rien n'est envoyé, seulement téléchargé.
"""
import concurrent.futures as cf, os, subprocess, sys, zipfile

# nom de matière dans le jeu : (identifiant ambientCG, côté du carreau en mètres). L'ordre est celui des couches de la texture.
SURFACES = [
    ("plain", "SurfaceImperfections015", 1.5), ("asphalt", "Asphalt031", 2.0), ("tar", "Road012B", 3.0), ("slabs", "PavingStones112", 3.0),
    ("concrete", "Concrete042A", 3.0), ("plaster", "PaintedPlaster017", 2.0), ("brick", "Bricks085", 2.4), ("brick_painted", "Bricks060", 1.2),
    ("stone", "Bricks066", 2.4), ("roof_tiles", "RoofingTiles014B", 2.9), ("shingles", "RoofingTiles003", 2.4), ("gravel", "Gravel043", 1.6),
    ("corrugated", "CorrugatedSteel007A", 2.0), ("paint_metal", "PaintedMetal012", 1.6), ("steel", "Metal050B", 1.0), ("planks", "Planks023A", 1.2),
    ("siding", "WoodSiding009", 1.2), ("bark", "Bark012", 0.9), ("grass", "Grass004", 1.4), ("dirt", "Ground067", 2.0),
    ("rock", "Rock030", 3.0), ("sand", "Ground054", 3.5), ("cotton", "Fabric061", 0.4), ("rust", "Rust009", 1.6),
    ("leather", "Leather037", 0.35), ("rubber", "Rubber004", 0.75), ("cobbles", "PavingStones119", 1.15), ("plaza", "PavingStones146", 2.4),
    ("soil", "Ground048", 1.4), ("lawn", "Grass005", 1.4), ("forest", "Ground023", 2.0), ("wood_painted", "PaintedWood009C", 1.2),
]
FOLIAGE = ["LeafSet019", "LeafSet014", "LeafSet024", "LeafSet023", "Foliage001", "Foliage006"]

def get(asset, res, cache):
    d = os.path.join(cache, asset)
    if os.path.isdir(d) and any(f.endswith("_Color.jpg") for f in os.listdir(d)): return d
    z = d + ".zip"; url = f"https://ambientcg.com/get?file={asset}_{res}-JPG.zip"
    subprocess.run(["curl", "-s", "-f", "-L", "--retry", "3", "-m", "300", "-o", z, url], check=True)
    os.makedirs(d, exist_ok=True)
    with zipfile.ZipFile(z) as f:
        for n in f.namelist():
            if n.endswith(".jpg") and "/" not in n and ".." not in n: f.extract(n, d)
    os.remove(z); return d

if __name__ == "__main__":
    cache = sys.argv[1]; os.makedirs(cache, exist_ok=True)
    with cf.ThreadPoolExecutor(4) as ex:
        for r in ex.map(lambda a: get(a, "2K", cache), [a for _, a, _ in SURFACES] + FOLIAGE): print(r)
