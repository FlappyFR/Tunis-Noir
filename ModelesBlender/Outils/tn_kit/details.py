"""Détails de façade. Pivot : point de contact avec le mur (x centré, y = 0, z = bas),
l'objet s'étend vers -Y (extérieur). Exceptions notées dans les métadonnées."""
import math
from .core import MB, arc_points
from .roofs import dish


def build(kit):
    add = lambda v, mb, tags, meta=None: kit.add("Details", v, mb, tags=["detail"] + tags, meta=meta or {})

    # --- Climatiseurs (unités extérieures split) -------------------------- #
    for name, (w, h, d) in (("AC_Split_Small", (0.78, 0.55, 0.28)), ("AC_Split_Large", (0.95, 0.7, 0.34))):
        mb = MB()
        y0 = -0.12
        mb.rbox((-w / 2, y0 - d, 0.04), (w / 2, y0, 0.04 + h), "TN_Plastic_White", r=0.03, seg=4)
        cx, cz = -w * 0.12, 0.04 + h / 2
        r = h * 0.38
        with mb.at(cx, y0 - d, cz, rx=90):
            mb.lathe([(r, -0.006), (r, 0.0)], "TN_Plastic_Black", seg=20, smooth=False)
        for k_ in (0.3, 0.55, 0.8, 1.0):                                  # grille de ventilateur : anneaux + rayons
            ring = [(cx + r * k_ * math.cos(2 * math.pi * i / 16), y0 - d - 0.01, cz + r * k_ * math.sin(2 * math.pi * i / 16))
                    for i in range(16)]
            mb.sweep(ring, 0.003, "TN_Metal_Dark", seg=3, closed=True)
        for a_ in range(4):
            t_ = math.pi / 4 + a_ * math.pi / 2
            mb.cyl((cx + r * 0.3 * math.cos(t_), y0 - d - 0.01, cz + r * 0.3 * math.sin(t_)),
                   (cx + r * math.cos(t_), y0 - d - 0.01, cz + r * math.sin(t_)), 0.003, "TN_Metal_Dark", seg=4)
        mb.dome((cx, y0 - d - 0.006, cz), r * 0.22, "TN_Plastic_Black", normal=(0, -1, 0), seg=14)
        mb.rbox((w / 2 - 0.12, y0 - d - 0.005, 0.1), (w / 2 - 0.03, y0 - d, 0.2), "TN_Plastic_Black", r=0.01)
        for x in (-w / 2 + 0.08, w / 2 - 0.08):
            mb.box((x - 0.02, y0, 0.0), (x + 0.02, 0.0, 0.04), "TN_Metal_Galva")
            mb.beam((x, -0.005, -0.25), (x, y0 - d + 0.02, 0.0), 0.03, 0.03, "TN_Metal_Galva")
            mb.box((x - 0.02, -0.02, -0.3), (x + 0.02, 0.0, 0.04), "TN_Metal_Galva")
        mb.box((-w / 2 + 0.02, y0 - d - 0.02, 0.0), (w / 2 - 0.02, y0, 0.04), "TN_Metal_Galva")
        mb.cyl((w / 2 - 0.05, y0, 0.2), (w / 2 - 0.05, -0.01, 0.2), 0.012, "TN_Plastic_White", seg=6)
        mb.cyl((w / 2 - 0.05, -0.012, 0.2), (w / 2 - 0.05, -0.012, -1.0), 0.025, "TN_Plastic_White", seg=8)
        add(name, mb, ["ac", "split", "wall_mounted"], dict(min_height=1.8, needs_clear_width=w + 0.2))

    # Climatiseur de fenêtre (caisson traversant, posé sur l'appui)
    mb = MB()
    mb.rbox((-0.33, -0.45, 0), (0.33, 0.1, 0.42), "TN_Plastic_White", r=0.025, seg=4)
    for i in range(10):
        z = 0.06 + i * 0.033
        mb.box((-0.3, -0.455, z), (0.3, -0.448, z + 0.012), "TN_Metal_Dark")
    mb.beam((-0.25, -0.02, -0.35), (-0.25, -0.43, 0.0), 0.03, 0.03, "TN_Metal_Galva")
    mb.beam((0.25, -0.02, -0.35), (0.25, -0.43, 0.0), 0.03, 0.03, "TN_Metal_Galva")
    add("AC_Window", mb, ["ac", "window_unit", "old"], dict(placement="window_sill", min_wear=0.3))

    # --- Paraboles / antennes murales ------------------------------------ #
    for name, r in (("Dish_Wall_Small", 0.3), ("Dish_Wall_Large", 0.42)):
        mb = MB()
        mb.rbox((-0.08, -0.02, -0.08), (0.08, 0.0, 0.08), "TN_Metal_Galva", r=0.015)
        mb.cyl((0, -0.01, 0.0), (0, -0.35, 0.0), 0.022, "TN_Metal_Galva", seg=12)
        for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):                  # chevilles
            mb.dome((sx * 0.06, -0.02, sz * 0.06), 0.008, "TN_Metal_Galva", seg=6, steps=1)
        dish(mb, (0, -0.45, 0.05), r)
        add(name, mb, ["satellite", "dish", "wall_mounted"], dict(pivot="center_of_bracket"))

    # --- Câbles ---------------------------------------------------------- #
    mb = MB()
    for i, dx in enumerate((-0.02, 0.0, 0.022)):
        mb.cyl((dx, -0.02 - 0.004 * i, 0.0), (dx, -0.02 - 0.004 * i, 3.0), 0.006, "TN_Plastic_Black", seg=6)
    for z in (0.3, 1.3, 2.3):
        mb.box((-0.04, -0.035, z), (0.045, 0.0, z + 0.02), "TN_Plastic_Black")
    add("Cable_Vertical_3m", mb, ["cable", "electric", "tileable"], dict(length=3.0, axis="Z"))

    mb = MB()
    for i, dz in enumerate((0.0, 0.02, 0.038)):
        mb.cyl((0.0, -0.02, dz), (3.0, -0.02, dz), 0.006, "TN_Plastic_Black", seg=6)
    for x in (0.4, 1.4, 2.4):
        mb.box((x, -0.035, -0.015), (x + 0.02, 0.0, 0.055), "TN_Plastic_Black")
    add("Cable_Horizontal_3m", mb, ["cable", "electric", "tileable"], dict(length=3.0, axis="X", pivot="start"))

    mb = MB()
    pts = [(x, -0.3, -0.45 * (1 - ((x - 1.5) / 1.5) ** 2)) for x in [i * 0.25 for i in range(13)]]
    mb.polyline(pts, 0.012, "TN_Plastic_Black")
    pts2 = [(x, -0.33, 0.05 - 0.35 * (1 - ((x - 1.5) / 1.5) ** 2)) for x in [i * 0.25 for i in range(13)]]
    mb.polyline(pts2, 0.01, "TN_Plastic_Black")
    for x in (0.0, 3.0):
        mb.box((x - 0.03, -0.35, -0.03), (x + 0.03, 0.0, 0.07), "TN_Metal_Galva")
    add("Cable_Sagging_3m", mb, ["cable", "electric", "sag"], dict(length=3.0, pivot="start"))

    # --- Tuyaux / gaines ------------------------------------------------- #
    mb = MB()
    mb.cyl((0, -0.07, 0), (0, -0.07, 3.0), 0.05, "TN_Plastic_White", seg=12)
    for z in (0.5, 2.0):
        mb.box((-0.06, -0.025, z), (0.06, 0.0, z + 0.03), "TN_Metal_Galva")
        mb.box((-0.055, -0.13, z), (0.055, -0.02, z + 0.03), "TN_Metal_Galva")
    add("DrainPipe_3m", mb, ["pipe", "drain", "tileable"], dict(length=3.0, axis="Z"))

    mb = MB()
    mb.cyl((0, -0.07, 0.0), (0, -0.07, 0.2), 0.05, "TN_Plastic_White", seg=12)
    mb.cyl((0, -0.07, 0.2), (0, -0.4, 0.45), 0.05, "TN_Plastic_White", seg=12)
    mb.cyl((0, -0.4, 0.45), (0, -0.4, 0.8), 0.05, "TN_Plastic_White", seg=12)
    add("DrainPipe_Offset", mb, ["pipe", "drain", "elbow"], dict(height=0.8))

    mb = MB()
    mb.cyl((0, 0.0, 0.0), (0, -0.45, -0.06), 0.045, "TN_Plastic_White", seg=10)
    add("Gargoyle_Spout", mb, ["pipe", "roof_drain", "spout"], dict(placement="parapet_base"))

    mb = MB()
    mb.box((-0.06, -0.05, 0), (0.06, 0.0, 3.0), "TN_Plastic_White")
    mb.box((-0.065, -0.055, 1.48), (0.065, 0.0, 1.52), "TN_Plastic_White")
    add("Conduit_3m", mb, ["conduit", "gaine", "electric", "tileable"], dict(length=3.0, axis="Z"))

    mb = MB()
    mb.cyl((0, -0.04, 0), (0, -0.04, 1.2), 0.016, "TN_Metal_Galva", seg=8)
    mb.cyl((0, -0.04, 1.2), (0.6, -0.04, 1.2), 0.016, "TN_Metal_Galva", seg=8)
    with mb.at(0.3, -0.04, 1.2):
        mb.lathe([(0.018, -0.05), (0.022, -0.045), (0.03, -0.02), (0.03, 0.02), (0.022, 0.045), (0.018, 0.05)],
                 "TN_Metal_Dark", seg=12)                                      # corps de vanne
        mb.cyl((0, 0, 0.02), (0, 0, 0.1), 0.006, "TN_Metal_Dark", seg=8)
        wheel = [(0.04 * math.cos(2 * math.pi * i / 16), 0.04 * math.sin(2 * math.pi * i / 16), 0.1) for i in range(16)]
        mb.sweep(wheel, 0.005, "TN_Sign", seg=6, closed=True)                    # volant
        mb.cyl((-0.04, 0, 0.1), (0.04, 0, 0.1), 0.004, "TN_Sign", seg=6)
        mb.cyl((0, -0.04, 0.1), (0, 0.04, 0.1), 0.004, "TN_Sign", seg=6)
    add("WaterPipe_Valve", mb, ["pipe", "plumbing", "water"])

    # --- Compteurs / coffrets -------------------------------------------- #
    mb = MB()
    mb.rbox((-0.25, -0.2, 0), (0.25, 0.0, 0.6), "TN_Plastic_White", r=0.025, seg=4)
    mb.rbox((-0.22, -0.205, 0.05), (0.22, -0.2, 0.55), "TN_Plastic_White", r=0.02, seg=4)
    mb.rbox((-0.08, -0.21, 0.32), (0.08, -0.2, 0.42), "TN_Glass", r=0.01)
    mb.cyl((-0.17, -0.205, 0.11), (-0.17, -0.214, 0.11), 0.02, "TN_Metal_Dark", seg=14)   # serrure triangle
    add("ElectricMeterBox", mb, ["meter", "electric", "ground_only"], dict(z_default=1.2))

    mb = MB()
    mb.rbox((-0.2, -0.15, 0), (0.2, 0.0, 0.3), "TN_Metal_Painted", r=0.02, seg=4)
    mb.rbox((-0.17, -0.155, 0.03), (0.17, -0.15, 0.27), "TN_Metal_Painted", r=0.015, seg=4)
    mb.cyl((0.14, -0.155, 0.15), (0.14, -0.163, 0.15), 0.012, "TN_Metal_Dark", seg=12)
    add("WaterMeterBox", mb, ["meter", "water", "ground_only"], dict(z_default=0.3))

    # Bouteille de gaz butane
    mb = MB()
    with mb.at(0, -0.25, 0):
        mb.lathe([(0.14, 0.0), (0.15, 0.02), (0.15, 0.05), (0.13, 0.06), (0.15, 0.08), (0.15, 0.45),
                  (0.1, 0.52), (0.05, 0.54), (0.05, 0.6)], "TN_Tank_Plastic", seg=14)
        mb.lathe([(0.08, 0.54), (0.09, 0.56), (0.09, 0.64), (0.08, 0.66)], "TN_Metal_Galva", seg=10)
    add("GasBottle", mb, ["gas", "balcony_prop", "ground_prop"], dict(placement="floor"))

    # --- Éclairage / boîtes / numéros ------------------------------------ #
    mb = MB()
    mb.rbox((-0.06, -0.02, -0.08), (0.06, 0.0, 0.08), "TN_Metal_Dark", r=0.025, seg=4)
    mb.sweep([(0, -0.02, 0.0), (0, -0.1, 0.01), (0, -0.17, 0.0), (0, -0.21, -0.03), (0, -0.22, -0.01)],
             0.012, "TN_Metal_Dark", seg=10)                                    # crosse cintrée
    with mb.at(0, -0.22, -0.18):
        mb.lathe([(0.06, 0.0), (0.08, 0.15), (0.03, 0.17)], "TN_Glass_Frosted", seg=10)
        mb.lathe([(0.03, 0.04), (0.03, 0.12)], "TN_Light_Emissive", seg=8)
        mb.lathe([(0.1, 0.17), (0.06, 0.22), (0.01, 0.24)], "TN_Metal_Dark", seg=10)
    add("WallLight_Lantern", mb, ["light", "entrance"], dict(z_default=2.3, emissive=True))

    mb = MB()
    mb.rbox((-0.15, -0.06, 0), (0.15, 0.0, 0.06), "TN_Metal_Dark", r=0.025, plane="XY", seg=4)
    mb.rbox((-0.13, -0.05, -0.006), (0.13, -0.01, 0.0), "TN_Light_Emissive", r=0.015, plane="XY")
    add("WallLight_Bar", mb, ["light", "modern"], dict(z_default=2.5, emissive=True))

    mb = MB()
    mb.rbox((-0.18, -0.1, 0), (0.18, 0.0, 0.3), "TN_Metal_Painted", r=0.02, seg=4)
    mb.rbox((-0.14, -0.105, 0.21), (0.14, -0.1, 0.24), "TN_Metal_Dark", r=0.012)   # fente
    mb.rbox((-0.19, -0.11, 0.3), (0.19, 0.01, 0.32), "TN_Metal_Painted", r=0.01, plane="XY")
    mb.cyl((0.12, -0.1, 0.08), (0.12, -0.108, 0.08), 0.011, "TN_Metal_Galva", seg=12)  # serrure
    add("Mailbox", mb, ["mailbox", "entrance", "ground_only"], dict(z_default=1.1))

    mb = MB()
    mb.rbox((-0.11, -0.01, 0), (0.11, 0.0, 0.16), "TN_Plastic_White", r=0.03, seg=4)
    mb.rbox((-0.1, -0.012, 0.01), (0.1, -0.01, 0.15), "TN_Tile_Deco", r=0.025, seg=4)
    mb.rbox((-0.04, -0.014, 0.04), (0.04, -0.012, 0.12), "TN_Plastic_White", r=0.01)
    add("HouseNumber_Plate", mb, ["number", "entrance", "ground_only"], dict(z_default=2.0, text_slot=True))

    # --- Auvents --------------------------------------------------------- #
    mb = MB()
    mb.box((-0.75, -0.6, 0.0), (0.75, 0.0, 0.1), "TN_WallPaint")
    mb.box((-0.77, -0.62, 0.08), (0.77, 0.0, 0.14), "TN_Plaster_Trim")
    add("Awning_Concrete", mb, ["awning", "casquette", "entrance"], dict(width=1.5, placement="above_door"))

    mb = MB()
    with mb.at(0, 0, 0, rx=18):
        mb.box((-0.85, -0.75, 0.0), (0.85, 0.0, 0.05), "TN_Wood_Dark")
        mb.box((-0.87, -0.79, 0.05), (0.87, 0.0, 0.10), "TN_Roof_Clay")                 # rangs de tuiles : normal + height map
        for i in range(9):                                                              # bout des tuiles au bord avant
            x = -0.78 + i * 0.195
            mb.cyl((x, -0.82, 0.075), (x, -0.70, 0.085), 0.062, "TN_Terracotta", seg=8)
    for x in (-0.7, 0.7):
        mb.beam((x, -0.01, -0.5), (x, -0.68, -0.22), 0.04, 0.04, "TN_Wood_Dark")
    add("Awning_Tiled", mb, ["awning", "tile", "traditional"], dict(width=1.7, placement="above_door"))

    mb = MB()
    with mb.at(0, 0, 0, rx=12):
        mb.sheet(-0.9, 0.9, [(-0.8, 0.006), (-0.4, 0.006), (0.0, 0.006)], "TN_Corrugated_Old", stepx=0.45, thick=0.006)
    for x in (-0.85, 0.85):
        mb.beam((x, -0.01, -0.45), (x, -0.75, -0.16), 0.03, 0.03, "TN_Metal_Dark")
    add("Awning_Metal", mb, ["awning", "metal", "makeshift"], dict(width=1.8, min_wear=0.3))

    mb = MB()
    mb.box((-1.4, -0.06, -0.05), (1.4, 0.0, 0.05), "TN_Metal_Dark")
    from .aides import toile
    toile(mb, -1.4, 1.4, [(-0.03, 0.03), (-0.35, -0.13), (-0.68, -0.29), (-1.0, -0.44)], "TN_Fabric_Red", creux=0.03,
          n=10, lambrequin=0.22, feston=10)
    mb.tube((-1.4, -1.0, -0.45), (1.4, -1.0, -0.45), 0.014, "TN_Metal_Galva", seg=8)     # barre de charge
    for x in (-1.36, 1.36):
        mb.tube((x, -0.02, -0.55), (x, -1.0, -0.46), 0.012, "TN_Metal_Galva", seg=6)
    add("Awning_ShopFabric", mb, ["awning", "shop", "fabric", "commercial"], dict(width=2.8))

    # --- Grilles / divers ------------------------------------------------- #
    mb = MB()
    w, h = 1.4, 1.5
    mb.box((-w / 2, -0.15, 0), (w / 2, -0.13, 0.03), "TN_Metal_Dark")
    mb.box((-w / 2, -0.15, h - 0.03), (w / 2, -0.13, h), "TN_Metal_Dark")
    for side in (-1, 1):
        mb.box((side * w / 2 - 0.015, -0.15, 0), (side * w / 2 + 0.015, 0.0, 0.03), "TN_Metal_Dark")
        mb.box((side * w / 2 - 0.015, -0.15, h - 0.03), (side * w / 2 + 0.015, 0.0, h), "TN_Metal_Dark")
    for i in range(1, 11):
        x = -w / 2 + i * w / 11
        mb.box((x - 0.008, -0.148, 0.03), (x + 0.008, -0.132, h - 0.03), "TN_Metal_Dark")
    mb.box((-w / 2, -0.15, h / 2 - 0.015), (w / 2, -0.13, h / 2 + 0.015), "TN_Metal_Dark")
    add("WindowCage", mb, ["grille", "security", "projecting"], dict(width=w, height=h, placement="around_window_WM"))

    mb = MB()
    mb.box((-0.6, -0.1, 0), (0.6, 0.0, 0.5), "TN_Metal_Painted")
    mb.box((-0.62, -0.12, 0.5), (0.62, 0.0, 0.53), "TN_Metal_Painted")
    add("Planter_Box", mb, ["planter", "balcony_prop"], dict(placement="railing_or_sill"))

    mb = MB()
    mb.box((-1.0, -0.04, 0), (1.0, 0.0, 0.6), "TN_Sign")
    mb.box((-1.03, -0.05, -0.03), (1.03, -0.035, 0.63), "TN_Plastic_White")
    add("ShopSign_Board", mb, ["sign", "shop", "commercial"], dict(width=2.0, text_slot=True))

    # --- ajouts v0.2 ------------------------------------------------------- #
    # Chauffe-eau à gaz mural (avec ventouse / conduit d'évacuation)
    mb = MB()
    mb.rbox((-0.18, -0.22, 0.0), (0.18, -0.02, 0.62), "TN_Plastic_White", r=0.04, seg=4)
    mb.rbox((-0.18, -0.02, 0.05), (0.18, 0.0, 0.57), "TN_Metal_Galva", r=0.01)      # dosseret
    mb.rbox((-0.1, -0.225, 0.12), (0.1, -0.22, 0.2), "TN_Plastic_Black", r=0.012)  # afficheur
    for x_ in (-0.05, 0.05):
        mb.cyl((x_, -0.22, 0.07), (x_, -0.235, 0.07), 0.012, "TN_Plastic_Black", seg=12)  # boutons
    mb.cyl((0.0, -0.12, 0.62), (0.0, -0.12, 0.9), 0.065, "TN_Metal_Galva", seg=12)
    mb.cyl((0.0, -0.12, 0.9), (0.0, -0.12, 1.05), 0.075, "TN_Metal_Galva", seg=12)
    with mb.at(0.0, -0.12, 1.05):
        mb.lathe([(0.12, 0.0), (0.12, 0.03), (0.02, 0.09)], "TN_Metal_Galva", seg=12, cap1=False)
    for x in (-0.08, 0.0, 0.08):
        mb.cyl((x, -0.08, 0.0), (x, -0.08, -0.35), 0.011, "TN_Metal_Galva" if x else "TN_Metal_Painted", seg=6)
    add("GasWaterHeater", mb, ["water_heater", "gas", "plumbing", "balcony_prop"],
        dict(z_default=1.4, flue_top=1.14))

    # Interphone / platine de rue
    mb = MB()
    mb.rbox((-0.07, -0.03, 0.0), (0.07, 0.0, 0.26), "TN_Alu_Dark", r=0.012)
    mb.rbox((-0.05, -0.034, 0.17), (0.05, -0.03, 0.23), "TN_Metal_Galva", r=0.01)   # haut-parleur
    for i in range(4):
        z = 0.03 + i * 0.035
        mb.rbox((-0.05, -0.034, z), (0.03, -0.031, z + 0.025), "TN_Plastic_White", r=0.004)  # étiquette
        mb.cyl((0.042, -0.03, z + 0.0125), (0.042, -0.037, z + 0.0125), 0.008, "TN_Metal_Galva", seg=10)
    add("Intercom_Panel", mb, ["intercom", "entrance", "ground_only", "number"], dict(z_default=1.3))

    # Extracteur d'air (cuisine) : caisson + grille à lames
    mb = MB()
    mb.rbox((-0.17, -0.05, 0.0), (0.17, 0.0, 0.34), "TN_Plastic_White", r=0.02, seg=4)
    for k in range(6):
        z = 0.04 + k * 0.05
        mb.prism([(-0.05, z), (-0.09, z), (-0.05, z + 0.04)], -0.15, 0.15, "TN_Plastic_White", plane="YZ")
    add("ExhaustVent_Kitchen", mb, ["vent", "kitchen", "plastic"], dict(z_default=2.1))

    # Lampadaire public en applique (bras + lanterne)
    mb = MB()
    mb.rbox((-0.06, -0.03, 0.0), (0.06, 0.0, 0.25), "TN_Metal_Dark", r=0.02)        # platine
    mb.sweep([(0.0, -0.03, 0.12), (0.0, -0.2, 0.2), (0.0, -0.5, 0.31), (0.0, -0.75, 0.37), (0.0, -0.9, 0.38),
              (0.0, -1.05, 0.36)], 0.02, "TN_Metal_Dark", seg=10)              # crosse cintrée
    mb.sweep([(0.0, -0.03, 0.02), (0.0, -0.25, 0.14), (0.0, -0.5, 0.3)], 0.012, "TN_Metal_Dark", seg=8)  # jambe de force
    mb.rbox((-0.14, -1.25, 0.26), (0.14, -0.9, 0.36), "TN_Metal_Dark", r=0.06, plane="XY", seg=5)  # tête
    mb.rbox((-0.12, -1.23, 0.24), (0.12, -0.92, 0.26), "TN_Glass_Frosted", r=0.05, plane="XY", seg=5)
    mb.rbox((-0.1, -1.21, 0.255), (0.1, -0.94, 0.262), "TN_Light_Emissive", r=0.04, plane="XY", seg=4)
    add("StreetLamp_Wall", mb, ["light", "street", "public"], dict(z_default=4.5, emissive=True))

