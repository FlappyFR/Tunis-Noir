"""Devantures du deuxième relevé (docs/VARIETE_BATIMENTS.md). Aucune enseigne ni marque : bandeaux vierges."""
import math

from . import windows
from .aides import cadre, fer, rnd_de, volute
from .garages import rot_about
from .neuf import arc

PI = math.pi
D = "TN_Metal_Dark"


def _porte(asm, nom, x0, x1, z0, z1, y, mat, state, gauche=True, plein=0.35):
    """Vantail vitré de boutique, poignée tube."""
    hx = x0 if gauche else x1
    p = asm.part(nom, pivot=(hx, y, z0), motion=dict(type="hinge", axis="Z", min=0 if gauche else -95, max=95 if gauche else 0))
    cadre(p, x0, z0, x1, z1, y - 0.022, y + 0.022, 0.07, mat)
    if plein:
        p.box((x0 + 0.07, y - 0.012, z0 + 0.07), (x1 - 0.07, y + 0.012, z0 + plein), mat)
        p.box((x0 + 0.07, y - 0.020, z0 + plein), (x1 - 0.07, y + 0.020, z0 + plein + 0.05), mat)
    windows.add_glass(asm, "Glass_" + nom, x0 + 0.07, z0 + (plein + 0.05 if plein else 0.07), x1 - 0.07, z1 - 0.07, y, nom)
    x = x1 - 0.035 if gauche else x0 + 0.035
    for s in (-1, 1):
        p.sweep([(x, y + s * 0.022, 0.92), (x, y + s * 0.065, 0.94), (x, y + s * 0.065, 1.24), (x, y + s * 0.022, 1.26)], 0.010, "TN_Metal_Galva", seg=8)
    t = {"HalfOpen": 45, "Open": 88}.get(state)
    return {nom: rot_about((hx, y, 0), "Z", t if gauche else -t)} if t else {}


def d_rouge(asm, w, h, state=None):
    """Vitrine à cadre rouge : porte en retrait entre deux vitrines en biais, imposte à petits carreaux, soubassement carrelé."""
    M, zt, zb, r = "TN_Wood_Red", h - 0.52, 0.55, 0.34
    f = asm.part("ShopFront", collision=lambda: [((0, 0, 0), (w * 0.34, 0.2, h)), ((w * 0.66, 0, 0), (w, 0.2, h))])
    a, b = w * 0.32, w * 0.68                                                   # la porte est au fond, large de b - a
    cadre(f, 0, 0, w, h, 0.0, 0.10, 0.08, M, bas=False)
    f.box((0.08, 0.0, zt), (w - 0.08, 0.10, zt + 0.07), M)
    n = 6
    for i in range(1, n):
        x = 0.08 + (w - 0.16) * i / n
        f.box((x - 0.015, 0.02, zt + 0.07), (x + 0.015, 0.08, h - 0.08), M)
    windows.add_glass(asm, "Glass_T", 0.08, zt + 0.07, w - 0.08, h - 0.08, 0.06, "ShopFront")
    for s, u, v, k in (("L", 0.08, a - 0.10, a), ("R", b + 0.10, w - 0.08, b)):
        f.box((u, 0.02, 0.0), (v, 0.10, zb), "TN_Tile_White")
        f.box((u - 0.0, -0.02, zb), (v, 0.12, zb + 0.05), "TN_Marble_White")
        e = v if s == "L" else u
        f.box((e - 0.03, 0.0, zb + 0.05), (e + 0.03, 0.10, zt), M)
        windows.add_glass(asm, "Glass_" + s, min(u, v) + (0.03 if s == "R" else 0), zb + 0.05, max(u, v) - (0.03 if s == "L" else 0), zt, 0.06, "ShopFront")
        P = [(e, 0.06), (k, r)]                                                 # joue en biais vers la porte
        f.prism([(P[0][0] - 0.02, 0.06), (P[0][0] + 0.02, 0.06), (P[1][0] + 0.02, r), (P[1][0] - 0.02, r)], 0.0, zb, "TN_Tile_White", plane="XY")
        for z in (zb, zt - 0.05):
            f.prism([(P[0][0] - 0.025, 0.06), (P[0][0] + 0.025, 0.06), (P[1][0] + 0.025, r), (P[1][0] - 0.025, r)], z, z + 0.05, M, plane="XY")
        f.prism([(e - 0.003, 0.06), (e + 0.003, 0.06), (k + 0.003, r), (k - 0.003, r)], zb + 0.05, zt - 0.05, "TN_Glass", plane="XY")      # joue vitrée
        f.box((k - 0.035, r - 0.04, 0.0), (k + 0.035, r + 0.04, zt), M)
    f.box((a, r - 0.04, 2.12), (b, r + 0.04, 2.18), M)
    f.box((0.08, 0.10, zt), (w - 0.08, r + 0.04, zt + 0.02), "TN_Paint_White")  # plafond du renfoncement
    f.prism([(a - 0.10, 0.02), (b + 0.10, 0.02), (b, r + 0.04), (a, r + 0.04)], -0.02, 0.012, "TN_Tile_Cement", plane="XY")
    p = _porte(asm, "Door", a + 0.04, b - 0.04, 0.015, 2.11, r, M, state)
    return dict(leaves=1, passage=round(b - a - 0.1, 2)), dict(poses=p)


def d_sculptee(asm, w, h, state=None):
    """Boutique de bois sculpté : colonnes tournées, trois arcs festonnés, bas à étoiles, volets de comptoir."""
    M, C = "TN_Wood_Dark", "TN_Wood_Brown"
    f = asm.part("ShopFront", collision=lambda: [((0, 0, 0), (0.10, 0.2, h)), ((w - 0.10, 0, 0), (w, 0.2, h))])
    n = 3
    e = w / n
    zi, zt = 1.78, h - 0.42
    for i in range(n + 1):                                                      # colonnes : base carrée, fût tourné, chapiteau évasé
        x = min(max(i * e, 0.075), w - 0.075)
        f.box((x - 0.075, 0.0, 0.0), (x + 0.075, 0.15, 0.62), M)
        with f.at(x, 0.075, 0.62):
            f.lathe([(0.070, 0), (0.070, 0.03), (0.045, 0.06), (0.058, 0.12), (0.040, 0.18), (0.052, 0.50), (0.040, 0.86), (0.060, 0.92), (0.042, 0.97), (0.074, 1.12), (0.074, zi - 0.62)], C, seg=16, cap0=False, cap1=False)
    for i in range(n):
        a, b = max(i * e, 0.075), min((i + 1) * e, w - 0.075)
        L, cx = b - a - 0.06, (a + b) / 2
        A = arc("Segment", cx, zi + 0.10, L, 24)
        m = max(z for _, z in A)
        k = min(1.0, (zt - 0.08 - zi - 0.10) / max(1e-3, m - zi - 0.10))
        A = [(x, zi + 0.10 + (z - zi - 0.10) * k) for x, z in A]
        bas = [z - 0.028 * abs(math.sin(PI * j / 4)) for j, (_, z) in enumerate(A)]      # bord festonné : un lobe tous les quatre points
        X = [x for x, _ in A]
        f.grid([[(x, 0.065, z + (zt - z) * q) for x, z in zip(X, bas)] for q in (0.0, 0.25, 0.6, 1.0)], M, thick=0.040, smooth=False, entier=True)
        for x0, x1 in ((a, a + 0.032), (b - 0.032, b)):
            f.box((x0, 0.045, zi), (x1, 0.085, zt), M)
        fer(f, [(x, z + 0.045) for x, z in A if z < zt - 0.05], 0.018, C, y=0.040, d=0.014)
        for s in (-1, 1):
            fer(f, volute(cx + s * L * 0.40, zt - 0.10, 0.060, s, 1.3, 180 if s > 0 else 0), 0.014, C, y=0.040, d=0.012)
        if i == 1:
            continue                                                            # le passage est au milieu
        u, v = a + 0.055, b - 0.055
        f.box((u, 0.04, 0.0), (v, 0.11, 0.86), M)
        f.box((u - 0.02, -0.06, 0.86), (v + 0.02, 0.30, 0.91), C)               # tablette du comptoir
        c, z, q = (u + v) / 2, 0.44, min(0.17, (v - u) * 0.36)
        for t in (0, 45):                                                       # étoile à huit branches : deux carrés
            P = [(c + q * math.cos(math.radians(t + 90 * j)), z + q * math.sin(math.radians(t + 90 * j))) for j in range(4)]
            fer(f, P + P[:1], 0.020, C, y=0.034, d=0.014 if t else 0.018)
        f.dome((c, 0.040, z), 0.040, C, normal=(0, -1, 0), h=0.022, seg=12, steps=2)
        for g, d in (((u + 0.05, 0.10), (v - 0.05, 0.125)), ((u + 0.05, 0.755), (v - 0.05, 0.78)), ((u + 0.05, 0.125), (u + 0.075, 0.755)), ((v - 0.075, 0.125), (v - 0.05, 0.755))):
            f.box((g[0], 0.026, g[1]), (d[0], 0.040, d[1]), C)
    f.box((0, 0.0, zt), (w, 0.16, h - 0.09), M)                                 # bandeau vierge et corniche
    for i in range(round(w / 0.14)):
        x = (i + 0.5) * w / round(w / 0.14)
        f.dome((x, 0.0, zt + 0.05), 0.026, C, normal=(0, -1, 0), h=0.016, seg=8, steps=1, lod_max=1)
    f.prism([(0.16, h - 0.09), (-0.03, h - 0.09), (-0.09, h - 0.04), (-0.09, h), (0.16, h)], 0.0, w, C, plane="YZ")
    poses = {}
    a, b = e + 0.055, 2 * e - 0.055
    for s, u, v, hx in (("L", a, (a + b) / 2 - 0.003, a), ("R", (a + b) / 2 + 0.003, b, b)):      # portillon bas à deux battants
        g = asm.part(f"Leaf_{s}", pivot=(hx, 0.075, 0.12), motion=dict(type="hinge", axis="Z", min=-95, max=95, note="battant"))
        cadre(g, u, 0.12, v, 0.90, 0.055, 0.095, 0.045, C)
        k = 4
        for j in range(1, k + 1):
            x = u + (v - u) * j / (k + 1)
            g.cyl((x, 0.075, 0.165), (x, 0.075, 0.855), 0.011, M, seg=8)
        t = {"HalfOpen": 45, "Open": 90}.get(state)
        if t:
            poses[f"Leaf_{s}"] = rot_about((hx, 0.075, 0), "Z", t if s == "L" else -t)
    return dict(leaves=2, curtain="aucun"), dict(poses=poses)


def distributeur(asm, x, z0):
    """Distributeur de billets encastré : façade, écran, clavier, fentes, porte du coffre et trappe séparées (braquage)."""
    G, N = "TN_Metal_Grey", "TN_Plastic_Black"
    a = asm.part("ATM", pivot=(x, 0.0, z0))
    W, H = 0.62, 1.02
    a.rbox((x - W / 2, -0.030, z0), (x + W / 2, 0.02, z0 + H), G, r=0.030, seg=7)
    a.box((x - W / 2 + 0.03, 0.02, z0 + 0.03), (x + W / 2 - 0.03, 0.62, z0 + H - 0.03), G, lod_max=0)
    a.box((x - W / 2 + 0.05, -0.034, z0 + 0.50), (x + W / 2 - 0.05, -0.030, z0 + H - 0.06), N)
    a.prism([(-0.030, z0 + H - 0.05), (-0.150, z0 + H - 0.08), (-0.150, z0 + H - 0.06), (-0.030, z0 + H - 0.01)], x - W / 2 + 0.02, x + W / 2 - 0.02, G, plane="YZ")      # casquette
    a.box((x - 0.19, -0.038, z0 + 0.60), (x + 0.11, -0.034, z0 + 0.84), "TN_Screen_Off")
    for s in (-1, 1):
        for i in range(4):
            c = x - 0.04 + s * 0.178
            a.box((c - 0.014, -0.040, z0 + 0.625 + i * 0.052), (c + 0.014, -0.034, z0 + 0.648 + i * 0.052), "TN_Metal_Galva")
    a.box((x + 0.175, -0.044, z0 + 0.70), (x + 0.255, -0.034, z0 + 0.735), "TN_Metal_Green")      # fente de carte
    a.box((x + 0.185, -0.046, z0 + 0.714), (x + 0.245, -0.0435, z0 + 0.720), N)
    a.prism([(-0.030, z0 + 0.40), (-0.140, z0 + 0.40), (-0.140, z0 + 0.42), (-0.030, z0 + 0.48)], x - 0.24, x + 0.24, G, plane="YZ")      # tablette du clavier
    for i in range(4):
        for j in range(4):
            u, t = x - 0.075 + i * 0.044, j * 0.021
            a.box((u - 0.015, -0.126 + t, z0 + 0.428 + t * 0.55), (u + 0.015, -0.112 + t, z0 + 0.440 + t * 0.55), "TN_Metal_Galva" if i < 3 else ("TN_Paint_Red", "TN_Metal_Yellow", "TN_Metal_Green", "TN_Metal_Galva")[j], lod_max=0)
    t = asm.part("ATM_CashFlap", pivot=(x, -0.034, z0 + 0.36), parent="ATM", collision=None, motion=dict(type="hinge", axis="X", min=0, max=70, note="sortie des billets"))
    t.box((x - 0.115, -0.040, z0 + 0.315), (x + 0.115, -0.031, z0 + 0.360), N)
    d = asm.part("ATM_SafeDoor", pivot=(x - 0.25, -0.032, z0 + 0.04), parent="ATM", motion=dict(type="hinge", axis="Z", min=-110, max=0, note="porte du coffre, à forcer"))
    d.rbox((x - 0.25, -0.042, z0 + 0.04), (x + 0.25, -0.031, z0 + 0.285), G, r=0.010)
    d.cyl((x + 0.20, -0.042, z0 + 0.16), (x + 0.20, -0.048, z0 + 0.16), 0.016, "TN_Metal_Galva", seg=14)


def plaques(f, x0, x1, z0, z1, nx, nz, mat="TN_Marble_White", y=0.0):
    """Parement agrafé : plaques posées une à une, joints creux de cinq millimètres, chacune à sa profondeur."""
    r = rnd_de(f"plaques{x0:.2f}{z0:.2f}")
    f.box((x0, y + 0.018, z0), (x1, 0.18, z1), "TN_Concrete")
    dx, dz = (x1 - x0) / nx, (z1 - z0) / nz
    for i in range(nx):
        for k in range(nz):
            f.box((x0 + i * dx + (0.0025 if i else 0), y + r.uniform(0.0, 0.0025), z0 + k * dz + (0.0025 if k else 0)), (x0 + (i + 1) * dx - (0.0025 if i < nx - 1 else 0), y + 0.020, z0 + (k + 1) * dz - (0.0025 if k < nz - 1 else 0)), mat)


def d_banque(asm, w, h, state=None):
    """Banque : dalles de pierre, baies sombres étroites derrière des lames verticales, porte vitrée, distributeur."""
    A = "TN_Alu_Anodized"
    zt = h - 0.45
    x1, x2 = w * 0.36, w * 0.68                                                 # distributeur | porte | baie
    f = asm.part("ShopFront", collision=lambda: [((0, 0, 0), (x1, 0.2, h)), ((x2, 0, 0), (w, 0.2, h))])
    ax, az = x1 / 2, 0.72
    a, b, z0, z1 = ax - 0.30, ax + 0.30, az + 0.02, az + 1.0
    plaques(f, 0, a, 0, zt, 1, 5)
    plaques(f, b, x1, 0, zt, 1, 5)
    plaques(f, a, b, 0, z0, 1, 2)
    plaques(f, a, b, z1, zt, 1, 1)
    plaques(f, 0, w, zt, h - 0.045, 6, 1, y=-0.05)
    f.box((0, -0.085, h - 0.045), (w, 0.18, h), "TN_Marble_White")              # couronnement en saillie
    f.box((0, -0.062, zt), (w, -0.05, zt + 0.035), A)
    plaques(f, x2, w, 0, 0.40, 2, 1)
    plaques(f, x2, x2 + 0.10, 0.40, zt, 1, 4)
    distributeur(asm, ax, az)
    f.box((ax - 0.40, -0.20, az + 1.12), (ax + 0.40, 0.0, az + 1.15), A)        # petite marquise et sa réglette
    f.box((ax - 0.30, -0.15, az + 1.105), (ax + 0.30, -0.12, az + 1.12), "TN_Neon")
    u, v = x2 + 0.10, w
    cadre(f, u, 0.40, v, zt, 0.08, 0.13, 0.05, A)
    windows.add_glass(asm, "Glass_Bay", u + 0.05, 0.45, v - 0.05, zt - 0.05, 0.105, "ShopFront")
    n = max(3, round((v - u) / 0.16))
    for i in range(n):
        x = u + (v - u) * (i + 0.5) / n
        f.box((x - 0.012, -0.02, 0.42), (x + 0.012, 0.075, zt), A)
    cadre(f, x1, 0.0, x2, zt, 0.06, 0.14, 0.05, A, bas=False)
    f.box((x1 + 0.05, 0.06, 2.12), (x2 - 0.05, 0.14, 2.17), A)
    windows.add_glass(asm, "Glass_T", x1 + 0.05, 2.17, x2 - 0.05, zt - 0.05, 0.10, "ShopFront")
    f.box((x1, -0.10, -0.02), (x2, 0.18, 0.012), "TN_Granite")
    k = asm.part("Camera", pivot=(x1 + 0.10, -0.05, zt + 0.10), collision=None, motion=dict(type="hinge", axis="Z", min=-60, max=60))
    k.cyl((x1 + 0.10, -0.05, zt + 0.10), (x1 + 0.10, -0.11, zt + 0.10), 0.014, "TN_Plastic_White", seg=8)
    k.rbox((x1 + 0.065, -0.27, zt + 0.065), (x1 + 0.135, -0.10, zt + 0.135), "TN_Plastic_White", r=0.012)
    k.cyl((x1 + 0.10, -0.268, zt + 0.10), (x1 + 0.10, -0.282, zt + 0.10), 0.022, "TN_Plastic_Black", seg=12)
    p = _porte(asm, "Door", x1 + 0.055, x2 - 0.055, 0.015, 2.115, 0.10, A, state, plein=0)
    return dict(leaves=1, usage="banque"), dict(poses=p)


def d_carrelage_noir(asm, w, h, state=None):
    """Fermée depuis longtemps : piles de carreaux noirs à joints clairs, rideau jaune gondolé, caisson vide, carreaux tombés."""
    K = "TN_Tile_Black"
    p, zt = 0.42, h - 0.50
    f = asm.part("ShopFront", collision=lambda: [((0, 0, 0), (w, 0.2, h))])
    for a, b in ((0, p), (w - p, w)):
        f.box((a, -0.03, 0), (b, 0.18, zt), K)
    f.box((0, -0.03, zt), (w, 0.18, h), K)
    for x, z, n, m in ((0.05, 0.10, 2, 3), (w - 0.25, 0.90, 2, 2), (w * 0.62, zt + 0.10, 3, 1)):      # manques : mortier à nu
        f.box((x, -0.031, z), (x + n * 0.10, -0.0285, z + m * 0.10), "TN_Plaster_Patch")
    for i, x in enumerate((w * 0.14, w * 0.40, w * 0.66, w * 0.88)):             # pattes de l'enseigne enlevée
        f.box((x - 0.015, -0.085, zt + 0.22), (x + 0.015, -0.03, zt + 0.25), D)
    c = asm.part("Curtain", pivot=(0, 0.06, zt), motion=dict(type="slide", axis="Z", min=0, max=zt * 0.9))
    a, b = p, w - p
    L = []
    n = 21
    for i in range(n):                                                          # lames bombées, une gorge entre deux ; enfoncées en bas à gauche
        for q, d in ((0.02, 0.006), (0.18, -0.006), (0.55, -0.011), (0.92, -0.004)):
            z = 0.03 + (zt - 0.03) * (i + q) / n
            L.append([(x, 0.040 + d - 0.045 * math.exp(-(((x - (a + (b - a) * 0.38)) / 0.35) ** 2 + ((z - 0.55) / 0.32) ** 2)), z) for x in [a + (b - a) * j / 7 for j in range(8)]])
    c.grid(L, "TN_Shutter_Steel_Yellow", smooth=False, lod_max=1, entier=True)
    c.box((a, 0.054, 0.03), (b, 0.060, zt), "TN_Shutter_Steel_Yellow", lod_max=1)
    c.box((a, 0.04, 0.03), (b, 0.055, zt), "TN_Shutter_Steel_Yellow", lod_min=2)
    c.box((a, 0.015, 0.0), (b, 0.065, 0.05), D)
    for x in (a, b - 0.04):
        f.box((x, 0.01, 0), (x + 0.04, 0.09, zt), D)
    for x in (a + 0.25, b - 0.25):
        c.box((x - 0.05, -0.012, 0.055), (x + 0.05, 0.012, 0.10), "TN_Metal_Galva")
    return dict(leaves=0, curtain="rideau"), {}


DEVANTURES = [
    ("RedCorner", d_rouge, ["SH", "SW"], ["shop", "shopfront", "wood", "recessed", "glazed"]),
    ("Carved", d_sculptee, ["SH"], ["shop", "shopfront", "wood", "carved", "souvenirs", "identity"]),
    ("Bank", d_banque, ["SW"], ["shop", "bank", "atm", "robbable", "modern"]),
    ("BlackTile", d_carrelage_noir, ["SH"], ["shop", "shopfront", "closed", "tiles", "old"]),
]

