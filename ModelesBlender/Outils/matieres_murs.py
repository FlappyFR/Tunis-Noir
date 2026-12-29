"""Matières de murs, assemblées depuis des scans. python -I matieres_murs.py [nom ...]"""
import os
import sys
import time
sys.path.insert(0, os.path.dirname(os.path.abspath(sys.argv[0])))
from compo import *                                                     # noqa: E402,F403
R = os.path.dirname(ICI)
S = os.path.join(R, "Sources")
N, PX = 4096, 1024.0                                                    # 4 m x 4 m


def enduit_chaux():
    """Chaux blanche sur enduit : grandes zones calmes, plaques où la chaux s'écaille sur le mortier gris."""
    calme = source(S, "painted_plaster_wall", N, N, PX, 1.6)
    calme2 = source(S, "painted_plaster_wall", N, N, PX, 1.6, dec=(0.93, 1.37), miroir=True)
    z = pas(0.42, 0.58, bruit(N, N, 900, 3))
    calme.c, calme.h, calme.r, calme.o = calme.c * (1 - z[..., None]) + calme2.c * z[..., None], calme.h * (1 - z) + calme2.h * z, calme.r * (1 - z) + calme2.r * z, calme.o * (1 - z) + calme2.o * z
    calme.n = calme.n * (1 - z[..., None]) + calme2.n * z[..., None]
    del calme2
    calme.moyenne((222, 219, 211))
    use = source(S, "white_rough_plaster", N, N, PX, 5.0, dec=(0.2, 0.1))
    use2 = source(S, "white_rough_plaster", N, N, PX, 5.0, dec=(0.71, 0.55), tourne=2)
    z = pas(0.40, 0.60, bruit(N, N, 520, 8))
    for a in ("c", "n"):
        setattr(use, a, getattr(use, a) * (1 - z[..., None]) + getattr(use2, a) * z[..., None])
    for a in ("h", "r", "o"):
        setattr(use, a, getattr(use, a) * (1 - z) + getattr(use2, a) * z)
    del use2
    l = use.c @ np.array([0.2126, 0.7152, 0.0722], F)
    peint = pas(0.20, 0.36, l)                                          # blanc = chaux encore en place, sombre = mortier
    use.p = peint
    use.moyenne((220, 215, 205), poids=peint + 1e-3)
    # les écailles se soulèvent : la chaux est 1,5 mm au-dessus du mortier, avec un bord relevé
    bord = np.clip(lisser(peint, 5) - lisser(peint, 14), 0, 1)
    lev = lisser(peint, 0.8) * 1.5 + bord * 2.2
    use.h = use.h + lev
    use.n = joindre(use.n * np.array([1.35, 1.35, 1], F), normale_de(lev, PX, 0.9))
    use.r = np.clip(0.93 - 0.10 * peint + (use.r - use.r.mean()) * 0.5, 0.5, 0.98)
    calme.r = np.clip(0.86 + (calme.r - calme.r.mean()) * 1.5 + (bruit(N, N, 260, 21) - 0.5) * 0.10, 0.6, 0.97)
    calme.p = np.ones_like(calme.h)
    m = bruit(N, N, 700, 14, 5, 0.6)                                     # où la chaux a vieilli : un tiers de la surface
    k, t = melanger(use, calme, pas(0.56, 0.80, m), 0.8, PX, nettete=0.7, ombre=0.25)
    # variation douce sur plusieurs mètres et voile de saleté dans les creux
    v = (bruit(N, N, 1500, 31, 3) - 0.5)[..., None]
    k.c = k.c * (1 + v * np.array([0.10, 0.12, 0.17], F))
    k.o = np.clip(k.o * occlusion(k.h, PX), 0, 1)
    k.c *= (0.80 + 0.20 * k.o)[..., None]
    k.n = joindre(k.n, np.zeros_like(k.n) + np.array([0, 0, 1], F))
    enregistrer(R, "Enduit_Chaux", k, PX, ["painted_plaster_wall", "white_rough_plaster"], "chaux blanche écaillée ; 60 % de surface calme")


def brique():
    """Briques anciennes, joints creusés ; 13 rangées par mètre."""
    PX = N / 3.0                                                         # 3 m par image : 39 rangées comptées, soit 13 par mètre
    k = source(S, "brick_wall_006", N, N, PX, 12.0)
    k.o = np.clip(k.o * occlusion(k.h, PX), 0, 1)
    k.r = np.clip(0.84 + (k.r - k.r.mean()) * 1.6, 0.6, 0.97)
    k.teinter(sat=0.72)
    k.moyenne((140, 108, 90))
    k.c *= (0.75 + 0.25 * k.o)[..., None]
    enregistrer(R, "Brique_Ancienne", k, PX, ["brick_wall_006"], "briques pleines, joints creusés de 8 à 12 mm")


def brique_restes():
    """Ce qu'on voit quand l'enduit est tombé à La Goulette : briques encore tachées de mortier gris et de chaux (photos 16, 20, 34)."""
    PX = N / 3.0
    b = source(S, "brick_wall_006", N, N, PX, 12.0)
    b.o = np.clip(b.o * occlusion(b.h, PX), 0, 1)
    b.r = np.clip(0.84 + (b.r - b.r.mean()) * 1.6, 0.6, 0.97)
    b.teinter(sat=0.62)
    b.moyenne((136, 110, 94))
    b.c *= (0.75 + 0.25 * b.o)[..., None]
    m = source(S, "brushed_concrete", N, N, PX, 3.0)
    m.moyenne((158, 147, 130))
    m.r = np.clip(0.91 + (m.r - m.r.mean()), 0.8, 0.97)
    m.n = m.n * np.array([1.3, 1.3, 1], F)
    m.h = m.h + 0.75 * lisser(b.h, 6)                                    # le mortier épouse les briques, ses joints se devinent
    m.n = joindre(m.n / np.linalg.norm(m.n, axis=-1, keepdims=True), normale_de(0.75 * lisser(b.h, 6), PX, 0.9))
    g, f = bruit(N, N, 620, 5, 5, 0.62), bruit(N, N, 60, 6, 5, 0.7)
    k, t = melanger(b, m, pas(0.36, 0.60, g * 0.8 + f * 0.2 + 0.04), 5.0, PX, nettete=1.2, ombre=0.35)
    voile = pas(0.52, 0.80, bruit(N, N, 260, 9, 6, 0.7)) * (0.35 + 0.65 * f) * pas(-6, 4, b.h) * 0.75     # voile de chaux sur les bosses
    k.c = k.c * (1 - voile[..., None]) + lin(np.array((206, 200, 188), F) / 255) * voile[..., None] * (0.85 + 0.3 * f[..., None])
    k.r = np.clip(k.r + 0.05 * voile, 0, 0.97)
    k.o = np.clip(k.o * occlusion(k.h, PX, 0.8), 0, 1)
    enregistrer(R, "Brique_Restes", k, PX, ["brick_wall_006", "brushed_concrete"], "briques tachées de restes de mortier et de chaux, joints creusés")


def cassure():
    """Champ de cassure de l'enduit : distance en mm au centre de chaque plaque tombée (jamais une couleur). Le bord a ainsi partout la même largeur."""
    n, L = 2048, 2.0                                                     # 2 m, environ 1 mm par pixel
    y, x = np.meshgrid(np.arange(n, dtype=F) / n * L, np.arange(n, dtype=F) / n * L, indexing="ij")

    def f1(m, graine, warp):
        r = np.random.default_rng(graine)
        P = r.uniform(0.08, 0.92, (m, m, 2)).astype(F)
        w = [sum(a * 2 * (bruit(n, n, t * n / L, graine + 10 * i + 5 * k, 2) - 0.5) for i, (a, t) in enumerate(warp)) for k in (0, 1)]
        X, Y = (x + w[0]) / L * m, (y + w[1]) / L * m
        ix, iy = np.floor(X).astype(int), np.floor(Y).astype(int)
        d = np.full((n, n), 9, F)
        for a in (-1, 0, 1):
            for b in (-1, 0, 1):
                q = P[(iy + b) % m, (ix + a) % m]
                d = np.minimum(d, np.hypot(ix + a + q[..., 0] - X, iy + b + q[..., 1] - Y))
        return d * L / m * 1000
    g = f1(7, 3, ((0.055, 0.30), (0.016, 0.07), (0.0045, 0.018), (0.0012, 0.006)))
    p = f1(30, 8, ((0.012, 0.05), (0.003, 0.012)))
    from compo import _ecrire
    d = os.path.join(R, "Matieres", "_Bruit")
    _ecrire(os.path.join(d, "Cassure.png"), np.stack([g / 300, p / 60, bruit(n, n, 180, 4, 5, 0.6)], -1), 16)
    print("CASSURE", np.percentile(g, [1, 50, 99]).round(), "mm ; éclats", np.percentile(p, [1, 50, 99]).round())


def bruit_commun():
    """Image de bruit partagée par tous les masques (R : taches moyennes, G : grandes, B : contours cassés)."""
    os.makedirs(os.path.join(R, "Matieres", "_Bruit"), exist_ok=True)
    n = 1024
    from compo import _ecrire
    _ecrire(os.path.join(R, "Matieres", "_Bruit", "Bruit.png"), np.stack([bruit(n, n, 150, 1, 6, 0.62), bruit(n, n, 330, 2, 3, 0.5), bruit(n, n, 230, 3, 6, 0.56)], -1))
    print("BRUIT ok")


if __name__ == "__main__":
    for f in (sys.argv[1:] or ["enduit_chaux", "brique"]):
        t = time.time()
        globals()[f]()
        print(f, round(time.time() - t), "s", flush=True)
