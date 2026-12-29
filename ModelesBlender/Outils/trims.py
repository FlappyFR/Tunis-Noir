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
    """Distance au bord (px), hauteur (px, négative) de l'arrondi, avec un bord légèrement cabossé."""
    y = np.arange(H, dtype=F)[:, None] - marge_px + 0.5
    cote = []
    for s, d in ((0, y), (1, w_px - y)):
        n = bruit(64, N, 60, graine + s, 5, 0.7)[32]
        n2 = bruit(64, N, 420, graine + 7 + s, 2)[32]
        d = d - np.clip((n - 0.62) * 9 * irregul * rayon_px * (0.5 + n2), 0, rayon_px * 1.8)[None, :]
        cote.append(np.clip(d, 0, 1e4))
    d = np.minimum(*cote)
    q = np.clip(rayon_px - d, 0, rayon_px)
    return d, -(rayon_px - np.sqrt(np.maximum(rayon_px ** 2 - q ** 2, 0)))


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
        ecl = k.m.copy()
        k.m, k.p = np.zeros_like(k.h), np.ones_like(k.h)
        k.h = k.h - lisser(k.h, 40) if H > 96 else k.h
        zone, fil, fin = B(150, 3, 4, 0.6, 3.5), B(14, 4, 4, 0.7, 9.0), B(26, 5, 5, 0.7, 2.0)
        # la peinture part le long du fil, d'abord sur les arêtes ; plus des deux tiers de la surface restent calmes
        mas = np.clip(ecl * pas(0.30, 0.55, zone) * 1.25 + bord * (0.20 + 1.0 * pas(0.45, 0.75, zone)) * pas(0.30, 0.65, fil) + pas(0.74, 0.92, zone * 0.72 + fil * 0.28 + 0.10 * (fin - 0.5)), 0, 1)
        k.h = k.h * 0.35 + w.h * 0.45                                     # la peinture suit le fil du bois
        k.n = joindre(adoucir(k.n, 0.8), adoucir(w.n, 0.45))
        k.r = np.clip(0.55 + 0.18 * (fin - 0.5) + 0.22 * (zone - 0.5) + 0.10 * bord, 0.36, 0.82)
        k.c = k.c * (0.92 + 0.16 * zone)[..., None]
        s, _ = melanger(w, k, mas, 0.45, PX, nettete=0.35, ombre=0.25)
        s.o = np.clip(s.o * occlusion(np.pad(s.h, ((30, 30), (0, 0)), "edge"), PX, 0.8)[30:-30], 0, 1)
        s.c = s.c * (0.72 + 0.28 * s.o)[..., None]
        return s
    feuille("Trim_Bois_Peint", faire, 2.2, ["green_rough_planks", "Wood086"], "bois peint en couches, écaillé dans le sens du fil sur bois gris ; teinte libre", metal=False)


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
        mas = np.clip(pas(0.50, 0.85, zone * 0.7 + fil * 0.3) + bord * 0.8 * pas(0.35, 0.65, fil), 0, 1)
        s, _ = melanger(w, v, mas, 0.2, PX, nettete=0.9, ombre=0.1)
        s.c = s.c * (0.86 + 0.28 * zone)[..., None]
        s.o = np.clip(s.o * occlusion(np.pad(s.h, ((30, 30), (0, 0)), "edge"), PX, 0.8)[30:-30], 0, 1)
        return s
    feuille("Trim_Bois_Verni", faire, 2.2, ["weathered_brown_planks", "stained_pine"], "bois brun, vernis parti par endroits", metal=False)


def _rouille(k=4):
    a = Tuile("rust_coarse_01", 2, 0.5)
    b = Tuile("rusty_metal_04", 2, 0.8)
    return a, b


def metal_peint():
    rou, eca = _rouille()
    pei, pic = Tuile("green_metal_rust", 4, 0.25), Tuile("rusty_metal_02", 4, 0.4)
    pl = pei.t.c @ LUM
    pei.t.c = np.repeat((np.clip(pl / np.median(pl), 0.62, 1.10) * 0.66)[..., None], 3, -1).astype(F)
    q = pic.t                                                            # vraies piqûres et petites coulures de rouille
    sat = (q.c.max(-1) - q.c.min(-1)) / (q.c.max(-1) + 1e-4)
    q.m = pas(np.percentile(sat, 60), np.percentile(sat, 93), sat)
    rou.t.moyenne((104, 65, 42))

    def faire(H, g, bord):
        B = lambda taille, gr, o=4, rug=0.55, et=1.0: bruit(max(H, 96), N, taille, g + gr, o, rug, et)[:H]
        b, e, k, q = rou.prendre(H, g + 1), eca.prendre(H, g + 2), pei.prendre(H, g + 3), pic.prendre(H, g + 7)
        zone, fin, pin = B(230, 4, 4, 0.6, 1.6), B(20, 5, 5, 0.72), B(14, 6, 2, 0.5, 4.0)
        b.c = b.c * 0.6 + e.c * 0.4
        b.n = joindre(b.n, adoucir(e.n, 0.7))
        b.h = b.h + (fin - 0.5) * 0.5
        b.r = np.clip(0.88 + (fin - 0.5) * 0.12, 0.78, 0.96)
        b.m = np.zeros_like(b.h)
        k.m, k.p = np.zeros_like(k.h), np.ones_like(k.h)
        k.h = k.h + (pin - 0.5) * 0.40                                    # couches de peinture épaisses, au pinceau
        k.n = joindre(k.n, adoucir(normale_de(np.pad((pin - 0.5) * 0.40, ((2, 2), (0, 0)), "edge"), PX, 1.0)[2:-2], 1.0))
        k.r = np.clip(0.45 + 0.20 * (zone - 0.5) + 0.18 * (fin - 0.5) + 0.08 * bord, 0.3, 0.68)
        mas = np.clip(q.m * pas(0.42, 0.78, zone) * 1.1 + bord * (0.10 + 1.0 * pas(0.50, 0.80, zone)) * pas(0.40, 0.68, fin) + pas(0.86, 0.97, zone * 0.8 + fin * 0.2), 0, 1)
        halo = np.clip(lisser(np.pad(mas, ((24, 24), (0, 0)), "edge"), 6)[24:-24] * 1.2, 0, 1) * 0.55     # la rouille tache la peinture autour
        k.c = k.c * (1 - halo[..., None] * (1 - np.array([0.80, 0.50, 0.30], F)))
        k.p = 1 - 0.55 * halo
        s, _ = melanger(b, k, mas, 0.3, PX, nettete=0.30, ombre=0.3)
        s.o = np.clip(s.o * occlusion(np.pad(s.h, ((30, 30), (0, 0)), "edge"), PX, 0.8)[30:-30], 0, 1)
        return s
    feuille("Trim_Metal_Peint", faire, 1.4, ["green_metal_rust", "rusty_metal_02", "rusty_metal_04", "rust_coarse_01"], "fer peint au pinceau en plusieurs couches, rouille aux arêtes ; teinte libre", bord_mm=2.5, metal=False)


if __name__ == "__main__":
    for f in (sys.argv[1:] or ["bois_peint", "bois_verni", "metal_peint"]):
        t = time.time()
        globals()[f]()
        print(f, round(time.time() - t), "s", flush=True)
