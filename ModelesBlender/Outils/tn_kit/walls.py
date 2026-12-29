"""Murs de façade, angles et bandeaux (cordons de dalle)."""
from .core import MB, H, T, OPENINGS, wall_with_openings, subtract_ranges, cm


def _opening_anchor(i, oid, x, y=0.0):
    o = OPENINGS[oid]
    return dict(name=f"Opening{i}_{oid}", type="opening", pos=(x, y, o["sill"]),
                props=dict(opening=oid, kind=o["kind"], w=o["w"], h=o["h"]))


def make_wall(kit, variant, W, openings, tags, mat="TN_WallPaint", extra=None, meta=None):
    mb = MB()
    holes, ops, anchors = [], [], []
    for i, (oid, x) in enumerate(openings):
        o = OPENINGS[oid]
        holes.append((x, o["sill"], o["w"], o["h"]))
        ops.append(dict(id=oid, x=x, z=o["sill"], w=o["w"], h=o["h"], kind=o["kind"]))
        anchors.append(_opening_anchor(i, oid, x))
    wall_with_openings(mb, W, holes, mat=mat)
    if extra:
        extra(mb, holes)
    m = dict(width=W, height=H, thickness=T, openings=ops)
    m.update(meta or {})
    return kit.add("Walls", variant, mb, tags=tags, meta=m, anchors=anchors)


def centered(oid, W=3.0):
    return round((W - OPENINGS[oid]["w"]) / 2, 4)


# --- décors réutilisables --------------------------------------------------- #
def plinth(height=0.8, proud=0.03, mat="TN_Stone"):
    """Soubassement en pierre / carrelage, interrompu au droit des portes."""
    def fn(mb, holes):
        spans = [(0.0, 3.0)]
        for hx, hz, hw, hh in holes:
            if hz < height:
                spans = subtract_ranges(spans, (hx, hx + hw))
        for a, b in spans:
            mb.box((a, -proud, 0), (b, 0, height), mat)
            mb.box((a, -proud - 0.015, height), (b, 0, height + 0.04), "TN_Plaster_Trim")
    return fn


def build(kit):
    # 1. Murs pleins (remplissage de largeurs)
    for W in (0.5, 1.0, 1.5, 3.0):
        make_wall(kit, f"Solid_W{cm(W)}", W, [], ["solid", "any_floor", "any_side"])

    # 2. Ouverture centrée, travée de 3 m
    for oid in ("WS", "WN", "WM", "WL", "WXL", "PF"):
        make_wall(kit, f"{oid}_Center_W300", 3.0, [(oid, centered(oid))],
                  ["window", "upper", "ground", "front", "side", "back"])
    for oid in ("D1", "D2", "G1", "SH"):
        make_wall(kit, f"{oid}_Center_W300", 3.0, [(oid, centered(oid))],
                  [OPENINGS[oid]["kind"], "ground_only", "front"])

    # 3. Travées étroites 1.5 m
    for oid in ("WN", "WS"):
        make_wall(kit, f"{oid}_Center_W150", 1.5, [(oid, centered(oid, 1.5))],
                  ["window", "upper", "ground", "narrow"])

    # 4. Fenêtre décentrée / deux fenêtres / porte + fenêtre
    make_wall(kit, "WM_Offset_W300", 3.0, [("WM", 0.35)], ["window", "upper", "ground", "asymmetric"])
    make_wall(kit, "WM_OffsetR_W300", 3.0, [("WM", 1.45)], ["window", "upper", "ground", "asymmetric"])
    make_wall(kit, "WN2_W300", 3.0, [("WN", 0.4), ("WN", 1.8)], ["window", "upper", "ground", "double"])
    make_wall(kit, "WS_WN_W300", 3.0, [("WS", 0.45), ("WN", 1.8)], ["window", "upper", "asymmetric", "service"])
    make_wall(kit, "D1_WN_W300", 3.0, [("D1", 0.3), ("WN", 1.85)], ["door", "ground_only", "front"])

    # 5. Panneau en retrait (partie de façade renfoncée)
    def recessed(kit, variant, oid):
        mb = MB()
        o = OPENINGS[oid]
        rx0, rx1, depth = 0.6, 2.4, 0.10
        wall_with_openings(mb, rx0, [])
        wall_with_openings(mb, 3.0 - rx1, [], ox=rx1)
        lx = (rx1 - rx0 - o["w"]) / 2
        wall_with_openings(mb, rx1 - rx0, [(lx, o["sill"], o["w"], o["h"])],
                           ox=rx0, y0=depth, t=T - depth, mat="TN_WallPaint_Accent")
        x = rx0 + lx
        kit.add("Walls", variant, mb, tags=["window", "upper", "recessed", "front"],
                meta=dict(width=3.0, height=H, thickness=T, recess=depth,
                          openings=[dict(id=oid, x=x, z=o["sill"], w=o["w"], h=o["h"], kind=o["kind"])]),
                anchors=[_opening_anchor(0, oid, x, y=depth)])
    recessed(kit, "WM_Recessed_W300", "WM")
    recessed(kit, "PF_Recessed_W300", "PF")

    # 6. Façade décorative : pilastres, panneau de carreaux, linteau saillant
    def deco(mb, holes):
        mb.box((0.12, -0.04, 0), (0.32, 0, H), "TN_WallPaint_Accent")
        mb.box((2.68, -0.04, 0), (2.88, 0, H), "TN_WallPaint_Accent")
        hx, hz, hw, hh = holes[0]
        mb.box((hx - 0.15, -0.05, hz + hh + 0.02), (hx + hw + 0.15, 0, hz + hh + 0.16), "TN_Plaster_Trim")
        if hz > 0.5:
            mb.box((hx, -0.012, 0.15), (hx + hw, 0, hz - 0.12), "TN_Tile_Deco")
    make_wall(kit, "WM_Deco_W300", 3.0, [("WM", centered("WM"))],
              ["window", "upper", "ground", "decorative", "front"], extra=deco)
    make_wall(kit, "PF_Deco_W300", 3.0, [("PF", centered("PF"))],
              ["window", "upper", "decorative", "front"], extra=deco)

    # 7. Soubassement pierre (rez-de-chaussée)
    for oid, tag in ((None, "solid"), ("WM", "window"), ("D1", "door"), ("G1", "garage"), ("D2", "door")):
        p = plinth()
        ops = [] if oid is None else [(oid, centered(oid))]
        name = f"{'Solid' if oid is None else oid}_Plinth_W300"
        make_wall(kit, name, 3.0, ops, [tag, "ground_only", "plinth", "front"], extra=p)

    # 8. Carrelage de façade (entrée / commerce)
    def tiled(mb, holes):
        spans = [(0.0, 3.0)]
        for hx, hz, hw, hh in holes:
            spans = subtract_ranges(spans, (hx, hx + hw))
        for a, b in spans:
            mb.box((a, -0.015, 0), (b, 0, 2.2), "TN_Tile_Deco")
        mb.box((0, -0.03, 2.2), (3.0, 0, 2.28), "TN_Plaster_Trim")
    make_wall(kit, "D1_Tiled_W300", 3.0, [("D1", centered("D1"))],
              ["door", "ground_only", "tiled", "front"], extra=tiled)

    # 9. Commerce avec bandeau d'enseigne
    def fascia(mb, holes):
        mb.box((0.05, -0.09, 2.72), (2.95, 0, 2.98), "TN_Sign")
        mb.box((0.0, -0.03, 0), (0.1, 0, 2.7), "TN_Tile_Deco")
        mb.box((2.9, -0.03, 0), (3.0, 0, 2.7), "TN_Tile_Deco")
    make_wall(kit, "SH_Fascia_W300", 3.0, [("SH", centered("SH"))],
              ["shop", "ground_only", "commercial", "front"], extra=fascia)

    # 10. Enduit réparé / abîmé (vieillissement géométrique léger)
    def repaired(mb, holes):
        for (x0, z0, x1, z1) in ((0.15, 0.3, 0.75, 0.75), (0.35, 0.15, 0.95, 0.5),
                                 (2.35, 2.45, 2.9, 2.85), (2.2, 0.1, 2.7, 0.35)):
            mb.box((x0, -0.006, z0), (x1, 0, z1), "TN_Plaster_Patch")
        for (x0, z0, x1, z1) in ((2.3, 1.2, 2.75, 1.55), (2.4, 1.05, 2.85, 1.35)):
            mb.box((x0, -0.004, z0), (x1, 0, z1), "TN_Brick")
    make_wall(kit, "WM_Repaired_W300", 3.0, [("WM", centered("WM"))],
              ["window", "upper", "ground", "worn", "repaired"], extra=repaired,
              meta=dict(min_wear=0.5))

    # 11. Brique apparente (extension ajoutée, non finie)
    def unfinished(mb, holes):
        mb.box((-0.0, -0.01, 0), (0.25, T, H), "TN_Concrete")
        mb.box((0.0, -0.01, H - 0.25), (3.0, T, H), "TN_Concrete")
    for oid in (None, "WN"):
        ops = [] if oid is None else [(oid, centered(oid))]
        make_wall(kit, f"{'Solid' if oid is None else oid}_Brick_W300", 3.0, ops,
                  ["unfinished", "upper", "extension", "side", "back"], mat="TN_Brick",
                  extra=unfinished, meta=dict(min_wear=0.6))

    # 12. Loggia : façade en retrait avec balcon intégré
    for oid in ("PF", "WM"):
        mb = MB()
        D = 1.2
        o = OPENINGS[oid]
        mb.box((0, 0, 0), (0.3, D + T, H), "TN_WallPaint")
        mb.box((2.7, 0, 0), (3.0, D + T, H), "TN_WallPaint")
        mb.box((0.3, 0, 2.75), (2.7, D, H), "TN_WallPaint")
        mb.box((0.3, 0, -0.02), (2.7, D, 0.0), "TN_Tile_Floor")
        x = centered(oid)
        wall_with_openings(mb, 2.4, [(x - 0.3, o["sill"], o["w"], o["h"])],
                           ox=0.3, y0=D, h=2.75, mat="TN_WallPaint_Accent")
        kit.add("Walls", f"Loggia_{oid}_W300", mb, tags=["loggia", "upper", "recessed", "front", "balcony"],
                meta=dict(width=3.0, height=H, thickness=T, recess=D,
                          openings=[dict(id=oid, x=x, z=o["sill"], w=o["w"], h=o["h"], kind=o["kind"])]),
                anchors=[_opening_anchor(0, oid, x, y=D),
                         dict(name="RailFront", type="railing", pos=(0.3, 0.06, 0.0),
                              props=dict(length=2.4, dir="+X"))])

    build_corners(kit)
    build_bands(kit)


# --------------------------------------------------------------------------- #
# Angles : pivot à l'angle extérieur ; façade A sur x<=0 (normale -Y),
# façade B sur y>=0 (normale +X).
# --------------------------------------------------------------------------- #
def build_corners(kit):
    def corner(variant, w, proud, mat, h=H, step=None):
        mb = MB()
        if step is None:
            mb.box((-w, -proud, 0), (proud, 0, h), mat)
            mb.box((0, 0, 0), (proud, w, h), mat)
        else:
            z, k = 0.0, 0
            while z < h - 1e-6:
                hh = min(step, h - z)
                la, lb = (w, w * 0.6) if k % 2 == 0 else (w * 0.6, w)
                mb.box((-la, -proud, z + 0.01), (proud, 0, z + hh - 0.01), mat)
                mb.box((0, 0, z + 0.01), (proud, lb, z + hh - 0.01), mat)
                z += hh
                k += 1
        kit.add("Corners", variant, mb, tags=["corner", "convex"],
                meta=dict(height=h, proud=proud))
    corner("Pilaster_Accent", 0.30, 0.04, "TN_WallPaint_Accent")
    corner("EdgeTrim", 0.10, 0.015, "TN_Plaster_Trim")
    corner("Quoins_Stone", 0.40, 0.03, "TN_Stone", step=0.375)
    corner("Pilaster_Tiled", 0.25, 0.02, "TN_Tile_Deco")


# --------------------------------------------------------------------------- #
# Bandeaux : bande de mur pleine épaisseur insérée entre deux étages.
# Elle exprime la dalle et permet de faire varier la hauteur d'étage.
# --------------------------------------------------------------------------- #
BAND_STYLES = {
    "Flush10":  [(0.10, 0.0, "TN_WallPaint")],
    "Flat20":   [(0.20, 0.02, "TN_WallPaint_Accent")],
    "Cornice30": [(0.10, 0.03, "TN_Plaster_Trim"), (0.12, 0.08, "TN_Plaster_Trim"), (0.08, 0.04, "TN_Plaster_Trim")],
    "Double25": [(0.08, 0.03, "TN_Plaster_Trim"), (0.09, 0.0, "TN_WallPaint"), (0.08, 0.03, "TN_Plaster_Trim")],
    "Tiled20":  [(0.20, 0.015, "TN_Tile_Deco")],
    # corniche coloniale à encorbellements successifs (photos de référence)
    "Moulded35": [(0.07, 0.03, "TN_Plaster_Trim"), (0.06, 0.06, "TN_Plaster_Trim"), (0.04, 0.03, "TN_Plaster_Trim"),
                  (0.10, 0.12, "TN_Plaster_Trim"), (0.08, 0.16, "TN_Plaster_Trim")],
}


def build_bands(kit):
    for style, layers in BAND_STYLES.items():
        total = sum(l[0] for l in layers)
        for W in (0.5, 1.0, 1.5, 3.0):
            mb = MB()
            z = 0.0
            for hh, proud, mat in layers:
                mb.box((0, 0, z), (W, T, z + hh), "TN_WallPaint")
                if proud > 0:
                    mb.box((0, -proud, z), (W, 0, z + hh), mat)
                elif mat != "TN_WallPaint":
                    mb.box((0, -0.002, z), (W, 0, z + hh), mat)
                z += hh
            kit.add("Bands", f"{style}_W{cm(W)}", mb, tags=["band", style.lower()],
                    meta=dict(width=W, height=round(total, 3), style=style))
        # pièce d'angle (retour de la saillie)
        mb = MB()
        z = 0.0
        pmax = max(l[1] for l in layers)
        for hh, proud, mat in layers:
            if proud > 0:
                mb.box((0, -proud, z), (proud, 0, z + hh), mat)
            z += hh
        if pmax > 0:
            kit.add("Bands", f"{style}_Corner", mb, tags=["band", "corner", style.lower()],
                    meta=dict(height=round(total, 3), style=style, proud=pmax))
