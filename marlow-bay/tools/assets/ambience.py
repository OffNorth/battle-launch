"""Ambiances et bruits de la ville : fabrique assets/ambience/*.ogg à partir d'enregistrements placés dans le domaine public (CC0) sur freesound.org.
Usage : python3 -I tools/assets/ambience.py <dossier des mp3, nommés par numéro> assets/ambience
Ambiances : le passage le plus régulier est choisi et la boucle est fermée par un fondu. Bruits courts : découpés aux attaques."""
import os, subprocess, sys, numpy as np
SRC, OUT = sys.argv[1:3]; R = 32000
# nom: (numéro freesound, durée de la boucle, coupe-bas en Hz, niveau efficace)
BEDS = {
    'park': (563547, 45, 180, .07), 'dawn': (330285, 40, 250, .06), 'night': (436528, 30, 300, .06),
    'city': (868876, 45, 60, .09), 'street': (795464, 45, 90, .11), 'crowd': (129344, 30, 120, .09),
    'waves': (578524, 45, 60, .11), 'gulls': (328808, 40, 300, .06), 'wind': (454092, 45, 60, .10), 'rain': (595717, 18, 120, .09),
}
# nom: (numéro, début, fin, coupe-bas, crête) ; début et fin en secondes, fin = 0 : jusqu'au bout.
SHOTS = {
    'thunder0': (436794, 0, 0, 30, .95), 'thunder1': (476736, 0, 11, 30, .8), 'dog': (792440, 0, 1.6, 200, .7),
    'crash': (592388, 0, 0, 50, .95), 'bump': (332058, 0, 0, 50, .9), 'ignition': (498217, 0, 0, 40, .8),
    'dooropen': (556691, .42, 1.15, 80, .7), 'doorshut': (556691, 3.65, 4.6, 60, .9),
}
# nom: (numéro, nombre de pas, coupe-bas)
STEPS = {'road': (554380, 4, 90), 'grass': (521587, 4, 90)}

def load(i, ch): return np.frombuffer(subprocess.run(['ffmpeg', '-v', 'error', '-i', f'{SRC}/{i}.mp3', '-ac', str(ch), '-ar', str(R), '-f', 'f32le', '-'], capture_output=True, check=True).stdout, '<f4').reshape(-1, ch).astype(float)
def cut(x, lo):
    f = np.fft.rfft(x, axis=0); w = np.fft.rfftfreq(len(x), 1 / R); return np.fft.irfft(f * (1 / (1 + (lo / np.maximum(w, .1)) ** 6))[:, None], len(x), axis=0)
def rms(x, step): n = len(x) // step; return np.sqrt((x[:n * step].mean(1).reshape(n, step) ** 2).mean(1))
def save(name, x, q):
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(R), '-ac', str(x.shape[1]), '-i', '-', '-c:a', 'libvorbis', '-q:a', str(q), f'{OUT}/{name}.ogg'], input=np.clip(x, -1, 1).astype('<f4').tobytes(), check=True)

def bed(name, i, dur, lo, level):
    x = cut(load(i, 2), lo); fade = int(2 * R); want = int(dur * R) + fade; want = min(want, len(x)); e = rms(x, R // 2); w = want // (R // 2)
    s = min(range(0, max(1, len(e) - w)), key=lambda k: np.std(e[k:k + w]) / (e[k:k + w].mean() + 1e-9)) * (R // 2)
    z = x[s:s + want].copy(); t = np.linspace(0, np.pi / 2, fade)[:, None]; z[:fade] = z[:fade] * np.sin(t) + z[-fade:] * np.cos(t); z = z[:-fade]
    z -= z.mean(0); z *= level / np.sqrt((z ** 2).mean()); z = np.tanh(z / .9) * .9; save(name, z, 3); return len(z) / R
def shot(name, i, a, b, lo, peak):
    x = cut(load(i, 1), lo); x = x[int(a * R):int(b * R) if b else len(x)]; e = np.abs(x[:, 0]); loud = np.nonzero(e > e.max() * .03)[0]; x = x[max(0, loud[0] - 300):loud[-1] + 1600]
    x = x * peak / np.abs(x).max(); n = min(len(x), int(.12 * R)); x[-n:] *= np.linspace(1, 0, n)[:, None]; save(name, x, 4); return len(x) / R
def steps(name, i, count, lo):
    x = cut(load(i, 1), lo); e = rms(x, 320); high = e.max() * .18; hits = []
    for k in range(1, len(e)):
        if e[k] > high and e[max(0, k - 8):k].max() < high and (not hits or k - hits[-1] > 25): hits.append(k)
    peaks = [e[k:k + 8].max() for k in hits]; mid = np.median(peaks); best = sorted(sorted(range(len(hits)), key=lambda n: abs(peaks[n] - mid))[:count])
    for n, h in enumerate(best):
        z = x[max(0, hits[h] * 320 - 480):hits[h] * 320 + int(.28 * R)].copy(); z *= .7 / np.abs(z).max(); m = int(.08 * R); z[-m:] *= np.linspace(1, 0, m)[:, None]; save(f'{name}{n}', z, 4)
    return len(best)

os.makedirs(OUT, exist_ok=True)
for n, v in BEDS.items(): print(f'{n:9} boucle de {bed(n, *v):.1f} s')
for n, v in SHOTS.items(): print(f'{n:9} {shot(n, *v):.2f} s')
for n, v in STEPS.items(): print(f'{n:9} {steps(n, *v)} pas')
