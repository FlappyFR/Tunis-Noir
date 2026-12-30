"""Toits-terrasses : dalles, acrotères, édicules (cage d'escalier, extensions) et équipements.

Dalle de toit : pivot coin avant-gauche, s'étend sur +X / +Y, épaisseur sous z = 0
                (z = 0 = dessus de la terrasse).
Acrotère : segment de 0.5 m le long de +X, face extérieure en y = 0, épaisseur vers +Y.
Édicule : pivot coin avant-gauche (façade avant en y = 0), posé sur z = 0.
Équipement : pivot au centre de l'emprise au sol, posé sur z = 0.
"""
import math
from mathutils import Matrix
from .core import MB, T, SEG, OPENINGS, wall_with_openings, arc_points, cm
from .windows import embed as embed_window
from .doors import embed as embed_door

RSLAB = 0.22


def build_slabs(kit):
    for W, D in ((3.0, 3.0), (3.0, 1.5), (1.5, 1.5), (3.0, 0.5), (1.5, 0.5), (0.5, 0.5), (3.0, 1.0), (1.0, 1.0)):
        mb = MB()
        mb.box((0, 0, -RSLAB), (W, D, -0.03), "TN_WallPaint")
        mb.box((0, 0, -0.03), (W, D, 0.0), "TN_Roof_Membrane")
        kit.add("RoofSlabs", f"Slab_{cm(W)}x{cm(D)}", mb, tags=["roof", "slab", "flat"],
                meta=dict(width=W, depth=D, thickness=RSLAB))
    # avaloir (évacuation EP) et dalle légèrement en pente avec forme
    mb = MB()
    mb.box((0, 0, -RSLAB), (1.0, 1.0, -0.03), "TN_WallPaint")
    mb.box((0, 0, -0.03), (1.0, 1.0, 0.0), "TN_Roof_Membrane")
    mb.box((0.4, 0.4, 0.0), (0.6, 0.6, 0.012), "TN_Metal_Dark")
    kit.add("RoofSlabs", "Slab_100x100_Drain", mb, tags=["roof", "slab", "drain"],
            meta=dict(width=1.0, depth=1.0, thickness=RSLAB))


# --- acrotères --------------------------------------------------------------- #
PT = 0.2


def para_plain(h):
    def fn(mb, L=SEG):
        mb.box((0, 0, 0), (L, PT, h), "TN_WallPaint")
        mb.box((0, -0.03, h), (L, PT + 0.02, h + 0.05), "TN_Plaster_Trim")
    return fn


def para_stepped(mb, L=SEG):
    """Acrotère à redents (créneaux) : motif décoratif courant au sud et dans les villas."""
    mb.box((0, 0, 0), (L, PT, 0.75), "TN_WallPaint")
    mb.box((0, -0.03, 0.75), (L, PT + 0.02, 0.8), "TN_Plaster_Trim")
    mb.box((0.1, 0.0, 0.8), (0.4, PT, 1.05), "TN_WallPaint")
    mb.box((0.15, 0.0, 1.05), (0.35, PT, 1.2), "TN_WallPaint")


def para_claustra(mb, L=SEG):
    mb.box((0, 0, 0), (L, PT, 0.6), "TN_WallPaint")
    holes = [(0.05, 0.08, 0.175, 0.24), (0.275, 0.08, 0.175, 0.24)]
    wall_with_openings(mb, L, holes, mat="TN_Concrete", h=0.4, t=0.12, y0=0.04, z0=0.6)
    mb.box((0, -0.02, 1.0), (L, PT + 0.02, 1.05), "TN_Plaster_Trim")


def para_rail(mb, L=SEG):
    mb.box((0, 0, 0), (L, PT, 0.45), "TN_WallPaint")
    mb.box((0, -0.02, 0.45), (L, PT + 0.02, 0.5), "TN_Plaster_Trim")
    mb.box((0, PT / 2 - 0.02, 0.5), (0.04, PT / 2 + 0.02, 1.0), "TN_Metal_Galva")
    mb.cyl((0, PT / 2, 1.0), (L, PT / 2, 1.0), 0.022, "TN_Metal_Galva", seg=8)
    mb.cyl((0, PT / 2, 0.75), (L, PT / 2, 0.75), 0.012, "TN_Metal_Galva", seg=8)


def para_cornice(mb, L=SEG):
    mb.box((0, 0, 0), (L, PT, 0.85), "TN_WallPaint")
    mb.box((0, -0.06, -0.12), (L, 0, 0.0), "TN_Plaster_Trim")
    mb.box((0, -0.1, -0.04), (L, 0, 0.0), "TN_Plaster_Trim")
    mb.box((0, -0.04, 0.85), (L, PT + 0.02, 0.92), "TN_Plaster_Trim")


def para_unfinished(mb, L=SEG):
    mb.box((0, 0, 0), (L, PT, 0.6), "TN_Brick")


def para_balustrade(mb, L=SEG):
    """Balustrade d'acrotère (immeubles coloniaux) : socle, deux balustres tournés, tablette."""
    mb.box((0, 0, 0), (L, PT, 0.2), "TN_WallPaint")
    mb.box((0, -0.02, 0.2), (L, PT + 0.02, 0.25), "TN_Plaster_Trim")
    prof = [(0.05, 0.0), (0.035, 0.04), (0.065, 0.18), (0.07, 0.24), (0.035, 0.4), (0.03, 0.44),
            (0.05, 0.47), (0.05, 0.5)]
    for x in (L / 4, 3 * L / 4):
        with mb.at(x, PT / 2, 0.25):
            mb.lathe(prof, "TN_Plaster_Trim", seg=10)
    mb.box((0, -0.03, 0.75), (L, PT + 0.03, 0.85), "TN_Plaster_Trim")


PARA_STYLES = [
    ("Low", para_plain(0.5), ["low"], 0.55),
    ("High", para_plain(1.1), ["high", "privacy"], 1.15),
    ("Stepped", para_stepped, ["decorative", "crenel", "traditional"], 1.2),
    ("Claustra", para_claustra, ["perforated", "claustra"], 1.05),
    ("Rail", para_rail, ["metal", "railing"], 1.02),
    ("Cornice", para_cornice, ["cornice", "decorative"], 0.92),
    ("Unfinished", para_unfinished, ["unfinished", "brick"], 0.6),
    ("Balustrade", para_balustrade, ["balustrade", "colonial", "decorative"], 0.85),
]


def build_parapets(kit):
    for style, fn, tags, hh in PARA_STYLES:
        mb = MB()
        fn(mb)
        kit.add("Parapets", f"{style}_Seg050", mb, tags=["parapet", "segment"] + tags,
                meta=dict(style=style, length=SEG, height=hh, thickness=PT, tileable=True))
        # pièce d'angle (pivot à l'angle extérieur, cf. convention des angles)
        mb = MB()
        hc = hh if style not in ("Stepped",) else 1.2
        mat = "TN_Brick" if style == "Unfinished" else "TN_WallPaint"
        mb.box((0, 0, 0), (PT, PT, hc), mat)
        if style != "Unfinished":
            mb.box((-0.04, -0.04, hc), (PT + 0.04, PT + 0.04, hc + 0.06), "TN_Plaster_Trim")
        kit.add("Parapets", f"{style}_Corner", mb, tags=["parapet", "corner"] + tags,
                meta=dict(style=style, height=hc))


# --- édicules ---------------------------------------------------------------- #
def room(mb, W, D, Hh, openings_front=(), openings_side=(), mat="TN_WallPaint"):
    """Petit volume fermé (murs + dalle + acrotère bas). Ouvertures : (oid, x, sill_override)."""
    def holes(lst):
        out = []
        for oid, x, *s in lst:
            o = OPENINGS[oid]
            out.append((x, s[0] if s else min(o["sill"], Hh - o["h"] - 0.2), o["w"], o["h"]))
        return out
    wall_with_openings(mb, W, holes(openings_front), mat=mat, h=Hh)
    with mb.at(W, 0, 0, rz=90):
        wall_with_openings(mb, D, holes(openings_side), mat=mat, h=Hh)
    with mb.at(W, D, 0, rz=180):
        wall_with_openings(mb, W, [], mat=mat, h=Hh)
    with mb.at(0, D, 0, rz=270):
        wall_with_openings(mb, D, [], mat=mat, h=Hh)
    mb.box((-0.05, -0.05, Hh), (W + 0.05, D + 0.05, Hh + 0.18), "TN_WallPaint")
    mb.box((-0.05, -0.05, Hh + 0.18), (W + 0.05, D + 0.05, Hh + 0.2), "TN_Roof_Membrane")
    mb.box((-0.07, -0.07, Hh + 0.18), (W + 0.07, D + 0.07, Hh + 0.3), "TN_Plaster_Trim")
    return holes(openings_front), holes(openings_side)


def build_structures(kit):
    # Cage d'escalier A : porte en façade
    mb = MB()
    W, D, Hh = 3.0, 3.0, 2.5
    (hf,), _ = room(mb, W, D, Hh, [("D1", 1.7, 0.0)])
    with mb.at(hf[0], 0, 0):
        embed_door(mb, "MetalGrille", 1.0, 2.2)
    kit.add("RoofStructures", "StairRoom_A", mb, tags=["roof", "stair_room", "access"],
            meta=dict(width=W, depth=D, height=Hh + 0.3), anchors=[
                dict(name="TopEquipment", type="roof_equipment", pos=(1.5, 1.5, Hh + 0.2))])

    # Cage d'escalier B : porte latérale, petite fenêtre, auvent béton
    mb = MB()
    W, D, Hh = 2.5, 3.5, 2.5
    hf, hs = room(mb, W, D, Hh, [("WS", 0.95, 1.5)], [("D1", 2.2, 0.0)])
    with mb.at(W, 0, 0, rz=90):
        with mb.at(hs[0][0], 0, 0):
            embed_door(mb, "SheetMetal", 1.0, 2.2)
        mb.box((hs[0][0] - 0.2, -0.6, 2.3), (hs[0][0] + 1.2, 0, 2.4), "TN_WallPaint")
    with mb.at(hf[0][0], 0, hf[0][1]):
        embed_window(mb, "Barred", 0.6, 0.6)
    kit.add("RoofStructures", "StairRoom_B", mb, tags=["roof", "stair_room", "access", "awning"],
            meta=dict(width=W, depth=D, height=Hh + 0.3), anchors=[
                dict(name="TopEquipment", type="roof_equipment", pos=(1.25, 1.75, Hh + 0.2))])

    # Extension habitable ajoutée sur le toit
    mb = MB()
    W, D, Hh = 4.5, 3.0, 2.8
    hf, hs = room(mb, W, D, Hh, [("WM", 0.5), ("PF", 2.6, 0.0)], [("WN", 1.1)])
    with mb.at(hf[0][0], 0, hf[0][1]):
        embed_window(mb, "Sliding2", 1.2, 1.3)
    with mb.at(hf[1][0], 0, 0):
        embed_window(mb, "FrenchSliding", 1.4, 2.2)
    with mb.at(W, 0, 0, rz=90):
        with mb.at(hs[0][0], 0, hs[0][1]):
            embed_window(mb, "CasementSingle", 0.8, 1.2)
    kit.add("RoofStructures", "Extension_Room", mb, tags=["roof", "extension", "habitable"],
            meta=dict(width=W, depth=D, height=Hh + 0.3))

    # Extension non finie : poteaux béton, remplissage brique, fers en attente
    mb = MB()
    W, D, Hh = 4.5, 3.0, 2.8
    wall_with_openings(mb, W, [(2.7, 0.9, 1.2, 1.3)], mat="TN_Brick", h=Hh)
    with mb.at(W, 0, 0, rz=90):
        wall_with_openings(mb, D, [], mat="TN_Brick", h=Hh)
    with mb.at(0, D, 0, rz=270):
        wall_with_openings(mb, D, [], mat="TN_Brick", h=Hh)
    with mb.at(W, D, 0, rz=180):
        wall_with_openings(mb, W, [], mat="TN_Brick", h=Hh)
    for x, y in ((0, 0), (W - 0.25, 0), (0, D - 0.25), (W - 0.25, D - 0.25), (2.1, 0)):
        mb.box((x - 0.01, y - 0.01, 0), (x + 0.26, y + 0.26, Hh + 0.2), "TN_Concrete")
        for dx, dy in ((0.06, 0.06), (0.19, 0.06), (0.06, 0.19), (0.19, 0.19)):
            mb.cyl((x + dx, y + dy, Hh + 0.2), (x + dx, y + dy, Hh + 0.9), 0.007, "TN_Metal_Dark", seg=6, smooth=False)
    mb.box((-0.01, -0.01, Hh - 0.05), (W + 0.01, D + 0.01, Hh + 0.2), "TN_Concrete")
    kit.add("RoofStructures", "Extension_Unfinished", mb, tags=["roof", "extension", "unfinished", "rebar"],
            meta=dict(width=W, depth=D, height=Hh + 0.9, min_wear=0.5))

    # Pergola métallique avec tôle ondulée (terrasse partiellement couverte)
    mb = MB()
    W, D, Hh = 3.0, 3.0, 2.3
    for x, y in ((0.05, 0.05), (W - 0.05, 0.05), (0.05, D - 0.05), (W - 0.05, D - 0.05)):
        mb.box((x - 0.04, y - 0.04, 0), (x + 0.04, y + 0.04, Hh), "TN_Metal_Dark")
    for y in (0.05, D - 0.05):
        mb.box((0, y - 0.03, Hh - 0.1), (W, y + 0.03, Hh), "TN_Metal_Dark")
    with mb.xf(Matrix.Translation((0, 0, Hh)) @ Matrix.Rotation(math.radians(-4), 4, "X")):
        mb.sheet(-0.1, W + 0.1, [(-0.1 + (D + 0.2) * i / 6, 0.012) for i in range(7)], "TN_Corrugated", stepx=0.55, thick=0.006)
    kit.add("RoofStructures", "Pergola_Corrugated", mb, tags=["roof", "pergola", "cover", "partial"],
            meta=dict(width=W, depth=D, height=Hh))

    # Pergola légère (cannisse / bois)
    mb = MB()
    for x, y in ((0.05, 0.05), (W - 0.05, 0.05), (0.05, D - 0.05), (W - 0.05, D - 0.05)):
        mb.box((x - 0.05, y - 0.05, 0), (x + 0.05, y + 0.05, Hh), "TN_Wood")
    for y in (0.05, D - 0.05):
        mb.box((-0.1, y - 0.04, Hh - 0.14), (W + 0.1, y + 0.04, Hh), "TN_Wood")
    x = 0.0
    while x <= W:
        mb.box((x, -0.15, Hh), (x + 0.05, D + 0.15, Hh + 0.06), "TN_Wood")
        x += 0.3
    kit.add("RoofStructures", "Pergola_Wood", mb, tags=["roof", "pergola", "shade"],
            meta=dict(width=W, depth=D, height=Hh + 0.06))


# --- équipements ------------------------------------------------------------- #
def build_equipment(kit):
    add = lambda v, mb, tags, meta=None: kit.add("RoofEquipment", v, mb, tags=["roof_equipment"] + tags, meta=meta or {})

    # Réservoir cylindrique horizontal sur support métallique
    mb = MB()
    for x in (-0.55, 0.55):
        for y in (-0.35, 0.35):
            mb.box((x - 0.02, y - 0.02, 0), (x + 0.02, y + 0.02, 0.45), "TN_Metal_Dark")
        mb.box((x - 0.02, -0.4, 0.4), (x + 0.02, 0.4, 0.45), "TN_Metal_Dark")
    prof = [(0.0, -0.8), (0.20, -0.79), (0.34, -0.755), (0.41, -0.70), (0.43, -0.63)]      # fonds bombés, nervures de renfort
    for i in range(4):
        z = -0.60 + i * 0.32
        prof += [(0.43, z), (0.45, z + 0.03), (0.45, z + 0.09), (0.43, z + 0.12)]
    prof += [(0.43, 0.63), (0.41, 0.70), (0.34, 0.755), (0.20, 0.79), (0.0, 0.8)]
    with mb.at(0, 0, 0.9, ry=90):
        mb.lathe(prof, "TN_Tank_Plastic", seg=30, cap0=False, cap1=False)
    for x in (-0.55, 0.55):                                                # berceaux cintrés
        mb.sweep([(x, 0.47 * math.cos(math.radians(a)), 0.9 + 0.47 * math.sin(math.radians(a))) for a in range(205, 336, 13)], 0.018, "TN_Metal_Dark", seg=6)
    mb.sweep([(0.72, 0, 0.60), (0.80, 0, 0.56), (0.80, 0, 0.48), (0.80, 0, 0.0)], 0.017, "TN_Plastic_White", seg=8)      # sortie d'eau
    mb.cyl((0.80, 0, 0.36), (0.80, 0, 0.42), 0.026, "TN_Metal_Brass", seg=8)
    mb.cyl((-0.2, 0, 1.3), (-0.2, 0, 1.40), 0.1, "TN_Tank_Plastic", seg=20)
    mb.cyl((-0.2, 0, 1.38), (-0.2, 0, 1.42), 0.115, "TN_Tank_Plastic", seg=20)
    add("WaterTank_Horizontal", mb, ["water_tank"], dict(capacity_l=1000))

    # Réservoir vertical polyéthylène nervuré
    mb = MB()
    prof = [(0.5, 0.0), (0.55, 0.05)]
    for i in range(6):
        z = 0.1 + i * 0.22
        prof += [(0.55, z), (0.58, z + 0.06), (0.58, z + 0.14), (0.55, z + 0.2)]
    prof += [(0.5, 1.45), (0.25, 1.55), (0.18, 1.58), (0.18, 1.66)]
    mb.lathe(prof, "TN_Tank_Plastic", seg=20)
    add("WaterTank_Vertical", mb, ["water_tank"], dict(capacity_l=1000))

    # Deux petits réservoirs blancs sur socle maçonné
    mb = MB()
    mb.box((-0.75, -0.4, 0), (0.75, 0.4, 0.35), "TN_WallPaint")
    for x in (-0.37, 0.37):
        with mb.at(x, 0, 0.35):
            mb.lathe([(0.33, 0), (0.352, 0.02), (0.36, 0.05), (0.36, 0.24), (0.348, 0.255), (0.348, 0.275), (0.36, 0.29), (0.36, 0.50), (0.348, 0.515), (0.348, 0.535), (0.36, 0.55), (0.36, 0.74), (0.350, 0.785), (0.318, 0.825), (0.26, 0.858), (0.135, 0.885), (0.135, 0.91), (0.148, 0.912), (0.148, 0.95)], "TN_Plastic_White", seg=26)
            mb.sweep([(0.0, -0.34, 0.06), (0.0, -0.385, 0.06), (0.0, -0.392, 0.03), (0.0, -0.392, -0.02 if x < 0 else -0.18)], 0.013, "TN_Metal_Galva", seg=8)      # sorties, pas à la même hauteur
            mb.cyl((0.0, -0.355, 0.06), (0.0, -0.375, 0.06), 0.022, "TN_Metal_Brass", seg=8)
    add("WaterTank_Pair", mb, ["water_tank", "pair"], dict(capacity_l=2 * 500))

    # Chauffe-eau solaire (thermosiphon) : capteur incliné + ballon horizontal
    mb = MB()
    ang = 35
    L = 2.0
    for x in (-0.45, 0.45):
        top = (x, 0.55, L * math.sin(math.radians(ang)) + 0.05)
        mb.beam((x, -0.55, 0.0), (x, -0.55 + L * math.cos(math.radians(ang)), L * math.sin(math.radians(ang))), 0.04, 0.03, "TN_Metal_Galva")
        mb.beam((x, -0.55 + L * math.cos(math.radians(ang)), 0.0), (x, -0.55 + L * math.cos(math.radians(ang)), L * math.sin(math.radians(ang)) + 0.15), 0.04, 0.04, "TN_Metal_Galva")
    with mb.xf(Matrix.Translation((0, -0.55, 0.05)) @ Matrix.Rotation(math.radians(ang), 4, "X")):
        mb.box((-0.5, 0.0, 0.0), (0.5, L, 0.07), "TN_Alu_Frame")
        capteur(mb, -0.5, 0.5, 0.0, L, 0.07)
    yt = -0.55 + L * math.cos(math.radians(ang)) + 0.05
    zt = L * math.sin(math.radians(ang)) + 0.38
    ballon(mb, -0.75, 0.75, yt, zt, 0.24)
    mb.sweep([(-0.62, yt - 0.05, zt - 0.20), (-0.62, yt - 0.10, zt - 0.32), (-0.52, yt - 0.10, zt - 0.36)], 0.014, "TN_Metal_Galva", seg=8)
    mb.sweep([(0.62, yt, zt - 0.20), (0.62, yt + 0.02, zt - 0.40), (0.62, yt + 0.02, 0.10), (0.62, -0.45, 0.04)], 0.012, "TN_Metal_Galva", seg=8)
    mb.cyl((-0.4, yt, zt + 0.24), (-0.4, yt, zt + 0.33), 0.02, "TN_Metal_Galva", seg=6)
    add("SolarWaterHeater", mb, ["solar", "water_heater", "typical"], dict(capacity_l=200))

    # Panneaux photovoltaïques (2) sur châssis
    mb = MB()
    with mb.xf(Matrix.Translation((0, -0.5, 0.3)) @ Matrix.Rotation(math.radians(25), 4, "X")):
        for x in (-1.05, 0.02):
            mb.box((x, 0, 0), (x + 1.03, 1.7, 0.04), "TN_Alu_Frame")
            mb.box((x + 0.02, 0.02, 0.04), (x + 1.01, 1.68, 0.045), "TN_Solar_Panel")
    for x in (-1.0, 1.0):
        mb.box((x - 0.02, -0.5, 0), (x + 0.02, -0.46, 0.3), "TN_Metal_Galva")
        mb.box((x - 0.02, 1.0, 0), (x + 0.02, 1.04, 1.02), "TN_Metal_Galva")
    add("PV_Panels", mb, ["solar", "pv", "modern"])

    # Antenne TV râteau (yagi) sur mât
    mb = MB()
    mb.box((-0.15, -0.15, 0), (0.15, 0.15, 0.05), "TN_Concrete")
    mb.cyl((0, 0, 0.05), (0, 0, 3.2), 0.02, "TN_Metal_Galva", seg=8)
    for z, L in ((2.6, 1.6), (3.1, 1.2)):
        mb.cyl((0, -L / 2, z), (0, L / 2, z), 0.012, "TN_Alu_Frame", seg=8)
        for i in range(9):
            y = -L / 2 + 0.05 + i * (L - 0.1) / 8
            w = 0.45 - i * 0.025
            mb.cyl((-w / 2, y, z), (w / 2, y, z), 0.0065, "TN_Alu_Frame", seg=5)
    for a in (0, 120, 240):
        ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
        mb.cyl((0, 0, 1.6), (1.0 * ca, 1.0 * sa, 0.02), 0.003, "TN_Metal_Dark", seg=4, smooth=False)
    add("TV_Antenna", mb, ["antenna", "tv"])

    # Parabole sur pied (toit)
    mb = MB()
    mb.box((-0.3, -0.3, 0), (0.3, 0.3, 0.06), "TN_Metal_Galva")
    mb.cyl((0, 0, 0.06), (0, 0, 0.9), 0.025, "TN_Metal_Galva", seg=8)
    dish(mb, (0, -0.05, 1.0), 0.45)
    add("Dish_Stand", mb, ["satellite", "dish"])

    # Étendoir à linge
    mb = MB()
    for x in (-1.4, 1.4):
        mb.box((x - 0.025, -0.025, 0), (x + 0.025, 0.025, 1.7), "TN_Metal_Galva")
        mb.box((x - 0.02, -0.45, 1.65), (x + 0.02, 0.45, 1.7), "TN_Metal_Galva")
    for y in (-0.4, -0.13, 0.13, 0.4):
        mb.cyl((-1.4, y, 1.66), (1.4, y, 1.66), 0.003, "TN_Plastic_White", seg=4, smooth=False)
    add("Clothesline", mb, ["laundry", "life"])

    # Fers en attente sur poteau (construction à venir)
    mb = MB()
    mb.box((-0.125, -0.125, 0), (0.125, 0.125, 0.35), "TN_Concrete")
    for dx, dy in ((-0.07, -0.07), (0.07, -0.07), (-0.07, 0.07), (0.07, 0.07)):
        mb.cyl((dx, dy, 0.35), (dx * 1.3, dy * 1.3, 1.1), 0.007, "TN_Metal_Dark", seg=6, smooth=False)
    add("RebarStub", mb, ["rebar", "unfinished", "typical"], dict(min_wear=0.3))

    # Groupe de climatisation / extracteur de toit
    mb = MB()
    mb.box((-0.5, -0.4, 0), (0.5, 0.4, 0.1), "TN_Concrete")
    mb.box((-0.44, -0.34, 0.1), (0.44, 0.34, 0.14), "TN_Metal_Dark")
    mb.rbox((-0.45, -0.35, 0.14), (0.45, 0.35, 0.8), "TN_Alu_Coffre", r=0.02, seg=2)
    for s in (-1, 1):                                                      # ouïes du condenseur, devant et derrière
        mb.box((-0.38, min(s * 0.350, s * 0.353), 0.22), (0.38, max(s * 0.350, s * 0.353), 0.72), "TN_Plastic_Black")
        for i in range(9):
            z = 0.235 + i * 0.054
            mb.box((-0.38, min(s * 0.352, s * 0.366), z), (0.38, max(s * 0.352, s * 0.366), z + 0.026), "TN_Alu_Coffre")
    mb.box((0.4495, -0.20, 0.24), (0.454, 0.20, 0.70), "TN_Alu_Dark")      # trappe
    with mb.at(0, 0, 0.8):                                                 # ventilateur : virole, pales, grille
        mb.lathe([(0.31, 0), (0.31, 0.03), (0.285, 0.03), (0.285, 0.002), (0, 0.001)], "TN_Metal_Dark", seg=22)
        for i in range(5):
            a = 2 * math.pi * i / 5
            mb.beam((0.05 * math.cos(a), 0.05 * math.sin(a), 0.012), (0.27 * math.cos(a), 0.27 * math.sin(a), 0.012), 0.11, 0.004, "TN_Plastic_Grey")
        for i in range(-4, 5):
            c = math.sqrt(0.285 ** 2 - (i * 0.06) ** 2)
            mb.rod((i * 0.06, -c, 0.027), (i * 0.06, c, 0.027), 0.005, mat="TN_Alu_Coffre")
    add("RoofHVAC", mb, ["hvac", "commercial"])


def capteur(mb, x0, x1, y0, y1, z):
    """Dessus d'un capteur solaire thermique : tôle noire ondulée par ses tubes, vue sous une vitre, cadre d'aluminium. Pas de cellules : il chauffe de l'eau."""
    mb.box((x0 + 0.03, y0 + 0.03, z), (x1 - 0.03, y1 - 0.03, z + 0.003), "TN_Plastic_Black")
    n = max(4, round((x1 - x0) / 0.12))
    for i in range(n):
        x = x0 + 0.05 + (x1 - x0 - 0.10) * (i + 0.5) / n
        mb.beam((x, y0 + 0.05, z + 0.005), (x, y1 - 0.05, z + 0.005), 0.016, 0.008, "TN_Metal_Dark")
    for y in (y0 + 0.055, y1 - 0.055):
        mb.beam((x0 + 0.05, y, z + 0.007), (x1 - 0.05, y, z + 0.007), 0.022, 0.012, "TN_Metal_Dark")
    mb.box((x0 + 0.03, y0 + 0.03, z + 0.016), (x1 - 0.03, y1 - 0.03, z + 0.020), "TN_Glass")
    for a, b in (((x0, y0), (x1, y0 + 0.032)), ((x0, y1 - 0.032), (x1, y1)), ((x0, y0 + 0.032), (x0 + 0.032, y1 - 0.032)), ((x1 - 0.032, y0 + 0.032), (x1, y1 - 0.032))):
        mb.box((a[0], a[1], z), (b[0], b[1], z + 0.024), "TN_Alu_Frame")


def ballon(mb, x0, x1, y, z, r):
    """Ballon d'eau chaude couché : fonds bombés, deux cerclages."""
    with mb.at(x0, y, z, ry=90):
        h = x1 - x0
        mb.lathe([(0.0, 0.0), (r * 0.55, 0.012), (r * 0.86, 0.040), (r, 0.085), (r, h - 0.085), (r * 0.86, h - 0.040), (r * 0.55, h - 0.012), (0.0, h)], "TN_Alu_Coffre", seg=28, cap0=False, cap1=False)
        for q in (0.22, 0.78):
            mb.lathe([(r + 0.0005, h * q - 0.015), (r + 0.004, h * q - 0.013), (r + 0.004, h * q + 0.013), (r + 0.0005, h * q + 0.015)], "TN_Metal_Galva", seg=28, cap0=False, cap1=False)


def dish(mb, center, r, facing_tilt=-20):
    cx, cy, cz = center
    with mb.xf(Matrix.Translation((cx, cy, cz)) @ Matrix.Rotation(math.radians(90 + facing_tilt), 4, "X")):
        z = lambda q: 0.112 * (q / r) ** 2                                  # vraie parabole, bord roulé
        prof = [(r * k, z(r * k)) for k in (0.03, 0.25, 0.45, 0.62, 0.78, 0.92)] + [(r * 0.985, 0.112), (r, 0.118), (r * 0.99, 0.125), (r * 0.965, 0.121)]
        prof += [(r * k, z(r * k) + 0.008) for k in (0.92, 0.78, 0.62, 0.45, 0.25, 0.03)]
        mb.lathe(prof, "TN_Plastic_White", seg=30)
        mb.lathe([(r * 0.16, -0.03), (r * 0.18, -0.022), (r * 0.18, 0.004)], "TN_Metal_Galva", seg=14)      # platine au dos
        mb.sweep([(0, -r * 0.30, 0.004), (0, -r * 0.93, 0.085), (0, -r * 0.90, 0.16), (0, -r * 0.12, r * 0.8 + 0.035)], 0.010, "TN_Metal_Galva", seg=8)      # bras coudé qui passe sous la cuvette
        for s in (-1, 1):
            mb.rod((s * r * 0.80, 0, z(r * 0.8) + 0.004), (s * 0.02, -0.01, r * 0.8 + 0.03), 0.006, 0.006, "TN_Metal_Galva")
        mb.lathe([(0.030, r * 0.8 - 0.022), (0.032, r * 0.8 - 0.016), (0.032, r * 0.8 + 0.006), (0.021, r * 0.8 + 0.012), (0.021, r * 0.8 + 0.080)], "TN_Plastic_Grey", seg=14)      # tête de réception : cornet, corps, prise
        mb.box((-0.017, -0.062, r * 0.8 + 0.030), (0.017, 0.0, r * 0.8 + 0.066), "TN_Plastic_Grey")
        mb.cyl((0, -0.055, r * 0.8 + 0.048), (0, -0.082, r * 0.8 + 0.048), 0.006, "TN_Metal_Brass", seg=8)


def build_extras(kit):
    """Ajouts v0.2 : coupole, toit en tuiles vertes, cheminée, lanterneau, trappe."""
    # Coupole (koubba) sur tambour carré
    mb = MB()
    S, hd = 2.2, 0.6
    mb.box((0, 0, 0), (S, S, hd), "TN_WallPaint")
    mb.box((-0.06, -0.06, hd), (S + 0.06, S + 0.06, hd + 0.1), "TN_Plaster_Trim")
    r = S / 2 - 0.12
    prof = [(r * math.cos(math.radians(a)), r * math.sin(math.radians(a))) for a in range(0, 91, 10)]
    with mb.at(S / 2, S / 2, hd + 0.1):
        mb.lathe([(r + 0.04, 0.0), (r + 0.04, 0.08)] + [(x, z + 0.08) for x, z in prof], "TN_WallPaint",
                 seg=24, cap0=True, cap1=False)
        mb.lathe([(0.05, r + 0.06), (0.07, r + 0.12), (0.03, r + 0.3), (0.012, r + 0.45)], "TN_Metal_Galva", seg=8)
    kit.add("RoofStructures", "Dome_Koubba_220", mb, tags=["roof", "dome", "koubba", "traditional", "white"],
            meta=dict(width=S, depth=S, height=round(hd + 0.1 + r + 0.53, 3)))

    # Toit pyramidal en tuiles vertes vernissées (couvre une cage d'escalier de 3 x 3 m)
    mb = MB()
    W, rise, ov = 3.0, 1.1, 0.3
    mb.box((-ov, -ov, 0.0), (W + ov, W + ov, 0.12), "TN_Plaster_Trim")          # sous-face / génoise
    R = (W / 2 + ov) * math.sqrt(2)                                              # pyramide à 4 pans
    with mb.at(W / 2, W / 2, 0.12, rz=45):
        mb.lathe([(R, 0.0), (R, 0.05), (0.0, 0.05 + rise)], "TN_Tile_Roof_Green", seg=4, smooth=False)
        for k in (1, 2):                                                         # rangs de tuiles (ressauts)
            f = k / 3
            mb.lathe([(R * (1 - f) + 0.03, 0.05 + rise * f - 0.03), (R * (1 - f) + 0.03, 0.05 + rise * f),
                      (R * (1 - f) - 0.02, 0.05 + rise * f + 0.02)], "TN_Tile_Roof_Green", seg=4, smooth=False)
    with mb.at(W / 2, W / 2, 0.0):                                               # épi de faîtage
        mb.lathe([(0.08, 0.17 + rise - 0.04), (0.06, 0.17 + rise + 0.1), (0.0, 0.17 + rise + 0.2)],
                 "TN_Glaze_Green", seg=8)
    kit.add("RoofStructures", "HipRoof_GreenTile_300", mb, tags=["roof", "tile", "green", "hip", "villa"],
            meta=dict(width=W, depth=W, overhang=ov, placement="on top of a 3x3 stair room (TopEquipment anchor)"))

    add = lambda v, mb, tags, meta=None: kit.add("RoofEquipment", v, mb, tags=["roof_equipment"] + tags, meta=meta or {})
    # Souche de ventilation maçonnée avec chapeau sur plots
    mb = MB()
    mb.box((-0.28, -0.28, 0), (0.28, 0.28, 1.1), "TN_WallPaint")
    mb.box((-0.32, -0.32, 1.1), (0.32, 0.32, 1.15), "TN_Plaster_Trim")
    for x in (-0.22, 0.14):
        for y in (-0.22, 0.14):
            mb.box((x, y, 1.15), (x + 0.08, y + 0.08, 1.35), "TN_Brick")
    mb.box((-0.36, -0.36, 1.35), (0.36, 0.36, 1.42), "TN_Concrete")
    add("VentStack_Masonry", mb, ["chimney", "vent", "masonry"], dict(footprint=0.56))
    # Lanterneau (dôme en polycarbonate sur costière)
    mb = MB()
    mb.box((-0.6, -0.6, 0), (0.6, 0.6, 0.25), "TN_WallPaint")
    mb.box((-0.64, -0.64, 0.25), (0.64, 0.64, 0.29), "TN_Alu_Frame")
    mb.prism([(-0.6, -0.6), (0.6, -0.6), (0.6, 0.6), (-0.6, 0.6)], 0.29, 0.32, "TN_Alu_Frame", plane="XY")
    q = math.sqrt(2)
    with mb.at(0, 0, 0.32, rz=45):
        pass
    n = 12                                                                 # coupole moulée d'un seul morceau : carrée au bord, ronde au sommet
    U = [-math.cos(math.pi * i / n) for i in range(n + 1)]
    mb.grid([[(0.6 * u, 0.6 * v, 0.32 + 0.26 * (max(0.0, (1 - abs(u) ** 2.6) * (1 - abs(v) ** 2.6))) ** 0.55) for u in U] for v in U], "TN_Glass_Edge")
    add("Skylight_Dome", mb, ["skylight", "lanterneau", "glass"], dict(footprint=1.28))
    # Trappe d'accès (costière + couvercle métallique)
    mb = MB()
    mb.box((-0.45, -0.45, 0), (0.45, 0.45, 0.3), "TN_WallPaint")
    mb.box((-0.5, -0.5, 0.3), (0.5, 0.5, 0.36), "TN_Metal_Painted")
    for y in (-0.25, 0.0, 0.25):
        mb.box((-0.45, y - 0.02, 0.36), (0.45, y + 0.02, 0.38), "TN_Metal_Painted")
    mb.box((0.38, -0.08, 0.36), (0.42, 0.08, 0.42), "TN_Metal_Galva")
    add("RoofHatch", mb, ["hatch", "access", "metal"], dict(footprint=1.0))


def build(kit):
    build_slabs(kit)
    build_parapets(kit)
    build_structures(kit)
    build_equipment(kit)
    build_extras(kit)
