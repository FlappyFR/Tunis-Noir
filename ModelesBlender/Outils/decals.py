"""L'atlas des décalcomanies de mur : couleurs scannées, contours cassés. python -I decals.py"""
import os
import sys
import time
sys.path.insert(0, os.path.dirname(os.path.abspath(sys.argv[0])))
from compo import *                                                     # noqa: E402,F403
from compo import _ecrire                                               # noqa: E402
from decals_zones import ZONES                                          # noqa: E402
R = os.path.dirname(ICI)
S = os.path.join(R, "Sources")
N, PX = 4096, 1024.0
MOY = 1000.0 / PX


def vertical(h, w, taille, graine, o=4, rug=0.6, etire=8.0):
    return np.rot90(bruit(w, h, taille, graine, o, rug, etire)).copy()


def bords(h, w, g, x=0.05, bas=0.12):
    """Fondu irrégulier sur les côtés et en bas : jamais de bord droit."""
    X = np.minimum(np.arange(w), np.arange(w)[::-1])[None, :] / PX
    Y = np.arange(h)[::-1][:, None] / PX
    n = bruit(h, w, 60, g, 4) - 0.5
    return pas(0, x, X + n * x) * pas(0, bas, Y + n * bas * 1.4)


def coulures(h, w, g, longueur, dense, finesse=1.0):
    """Des filets qui partent tous du haut, de longueurs différentes."""
    r = np.random.default_rng(g)
    s = np.zeros(w, F)
    L = np.zeros(w, F)
    for ech, p in ((60, 0.7), (22, 0.9), (8, 0.8)):
        n = lisser(np.repeat(r.standard_normal(w).astype(F)[None], 4, 0), ech * finesse)[0]
        s += p * n / n.std()
        n = lisser(np.repeat(r.standard_normal(w).astype(F)[None], 4, 0), ech * finesse * 0.8)[0]
        L += p * n / n.std()
    s = pas(*np.percentile(s, [100 - 75 * dense, 99.5]), s) ** 1.3
    L = longueur * PX * np.clip(0.55 + 0.33 * L, 0.10, 1.6)
    y = np.arange(h, dtype=F)[:, None]
    a = s[None] * np.exp(-(y / L[None]) ** 1.5)
    v = vertical(h, w, 16, g + 1, 5, 0.7, 7)
    gr = bruit(h, w, 9, g + 2, 3)
    a = a * (0.45 + 0.75 * v) * (0.75 + 0.5 * gr)
    # les filets dévient un peu, comme l'eau sur un enduit bosselé
    dx = ((bruit(h, w, 150, g + 5, 4, 0.6) - 0.5) * 46 * np.clip(y / (0.25 * PX), 0, 1) + (bruit(h, w, 34, g + 6, 3) - 0.5) * 12).astype(int)
    a = a[np.arange(h)[:, None], (np.arange(w)[None] + dx) % w]
    a += np.exp(-y / (0.03 * PX)) * 0.35 * bruit(h, w, 90, g + 3) * (0.4 + s[None])
    return np.clip(a, 0, 1)


def fissure(h, w, g, depart, angle, longueur, larg_mm, branches=4):
    r = np.random.default_rng(g)
    d = np.full((h, w), 99.0, F)

    def ligne(p, a, L, l0, prof):
        n = int(L / 0.012)
        a0 = a
        for i in range(n):
            a = a + r.normal(0, 0.34) + (a0 - a) * 0.22
            q = p + np.array([np.cos(a), np.sin(a)]) * 0.012 * r.uniform(0.6, 1.4)
            e = l0 * (1 - i / n) ** 0.7 * r.uniform(0.55, 1.25)
            x0, x1 = sorted((p[0], q[0]))
            y0, y1 = sorted((p[1], q[1]))
            m = 0.02
            ix0, ix1, iy0, iy1 = max(0, int((x0 - m) * PX)), min(w, int((x1 + m) * PX) + 1), max(0, int((y0 - m) * PX)), min(h, int((y1 + m) * PX) + 1)
            if ix1 > ix0 and iy1 > iy0:
                X, Y = np.meshgrid(np.arange(ix0, ix1) / PX, np.arange(iy0, iy1) / PX)
                v = q - p
                t = np.clip(((X - p[0]) * v[0] + (Y - p[1]) * v[1]) / (v @ v), 0, 1)
                D = np.hypot(X - p[0] - t * v[0], Y - p[1] - t * v[1]) * 1000 / max(e, 0.15)
                d[iy0:iy1, ix0:ix1] = np.minimum(d[iy0:iy1, ix0:ix1], D)
            if prof and r.random() < branches / n:
                ligne(q.copy(), a + r.choice([-1, 1]) * r.uniform(0.5, 1.2), L * r.uniform(0.2, 0.5), e * 0.7, prof - 1)
            p = q
    ligne(np.array(depart, float), angle, longueur, larg_mm, 2)
    return d                                                             # distance en demi-largeurs


def tuile(nom, h, w, taille=None, prof=1.0, moy=None, dec=(0.1, 0.2)):
    k = source(S, nom, h, w, PX, prof, taille_m=taille, dec=dec, periode=(False, False))
    return k.moyenne(moy) if moy else k


class Atlas:
    def __init__(self):
        self.c, self.n = np.zeros((N, N, 3), F) + lin(0.35), np.zeros((N, N, 3), F) + np.array([0, 0, 1], F)
        self.r, self.a, self.o = np.full((N, N), 0.85, F), np.zeros((N, N), F), np.ones((N, N), F)
        self.h = np.zeros((N, N), F)

    def poser(self, zone, f):
        self.file = getattr(self, "file", []) + [(zone, f)]

    def lancer(self):
        """Zones calculées en parallèle : elles ne se touchent pas."""
        from concurrent.futures import ThreadPoolExecutor
        with ThreadPoolExecutor(6) as e:
            list(e.map(lambda z: self._poser(*z), self.file))

    def _poser(self, zone, f):
        x0, y0, x1, y1 = [int(round(v * PX)) for v in ZONES[zone]]
        h, w = y1 - y0, x1 - x0
        c, a, n, r, o, hh = f(h, w)
        s = np.s_[y0:y1, x0:x1]
        self.c[s], self.a[s], self.r[s] = c, np.clip(a, 0, 1), np.clip(r, 0.05, 0.98)
        if n is not None:
            self.n[s] = n
        if o is not None:
            self.o[s] = o
        if hh is not None:
            self.h[s] = hh


def tout():
    A = Atlas()

    def crasse(g, longueur, dense, force, moy, src="brushed_concrete", fin=1.0, rug=0.9):
        def f(h, w):
            k = tuile(src, h, w, 2.0, 1.0, moy, (0.13 * g % 1, 0.31 * g % 1))
            return k.c, coulures(h, w, g, longueur, dense, fin) * bords(h, w, g + 9) * force, None, np.full((h, w), rug, F) + (k.r - k.r.mean()) * 0.6, None, None
        return f
    def photo(src, x0, x1, y0, y1, moy, force, matiere="brushed_concrete", rug=0.9, cote=0.08, gamma=1.0, g=1):
        """Contour d'une vraie coulure photographiée (ambientCG), couleur d'une matière scannée."""
        def f(h, w):
            a = lire(os.path.join(S, src, "opacite.jpg"), 2048, 2048)
            a = a if a.ndim == 2 else a[..., 0]
            a = oiio_reduit(a[int(y0 * 2048):int(y1 * 2048), int(x0 * 2048):int(x1 * 2048)], h, w)
            a = np.clip(a, 0, 1) ** gamma
            k = tuile(matiere, h, w, 2.0, 1.0, moy, (0.13 * g % 1, 0.31 * g % 1))
            v = bruit(h, w, 200, g, 4) * 0.7 + 0.65
            return k.c, a * v * bords(h, w, g + 9, cote, 0.10) * force, None, np.full((h, w), rug, F) + (k.r - k.r.mean()) * 0.6, None, None
        return f
    A.poser("coulures_a", photo("Leaking001", 0.05, 0.75, 0.0, 0.88, (112, 103, 89), 0.55, g=11))
    A.poser("coulures_b", photo("Leaking005", 0.15, 0.95, 0.0, 0.92, (118, 109, 95), 0.70, g=29))
    A.poser("coulure_fine", photo("Leaking011C", 0.38, 0.62, 0.075, 0.90, (98, 88, 74), 0.66, cote=0.02, g=37))
    A.poser("coulure_large", photo("Leaking002", 0.10, 0.80, 0.0, 0.90, (116, 107, 93), 0.80, g=43))
    A.poser("rouille_a", photo("Leaking010C", 0.36, 0.64, 0.075, 0.95, (126, 74, 40), 0.95, "rust_coarse_01", cote=0.02, gamma=0.8, g=51))
    A.poser("rouille_b", photo("Leaking010B", 0.38, 0.62, 0.075, 0.90, (118, 70, 40), 0.95, "rust_coarse_01", cote=0.02, gamma=0.8, g=61))
    A.poser("rouille_c", photo("Leaking011C", 0.38, 0.62, 0.075, 0.90, (132, 78, 42), 0.90, "rust_coarse_01", cote=0.02, g=71))
    A.poser("oiseaux", crasse(81, 0.28, 0.42, 0.95, (206, 202, 190), "white_rough_plaster", 0.35, 0.8))

    def fuite(h, w):
        d = os.path.join(S, "Leaking006")
        H = round(1024 * h / w)
        lis = lambda r: lire(os.path.join(d, r + ".jpg"), 1024, 4096)
        pre = lambda a: np.stack([oiio_reduit(a[60:60 + H, :, k], h, w) for k in range(3)], -1) if a.ndim == 3 else oiio_reduit(a[60:60 + H], h, w)
        c, n, r, o = lin(pre(lis("couleur"))), pre(lis("normale")) * 2 - 1, pre(lis("rugosite")), pre(lis("opacite"))
        c = c * (lin(np.array((96, 80, 60)) / 255) / c[o > 0.5].mean(0))
        return c, o * 0.85 * bords(h, w, 5, 0.02, 0.35), n, np.clip(0.75 + r - r.mean(), 0.4, 0.95), None, None
    A.poser("fuite", fuite)

    def ciment(g, forme, moy, ep=3.5):
        def f(h, w):
            k = tuile("brushed_concrete", h, w, 2.0, 1.4, moy, (0.17 * g % 1, 0.41 * g % 1))
            X, Y = np.meshgrid(np.linspace(-1, 1, w), np.linspace(-1, 1, h))
            n1, n2 = bruit(h, w, 170, g, 5, 0.6) - 0.5, bruit(h, w, 26, g + 1, 4, 0.7) - 0.5
            D = forme(X, Y) + n1 * 0.42 + n2 * 0.10                      # < 0 dedans
            D = D + (1 - bords(h, w, g + 8, 0.05, 0.05) * bords(h, w, g + 9, 0.05, 0.05)[::-1]) * 1.2
            t = pas(0.02, -0.035, D)
            film = pas(0.13, 0.0, D + n2 * 0.25) * 0.55                  # lait de ciment étalé à la taloche, tout autour
            a = np.maximum(t, film * (0.35 + 0.65 * bruit(h, w, 12, g + 4, 3)))
            marche = pas(0.02, -0.16, D) * ep + k.h * 0.8
            nn = joindre(k.n, normale_de(lisser(marche, 1.0), PX, 1.0))
            nn[[0, 1, -1, -2]] = (0, 0, 1)
            nn[:, [0, 1, -1, -2]] = (0, 0, 1)
            v = (bruit(h, w, 260, g + 6, 3) - 0.5)[..., None]
            return k.c * (1 + 0.35 * v) * (0.86 + 0.14 * t)[..., None], a, nn, 0.88 + (k.r - k.r.mean()) * 0.8, None, marche
        return f
    boite = lambda x, y, e=0.55: (lambda X, Y: np.maximum(np.abs(X) - x, np.abs(Y) - y) * e / 0.5)
    rond = lambda x, y: (lambda X, Y: np.hypot(X / x, Y / y) - 1)
    A.poser("ciment_a", ciment(3, rond(0.62, 0.62), (150, 143, 131)))
    A.poser("ciment_b", ciment(13, boite(0.70, 0.62), (164, 156, 142)))
    A.poser("ciment_c", ciment(23, rond(0.66, 0.60), (138, 132, 122)))
    A.poser("ciment_saignee", ciment(33, lambda X, Y: np.maximum(np.abs(X) - 0.52, np.abs(Y) - 0.93), (156, 149, 137), 2.5))
    A.poser("ciment_scellement", ciment(41, rond(0.50, 0.50), (152, 146, 135), 5.0))
    A.poser("ciment_scellement_b", ciment(47, rond(0.55, 0.46), (166, 158, 145), 5.0))

    def fente(g, dep, ang, L, larg):
        def f(h, w):
            k = tuile("brushed_concrete", h, w, 2.0, 1.0, (52, 44, 36))
            d = fissure(h, w, g, dep, ang, L, larg)
            coeur = pas(1.15, 0.55, d)
            sale = np.exp(-np.clip(d, 0, 60) / 5.0) * 0.30 * bruit(h, w, 40, g + 2)
            creux = -np.clip(1.6 - d, 0, 1.6) * 1.6
            return k.c, np.maximum(coeur * 0.92, sale) * bords(h, w, g + 5, 0.015, 0.015), normale_de(lisser(creux, 0.7), PX, 0.8), np.full((h, w), 0.93, F), 1 - 0.6 * coeur, creux
        return f
    A.poser("fissure_a", fente(5, (0.12, 0.04), 0.85, 1.15, 0.9))
    A.poser("fissure_b", fente(17, (0.45, 0.03), 1.55, 1.0, 1.2))

    def bande(src, taille, moy, g, haut, force, relief, doux=0.0):
        """Bande sans fin sur 4 m ; le bord haut de l'image est le côté qui s'efface."""
        def f(h, w):
            k = source(S, src, h, w, PX, relief, taille_m=taille, periode=(True, False)).moyenne(moy)
            y = np.arange(h, dtype=F)[::-1][:, None] / h                   # 0 en bas (contre l'autre surface), 1 en haut
            n1, n2 = bruit(1024, w, 260, g, 4)[:h], bruit(1024, w, 22, g + 1, 5, 0.72)[:h]
            a = pas(-0.05, 0.42, haut - y + (n1 - 0.5) * 0.75 + (n2 - 0.5) * 0.55) * force
            if doux:                                                       # éclaboussures : voile qui s'efface, avec des gouttes
                n3 = bruit(1024, w, 7, g + 2, 3, 0.8)[:h]
                a = np.clip(np.exp(-(y / (haut * (0.55 + 0.9 * n1))) ** 1.4) * (0.35 + 0.9 * n2) * 0.9 + pas(0.80, 0.93, n3) * np.exp(-(y / (haut * 1.5)) ** 2) * 0.5, 0, 1) * force
            else:                                                          # poussière et sable : voile fin au bord, plein dans les creux
                n3 = bruit(1024, w, 5, g + 3, 3, 0.8)[:h]
                a = np.clip(a * 0.55 + pas(0.0, 1.0, haut * 1.25 - y + (n1 - 0.5) * 0.6) * (0.25 + 0.9 * n3), 0, 1) * pas(1.0, 0.72, y)
            b = pas(0.0, 0.06, 1 - y)
            return k.c, a * b, None if doux else np.stack([k.n[..., 0] * 0.45, k.n[..., 1] * 0.45, k.n[..., 2]], -1), np.clip(0.92 + (k.r - k.r.mean()) * 0.5, 0.6, 0.98), k.o, k.h
        return f
    A.poser("eclaboussures", bande("park_sand", 1.0, (112, 96, 76), 7, 0.42, 0.80, 1.0, 1.0))
    A.poser("sable", bande("park_sand", 2.0, (158, 143, 120), 19, 0.46, 0.96, 3.0))

    def sel(h, w):
        k = tuile("white_rough_plaster", h, w, 1.2, 1.5, (216, 212, 202))
        a = pas(0.55, 0.85, bruit(h, w, 150, 91, 5, 0.65)) * (0.4 + 0.6 * bruit(h, w, 10, 92, 3)) * bords(h, w, 93, 0.12, 0.12) * bords(h, w, 94, 0.12, 0.12)[::-1]
        return k.c, a * 0.85, k.n, np.full((h, w), 0.95, F), None, None
    A.poser("sel", sel)

    def tache(g, moy, src, force, rug, etale=0.8, bas=1.0):
        def f(h, w):
            k = tuile(src, h, w, 1.0, 0.6, moy)
            X, Y = np.meshgrid(np.linspace(-1, 1, w), np.linspace(-1, 1, h))
            Y = np.where(Y > -0.35, (Y + 0.35) / bas - 0.0, (Y + 0.35) * 2.2) if bas > 1 else Y
            d = np.hypot(X, Y) / etale + (bruit(h, w, 50, g, 4) - 0.5) * 0.7
            return k.c, pas(1.0, 0.1, d) * force * (0.55 + 0.6 * bruit(h, w, 9, g + 1, 3)) * bords(h, w, g + 3, 0.02, 0.02), None, np.full((h, w), rug, F), None, None
        return f
    A.poser("main", tache(101, (70, 58, 46), "brushed_concrete", 0.62, 0.55))
    for i, z in enumerate("abcd"):
        A.poser("halo_" + z, tache(111 + i * 7, (124, 70, 36), "rust_coarse_01", 0.95, 0.9, 0.55 + 0.08 * i, 1.5))

    A.lancer()
    d = os.path.join(R, "Trims", "Decals_Mur")
    os.makedirs(os.path.join(d, "2K"), exist_ok=True)
    lo, hi = np.percentile(A.h[::4, ::4], [0.2, 99.8])
    C = {"Couleur": (srgb(np.clip(A.c, 0.002, 0.93)), "jpg", 8), "Normal": (A.n * 0.5 + 0.5, "png", 8), "Rugosite": (A.r, "jpg", 8), "Occlusion": (A.o, "jpg", 8), "Hauteur": ((A.h - lo) / (hi - lo), "png", 16), "Opacite": (A.a, "png", 8)}
    tout_ecrire(d, "Decals_Mur", C)
    json.dump(dict(nom="Decals_Mur", taille_m=[4, 4], pixels=[N, N], pixels_par_m=PX, profondeur_mm=round(float(hi - lo), 1), cartes=sorted(C), zones_m=ZONES,
                   sources=["brushed_concrete", "rust_coarse_01", "white_rough_plaster", "park_sand", "Leaking001", "Leaking002", "Leaking005", "Leaking006", "Leaking010B", "Leaking010C", "Leaking011C"], note="décalcomanies de mur : couleurs scannées, contours photographiés pour les coulures"), open(os.path.join(d, "fiche.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)


def oiio_reduit(a, h, w):
    b = oiio.ImageBuf(np.ascontiguousarray(a.astype(F)))
    return oiio.ImageBufAlgo.resize(b, roi=oiio.ROI(0, w, 0, h, 0, 1, 0, 1)).get_pixels(oiio.FLOAT)[..., 0]


if __name__ == "__main__":
    t = time.time()
    tout()
    print("DECALS", round(time.time() - t), "s")
