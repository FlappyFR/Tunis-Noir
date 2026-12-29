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
    """Sous l'enduit tombé : un mortier gris presque partout, et par endroits une vraie vieille brique scannée, avec sa chaux et ses taches."""
    PX = N / 2.4                                                         # la photo couvre 1,2 m : briques de 23 x 6 cm
    b = source(S, "Anc_Brick_Old", N, N, PX, 16.0, taille_m=1.2)
    b.teinter(sat=0.60)
    b.moyenne((124, 104, 90))
    b.r = np.clip(0.86 + (b.r - b.r.mean()) * 1.2, 0.6, 0.97)
    b.n = b.n * np.array([1.3, 1.3, 1], F)
    b.n /= np.linalg.norm(b.n, axis=-1, keepdims=True)
    m = source(S, "brushed_concrete", N, N, PX, 3.0)
    q = source(S, "white_rough_plaster", N, N, PX, 6.0, dec=(0.3, 0.7))
    z = pas(0.40, 0.62, bruit(N, N, 420, 41, 5))                         # mortier lisse et mortier grenu
    m.n = joindre(m.n * np.array([1.2, 1.2, 1], F), q.n * np.stack([z, z, np.ones_like(z)], -1))
    m.h = m.h + q.h * z
    m.c = m.c * (1 + 0.25 * (q.o - q.o.mean()) * z)[..., None]
    del q
    m.moyenne((156, 149, 136))
    m.r = np.clip(0.91 + (m.r - m.r.mean()), 0.8, 0.97)
    creux = 0.55 * lisser(b.h, 9)                                        # le mortier épouse les briques, ses joints se devinent
    m.h = m.h + creux
    m.n = joindre(m.n / np.linalg.norm(m.n, axis=-1, keepdims=True), normale_de(creux, PX, 0.9))
    g, f = bruit(N, N, 700, 5, 5, 0.62), bruit(N, N, 50, 6, 5, 0.7)
    k, t = melanger(b, m, pas(0.60, 0.74, g * 0.85 + f * 0.15), 7.0, PX, nettete=2.6, ombre=0.12)
    k.p[:] = 0
    k.o = np.clip(k.o * occlusion(k.h, PX, 0.7), 0, 1)
    enregistrer(R, "Brique_Restes", k, PX, ["red_brick_plaster_patch_02 (Poly Haven)", "brushed_concrete", "white_rough_plaster"], "mortier gris, vieille brique par endroits")


def enduit_ecaille():
    """Chaux calme, et par grandes zones un vrai mur écaillé scanné : fissures, plaques et taches y ont leur relief d'origine."""
    calme = source(S, "painted_plaster_wall", N, N, PX, 1.4)
    calme.moyenne((221, 217, 207))
    calme.r = np.clip(0.85 + (calme.r - calme.r.mean()) * 1.5 + (bruit(N, N, 260, 21) - 0.5) * 0.12, 0.6, 0.97)
    a = source(S, "cracked_concrete_wall", N, N, PX, 9.0, taille_m=1.333)
    b = source(S, "cracked_concrete_wall", N, N, PX, 9.0, taille_m=1.333, dec=(0.71, 0.48), miroir=True)
    use, _ = melanger(a, b, pas(0.46, 0.54, bruit(N, N, 800, 8, 4)), 0.0, PX, nettete=2.0, ombre=0.0)
    del a, b
    l = use.c @ np.array([0.2126, 0.7152, 0.0722], F)
    peint = pas(0.34, 0.52, l)                                           # blanc = chaux encore en place
    use.moyenne((224, 219, 208), poids=peint + 1e-3)
    use.r = np.clip(0.93 - 0.10 * peint + (use.r - use.r.mean()) * 0.6, 0.5, 0.98)
    use.n = use.n * np.array([1.25, 1.25, 1], F)
    use.n /= np.linalg.norm(use.n, axis=-1, keepdims=True)
    use.p, calme.p = peint, np.ones_like(calme.h)
    m = bruit(N, N, 760, 14, 6, 0.62)                                    # les deux tiers restent calmes
    k, t = melanger(use, calme, pas(0.55, 0.72, m), 0.9, PX, nettete=0.8, ombre=0.25)
    v = (bruit(N, N, 1500, 31, 3) - 0.5)[..., None]
    k.c = k.c * (1 + v * np.array([0.10, 0.12, 0.16], F))
    k.o = np.clip(k.o * occlusion(k.h, PX, 0.8), 0, 1)
    k.c *= (0.80 + 0.20 * k.o)[..., None]
    enregistrer(R, "Enduit_Ecaille", k, PX, ["painted_plaster_wall", "cracked_concrete_wall"], "chaux calme et zones écaillées, fissurées, tachées ; teinte libre")


def enduit_casse():
    """Chaux lisse, et un vrai enduit cassé scanné (rough_plaster_broken) : ses plaques tombées, ses lèvres et son mortier gris viennent de la photo."""
    calme = source(S, "painted_plaster_wall", N, N, PX, 1.2)
    calme.moyenne((219, 215, 205))
    calme.n = calme.n * np.array([0.7, 0.7, 1], F)
    calme.n /= np.linalg.norm(calme.n, axis=-1, keepdims=True)
    calme.r = np.clip(0.83 + (calme.r - calme.r.mean()) * 1.5 + (bruit(N, N, 300, 21) - 0.5) * 0.16, 0.55, 0.97)
    L = []
    for d, mi in (((0, 0), False), ((0.63, 0.41), True)):
        a = source(S, "rough_plaster_broken", N, N, PX, 15.0, taille_m=1.333, dec=d, miroir=mi)
        l = a.c @ np.array([0.2126, 0.7152, 0.0722], F)
        sat = (a.c.max(-1) - a.c.min(-1)) / (a.c.max(-1) + 1e-4)
        gris = lisser(pas(0.50, 0.30, sat) * pas(0.05, 0.12, l), 0.8)     # mortier gris mis à nu
        a.p = 1 - gris
        v = l / (np.average(l, weights=a.p + 1e-3) + 1e-5)
        creme = lin(np.array((214, 208, 196), F) / 255) * np.clip(v, 0.25, 1.25)[..., None] ** 0.75
        a.c = (creme * (1 - gris[..., None]) + np.clip(a.c * 1.25, 0, 0.6) * gris[..., None]).astype(F)
        a.r = np.clip(0.88 + (a.r - a.r.mean()) * 0.6 + 0.05 * gris, 0.6, 0.98)
        a.n = a.n * np.array([1.2, 1.2, 1], F)
        a.n /= np.linalg.norm(a.n, axis=-1, keepdims=True)
        L.append(a)
    use, _ = melanger(L[0], L[1], pas(0.47, 0.53, bruit(N, N, 820, 8, 4)), 0.0, PX, nettete=2.5, ombre=0.0)
    del L
    m = bruit(N, N, 820, 14, 5, 0.6)
    k, t = melanger(use, calme, pas(0.50, 0.66, m), 0.6, PX, nettete=1.4, ombre=0.12)
    v = (bruit(N, N, 1500, 31, 3) - 0.5)[..., None]
    k.c = k.c * (1 + v * np.array([0.08, 0.09, 0.11], F))
    k.o = np.clip(k.o * occlusion(k.h, PX, 0.9), 0, 1)
    k.c *= (0.80 + 0.20 * k.o)[..., None]
    enregistrer(R, "Enduit_Casse", k, PX, ["painted_plaster_wall", "rough_plaster_broken"], "chaux lisse et plaques tombées jusqu'au mortier gris ; teinte libre")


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
    g = f1(5, 3, ((0.15, 0.42), (0.065, 0.15), (0.024, 0.055), (0.008, 0.019), (0.0022, 0.006)))     # grandes plaques, jamais rondes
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
