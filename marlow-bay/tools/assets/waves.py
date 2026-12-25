"""Vagues : relief d'eau qui se répète sans couture. Rouge et vert : pente ; bleu : hauteur. Usage : python waves.py <sortie.png>"""
import sys
import numpy as np
from PIL import Image

N = 512
r = np.random.default_rng(7)
k = np.fft.fftfreq(N) * N
kx, ky = np.meshgrid(k, k)
q = np.hypot(kx, ky)
q[0, 0] = 1
a = np.arctan2(ky, kx)
# Houle surtout dans un sens, clapot dans tous les autres.
s = q ** -1.55 * (0.35 + np.cos(a - 0.6) ** 2) * (q > 2.5) * np.exp(-(q / 95) ** 2)
h = np.real(np.fft.ifft2(s * np.exp(2j * np.pi * r.random((N, N)))))
h /= h.std()
h = h + 0.18 * (h * h - 1)  # crêtes plus fines que les creux
f = np.fft.fft2(h)
gx, gy = (np.real(np.fft.ifft2(1j * c * f)) for c in (kx, ky))
m = max(gx.std(), gy.std()) * 3.2
out = np.stack([gx / m * 0.5 + 0.5, gy / m * 0.5 + 0.5, h / 6 + 0.5], -1)
Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8)).save(sys.argv[1])
