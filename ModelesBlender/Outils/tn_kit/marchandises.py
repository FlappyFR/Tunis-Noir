"""Marchandises des étals : poissons, tas de fruits, pains, vêtements, boîtes imprimées, journaux. Les images viennent de photos libres (voir cuire_tas.py, poissons.py, images_boutique.py)."""
import json
import math
import os

from mathutils import Vector

from .aides import rnd_de

PI = math.pi
_P = {}


def _fiches():
    if not _P:
        p = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), "Matieres", "Scan_poissons", "poissons.json")
        _P.update(json.load(open(p, encoding="utf-8")))
    return _P


def poisson(mb, p, L, rz=0.0, espece=None, rx=0.0):
    """Poisson couché : contour pris sur la photo, dos bombé, nageoires découpées par l'image. Tête en x = 0."""
    F = _fiches()
    r = rnd_de(f"{p[0]:.3f}{p[1]:.3f}{L:.3f}")
    n = espece or r.choice(sorted(F))
    f = F[n]
    h = L * f["hauteur"] / f["longueur"]
    u0, v0, u1, v1 = f["uv"]
    e = h * 0.30
    N = []
    for pas in (1, 2, 4):
        I = list(range(0, 13, pas))
        V, Q, U = [], [], []
        for i in I:
            t = 0.004 + 0.992 * i / 12
            a, b = f["contour"][i]
            if i > 9:
                a, b = min(a, 0.10), max(b, 0.90)                         # queue : tout le carré, l'image la découpe
            a, b = max(0.0, a - 0.05), min(1.0, b + 0.05)
            z = e * f["epais"][i] if i < 10 else 0.004
            m = (a + b) / 2
            for q, zz in ((a, 0.0), (m * 0.55 + a * 0.45, z * 0.86), (m, z), (m * 0.55 + b * 0.45, z * 0.80), (b, 0.0)):
                V.append((t * L, (0.5 - q) * h, zz + 0.002))
                U.append((u0 + (u1 - u0) * t, v1 - (v1 - v0) * q))
        G = []
        for k in range(len(I) - 1):
            for j in range(4):
                q = (k * 5 + j, k * 5 + j + 1, k * 5 + j + 6, k * 5 + j + 5)
                Q.append(q)
                G.append([U[x] for x in q])
        N.append((V, Q, G))
    with mb.at(p[0], p[1], p[2], rz=rz, rx=rx):
        mb.image(N, "TN_Scan_poissons")


# fruit -> (matière du tas, objet seul, sa taille)
FRUITS = {"Orange": ("TN_Tas_Orange", "TN_Scan_orange", 0.074), "Tomato": ("TN_Tas_Tomate", "TN_Scan_tomate", 0.070), "Lemon": ("TN_Tas_Citron", "TN_Scan_citron", 0.060), "Pepper": ("TN_Tas_Piment", "TN_Scan_piment", 0.042), "Apple": ("TN_Tas_Pomme", "TN_Scan_pomme", 0.072),
          "Onion": ("TN_Tas_Oignon", "TN_Scan_oignon", 0.068), "Fig": ("TN_Tas_Figue", "TN_Scan_figue_mure", 0.055), "FigueViolette": ("TN_Tas_Figue", "TN_Scan_figue_violette", 0.050), "Melon": (None, "TN_Scan_melon", 0.155), "Watermelon": (None, "TN_Scan_pasteque", 0.21)}


def tas(mb, r, x0, y0, x1, y1, z, fruit, bombe=0.04, nx=5, ny=4, libres=0, fin=0, serre=False):
    """Tas de fruits : une nappe bosselée qui porte l'image d'un vrai tas, plus quelques fruits entiers posés dessus."""
    m, seul, q = FRUITS[fruit]
    plein = serre and seul                                 # cageot vu de près : de vrais fruits serrés, l'image du tas ne fait plus que le fond
    P = []
    for j in range(ny + 1):
        l = []
        for i in range(nx + 1):
            a, b = i / nx, j / ny
            d = (1 - (2 * a - 1) ** 4) * (1 - (2 * b - 1) ** 4)
            bord = i in (0, nx) or j in (0, ny)
            l.append((x0 + (x1 - x0) * a, y0 + (y1 - y0) * b, z + (0.35 if libres > 6 else 1.0) * bombe * d + (r.uniform(-0.06, 0.06) * q if not bord and libres > 6 else r.uniform(-0.18, 0.22) * q if not bord else -0.004)))      # presque à plat : une photo de fruits ne se plie pas
        P.append([(px, py, pz - 0.30 * q) for px, py, pz in l] if plein else l)
    mb.grid(P, m, **(dict(lod_max=0) if plein else {}))
    if plein:                                                              # de loin : l'image du tas à sa vraie hauteur, et quelques fruits pour le contour
        mb.grid([[(px, py, pz + 0.45 * q) for px, py, pz in l] for l in P], m, lod_min=1)
    M, haut = mb.stack[-1].copy(), {"Lemon": 1.25, "Fig": 1.25, "FigueViolette": 1.12, "Pepper": 3.1, "Onion": 0.92, "Tomato": 0.86}.get(fruit, 1.0)
    if seul:
        col = max(1, round((libres * (x1 - x0) / (y1 - y0)) ** 0.5))
        if plein:
            lx = q * (haut if fruit == "Pepper" else 1.0) * 0.96
            n1, n2 = max(2, round((x1 - x0) * 0.95 / lx)), max(2, round((y1 - y0) * 0.95 / (q * 0.90)))
            PL = [((i + 0.5 + (0.22 if j % 2 else -0.22) + r.uniform(-0.10, 0.10)) / n1, (j + 0.5 + r.uniform(-0.10, 0.10)) / n2, r.uniform(-0.06, 0.12)) for j in range(n2) for i in range(n1)]
            PL += [(r.uniform(0.18, 0.82), r.uniform(0.25, 0.75), 0.66) for _ in range(3)]      # quelques-uns posés par-dessus
            libres = len(PL)
        for k in range(libres):                                          # fruits entiers à demi enfoncés, bien répartis : ce sont eux qui font le contour du tas
            a = 0.09 + 0.82 * ((k % col) + 0.5 + r.uniform(-0.20, 0.20) + 0.25 * (1 if (k // col) % 2 else -1)) / col
            b = 0.12 + 0.76 * ((k // col) + 0.5 + r.uniform(-0.20, 0.20)) / math.ceil(libres / col)
            if plein:
                a, b, h = PL[k]
                a, b = min(0.93, max(0.07, a)), min(0.90, max(0.10, b))
            d = (1 - (2 * a - 1) ** 4) * (1 - (2 * b - 1) ** 4)
            x, y, zn = x0 + (x1 - x0) * a, y0 + (y1 - y0) * b, z + bombe * d
            s = q * (r.uniform(0.84, 1.12) if plein else r.uniform(0.90, 1.08))      # calibres mêlés
            # tomate et oignon : posés sur leur queue, on ne voit pas le creux ; piment : couché
            queue = fruit == "Tomato" and r.random() < 0.45
            rx = {"Tomato": 0 if queue else 180, "Onion": 180 * r.randint(0, 1), "Pepper": 90, "Lemon": 90}.get(fruit, 0) + r.uniform(-14, 14) * (1 if fruit in ("Pepper", "Tomato") else 2.4)
            rz = r.uniform(65, 115) if fruit == "Pepper" else r.uniform(0, 360)
            with mb.at(x, y, zn + q * (h if plein else r.uniform(0.12, 0.34)), rz=rz, rx=rx):
                inv = (M.inverted() @ mb.stack[-1]).inverted()
                sol = tuple(inv @ Vector((x, y, zn - (0.34 if not plein else 0.42 if min(a, 1 - a) < 0.20 or min(b, 1 - b) < 0.24 else 0.14) * q))), tuple(inv.to_3x3() @ Vector((0, 0, 1)))      # sous la nappe, le fruit ne se voit pas ; au milieu du tas, ses voisins cachent son bas
                loin = dict(lod_max=2 if h > 0.5 else 1 if k % 3 == 0 else 0) if plein else {}
                mb.scan(seul, (s, s * (0.80 if fruit == "Pepper" else 1.0), s * haut), centre=True, sol=None if plein and h > 0.5 else sol, fin=fin, rond={"Orange": 0.85, "Tomato": 0.35, "Apple": 0.45}.get(fruit, 0.0), **loin)
                if fruit == "Orange" and r.random() < 0.6:                # le petit bouton vert sec où tenait la queue
                    t, V = r.uniform(0, 1), [(0.0, 0.0, 0.535 * s)]
                    V += [((0.062 if i % 2 == 0 else 0.036) * s * math.cos(PI * i / 5 + t), (0.062 if i % 2 == 0 else 0.036) * s * math.sin(PI * i / 5 + t), 0.512 * s) for i in range(10)]
                    mb.raw(V, [(0, 1 + i, 1 + (i + 1) % 10) for i in range(10)], ["TN_Leaf_Core"] * 10, lod_max=0)
                if fruit == "Orange" and plein and r.random() < 0.22:     # une feuille restée accrochée, pliée le long de sa nervure
                    t, l = r.uniform(0, 6.28), r.uniform(0.60, 0.85) * s
                    f_ = lambda a, c, z_: (a * l * math.cos(t) - c * l * math.sin(t), a * l * math.sin(t) + c * l * math.cos(t), z_ * s)
                    V = [f_(0, 0, 0.53), f_(0.35, 0.17, 0.60), f_(0.35, 0, 0.555), f_(0.35, -0.17, 0.59), f_(0.72, 0.13, 0.55), f_(0.72, 0, 0.515), f_(0.72, -0.13, 0.54), f_(1.02, 0, 0.43)]
                    mb.raw(V, [(0, 2, 1), (0, 3, 2), (1, 2, 5, 4), (2, 3, 6, 5), (4, 5, 7), (5, 6, 7)], ["TN_Leaf_Core"] * 6, lod_max=0)
                if queue:                                                 # le pédoncule vert, en étoile, bouche le creux
                    V = [(0.0, 0.0, 0.43 * s)]
                    for i in range(10):
                        t, e = PI * i / 5 + r.uniform(-0.12, 0.12), (0.30 * r.uniform(0.85, 1.15) if i % 2 == 0 else 0.075) * s
                        V.append((e * math.cos(t), e * math.sin(t), (0.50 if i % 2 == 0 else 0.475) * s))
                    mb.raw(V, [(0, 1 + i, 1 + (i + 1) % 10) for i in range(10)], ["TN_Leaf_Core"] * 10, lod_max=0)


def gros_fruits(mb, r, x0, y0, x1, y1, z, fruit, rangs=2):
    """Melons ou pastèques, un par un, calés dans la caisse."""
    _, seul, q = FRUITS[fruit]
    nx, ny = max(1, round((x1 - x0) / (q * 1.02))), max(1, round((y1 - y0) / (q * 0.98)))
    if fruit == "Watermelon":                             # arrondi par défaut, et le grand axe en travers : serrées, elles traversaient les planches
        nx, ny = max(1, int((x1 - x0) / (q * 1.10))), max(1, int((y1 - y0) / (q * 1.25)))
    for k in range(rangs):
        for i in range(nx - k):
            for j in range(max(1, ny - k)):
                x = x0 + (i + 0.5 + 0.5 * k) * (x1 - x0) / nx
                y = y0 + (j + 0.5 + 0.5 * k * (ny > 1)) * (y1 - y0) / ny
                s = q * r.uniform(0.90, 1.04)
                with mb.at(x, y, z + q * (0.46 + 0.68 * k), rz=r.uniform(0, 360) if fruit == "Melon" else 180 * r.randint(0, 1) + r.uniform(-7, 7), rx=90 + r.uniform(-25, 25) * (1.0 if fruit == "Melon" else 0.4)):
                    mb.scan(seul, fin=1 if fruit == "Melon" else 0, rond=0.0 if fruit == "Melon" else 0.75, taille=(s, s, s * (1.22 if fruit == "Melon" else 1.18)), centre=True)


def pain_rond(mb, x, y, z, d, r):
    with mb.at(x, y, z, rz=r.uniform(0, 360), rx=r.uniform(-5, 5)):
        mb.scan("TN_Scan_pain", (d, d, d * 0.36))


def baguette(mb, p, L, r, rz=0.0, rx=0.0):
    with mb.at(p[0], p[1], p[2], rz=rz, rx=rx):
        n, V = 7, []
        S = [(-0.5, 0.25), (-0.44, 0.75), (-0.2, 1.0), (0.18, 1.02), (0.43, 0.8), (0.5, 0.25)]
        for t, q in S:
            V.append([(t * L, 0.034 * q * math.cos(2 * PI * a / n), 0.024 + 0.025 * q * math.sin(2 * PI * a / n)) for a in range(n + 1)])
        mb.grid(V, "TN_Croute")


def habit(mb, haut, m, r, sorte="chemise"):
    """Vêtement sur cintre, vu de profil sur le portant : épaules, corps creux qui retombe en plis, manches."""
    n = 12
    larg = {"chemise": (0.20, 0.215, 0.225), "robe": (0.17, 0.19, 0.30), "pantalon": (0.18, 0.17, 0.16)}[sorte]
    f, g = r.uniform(0, 6), r.uniform(0.8, 1.25)
    rows = []
    for t in (1.0, 0.72, 0.42, 0.12, 0.0):                                # du bas vers les épaules
        w = larg[2] * t + larg[1] * (1 - t) if t > 0.2 else larg[0] * (0.35 if t == 0.0 else 1.0)
        e = 0.012 + 0.030 * t
        z = 1.44 - haut * t - (0.05 if t == 0.12 else 0.0) * 0
        l = []
        for k in range(n + 1):
            a = 2 * PI * k / n
            pl = 0.016 * t * g * math.sin(a * 4 + f)
            l.append((e * math.sin(a) + pl * abs(math.cos(a)) * (1 if math.sin(a) >= 0 else -1), w * math.cos(a), z + 0.010 * t * math.sin(a * 3 + f) - (0.045 * abs(math.cos(a)) if t == 0.12 else 0)))
        rows.append(l)
    mb.grid(rows, m)
    if sorte == "chemise":
        for s in (-1, 1):
            q = [(0.0, s * 0.19, 1.355), (0.004, s * 0.235, 1.23), (0.010 * g, s * 0.245, 1.11)]
            V = []
            for (x, y, z), e in zip(q, (0.052, 0.050, 0.046)):
                V.append([(x + 0.016 * math.sin(2 * PI * k / 6), y + s * 0 + e * 0.75 * math.cos(2 * PI * k / 6), z) for k in range(7)])
            mb.grid(list(reversed(V)), m)
    mb.sweep([(0, 0, 1.425), (0, 0, 1.485), (0, 0.018, 1.512), (0, 0.004, 1.527)], 0.003, "TN_Metal_Galva", seg=4)


def _case(k):
    """Place de l'emballage k (0 à 15) dans l'image commune."""
    x, y = (k % 4) / 4, 1 - (k // 4 + 1) / 4
    return x + 0.004, y + 0.004, x + 0.246, y + 0.246


def boite(mb, x, y, z, w, d, h, k, rz=0.0):
    """Boîte ou paquet imprimé : la même image devant, derrière et sur les côtés."""
    u0, v0, u1, v1 = _case(k)
    V = [(-w / 2, -d / 2, 0), (w / 2, -d / 2, 0), (w / 2, d / 2, 0), (-w / 2, d / 2, 0), (-w / 2, -d / 2, h), (w / 2, -d / 2, h), (w / 2, d / 2, h), (-w / 2, d / 2, h)]
    F = [(0, 1, 5, 4), (1, 2, 6, 5), (3, 0, 4, 7), (4, 5, 6, 7)]
    c, t = min(1.0, d / w) * (u1 - u0) * 0.5, (u0 + u1) / 2
    U = [[(u0, v0), (u1, v0), (u1, v1), (u0, v1)], [(t - c, v0), (t + c, v0), (t + c, v1), (t - c, v1)], [(t - c, v0), (t + c, v0), (t + c, v1), (t - c, v1)], [(u0, v0), (u1, v0), (u1, v0 + (v1 - v0) * 0.07), (u0, v0 + (v1 - v0) * 0.07)]]
    with mb.at(x, y, z, rz=rz):
        mb.image([(V, F, U)], "TN_Scan_produits", lisse=False)


def conserve(mb, x, y, z, r, h, k, rz=0.0):
    """Boîte de conserve : étiquette imprimée tout autour, couvercle et cerclages de métal."""
    u0, v0, u1, v1 = _case(k)
    N = []
    for n in (12, 8, 6):
        V = [(r * math.sin(2 * PI * a / n), -r * math.cos(2 * PI * a / n), zz) for zz in (0.004, h - 0.004) for a in range(n + 1)]
        F = [(a, a + 1, n + 2 + a, n + 1 + a) for a in range(n)]
        g = lambda a: u0 + (u1 - u0) * abs(((2 * a / n + 0.5) % 2.0) - 1.0)      # l'image fait deux fois le tour, en miroir
        U = [[(g(a), v0), (g(a + 1), v0), (g(a + 1), v1), (g(a), v1)] for a in range(n)]
        N.append((V, F, U))
    with mb.at(x, y, z, rz=rz):
        mb.image(N, "TN_Scan_produits")
        mb.lathe([(r * 1.02, h - 0.004), (r * 1.02, h), (r * 0.94, h), (r * 0.92, h - 0.003), (0.0, h - 0.003)], "TN_Metal_Galva", seg=10, cap0=False, cap1=False)


def journal(mb, x, y, z, k, r, pile=False):
    """Journal plié : une vraie une, sans aucun mot. pile : posé à plat sur d'autres."""
    u0, v0 = (k % 2) / 2 + 0.012, 0.5 * (1 - k // 2) + 0.012
    u1, v1 = u0 + 0.476, v0 + 0.476
    w, h = 0.145, 0.235
    if pile:
        e = r.uniform(0.03, 0.08)
        mb.box((x - w - 0.004, y - h / 2 - 0.004, z), (x + w - 0.004, y + h / 2 + 0.004, z + e), "TN_Cardboard")
        V = [(x - w, y - h / 2, z + e + 0.002), (x + w, y - h / 2, z + e + 0.004), (x + w, y + h / 2, z + e + 0.002), (x - w, y + h / 2, z + e + 0.005)]
        mb.image([(V, [(0, 1, 2, 3)], [[(u0, v0 + 0.1), (u1, v0 + 0.1), (u1, v1), (u0, v1)]])], "TN_Scan_journaux", lisse=False)
        return
    n = 4                                                                 # feuille debout, un peu ventrue, coin du haut qui s'affaisse
    V, F, U = [], [], []
    for j, t in enumerate((0.0, 0.5, 1.0)):
        for i in range(n + 1):
            a = i / n
            V.append((x + (a - 0.5) * w * 1.9, y - 0.018 * math.sin(PI * a) * (1 - 0.5 * t) - 0.012 * t * r.uniform(0.6, 1.2), z + h * 1.35 * t - (0.022 * a * a if t == 1.0 else 0)))
    for j in range(2):
        for i in range(n):
            q = (j * (n + 1) + i, j * (n + 1) + i + 1, (j + 1) * (n + 1) + i + 1, (j + 1) * (n + 1) + i)
            F.append(q)
            U.append([(u0 + (u1 - u0) * a, v0 + (v1 - v0) * b) for a, b in ((i / n, j / 2), ((i + 1) / n, j / 2), ((i + 1) / n, (j + 1) / 2), (i / n, (j + 1) / 2))])
    mb.image([(V, F, U)], "TN_Scan_journaux")
    mb.box((x - w * 0.95, y - 0.006, z), (x + w * 0.95, y + 0.012, z + h * 1.30), "TN_Cardboard")
