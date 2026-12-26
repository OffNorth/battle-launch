"""
Little Verona : le modèle « Pizzeria » d'Elbolillo (un quartier de brique et sa pizzeria meublée) préparé pour le jeu.
Usage : python3 -I verona.py <pizzeria.glb> <dossier assets du jeu> <core/VeronaData.cs>
- les chaussées, lampadaires, feux et arbres du modèle sont ôtés : le jeu a de vraies rues à cet endroit ;
- toutes les enseignes, réclames et marques photographiées sont repeintes pour des commerces inventés, avec plusieurs variantes par façade ;
- chaque immeuble commerçant devient un lieu du jeu (position, porte, genre, nom), écrit dans VeronaData.cs.
Produit verona.bin, verona_color.jpg (planche de couches de 512 points), verona_low.jpg (256) et verona_lit.png (fenêtres et vitrines éclairées la nuit).
Repère : milieu du quartier en (0, 0), y = 0 au sol, x est, z sud. Auteur et licence : README.
"""
import io, os, random, struct, sys, zlib
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from guests import Glb, mo
SRC, OUT, DATA = sys.argv[1:4]; L = 512; FONT = OUT + '/fonts/barlow-700.woff2'; font = lambda n: ImageFont.truetype(FONT, n)
FACADE, PLAIN, LIGHT, FENCE, METAL = range(5); COLS = 10
RED, GREEN, BLUE, GOLD, CREAM, BLACK, TEAL, WINE = (168, 34, 34), (20, 98, 70), (28, 58, 122), (222, 168, 44), (236, 228, 208), (30, 30, 33), (24, 110, 122), (104, 24, 44); W, K, Y, R_ = (250, 248, 240), (30, 30, 34), (255, 214, 90), (178, 32, 36)
# Façades, en dixièmes d'image : enseignes (x0, y0, x1, y1), porte de chaque enseigne, puis variantes (fond, encre, titre, ligne, genre du lieu ou None).
F = {
 '01': ([(0, 6.3, 5.2, 7.55), (5.2, 6.2, 10, 7.55)], [.45, .58], [[(GOLD, K, 'NONNA LUCIA', 'SINCE FOREVER', None), (GREEN, W, 'NONNA LUCIA', 'PIZZA BY THE SLICE', 'Restaurant')]]),
 '02': ([(.65, .35, 9.05, 3.9), (2.35, 7.4, 5.6, 9.15)], [.13, None], [[(TEAL, W, 'VERONA SOCIAL CLUB', 'COFFEE  -  CARDS  -  MUSIC', 'Cafe'), (CREAM, R_, 'OPEN', 'COME ON IN', None)]]),
 '04': ([(0, 6.15, 5.12, 7.15), (5.15, 6.15, 10, 7.42)], [.46, .585], [[(GREEN, Y, 'GOLDEN TURNIP', 'FRUIT & GREENS', None), (WINE, W, 'SOLE MIO SHOES', 'REPAIRS WHILE YOU WAIT', 'Clothes')], [(GOLD, K, 'TWO LEMONS', 'CATERING', None), (BLUE, W, 'BIANCHI BARBERS', 'CUTS & SHAVES', 'Barber')], [(BLUE, W, 'LUMIA LAMPS', 'BULBS & SHADES', None), (GREEN, W, 'CAFFE TORINO', 'ESPRESSO  -  PASTRIES', 'Cafe')], [(RED, W, 'PRIMO PRINTS', 'CARDS & FLYERS', None), (BLACK, Y, 'EAST SIDE GYM', 'BOXING  -  WEIGHTS', 'Gym')]]),
 '05': ([(0, 7.05, 3.42, 7.68), (4.55, 7.12, 10, 7.95)], [.3, .93], [[(GOLD, K, 'ALMOST ANYTHING', 'HOUSEWARES', 'Shop'), (GOLD, BLUE, 'ALMOST ANYTHING', 'PAINT  -  TOOLS  -  TOYS', None)]]),
 '06': ([(0, 6.3, 5.02, 7.42), (5.05, 6.3, 10, 7.5)], [.46, .58], [[(GREEN, W, 'GREENLEAF', 'PHARMACY', 'Shop'), (BLUE, W, 'BUBBLE & SPIN', 'LAUNDROMAT', None)]]),
 '07': ([(0, 6.62, 5, 7.86), (5.05, 6.5, 7.17, 7.86), (7.18, 6.5, 10, 7.86)], [.29, None, None], [[(CREAM, R_, 'CORNER CURE', 'PHARMACY', 'Shop'), (GOLD, K, 'BRAIDS', 'BY ROSA', None), (BLUE, Y, 'BIG SLICE', 'PASTA TO GO', None)], [(WINE, W, 'VERONA MARKET', 'OPEN EARLY  -  OPEN LATE', 'Market'), (TEAL, W, 'NAILS', 'BY INES', None), (GREEN, W, 'TEA & CO', 'LOOSE LEAF', None)]]),
 '08': ([(0, 7.48, 5.82, 8.32)], [.62], [[(RED, Y, 'LUCKY DUMPLING', 'NOODLES & RICE TO GO', 'Restaurant')], [(BLUE, W, 'BRICK ROW RECORDS', 'BUY  -  SELL  -  TRADE', 'Shop')]]),
 '09': ([(0, 6.72, 5.56, 7.82), (5.6, 6.78, 10, 7.86)], [.19, .6], [[(RED, W, 'JADE GARDEN', 'KITCHEN  -  TAKE OUT', 'Restaurant'), (BLUE, W, 'OLIVE HAIR', 'STUDIO', None)], [(GREEN, W, 'LA PERGOLA', 'TRATTORIA', 'Restaurant'), (CREAM, K, 'PAPER MOON', 'STATIONERY', None)], [(BLACK, Y, 'HALF PAST NINE', 'BREAKFAST ALL DAY', 'Cafe'), (WINE, W, 'VELVET ROOM', 'UPHOLSTERY', None)]]),
 '10': ([(0, 6.68, 4.42, 7.78), (4.45, 6.62, 10, 7.78)], [.07, .585], [[(BLUE, W, 'HEARTH REALTY', 'HOMES  -  LEASES', None), (GREEN, W, 'GOOD NEIGHBOURS', 'COMMUNITY KITCHEN', 'Cafe')], [(WINE, W, 'VERONA SAVINGS', 'EST. 1921', 'Bank'), (BLACK, W, 'FRAME & CANVAS', 'PICTURE FRAMING', None)]]),
 '12': ([(0, 6.12, 5.1, 7.28), (5.12, 6.12, 10, 7.52)], [.46, .585], [[(CREAM, R_, 'NIGHT OWL', 'MILK  -  BREAD  -  ICE', None), (GREEN, W, 'DA ENZO', 'HOME COOKING', 'Restaurant')], [(TEAL, W, 'BLUE PELICAN', 'BOAT SUPPLIES', None), (RED, W, 'THREADBARE', 'VINTAGE CLOTHES', 'Clothes')], [(GOLD, K, 'SUNNY SIDE', 'EGGS & DAIRY', None), (BLUE, W, 'VERONA BOOKS', 'NEW & USED', 'Shop')]]),
 '13': ([(0, 5.9, 4.22, 7.12), (7.22, 5.22, 9.62, 6.52)], [.09, None], [[(CREAM, GREEN, 'DOLLAR DOCK', 'EVERYTHING CHEAP', 'Shop'), (GOLD, R_, 'WASH', 'COINS ONLY', None)]]),
 '14': ([(.1, 6.42, 4.95, 7.5), (5.58, 6.58, 9.48, 7.28)], [.44, .58], [[(BLACK, W, 'INK & ANCHOR', 'TATTOO', None), (CREAM, K, 'SOLANGE HAIR', 'CUT & COLOUR', 'Barber')], [(BLACK, Y, 'IRON LILY', 'TATTOO', None), (CREAM, R_, 'DANTE & SONS', 'TAILORS', 'Clothes')], [(BLACK, W, 'BLACK CAT', 'TATTOO', None), (CREAM, GREEN, 'CAFFE NERO DOGE', 'ESPRESSO BAR', 'Cafe')]]),
 '15': ([(.03, 6.72, 3.12, 7.98), (3.14, 6.85, 5.12, 8.18), (5.18, 6.72, 10, 8.12)], [.18, None, .71], [[(GOLD, K, 'QUICK CASH', 'PAWN & LOANS', None), (RED, W, 'KEYS', 'CUT HERE', None), (BLUE, W, 'TIDELINE FISH', 'CAUGHT THIS MORNING', 'Market')], [(GREEN, W, 'TAX HELP', 'NO TEARS', None), (GOLD, K, 'BRAIDS', 'WALK IN', None), (RED, W, 'ROSSO BUTCHER', 'CUT TO ORDER', 'Market')]]),
 '16': ([(0, 7.48, 3.92, 8.32), (6.38, 7.48, 10, 8.22)], [.345, .8], [[(BLUE, W, 'STARLIGHT HAIR', 'SALON', 'Barber'), (WINE, W, 'MIRABELLA', 'BEAUTY', None)], [(GREEN, W, 'HIGH STREET ARMS', 'SPORTING GOODS', 'Armory'), (BLUE, W, 'OCTAVE', 'PIANO LESSONS', None)]]),
 '17': ([(.7, 6.85, 5.92, 7.86), (5.92, 6.9, 10, 8.02), (4.28, 3.98, 4.98, 6.62)], [.345, .73, None], [[(GREEN, W, 'STEFANO', 'OVEN & GRILL', 'Restaurant'), (CREAM, BLUE, 'PENNY PANTRY', 'GROCERIES', None), (CREAM, GREEN, 'TRATTORIA', None, None)]]),
 '18': ([(0, 6.5, 4.98, 8.0), (5.24, 6.22, 10, 7.32), (9.03, 3.92, 9.58, 6.12)], [.09, .645, None], [[(BLUE, W, 'SALT & SCALE', 'FRESH FISH DAILY', None), (CREAM, R_, 'CORK & BARREL', 'WINE MERCHANT', 'Shop'), (GOLD, R_, 'WINES', None, None)], [(TEAL, W, 'LITTLE VERONA', 'FLOWERS', None), (CREAM, BLUE, 'NORTH PIER', 'WORKWEAR', 'Clothes'), (BLUE, W, 'DENIM', None, None)], [(WINE, W, 'MAMMA RITA', 'FRESH PASTA', None), (CREAM, GREEN, 'BASIL STREET', 'CORNER CAFE', 'Cafe'), (GREEN, W, 'COFFEE', None, None)], [(GREEN, W, 'PET PARADE', 'FOOD & TOYS', None), (GOLD, K, 'GOLDEN HOUR', 'GROCERIES', 'Market'), (RED, W, 'OPEN', None, None)]]),
 '19': ([(0, 6.68, 5.12, 7.62), (5.3, 6.32, 10, 7.42)], [.45, .75], [[(WINE, W, 'RED LANTERN', 'NOODLE HOUSE', None), (CREAM, BLUE, 'WELL & WELL', 'PHARMACY', 'Shop')], [(BLACK, Y, 'ALIBI', 'BILLIARDS', None), (CREAM, R_, 'PRONTO', 'SANDWICHES', 'Cafe')], [(GREEN, W, 'GRANDE FORNO', 'BAKERY', None), (BLUE, W, 'CITY SCRUBS', 'UNIFORMS', 'Clothes')]]),
 '20': ([(2.22, 5.88, 9.62, 6.72)], [.575], [[(CREAM, R_, 'VILLA ROSSA', 'WINES & CHEESE', 'Shop')]]),
 '21': ([(0, 6.72, 4.92, 7.72), (4.94, 6.74, 10, 8.02)], [.42, .56], [[(BLUE, W, 'BRIGHT SMILES', 'DENTIST', None), (GREEN, W, 'PICCOLO DELI', 'HOT & COLD SANDWICHES', 'Cafe')]]),
}
P1 = [(a, b, c, d) for a, c in ((1, 2), (3.2, 4.3), (5.75, 6.8), (8.1, 9.2)) for b, d in ((1.5, 3.4), (4.65, 6.1))]; grid = lambda xs, ys: [(a, b, c, d) for a, c in xs for b, d in ys]
GLASS = {'02': [(2, 5.8, 9.4, 9)], '03': grid([(.8, 1.7), (2.9, 3.8), (5, 5.9), (6.8, 7.4), (8, 8.9)], [(2.2, 3.6), (4.8, 6.3), (7.6, 9.1)]), '05': grid([(1, 2), (3.2, 4.2), (5.7, 6.8), (8.1, 9.1)], [(2, 3.9), (5.2, 6.9)]), '07': grid([(.95, 1.9), (3.25, 4.2), (5.75, 6.7), (8.1, 9.1)], [(2.4, 3.9), (5, 6.4)]), '08': grid([(.65, 1.25), (2.1, 2.7), (3.45, 4.1), (4.85, 5.3), (6, 6.6), (7.3, 7.9), (8.7, 9.3)], [(1.2, 2.1), (2.95, 3.9), (4.6, 5.65), (6.4, 7.3)]), '09': grid([(1, 2), (3.25, 4.3), (5.7, 6.7), (8.1, 9.1)], [(2.45, 4.1), (5.25, 6.6)]), '11': grid([(1.1, 3.5), (4.65, 6), (7.6, 9)], [(1.75, 3.05), (4.4, 5.7)]) + [(1.1, 8, 3.5, 9.3)], '13': grid([(.7, 1.6), (3.05, 3.9), (4.95, 5.8), (8.05, 8.9)], [(2.1, 4.9)]), '16': grid([(.7, 1.6), (2.8, 3.5), (4.4, 5), (5.2, 5.9), (6.8, 7.4), (8.6, 9.4)], [(1, 1.8), (2.5, 3.5), (4.4, 5.4), (6.2, 7.3)]), '17': grid([(.8, 1.5), (2.6, 3.3), (3.9, 4.6)], [(1.6, 2.7), (3.4, 4.7), (5.4, 6.7)]) + grid([(5.7, 6.7), (8.1, 9.2)], [(1.7, 3.7), (5, 6.7)]), '18': grid([(1, 2), (3.3, 4.3), (5.7, 6.7), (8.1, 9)], [(1.6, 3.4)]) + grid([(1.9, 2.6), (3.5, 4.2)], [(4.6, 6.2)]) + [(6.4, 4.85, 8.9, 6.1)], '19': grid([(1, 2), (3.3, 4.3), (5.7, 6.8), (8.1, 9.1)], [(1.7, 3.5), (4.7, 6)]), '20': grid([(.9, 4), (5.8, 9)], [(2.4, 5.6)]), '21': grid([(.8, 1.7), (2.6, 3.5), (4.3, 5.2), (7, 7.9), (8.7, 9.6)], [(.7, 1.7)]) + grid([(.45, 1.5), (2.8, 3.9), (5.5, 6.5), (8, 9.1)], [(2.1, 3.9), (5.1, 6.6)])}
SHOP = {'02': 5.6, '05': 7.7, '08': 8.3, '13': 7.1, '20': 6.8, '16': 8.3}   # haut des vitrines
def fit(t, w, h):
    n = max(6, int(h * 1.25))
    while n > 6 and (font(n).getbbox(t)[2] > w or font(n).getbbox('H')[3] - font(n).getbbox('H')[1] > h): n -= 1
    return n
def sign(im, box, bg, ink, title, line):
    """Repeint une enseigne en gardant l'ombre et les plis de la photo."""
    s = im.width / 10; x0, y0, x1, y1 = [int(round(v * s * (im.height / im.width if i % 2 else 1))) for i, v in enumerate(box)]; w, h = x1 - x0, y1 - y0; old = np.asarray(im.crop((x0, y0, x1, y1)).convert('L').filter(ImageFilter.GaussianBlur(w / 40 + 5))).astype(float); shade = np.clip(old / max(1, old.mean()), .78, 1.18)[..., None]; big = Image.new('RGB', (w * 3, h * 3), bg); d = ImageDraw.Draw(big); tall = h > w * 1.6
    if tall:
        n = fit('W', w * 2.1, h * 2.7 / len(title)); [d.text((w * 1.5, h * 3 * (i + .5) / len(title)), c, fill=ink, font=font(n), anchor='mm') for i, c in enumerate(title)]
    else:
        d.text((w * 1.5, h * (1.2 if line else 1.5)), title, fill=ink, font=font(fit(title, w * 2.7, h * 1.25)), anchor='mm')
        if line: d.text((w * 1.5, h * 2.4), line, fill=ink, font=font(fit(line, w * 2.3, h * .55)), anchor='mm')
    d.rectangle((2, 2, w * 3 - 3, h * 3 - 3), outline=tuple(int(v * .72) for v in bg), width=5); a = np.asarray(big.resize((w, h), Image.LANCZOS)).astype(float) * shade * .93; im.paste(Image.fromarray(a.clip(0, 255).astype(np.uint8)), (x0, y0))
def facade(im, key, v):
    im = im.copy(); u = im.width / 10; hgt = im.height / 10; r = lambda b: tuple(int(q * (u if i % 2 == 0 else hgt)) for i, q in enumerate(b))
    if key in F: [sign(im, b, *t[:4]) for b, t in zip(F[key][0], F[key][2][v])]
    if key == '05':  # fresque
        b = r((5.02, 8.08, 7.68, 9.8)); m = Image.new('RGB', (b[2] - b[0], b[3] - b[1]), (120, 178, 200)); d = ImageDraw.Draw(m); w, h = m.size; d.ellipse((w * .6, h * .1, w * .85, h * .42), fill=(250, 206, 96)); [d.polygon([(w * i / 5 - 10, h), (w * i / 5 + w * .14, h * (.5 + i % 2 * .12)), (w * i / 5 + w * .34, h)], fill=c) for i, c in enumerate([(168, 92, 70), (196, 128, 82), (150, 76, 62), (206, 146, 96), (172, 98, 74)])]; [d.arc((w * a, h * c, w * a + w * .14, h * c + h * .12), 200, 340, fill=(250, 250, 250), width=2) for a, c in ((.1, .2), (.3, .12), (.42, .3))]; im.paste(m, b[:2])
    if key == '14': b = r((.08, 2.05, .42, 3.45)); im.paste(im.crop(r((.08, 4.4, .42, 5.8))).resize((b[2] - b[0], b[3] - b[1])), b[:2])
    if key == '20': b = r((3.78, 7.95, 5.05, 9.2)); d = ImageDraw.Draw(im); d.rectangle(b, fill=(150, 34, 40)); d.text(((b[0] + b[2]) / 2, (b[1] + b[3]) / 2), 'RED', fill=W, font=font(20), anchor='mm')
    if key == '18': b = r((7.2, 8.35, 9.15, 9.5)); d = ImageDraw.Draw(im); d.rectangle(b, fill=(32, 66, 110)); d.text(((b[0] + b[2]) / 2, (b[1] + b[3]) / 2), 'WELCOME', fill=W, font=font(17), anchor='mm')
    if key == '15': b = r((.05, 7.9, 5.1, 8.2)); im.paste(im.crop(b).filter(ImageFilter.GaussianBlur(3)), b[:2]); b = r((7.6, 9.05, 8.25, 9.55)); im.paste(im.crop(b).filter(ImageFilter.GaussianBlur(4)), b[:2])
    return im
def lit(key, k):
    """R : fenêtre d'étage, son heure d'allumage ; V : vitrine ou enseigne éclairée."""
    a = Image.new('RGB', (128, 128)); d = ImageDraw.Draw(a); r = random.Random(k); q = lambda b: tuple(int(v * 12.8) for v in b)
    for b in GLASS.get(key, P1): d.rectangle(q(b), fill=(r.randint(1, 6) * 36 + 18, 0, 0))
    if key not in ('03', '11'): d.rectangle(q((.2, SHOP.get(key, 7.55), 9.8, 9.7)), fill=(0, 110, 0))
    if key in F: [d.rectangle(q(b), fill=(0, 255, 0)) for b in F[key][0]]
    return a
def fake(name, im, uses):
    """Emballages, réclames et imprimés de la pizzeria : redessinés ou rendus illisibles."""
    im = im.transpose(Image.FLIP_TOP_BOTTOM); w, h = im.size; d = ImageDraw.Draw(im); T = lambda x, y, t, n, c, a='mm': d.text((x, y), t, fill=c, font=font(n), anchor=a)
    if name == 'Decorative_Sign':
        A = [('GULL', 'COLA', RED, W), ('HOT', 'PIZZA', GOLD, K), ('VERONA', 'ICE CREAM', CREAM, R_), ('CAPE', 'MOTORS', BLUE, W), ('EAT', 'WELL', TEAL, W), ('MARLOW', 'BAY', GREEN, W), ('COLD', 'DRINKS', WINE, W), ('OPEN', 'LATE', BLACK, Y)]
        d.rectangle((0, 0, w, h), fill=(40, 38, 36))  # rien des réclames d'origine ne reste, même hors des cadres
        for i, b in enumerate(uses):
            x0, y0, x1, y1 = b[0] * w, (1 - b[3]) * h, b[2] * w, (1 - b[1]) * h; bw, bh = x1 - x0, y1 - y0
            if bw < 4 or bh < 4: continue
            if bw / bh > 1.7: d.rectangle((x0, y0, x1, y1), fill=(232, 226, 200)); d.rectangle((x0 + 2, y0 + 2, x1 - 3, y1 - 3), outline=(60, 80, 130), width=1); T((x0 + x1) / 2, (y0 + y1) / 2, f'MB {137 + i * 53 % 800}', int(bh * .62), (50, 66, 120)); continue
            a, c, bg, ink = A[i % 8]; d.rectangle((x0, y0, x1, y1), fill=bg); d.rectangle((x0 + 2, y0 + 2, x1 - 3, y1 - 3), outline=ink, width=1); T((x0 + x1) / 2, y0 + bh * .36, a, fit(a, bw * .84, bh * .26), ink); T((x0 + x1) / 2, y0 + bh * .66, c, fit(c, bw * .84, bh * .24), ink)
    elif name == 'Menu':
        im = im.resize((512, 256)); d = ImageDraw.Draw(im); d.rectangle((0, 0, 512, 256), fill=(30, 31, 33)); w = 512
        for c, (t, rows) in enumerate([('PIZZA', [('MARGHERITA', 9), ('VERONA', 11), ('FOUR CHEESE', 12), ('HARBOR TUNA', 13), ('RED PEPPER', 11)]), ('PASTA', [('LASAGNE', 10), ('PESTO', 9), ('RAGU', 11), ('CLAMS', 13)]), ('SWEET', [('TIRAMISU', 6), ('GELATO', 4), ('ESPRESSO', 2), ('LEMON SODA', 3)])]):
            x = 16 + c * 168; T(x, 30, t, 32, (250, 214, 120), 'lm'); [(T(x, 72 + i * 34, n, 20, (236, 234, 226), 'lm'), T(x + 146, 72 + i * 34, str(p), 20, (236, 234, 226), 'rm')) for i, (n, p) in enumerate(rows)]
    elif name in ('Can_Soda', 'Sauce_capsules', 'Money', 'Flour', 'ketchup_mustard', 'Mayonnaise_sauce', 'Soft_drinks', 'Soft_drinks_01', 'Sauces', 'Sauces_bottle_01'): im = im.filter(ImageFilter.MedianFilter(9)).filter(ImageFilter.GaussianBlur(w / 60))
    elif name in ('Dough_mixer', 'dough_press', 'Pizza_oven', 'Stove', 'Refrigerator', 'Refrigerator_01', 'Sauce_bottle', 'olive_oil', 'Soap'): im = im.filter(ImageFilter.MedianFilter(5))
    return im.transpose(Image.FLIP_TOP_BOTTOM)
def corner(im, wide):
    im = im.convert('RGB').transpose(Image.FLIP_TOP_BOTTOM).resize((L, L), Image.LANCZOS)
    if wide:
        for i in range(2): s = Image.new('RGB', (640, 120), (0, 0, 0)); d = ImageDraw.Draw(s); d.text((320, 60), 'CORNER 24', fill=(255, 255, 255), font=font(104), anchor='mm'); s = s.resize((205, 96)); im.paste((168, 28, 32), (26 + i * 256, 42), s.convert('L'))
        b = (int(6.55 * 51.2), int(3.85 * 51.2), int(7.05 * 51.2), int(4.95 * 51.2)); im.paste((220, 216, 206), b)
    else:
        sign(im, (5.98, .7, 10, 3.05), CREAM, R_, 'CORNER 24', 'GROCERIES'); d = ImageDraw.Draw(im)
        for i, (a, c, t) in enumerate([(6.5, 7.25, 'MILK'), (7.45, 8.3, 'EGGS')]): [(d.rectangle((a * 51.2, y * 51.2, c * 51.2, y * 51.2 + 74), fill=(226, 222, 210)), d.text(((a + c) * 25.6, y * 51.2 + 24), n, fill=R_, font=font(17), anchor='mm'), d.text(((a + c) * 25.6, y * 51.2 + 52), f'${2 + i + j}', fill=K, font=font(24), anchor='mm')) for j, (y, n) in enumerate(((3.2, t), (4.8, 'SODA'), (6.4, 'RICE')))]
    return im.transpose(Image.FLIP_TOP_BOTTOM)

def main():
    g = Glb(SRC); tex = {}
    for m in g.j['materials']:
        t = m.get('pbrMetallicRoughness', {}).get('baseColorTexture'); v = None
        if t: v = g.j['bufferViews'][g.j['images'][g.j['textures'][t['index']]['source']]['bufferView']]; o = v.get('byteOffset', 0); v = Image.open(io.BytesIO(g.bin[o:o + v['byteLength']]))
        tex[m['name']] = v
    INNER = {'TilesPlain', 'wood_planks', 'Tiles_0', 'Office_Ceiling'}; SKIP = ('streetlight', 'traffic_light', 'Tree', 'Trash_', 'Lines'); prims = []; ads = []
    for i, x in enumerate(g.j['nodes']):
        if 'mesh' not in x or x.get('name', '').startswith(SKIP) and not x['name'].startswith('Lines'): continue
        for q in g.j['meshes'][x['mesh']]['primitives']:
            at = q['attributes']; M = g.at(i); P = g.read(at['POSITION']).astype(float) @ M[:3, :3].T + M[:3, 3]; N = g.read(at['NORMAL']).astype(float) @ np.linalg.inv(M[:3, :3]); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9); U = g.read(at['TEXCOORD_0']).astype(float); T = g.read(q['indices']).reshape(-1, 3).astype(int)
            if np.linalg.det(M[:3, :3]) < 0: T = T[:, ::-1]
            mat = g.j['materials'][q['material']]['name']; nom = x['name']; nom = nom[:-len(mat) - 3] if nom.endswith('_' + mat + '_0') else nom; prims.append([nom, mat, P, N, U, T])
            if mat == 'Decorative_Sign': ads.append((*U.min(0), *U.max(0)))
    # ---- Couches ----
    layers, lits, at, pack = [], [], {}, []
    def add(im, l=None): layers.append(im.convert('RGB').resize((L, L), Image.LANCZOS)); lits.append((l or Image.new('RGB', (128, 128))).transpose(Image.FLIP_TOP_BOTTOM)); return len(layers) - 1
    used = sorted({p[1] for p in prims}); black = Image.new('RGB', (8, 8), (90, 90, 92)); smap = {}
    for m in used:
        if m.startswith('building_') and not m.startswith('building_22'):
            key = m[9:]; up = tex[m].convert('RGB').transpose(Image.FLIP_TOP_BOTTOM); at[m] = [(add(facade(up, key, v).transpose(Image.FLIP_TOP_BOTTOM), lit(key, len(layers))), 0, 0, 1, FACADE) for v in range(len(F[key][2]) if key in F else 1)]
        elif m.startswith('building_22'): at[m] = [(add(corner(tex[m], m == 'building_22')), 0, 0, 1, PLAIN)]
        elif m in ('Fence', 'Wire'): a = np.asarray(tex[m].convert('RGBA'))[..., 3]; at[m] = [(add(Image.fromarray(np.where(a > 100, 40, 255).astype(np.uint8))), 0, 0, 1, FENCE)]
        elif m == 'Glass': at[m] = None
        elif tex[m] is None: at[m] = [(add(black), 0, 0, 1, PLAIN)]
        else:
            im = fake(m, tex[m].convert('RGB'), ads); lo = min(p[4].min() for p in prims if p[1] == m); hi = max(p[4].max() for p in prims if p[1] == m); kind = LIGHT if m == 'Light' else METAL if m.startswith(('Metal', 'metal', 'Refrig', 'Stove', 'Prep')) else PLAIN
            if lo > -.02 and hi < 1.02 and max(tex[m].size) <= 256: pack.append((m, im, kind))
            else: at[m] = [(add(im), 0, 0, 1, kind)]
    for i in range(0, len(pack), 4):  # petites images : quatre par couche
        s = Image.new('RGB', (512, 512)); [s.paste(im.resize((256, 256), Image.LANCZOS), (j % 2 * 256, j // 2 * 256)) for j, (_, im, _) in enumerate(pack[i:i + 4])]; k = add(s)
        for j, (m, _, kind) in enumerate(pack[i:i + 4]): at[m] = [(k, j % 2 * .5, j // 2 * .5, .5, kind)]
    print('couches', len(layers)); assert len(layers) < 128
    # ---- Géométrie : chaque pâté glisse un peu pour laisser la place aux vraies rues. ----
    groups = {}; hard = []; seats = []; boxes = []; lots = []
    def shift(P):
        c = (P.min(0) + P.max(0)) / 2; d = np.array([0, -20.55, 0.])
        if c[0] < -103: d[0] = -3
        elif c[0] < 95 and -140 < c[2] < -46: d[2] = -1.2
        elif 50 < c[2] < 140: d[2] = 1.2
        return d
    where = {}
    for name, mat, P, *_ in prims: b = name if name.startswith('building') else name; b = where.setdefault(b, [np.full(3, 1e9), np.full(3, -1e9)]); b[0] = np.minimum(b[0], P.min(0)); b[1] = np.maximum(b[1], P.max(0))
    sash = lambda lo, hi: lo[0] > -35.8 and hi[0] < -15.5 and lo[2] > -26.2 and hi[2] < -15.6
    for name, mat, P, N, U, T in prims:
        lo, hi = P.min(0), P.max(0); d = shift(np.stack(where[name])); room = sash(lo, hi) and not (name.startswith('building') and mat not in INNER) and not name.startswith('Door') and mat != 'Metal_05'
        def put(group, sel, dd=d):
            seed = zlib.crc32(name.encode()) % 60 if name.startswith('building') else 0
            if mat == 'Glass': l, a, b, s, kind = 0, 0, 0, 1, PLAIN; group += '-glass'
            else: num = int(name.split('.')[-1]) - 1 if '.' in name and name.split('.')[-1].isdigit() else 0; l, a, b, s, kind = at[mat][num % len(at[mat])]; group += '-net' if kind == FENCE else ''
            t = T[sel]; u = U[t]; e = .003 if s < 1 else 0
            if s < 1: u = np.clip(u, e, 1 - e) * s + (a, b)
            groups.setdefault(group, []).append((P[t] + dd, N[t], u, np.full(len(t), l + 128 * kind + 1024 * seed)))
        c = P[T].mean(1)
        if name.startswith(('Road', 'Lines')):
            park = (c[:, 0] > 8.4) & (c[:, 0] < 81.9) & (c[:, 2] > -36.6) & (c[:, 2] < 41)
            if park.any(): put('ground', park)
            near = ~park & (c[:, 0] > -17) & (c[:, 0] < 60) & (np.abs(c[:, 2] + 18) < 70)
            if near.any(): put('street', near)
            continue
        s = np.full(len(T), True)
        if room: put('inner', s)
        else: put(f'cell{int((lo[0] + hi[0]) / 2 > -3.3)}{int(np.digitize((lo[2] + hi[2]) / 2, (-45, 50)))}', s)
        if not room and mat != 'Glass' and (name.startswith(('building', 'Cube.0', 'Door')) or mat in ('Fence',)) and mat not in INNER and not name.startswith('Cube.0' ) or name[:8] in ('Cube.001', 'Cube.002', 'Cube.003', 'Cube.004', 'Cube.005') or mat == 'Metal_03': q = P[T] + d; q = q[np.linalg.norm(np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]), axis=1) > .5]; hard.append(q)
        if room and mat in INNER: hard_in = P[T] + d; groups.setdefault('walls', []).append(hard_in)
        if room and mat == 'Chair_Table' and hi[1] - lo[1] > 1.05: seats.append((name, lo + d, hi + d))
        if room and mat not in INNER and hi[1] - lo[1] > .35 and lo[1] < 21.3 and (hi[0] - lo[0]) * (hi[2] - lo[2]) > .15: boxes.append((lo + d, hi + d))
    for name in ('Cube.028', 'Cube.032'): lo, hi = where[name]; d = shift(np.stack(where[name])); boxes.append((lo + d, hi + d))
    # ---- Commerces ----
    ten = {'Cube.001': '10', 'Cube.002': '10', 'Cube.003': '10', 'Cube.004': '10'}
    for name in sorted(where):
        key = ten.get(name) or (name[9:11] if name.startswith('building_') else '')
        if key not in F or name == 'building_01.002': continue
        mat = 'building_' + key; _, _, P, N, U, T = next(p for p in prims if p[0] == name and p[1] == mat); d = shift(np.stack(where[name])); P = P + d; e = P[T]; n = np.cross(e[:, 1] - e[:, 0], e[:, 2] - e[:, 0]); n *= np.where((n * N[T].mean(1)).sum(1) < 0, -1, 1)[:, None]; a = n.sum(0); ax = 0 if abs(a[0]) > abs(a[2]) else 2; ot = 2 - ax
        body = np.concatenate([p[2] + d for p in prims if p[0] == name]); base = body[body[:, 1] < 2.5]; lo, hi = base.min(0), base.max(0); mid = (body[:, ax].min() + body[:, ax].max()) / 2; face = np.sign(a[ax]); flat = n[:, ax] * face > .8 * np.linalg.norm(n, axis=1); w = np.linalg.norm(n[flat], axis=1); low = e[flat].mean(1)[:, 1] < 3.2; pick = low if low.any() else np.full(len(low), True); k = np.polyfit(np.concatenate([(U[T[flat]][pick]).reshape(-1, 2)[:, 0]]), e[flat][pick].reshape(-1, 3)[:, ot], 1, w=np.repeat(np.sqrt(w[pick]), 3)); num = int(name.split('.')[-1]) - 1; var = F[key][2][num % len(F[key][2])]; s = next(i for i, t in enumerate(var) if t[4]); door = np.polyval(k, F[key][1][s]); t = var[s]; c = (lo + hi) / 2; title = ' '.join(w.capitalize() if w not in ('&',) else w for w in t[2].split())
        if abs(door - c[ot]) > (hi - lo)[ot] / 2: print('porte dehors', name, round(door, 2), lo.round(1), hi.round(1), np.sort(U[T[flat]][pick].reshape(-1, 2)[:, 0])[[0, -1]], k)
        lots.append((c[0], -c[2], (hi - lo)[ot], (hi - lo)[ax], body[:, 1].max(), (1 if face > 0 else 3) if ax == 0 else (2 if face > 0 else 0), door if ot == 0 else -door, t[4], title + (' ' + t[3].capitalize() if t[3] in ('PHARMACY', 'TRATTORIA', 'TAILORS', 'NOODLE HOUSE') else '')))
    lo, hi = where['Cube.005']; d = shift(np.stack(where['Cube.005'])); lots.append(((lo[0] + hi[0]) / 2, -(lo[2] + hi[2]) / 2, hi[2] - lo[2], hi[0] - lo[0], hi[1] - 20.55, 3, -(lo[2] + 2.2), 'Market', 'Corner 24'))
    # ---- Écriture ----
    b = b'MBV1'; word = lambda s: struct.pack('<B', len(s)) + s.encode(); walls = np.concatenate(groups.pop('walls')); b += struct.pack('<i', len(groups)); total = 0
    for name in sorted(groups):
        p, n, u, l = [np.concatenate(v) for v in zip(*groups[name])]; u = u - np.floor(u.min(1, keepdims=True)) * (l < 0)[:, None, None]; row = np.concatenate([p.reshape(-1, 3).round(3), n.reshape(-1, 3).round(2), u.reshape(-1, 2).round(4), np.repeat(l, 3)[:, None]], 1); row, inv = np.unique(row, axis=0, return_inverse=True); ix = inv.ravel().astype(np.uint32); pos = np.ascontiguousarray(row[:, :3], np.float32); att = np.ascontiguousarray(np.concatenate([row[:, 3:6] * .3, row[:, 6:8] * 2, row[:, 8:] * 5], 1), np.float32); aw = np.ones(6, np.float32); lods = [(0., ix)]
        def cut(src, n, err, k): d = np.zeros(len(src), np.uint32); e = np.zeros(1, np.float32); j = mo.simplify_with_attributes(d, src, pos, att, aw * k, target_index_count=int(n), target_error=err, options=mo.SIMPLIFY_ERROR_ABSOLUTE | mo.SIMPLIFY_PRUNE, result_error=e); return d[:j].copy(), float(e[0])
        if name == 'inner': q, e = cut(ix, len(ix) * .42, .006, .02); lods = [(0., q)]
        elif name.startswith('cell') and '-' not in name:
            q, e = cut(ix, len(ix) * .8, .015, .05); lods = [(0., q)]
            for err, k in ((.12, .06), (.6, .03), (2.5, .01)):
                q, e = cut(lods[-1][1], 300, err, k)
                if len(q) < len(lods[-1][1]) * .8: lods.append((max(e, err * .5), q))
        use = np.unique(lods[0][1]); re = np.zeros(len(row), int); re[use] = np.arange(len(use)); V = row[use]; assert len(V) < 65536, (name, len(V)); b += word(name) + struct.pack('<ii', len(V), len(lods)) + V[:, :3].astype('<f4').tobytes() + (V[:, 3:6] * 127).round().astype('i1').tobytes() + V[:, 6:8].astype('<f4').tobytes() + V[:, 8].astype('<u2').tobytes()
        for e, q in lods: r = re[q].astype(np.uint32); o = np.zeros_like(r); mo.optimize_vertex_cache(o, r, len(r), len(V)); b += struct.pack('<fi', e, len(r)) + o.astype('<u2').tobytes()
        total += len(lods[0][1]) // 3; print(name, 'sommets', len(V), 'triangles', [(round(e, 2), len(q) // 3) for e, q in lods], V[:, :3].min(0).round(1), V[:, :3].max(0).round(1))
    h = np.concatenate(hard); v, r = np.unique(h.reshape(-1, 3).round(2), axis=0, return_inverse=True); v = np.ascontiguousarray(v, np.float32); r = r.ravel().astype(np.uint32); q = np.zeros(len(r), np.uint32); e = np.zeros(1, np.float32); k = mo.simplify(q, r, v, target_index_count=300, target_error=.12, options=mo.SIMPLIFY_ERROR_ABSOLUTE | mo.SIMPLIFY_PRUNE, result_error=e); h = v[q[:k]].reshape(-1, 3, 3); b += struct.pack('<i', len(h)) + h.astype('<f4').tobytes() + struct.pack('<i', len(walls)) + walls.astype('<f4').tobytes() + struct.pack('<i', len(boxes)) + np.array([np.concatenate(q) for q in boxes]).astype('<f4').tobytes()
    print('total', total, 'solides', len(h), 'murs', len(walls), 'meubles', len(boxes)); [print('siège', n, a.round(2), c.round(2)) for n, a, c in seats]
    open(OUT + '/verona.bin', 'wb').write(b); rows = (len(layers) + COLS - 1) // COLS
    for f, n, src in (('verona_color', 512, layers), ('verona_low', 256, layers), ('verona_lit', 128, lits)):
        s = Image.new('RGB', (COLS * n, rows * n)); [s.paste(im.resize((n, n), Image.LANCZOS), (i % COLS * n, i // COLS * n)) for i, im in enumerate(src)]; e = 'png' if n == 128 else 'jpg'; s.save(f'{OUT}/{f}.{e}', quality=84); print(f, s.size, os.path.getsize(f'{OUT}/{f}.{e}') // 1000, 'ko')
    print('bin', len(b) // 1000, 'ko', 'commerces', len(lots)); q = ',\n'.join(f'            ({x:.2f}f, {z:.2f}f, {w:.2f}f, {dd:.2f}f, {hh:.2f}f, {f}, {o:.2f}f, LotKind.{k}, "{n}")' for x, z, w, dd, hh, f, o, k, n in lots)
    open(DATA, 'w').write('namespace MarlowBay.Core\n{\n    /// <summary>Commerces de Little Verona, écrits par tools/assets/verona.py : centre (x est, z nord, depuis le milieu du quartier), largeur, profondeur, hauteur, façade (0 nord, 1 est, 2 sud, 3 ouest), abscisse de la porte, genre, nom.</summary>\n    static class VeronaData\n    {\n        public static readonly (float X, float Z, float W, float D, float H, int Face, float Door, LotKind Kind, string Name)[] Shops =\n        {\n' + q + '\n        };\n    }\n}\n')
if __name__ == '__main__': main()
