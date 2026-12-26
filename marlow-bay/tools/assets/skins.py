"""
Tenues, casques, masques et espèces ajoutés aux habitants (exécuté par people.py, étapes « more » et « tex »).
PACKS : dossier où sont ouverts les « asset packs » de la communauté MakeHuman (makehumancommunity.org), un sous-dossier par paquet.
Seuls des modèles CC0 ou CC-BY sans mention contraire sont pris ; leurs auteurs sont cités dans le README. Emblèmes et logos sont effacés.
"""
import glob
def found(n):
    d = glob.glob(f'{PACKS}/*/clothes/{n}') + glob.glob(f'{PACKS}/*/skins/{n}'); assert d, n; return d[0]
def image(d, name=None):
    f = [x for x in os.listdir(d) if x.lower().endswith(('.png', '.jpg'))]; ok = [x for x in f if not any(w in x.lower() for w in ('nrm', 'spec', 'norm', 'rough', 'metal', '_map', 'disp', 'bump'))]; return pic(d + '/' + (name or max(ok, key=lambda x: os.path.getsize(d + '/' + x))))
def bumpmap(d):
    f = [x for x in os.listdir(d) if any(w in x.lower() for w in ('nrm', 'norm')) and x.lower().endswith(('.png', '.jpg'))]; return pic(d + '/' + f[0]) if f else None

# Couches 42 à 60 de la planche : une image entière, ou quatre par couche.
FULL = {'ninja': (42, 'mindfront_f_ninja'), 'cyborg': (43, 'joachip_cyborg_suit'), 'galactic': (44, 'thegreatengineer_galactic_warrior_uniform'), 'jupiter': (45, 'matcreator_mc-scifi-armor_jupiter7'), 'helios': (46, 'matcreator_mc-scifi-armor_helios'), 'robe': (47, 'donitz_monk_robe'), 'dinner': (48, 'toigo_suit_with_dinner_jacket'), 'vest': (49, 'mindfront_tactical_vest_*')}
HIDES = {'grey': (50, 'bobby_03_grey_skinned_person'), 'scale': (51, 'spreadcore_green_alien_skin_2'), 'plate': (52, 'spreadcore_gray_alien_bio_armor_skin_1'), 'feline': (53, 'reizibarrientos_blue_leopard_skin'), 'brute': (54, 'sonntag78_orkifyheadtarget_custom_skin'), 'undead': (55, 'naim_abbassi_zombie_skin')}
TILES = {n: (56 + i // 4, i % 4, d) for i, (n, d) in enumerate([('jacket', 'elvs_emt_uniform_jacket_*'), ('pants', 'elvs_emt_uniform_pants_*'), ('boots', 'mindfront_shoes_biker_boots_*'), ('racem', 'elvs_racing_fire_suit_male1'), ('racef', 'elvs_racing_fire_suit_female1'), ('skinsuit', 'matcreator_mc-skinsuit_2022'), ('tunic', 'rehmanpolanski_viking_tunic'), ('breeches', 'rehmanpolanski_viking_pants'), ('hide_boots', 'rehmanpolanski_viking_boots'), ('steel', 'mindfront_helmet_kz45'), ('net', 'mrgreaterthan_m1_helmet'), ('dragon', 'culturalibre_warrior_helmet'), ('xmas', 'joepal_xmas_cap'), ('gas', 'gredal_gas_mask'), ('bandana', 'culturalibre_bandana_mask'), ('plague', 'elvs_plague_doctor_mask'), ('surgical', 'joepal_medical_mouth_protection'), ('sunhat', 'drednicolson_pith_helmet'), ('eyes2', None)])}
RELIEF = {'ninja': 11, 'cyborg': 12, 'vest': 13, 'robe': 14, 'dinner': 15}  # planche des reliefs
# Zone de teinte : 1 haut, 2 bas, 3 couleur d'origine, 4 chaussures, 7 chapeau.
TINT = {'ninja': 1, 'cyborg': 3, 'galactic': 3, 'jupiter': 2, 'helios': 2, 'robe': 1, 'dinner': 3, 'vest': 3, 'jacket': 1, 'pants': 2, 'boots': 4, 'skinsuit': 1, 'tunic': 3, 'breeches': 3, 'hide_boots': 3, 'steel': 7, 'net': 7, 'dragon': 3, 'xmas': 3, 'gas': 3, 'bandana': 3, 'plague': 3, 'surgical': 3, 'sunhat': 7}

_wear = {}
def piece(n, sex):
    d = (FULL.get(n) or TILES.get(n))[-1] if n in FULL or n in TILES else {'moto': 'culturalibre_motorcycle_helmet', 'cowl': 'culturalibre_hero-heroine_hood_1', 'robe_hood': 'donitz_monk_robe_hood'}[n]
    if n == 'race': pass
    d = d.replace('*', sex) if '*' in d else d
    if d not in _wear: _wear[d] = Clo(found(d))
    return _wear[d]

# ---- Images -----------------------------------------------------------------------------------------------------------
def bleed(im, o):
    """Remplace le fond de l'image par la couleur des bords voisins : rien ne bave quand l'image est réduite au loin."""
    N = im.size[0]; m = raster(o, np.ones(len(o.f), bool), N).astype(float); a = np.asarray(im).astype(float) * m[..., None]; out = np.asarray(im).astype(float).copy(); todo = m < .5
    for r in (3, 10, 40, 200):
        blur = lambda z: np.asarray(Image.fromarray(z.clip(0, 255).astype(np.uint8)).filter(ImageFilter.BoxBlur(r))).astype(float)
        w = blur(m * 255); c = np.stack([blur(a[..., i]) for i in range(3)], -1); ok = todo & (w > 12); out[ok] = (c[ok] / w[ok][:, None] * 255).clip(0, 255); todo &= ~ok
    out[todo] = out[m > .5].mean(0); return Image.fromarray(out.astype(np.uint8))
def more_textures():
    def whole(n, lay, d):
        im = bleed(image(found(d.replace('*', 'male'))).resize((2048, 2048), Image.LANCZOS), piece(n, 'male').obj); a = np.asarray(im).astype(float) / 255
        if TINT[n] != 3: o = piece(n, 'male').obj; m = raster(o, np.ones(len(o.f), bool), 2048); v = neutral(a, m, 60, .8 if n != 'robe' else .7, 1.8); v[~m] = v[m].mean(); a = srgb(np.repeat(v[..., None], 3, -1))
        elif n in ('cyborg', 'galactic'): a = srgb(np.clip(lin(a) * (1.5 if n == 'cyborg' else 1), 0, 1))
        put(lay, (np.asarray(Image.fromarray((a * 255 + .5).clip(0, 255).astype(np.uint8)).resize((L, L), Image.LANCZOS))))
        if n in RELIEF: z = np.zeros((L, L, 3), np.uint8); z[..., 2] = 255; z[..., :2] = np.asarray(bumpmap(found(d.replace('*', 'male'))).resize((L, L), Image.LANCZOS))[..., :2]; putn(RELIEF[n], z)
    for n, (lay, d) in FULL.items(): whole(n, lay, d)
    for n, (lay, d) in HIDES.items():
        dd = found(d); im = image(dd, 'greyskinned_person.png' if n == 'grey' else None); im = im.resize((2048, 2048), Image.LANCZOS)
        if n == 'undead':  # peau pâle et marbrée : les plaies rouges sont fondues dans le teint voisin
            a = np.asarray(im).astype(float) / 255; red = (a[..., 0] > a[..., 1] + .13) & (a[..., 0] > a[..., 2] + .10); red = np.asarray(Image.fromarray((red * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.GaussianBlur(4))) / 255.; g = a @ LUM; soft_ = np.asarray(im.filter(ImageFilter.GaussianBlur(60))).astype(float) / 255; tone = np.stack([g * .62 + .12, g * .70 + .14, g * .60 + .13], -1); a = a * (1 - red[..., None]) + tone * red[..., None]; a = a * .45 + tone * .55; im = Image.fromarray((a * 255).clip(0, 255).astype(np.uint8))
        a = lin(np.asarray(im).astype(float) / 255); f = a.reshape(-1, 3).mean(0) @ LUM; a = a * {'grey': .30, 'scale': .17, 'plate': .16, 'feline': .42, 'brute': .20, 'undead': .34}[n] / f; put(lay, np.asarray(skinmap(Image.fromarray((srgb(a.clip(0, 1)) * 255 + .5).clip(0, 255).astype(np.uint8)))))
    weave = np.asarray(image(found('elvs_emt_uniform_pants_male')).crop((60, 1100, 1000, 1980)).resize((1024, 1024))).astype(float) / 255; w = lin(weave) @ LUM; w = np.clip(w / np.median(w), .6, 1.5) * .25; w = np.maximum(w, w[::-1]) * .5 + np.minimum(w, w[:, ::-1]) * .5
    for n, (lay, q, d) in TILES.items():
        if n == 'eyes2':  # yeux non humains : pupille fendue jaune, fendue rouge, noire, pâle
            t = Image.new('RGB', (512, 512)); y, x = np.mgrid[0:256, 0:256] / 127.5 - 1; r = np.hypot(x, y); ref = np.asarray(pic(f'{MH}/eyes/materials/brown_eye.png').resize((256, 256), Image.LANCZOS)).astype(float) / 255
            for i, (white, iris, slit) in enumerate((((.55, .50, .20), (.95, .72, .06), .16), ((.16, .05, .04), (.95, .16, .05), .14), ((.03, .03, .04), (.02, .02, .03), 1), ((.62, .74, .78), (.55, .95, 1.), .35))):
                c = np.ones((256, 256, 3)) * white; ring_ = np.clip((.62 - r) / .05, 0, 1)[..., None]; ray = .8 + .2 * np.sin(np.arctan2(y, x) * 37) * np.clip(r * 2, 0, 1); c = c * (1 - ring_) + np.array(iris) * ray[..., None] * ring_; pup = np.clip((.50 - np.hypot(x / slit, y)) / .06, 0, 1)[..., None]; c = c * (1 - pup) + .01 * pup; t.paste(Image.fromarray((c * 255).clip(0, 255).astype(np.uint8)), (i % 2 * 256, i // 2 * 256))
            quad(t, lay, q); continue
        if n in ('jacket', 'pants'): v = w
        else:
            im = image(found(d.replace('*', 'male'))).resize((1024, 1024), Image.LANCZOS)
            if n in ('racem', 'racef'):  # couleur du joueur, liserés clairs, sans logos
                a = np.asarray(im.filter(ImageFilter.MedianFilter(5))).astype(float) / 255; k = Image.fromarray(((a[..., 0] > a[..., 2] + .3) * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(9)).filter(ImageFilter.MaxFilter(13)).filter(ImageFilter.GaussianBlur(1)); k = np.asarray(k) / 255.; v = w * .55 * (1 - k) + .72 * k
            elif TINT[n] == 3:
                quad(bleed(im, piece(n, 'male').obj), lay, q); continue
            else: o = piece(n, 'male').obj; a = np.asarray(im).astype(float) / 255; v = neutral(a, raster(o, np.ones(len(o.f), bool), 1024), 60, .75, 1.8)
        quad(Image.fromarray((srgb(np.repeat(np.asarray(v)[..., None], 3, -1)) * 255).clip(0, 255).astype(np.uint8)), lay, q)
    img = Image.fromarray(sheet); img.resize((COLS * 256, ROWS * 256), Image.LANCZOS).save(OUT + '/people_low.jpg', quality=88)

# ---- Allègement ----
def weld(P, F, UV, FT, seams=True):
    """Soude les sommets doublés (souvent un par face dans ces modèles) ; sans `seams`, même le long des coutures de l'image. Ôte les faces en double et les doublures intérieures."""
    _, a, p = np.unique(np.round(P, 3), axis=0, return_index=True, return_inverse=True); F2 = a[p.ravel()][F]; _, b, u = np.unique(np.round(UV, 3), axis=0, return_index=True, return_inverse=True); T2 = b[u.ravel()][FT]
    if not seams: first = np.zeros(len(P), int); first[F2.ravel()[::-1]] = T2.ravel()[::-1]; T2 = first[F2]
    ok = (F2[:, 0] != F2[:, 1]) & (F2[:, 1] != F2[:, 2]) & (F2[:, 0] != F2[:, 2]); _, one = np.unique(np.sort(F2, 1), axis=0, return_index=True); keep = np.zeros(len(F), bool); keep[one] = True; ok &= keep; return F2, T2, ok
def big(F, least):
    """Vrai pour les faces des morceaux d'au moins `least` triangles (les rivets d'un masque ne se voient pas en jeu)."""
    lab = np.arange(F.max() + 1)
    while True:
        m = lab[F].min(1); new = lab.copy(); np.minimum.at(new, F.ravel(), np.repeat(m, 3)); new = new[new]
        if (new == lab).all(): break
        lab = new
    k = lab[F[:, 0]]; return np.bincount(k)[k] >= least
# ---- Vêtements ---------------------------------------------------------------------------------------------------------
def tile(UV, q): return np.clip(UV % 1.0001, .002, .998) * .5 + (q % 2 * .5, .5 - q // 2 * .5)
def over(P, F, cloth, clothN, gap):
    """Repousse un vêtement porté par-dessus un autre pour qu'il ne le traverse nulle part."""
    P = P.copy()
    for i in range(0, len(P), 1200):
        d = P[i:i + 1200, None] - cloth[None]; j = np.argsort((d ** 2).sum(-1), 1)[:, :6]; r = np.arange(len(j))[:, None]; out = (d[r, j] * clothN[j]).sum(-1); far = (out[..., None] * clothN[j]); need = np.clip(gap - out, 0, .9); k = need.max(1); m = np.argmax(need, 1); P[i:i + 1200] += clothN[j][np.arange(len(j)), m] * k[:, None]
    return P
def regions(n, c, sex):
    return np.full(len(c.obj.f), TINT.get(n, 1))
def dress(name, sex, wear, limit=5200, shoe=None, **k):
    V = shape(sex, **k); N = allN(V); m = Mesh(sex); gone = set(); cloth = []; clothN = []; P0 = None
    for n in wear:
        c = piece('racef' if n == 'race' and sex == 'female' else 'racem' if n == 'race' else n, sex); n = 'racef' if n == 'race' and sex == 'female' else 'racem' if n == 'race' else n; P = c.fit(V); o = c.obj; w = c.weights(W); w = w / np.maximum(w.sum(1, keepdims=True), 1e-6); Nn = normals(P, o.f)
        if n in ('vest', 'jupiter', 'helios', 'robe', 'galactic') and cloth: P = over(P, o.f, np.concatenate(cloth), np.concatenate(clothN), .10 if n == 'vest' else .04)
        lay, UV = (FULL[n][0], np.clip(o.t % 1.0001, .001, .999)) if n in FULL else (TILES[n][0], tile(o.t, TILES[n][1])); sway = np.zeros(len(P))
        if n == 'robe': sway = soft((V[cube['l-knee'], 1].mean() + 2 - P[:, 1]) / 5) * (P[:, 1] < V[cube['pelvis'], 1].mean())
        gone |= set(int(i) for i in c.gone); cloth.append(P); clothN.append(Nn); F_, T_, ok = weld(P, o.f, UV, o.ft, n not in ('vest', 'jupiter', 'helios')); m.add(P, normals(P, F_[ok]), F_[ok], UV, T_[ok], w, lay, regions(n, c, sex)[ok], sway=sway)
    if shoe: c = clo[shoe]; P = c.fit(V); o = c.obj; lay, q = QUAD[shoe]; gone |= set(int(i) for i in c.gone); cloth.append(P); clothN.append(normals(P, o.f)); m.add(P, normals(P, o.f), o.f, tile(o.t, q), o.ft, c.weights(W), lay, np.full(len(o.f), 4))
    if 'robe' in wear: gone |= set(np.where((V[:, 1] < V[cube['pelvis'], 1].mean() + 2) & (W[:, [6, 7, 8, 10, 11, 12]].sum(1) < .3))[0].tolist())  # rien sous la robe que les bottes
    gone = np.array(sorted(gone), int); mk = np.zeros(len(V), bool); mk[gone] = True; sel = ~headF & ~mk[bodyF].all(1); idx = np.unique(bodyF[sel]); C = np.concatenate(cloth); C = C[::max(1, len(C) // 9000)]; ao = collar(V, idx, C); arm = W[:, [8, 12]].sum(1) < .5; free = idx[(near[sex][idx] > .12) & arm[idx]]; V = tuck(V, N, free, C); ao = 1 - (1 - ao) * np.where(near[sex] < .4, soft(near[sex] / .4), 1)
    # Peau entièrement sous le tissu : inutile de la garder.
    for p in ('body', 'handL', 'handR', 'footL', 'footR'):
        q = sel & (part == p)
        if q.any(): ids = bodyT[q]; u = np.zeros_like(base.t); a = np.unique(ids); u[a] = skinuv(base.t[a], p); m.add(V, N, bodyF[q], u, ids, W, 255, 0, ao=ao)
    rp = world(V, sex)[ring]; m.bake(limit, loose=True, lock=lambda c: np.array([np.abs(c['p'][i] - rp).sum(1).min() < 1e-5 if c['region'][i] == 0 and c['p'][i, 1] > 1.3 else False for i in range(len(c['p']))])); m.name = name; meshes.append(m); print(name, 'triangles', [len(x) // 3 for _, x in m.lod], 'sommets', len(m.v['p']))

def topper(name, sex, n, limit, region=None, whole=False):
    """Casque, chapeau ou masque : suit la tête, d'un seul bloc."""
    c = piece(n, sex); V = GEN[sex]; P = c.fit(V); o = c.obj; w = np.zeros((len(P), 21)); w[:, 4] = 1; m = Mesh(sex); sway = np.zeros(len(P))
    if n in ('robe_hood', 'cowl', 'gas'): k = soft((at(V, 'head')[1] + .1 - P[:, 1]) / 1.4)[:, None]; w = w * (1 - k); w[:, 3] += k[:, 0] * .6; w[:, 2] += k[:, 0] * .4
    if n == 'robe_hood': lay, UV = 47, np.clip(o.t % 1.0001, .001, .999)
    elif n in TILES: lay, UV = TILES[n][0], tile(o.t, TILES[n][1])
    else: lay, UV = 254, np.full((len(o.t), 2), .5)
    reg = np.full(len(o.f), region or TINT.get(n, 7))
    if n == 'moto': im = np.asarray(image(c.dir)).astype(float) / 255; N = im.shape[0]; uv = o.t[o.ft].mean(1) % 1; g = im[((1 - uv[:, 1]) * (N - 1)).astype(int), (uv[:, 0] * (N - 1)).astype(int)].mean(1); reg = np.where(g < (g.min() + g.max()) / 2, 9, 7) if g.max() - g.min() > .03 else reg
    F_, T_, ok = weld(P, o.f, UV, o.ft, n not in ('net', 'dragon', 'moto')); ok &= big(F_, 900) if n == 'plague' else True; m.add(P, normals(P, F_[ok]), F_[ok], UV, T_[ok], w, lay, reg[ok]); m.bake(limit, 4, loose='tight' if n == 'plague' else True); m.name = name; meshes.append(m); print(name, [len(x) // 3 for _, x in m.lod], len(m.v['p']))

# ---- Espèces -----------------------------------------------------------------------------------------------------------
def both(n, k): return [(f'{n.split("/")[0]}/{s}-{n.split("/")[1]}', k) for s in 'lr']
KINDS = {
    'grey': dict(t=both('eyes/eye-scale-incr', 1.5) + both('eyes/eye-corner2-up', 1.) + [('nose/nose-scale-vert-decr', .6), ('nose/nose-scale-depth-decr', 1.4), ('nose/nose-scale-horiz-decr', 1.2), ('mouth/mouth-scale-horiz-decr', 1.4), ('mouth/mouth-scale-depth-decr', 1.), ('chin/chin-triangle', 1.2), ('chin/chin-width-decr', 1.2), ('head/head-fat-decr', .6)] + both('ears/ear-scale-decr', 1.6), dome=.55, eyes=1.32, eye='dark', skin=dict(age=0.)),
    'scale': dict(t=[('nose/nose-scale-depth-decr', 1.2), ('nose/nose-width1-incr', .8), ('mouth/mouth-scale-horiz-incr', 1.3), ('chin/chin-prognathism-incr', .5), ('forehead/forehead-nubian-incr', .6), ('head/head-fat-decr', 1.)] + both('ears/ear-scale-decr', 1.7) + both('cheek/cheek-bones-incr', 1.2) + both('eyes/eye-corner2-up', 1.), dome=0, eyes=1.08, eye='slit', ridge=.16),
    'plate': dict(t=[('chin/chin-width-incr', 1.), ('chin/chin-bones-incr', 1.), ('head/head-square', .8), ('nose/nose-scale-depth-decr', 1.), ('forehead/forehead-temple-incr', .8)] + both('ears/ear-scale-decr', 1.7) + both('cheek/cheek-bones-incr', 1.4), dome=.10, eyes=1., eye='slit', ridge=.10),
    'feline': dict(t=[('nose/nose-width1-incr', 1.), ('nose/nose-scale-depth-decr', .4), ('chin/chin-triangle', .6), ('mouth/mouth-scale-horiz-decr', .4)] + both('eyes/eye-scale-incr', .7) + both('eyes/eye-corner2-up', 1.2) + both('cheek/cheek-bones-incr', .6), extra='titleknown_catgirl_ears', dome=0, eyes=1.05, eye='slit'),
    'brute': dict(t=[('chin/chin-width-incr', 1.3), ('chin/chin-prognathism-incr', 1.2), ('chin/chin-prominent-incr', .8), ('head/head-square', 1.), ('nose/nose-scale-horiz-incr', 1.), ('nose/nose-width1-incr', 1.), ('forehead/forehead-trans-backward', .5), ('mouth/mouth-scale-horiz-incr', 1.)] + both('ears/ear-shape-pointed', 1.6) + both('ears/ear-wing-incr', 1.) + both('cheek/cheek-bones-incr', 1.), dome=0, eyes=.95, eye='slit', ridge=.06),
    'undead': dict(t=[('head/head-fat-decr', 1.3), ('nose/nose-scale-depth-decr', .5)] + both('cheek/cheek-volume-decr', 1.3) + both('eyes/eye-bag-incr', 1.), dome=0, eyes=.97, eye='slit'),
    'elf': dict(t=both('ears/ear-shape-pointed', 2.2) + both('ears/ear-scale-vert-incr', 1.2) + both('ears/ear-wing-incr', .8) + both('eyes/eye-corner2-up', 1.) + [('chin/chin-triangle', .6), ('nose/nose-scale-horiz-decr', .5)], dome=0, eyes=1.03, eye='human'),
}
def morphs(name):
    p = f'{T}{name}.target.gz'
    if os.path.exists(p): return target(p)
    print('déformation absente :', name); return np.zeros(0, int), np.zeros((0, 3))
def alien(name, sex, kind, limit=3000):
    q = KINDS[kind]; V = shape(sex, True, races=(.1, .3, .6), age=.25 if kind in ('brute', 'plate', 'undead') else 0., muscle=.3 if kind in ('brute', 'plate') else 0.); g0 = V.copy(); b = blend[sex][:, 0]; D = np.zeros_like(V)
    for n, k in q['t']: i, d = morphs(n); D[i] += d * k
    if 'extra' in q:
        for l in open(glob.glob(f'{PACKS}/*/targets/*/{q["extra"]}.target')[0]):
            r = l.split()
            if len(r) == 4 and r[0][0] != '#': D[int(r[0])] += [float(x) for x in r[1:]]
    V = V + D * b[:, None]; e = (at(V, 'l-eye'), at(V, 'r-eye')); ey = (e[0] + e[1]) / 2; top = V[np.unique(bodyF[part == 'head']), 1].max()
    if q['dome']:  # crâne haut et large, qui file vers l'arrière
        u = soft((V[:, 1] - ey[1] + .15 - np.clip(V[:, 2] - ey[2] + .5, -1.4, .6) * .3) / 1.1) * b; c = np.array([0, ey[1], ey[2] - .85]); V = V + (V - c) * (.42, .50, .40) * (u * q['dome'] / .55)[:, None]
    if q.get('ridge'):  # arête du front à la nuque
        u = np.exp(-(V[:, 0] / .10) ** 2) * soft((V[:, 1] - ey[1] - .30) / .35) * b; side = np.exp(-((np.abs(V[:, 0]) - .33) / .07) ** 2) * soft((V[:, 1] - ey[1] - .35) / .35) * b; Nn = allN(V); V = V + Nn * ((u + side * .7) * q['ridge'] * (.75 + .25 * np.sin(V[:, 2] * 14)))[:, None]
    if kind == 'grey':  # grands yeux : la peau s'écarte autour d'un globe agrandi
        for o in e: d = V - o; r = np.linalg.norm(d * (1, 1, .6), axis=1); u = np.exp(-(r / .42) ** 2) * b; V = V + d * (.30, .42, .0) * u[:, None]
    N = allN(V); m = Mesh(sex); lay = 255; jaw = np.pad(W, ((0, 0), (0, 2))); k = np.minimum(JAWW, 1)[:, None]; jaw = jaw * (1 - k); jaw[:, 22] = JAWW
    for p in ('head', 'mouth', 'eyeL', 'eyeR'):
        s_ = part == p; ids = bodyT[s_]; u = np.zeros_like(base.t); a = np.unique(ids); u[a] = skinuv(base.t[a], p); m.add(V, N, bodyF[s_], u, ids, jaw if kind != 'elf' else facew(W), lay, 0, ao=np.ones(len(V)) * (.35 if p == 'mouth' else .6 if p != 'head' else 1))
    P = eyes.fit(V); c0 = eyes.fit(g0); w = np.zeros((len(P), 21)); w[:, 4] = 1
    for s_ in (P[:, 0] > 0, P[:, 0] < 0): c = P[s_].mean(0); P[s_] = c + (P[s_] - c) * q['eyes'] + ((0, 0, .02) if kind == 'grey' else 0)
    if q['eye'] == 'dark': m.add(P, normals(P, eyes.obj.f), eyes.obj.f, np.full((1, 2), .5), np.zeros_like(eyes.obj.f), w, 254, 9)
    else:
        lay, t = QUAD['eyes'] if q['eye'] == 'human' else TILES['eyes2'][:2]; UV = np.clip(eyes.obj.t, 0, 1) * .25 + (t % 2 * .5, .75 - t // 2 * .5); m.add(P, normals(P, eyes.obj.f), eyes.obj.f, UV, eyes.obj.ft, w, lay, 5)
    rp = world(V, sex)[ring]; m.bake(limit, lock=lambda c: np.array([np.abs(x - rp).sum(1).min() < 1e-5 if 1.3 < x[1] < 1.6 else False for x in c['p']])); m.name = name; meshes.append(m); print(name, [len(x) // 3 for _, x in m.lod], len(m.v['p']))

SETS = {'army': (['jacket', 'pants', 'boots'], None), 'guard': (['jacket', 'pants', 'boots', 'vest'], None), 'race': (['race'], 'shoes05'), 'ninja': (['ninja'], None), 'cyborg': (['cyborg'], None), 'galactic': (['boots', 'galactic'], None), 'jupiter': (['skinsuit', 'jupiter'], None), 'helios': (['skinsuit', 'helios'], None), 'robe': (['hide_boots', 'robe'], None), 'viking': (['tunic', 'breeches', 'hide_boots'], None), 'dinner': (['dinner'], 'shoes01')}
def more():
    A = dict(races=(1 / 3,) * 3, weight=0.0)
    for sex, t in (('male', 'm'), ('female', 'f')):
        for n, (w, s) in SETS.items():
            JOBS.append((dress, (f'{t}_{n}', sex, w), dict(A, limit=6400 if n == 'guard' else 5200, shoe=s, muscle=.15 if sex == 'male' else 0.0)))
            if n in ('army', 'guard'): JOBS.append((dress, (f'{t}_{n}_big', sex, w), dict(A, weight=.75, limit=6400 if n == 'guard' else 5200, shoe=s)))
        for n, l in (('steel', 1100), ('net', 1300), ('dragon', 1500), ('xmas', 600), ('sunhat', 700), ('moto', 1100), ('robe_hood', 900)): JOBS.append((topper, (f'{t}_{n}', sex, n, l), dict(region=1 if n == 'robe_hood' else None)))
        for n, l in (('gas', 1500), ('bandana', 600), ('plague', 2600), ('surgical', 300), ('cowl', 900)): JOBS.append((topper, (f'{t}_mask_{n}', sex, n, l), {}))
        for k in KINDS: JOBS.append((alien, (f'{t}_head_{k}', sex, k), {}))
