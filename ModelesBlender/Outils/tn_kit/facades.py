"""Éléments de façade : encadrements, claustras, avancées, placages.

Conventions :
  - Encadrements / frontons / panneaux de faïence : pivot = coin bas-gauche de l'OUVERTURE
    sur la face extérieure du mur (même ancre que les fenêtres et portes). Ils sont plaqués
    sur le mur (y <= 0) et n'empiètent jamais sur l'ouverture ni sur l'appui de fenêtre.
  - Modules (claustra, avancée) : mêmes conventions que les murs (le long de +X, face
    extérieure en y = 0, extérieur vers -Y, pivot en bas à gauche).
"""
import math

from .core import H, OPENINGS, arc_points

SILL_Z = -0.04   # dessous de l'appui livré avec les fenêtres


def _bottom(oid):
    return SILL_Z if OPENINGS[oid]["sill"] > 0 else 0.0


# --------------------------------------------------------------------------- #
# Encadrements
# --------------------------------------------------------------------------- #
def surround_flat(mb, oid, b=0.15, p=0.03, mat="TN_Plaster_Trim"):
    o = OPENINGS[oid]
    w, h, z0 = o["w"], o["h"], _bottom(oid)
    mb.box((-b, -p, z0), (0, 0, h), mat)
    mb.box((w, -p, z0), (w + b, 0, h), mat)
    mb.box((-b, -p, h), (w + b, 0, h + b), mat)
    return dict(overhang_x=b, overhang_top=b)


def surround_keystone(mb, oid):
    """Encadrement à crossettes (oreilles) et clé de voûte : années 60-80."""
    o = OPENINGS[oid]
    w, h, z0 = o["w"], o["h"], _bottom(oid)
    b, p, m = 0.14, 0.035, "TN_Plaster_Trim"
    mb.box((-b, -p, z0), (0, 0, h), m)
    mb.box((w, -p, z0), (w + b, 0, h), m)
    mb.box((-b - 0.06, -p, h - 0.12), (w + b + 0.06, 0, h + b), m)        # linteau à crossettes
    mb.box((-b - 0.08, -p - 0.02, h + b), (w + b + 0.08, 0, h + b + 0.05), m)  # larmier
    kw0, kw1, kh = 0.11, 0.17, 0.26                                         # clé trapézoïdale
    c = w / 2
    mb.prism([(c - kw0, h - 0.06), (c + kw0, h - 0.06), (c + kw1, h - 0.06 + kh), (c - kw1, h - 0.06 + kh)],
             -p - 0.03, 0.0, "TN_Stone")
    return dict(overhang_x=b + 0.08, overhang_top=b + 0.05 + 0.15)


def surround_stone(mb, oid):
    """Encadrement en pierre de taille, harpes alternées (blocs longs / courts)."""
    o = OPENINGS[oid]
    w, h, z0 = o["w"], o["h"], _bottom(oid)
    s, p, j = "TN_Stone", 0.045, 0.012
    z, k = z0, 0
    while z < h - 0.05:
        zz = min(z + 0.3, h)
        bw = 0.3 if k % 2 == 0 else 0.2
        mb.box((-bw, -p, z + j / 2), (0, 0, zz - j / 2), s)
        mb.box((w, -p, z + j / 2), (w + bw, 0, zz - j / 2), s)
        z, k = zz, k + 1
    # linteau appareillé : voussoirs + clé saillante
    n = max(3, round((w + 0.4) / 0.35))
    x0, x1 = -0.2, w + 0.2
    for i in range(n):
        a, c = x0 + (x1 - x0) * i / n, x0 + (x1 - x0) * (i + 1) / n
        key = i == n // 2
        mb.box((a + j / 2, -p - (0.025 if key else 0), h + j / 2),
               (c - j / 2, 0, h + (0.36 if key else 0.3)), s)
    return dict(overhang_x=0.3, overhang_top=0.36)


def surround_arched(mb, oid):
    """Fenêtre rectangulaire coiffée d'un arc en plein cintre décoratif (tympan enduit)."""
    o = OPENINGS[oid]
    w, h, z0 = o["w"], o["h"], _bottom(oid)
    b, p, m = 0.12, 0.035, "TN_Plaster_Trim"
    mb.box((-b, -p, z0), (0, 0, h), m)
    mb.box((w, -p, z0), (w + b, 0, h), m)
    mb.box((-b, -p, h), (w + b, 0, h + 0.08), m)                     # imposte
    r = w / 2
    cx, cz = w / 2, h + 0.08
    tymp = [(cx, cz)] + arc_points(cx, cz, r, 0, 180, 16)
    mb.prism(tymp, -0.012, 0.0, "TN_Tile_Deco")                       # tympan en faïence
    ring = arc_points(cx, cz, r + b / 2, 0, 180, 16)
    for a, c in zip(ring, ring[1:]):
        mb.beam((a[0], -p / 2, a[1]), (c[0], -p / 2, c[1]), b, p, m)
    return dict(overhang_x=b, overhang_top=0.08 + r + b)


def hood_sloped(mb, oid):
    """Casquette béton inclinée au-dessus d'une fenêtre (protection solaire)."""
    o = OPENINGS[oid]
    w, h = o["w"], o["h"]
    d, x0, x1 = 0.45, -0.2, w + 0.2
    zb = h + 0.15
    mb.prism([(0.0, zb), (-d, zb), (-d, zb + 0.07), (0.0, zb + 0.2)], x0, x1, "TN_Plaster_Trim", plane="YZ")
    mb.box((x0, -d, zb - 0.04), (x1, -d + 0.03, zb), "TN_Plaster_Trim")  # goutte d'eau
    for x in (x0 + 0.04, x1 - 0.12):                                   # consoles
        mb.prism([(0.0, zb - 0.25), (0.0, zb), (-0.3, zb)], x, x + 0.08, "TN_Plaster_Trim", plane="YZ")
    return dict(overhang_x=0.2, overhang_top=0.35, depth=d)


def tile_panel(mb, oid):
    """Encadrement de porte en faïence (zellige), bordé de pierre : entrée traditionnelle."""
    o = OPENINGS[oid]
    w, h = o["w"], o["h"]
    b, t = 0.28, "TN_Tile_Deco"
    mb.box((-b, -0.012, 0.25), (0, 0, h), t)
    mb.box((w, -0.012, 0.25), (w + b, 0, h), t)
    mb.box((-b, -0.012, h), (w + b, 0, h + b), t)
    mb.box((-b - 0.06, -0.04, 0), (0, 0, 0.25), "TN_Stone")          # plinthes
    mb.box((w, -0.04, 0), (w + b + 0.06, 0, 0.25), "TN_Stone")
    for x0, x1, z0, z1 in ((-b - 0.06, -b, 0.25, h + b), (w + b, w + b + 0.06, 0.25, h + b),
                           (-b - 0.06, w + b + 0.06, h + b, h + b + 0.06)):
        mb.box((x0, -0.03, z0), (x1, 0, z1), "TN_Stone")
    return dict(overhang_x=b + 0.06, overhang_top=b + 0.06)


def pediment(mb, oid):
    """Fronton triangulaire sur pilastres, au-dessus d'une porte d'entrée."""
    o = OPENINGS[oid]
    w, h = o["w"], o["h"]
    m, p = "TN_Plaster_Trim", 0.06
    for x0 in (-0.22, w + 0.02):
        mb.box((x0 - 0.02, -p - 0.02, 0), (x0 + 0.22, 0, 0.2), m)      # bases
        mb.box((x0, -p, 0.2), (x0 + 0.2, 0, h), m)                     # pilastres
        mb.box((x0 - 0.02, -p - 0.02, h - 0.1), (x0 + 0.22, 0, h), m)  # chapiteaux
    mb.box((-0.3, -p - 0.03, h), (w + 0.3, 0, h + 0.14), m)           # entablement
    x0, x1, zt = -0.36, w + 0.36, h + 0.14
    mb.prism([(x0, zt), (x1, zt), ((x0 + x1) / 2, zt + 0.42)], -p - 0.05, 0.0, m)
    return dict(overhang_x=0.36, overhang_top=0.56)


def surround_box(mb, oid):
    """Cadre saillant en caisson (années 50-70) : joues, linteau et allège débordant de 25 cm."""
    o = OPENINGS[oid]
    w, h, z0 = o["w"], o["h"], _bottom(oid)
    b, D, m = 0.12, 0.25, "TN_Plaster_Trim"
    zb = z0 - 0.12
    mb.box((-b, -D, zb), (0, 0, h + b), m)                           # joues
    mb.box((w, -D, zb), (w + b, 0, h + b), m)
    mb.box((0, -D, h), (w, 0, h + b), m)                             # linteau
    mb.box((0, -D, zb), (w, 0, z0), m)                               # tablette basse
    return dict(overhang_x=b, overhang_top=b, depth=D, note="not combinable with an external roller box")


def eyebrow_curved(mb, oid):
    """Sourcil et menton en demi-ellipse (vu en plan) au-dessus et sous la fenêtre."""
    o = OPENINGS[oid]
    w, h, z0 = o["w"], o["h"], _bottom(oid)
    m, R, D, n = "TN_Plaster_Trim", w / 2 + 0.15, 0.22, 12
    cx = w / 2
    poly = [(cx, 0.0)] + [(cx + R * math.cos(math.pi * i / n), -D * math.sin(math.pi * i / n)) for i in range(n + 1)]
    mb.prism(poly, h + 0.12, h + 0.2, m, plane="XY")                 # sourcil
    poly2 = [(cx, 0.0)] + [(cx + (R - 0.08) * math.cos(math.pi * i / n), -(D - 0.08) * math.sin(math.pi * i / n))
                            for i in range(n + 1)]
    mb.prism(poly2, z0 - 0.08, z0, m, plane="XY")                    # menton sous l'appui
    return dict(overhang_x=0.15, overhang_top=0.2, depth=D)


SURROUNDS = [
    ("Surround_Flat", surround_flat, ["WN", "WM", "WL", "PF"], ["trim", "surround", "simple"]),
    ("Surround_Keystone", surround_keystone, ["WM", "PF"], ["trim", "surround", "keystone", "decorative"]),
    ("Surround_Stone", surround_stone, ["WM", "D1"], ["trim", "surround", "stone", "traditional"]),
    ("Surround_Arched", surround_arched, ["WN", "WM"], ["trim", "surround", "arched", "tile"]),
    ("Hood_Sloped", hood_sloped, ["WM", "WL"], ["trim", "hood", "casquette", "sun_shade"]),
    ("TilePanel", tile_panel, ["D1", "D2"], ["trim", "tile", "zellige", "entrance", "traditional"]),
    ("Pediment", pediment, ["D1"], ["trim", "pediment", "classic", "entrance"]),
    ("Surround_Box", surround_box, ["WN", "WM", "WL"], ["surround", "box", "caisson", "modern", "projecting"]),
    ("Eyebrow_Curved", eyebrow_curved, ["WN", "WM"], ["trim", "eyebrow", "curved", "sourcil", "modern"]),
]


# --------------------------------------------------------------------------- #
# Modules de façade
# --------------------------------------------------------------------------- #
def claustra(mb, pattern):
    """Panneau de claustra pleine hauteur (cage d'escalier), 1 m de large, 15 cm."""
    W, t, z0, z1 = 1.0, 0.15, 0.5, 2.7
    holes = []
    if pattern == "Square":
        n, s = 4, 0.17
        g = (W - 0.2 - n * s) / (n - 1)
        rows = int((z1 - z0 + g) / (s + g))
        for r in range(rows):
            for c in range(n):
                holes.append((0.1 + c * (s + g), z0 + r * (s + g), s, s))
    else:  # Slots : fentes verticales décalées (appareillage)
        sw, sh, g = 0.07, 0.3, 0.06
        r, z = 0, z0
        while z + sh <= z1 + 1e-6:
            off = 0.0 if r % 2 == 0 else (sw + g) / 2
            x = 0.12 + off
            while x + sw <= W - 0.12 + 1e-6:
                holes.append((x, z, sw, sh))
                x += sw + g
            z += sh + g
            r += 1
    za, zb = z0 - 0.03, z1 + 0.08                                      # bandes pleines d'un seul bloc en bas et en haut ; joints cachés sous les appuis
    mb.box((0, 0, 0), (W, t, za), "TN_Concrete")
    mb.box((0, 0, zb), (W, t, H), "TN_Concrete")
    mb.wall(W, [(x, z - za, a, b) for x, z, a, b in holes], mat="TN_Concrete", h=zb - za, t=t, y0=0.0, z0=za)
    mb.box((-0.02, -0.03, z0 - 0.06), (W + 0.02, 0.0, z0), "TN_Plaster_Trim")   # appui
    mb.box((-0.02, -0.03, z1 + 0.05), (W + 0.02, 0.0, z1 + 0.11), "TN_Plaster_Trim")


def projecting_bay(mb):
    """Avancée fermée en encorbellement (balcon fermé), 3 m, saillie 0.8 m, sur un étage."""
    W, D, t = 3.0, 0.8, 0.2
    o = OPENINGS["WL"]
    hx = (W - o["w"]) / 2
    mb.wall(W, [(hx, o["sill"], o["w"], o["h"])], mat="TN_WallPaint", h=H - 0.2, t=t, y0=-D, z0=0.2)
    mb.box((0, -D + t, 0.2), (t, 0, H), "TN_WallPaint")               # joues latérales
    mb.box((W - t, -D + t, 0.2), (W, 0, H), "TN_WallPaint")
    mb.box((-0.05, -D - 0.05, 0.0), (W + 0.05, 0, 0.2), "TN_Plaster_Trim")   # dalle basse
    mb.box((-0.08, -D - 0.1, H), (W + 0.08, 0, H + 0.15), "TN_Plaster_Trim")  # corniche
    a, b, za, zb = hx, hx + o["w"], 0.2 + o["sill"], 0.2 + o["sill"] + o["h"]
    for p, q in (((a - 0.12, za), (a, zb)), ((b, za), (b + 0.12, zb)), ((a - 0.12, zb), (b + 0.12, zb + 0.12))):      # encadrement et appui de la baie
        mb.box((p[0], -D - 0.03, p[1]), (q[0], -D, q[1]), "TN_Plaster_Trim")
    mb.box((a - 0.18, -D - 0.09, za - 0.06), (b + 0.18, -D, za), "TN_Plaster_Trim")
    for x in (0.25, W - 0.45):                                         # consoles sous la dalle
        mb.prism([(0.0, -0.6), (0.0, 0.0), (-D + 0.05, 0.0)], x, x + 0.2, "TN_Plaster_Trim", plane="YZ")
    return [dict(name="Opening0_WL", type="opening", pos=(hx, -D, 0.2 + o["sill"]),
                 props=dict(opening="WL", kind="window"))]


def pilaster(mb):
    """Pilastre plat d'étage avec base et chapiteau (rythme de façade)."""
    m = "TN_Plaster_Trim"
    mb.box((-0.03, -0.08, 0), (0.43, 0, 0.3), m)
    mb.box((0, -0.05, 0.3), (0.4, 0, H - 0.25), m)
    mb.box((-0.03, -0.08, H - 0.25), (0.43, 0, H - 0.12), m)
    mb.box((-0.06, -0.11, H - 0.12), (0.46, 0, H), m)


def plinth_stone(mb):
    """Soubassement plaqué en moellons de pierre (0.9 m), 3 m, joints en creux."""
    mb.box((0, -0.064, 0.0), (3.0, 0, 0.9), "TN_Stone_Rubble")          # vrais moellons photographiés, avec leur relief
    mb.box((0, -0.07, 0.9), (3.0, 0, 0.95), "TN_Plaster_Trim")         # couvertine


# --------------------------------------------------------------------------- #
# Ajouts d'après les photos de référence (immeubles de Tunis)
# --------------------------------------------------------------------------- #
def brise_soleil(mb, kind):
    """Brise-soleil devant une baie : module 1 m x 3 m (étage), lames en avancée de 0.4 m.
    Horizontal : joues + lames inclinées ; Vertical : ailettes verticales + traverses."""
    W, D, m = 1.0, 0.4, "TN_Concrete"
    if kind == "Horizontal":
        for x0 in (0.0, W - 0.08):
            mb.box((x0, -D, 0.0), (x0 + 0.08, 0.0, H), m)
        z = 0.3
        while z < H - 0.15:
            mb.prism([(-D + 0.02, z), (-0.02, z + 0.12), (-0.02, z + 0.16), (-D + 0.02, z + 0.04)],
                     0.08, W - 0.08, m, plane="YZ", lod_max=1)
            z += 0.2
        mb.box((0.08, -D * 0.6, 0.3), (W - 0.08, -D * 0.6 + 0.05, H - 0.15), m, lod_min=2)
    else:
        mb.box((0.0, -D, 0.0), (W, 0.0, 0.1), m)
        mb.box((0.0, -D, H - 0.12), (W, 0.0, H), m)
        for i in range(5):
            x = 0.02 + i * (W - 0.1) / 4
            mb.box((x, -D, 0.1), (x + 0.06, -0.05, H - 0.12), m, lod_max=1)
        mb.box((0.02, -D * 0.6, 0.1), (W - 0.02, -D * 0.6 + 0.05, H - 0.12), m, lod_min=2)


def medallion(mb, D, vent=False):
    """Médaillon circulaire en relief (bague moulurée) ; vent=True : oculus de ventilation grillagé."""
    m, r, b, p = "TN_Plaster_Trim", D / 2, 0.07 if D > 0.6 else 0.05, 0.03
    ring = arc_points(0.0, r + b / 2, r, 0, 360, 24)
    for a, c in zip(ring, ring[1:]):
        mb.beam((a[0], -p / 2, a[1]), (c[0], -p / 2, c[1]), b, p, m)
    if vent:
        cz = r + b / 2
        mb.prism([(0.0, cz)] + arc_points(0.0, cz, r, 0, 360, 16)[:-1], -0.004, 0.0, "TN_Interior")
        for i in range(-3, 4):
            x = i * r / 4
            hz = math.sqrt(max(r * r - x * x, 0.0))
            mb.box((x - 0.006, -0.02, cz - hz), (x + 0.006, -0.004, cz + hz), "TN_Metal_Dark")


def portico_pier(mb):
    """Refend vertical en saillie (portique) : 0.3 m x 0.9 m sur un étage, empilable."""
    mb.box((0.0, -0.9, 0.0), (0.3, 0.0, H), "TN_WallPaint")


def portico_top(mb):
    """Poutre haute de portique reliant deux refends (3 m d'entraxe, même saillie)."""
    mb.box((0.0, -0.9, 0.0), (3.0, 0.0, 0.3), "TN_WallPaint")
    mb.box((0.0, -0.92, -0.04), (3.0, -0.88, 0.0), "TN_Plaster_Trim")    # goutte d'eau


def console_carved(mb, D, Hc, wc=0.18):
    """Console de balcon moulurée (immeubles coloniaux) : profil en quart d'ellipse, volute basse,
    tablette haute. Pivot = haut, au nu du mur, au milieu de la console (sous la dalle)."""
    m, n = "TN_Plaster_Trim", 9
    t, b = 0.045 + 0.20 * Hc, 0.085                                       # tête carrée, puis le corps se creuse et s'affine jusqu'au mur (photos)
    a = D - 0.035
    prof = [(0.0, 0.0), (-D, 0.0), (-D, -t + 0.02), (-a, -t)]
    dos = [(-a + (a - b) * math.sin(math.pi / 2 * i / n), -t - (Hc - t) * (1 - math.cos(math.pi / 2 * i / n)) - 0.10 * Hc * math.sin(math.pi * i / n) * (1 - i / n)) for i in range(1, n + 1)]
    prof += dos
    if mb.lod < 2:                                                        # côte saillante au milieu du corps, enroulements en relief sur les deux joues : une vraie console sculptée
        from .aides import volute
        q = min(0.052, 0.42 * t)
        cy, cz = -D + q + 0.022, -0.05 - q - 0.006
        with mb.at(rz=90):
            mb.ruban([(-a - 0.004, -t - 0.004)] + dos[:-1], 0.026, m, y=0.0, d=0.40 * wc)
            for s in (-1, 1):
                y = s * (wc / 2 + 0.002)
                bas = volute(-0.09, -Hc + 0.06, 0.046, -1, 1.3, 100, 14, 0.22)
                haut = volute(cy, cz, q, 1, 1.3, -80, 14, 0.22)
                milieu = [(p[0] + 0.030, p[1] + 0.034) for p in dos[1:-2]]
                mb.ruban(haut[::-1] + milieu + bas, 0.013, m, y=y, d=0.018)
        G_ = [(-a, -t)] + dos                                             # feuille d'acanthe couchée sur le devant : nervure, lobes, pointe qui se relève
        N_ = min(len(G_) - 1, 7)
        R_ = []
        for i in range(N_ + 1):
            u = i / N_
            lw = wc * (0.40 + 0.07 * math.cos(u * math.pi * 5)) * (1 - u ** 3 * 0.85)
            py, pz = G_[i]
            s_ = 0.004 + 0.016 * u ** 4
            R_.append([(k * lw, py - s_ - 0.012 * (1 - abs(k)) - 0.007 * abs(math.sin(k * math.pi * 2)), pz - 0.004) for k in (-1, -0.75, -0.5, -0.25, 0, 0.25, 0.5, 0.75, 1)])
        mb.grid(R_, m, thick=0.010)
    prof += [(0.0, -Hc)]
    mb.prism(prof, -wc / 2, wc / 2, m, plane="YZ")
    mb.box((-wc / 2 - 0.02, -D - 0.03, -0.05), (wc / 2 + 0.02, 0.0, 0.0), m)          # tablette
    mb.cyl((-wc / 2 - 0.01, -0.09, -Hc + 0.06), (wc / 2 + 0.01, -0.09, -Hc + 0.06), 0.06, m, seg=12)   # volute
    mb.box((-wc / 2 - 0.012, -D - 0.012, -t + 0.004), (wc / 2 + 0.012, -D + 0.10, -t + 0.034), m)      # listel sous la tête
    mb.box((-wc / 2 + 0.03, -0.04, -Hc - 0.06), (wc / 2 - 0.03, 0.0, -Hc + 0.02), m)   # goutte


def rustication(mb, W):
    """Refends horizontaux de rez-de-chaussée : assises enduites de 0.3 m, joints creux de 2 cm."""
    m = "TN_Plaster_Trim"
    mb.box((0, -0.01, 0), (W, 0, H), "TN_WallPaint")
    z = 0.0
    while z < H - 1e-6:
        mb.box((0, -0.035, z + 0.01), (W, -0.01, min(H, z + 0.29)), m)
        z += 0.3


def column(mb, kind, Hc):
    """Colonne isolée (pivot = centre de la base) : Round = fût cylindrique galbé à base et chapiteau,
    Square = pilotis carré, Doric = colonne coloniale à cannelures simplifiées (16 pans)."""
    m = "TN_Plaster_Trim"
    if kind == "Square":
        mb.box((-0.15, -0.15, 0), (0.15, 0.15, Hc), "TN_WallPaint")
        mb.box((-0.17, -0.17, 0), (0.17, 0.17, 0.1), m)
        return
    r = 0.14
    mb.box((-0.2, -0.2, 0), (0.2, 0.2, 0.08), m)                               # plinthe
    mb.box((-0.21, -0.21, Hc - 0.07), (0.21, 0.21, Hc), m)                     # abaque
    prof = [(0.18, 0.08), (0.18, 0.12), (0.155, 0.16), (r, 0.2), (r * 1.04, Hc * 0.35),
            (r * 0.9, Hc - 0.24), (r * 0.9, Hc - 0.2), (0.15, Hc - 0.16), (0.19, Hc - 0.09), (0.19, Hc - 0.07)]
    if kind == "Doric":                                                        # vingt cannelures creusées à arêtes vives, entre base et chapiteau tournés
        mb.lathe(prof[:4], m, seg=28, cap0=False, cap1=False)
        mb.lathe(prof[5:], m, seg=28, cap0=False, cap1=False)
        rows = []
        for q, z, c in ((r, 0.2, 0.0), (r * 1.01, 0.26, 1.0), (r * 1.04, Hc * 0.35, 1.0), (r * 0.91, Hc - 0.30, 1.0), (r * 0.9, Hc - 0.24, 0.0)):
            rows.append([((q - 0.016 * c * (k % 2)) * math.cos(math.pi * k / 20), (q - 0.016 * c * (k % 2)) * math.sin(math.pi * k / 20), z) for k in range(41)])
        mb.grid(rows, m, smooth=False)
        return
    mb.lathe(prof, m, seg=28, cap0=False, cap1=False)


def build(kit):
    for style, fn, oids, tags in SURROUNDS:
        for oid in oids:
            from .core import MB
            mb = MB()
            o = OPENINGS[oid]
            extra = fn(mb, oid) or {}
            meta = dict(style=style, opening=oid, w=o["w"], h=o["h"], placement="opening_anchor")
            meta.update(extra)
            kit.add("Facades", f"{style}_{oid}", mb, tags=tags + [f"opening_{oid}"], meta=meta)
    from .core import MB
    for pat in ("Square", "Slots"):
        mb = MB()
        claustra(mb, pat)
        kit.add("Facades", f"Claustra_{pat}_W100", mb, tags=["claustra", "stairwell", "perforated", "module"],
                meta=dict(width=1.0, height=H, thickness=0.15, replaces="wall module W100"))
    mb = MB()
    anchors = projecting_bay(mb)
    kit.add("Facades", "Bay_Projecting_W300", mb, tags=["bay", "projecting", "encorbellement", "upper"],
            meta=dict(width=3.0, depth=0.8, placement="against wall face, upper floors"), anchors=anchors)
    mb = MB()
    pilaster(mb)
    kit.add("Facades", "Pilaster_Flat_H300", mb, tags=["pilaster", "rhythm", "trim"],
            meta=dict(width=0.4, height=H))
    mb = MB()
    plinth_stone(mb)
    kit.add("Facades", "Plinth_StoneRubble_W300", mb, tags=["plinth", "stone", "ground_only", "cladding"],
            meta=dict(width=3.0, height=0.95))
    # --- ajouts d'après les photos de référence ---
    for kind in ("Horizontal", "Vertical"):
        mb = MB()
        brise_soleil(mb, kind)
        kit.add("Facades", f"BriseSoleil_{kind}_W100", mb, tags=["brise_soleil", "sun_shade", "modern", "module"],
                meta=dict(width=1.0, height=H, depth=0.4, placement="in front of a window, wall face y = 0"))
    for name, D, vent in (("Medallion_Ring_D100", 1.0, False), ("Medallion_Ring_D060", 0.6, False),
                          ("Oculus_Vent_D040", 0.4, True)):
        mb = MB()
        medallion(mb, D, vent)
        kit.add("Facades", name, mb, tags=["trim", "medallion", "round", "oculus" if vent else "decorative"],
                meta=dict(diameter=D, pivot="bottom centre, on wall face"))
    mb = MB()
    portico_pier(mb)
    kit.add("Facades", "Portico_Pier_H300", mb, tags=["portico", "fin", "refend", "modern", "stackable"],
            meta=dict(width=0.3, depth=0.9, height=H))
    mb = MB()
    portico_top(mb)
    kit.add("Facades", "Portico_Top_W300", mb, tags=["portico", "beam", "modern"],
            meta=dict(width=3.0, depth=0.9, height=0.3, placement="on top of two Portico_Pier, 3 m apart (outer)"))
    for size, D, Hc in (("S", 0.25, 0.4), ("L", 0.4, 0.6)):
        mb = MB()
        console_carved(mb, D, Hc)
        kit.add("Facades", f"Console_Carved_{size}", mb, tags=["console", "corbel", "colonial", "balcony"],
                meta=dict(depth=D, height=Hc, width=0.18, pivot="top, wall face, centre"))
    for W in (1.0, 3.0):
        mb = MB()
        rustication(mb, W)
        kit.add("Facades", f"Rustication_W{round(W * 100)}", mb, tags=["rustication", "refends", "colonial",
                                                                        "ground_only", "cladding"],
                meta=dict(width=W, height=H, course=0.3))
    for kind, Hc in (("Round", 3.0), ("Doric", 3.0), ("Square", 3.0), ("Round", 2.7)):
        mb = MB()
        column(mb, kind, Hc)
        kit.add("Facades", f"Column_{kind}_H{round(Hc * 100)}", mb, tags=["column", "pilotis" if kind == "Square"
                                                                          else "colonnade", kind.lower()],
                meta=dict(height=Hc, pivot="centre of base"))
