"""Les trim sheets : bandes à bords usés, assemblées depuis des scans. python -I trims.py [nom ...]"""
import os
import sys
import time
sys.path.insert(0, os.path.dirname(os.path.abspath(sys.argv[0])))
from compo import *                                                      # noqa: E402,F403
import bandes                                                            # noqa: E402
R = os.path.dirname(ICI)
S = os.path.join(R, "Sources")
N, PX = 4096, 1024.0
CH = ("c", "n", "h", "r", "o", "m", "p")
LUM = np.array([0.2126, 0.7152, 0.0722], F)


class Tuile:
    """Un scan prêt à être découpé : k répétitions sur les 4 m de longueur."""

    def __init__(self, nom, k, prof_mm, tourne=0, haut_m=None):
        w = round(N / k)
        s = json.load(open(os.path.join(S, nom, "source.json"), encoding="utf-8"))
        a = Couche.__new__(Couche)
        t = source(S, nom, w, w, w / (N / k / PX), prof_mm, taille_m=N / k / PX, tourne=tourne)
        a.__dict__.update(t.__dict__)
        self.k, self.w, self.t, self.nom, self.vraie = k, w, a, nom, (s.get("taille_m") or [0])[0]
        self.hh = w

    def prendre(self, H, graine, dy=None):
        r = np.random.default_rng(graine)
        y0, x0 = int(r.integers(self.hh)) if dy is None else int(dy), int(r.integers(self.w))
        iy = (np.arange(H) + y0) % self.hh
        ix = (np.floor(np.arange(N) * (self.w * self.k) / N).astype(int) + x0) % self.w
        return Couche(*[getattr(self.t, c)[iy][:, ix].copy() for c in CH])


def sans_joints(t, fondu=14, seuil=22):
    """Retire les joints entre planches d'un scan (planches couchées) : garde l'intérieur de chaque planche, fondu sur quelques pixels."""
    h = lisser(t.t.h, 2).mean(1)
    bas = h < np.percentile(h, seuil)
    n = len(h)
    k0 = int(np.argmin(h))
    ordre = [(k0 + i) % n for i in range(n)]
    blocs, cur = [], []
    for i in ordre:
        if bas[i]:
            if len(cur) > 60:
                blocs.append(cur)
            cur = []
        else:
            cur.append(i)
    if len(cur) > 60:
        blocs.append(cur)
    blocs = [b[4:-4] for b in blocs]
    f = np.linspace(0, 1, fondu, dtype=F)
    for c in CH:
        a = getattr(t.t, c)
        P = [a[b] for b in blocs]
        if c == "h":
            P = [q - lisser(q, 0) .mean(1, keepdims=True) for q in P]
        g = f.reshape(-1, *([1] * (a.ndim - 1)))
        out = []
        for i, q in enumerate(P):
            r = P[i - 1]
            q = q.copy()
            q[:fondu] = r[-fondu:] * (1 - g) + q[:fondu] * g
            out.append(q[:-fondu])
        setattr(t.t, c, np.concatenate(out, 0).astype(F))
    t.hh = t.t.h.shape[0]
    print("  planches gardées", len(blocs), "hauteur", t.hh, "px")
    return t


def profil(H, w_px, marge_px, rayon_px, graine, irregul=0.35):
    """Distance au bord (px), hauteur (px, négative) de l'arrondi. L'arête ondule, s'use plus ou moins et garde de petits coups : jamais de créneaux."""
    y = np.arange(H, dtype=F)[:, None] - marge_px + 0.5
    cote, ray = [], []
    for s, d in ((0, y), (1, w_px - y)):
        L = lambda taille, gr, o=3, rug=0.5: bruit(64, N, taille, graine + gr + s, o, rug)[32]
        large, moyen, fin, coup = L(520, 7, 2), L(90, 0, 4, 0.55), L(16, 21, 3, 0.6), L(46, 33, 4, 0.6)
        e = 0.55 * large + 0.55 * moyen + 0.22 * (fin - 0.5)                    # ondulation continue
        e = e + 1.5 * np.clip((coup - 0.66) / 0.34, 0, 1) ** 1.3 * (0.35 + large)   # quelques coups, bords fondus
        d = d - np.maximum(e, 0)[None, :] * irregul * rayon_px * 1.25
        r = rayon_px * (0.62 + 0.75 * L(240, 51, 3))                        # l'arrondi change de place en place
        cote.append(d)
        ray.append(np.broadcast_to(r[None, :], d.shape))
    r = np.where(cote[0] < cote[1], ray[0], ray[1])
    d = np.minimum(*cote)
    q = np.clip(r - d, 0, 0.72 * r)                                         # rond jusqu'à 46°, puis pente droite jusqu'au bord : jamais de marche qui dessine une ligne en dents de scie
    return np.clip(d, 0, 1e4), -(r - np.sqrt(np.maximum(r ** 2 - q ** 2, 0))) - 1.04 * np.clip(0.28 * r - d, 0, 1.6 * r)


def neutre(t, peint, cible=0.62):
    """Peinture ramenée au gris clair : sa teinte viendra du jeu ; son grain, ses taches et ses coups restent."""
    l = t.c @ LUM
    m = float((l * peint).sum() / (peint.sum() + 1e-6))
    v = np.clip(l / m, 0.25, 1.6) * cible
    t.c = (t.c * (1 - peint[..., None]) + np.repeat(v[..., None], 3, -1) * peint[..., None]).astype(F)
    return t


class Feuille:
    """L'image finale, remplie bande par bande."""

    def __init__(self):
        z = lambda *s: np.zeros((N, N) + s, np.float16)
        self.k = {"c": z(3), "n": z(3), "h": z(), "r": z(), "o": z(), "m": z(), "p": z()}

    def poser(self, y0, k):
        for c in CH:
            self.k[c][y0:y0 + k.h.shape[0]] = getattr(k, c)

    def finir(self, nom, sources, note, **o):
        vide = np.abs(self.k["n"]).sum(-1) == 0                          # interstices entre les bandes
        self.k["n"][vide], self.k["o"][vide], self.k["r"][vide] = (0, 0, 1), 1, 0.6
        k = Couche(*[np.flipud(self.k[c]).astype(F) for c in CH])         # V va vers le haut
        for a in ("n",):                                                  # l'image est retournée : la normale verticale aussi
            k.n[..., 1] *= -1
        enregistrer(R, nom, k, PX, sources, note, dossier="Trims", extra=dict(bandes_cm=bandes.LARGEURS_CM, plein_m=[round(x, 4) for x in bandes.PLEIN]), **o)


def feuille(nom, faire, rayon_mm, sources, note, irregul=0.35, bord_mm=4.0, **o):
    """faire(H, graine, bord) -> Couche ; bord : 0 au milieu de la bande, 1 sur l'arête (sert à écailler)."""
    f = Feuille()
    zones = [(b[1], b[2], True) for b in bandes.BANDES] + [(*bandes.PLEIN, False)]
    for i, (v0, v1, b) in enumerate(zones):
        y0 = int(round(v0 * PX)) - 8
        y1 = int(round(v1 * PX)) + 8
        H, w = y1 - y0, (v1 - v0) * PX
        ray = min(rayon_mm, (v1 - v0) * 1000 * 0.22) / 1000 * PX
        if b:
            d, hp = profil(H, w, 8, ray, 100 + i * 13, irregul)
            bord = np.exp(-d / (min(bord_mm, w / PX * 1000 * 0.16) / 1000 * PX))
        else:
            hp, bord = np.zeros((H, N), F), np.zeros((H, N), F)
        k = faire(H, 1000 + i * 37, bord)
        hp_mm = hp / PX * 1000
        if b:
            # la normale de l'arrondi, adoucie, s'ajoute à celle du scan (axe vertical compté vers le bas ici)
            k.n = joindre(k.n, normale_de(np.pad(hp_mm, ((2, 2), (0, 0)), "edge"), PX, 0.85)[2:-2])
            k.h = k.h + hp_mm
        f.poser(max(0, y0), k)
    f.finir(nom, sources, note, **o)


def dechirer(m, graine, fort=5.0, fin=0.9):
    """Casse le contour d'un masque : il est lu un peu à côté, d'un décalage qui change partout. Plus de bord carré ni de petit rectangle."""
    H, W = m.shape
    B = lambda taille, gr: bruit(max(H, 96), W, taille, graine + gr, 3, 0.65)[:H] - 0.5
    y, x = np.mgrid[0:H, 0:W].astype(F)
    dy, dx = B(22, 61) * 2.0 + B(7, 62) * 1.1, B(26, 63) * 2.4 + B(8, 64) * 1.3
    yy, xx = np.clip(y + dy * fort, 0, H - 1.001), (x + dx * fort) % W
    y0, x0 = yy.astype(np.int32), xx.astype(np.int32) % W
    fy, fx, x1 = yy - y0, xx - np.floor(xx), (x0 + 1) % W
    y1 = np.minimum(y0 + 1, H - 1)
    q = (m[y0, x0] * (1 - fx) + m[y0, x1] * fx) * (1 - fy) + (m[y1, x0] * (1 - fx) + m[y1, x1] * fx) * fy
    return lisser(q.astype(F), fin) if H > 12 else q.astype(F)


def adoucir(n, f):
    n = n * np.array([f, f, 1], F)
    return n / np.linalg.norm(n, axis=-1, keepdims=True)


# --------------------------------------------------------------------------- #
def bois_peint():
    brut = Tuile("Wood086", 4, 1.6)
    peint = Tuile("green_rough_planks", 3, 1.0)
    t = peint.t
    sat = (t.c.max(-1) - t.c.min(-1)) / (t.c.max(-1) + 1e-4)
    l = t.c @ LUM
    ecl = np.clip(pas(0.30, 0.16, sat) * pas(0.10, 0.22, l), 0, 1)       # vrais éclats de peinture du scan (clairs, sans vert)
    m = float((l * (1 - ecl)).sum() / (1 - ecl).sum())
    v = np.clip(l / m, 0.5, 1.25) * (1 - ecl) + ecl
    t.c = np.repeat((v * 0.70)[..., None], 3, -1).astype(F)
    t.m = ecl.astype(F)                                                  # rangé dans « métal » le temps du calcul
    sans_joints(peint)
    gris = brut.t
    gris.moyenne((134, 122, 106))
    gris.r = np.clip(0.86 + (gris.r - gris.r.mean()), 0.7, 0.97)

    def faire(H, g, bord):
        B = lambda taille, gr, o=4, rug=0.55, et=1.0: bruit(max(H, 96), N, taille, g + gr, o, rug, et)[:H]
        w = brut.prendre(H, g + 1)
        k = peint.prendre(H, g + 2)
        ecl = lisser(k.m, 1.0)
        k.m, k.p = np.zeros_like(k.h), np.ones_like(k.h)
        k.h = k.h - lisser(k.h, 40) if H > 96 else k.h
        zone, fil, fin = B(150, 3, 4, 0.6, 3.5), B(14, 4, 4, 0.7, 9.0), B(26, 5, 5, 0.7, 2.0)
        # peinture seule, en couches, au pinceau : elle suit les veines et les fentes du bois. Les éclats viennent des masques de la pièce, nets à toute distance.
        l = k.c @ LUM
        k.c = np.repeat(np.clip(0.70 + (l - 0.70) * 0.55 * (1 - ecl), 0.52, 0.80)[..., None], 3, -1)
        poil = B(5, 8, 4, 0.7, 26.0) - 0.5
        gros = lisser(np.pad(k.h, ((24, 24), (0, 0)), "edge"), 7.0)[24:-24]  # les bosses molles du scan partent, le fil fin reste
        k.h = (k.h - gros) * 0.30 + w.h * 0.26 + poil * 0.12                # la peinture bouche une partie du fil : on le devine, ce n'est pas du bois flotté
        k.n = joindre(adoucir(w.n, 0.24), normale_de(np.pad(k.h, ((2, 2), (0, 0)), "edge"), PX, 0.9)[2:-2])
        k.r = np.clip(0.47 + 0.16 * (fin - 0.5) + 0.14 * (zone - 0.5) + 0.12 * poil - 0.08 * bord, 0.20, 0.76)      # par endroits la peinture brille encore, ailleurs le soleil l'a matée ; l'arête est polie
        k.c = k.c * (0.95 + 0.10 * zone)[..., None]
        k.o = np.clip(w.o * 0.5 + 0.5, 0, 1) * np.clip(occlusion(np.pad(k.h, ((30, 30), (0, 0)), "edge"), PX, 0.8)[30:-30], 0, 1)
        k.c = k.c * (0.78 + 0.22 * k.o)[..., None]
        return k
    feuille("Trim_Bois_Peint", faire, 4.0, ["green_rough_planks", "Wood086"], "bois peint en couches, écaillé dans le sens du fil sur bois gris ; teinte libre", metal=False)


def bois_verni():
    a, b = sans_joints(Tuile("weathered_brown_planks", 2, 1.2)), Tuile("stained_pine", 4, 0.8, tourne=0)
    a.t.moyenne((98, 73, 53))
    b.t.moyenne((104, 68, 42))

    def faire(H, g, bord):
        B = lambda taille, gr, o=4, rug=0.55, et=1.0: bruit(max(H, 96), N, taille, g + gr, o, rug, et)[:H]
        w, v = a.prendre(H, g + 1), b.prendre(H, g + 2)
        zone, fil, fin = B(170, 3, 4, 0.6, 3.0), B(14, 4, 4, 0.7, 9.0), B(26, 5, 5, 0.7, 2.0)
        w.r = np.clip(w.r * 0.4 + 0.52, 0.6, 0.95)
        v.r = np.clip(0.44 + 0.22 * (fin - 0.5) + 0.22 * (zone - 0.5), 0.26, 0.7)
        s = v                                                             # vernis entier : là où il est parti, c'est la matière d'usure à part
        s.c = s.c * (0.86 + 0.28 * zone)[..., None]
        s.o = np.clip(s.o * occlusion(np.pad(s.h, ((30, 30), (0, 0)), "edge"), PX, 0.8)[30:-30], 0, 1)
        return s
    feuille("Trim_Bois_Verni", faire, 3.6, ["weathered_brown_planks", "stained_pine"], "bois brun verni, propre", metal=False)


def _rouille(k=4):
    a = Tuile("rust_coarse_01", 2, 0.5)
    b = Tuile("rusty_metal_04", 2, 0.8)
    return a, b


def metal_peint():
    rou, eca = _rouille()
    pei, pic = Tuile("green_metal_rust", 4, 0.25), Tuile("rusty_metal_02", 4, 0.4)
    pl = pei.t.c @ LUM
    # le scan porte ses piqûres, ses griffures et ses traînées dans la couleur : une tôle propre n'en a pas. On ne garde que ses nuages très doux et un souffle de grain.
    pl = np.clip(pl / np.median(pl), 0.80, 1.08).astype(F)
    large = lambda x, s: lisser(np.pad(x, 4 * s, "wrap"), s)[4 * s:-4 * s, 4 * s:-4 * s]
    nuage, grain = large(pl, 40), np.clip(pl - large(pl, 6), -0.03, 0.03)
    nuage = nuage - large(nuage, 120).mean(0, keepdims=True) + 1.0         # sans les deux bandes claires, qui se répétaient d'une lame à l'autre
    pei.t.c = np.repeat((np.clip(1.0 + 0.45 * (nuage - nuage.mean()) + 0.35 * grain, 0.90, 1.08) * 0.66)[..., None], 3, -1).astype(F)
    hs = np.clip(pei.t.h - large(pei.t.h, 10), *np.percentile(pei.t.h - large(pei.t.h, 10), (12, 99)))      # creux de piqûre bouchés
    pei.t.h = (large(pei.t.h, 10) + 0.5 * hs).astype(F)
    pei.t.n = adoucir(pei.t.n, 0.30).astype(F)
    q = pic.t                                                            # vraies piqûres et petites coulures de rouille
    sat = (q.c.max(-1) - q.c.min(-1)) / (q.c.max(-1) + 1e-4)
    q.m = pas(np.percentile(sat, 60), np.percentile(sat, 93), sat)
    rou.t.moyenne((104, 65, 42))
    fines = Tuile("Anc_Aluminium", 6, 0.08)                              # vraies rayures fines d'un scan d'aluminium : elles ne servent qu'à la brillance
    fl = fines.t.c @ LUM
    fines.t.m = np.clip((fl - large(fl, 8)) / (fl.std() + 1e-6), -2.5, 2.5).astype(F)

    def faire(H, g, bord):
        B = lambda taille, gr, o=4, rug=0.55, et=1.0: bruit(max(H, 96), N, taille, g + gr, o, rug, et)[:H]
        poil, passe = B(3.2, 11, 3, 0.6, 26.0), B(46, 12, 2, 0.5, 6.0)      # traits de pinceau dans le sens de la barre, par passes qui se recouvrent
        peau, raye = B(5, 13, 2, 0.5), fines.prendre(H, g + 14).m           # peau d'orange de la laque ; rayures
        b, e, k, q = rou.prendre(H, g + 1), eca.prendre(H, g + 2), pei.prendre(H, g + 3), pic.prendre(H, g + 7)
        zone, fin, pin = B(230, 4, 4, 0.6, 1.6), B(20, 5, 5, 0.72), B(26, 6, 2, 0.5, 1.2)
        b.c = b.c * 0.6 + e.c * 0.4
        b.n = joindre(b.n, adoucir(e.n, 0.7))
        b.h = b.h + (fin - 0.5) * 0.5
        b.r = np.clip(0.88 + (fin - 0.5) * 0.12, 0.78, 0.96)
        b.m = np.zeros_like(b.h)
        k.m, k.p = np.zeros_like(k.h), np.ones_like(k.h)
        bosse = B(170, 9, 2, 0.45, 1.5)                                   # la tôle a vécu : creux larges de 10 à 20 cm, un ou deux millimètres, on ne les voit qu'au reflet
        k.n = joindre(k.n, normale_de(np.pad((bosse - 0.5) * 2.6, ((2, 2), (0, 0)), "edge"), PX, 1.0)[2:-2])
        trait = (peau - 0.5) * 0.09                                       # mm : laque lisse, à peine d'orange ; les traits de pinceau faisaient bois peint
        k.h = k.h + trait
        k.n = joindre(k.n, normale_de(np.pad(trait, ((2, 2), (0, 0)), "edge"), PX, 1.0)[2:-2])
        k.h = k.h + (pin - 0.5) * 0.12                                    # couches de peinture épaisses, au pinceau
        k.n = joindre(k.n, adoucir(normale_de(np.pad((pin - 0.5) * 0.12, ((2, 2), (0, 0)), "edge"), PX, 1.0)[2:-2], 1.0))
        k.r = np.clip(0.35 + 0.13 * (zone - 0.5) + 0.12 * (fin - 0.5) + 0.05 * raye - 0.09 * bord, 0.13, 0.66)      # laque : chaque passe de pinceau et chaque rayure prend la lumière à sa façon ; l'arête est polie par les mains
        s = k                                                             # base propre : la rouille vient de la matière d'usure commune (Usure.blend), jamais d'ici
        s.o = np.clip(s.o * occlusion(np.pad(s.h, ((30, 30), (0, 0)), "edge"), PX, 0.8)[30:-30], 0, 1)
        return s
    feuille("Trim_Metal_Peint", faire, 3.0, ["green_metal_rust", "rusty_metal_02", "rusty_metal_04", "rust_coarse_01"], "fer peint au pinceau en plusieurs couches, propre : la rouille est une matière à part ; teinte libre", bord_mm=2.5, metal=False)


# --------------------------------------------------------------------------- #
def _aid(H, g):
    return lambda taille, gr, o=4, rug=0.55, et=1.0: bruit(max(H, 96), N, taille, g + gr, o, rug, et)[:H]


def _oc(s, f=0.8):
    s.o = np.clip(s.o * occlusion(np.pad(s.h, ((30, 30), (0, 0)), "edge"), PX, f)[30:-30], 0, 1)
    return s


def rouille():
    """Fer nu entièrement rouillé (scellements, vieux barreaux, ferraille)."""
    a, e = _rouille()
    a.t.moyenne((132, 88, 60))
    e.t.moyenne((116, 80, 58))

    def faire(H, g, bord):
        B = _aid(H, g)
        k, q = a.prendre(H, g + 1), e.prendre(H, g + 2)
        z = pas(0.38, 0.62, B(140, 3))
        fin = B(18, 4, 5, 0.72)
        s = Couche(*[getattr(k, c) * (1 - (z[..., None] if getattr(k, c).ndim == 3 else z)) + getattr(q, c) * (z[..., None] if getattr(k, c).ndim == 3 else z) for c in CH])
        s.h = s.h + (fin - 0.5) * 0.7
        s.n = joindre(s.n, adoucir(normale_de(np.pad((fin - 0.5) * 0.7, ((2, 2), (0, 0)), "edge"), PX, 0.8)[2:-2], 1.0))
        poli = np.clip(bord * pas(0.45, 0.8, B(200, 5)), 0, 1)            # arêtes frottées, plus sombres et plus lisses
        s.c = s.c * (0.82 + 0.36 * B(90, 6))[..., None] * (1 - 0.35 * poli[..., None])
        s.r = np.clip(0.88 + (fin - 0.5) * 0.12 - 0.30 * poli, 0.5, 0.96)
        s.m, s.p = np.zeros_like(s.h), np.zeros_like(s.h)
        return _oc(s)
    feuille("Trim_Rouille", faire, 2.6, ["rust_coarse_01", "rusty_metal_04"], "fer nu rouillé, arêtes frottées", bord_mm=2.5, metal=False)


def metal_nu():
    """Acier galvanisé, zinc, laiton : métal vrai (carte métal), voile blanc d'oxyde, piqûres de rouille aux arêtes. Teinte libre."""
    z, rou = Tuile("Anc_Metal_Galvanized", 3, 0.2), Tuile("rust_coarse_01", 2, 0.5)
    l = z.t.c @ LUM
    z.t.c = np.repeat((np.clip(1 + 0.45 * (l / np.median(l) - 1), 0.78, 1.14) * 0.52)[..., None], 3, -1).astype(F)
    rou.t.moyenne((112, 72, 48))

    def faire(H, g, bord):
        B = _aid(H, g)
        k, b = z.prendre(H, g + 1), rou.prendre(H, g + 2)
        zone, fin, ray = B(200, 3, 4, 0.6, 1.5), B(16, 4, 5, 0.72), B(5, 5, 3, 0.7, 40.0)
        ox = np.clip(0.55 + 0.20 * pas(0.35, 0.95, zone * 0.7 + fin * 0.3), 0, 1)          # voile mat d'oxyde : partout, plus ou moins épais
        k.m, k.p = 1 - 0.70 * ox, np.ones_like(k.h) * (1 - 0.5 * ox)
        rayure = pas(0.72, 0.86, ray) * pas(0.4, 0.7, B(300, 6))
        k.c = k.c * (0.9 + 0.2 * zone)[..., None] * (1 + 0.09 * rayure[..., None])
        k.c = k.c * (1 - ox[..., None] * 0.6) + 0.42 * ox[..., None] * 0.6
        k.r = np.clip(0.40 + 0.16 * (fin - 0.5) + 0.10 * (zone - 0.5) + 0.14 * ox - 0.10 * rayure + 0.06 * bord, 0.24, 0.85)
        b.m, b.p = np.zeros_like(k.h), np.zeros_like(k.h)
        return _oc(k)                                                     # base propre : pas de rouille ici
    feuille("Trim_Metal_Nu", faire, 2.2, ["Metal014 (ambientCG)", "rust_coarse_01"], "métal nu : galva, zinc, laiton ; léger oxyde blanc, propre : la rouille est une matière à part ; teinte libre", bord_mm=2.0, metal=True)


def lisse():
    """Aluminium laqué, PVC, plastique : surface lisse salie par la poussière, rayures fines, jaunissement. Teinte libre."""
    p, d1 = Tuile("Anc_Aluminium", 6, 0.08), Tuile("painted_plaster_wall", 2, 0.4)
    l = p.t.c @ LUM
    p.t.c = np.repeat((np.clip(l / np.median(l), 0.85, 1.1) * 0.70)[..., None], 3, -1).astype(F)
    q = d1.t.c @ LUM
    sale = lisser(q / q.mean(), 5.0)
    d1.t.m = np.clip((1.04 - sale) * 5, 0, 1).astype(F)

    def faire(H, g, bord):
        B = _aid(H, g)
        k, s = p.prendre(H, g + 1), d1.prendre(H, g + 2)
        zone, fin, ray, cou = B(260, 3, 4, 0.6), B(14, 4, 5, 0.72), B(4, 5, 3, 0.7, 60.0), B(9, 6, 4, 0.6, 0.12)
        rayure = pas(0.76, 0.88, ray) * pas(0.45, 0.75, B(340, 7))
        crasse = np.zeros_like(k.h)                                       # base propre : la crasse vient des masques de la pièce
        ton = np.array([0.42, 0.37, 0.30], F)
        k.c = k.c * (0.95 + 0.10 * zone)[..., None] * (1 - 0.10 * rayure[..., None])
        k.c = k.c * (1 - crasse[..., None]) + k.c * ton * 1.35 * crasse[..., None]
        k.p, k.m = 1 - 0.30 * crasse, np.zeros_like(k.h)
        k.n = joindre(k.n, adoucir(s.n, 0.25))
        k.r = np.clip(0.34 + 0.12 * (fin - 0.5) + 0.20 * (zone - 0.5) + 0.38 * crasse + 0.12 * rayure, 0.2, 0.85)
        return _oc(k, 0.5)
    feuille("Trim_Lisse", faire, 2.6, ["Plastic013A (ambientCG)", "painted_plaster_wall"], "aluminium laqué, PVC et plastique : fines rayures, propre : la crasse est une matière à part ; teinte libre", bord_mm=4.0, irregul=0.05, metal=False)


def bois_brut():
    """Bois jamais repeint, grisé par le soleil et le sel : palettes, bancs, cageots, treilles."""
    a, b = sans_joints(Tuile("weathered_planks", 2, 2.0, tourne=1)), Tuile("Wood086", 4, 1.6)
    j = np.clip((a.t.c[..., 0] - a.t.c[..., 2] - 0.10) / 0.14, 0, 1)[..., None]                # éclats jaunes trop reconnaissables : ramenés au gris du bois
    a.t.c = a.t.c * (1 - 0.88 * j) + np.median(a.t.c, axis=(0, 1)) * (0.75 + 0.5 * np.clip(a.t.c @ LUM, 0, 1))[..., None] * 0.88 * j
    a.t.moyenne((142, 126, 106))
    b.t.moyenne((134, 121, 104))

    def faire(H, g, bord):
        B = _aid(H, g)
        k, q = a.prendre(H, g + 1), b.prendre(H, g + 2)
        z, fin, fil = pas(0.40, 0.60, B(200, 3, 4, 0.6, 3.0)), B(24, 5, 5, 0.7, 2.0), B(12, 4, 4, 0.7, 9.0)
        s = Couche(*[getattr(k, c) * (1 - (z[..., None] if getattr(k, c).ndim == 3 else z)) + getattr(q, c) * (z[..., None] if getattr(k, c).ndim == 3 else z) for c in CH])
        s.m, s.p = np.zeros_like(s.h), np.zeros_like(s.h)
        use = np.clip(bord * pas(0.35, 0.7, fil), 0, 1)
        s.c = s.c * (0.88 + 0.24 * B(150, 6))[..., None] * (1 + 0.18 * use[..., None])
        s.r = np.clip(0.86 + (s.r - s.r.mean()) * 0.6 + 0.08 * (fin - 0.5), 0.62, 0.97)
        _oc(s)
        s.c = s.c * (0.72 + 0.28 * s.o)[..., None]
        return s
    feuille("Trim_Bois_Brut", faire, 4.0, ["weathered_planks", "Wood086"], "bois brut grisé, fendu, arêtes émoussées", metal=False)


def _mineral(nom, base, dessous, cible, cible2, note, rayon, bord_mm, part, rug=0.86, peint=True, prof=2.0, k1=2, casse=6.0, joints=0.0, eclats=1.0, veines=1.0, doux=1.0):
    a, m = Tuile(base, k1, prof), Tuile(dessous, 2, 3.0)
    a.t.moyenne(cible)
    m.t.moyenne(cible2)

    def faire(H, g, bord):
        B = _aid(H, g)
        k, b = a.prendre(H, g + 1), m.prendre(H, g + 2)
        zone, gros, fin = B(260, 3, 4, 0.6), B(46, 4, 5, 0.66), B(12, 5, 5, 0.72)
        b.h = b.h + (gros - 0.5) * 3.0
        b.n = joindre(b.n, normale_de(np.pad((gros - 0.5) * 3.0, ((2, 2), (0, 0)), "edge"), PX, 0.8)[2:-2])
        b.r, b.m, b.p = np.clip(0.93 + (fin - 0.5) * 0.08, 0.8, 0.98), np.zeros_like(k.h), np.zeros_like(k.h)
        if doux != 1.0:                                                   # enduit taloché, pierre polie : le grain du scan est presque effacé
            k.n = adoucir(k.n, doux)
        k.m, k.p = np.zeros_like(k.h), np.ones_like(k.h) * (1.0 if peint else 0.0)
        # éclats sur les arêtes et quelques plaques, jamais partout
        mas = np.zeros_like(k.h)                                          # base propre : ni éclat ni crasse, ils viennent de la matière d'usure à part
        voile = pas(0.45, 0.85, B(120, 6, 6, 0.7)) * (0.08 if doux < 0.5 else 0.14)
        if veines != 1.0:                                                 # marbre : les veines du scan, plus franches
            mo = np.array([lisser(np.pad(k.c[..., q], ((40, 40), (0, 0)), "edge"), 40)[40:-40] for q in range(3)]).transpose(1, 2, 0)
            k.c = np.clip(mo + (k.c - mo) * veines - 0.05 * np.clip(mo.mean() - k.c, 0, 1) * veines, 0.05, 0.95).astype(F)
        if peint:                                                         # base propre : la photo a des milliers de petits points bruns (saleté du mur d'origine) ; on garde le fond, les points partent
            flou = lambda c, r: np.stack([lisser(np.pad(c[..., q], ((40, 40), (0, 0)), "reflect"), r)[40:-40] for q in range(3)], -1)
            fond = flou(k.c, 12)
            k.c = np.clip(fond + np.clip(k.c - fond, -0.012, 0.05), 0.02, 0.98).astype(F)
        k.c = k.c * (0.92 + 0.14 * zone)[..., None] * (1 - voile[..., None] * np.array([0.10, 0.13, 0.18], F))
        k.r = np.clip(rug + (k.r - k.r.mean()) * 0.8 + 0.12 * (fin - 0.5) + (0.22 if peint else 0.18) * (zone - 0.5), 0.12, 0.97)      # peinture encore satinée par endroits, farineuse ailleurs
        s, _ = melanger(b, k, mas * eclats, casse, PX, nettete=0.8, ombre=0.16)
        _oc(s)
        s.c = s.c * (0.78 + 0.22 * s.o)[..., None]
        return s
    feuille(nom, faire, rayon, [base, dessous], note, irregul=0.12 if doux < 0.5 else 0.35, bord_mm=bord_mm, metal=False)


def enduit():
    _mineral("Trim_Enduit", "painted_plaster_wall", "brushed_concrete", (222, 219, 211), (172, 162, 146), "moulures et encadrements d'enduit peint : arêtes ébréchées, mortier dessous ; teinte libre", 7.0, 9.0, 0.05, rug=0.58, casse=2.5, prof=0.35, eclats=0.0, doux=0.34)      # peinte : les éclats viennent tous des plaques communes, relief et couleur vont ensemble


def beton():
    _mineral("Trim_Beton", "concrete_floor_worn_001", "chipped_concrete", (166, 160, 150), (142, 133, 121), "béton et ciment : arêtes cassées, granulats", 7.0, 14.0, 0.012, rug=0.86, peint=False, casse=4.0, prof=2.0, eclats=0.55)


def pierre():
    _mineral("Trim_Pierre", "brushed_concrete", "coral_stone_wall", (196, 180, 152), (178, 160, 132), "pierre calcaire taillée, arêtes rongées par le sel", 8.0, 16.0, 0.09, rug=0.84, peint=False, casse=5.0, prof=2.0)


def marbre():
    _mineral("Trim_Marbre", "Anc_Marble_White", "brushed_concrete", (206, 203, 197), (186, 180, 170), "marbre de seuil et d'appui : poli, arêtes usées, taches", 4.0, 6.0, 0.02, rug=0.22, peint=False, casse=0.5, prof=0.12, eclats=0.0, veines=2.6, doux=0.30)


if __name__ == "__main__":
    for f in (sys.argv[1:] or ["bois_peint", "bois_verni", "metal_peint"]):
        t = time.time()
        globals()[f]()
        print(f, round(time.time() - t), "s", flush=True)
