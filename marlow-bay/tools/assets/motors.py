"""Vrais sons de véhicules : fabrique assets/sounds.bin à partir d'enregistrements placés dans le domaine public (CC0) sur freesound.org.
Usage : python3 -I tools/assets/motors.py <dossier des mp3, nommés par numéro> assets/sounds.bin
Chaque moteur : un passage est choisi, son régime est suivi puis rendu constant, et la boucle est fermée sans couture sur un nombre entier de cycles.
Le jeu fait ensuite varier la hauteur selon les tours par minute. Sources : SOURCES ci-dessous et le README."""
import subprocess, struct, sys, numpy as np
SRC, OUT = sys.argv[1:3]; R = 32000
# Enregistrements CC0 (licence lue sur la page de chacun) : numéro freesound, titre, auteur, usage.
SOURCES = (
    (273334, 'WRX Exhaust', 'ulose2piranha', 'quatre cylindres'),
    (141267, 'auto3', 'escortmarius', 'quatre cylindres, hauts régimes'),
    (478597, 'BMW M6', 'Kinoton', 'six cylindres'),
    (205503, 'mustang 10', 'VacekH', 'hauts régimes six et huit cylindres'),
    (119449, 'Ford Mustang Engine 1985', 'lmbubec', 'V8 au ralenti'),
    (651534, 'v8 engine rev', 'overmedium', 'V8 en charge'),
    (502690, 'Harley Davidson Sportster', 'demodave', 'motos'),
    (128160, 'Diesel Truck Idling', 'ibirdfilm', 'camions et bus'),
    (637744, 'outboard motor boat', 'kyles', 'bateaux'),
    (444940, 'PLANE_CESSNA152_FLIGHT', 'keng-wai-chane-chick-te', 'avion à hélice'),
    (348991, 'Bell 407', 'bzamecnik', 'hélicoptères'),
    (71740, 'Nissan Maxima burnout', 'audible-edge', 'crissement des pneus'),
    (349922, 'Car Horn Honk', 'DeVern', 'klaxon'),
)
# nom: (numéro freesound, début, fin, fréquence d'allumage attendue au départ, allumages par tour, durée de boucle, coupe-bas)
ENGINES = {
    'four0': (273334, .6, 6.4, 24.1, 2, 2.4, 25), 'four1': (273334, 22.8, 25.0, 30, 1, 1.5, 30), 'four2': (141267, 55.0, 59.0, 56, 1, 1.6, 45),
    'six0': (478597, 2.9, 5.0, 105, 5, 1.4, 35), 'six1': (478597, 17.1, 18.7, 107, 5, 1.1, 35), 'six2': (205503, 7.9, 10.2, 103, 2, 1.3, 50),
    'eight0': (119449, 3, 16, 47.3, 4, 2.6, 25), 'eight1': (651534, 3.0, 4.6, 35.5, 2, 1.1, 30), 'eight2': (205503, 14.4, 18.0, 105, 2, 1.7, 50),
    'twin0': (502690, 10.5, 15.5, 43, 3, 2.4, 25), 'twin1': (502690, 57.2, 62.4, 27.2, 1, 2.2, 30),
    'diesel': (128160, 4, 30, 42.6, 4, 3.0, 25), 'boat': (637744, 60, 70, 49.5, 1, 3.0, 40), 'prop': (444940, 20, 40, 79.3, 2, 3.0, 40),
}
# Boucles sans hauteur à suivre et sons courts : (numéro, début, fin, durée ou 0 si non bouclé, coupe-bas)
OTHERS = {'heli': (348991, 11.5, 19, 3.2, 60), 'tyres': (71740, 3.75, 5.0, .95, 250), 'horn': (349922, .0, 3.2, 0, 150)}

def load(i): return np.frombuffer(subprocess.run(['ffmpeg', '-v', 'error', '-i', f'{SRC}/{i}.mp3', '-ac', '1', '-ar', str(R), '-f', 's16le', '-'], capture_output=True, check=True).stdout, '<i2') / 32768.
def band(x, lo, hi=None): f = np.fft.rfft(x); w = np.fft.rfftfreq(len(x), 1 / R); g = 1 / (1 + (lo / np.maximum(w, .1)) ** 6); g = g if hi is None else g / (1 + (w / hi) ** 6); return np.fft.irfft(f * g, len(x))
N = 8192
def comb(x, at, fs):
    """Force de chaque série harmonique candidate autour de l'instant `at`."""
    s = x[max(0, at - N // 2):at + N // 2]; s = np.pad(s, (0, N - len(s))) * np.hanning(N); m = np.abs(np.fft.rfft(s, N * 4)); m = np.log1p(m / (m.mean() + 1e-9) * 3); k = np.arange(1, 9); b = fs[:, None] * k * N * 4 / R
    i = b.astype(int); u = b - i; v = m[i] * (1 - u) + m[i + 1] * u; h = (fs[:, None] * (k - .5) * N * 4 / R).astype(int); return (v / k ** .35).sum(1) - (m[h] / k ** .35).sum(1)
def follow(x, f0):
    """Fréquence fondamentale au fil du temps."""
    ts = np.arange(0, len(x), 512); mid = len(x) // 2
    if f0 is None: fs = np.geomspace(18, 260, 900); tot = sum(comb(x, int(t), fs) for t in ts[::4]); f0 = fs[tot.argmax()]
    out = np.zeros(len(ts)); f = f0
    for order in (range(len(ts) // 2, len(ts)), range(len(ts) // 2, -1, -1)):
        f = out[len(ts) // 2] or f0
        for j in order: fs = f * np.geomspace(.965, 1.036, 41); c = comb(x, int(ts[j]), fs) - np.abs(np.linspace(-1, 1, 41)) * .25; f = fs[c.argmax()]; out[j] = f
    k = np.hanning(9); k /= k.sum(); out = np.convolve(np.pad(out, 4, 'edge'), k, 'valid'); return ts, out
def steady(x, f0):
    ts, f = follow(x, f0); g = np.interp(np.arange(len(x)), ts, f); mean = float(np.median(f)); ph = np.concatenate([[0], np.cumsum(g / mean)]); n = int(ph[-1]); y = np.interp(np.arange(n), ph[:-1], x); return y, mean, f
def even(y):
    """Même force du début à la fin du passage."""
    w = int(R * .25); e = np.sqrt(np.convolve(y ** 2, np.ones(w) / w, 'same')); return y / np.maximum(e, e.max() * .15)
def loop(y, dur, period):
    """Choisit la meilleure couture : début et longueur pour lesquels la suite ressemble le plus au début."""
    X = int(R * .12) if dur < 1.2 else int(R * .22); best = (-2, 0, 0)
    for s in np.linspace(0, max(0, len(y) - dur * R - X * 1.6), 14).astype(int):
        a = y[s:s + X]; lo = int(dur * R - max(period * 1.2, 300)); seg = y[s + lo:s + lo + int(max(period * 2.4, 600)) + X]
        if len(seg) <= X: continue
        c = np.correlate(seg, a, 'valid'); en = np.sqrt(np.convolve(seg ** 2, np.ones(X), 'valid') * (a @ a)) + 1e-9; q = c / en; i = q.argmax()
        if q[i] > best[0]: best = (q[i], s, lo + i)
    q, s, n = best; z = y[s:s + n].copy(); t = np.linspace(0, 1, X); a = t * np.pi / 2; fo, fi = (1 - t, t) if q > .6 else (np.cos(a), np.sin(a)); z[:X] = y[s + n:s + n + X] * fo + z[:X] * fi; return z, q
def level(y, rms=.2): y = y - y.mean(); y = y * rms / np.sqrt((y ** 2).mean()); return np.tanh(y * 1.05) if np.abs(y).max() > .95 else y

out = []
for name, (i, a, b, f0, fires, dur, low) in ENGINES.items():
    x = band(load(i), low)[int(a * R):int(b * R)]; y, f, tr = steady(x, f0); z, q = loop(even(y), dur, R / f); z = level(z); rpm = f * 60 / fires; out.append((name, rpm, z)); print(f'{name:7} fondamentale {f:6.1f} Hz (de {tr.min():.0f} à {tr.max():.0f}), {len(z) / R:.2f} s, couture {q:.2f}, crête {np.abs(z).max():.2f}, {rpm:.0f} tr/min')
for name, (i, a, b, dur, low) in OTHERS.items():
    x = band(load(i), low)[int(a * R):int(b * R)]
    if dur: z, q = loop(even(x), dur, R * .03); z = level(z)
    else: e = np.abs(x) > np.abs(x).max() * .05; s = max(0, e.argmax() - 200); z = level(x[s:s + int(.75 * R)]); z[-1500:] *= np.linspace(1, 0, 1500); q = 0
    out.append((name, 0, z)); print(f'{name:7} {len(z) / R:.2f} s, couture {q:.2f}, crête {np.abs(z).max():.2f}')
with open(OUT, 'wb') as f:
    f.write(b'MBS1' + struct.pack('<ii', R, len(out)))
    for n, rpm, z in out: f.write(struct.pack('<B', len(n)) + n.encode() + struct.pack('<fi', rpm, len(z)) + (np.clip(z, -1, 1) * 32000).astype('<i2').tobytes())
