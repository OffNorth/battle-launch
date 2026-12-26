#!/usr/bin/env python3
"""Triche pour Marlow Bay : modifie la partie solo (save.json) et le profil en ligne (online.json), jeu fermé.
Usage : python cheat.py            menu
        python cheat.py tout       tout d'un coup
        python cheat.py annuler    remet la sauvegarde d'avant la triche
Ajouter --save "chemin\\save.json" si les fichiers ne sont pas à l'endroit habituel (online.json est cherché à côté)."""
import json, os, shutil, sys
from pathlib import Path

# (nom, munitions maximum, balles par chargeur) : voir core/Weapons.cs
ARMES = (('pistol', 204, 17), ('smg', 384, 32), ('shotgun', 84, 7), ('rifle', 360, 30))
TENUES = ('courier', 'linen', 'dock', 'track', 'suit', 'surf', 'leather', 'ranger', 'gala', 'swim')

def chemin():
    if '--save' in sys.argv:
        i = sys.argv.index('--save'); p = Path(sys.argv[i + 1]); del sys.argv[i:i + 2]; return p
    maison = Path.home()
    if sys.platform == 'win32': base = Path(os.environ.get('APPDATA', maison / 'AppData/Roaming')) / 'Godot/app_userdata'
    elif sys.platform == 'darwin': base = maison / 'Library/Application Support/Godot/app_userdata'
    else: base = maison / '.local/share/godot/app_userdata'
    return base / 'Marlow Bay' / 'save.json'

def argent(s): s['Money'] = s.get('Money', 0) + 1_000_000; return '+1 000 000 $'
def banque(s): s['Bank'] = s.get('Bank', 0) + 1_000_000; return '+1 000 000 $ à la banque'
def forme(s): s['Health'] = s['Food'] = s['Rest'] = 100; return 'santé, faim et forme au maximum'
def armes(s):
    s['Weapons'] = [{'Id': i, 'Loaded': c, 'Ammo': m} for i, m, c in ARMES]; return 'toutes les armes, munitions pleines'
def tenues(s):
    s['Outfits'] = sorted(set(s.get('Outfits') or []) | set(TENUES)); return 'toutes les tenues'
CHOIX = (argent, banque, forme, armes, tenues)

def copie(p): return p.with_name(p.name + '.avant-triche')

def main():
    solo = chemin(); fichiers = (solo, solo.with_name('online.json')); cmd = sys.argv[1] if len(sys.argv) > 1 else ''
    if cmd == 'annuler':
        rendus = [p for p in fichiers if copie(p).exists()]
        if not rendus: sys.exit('Aucune copie d\'avant la triche.')
        for p in rendus: shutil.copy2(copie(p), p); print('Remis comme avant la triche :', p.name)
        return
    presents = [p for p in fichiers if p.exists()]
    if not presents: sys.exit(f'Sauvegarde introuvable : {solo}\nLancez le jeu une fois, puis fermez-le.')
    if not cmd:
        print('FERMEZ LE JEU avant de continuer.\n\n1. +1 000 000 $ en poche\n2. +1 000 000 $ à la banque\n3. Santé, faim, forme\n4. Toutes les armes\n5. Toutes les tenues\n6. Tout\n0. Quitter')
        cmd = input('\nChoix (plusieurs possibles, ex. 1 4) : ')
    if cmd.strip() == 'tout' or '6' in cmd.split(): faire = CHOIX
    else: faire = [CHOIX[int(n) - 1] for n in cmd.split() if n in ('1', '2', '3', '4', '5')]
    if not faire: print('Rien de changé.'); return
    for p in presents:
        s = json.loads(p.read_text(encoding='utf-8-sig'))
        if not isinstance(s, dict) or 'Money' not in s: sys.exit(f'{p.name} ne ressemble pas à une sauvegarde de Marlow Bay.')
        if not copie(p).exists(): shutil.copy2(p, copie(p))   # la toute première, jamais écrasée
        print('\nPartie en ligne' if p.name == 'online.json' else '\nPartie solo')
        for f in faire: print('ok :', f(s))
        tmp = p.with_suffix('.tmp'); tmp.write_text(json.dumps(s, ensure_ascii=False, separators=(',', ':')), encoding='utf-8'); os.replace(tmp, p)
    if fichiers[1] not in presents: print('\nPas encore de profil en ligne : jouez une fois en ligne, puis relancez ce script.')
    print('\nEnregistré. Une copie d\'origine est gardée à côté (.avant-triche).')

if __name__ == '__main__':
    main()
