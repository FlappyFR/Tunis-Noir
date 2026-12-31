"""Fenêtres relevées sur les photos rapprochées de La Goulette (docs/VARIETE_BATIMENTS.md) : une forme par modèle, pas une couleur."""
import math

from .aides import cercle, fer, rnd_de, volute
from .neuf import arc
from .windows import FY0, FY1, add_frame, add_glass, add_sill, casement, sliding

PI = math.pi
D, BL, TRIM, MUR = "TN_Metal_Dark", "TN_Metal_White", "TN_Plaster_Trim", "TN_WallPaint"


def _cage(asm, w, h, mat, av=0.11, deb=0.05, l=0.014):
    """Cadre d'une grille en saillie : cadre, retours scellés dans le mur, lisse du milieu. Rend la pièce et le plan des fers."""
    b = asm.part("Bars")
    y = -av
    x0, x1, z0, z1 = -deb, w + deb, -deb, h + deb
    for a, c in (((x0, z0), (x1, z0 + l)), ((x0, z1 - l), (x1, z1)), ((x0, z0 + l), (x0 + l, z1 - l)), ((x1 - l, z0 + l), (x1, z1 - l))):
        b.box((a[0], y - l / 2, a[1]), (c[0], y + l / 2, c[1]), mat)
    for x in (x0, x1 - l):
        for z in (z0, (z0 + z1) / 2, z1 - l):
            b.box((x, y + l / 2, z), (x + l, 0.0, z + l), mat)
            b.box((x - 0.012, -0.004, z - 0.012), (x + l + 0.012, 0.0, z + l + 0.012), mat, lod_max=0)      # platine
    return b, y, (x0 + l, x1 - l, z0 + l, z1 - l)


def st_wave(asm, w, h):
    """Grille blanche à fers ondulés croisés, en saillie."""
    sliding(asm, w, h, 2)
    b, y, (x0, x1, z0, z1) = _cage(asm, w, h, BL)
    n = max(3, round((x1 - x0) / 0.20))
    p = (x1 - x0) / n
    m = max(3, round((z1 - z0) / 0.33))
    for i in range(n):
        for s in (-1, 1):                                                      # deux fers en opposition par travée : ils se croisent
            c = x0 + (i + 0.5) * p
            k = 6 * m
            b.sweep([(c + s * (p / 2 - 0.006) * math.cos(PI * m * q / k), y + s * 0.006, z0 + (z1 - z0) * q / k) for q in range(k + 1)], 0.006, BL, seg=5)
    for i in range(1, n):
        b.rod((x0 + i * p, y, z0), (x0 + i * p, y, z1), 0.010, 0.010, BL)
    return dict(projection=0.12)


def st_diamond(asm, w, h):
    """Grille noire en saillie : grands losanges et diagonales, fers plats."""
    casement(asm, w, h, 2)
    b, y, (x0, x1, z0, z1) = _cage(asm, w, h, D)
    n, m = max(2, round((x1 - x0) / 0.42)), 2
    px, pz = (x1 - x0) / n, (z1 - z0) / m
    for i in range(n):
        for k in range(m):
            a, c = (x0 + i * px, z0 + k * pz), (x0 + (i + 1) * px, z0 + (k + 1) * pz)
            u, v = (a[0] + c[0]) / 2, (a[1] + c[1]) / 2
            fer(b, [(a[0], a[1]), (c[0], c[1])], 0.010, D, y=y - 0.004, d=0.008)
            fer(b, [(a[0], c[1]), (c[0], a[1])], 0.010, D, y=y + 0.004, d=0.008)
            fer(b, [(u, a[1]), (c[0], v), (u, c[1]), (a[0], v), (u, a[1])], 0.010, D, y=y, d=0.008)
            b.dome((u, y - 0.008, v), 0.016, D, normal=(0, -1, 0), h=0.010, seg=8, steps=2, lod_max=1)
    for i in range(1, n):
        b.rod((x0 + i * px, y, z0), (x0 + i * px, y, z1), 0.012, 0.012, D)
    b.rod((x0, y, (z0 + z1) / 2), (x1, y, (z0 + z1) / 2), 0.012, 0.012, D)
    return dict(projection=0.12)


def _grecque(tr, x0, x1, z0, z1, y, mat):
    """Frise grecque en relief dans un bandeau horizontal."""
    e = (z1 - z0) / 7
    pas = e * 8
    n = max(1, round((x1 - x0) / pas))
    k = (x1 - x0) / (n * pas)
    for i in range(n):
        o = x0 + i * pas * k
        for a, b, c, d in ((0, 0, 1, 7), (1, 6, 6, 7), (5, 2, 6, 6), (3, 2, 5, 3), (3, 3, 4, 5), (6, 0, 8, 1), (5, 0, 6, 1)):
            tr.box((o + a * e * k, y - 0.008, z0 + b * e), (o + c * e * k, y, z0 + d * e), mat, lod_max=0)


def st_greek(asm, w, h):
    """Encadrement de pierre à frise grecque, grille de volutes symétriques."""
    casement(asm, w, h, 2, mat="TN_Wood_White")
    tr = asm.part("Trim", collision=None)
    l, S = 0.15, "TN_Stone_Cut"
    for a, c in (((-l, 0), (0, h)), ((w, 0), (w + l, h)), ((-l, h), (w + l, h + l)), ((-l, -l), (w + l, 0))):
        tr.box((a[0], -0.035, a[1]), (c[0], 0.0, c[1]), S)
    for a, c in (((-l - 0.012, h + l), (w + l + 0.012, h + l + 0.03)), ((-l - 0.012, -l - 0.035), (w + l + 0.012, -l))):
        tr.box((a[0], -0.055, a[1]), (c[0], 0.0, c[1]), S)
    _grecque(tr, 0.0, w, h + 0.035, h + 0.115, -0.035, S)
    for x in (-l, w):                                                          # carrés d'angle et tables des montants
        for z in (-l, h):
            for q in (0.030, 0.058):
                for a, c in (((q, q), (l - q, q + 0.010)), ((q, l - q - 0.010), (l - q, l - q)), ((q, q + 0.010), (q + 0.010, l - q - 0.010)), ((l - q - 0.010, q + 0.010), (l - q, l - q - 0.010))):
                    tr.box((x + a[0], -0.042, z + a[1]), (x + c[0], -0.035, z + c[1]), S, lod_max=0)
        for u in (0.030, l - 0.042):
            tr.box((x + u, -0.042, 0.03), (x + u + 0.012, -0.035, h - 0.03), S, lod_max=1)
    b = asm.part("Bars")
    y, m = 0.02, w / 2
    for x in (0.008, m, w - 0.008):
        b.rod((x, y, 0), (x, y, h), 0.014, 0.014, D)
    for z in (0.008, h - 0.008):
        b.rod((0, y, z), (w, y, z), 0.014, 0.014, D)
    q = w / 4
    for s in (-1, 1):
        c = m + s * q
        for k in (-1, 1):
            zc = h / 2 + k * h * 0.25
            for t in (-1, 1):                                                  # quatre volutes par quart, dos à dos, reliées au montant
                fer(b, volute(c + t * q * 0.46, zc + k * h * 0.10, q * 0.42, t * k, 1.35, 90 if k > 0 else -90, 12), 0.010, D, y=y, d=0.010)
                fer(b, volute(c + t * q * 0.46, zc - k * h * 0.11, q * 0.42, -t * k, 1.35, -90 if k > 0 else 90, 12), 0.010, D, y=y, d=0.010)
            fer(b, [(c, zc - h * 0.235), (c, zc + h * 0.235)], 0.010, D, y=y, d=0.010)
    b.dome((m, y - 0.007, h / 2), 0.030, D, normal=(0, -1, 0), h=0.014, seg=10, steps=2)
    return dict(overhang_x=l, overhang_top=l + 0.03)


def st_ringed(asm, w, h):
    """Haute, trois rangs de carreaux, grille blanche bombée en haut avec deux frises d'anneaux."""
    fw = 0.055
    add_sill(asm, w, "TN_Marble_White")
    fr = add_frame(asm, w, h, fw, "TN_Wood_White")
    for k in range(3):
        a, c = fw + (h - 2 * fw) * k / 3, fw + (h - 2 * fw) * (k + 1) / 3
        if k:
            fr.box((fw, FY0, a - 0.03), (w - fw, FY1, a + 0.03), "TN_Wood_White")
        add_glass(asm, f"Glass_{k + 1}", fw, a + (0.03 if k else 0), w - fw, c - (0.03 if k < 2 else 0), 0.10, "Frame")
    b = asm.part("Bars")
    y, n = 0.02, round(w / 0.105)
    for i in range(n + 1):
        x = 0.008 + (w - 0.016) * i / n
        b.rod((x, y, 0), (x, y, h - 0.14 + 0.13 * math.sin(PI * i / n)), 0.012, 0.012, BL)
    b.sweep([(0.008 + (w - 0.016) * i / 16, y, h - 0.14 + 0.13 * math.sin(PI * i / 16)) for i in range(17)], 0.008, BL, seg=6)
    for z in (0.10, 0.10 + (w - 0.016) / n + 0.012, h * 0.40, h * 0.70):
        b.box((0, y - 0.004, z - 0.010), (w, y + 0.010, z + 0.010), BL)
    for i in range(n):
        x = 0.008 + (w - 0.016) * (i + 0.5) / n
        fer(b, cercle(x, 0.10 + ((w - 0.016) / n + 0.012) / 2, (w - 0.016) / n * 0.42, 12), 0.008, BL, y=y, d=0.008)
    return {}


def st_yellow(asm, w, h):
    """Encadrement épais couleur sable et grille droite : écoles et bâtiments publics."""
    casement(asm, w, h, 2, mat="TN_Wood_Green", sill=False)
    tr = asm.part("Trim", collision=None)
    l, S = 0.24, "TN_Paint_Ochre"
    n = [(-l, -l), (w + l, -l), (w + l, h + l), (-l, h + l)]
    for q, y in ((l, -0.030), (l * 0.55, -0.050)):                              # deux ressauts
        for a, c in (((-q, 0), (0, h)), ((w, 0), (w + q, h)), ((-q, h), (w + q, h + q)), ((-q, -q), (w + q, 0))):
            tr.box((a[0], y, a[1]), (c[0], 0.0 if q == l else -0.030, c[1]), S)
    b = asm.part("Bars")
    m = round(w / 0.12)
    for i in range(1, m):
        b.rod((i * w / m, 0.02, 0), (i * w / m, 0.02, h), 0.016, 0.016, "TN_Metal_Green")
    for k in range(1, 5):
        b.box((0, 0.012, h * k / 5 - 0.009), (w, 0.032, h * k / 5 + 0.009), "TN_Metal_Green")
    return dict(overhang_x=l, overhang_top=l)


def st_teal_strip(asm, w, h):
    """Trois vantaux étroits à traverse haute, cadre d'enduit gris épais (immeubles récents)."""
    A, fw = "TN_Alu_Frame", 0.05
    add_sill(asm, w)
    fr = add_frame(asm, w, h, fw, A)
    n = 3 if w < 1.5 else 4
    zt = h * 0.70
    for i in range(n):
        a, c = fw + (w - 2 * fw) * i / n, fw + (w - 2 * fw) * (i + 1) / n
        if i:
            fr.box((a - 0.025, FY0, fw), (a + 0.025, FY1, h - fw), A)
        u, v = a + (0.025 if i else 0), c - (0.025 if i < n - 1 else 0)
        fr.box((u, FY0 + 0.002, zt - 0.022), (v, FY1 - 0.002, zt + 0.022), A)
        add_glass(asm, f"Glass_B{i + 1}", u, fw, v, zt - 0.022, 0.10, "Frame")
        add_glass(asm, f"Glass_T{i + 1}", u, zt + 0.022, v, h - fw, 0.10, "Frame")
    tr = asm.part("Trim", collision=None)
    l = 0.13
    for a, c in (((-l, 0), (0, h)), ((w, 0), (w + l, h)), ((-l, h), (w + l, h + l)), ((-l, -l), (w + l, 0))):
        tr.box((a[0], -0.045, a[1]), (c[0], 0.0, c[1]), "TN_Wall_Roughcast")
    return dict(overhang_x=l, overhang_top=l)


def st_bricked(asm, w, h):
    """Ouverture murée : briques creuses mal alignées, mortier qui déborde, linteau resté."""
    r = rnd_de(f"muree{w}{h}")
    f = asm.part("Infill")
    f.box((0, 0.075, 0), (w, 0.16, h), "TN_Concrete")                          # le mortier, en retrait
    z, k = 0.0, 0
    while z < h - 0.02:
        e = min(h - z, r.uniform(0.098, 0.112))
        x = -0.10 if k % 2 else 0.0
        while x < w:
            L = r.uniform(0.19, 0.215)
            a, c = max(0.002, x + 0.007), min(w - 0.002, x + L - 0.006)
            if c - a > 0.03:
                y = 0.050 + r.uniform(-0.010, 0.012)
                f.box((a, y, z + 0.006 + r.uniform(0, 0.004)), (c, 0.09, z + e - 0.006), "TN_Brick")
            x += L
        for _ in range(max(1, round(w * 1.6))):                                # bavures
            u = r.uniform(0.04, w - 0.06)
            f.dome((u, 0.060, z + e), r.uniform(0.012, 0.024), "TN_Concrete", normal=(0, -1, 0), h=0.012, seg=6, steps=1, lod_max=0)
        z += e
        k += 1
    asm.part("Trim", collision=None).box((-0.12, -0.012, h), (w + 0.12, 0.10, h + 0.14), "TN_Concrete")
    return dict(overhang_x=0.12, overhang_top=0.14)


def st_boarded(asm, w, h):
    """Fenêtre condamnée : vieux dormant, planches clouées de travers, noir derrière."""
    r = rnd_de(f"planches{w}{h}")
    add_sill(asm, w, "TN_Concrete")
    add_frame(asm, w, h, 0.055, "TN_Wood_Raw")
    f = asm.part("Infill")
    f.box((0.05, 0.125, 0.05), (w - 0.05, 0.13, h - 0.05), "TN_Plastic_Black")
    z = -0.02
    while z < h - 0.06:
        e = r.uniform(0.13, 0.19)
        a, c, g = -r.uniform(0.02, 0.10), w + r.uniform(0.02, 0.10), r.uniform(-3.5, 3.5)
        y = -0.024 - r.uniform(0.0, 0.004)
        with f.at(w / 2, 0, z + e / 2, ry=g):
            f.box((a - w / 2, y, -e / 2 + 0.006), (c - w / 2, 0.0, e / 2 - 0.006), "TN_Wood_Planks" if r.random() < 0.7 else "TN_Wood_Raw")
            for s in (a - w / 2 + 0.045, c - w / 2 - 0.045):
                for q in (-0.03, 0.03):
                    f.dome((s, y, q), 0.006, "TN_Rust", normal=(0, -1, 0), h=0.003, seg=6, steps=1, lod_max=0)
        z += e + (r.uniform(0.05, 0.12) if r.random() < 0.35 else 0.004)
    with f.at(w / 2, 0, h / 2, ry=-math.degrees(math.atan2(h * 0.8, w))):       # écharpe par-dessus
        q = math.hypot(w, h * 0.8) / 2
        f.box((-q, -0.052, -0.055), (q, -0.029, 0.055), "TN_Wood_Raw")
    return dict(overhang_x=0.10)


def st_empty(asm, w, h):
    """Trou sans fenêtre d'un bâtiment abandonné : tableau brut épaufré, reste de dormant, un vantail qui pend."""
    r = rnd_de(f"vide{w}{h}")
    f = asm.part("Frame", collision=None)
    M = "TN_Wood_Raw"
    f.box((0.0, FY0, 0), (0.05, FY1, h), M)
    f.box((0.05, FY0, h - 0.05), (w * 0.62, FY1, h), M)
    s = asm.part("Trim", collision=None)
    for i in range(14):                                                        # arêtes cassées : brique et mortier à nu
        c = r.randrange(3)
        q = r.uniform(0.05, 0.13)
        if c < 2:
            z = r.uniform(0.05, h - 0.15)
            x = -0.03 if c == 0 else w - 0.02
            s.box((x, -0.004, z), (x + 0.05, 0.05, z + q), "TN_Brick_Old")
        else:
            x = r.uniform(0.02, w - 0.15)
            s.box((x, -0.004, h - 0.02), (x + q, 0.05, h + 0.035), "TN_Brick_Old")
    v = asm.part("Sash_R", collision=None)
    with v.at(w - 0.05, 0.10, h * 0.94, ry=9):                                  # dernier vantail, tenu par une seule paumelle
        a, L, e = -w * 0.44, -h * 0.84, 0.045
        for p, q in (((a, L), (a + e, 0)), ((-e, L), (0, 0)), ((a + e, L), (-e, L + e)), ((a + e, -e), (-e, 0)), ((a + e, L * 0.36 - 0.012), (-e, L * 0.36 + 0.012)), ((a + e, L * 0.68 - 0.012), (-e, L * 0.68 + 0.012))):
            v.box((p[0], -0.018, p[1]), (q[0], 0.018, q[1]), M)
    return {}


def st_stair_lattice(asm, w, h):
    """Claustra losange des cages d'escalier : lames moulées croisées dans un cadre."""
    f = asm.part("Frame", collision=lambda: [((0, 0.03, 0), (w, 0.13, h))])
    l = 0.05
    for a, c in (((0, 0), (l, h)), ((w - l, 0), (w, h)), ((l, 0), (w - l, l)), ((l, h - l), (w - l, h))):
        f.box((a[0], 0.02, a[1]), (c[0], 0.14, c[1]), TRIM)
    n = max(3, round((w - 2 * l) / 0.21))
    p = (w - 2 * l) / n
    m = max(2, round((h - 2 * l) / (p * 1.35)))
    q = (h - 2 * l) / m
    for i in range(-m, n + m):                                                 # diagonales coupées au cadre
        for s in (1, -1):
            pts = []
            for k in range(0, m + 1):
                pts.append((l + (i + k) * p if s > 0 else l + (n - i - k) * p, l + k * q))
            pts = [t for t in pts if l - 1e-6 <= t[0] <= w - l + 1e-6]
            if len(pts) > 1:
                f.beam((pts[0][0], 0.08, pts[0][1]), (pts[-1][0], 0.08, pts[-1][1]), 0.080 if s > 0 else 0.076, 0.034, TRIM)
    return {}


def st_flower_panes(asm, w, h):
    """Large et basse : deux vantaux de bois turquoise, une grille à fleur devant chaque carreau."""
    M = "TN_Wood_Sky"
    casement(asm, w, h, 2, mat=M, fw=0.06, sfw=0.075)
    b = asm.part("Bars")
    y, l = 0.045, 0.14
    g = (w - 3 * l) / 2
    for i in range(2):
        x0, x1, z0, z1 = l + i * (g + l), l + i * (g + l) + g, l, h - l
        for a, c in (((x0, z0), (x1, z0 + 0.012)), ((x0, z1 - 0.012), (x1, z1)), ((x0, z0), (x0 + 0.012, z1)), ((x1 - 0.012, z0), (x1, z1))):
            b.box((a[0], y - 0.006, a[1]), (c[0], y + 0.006, c[1]), BL)
        cx, cz, R = (x0 + x1) / 2, (z0 + z1) / 2, min(x1 - x0, z1 - z0) / 2
        for k in range(8):                                                     # fleur à huit pétales
            t = 2 * PI * k / 8
            P = [(cx + R * (0.16 + 0.60 * math.sin(PI * j / 8)) * math.cos(t + 0.34 * math.sin(2 * PI * j / 8)), cz + R * (0.16 + 0.60 * math.sin(PI * j / 8)) * math.sin(t + 0.34 * math.sin(2 * PI * j / 8))) for j in range(9)]
            fer(b, P, 0.008, BL, y=y, d=0.008)
            e = min(abs((x1 - x0) / 2 / math.cos(t)) if abs(math.cos(t)) > 1e-6 else 9, abs((z1 - z0) / 2 / math.sin(t)) if abs(math.sin(t)) > 1e-6 else 9)
            fer(b, [(cx + R * 0.76 * math.cos(t), cz + R * 0.76 * math.sin(t)), (cx + e * math.cos(t), cz + e * math.sin(t))], 0.008, BL, y=y, d=0.008)
        b.dome((cx, y - 0.004, cz), R * 0.17, BL, normal=(0, -1, 0), h=0.014, seg=10, steps=2)
    for x in (l * 0.5, w - l * 0.5):
        b.box((x, y - 0.004, h / 2 - 0.008), (x + (0.08 if x < w / 2 else -0.08), y + 0.004, h / 2 + 0.008), BL)
    return {}


STYLES = [
    ("WaveGrille", st_wave, ["WM", "WL"], ["sliding", "grille", "security", "identity"], ("Intact",)),
    ("DiamondGrille", st_diamond, ["WM", "WL"], ["casement", "grille", "security"], ("Intact",)),
    ("GreekStone", st_greek, ["WM"], ["casement", "wrought", "decorative", "colonial"], ("Intact",)),
    ("Ringed", st_ringed, ["WT"], ["fixed", "barred", "wood", "colonial"], ("Intact",)),
    ("SandSurround", st_yellow, ["WN", "WM"], ["casement", "barred", "public"], ("Intact",)),
    ("GreyStrip", st_teal_strip, ["WM", "WL"], ["fixed", "aluminium", "modern"], ("Intact",)),
    ("BrickedUp", st_bricked, ["WN", "WM", "WT"], ["ruin", "blocked"], ("Intact",)),
    ("Boarded", st_boarded, ["WN", "WM"], ["ruin", "blocked", "wood"], ("Intact",)),
    ("Empty", st_empty, ["WN", "WM", "WT"], ["ruin", "open"], ("Intact",)),
    ("StairLattice", st_stair_lattice, ["WM", "WT"], ["claustra", "stairwell"], ("Intact",)),
    ("FlowerPanes", st_flower_panes, ["WM", "WL"], ["casement", "wood", "grille", "identity"], ("Intact",)),
]
