"""Balcons (dalles + ancres de garde-corps) et garde-corps en segments de 0.5 m.

Balcon : pivot = bas-gauche de la travée, au nu extérieur du mur, au niveau du plancher.
La dalle déborde vers -Y. Le dessus de dalle est à z = 0.
Les ancres 'railing' donnent le départ, la direction et la longueur de chaque côté :
Unity y répète N segments de garde-corps (N = round(L / 0.5), échelle X = L / (N * 0.5)).

Garde-corps : segment de 0.5 m le long de +X, centré sur y = 0, posé sur z = 0.
"""
import math
from .core import MB, SEG, wall_with_openings, arc_points, cm, rail_cap

SLAB = 0.15
INSET = 0.06


def rail_anchor(name, start, direction, length):
    rot = {"+X": 0.0, "-Y": -90.0, "+Y": 90.0, "-X": 180.0}[direction]
    return dict(name=name, type="railing", pos=start, rot_z=rot,
                props=dict(length=round(length, 4), dir=direction))


def slab_rect(mb, W, D, mat="TN_Concrete", thick=SLAB):
    mb.box((0, -D, -thick), (W, 0, 0), mat)
    mb.box((0.02, -D + 0.075, 0.0), (W - 0.02, 0, 0.015), "TN_Tile_Floor")
    mb.prism([(-D + 0.075, 0.0), (-D + 0.020, 0.0), (-D + 0.0155, 0.004), (-D + 0.0165, 0.010), (-D + 0.022, 0.015), (-D + 0.075, 0.015)], 0.02, W - 0.02, "TN_Marble_White", plane="YZ")      # nez de marbre arrondi au bord du carrelage


def drip_edge(mb, W, D, sides=True):
    mb.box((-0.02, -D - 0.02, -SLAB - 0.02), (W + 0.02, -D + 0.04, -SLAB + 0.03), "TN_Plaster_Trim")


def std_anchors(W, D, front=True, left=True, right=True):
    a = []
    if front:
        a.append(rail_anchor("RailFront", (INSET, -D + INSET, 0.015), "+X", W - 2 * INSET))
    if left:
        a.append(rail_anchor("RailLeft", (INSET, -0.0, 0.015), "-Y", D - INSET))
    if right:
        a.append(rail_anchor("RailRight", (W - INSET, -D + INSET, 0.015), "+Y", D - INSET))
    return a


def build_balconies(kit):
    add = lambda v, mb, tags, meta, anchors: kit.add("Balconies", v, mb, tags=tags, meta=meta, anchors=anchors)

    # 1. Dalle simple
    for W in (1.5, 3.0):
        D = 1.0
        mb = MB()
        slab_rect(mb, W, D)
        drip_edge(mb, W, D)
        add(f"Simple_W{cm(W)}_D100", mb, ["balcony", "simple"], dict(width=W, depth=D), std_anchors(W, D))

    # 2. Poutre de rive retombante
    W, D = 3.0, 1.0
    mb = MB()
    slab_rect(mb, W, D, "TN_Plaster_Trim")      # rive peinte comme la façade (photos)
    mb.box((0, -D, -0.4), (W, -D + 0.15, -SLAB), "TN_WallPaint")
    mb.box((0, -D, -0.4), (0.15, 0, -SLAB), "TN_WallPaint")
    mb.box((W - 0.15, -D, -0.4), (W, 0, -SLAB), "TN_WallPaint")
    add("EdgeBeam_W300_D100", mb, ["balcony", "concrete", "beam"], dict(width=W, depth=D), std_anchors(W, D))

    # 3. Angles coupés
    W, D, c = 3.0, 1.0, 0.36
    mb = MB()
    poly = [(0, 0), (0, -D + c), (c, -D), (W - c, -D), (W, -D + c), (W, 0)]
    mb.prism(poly, -SLAB, 0.0, "TN_Concrete", plane="XY")
    mb.prism([(x * 0.99 + 0.015, y * 0.98) for x, y in poly], 0.0, 0.015, "TN_Tile_Floor", plane="XY")
    anchors = [
        rail_anchor("RailFront", (c + 0.02, -D + INSET, 0.015), "+X", W - 2 * c - 0.04),
        rail_anchor("RailLeft", (INSET, 0.0, 0.015), "-Y", D - c - 0.02),
        rail_anchor("RailRight", (W - INSET, -D + c + 0.02, 0.015), "+Y", D - c - 0.02),
        dict(name="RailChamferL", type="railing", pos=(INSET, -D + c + 0.02, 0.015), rot_z=-45.0,
             props=dict(length=round(c * math.sqrt(2) - 0.06, 4), dir="diag")),
        dict(name="RailChamferR", type="railing", pos=(W - c - 0.02, -D + INSET, 0.015), rot_z=45.0,
             props=dict(length=round(c * math.sqrt(2) - 0.06, 4), dir="diag")),
    ]
    add("Chamfered_W300_D100", mb, ["balcony", "chamfered"], dict(width=W, depth=D), anchors)

    # 4. Arrondi (demi-lune en façade)
    W, D = 3.0, 1.2
    mb = MB()
    pts = [(0, 0)] + [(W / 2 + (W / 2) * math.cos(math.radians(a)), -0.2 - (D - 0.2) * math.sin(math.radians(a)))
                      for a in range(180, -1, -15)] + [(W, 0)]
    mb.prism(pts, -SLAB, 0.0, "TN_Concrete", plane="XY")
    add("Rounded_W300_D120", mb, ["balcony", "rounded", "decorative"], dict(width=W, depth=D, curved=True),
        [dict(name="RailCurve", type="railing_curve", pos=(W / 2, -0.2, 0.015),
              props=dict(radius_x=round(W / 2 - INSET, 3), radius_y=round(D - 0.2 - INSET, 3)))])

    # 5. Balconnet étroit
    for W in (1.5, 3.0):
        D = 0.5
        mb = MB()
        slab_rect(mb, W, D)
        drip_edge(mb, W, D)
        add(f"Narrow_W{cm(W)}_D050", mb, ["balcony", "narrow"], dict(width=W, depth=D), std_anchors(W, D))

    # 6. Profond
    W, D = 3.0, 1.5
    mb = MB()
    slab_rect(mb, W, D)
    drip_edge(mb, W, D)
    add("Deep_W300_D150", mb, ["balcony", "deep"], dict(width=W, depth=D), std_anchors(W, D))

    # 8. Sur consoles
    W, D = 3.0, 1.0
    mb = MB()
    slab_rect(mb, W, D, "TN_Plaster_Trim")      # rive peinte comme la façade (photos)
    from .facades import console_carved
    for x in (0.3, 1.5, 2.7):                                             # vraies consoles moulurées : tablette, quart d'ellipse, volute, goutte
        with mb.at(x, 0.0, -SLAB):
            console_carved(mb, D - 0.13, 0.75 - SLAB - 0.06, 0.16)      # corps creusé, tête carrée
    a = [math.pi / 2 * i / 5 for i in range(6)]
    from .neuf import moulure_main
    b = -SLAB - 0.04
    moulure_main(mb, -0.02, W + 0.02, [(-D + 0.05, b), (-D + 0.004, b)] + [(-D + 0.004 - 0.024 * math.sin(q), b + 0.026 * (1 - math.cos(q))) for q in a[1:]] + [(-D - 0.020, b + 0.036), (-D - 0.013, b + 0.038)]
             + [(-D + 0.002 - 0.015 * math.cos(q), b + 0.038 + 0.026 * math.sin(q)) for q in a[1:]] + [(-D + 0.05, b + 0.064)], "TN_Plaster_Trim")      # quart de rond, filet, cavet : une moulure tirée au gabarit
    moulure_main(mb, -0.012, W + 0.012, [(-D + 0.02, -0.037), (-D - 0.002, -0.037)] + [(-D + 0.002 - 0.014 * math.sin(2 * q), -0.0205 - 0.0165 * math.cos(2 * q)) for q in a[1:]] + [(-D + 0.02, -0.004)], "TN_Plaster_Trim")      # boudin sous le carrelage
    add("Corbels_W300_D100", mb, ["balcony", "corbels", "decorative", "traditional"], dict(width=W, depth=D),
        std_anchors(W, D))

    # 9. Joues latérales (semi-loggia), ouverte ou couverte
    for covered in (False, True):
        W, D = 3.0, 1.0
        mb = MB()
        slab_rect(mb, W, D, "TN_Plaster_Trim")      # rive peinte comme la façade (photos)
        hh = 2.85
        for x0 in (0.0, W - 0.15):
            mb.box((x0, -D, -SLAB), (x0 + 0.15, 0, hh if covered else 1.1), "TN_WallPaint")
        if covered:
            mb.box((0, -D - 0.05, hh), (W, 0, hh + 0.15), "TN_WallPaint")
        add(f"SideFins{'Covered' if covered else ''}_W300_D100", mb,
            ["balcony", "fins"] + (["covered"] if covered else []),
            dict(width=W, depth=D, covered=covered),
            [rail_anchor("RailFront", (0.15, -D + INSET, 0.015), "+X", W - 0.3)])


    # --- ajouts v0.2 ------------------------------------------------------- #
    # Balcon à muret maçonné intégré (plein ou ajouré de claustras)
    for kind in ("Solid", "Claustra"):
        W, D, t, hm = 3.0, 1.0, 0.12, 1.0
        mb = MB()
        slab_rect(mb, W, D)
        drip_edge(mb, W, D)
        holes = []
        if kind == "Claustra":
            c, nx, nz = 0.19, 4, 2                                             # trois baies garnies de vrais claustras : anneau et croix dans chaque carreau
            for i in range(3):
                x0 = (W - 3 * nx * c) / 4 * (i + 1) + i * nx * c
                holes.append((x0, 0.36, nx * c, nz * c))
                for u in range(nx):
                    for v in range(nz):
                        cx, cz, q = x0 + (u + 0.5) * c, 0.36 + (v + 0.5) * c, c * 0.5
                        for s in (-1, 1):
                            for d in (-1, 1):                                  # quatre branches, arrêtées sur l'anneau
                                mb.beam((cx + d * q * 0.52, -D + t / 2, cz + s * d * q * 0.52), (cx + d * q, -D + t / 2, cz + s * d * q), 0.070, 0.024, "TN_Plaster_Trim")
                        R = [[(cx + k * math.cos(2 * math.pi * a / 12), y, cz + k * math.sin(2 * math.pi * a / 12)) for a in range(12)] for k, y in ((q * 0.78, -D + 0.022), (q * 0.78, -D + t - 0.022), (q * 0.55, -D + t - 0.022), (q * 0.55, -D + 0.022))]
                        mb.raw([p for r in R for p in r], [((r + 1) % 4 * 12 + a, (r + 1) % 4 * 12 + (a + 1) % 12, r * 12 + (a + 1) % 12, r * 12 + a) for r in range(4) for a in range(12)], ["TN_Plaster_Trim"] * 48)
                for u in range(1, nx):                                         # joints entre les carreaux
                    mb.box((x0 + u * c - 0.008, -D + 0.028, 0.36), (x0 + u * c + 0.008, -D + t - 0.028, 0.36 + nz * c), "TN_Plaster_Trim")
                for v in range(1, nz):
                    mb.box((x0, -D + 0.028, 0.36 + v * c - 0.008), (x0 + nx * c, -D + t - 0.028, 0.36 + v * c + 0.008), "TN_Plaster_Trim")
        mb.wall(W, holes, mat="TN_WallPaint", h=hm, t=t, y0=-D)
        mb.box((0, -D + t, 0), (t, 0, hm), "TN_WallPaint")
        mb.box((W - t, -D + t, 0), (W, 0, hm), "TN_WallPaint")
        mb.box((-0.012, -D - 0.014, -0.012), (W + 0.012, -D + 0.01, 0.045), "TN_Plaster_Trim")       # bandeau : couvre le joint entre le muret et la dalle
        mb.box((-0.02, -D - 0.03, hm), (W + 0.02, -D + t + 0.02, hm + 0.06), "TN_Plaster_Trim")
        for x0 in (-0.02, W - t - 0.02):
            mb.box((x0, -D + t + 0.02, hm), (x0 + t + 0.04, 0, hm + 0.06), "TN_Plaster_Trim")
        add(f"Muret{kind}_W300_D100", mb, ["balcony", "muret", "masonry", kind.lower()],
            dict(width=W, depth=D, parapet_height=hm + 0.06, integrated_parapet=True), [])

    # Balcon en proue (avant en pointe, années 70)
    W, D, Ds = 3.0, 1.1, 0.6
    mb = MB()
    poly = [(0, 0), (0, -Ds), (W / 2, -D), (W, -Ds), (W, 0)]
    mb.prism(poly, -SLAB, 0.0, "TN_Concrete", plane="XY")
    mb.prism([(0.02, -0.0), (0.02, -Ds + 0.01), (W / 2, -D + 0.025), (W - 0.02, -Ds + 0.01), (W - 0.02, 0.0)],
             0.0, 0.015, "TN_Tile_Floor", plane="XY")
    mb.prism([(x, y * 1.0) for x, y in poly], -SLAB - 0.05, -SLAB, "TN_Plaster_Trim", plane="XY")
    p0, p1, p2 = (INSET, -Ds + 0.02), (W / 2, -D + INSET), (W - INSET, -Ds + 0.02)
    ang = math.degrees(math.atan2(p1[1] - p0[1], p1[0] - p0[0]))
    L = math.dist(p0, p1)
    anchors = [
        rail_anchor("RailLeft", (INSET, 0.0, 0.015), "-Y", Ds - 0.02),
        dict(name="RailFrontL", type="railing", pos=(p0[0], p0[1], 0.015), rot_z=round(ang, 3),
             props=dict(length=round(L, 4), dir="diag")),
        dict(name="RailFrontR", type="railing", pos=(p1[0], p1[1], 0.015), rot_z=round(-ang, 3),
             props=dict(length=round(L, 4), dir="diag")),
        rail_anchor("RailRight", (W - INSET, -Ds + 0.02, 0.015), "+Y", Ds - 0.02),
    ]
    add("Prow_W300_D110", mb, ["balcony", "prow", "angled", "seventies"], dict(width=W, depth=D), anchors)

    # Balconnets coloniaux (photos de référence) : dalle mince moulurée sur consoles sculptées
    from .facades import console_carved
    for W, D in ((1.6, 0.5), (3.0, 0.6)):
        mb = MB()
        mb.box((0, -D, -0.12), (W, 0, 0), "TN_Plaster_Trim")
        mb.box((0.02, -D + 0.02, 0.0), (W - 0.02, 0, 0.015), "TN_Tile_Floor")
        mb.box((-0.03, -D - 0.03, -0.08), (W + 0.03, 0, -0.03), "TN_Plaster_Trim")     # moulure de rive
        mb.box((0.04, -D + 0.04, -0.18), (W - 0.04, 0, -0.12), "TN_Plaster_Trim")      # retombée moulurée
        xs = (0.2, W - 0.2) if W < 2 else (0.25, W / 2, W - 0.25)
        for x in xs:
            with mb.at(x, 0.0, -0.18):
                console_carved(mb, D - 0.08, 0.45)
        add(f"Balconette_W{cm(W)}_D{cm(D)}", mb, ["balcony", "balconette", "colonial", "consoles"],
            dict(width=W, depth=D, suggested_railing="Bombe or Scrolls"), std_anchors(W, D))

# --------------------------------------------------------------------------- #
# Garde-corps (phase 5) : STRUCTURE séparée du REMPLISSAGE
#   structure  : main courante, lisses haute et basse, muret, couvertine, socle
#   remplissage: barreaux, tubes, motifs, vitrage, claustra, balustres
# Les barreaux et motifs métalliques sont SUBDIVISÉS sur leur longueur (rod / tube, ~10 cm) :
# ils peuvent être pliés ou déformés sans être refaits.
# Segment de 0.5 m le long de +X, centré sur y = 0, posé sur z = 0. Les trois versions
# (Structure, Infill, et Seg050 = les deux fusionnés) ont le même pivot et se superposent exactement.
# --------------------------------------------------------------------------- #
RH = 1.0
MD, MG = "TN_Metal_Dark", "TN_Metal_Galva"


def rail_vertical(S, I, L=SEG):
    rail_cap(S, 0, L, 0.0, RH - 0.05, RH, 0.04, MD)
    S.box((0, -0.012, 0.08), (L, 0.012, 0.11), MD)
    for i in range(5):
        x = (i + 0.5) * L / 5
        I.rod((x, 0, 0.0), (x, 0, RH - 0.05), 0.016, 0.016, MD)


def rail_horizontal(S, I, L=SEG):
    S.box((0, -0.02, 0), (0.04, 0.02, RH), MG)
    S.tube((0, 0, RH - 0.02), (L, 0, RH - 0.02), 0.024, MG, seg=10)
    for z in (0.15, 0.3, 0.45, 0.6, 0.75):
        I.tube((0.04, 0, z), (L, 0, z), 0.01, MG, seg=8)


def rail_decorative(S, I, L=SEG):
    rail_cap(S, 0, L, 0.0, RH - 0.05, RH, 0.05, MD)
    S.box((0, -0.012, 0.0), (L, 0.012, 0.05), MD)
    for z in (0.3, 0.7):
        S.box((0, -0.01, z - 0.012), (L, 0.01, z + 0.012), MD)
    for x in (0.0, L / 2):
        for dx in (0.06, 0.19):
            I.rod((x + dx, 0, 0.05), (x + dx, 0, RH - 0.05), 0.016, 0.016, MD)
    cx, cz = L / 2, 0.5
    for a, b in (((0.0, cz), (cx, 0.7)), ((cx, 0.7), (L, cz)), ((L, cz), (cx, 0.3)), ((cx, 0.3), (0.0, cz))):
        I.rod((a[0], 0, a[1]), (b[0], 0, b[1]), 0.012, 0.012, MD)
    ring = arc_points(cx, cz, 0.07, 0, 360, 10)
    I.polyline([(x, 0, z) for x, z in ring], 0.01, MD)


def rail_masonry(S, I, L=SEG):
    S.box((0, -0.075, 0), (L, 0.075, RH - 0.05), "TN_WallPaint")
    S.box((0, -0.1, RH - 0.05), (L, 0.1, RH), "TN_Plaster_Trim")


def rail_lowwall_bars(S, I, L=SEG):
    S.box((0, -0.075, 0), (L, 0.075, 0.5), "TN_WallPaint")
    S.box((0, -0.09, 0.5), (L, 0.09, 0.55), "TN_Plaster_Trim")
    rail_cap(S, 0, L, 0.0, RH - 0.04, RH, 0.04, MD)
    for i in range(4):
        x = (i + 0.5) * L / 4
        I.rod((x, 0, 0.55), (x, 0, RH - 0.04), 0.016, 0.016, MD)


def rail_glass(S, I, L=SEG):
    S.box((0, -0.03, 0), (L, 0.03, 0.08), "TN_Alu_Dark")
    S.tube((0, 0, RH - 0.025), (L, 0, RH - 0.025), 0.025, MG, seg=10)
    I.box((0.005, -0.006, 0.08), (L - 0.005, 0.006, RH - 0.06), "TN_Glass")


def rail_claustra(S, I, L=SEG):
    holes = []
    for row in range(3):
        for col in range(2):
            holes.append((0.05 + col * 0.225, 0.12 + row * 0.26, 0.175, 0.2))
    wall_with_openings(I, L, holes, mat="TN_Concrete", h=RH - 0.05, t=0.12, y0=-0.06)
    S.box((0, -0.08, RH - 0.05), (L, 0.08, RH), "TN_Plaster_Trim")


def rail_balusters(S, I, L=SEG):
    S.box((0, -0.09, 0), (L, 0.09, 0.12), "TN_Plaster_Trim")
    S.box((0, -0.1, RH - 0.1), (L, 0.1, RH), "TN_Plaster_Trim")
    prof = [(0.05, 0.0), (0.05, 0.04), (0.035, 0.06), (0.06, 0.25), (0.07, 0.35), (0.04, 0.55),
            (0.03, 0.63), (0.045, 0.66), (0.045, 0.70)]
    from .aides import souple
    prof = prof[:2] + souple(prof[2:-2], 2) + prof[-2:]                         # ventre tourné sans arête
    prof = [(q, z * (RH - 0.22) / 0.70) for q, z in prof]                  # le balustre porte la main courante, sans jour
    for x in (L / 4, 3 * L / 4):
        with I.at(x, 0, 0.12):
            I.lathe(prof, "TN_Plaster_Trim", seg=16)


def rail_diamond(S, I, L=SEG):
    """Losange en fer plat dans chaque segment, lisses haute et basse."""
    rail_cap(S, 0, L, 0.0, RH - 0.05, RH, 0.04, MD)
    S.box((0, -0.012, 0.06), (L, 0.012, 0.1), MD)
    zc, hz = (0.1 + RH - 0.05) / 2, (RH - 0.15) / 2
    pts = [(0.0, zc), (L / 2, zc + hz), (L, zc), (L / 2, zc - hz), (0.0, zc)]
    for a, b in zip(pts, pts[1:]):
        I.rod((a[0], 0, a[1]), (b[0], 0, b[1]), 0.025, 0.008, MD)
    I.rod((L / 2, 0, 0.0), (L / 2, 0, RH - 0.05), 0.016, 0.016, MD)


def rail_scrolls(S, I, L=SEG):
    """Barreaux + frise de volutes en C sous la main courante (fer forgé)."""
    rail_cap(S, 0, L, 0.0, RH - 0.05, RH, 0.05, MD)
    S.box((0, -0.01, RH - 0.25), (L, 0.01, RH - 0.23), MD)
    S.box((0, -0.012, 0.0), (L, 0.012, 0.05), MD)
    for i in range(4):
        x = (i + 0.5) * L / 4
        I.rod((x, 0, 0.05), (x, 0, RH - 0.25), 0.016, 0.016, MD)
    zc = RH - 0.14
    for i in range(4):
        c = (i + 0.5) * L / 4
        for side, (a0, a1) in ((-1, (90, 270)), (1, (-90, 90))):
            pts = [(c + side * 0.004 + (x - c) * 1.1, zc + (z - zc) * 2.0) for x, z in arc_points(c, zc, 0.045, a0, a1, 7)]      # la volute touche les deux lisses : elle porte la main courante
            I.ruban(pts, 0.010, MD, y=0.0, d=0.012)


def rail_bombe(S, I, L=SEG):
    """Garde-corps galbé (« ventre » vers la rue) en fer forgé, typique des balconnets coloniaux."""
    belly = [(0.05, 0.0), (0.22, -0.09), (0.42, -0.13), (0.62, -0.08), (0.8, -0.02), (RH - 0.05, 0.0)]
    rail_cap(S, 0, L, 0.0, RH - 0.05, RH, 0.05, MD)
    S.box((0, -0.012, 0.0), (L, 0.012, 0.05), MD)
    S.box((0, -0.14, 0.4), (L, -0.12, 0.43), MD)                      # lisse au ventre
    for i in range(4):
        x = (i + 0.5) * L / 4
        for (za, ya), (zb, yb) in zip(belly, belly[1:]):
            I.rod((x, ya, za), (x, yb, zb), 0.014, 0.014, MD)
    for i in range(2):                                                # volutes sous la main courante
        c = (i + 0.5) * L / 2
        pts = arc_points(c, RH - 0.14, 0.06, 0, 360, 10)
        I.polyline([(x, -0.005, z) for x, z in pts], 0.01, MD)


RAIL_STYLES = [
    ("VerticalBars", rail_vertical, ["metal", "bars", "typical"]),
    ("HorizontalTubes", rail_horizontal, ["metal", "tubes", "modern"]),
    ("Decorative", rail_decorative, ["metal", "decorative", "wrought"]),
    ("Masonry", rail_masonry, ["masonry", "solid", "muret"]),
    ("LowWallBars", rail_lowwall_bars, ["masonry", "metal", "mixed"]),
    ("Glass", rail_glass, ["glass", "modern"]),
    ("Claustra", rail_claustra, ["concrete", "perforated", "claustra"]),
    ("Balusters", rail_balusters, ["concrete", "balustrade", "classic"]),
    ("Diamond", rail_diamond, ["metal", "diamond", "losange", "typical"]),
    ("Scrolls", rail_scrolls, ["metal", "scrolls", "wrought", "decorative"]),
    ("Bombe", rail_bombe, ["metal", "bellied", "galbe", "wrought", "colonial"]),
]

POSTS = {
    "VerticalBars": (0.04, 1.0, "TN_Metal_Dark"),
    "HorizontalTubes": (0.05, 1.0, "TN_Metal_Galva"),
    "Decorative": (0.05, 1.04, "TN_Metal_Dark"),
    "Masonry": (0.2, 1.05, "TN_Plaster_Trim"),
    "LowWallBars": (0.2, 1.05, "TN_WallPaint"),
    "Glass": (0.05, 1.0, "TN_Alu_Dark"),
    "Claustra": (0.2, 1.05, "TN_WallPaint"),
    "Balusters": (0.22, 1.08, "TN_Plaster_Trim"),
    "Diamond": (0.04, 1.0, "TN_Metal_Dark"),
    "Scrolls": (0.05, 1.04, "TN_Metal_Dark"),
    "Bombe": (0.05, 1.04, "TN_Metal_Dark"),
}


def poteau(kit, s, h, mat):
    """Poteau partagé par tous les garde-corps de même section (la matière est donnée par post_material)."""
    nom = f"Post_{round(s * 100):02d}_H{round(h * 100)}"
    if f"RAIL_{nom}" not in kit.objects:
        mb = MB()
        mb.box((-s / 2, -s / 2, 0), (s / 2, s / 2, h), mat)
        if s > 0.1:
            mb.box((-s / 2 - 0.02, -s / 2 - 0.02, h), (s / 2 + 0.02, s / 2 + 0.02, h + 0.05), "TN_Plaster_Trim")
        kit.add("Railings", nom, mb, tags=["railing", "post"], meta=dict(height=h, size=s, role="structure"))
    return f"RAIL_{nom}"


def build_railings(kit):
    from .assembly import add_parties
    for style, fn, tags in RAIL_STYLES:
        S, I = MB(), MB()
        fn(S, I)
        meta = dict(style=style, length=SEG, height=RH, tileable=True, max_stretch=0.2)
        s, hh, mat = POSTS[style]
        add_parties(kit, "Railings", f"{style}_Seg050", S, I, tags=["railing", "segment"] + tags,
                    meta=dict(meta, post=poteau(kit, s, hh, mat), post_material=mat))


def build(kit):
    build_balconies(kit)
    build_railings(kit)
