"""Dessine l'icône du jeu (soleil, mer et phare) : python3 tools/icon.py"""
from PIL import Image, ImageDraw
S = 1024
def art(full):
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    for y in range(S):
        t = y / S; d.line([(0, y), (S, y)], fill=(int(20 + 225 * t), int(70 + 90 * t), int(88 + 10 * t), 255))
    d.ellipse([292, 330, 732, 770], fill=(255, 226, 160, 255)); d.rectangle([0, 600, S, S], fill=(22, 92, 104, 255))
    for i in range(6): w = 210 - i * 26; y = 630 + i * 42; d.rounded_rectangle([512 - w, y, 512 + w, y + 14], 7, fill=(255, 214, 140, 255))
    d.polygon([(560, 640), (600, 330), (680, 330), (720, 640)], fill=(244, 240, 226, 255)); d.polygon([(573, 540), (586, 440), (694, 440), (707, 540)], fill=(217, 85, 43, 255)); d.rectangle([604, 270, 676, 330], fill=(255, 200, 90, 255)); d.polygon([(590, 270), (640, 215), (690, 270)], fill=(38, 58, 68, 255)); d.ellipse([500, 610, 800, 700], fill=(38, 58, 68, 255))
    if not full:
        m = Image.new("L", (S, S), 0); ImageDraw.Draw(m).rounded_rectangle([0, 0, S, S], 210, fill=255); im.putalpha(m)
    return im
art(True).convert("RGB").save("icon_ios.png"); art(False).resize((192, 192), Image.LANCZOS).save("icon.png"); f = art(True)
bg = f.resize((432, 432), Image.LANCZOS); bg.save("icon_bg.png"); Image.new("RGBA", (432, 432), (0, 0, 0, 0)).save("icon_fg.png")
