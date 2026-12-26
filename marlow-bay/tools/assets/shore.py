"""Bruit de la mer : ajoute (ou remplace) la boucle « sea » dans assets/sounds.bin, sans toucher aux autres sons.
Usage : python3 -I tools/assets/shore.py <795445.mp3> assets/sounds.bin
Source : « Waves crashing on shore » par jamgypsy, freesound.org/s/795445, domaine public (CC0)."""
import subprocess, struct, sys, numpy as np
SRC, OUT = sys.argv[1:3]; d = open(OUT, 'rb').read(); R, count = struct.unpack('<ii', d[4:12]); o = 12; kept = []
for _ in range(count):
    n = d[o]; name = d[o + 1:o + 1 + n]; c = struct.unpack('<i', d[o + 5 + n:o + 9 + n])[0]; end = o + 9 + n + c * 2
    if name != b'sea': kept.append(d[o:end])
    o = end
x = np.frombuffer(subprocess.run(['ffmpeg', '-v', 'error', '-i', SRC, '-ac', '1', '-ar', str(R), '-f', 's16le', '-'], capture_output=True, check=True).stdout, '<i2') / 32768.
# Ni grondement de vent, ni souffle aigu.
f = np.fft.rfft(x); w = np.fft.rfftfreq(len(x), 1 / R); x = np.fft.irfft(f / (1 + (70 / np.maximum(w, .1)) ** 4) / (1 + (w / 3800) ** 3), len(x))
# Les grosses vagues restent plus fortes que les petites, sans jamais claquer.
def smooth(v, k): n = len(v) + len(k); q = 1 << n.bit_length(); y = np.fft.irfft(np.fft.rfft(v, q) * np.fft.rfft(k, q), q); return np.maximum(y[len(k) // 2:len(k) // 2 + len(v)], 0)
W = int(R * 1.2); k = np.hanning(W); e = np.sqrt(smooth(x ** 2, k / k.sum())); m = np.median(e); x = x * (np.maximum(e, m * .3) / m) ** -.45
# La boucle commence et finit dans un creux entre deux vagues.
h = R // 10; X = 3 * R; low = smooth(x ** 2, np.ones(X) / X)[::h]; best = min(((low[a + 15] + low[a + n + 15]), a, n) for a in range(20, len(low)) for n in range(240, 281, 2) if a + n + 40 < len(low))
_, a, n = best; a *= h; n *= h; t = np.linspace(0, np.pi / 2, X); z = x[a:a + n].copy(); z[:X] = x[a + n:a + n + X] * np.cos(t) + z[:X] * np.sin(t); z -= z.mean(); z *= .15 / np.sqrt((z ** 2).mean()); z = np.tanh(z)
kept.append(struct.pack('<B', 3) + b'sea' + struct.pack('<fi', 0, len(z)) + (z * 32000).astype('<i2').tobytes())
open(OUT, 'wb').write(b'MBS1' + struct.pack('<ii', R, len(kept)) + b''.join(kept))
r = np.sqrt((z[:len(z) // (R // 2) * (R // 2)].reshape(-1, R // 2) ** 2).mean(1)); print(f'boucle {len(z) / R:.1f} s dès {a / R:.1f} s, crête {abs(z).max():.2f}, saut à la couture {abs(z[0] - z[-1]):.3f}\nforce par demi-seconde', *(r / r.max() * 99).astype(int))
