"""Masques communs à toutes les pièces, répétés sans couture. python -I champs.py [ecaille] [bord]

_Bruit/Ecaille.png : R plaques de peinture qui tombent (valeur également répartie : le seuil est la part de surface écaillée), G la même chose adoucie sur 1 mm
                     (sert à l'épaisseur), B craquelures fines. 0,5 x 0,5 m.
Trims/_Bord/Bord.png : même grille que les trim sheets. R tout près de l'arête (4 mm), G large (18 mm), B arête frottée par endroits.
"""
import os
import sys
import time
sys.path.insert(0, os.path.dirname(os.path.abspath(sys.argv[0])))
from compo import *                                                      # noqa: E402,F403
from compo import _ecrire                                                # noqa: E402
import bandes                                                            # noqa: E402
import trims                                                             # noqa: E402
R = os.path.dirname(ICI)


def plaques(n, cases, graine, dx, dy):
    """Cellules irrégulières sans couture : (hasard propre à chaque cellule, distance au bord de la cellule)."""
    g = np.random.default_rng(graine)
    P, V = g.uniform(0.08, 0.92, (cases, cases, 2)).astype(F), g.random((cases, cases)).astype(F)
    y, x = np.mgrid[0:n, 0:n].astype(F)
    x, y = (x / n * cases + dx) % cases, (y / n * cases + dy) % cases
    cx, cy = np.floor(x).astype(np.int32), np.floor(y).astype(np.int32)
    d1, d2, v = np.full((n, n), 9, F), np.full((n, n), 9, F), np.zeros((n, n), F)
    for j in (-1, 0, 1):
        for i in (-1, 0, 1):
            a, b = (cx + i) % cases, (cy + j) % cases
            d = np.hypot(cx + i + P[b, a, 0] - x, cy + j + P[b, a, 1] - y)
            pres = d < d1
            d2 = np.where(pres, d1, np.minimum(d2, d))
            v = np.where(pres, V[b, a], v)
            d1 = np.where(pres, d, d1)
    return v, d2 - d1


def egaliser(a):
    """Rang de chaque pixel, de 0 à 1 : autant de surface à chaque valeur."""
    h, e = np.histogram(a, 4096)
    c = np.cumsum(h).astype(np.float64)
    return np.interp(a, (e[1:] + e[:-1]) / 2, c / c[-1]).astype(F)


def ecaille():
    n = 2048                                                             # 0,5 m : 0,24 mm par pixel
    B = lambda t, g, o=4, r=0.6: bruit(n, n, t, g, o, r)
    w = lambda t, g, f: (B(t, g) - 0.5) * f
    a, ba = plaques(n, 26, 3, w(150, 1, 1.5) + w(34, 2, 0.55), w(150, 3, 1.5) + w(34, 4, 0.55))       # plaques de 2 cm
    b, bb = plaques(n, 74, 5, w(90, 6, 1.6) + w(16, 7, 0.6), w(90, 8, 1.6) + w(16, 9, 0.6))           # éclats de 7 mm
    v = 0.40 * a + 0.22 * b + 0.62 * B(210, 11, 3) + 0.10 * B(12, 12)
    v = egaliser(v)
    dur, doux = lisser(v, 0.7), lisser(v, 3.6)
    fente = np.maximum(pas(0.10, 0.0, ba), 0.55 * pas(0.12, 0.0, bb)) * pas(0.35, 0.7, B(240, 14, 3))
    d = os.path.join(R, "Matieres", "_Bruit")
    _ecrire(os.path.join(d, "Ecaille.png"), np.stack([dur, doux, np.clip(lisser(fente, 0.8), 0, 1)], -1), 8)
    print("ECAILLE", dur.shape)


def bord():
    """Où sont les arêtes sur la grille des bandes : une seule image pour toutes les matières."""
    N, PX = trims.N, trims.PX
    out = np.zeros((N, N, 3), np.float32)
    for i, (w0, v0, v1) in enumerate(bandes.BANDES):
        y0, y1 = int(round(v0 * PX)) - 8, int(round(v1 * PX)) + 8
        H, w = y1 - y0, (v1 - v0) * PX
        d, _ = trims.profil(H, w, 8, min(4.0, (v1 - v0) * 1000 * 0.22) / 1000 * PX, 100 + i * 13, 0.35)
        larg = min(18.0, (v1 - v0) * 1000 * 0.30) / 1000 * PX
        z = bruit(max(H, 96), N, 420, 300 + i, 3)[:H]
        out[max(0, y0):y1] = np.stack([np.exp(-d / (min(4.0, (v1 - v0) * 1000 * 0.16) / 1000 * PX)), np.exp(-d / larg), np.exp(-d / (1.6 / 1000 * PX)) * pas(0.35, 0.65, z)], -1)
    d = os.path.join(R, "Trims", "_Bord")
    os.makedirs(d, exist_ok=True)
    a = np.flipud(out).astype(F)
    _ecrire(os.path.join(d, "Bord.png"), reduire(a, 2), 8)
    print("BORD")


if __name__ == "__main__":
    for f in (sys.argv[1:] or ["ecaille", "bord"]):
        t = time.time()
        globals()[f]()
        print(f, round(time.time() - t), "s", flush=True)
