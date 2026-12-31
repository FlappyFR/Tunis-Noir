"""Table unique des matières de la bibliothèque « La Goulette ».

AUCUNE texture n'est fabriquée : chaque jeu vient de Poly Haven ou d'ambientCG (licence CC0), avec
couleur + normal map + height map, en 2K minimum (4K pour les grands murs).

JEUX : nom -> dict(src, id, taille (m couverts par l'image), neutre (couleur ramenée au gris clair : la
       teinte est donnée par le matériau, donc par le jeu), k4 (version 4K livrée), prof (relief réel en
       cm), rot (image tournée de 90° pour que le fil du bois soit vertical), detoure (alpha)).
MATIERES : clé interne TN_* -> dict(slot M_*, jeu, teinte, metal (None = carte du jeu), rugosité...).
Plusieurs slots peuvent partager le même jeu : une seule image en mémoire, plusieurs couleurs.
"""


def _j(src, id_, taille, neutre=False, k4=False, prof=0.2, rot=False, detoure=False):
    return dict(src=src, id=id_, taille=taille, neutre=neutre, k4=k4, prof=prof, rot=rot, detoure=detoure)


PH, AC = "polyhaven", "ambientcg"
JEUX = {
    # murs
    "Wall_Worn": _j(PH, "worn_plaster_wall", 1.8, prof=0.8), "Wall_Stone_Bare": _j(PH, "plaster_stone_wall_02", 2.12, prof=3.0),
    "Wall_Stucco": _j(PH, "white_stucco_02", 1.8, True, prof=0.5), "Wall_Ribbed": _j(PH, "ribbed_concrete_wall", 2.0, True, prof=2.5),
    "Brick_Thin": _j(PH, "exterior_wall_cladding", 2.0, True, prof=0.8), "Wall_Hollow_Block": _j(PH, "ribbed_block_wall", 1.9, prof=1.0),
    "Wall_Red_Old": _j(PH, "red_plaster_weathered", 2.0, prof=0.3), "Tile_Mosaic": _j(PH, "rounded_square_tiled_wall", 2.0, prof=0.3),
    "Stone_Tile": _j(PH, "stone_tile_wall", 2.0, True, prof=0.3), "Wood_Crackled": _j(PH, "wood_peeling_paint_weathered", 0.76, prof=0.1, rot=True),
    "Wall_Plaster": _j(AC, "Plaster001", 2.0, True, True, 0.4),
    "Wall_Plaster_Accent": _j(AC, "Plaster007", 2.4, True, True, 0.4),
    "Wall_Peeling": _j(PH, "cracked_concrete_wall", 1.6, False, True, 1.0),
    "Wall_Damaged": _j(PH, "damaged_plaster", 1.85, False, True, 2.0),
    "Wall_Roughcast": _j(PH, "white_stucco_02", 1.8, True, False, 0.8),
    "Plaster_Trim": _j(PH, "white_plaster_02", 1.0, True, False, 0.2),
    "Plaster_Patch": _j(PH, "plaster_grey_04", 1.5, False, False, 0.4),
    "Concrete": _j(PH, "concrete_wall_008", 2.7, False, True, 0.4),
    "Brick": _j(AC, "Bricks080A", 1.5, False, True, 1.2),
    "Brick_Old": _j(PH, "red_brick_plaster_patch_02", 1.5, False, False, 2.0),
    "Stone": _j(PH, "sandstone_blocks_08", 3.0, False, False, 1.5),
    "Stone_Rubble": _j(PH, "yellow_stone_wall", 2.0, False, False, 4.0),
    "Stone_Cladding": _j(AC, "Bricks034", 1.9, False, False, 1.0),
    "Stone_Cut": _j(AC, "Concrete048", 1.6, True, False, 0.2),
    # carreaux
    "Tile_Deco": _j(AC, "Tiles099", 0.8, prof=0.15), "Tile_Deco_B": _j(AC, "Tiles100", 0.8, prof=0.15),
    "Tile_Deco_C": _j(AC, "Tiles103", 0.8, prof=0.15), "Tile_Deco_D": _j(AC, "Tiles101", 0.8, prof=0.15),
    "Glaze": _j(AC, "GlazedTerracotta003", 0.6, True, prof=0.1), "Tile_White": _j(AC, "GlazedTerracotta003", 0.8, True, prof=0.24),
    "Tile_Floor": _j(PH, "terrazzo_tiles", 2.0, prof=0.15), "Tile_Cement": _j(AC, "Tiles131", 1.5, prof=0.1),
    "Tile_Checker": _j(AC, "Tiles012", 1.6, prof=0.15), "Tile_Facade": _j(PH, "exterior_wall_cladding_02", 2.0, prof=0.4),
    "Tile_Sky": _j(AC, "Tiles132A", 1.0, prof=0.2), "Roof_Clay": _j(AC, "RoofingTiles014B", 2.9, prof=4.0),
    "Roof_Glazed": _j(AC, "RoofingTiles014B", 2.9, True, prof=4.0), "Terracotta": _j(AC, "Clay001", 0.6, True, prof=0.1),
    # métaux
    "Aluminium": _j(AC, "Plastic013A", 0.6, True, prof=0.02), "Aluminium_Dark": _j(AC, "Metal046A", 0.8, True, prof=0.02),
    "Metal_Dark": _j(AC, "Metal041A", 0.8, True, prof=0.05), "Metal_Painted": _j(AC, "PaintedMetal010", 1.2, True, prof=0.05),
    "Metal_Galvanized": _j(AC, "Metal014", 1.2, prof=0.03), "Rust": _j(AC, "Rust003", 1.0, prof=0.15),
    "Shutter_Steel": _j(PH, "painted_metal_shutter", 2.0, True, prof=1.2), "Shutter_Rusty": _j(PH, "rusted_shutter", 1.8, prof=1.2),
    "Corrugated": _j(PH, "corrugated_iron", 1.12, prof=1.8), "Corrugated_Old": _j(AC, "CorrugatedSteel005", 1.8, prof=2.0),
    "Grille_Curtain": _j(AC, "SheetMetal002", 0.4, True, prof=0.2, detoure=True), "Grille_Ventilo": _j(AC, "SheetMetal002", 1.0, True, prof=0.2, detoure=True),
    "Fence_Mesh": _j(AC, "Fence003", 0.6, prof=0.3, detoure=True), "Fence_Welded": _j(AC, "Fence008A", 1.0, True, prof=0.3, detoure=True),
    # bois
    "Paint_Door": _j(AC, "PaintedWood001", 1.0, True, prof=0.15, rot=True), "Wood_Shutter": _j(AC, "PaintedWood008A", 1.2, True, prof=0.2, rot=True),
    "Wood": _j(PH, "stained_pine", 0.9, prof=0.1, rot=True), "Wood_Dark": _j(PH, "dark_wood", 2.0, prof=0.1, rot=True),
    "Wood_Planks": _j(PH, "weathered_planks", 2.0, prof=0.8), "Wood_White": _j(AC, "PaintedWood006C", 1.2, True, prof=0.15, rot=True),
    # toits, plastiques, divers
    "Roof_Membrane": _j(PH, "bitumen", 4.0, prof=0.3), "Plastic": _j(AC, "Plastic010", 0.6, True, prof=0.02),
    "Plastic_Dark": _j(AC, "Plastic018A", 0.6, True, prof=0.03), "Plastic_Tank": _j(AC, "Plastic008", 0.8, True, prof=0.02),
    "Solar_Panel": _j(AC, "SolarPanel003", 1.3, prof=0.05), "Rubber": _j(AC, "Rubber004", 0.75, True, prof=0.05),
    # tissus, vannerie
    "Fabric_Canvas": _j(AC, "Fabric061", 0.12, True, prof=0.05), "Fabric_Stripes": _j(AC, "Fabric076", 1.0, prof=0.05),
    "Fabric_Check": _j(AC, "Fabric055", 0.5, prof=0.05), "Fabric_Check_Blue": _j(AC, "Fabric056", 0.5, prof=0.05),
    "Fabric_Linen": _j(PH, "rough_linen", 0.5, True, prof=0.05), "Fabric_Towel": _j(PH, "terry_cloth", 0.5, True, prof=0.2),
    "Rug": _j(AC, "Carpet015", 0.6, prof=0.4), "Rug_Pattern": _j(AC, "Carpet005", 0.8, prof=0.4),
    "Wicker": _j(AC, "Wicker011A", 0.35, prof=0.4), "Reed": _j(AC, "Bamboo002B", 1.8, prof=0.8),
    "Thatch": _j(PH, "thatch_roof_angled", 0.9, True, prof=1.5), "Rope": _j(AC, "Rope001", 0.2, prof=0.4),
    "Cardboard": _j(AC, "Paper006", 0.6, prof=0.03),
    # plantes
    "Palm_Bark": _j(PH, "palm_bark", 1.5, prof=1.5), "Palm_Trunk": _j(PH, "palm_tree_bark", 1.3, prof=0.8), "Bark": _j(AC, "Bark007", 1.0, prof=1.5),
    "Leaf_Oval": _j(AC, "LeafSet022", 1.0, detoure=True, prof=0.05), "Leaf_Small": _j(AC, "LeafSet001", 1.0, detoure=True, prof=0.05),
    "Leaf_Sprig": _j(AC, "LeafSet005", 1.0, detoure=True, prof=0.05), "Leaf_Vine": _j(AC, "LeafSet017", 1.0, detoure=True, prof=0.05),
    "Leaf_Blade": _j(AC, "Foliage001", 1.0, detoure=True, prof=0.05), "Leaf_Dry": _j(AC, "Foliage002", 1.0, detoure=True, prof=0.05),
    "Leaf_Grass": _j(AC, "Foliage006", 1.0, detoure=True, prof=0.05), "Flower": _j(AC, "FlowerSet001", 1.0, detoure=True, prof=0.05),
    # pierres polies, sols, intérieur
    "Marble_White": _j(AC, "Marble001", 1.6, prof=0.02), "Marble_Dark": _j(AC, "Marble016", 1.6, prof=0.02), "Granite": _j(AC, "Granite001B", 1.0, prof=0.02),
    "Sand": _j(PH, "sand_02", 2.0, prof=1.0), "Rubble": _j(PH, "concrete_debris", 2.0, prof=5.0), "Gravel": _j(PH, "gravel_stones", 3.0, prof=2.0), "Ice": _j(PH, "gravel_stones", 1.5, True, prof=1.4), "Powder": _j(PH, "park_sand", 1.1, True, prof=0.5),
    **{"Tas_" + k: _j(PH, "Tas_" + k, t, prof=p) for k, t, p in (("Orange", 0.50, 6), ("Citron", 0.48, 4.5), ("Tomate", 0.50, 5.5), ("Pomme", 0.50, 5.5), ("Piment", 0.45, 3.6), ("Figue", 0.45, 4), ("Oignon", 0.55, 6), ("Mais", 0.08, 0.4), ("Brique_Trous", 0.80, 3), ("Brique_Stries", 0.90, 0.6))},
    "Croute": _j(PH, "Croute", 0.25, prof=0.2), "Interior_Floor": _j(AC, "Tiles139", 2.0, prof=0.1), "Interior": _j(AC, "PaintedPlaster017", 2.0, True, prof=0.2),
}


def _m(slot, jeu=None, teinte=(1, 1, 1), metal=0.0, rug=0.7, alpha=1.0, emit=0.0, taille=None):
    """taille : échelle propre au slot (ex. lames d'un volet plus fines que celles d'un rideau)."""
    return dict(slot=slot, jeu=jeu, teinte=tuple(teinte), metal=metal, rug=rug, alpha=alpha, emit=emit, taille=taille)


MATIERES = {
    # --- slots déjà connus du jeu (noms inchangés) --- #
    "TN_WallPaint": _m("M_Wall_Plaster", "Wall_Plaster", (0.93, 0.91, 0.86), rug=0.85),
    "TN_WallPaint_Accent": _m("M_Wall_Plaster_Accent", "Wall_Plaster_Accent", (0.80, 0.72, 0.58), rug=0.85),
    "TN_Plaster_Trim": _m("M_Plaster_Trim", "Plaster_Trim", (0.95, 0.94, 0.91), rug=0.8),
    "TN_Plaster_Patch": _m("M_Plaster_Patch", "Plaster_Patch", rug=0.9),
    "TN_Concrete": _m("M_Concrete", "Concrete", rug=0.95),
    "TN_Brick": _m("M_Brick", "Brick", rug=0.95),
    "TN_Stone": _m("M_Stone", "Stone", rug=0.7),
    "TN_Leaf_Dry_Palm": _m("M_Leaf_Dry_Palm", "Leaf_Blade", (1.35, 1.0, 0.72), rug=0.85),
    "TN_Tile_Deco": _m("M_Tile_Deco", "Tile_Deco", (0.86, 0.97, 1.0), rug=0.3),
    "TN_Tile_Floor": _m("M_Tile_Floor", "Tile_Floor", rug=0.4),
    "TN_Tile_Roof_Green": _m("M_Tile_Roof", "Roof_Glazed", (0.13, 0.42, 0.24), rug=0.35),
    "TN_Alu_Frame": _m("M_Aluminium", "Aluminium", (0.92, 0.92, 0.91), rug=0.4),
    "TN_Alu_Coffre": _m("M_Aluminium_Brut", "Aluminium", (0.80, 0.81, 0.82), rug=0.3),
    "TN_Alu_Anodized": _m("M_Alu_Anodized", "Metal_Painted", (0.10, 0.10, 0.105), rug=0.4),
    "TN_Alu_Dark": _m("M_Aluminium_Dark", "Aluminium_Dark", (0.24, 0.24, 0.25), metal=0.7, rug=0.4),
    "TN_Glass": _m("M_Glass", None, (0.86, 0.91, 0.89), rug=0.02, alpha=0.12),
    "TN_Glass_Frosted": _m("M_Glass_Frosted", None, (0.88, 0.90, 0.90), rug=0.45, alpha=0.65),
    "TN_Glass_Edge": _m("M_Glass_FractureEdge", None, (0.93, 0.96, 0.95), rug=0.3, alpha=0.55),
    "TN_Metal_Dark": _m("M_Metal_Dark", "Metal_Dark", (0.055, 0.055, 0.06), metal=0.0, rug=0.5),
    "TN_Metal_Painted": _m("M_Metal_Painted", "Metal_Painted", (0.12, 0.30, 0.52), rug=0.5),
    "TN_Metal_Galva": _m("M_Metal_Galvanized", "Metal_Galvanized", metal=0.85, rug=0.45),
    "TN_Shutter_PVC": _m("M_PVC_Shutter", "Shutter_Steel", (0.90, 0.88, 0.82), rug=0.6, taille=1.1),
    "TN_Shutter_Wood": _m("M_Wood_Shutter", "Wood_Shutter", (0.16, 0.38, 0.62), rug=0.7),
    "TN_Wood": _m("M_Wood", "Wood", rug=0.6),
    "TN_Wood_Dark": _m("M_Wood_Dark", "Wood_Dark", rug=0.5),
    "TN_Door_Paint": _m("M_Paint_Door", "Paint_Door", (0.05, 0.22, 0.55), rug=0.6),
    "TN_Roof_Membrane": _m("M_Roof_Membrane", "Roof_Membrane", rug=0.9),
    "TN_Plastic_White": _m("M_Plastic", "Plastic", (0.92, 0.92, 0.90), rug=0.5),
    "TN_Plastic_Black": _m("M_Plastic_Dark", "Plastic_Dark", (0.05, 0.05, 0.05), rug=0.6),
    "TN_Tank_Plastic": _m("M_Plastic_Tank", "Plastic_Tank", (0.10, 0.24, 0.50), rug=0.5),
    "TN_Solar_Panel": _m("M_Solar_Panel", "Solar_Panel", metal=0.3, rug=0.15),
    "TN_Neon": _m("M_Neon", None, (0.90, 0.96, 1.0), rug=0.3, emit=9.0),      # tube blanc froid des meubles réfrigérés
    "TN_Frigo_Fond": _m("M_Frigo_Fond", None, (0.86, 0.91, 0.94), rug=0.4, emit=0.45),      # fond de vitrine allumée
    "TN_Light_Emissive": _m("M_Light_Emissive", None, (1.0, 0.86, 0.62), rug=0.3, emit=3.0),
    "TN_Led_Green": _m("M_Led_Green", None, (0.05, 0.85, 0.18), rug=0.3, emit=0.9),
    "TN_Plastic_Grey": _m("M_Plastic_Grey", "Plastic", (0.48, 0.49, 0.50), rug=0.5),
    "TN_Sign": _m("M_Sign", "Plastic", (0.78, 0.13, 0.10), rug=0.5),
    "TN_Interior": _m("M_Interior", "Interior", (0.55, 0.50, 0.43), rug=0.9),
    "TN_Fence_Mesh": _m("M_Fence_Mesh", "Fence_Mesh", metal=0.8, rug=0.5),
    "TN_Fence_Welded": _m("M_Fence_Welded", "Fence_Welded", (0.10, 0.28, 0.16), rug=0.5),
    # --- murs et pierres --- #
    "TN_Wall_Blue_Light": _m("M_Wall_Blue_Light", "Wall_Plaster", (0.62, 0.76, 0.86), rug=0.85),
    "TN_Wall_Blue_Mid": _m("M_Wall_Blue_Mid", "Wall_Plaster_Accent", (0.33, 0.56, 0.74), rug=0.85),
    "TN_Wall_Blue_Grey": _m("M_Wall_Blue_Grey", "Wall_Plaster_Accent", (0.53, 0.63, 0.70), rug=0.85),
    "TN_Wall_Peeling": _m("M_Wall_Peeling", "Wall_Peeling", rug=0.9),
    "TN_Wall_Damaged": _m("M_Wall_Damaged", "Wall_Damaged", rug=0.9),
    # deuxième relevé de matières (docs/VARIETE_BATIMENTS.md)
    "TN_Wall_Worn": _m("M_Wall_Worn", "Wall_Worn", rug=0.9), "TN_Wall_Stone_Bare": _m("M_Wall_Stone_Bare", "Wall_Stone_Bare", rug=0.92),
    "TN_Wall_Stucco": _m("M_Wall_Stucco", "Wall_Stucco", (0.86, 0.79, 0.66), rug=0.92), "TN_Wall_Ribbed": _m("M_Wall_Ribbed", "Wall_Ribbed", (0.47, 0.42, 0.37), rug=0.9),
    "TN_Brick_Pink": _m("M_Brick_Pink", "Brick_Thin", (0.70, 0.55, 0.48), rug=0.8), "TN_Wall_Hollow_Block": _m("M_Wall_Hollow_Block", "Wall_Hollow_Block", rug=0.93),
    "TN_Wall_Red_Old": _m("M_Wall_Red_Old", "Wall_Red_Old", rug=0.9), "TN_Tile_Mosaic": _m("M_Tile_Mosaic", "Tile_Mosaic", rug=0.35),
    "TN_Stone_Tile": _m("M_Stone_Tile", "Stone_Tile", (0.84, 0.77, 0.66), rug=0.4), "TN_Wood_Crackled": _m("M_Wood_Crackled", "Wood_Crackled", rug=0.8),
    "TN_Tile_Black": _m("M_Tile_Black", "Tile_White", (0.035, 0.035, 0.04), rug=0.15), "TN_Paint_Sand": _m("M_Paint_Sand", "Plaster_Trim", (0.86, 0.74, 0.50), rug=0.8),
    "TN_Wall_Roughcast": _m("M_Wall_Roughcast", "Wall_Roughcast", (0.92, 0.89, 0.82), rug=0.9),
    "TN_Paint_Blue": _m("M_Paint_Blue", "Plaster_Trim", (0.09, 0.30, 0.62), rug=0.7),
    "TN_Paint_Red": _m("M_Paint_Red", "Plaster_Trim", (0.70, 0.09, 0.08), rug=0.7),
    "TN_Paint_White": _m("M_Paint_White", "Plaster_Trim", (0.97, 0.97, 0.95), rug=0.7),
    "TN_Paint_Yellow": _m("M_Paint_Yellow", "Plaster_Trim", (0.86, 0.62, 0.08), rug=0.7),
    "TN_Paint_Black": _m("M_Paint_Black", "Plaster_Trim", (0.05, 0.05, 0.05), rug=0.7),
    "TN_Paint_Ochre": _m("M_Paint_Ochre", "Plaster_Trim", (0.76, 0.55, 0.30), rug=0.8),
    "TN_Brick_Old": _m("M_Brick_Old", "Brick_Old", rug=0.95),
    "TN_Stone_Rubble": _m("M_Stone_Rubble", "Stone_Rubble", rug=0.9),
    "TN_Stone_Cladding": _m("M_Stone_Cladding", "Stone_Cladding", rug=0.7),
    "TN_Stone_Cut": _m("M_Stone_Cut", "Stone_Cut", (0.86, 0.81, 0.70), rug=0.8),
    "TN_Marble_White": _m("M_Marble_White", "Marble_White", rug=0.25),
    "TN_Marble_Dark": _m("M_Marble_Dark", "Marble_Dark", rug=0.2),
    "TN_Granite": _m("M_Granite", "Granite", rug=0.3),
    "TN_Sand": _m("M_Sand", "Sand", rug=0.95), "TN_Sable_Tas": _m("M_Sable_Tas", "Powder", (0.74, 0.60, 0.40), rug=0.95),
    "TN_Rubble": _m("M_Rubble", "Rubble", rug=0.95),
    "TN_Interior_Floor": _m("M_Interior_Floor", "Interior_Floor", rug=0.4),
    # --- carreaux --- #
    "TN_Tile_Deco_B": _m("M_Tile_Deco_B", "Tile_Deco_B", (0.86, 0.97, 1.0), rug=0.3), "TN_Tile_Deco_C": _m("M_Tile_Deco_C", "Tile_Deco_C", (0.86, 0.97, 1.0), rug=0.3),
    "TN_Tile_Deco_D": _m("M_Tile_Deco_D", "Tile_Deco_D", (0.86, 0.97, 1.0), rug=0.3), "TN_Tile_Blue": _m("M_Tile_Blue", "Tile_White", (0.12, 0.36, 0.50), rug=0.2),
    "TN_Tile_White": _m("M_Tile_White", "Tile_White", (0.95, 0.95, 0.93), rug=0.2),
    "TN_Tile_Green": _m("M_Tile_Green", "Tile_White", (0.10, 0.42, 0.24), rug=0.2),
    "TN_Tile_Yellow": _m("M_Tile_Yellow", "Tile_White", (0.86, 0.62, 0.12), rug=0.2),
    "TN_Tile_Brown": _m("M_Tile_Brown", "Tile_White", (0.36, 0.17, 0.08), rug=0.2),
    "TN_Tile_Cement": _m("M_Tile_Cement", "Tile_Cement", rug=0.5), "TN_Tile_Checker": _m("M_Tile_Checker", "Tile_Checker", rug=0.3),
    "TN_Tile_Facade": _m("M_Tile_Facade", "Tile_Facade", rug=0.4), "TN_Tile_Sky": _m("M_Tile_Sky", "Tile_Sky", rug=0.2),
    "TN_Roof_Clay": _m("M_Roof_Clay", "Roof_Clay", rug=0.8), "TN_Terracotta": _m("M_Terracotta", "Terracotta", (0.66, 0.385, 0.265), rug=0.8),
    "TN_Ceramic_White": _m("M_Ceramic_White", "Glaze", (0.94, 0.93, 0.90), rug=0.25),
    **{"TN_Glaze_" + k: _m("M_Glaze_" + k, "Glaze", t, rug=0.2) for k, t in (("Blue", (0.10, 0.27, 0.50)), ("Green", (0.10, 0.42, 0.24)), ("Yellow", (0.86, 0.62, 0.12)), ("Brown", (0.36, 0.17, 0.08)))},
    # --- métaux --- #
    "TN_Alu_Brown": _m("M_Aluminium_Brown", "Aluminium", (0.20, 0.115, 0.07), rug=0.4),
    "TN_Alu_Panel_Blue": _m("M_Panel_Blue", "Aluminium", (0.07, 0.24, 0.55), rug=0.35),
    "TN_Metal_Clim": _m("M_Metal_Clim", "Metal_Painted", (0.90, 0.90, 0.87), rug=0.40),
    "TN_Metal_White": _m("M_Metal_White", "Metal_Painted", (0.92, 0.92, 0.90), rug=0.5),
    "TN_Metal_Green": _m("M_Metal_Green", "Metal_Painted", (0.08, 0.30, 0.17), rug=0.5),
    "TN_Metal_Red": _m("M_Metal_Red", "Metal_Painted", (0.62, 0.07, 0.06), rug=0.5),
    "TN_Metal_Yellow": _m("M_Metal_Yellow", "Metal_Painted", (0.85, 0.58, 0.05), rug=0.5),
    "TN_Metal_Black": _m("M_Metal_Black", "Metal_Painted", (0.05, 0.05, 0.055), rug=0.5),
    "TN_Metal_Grey": _m("M_Metal_Grey", "Metal_Painted", (0.42, 0.44, 0.45), rug=0.5),
    "TN_Metal_Brown": _m("M_Metal_Brown", "Metal_Painted", (0.33, 0.20, 0.08), rug=0.5),
    "TN_Metal_Gold": _m("M_Metal_Gold", "Metal_Dark", (0.80, 0.56, 0.20), metal=1.0, rug=0.35),
    "TN_Metal_Brass": _m("M_Metal_Brass", "Metal_Dark", (0.72, 0.52, 0.24), metal=1.0, rug=0.4),
    "TN_Laiton": _m("M_Laiton", "Aluminium", (0.93, 0.68, 0.27), metal=1.0, rug=0.24),      # laiton poli des plateaux : plus clair et plus brillant que la quincaillerie
    "TN_Rust": _m("M_Rust", "Rust", rug=0.9),
    "TN_Shutter_Steel": _m("M_Shutter_Steel", "Shutter_Steel", (0.62, 0.64, 0.64), metal=0.35, rug=0.5),
    "TN_Shutter_Steel_Yellow": _m("M_Shutter_Steel_Yellow", "Shutter_Steel", (0.72, 0.50, 0.12), rug=0.5),
    "TN_Shutter_Steel_Blue": _m("M_Shutter_Steel_Blue", "Shutter_Steel", (0.12, 0.30, 0.55), rug=0.5),
    "TN_Shutter_Steel_White": _m("M_Shutter_Steel_White", "Shutter_Steel", (0.90, 0.90, 0.88), rug=0.5),
    "TN_Shutter_Rusty": _m("M_Shutter_Rusty", "Shutter_Rusty", rug=0.8),
    "TN_Shutter_Alu": _m("M_Shutter_Alu", "Shutter_Steel", (0.30, 0.30, 0.31), metal=0.5, rug=0.4, taille=1.0),
    "TN_Corrugated": _m("M_Corrugated", "Corrugated", metal=0.7, rug=0.5),
    "TN_Corrugated_Old": _m("M_Corrugated_Old", "Corrugated_Old", metal=None, rug=0.7),
    "TN_Grille_Ventilo": _m("M_Grille_Ventilo", "Grille_Ventilo", (0.80, 0.785, 0.735), rug=0.5),
    "TN_Grille_Curtain": _m("M_Grille_Curtain", "Grille_Curtain", (0.62, 0.64, 0.65), metal=0.8, rug=0.4),
    "TN_Net": _m("M_Net", "Fence_Mesh", (0.12, 0.30, 0.34), rug=0.9, taille=1.1),
    # --- bois --- #
    "TN_Wood_White": _m("M_Wood_White", "Wood_White", (0.93, 0.92, 0.88), rug=0.6),
    "TN_Wood_Green": _m("M_Wood_Green", "Wood_White", (0.09, 0.30, 0.18), rug=0.6),
    "TN_Wood_Sky": _m("M_Wood_Sky", "Wood_White", (0.36, 0.60, 0.76), rug=0.6),
    "TN_Wood_Red": _m("M_Wood_Red", "Wood_White", (0.55, 0.08, 0.07), rug=0.6),
    "TN_Wood_Brown": _m("M_Wood_Brown", "Paint_Door", (0.24, 0.12, 0.06), rug=0.6),
    "TN_Wood_Planks": _m("M_Wood_Planks", "Wood_Planks", rug=0.8),
    # --- plastiques --- #
    "TN_Plastic_Red": _m("M_Plastic_Red", "Plastic", (0.68, 0.06, 0.05), rug=0.45),
    "TN_Plastic_Blue": _m("M_Plastic_Blue", "Plastic", (0.05, 0.22, 0.60), rug=0.45),
    "TN_Plastic_Green": _m("M_Plastic_Green", "Plastic", (0.06, 0.33, 0.15), rug=0.45),
    "TN_Plastic_Yellow": _m("M_Plastic_Yellow", "Plastic", (0.88, 0.66, 0.06), rug=0.45),
    "TN_Plastic_Brown": _m("M_Plastic_Brown", "Plastic", (0.25, 0.14, 0.08), rug=0.45),
    "TN_Plastic_Orange": _m("M_Plastic_Orange", "Plastic", (0.85, 0.30, 0.04), rug=0.45),
    "TN_Rubber": _m("M_Rubber", "Rubber", (0.07, 0.07, 0.07), rug=0.8),
    # --- tissus --- #
    "TN_Fabric_White": _m("M_Fabric_White", "Fabric_Canvas", (0.92, 0.90, 0.85), rug=0.9),
    "TN_Fabric_Red": _m("M_Fabric_Red", "Fabric_Canvas", (0.60, 0.07, 0.07), rug=0.9),
    "TN_Fabric_Blue": _m("M_Fabric_Blue", "Fabric_Canvas", (0.07, 0.23, 0.52), rug=0.9),
    "TN_Fabric_Green": _m("M_Fabric_Green", "Fabric_Canvas", (0.07, 0.29, 0.17), rug=0.9),
    "TN_Fabric_Beige": _m("M_Fabric_Beige", "Fabric_Canvas", (0.76, 0.65, 0.46), rug=0.9),
    "TN_Fabric_Black": _m("M_Fabric_Black", "Fabric_Canvas", (0.05, 0.05, 0.055), rug=0.9),
    "TN_Fabric_Stripes": _m("M_Fabric_Stripes", "Fabric_Stripes", rug=0.9),
    "TN_Fabric_Check": _m("M_Fabric_Check", "Fabric_Check", rug=0.9), "TN_Fabric_Check_Blue": _m("M_Fabric_Check_Blue", "Fabric_Check_Blue", rug=0.9),
    "TN_Fabric_Linen": _m("M_Fabric_Linen", "Fabric_Linen", (0.86, 0.80, 0.70), rug=0.9),
    "TN_Fabric_Pink": _m("M_Fabric_Pink", "Fabric_Linen", (0.80, 0.42, 0.48), rug=0.9),
    "TN_Fabric_Sky": _m("M_Fabric_Sky", "Fabric_Linen", (0.45, 0.66, 0.80), rug=0.9),
    "TN_Linen_White": _m("M_Linen_White", "Fabric_Linen", (0.68, 0.68, 0.65), rug=0.7, taille=0.30), "TN_Linen_Red": _m("M_Linen_Red", "Fabric_Linen", (0.52, 0.15, 0.12), rug=0.7, taille=0.30), "TN_Linen_Check": _m("M_Linen_Check", "Fabric_Check", (0.90, 0.88, 0.85), rug=0.7, taille=0.16), "TN_Linen_Stripes": _m("M_Linen_Stripes", "Fabric_Stripes", (0.90, 0.89, 0.86), rug=0.7, taille=0.22), "TN_Soap_Olive": _m("M_Soap_Olive", "Plastic", (0.37, 0.37, 0.21), rug=1.0), "TN_Soap_Foam": _m("M_Soap_Foam", "Plastic", (0.90, 0.92, 0.93), rug=0.25),      # linge mouillé
    "TN_Towel": _m("M_Fabric_Towel", "Fabric_Towel", (0.80, 0.30, 0.16), rug=0.95),
    "TN_Rug": _m("M_Rug", "Rug", rug=0.95), "TN_Rug_Pattern": _m("M_Rug_Pattern", "Rug_Pattern", rug=0.95),
    # --- vannerie, corde, carton --- #
    "TN_Wicker": _m("M_Wicker", "Wicker", rug=0.7), "TN_Reed": _m("M_Reed", "Reed", rug=0.8), "TN_Thatch": _m("M_Thatch", "Thatch", (0.66, 0.52, 0.32), rug=0.95),
    "TN_Rope": _m("M_Rope", "Rope", rug=0.95), "TN_Cardboard": _m("M_Cardboard", "Cardboard", rug=0.9),
    # --- plantes --- #
    "TN_Palm_Bark": _m("M_Palm_Bark", "Palm_Bark", rug=0.95), "TN_Palm_Chaux": _m("M_Palm_Chaux", "Thatch", (0.90, 0.88, 0.83), rug=0.95), "TN_Palm_Trunk": _m("M_Palm_Trunk", "Palm_Trunk", rug=0.95),
    "TN_Bark": _m("M_Bark", "Bark", (0.62, 0.55, 0.47), rug=0.95),
    "TN_Leaf_Oval": _m("M_Leaf_Oval", "Leaf_Oval", (0.55, 0.68, 0.48), rug=0.6), "TN_Leaf_Small": _m("M_Leaf_Small", "Leaf_Small", (0.62, 0.72, 0.52), rug=0.6),
    "TN_Leaf_Olive": _m("M_Leaf_Olive", "Leaf_Small", (0.58, 0.64, 0.50), rug=0.6),
    "TN_Leaf_Sprig": _m("M_Leaf_Sprig", "Leaf_Sprig", (0.50, 0.66, 0.46), rug=0.6), "TN_Leaf_Vine": _m("M_Leaf_Vine", "Leaf_Vine", (0.62, 0.74, 0.55), rug=0.6),
    "TN_Leaf_Blade": _m("M_Leaf_Blade", "Leaf_Blade", (1.05, 1.10, 0.85), rug=0.6), "TN_Leaf_Dry": _m("M_Leaf_Dry", "Leaf_Dry", rug=0.8),
    "TN_Leaf_Grass": _m("M_Leaf_Grass", "Leaf_Grass", rug=0.7), "TN_Flower": _m("M_Flower", "Flower", rug=0.7),
    "TN_Petal_Pink": _m("M_Petal_Pink", "Leaf_Oval", (2.1, 0.12, 2.9), rug=0.7), "TN_Petal_Red": _m("M_Petal_Red", "Leaf_Oval", (2.0, 0.07, 0.6), rug=0.7),
    "TN_Screen_Off": _m("M_Screen_Off", None, (0.17, 0.20, 0.18), rug=0.08),
    "TN_Net_Core": _m("M_Net_Core", "Fabric_Canvas", (0.05, 0.13, 0.15), rug=0.95),
    "TN_Wood_Raw": _m("M_Wood_Raw", "Wood_Planks", (1.9, 1.55, 1.15), rug=0.85),
    "TN_Leaf_Core": _m("M_Leaf_Core", "Plastic_Dark", (0.16, 0.26, 0.10), rug=0.95), "TN_Leaf_Mimosa": _m("M_Leaf_Mimosa", "Flower", (1.2, 0.95, 0.10), rug=0.8),
    "TN_Leaf_Dead": _m("M_Leaf_Dead", "Leaf_Oval", (1.05, 0.50, 0.55), rug=0.9),
    "TN_Petal_White": _m("M_Petal_White", "Flower", (1.15, 1.18, 1.25), rug=0.7),
    "TN_Agave": _m("M_Agave", "Plastic_Dark", (0.24, 0.36, 0.27), rug=0.55), "TN_Cactus": _m("M_Cactus", "Plastic_Dark", (0.20, 0.33, 0.14), rug=0.65),
    "TN_Soil": _m("M_Soil", "Sand", (0.38, 0.27, 0.20), rug=0.95), "TN_Water_Soap": _m("M_Water_Soap", None, (0.45, 0.53, 0.55), rug=0.08, alpha=0.9), "TN_Huile": _m("M_Huile", None, (0.62, 0.42, 0.10), rug=0.05, alpha=0.8), "TN_The": _m("M_The", None, (0.55, 0.38, 0.10), rug=0.05, alpha=0.8), "TN_Charbon": _m("M_Charbon", "Ice", (0.20, 0.19, 0.185), rug=0.9), "TN_Water": _m("M_Water", None, (0.12, 0.30, 0.32), rug=0.05, alpha=0.6),
    # --- nourriture (étals) : relief et grain d'une peau, couleur unie --- #
    "TN_Food_Orange": _m("M_Food_Orange", "Plastic_Dark", (0.90, 0.38, 0.05), rug=0.5), "TN_Food_Red": _m("M_Food_Red", "Plastic_Dark", (0.62, 0.06, 0.05), rug=0.35),
    "TN_Food_Green": _m("M_Food_Green", "Plastic_Dark", (0.20, 0.38, 0.08), rug=0.5), "TN_Food_Yellow": _m("M_Food_Yellow", "Plastic_Dark", (0.86, 0.66, 0.10), rug=0.5),
    "TN_Food_Bread": _m("M_Food_Bread", "Terracotta", (0.80, 0.52, 0.24), rug=0.85), "TN_Croute": _m("M_Croute", "Croute", rug=0.6), "TN_Fish": _m("M_Fish", "Metal_Dark", (0.60, 0.65, 0.70), metal=0.4, rug=0.3),
    "TN_Dirt_Ice": _m("M_Ice", "Ice", (0.86, 0.92, 0.95), rug=0.2), "TN_Gravel": _m("M_Gravel", "Gravel", rug=0.9),
    **{"TN_Tas_" + k: _m("M_Tas_" + k, "Tas_" + k, rug=0.5) for k in ("Orange", "Citron", "Tomate", "Pomme", "Piment", "Figue", "Oignon")}, "TN_Mais": _m("M_Mais", "Tas_Mais", rug=0.45), "TN_Mais_Grille": _m("M_Mais_Grille", "Tas_Mais", (0.45, 0.30, 0.18), rug=0.6),
    "TN_Brique_Trous": _m("M_Brique_Trous", "Tas_Brique_Trous", rug=0.8), "TN_Brique_Stries": _m("M_Brique_Stries", "Tas_Brique_Stries", rug=0.8),
    **{"TN_Epice_" + k: _m("M_Epice_" + k, "Powder", t, rug=0.95) for k, t in (("Paprika", (0.68, 0.17, 0.07)), ("Curcuma", (0.86, 0.56, 0.08)), ("Cumin", (0.52, 0.37, 0.20)), ("Menthe", (0.33, 0.38, 0.16)), ("Harissa", (0.50, 0.09, 0.05)), ("Sel", (0.90, 0.88, 0.84)))},
}

RAMEAUX = ("Ficus", "Olivier", "Oranger", "Laurier", "Bougainville", "Bougainville_Vert", "Haie", "Vigne", "Cypres", "Araucaria", "Poivrier", "Mimosa", "Hibiscus", "Sec", "Palme", "Eventail")
for _r in RAMEAUX:                                                      # rameaux photographiés (rameaux_photo.py)
    JEUX["Ram_" + _r] = _j(AC, "LeafSet022", 1.0, detoure=True, prof=0.05)
    MATIERES["TN_Ram_" + _r] = _m("M_Ram_" + _r, "Ram_" + _r, rug=0.6)

# objets scannés (cuire_scans.py) : clé -> (scan, couleur de remplacement, seulement la peinture verte)
SCANS = {"TN_Scan_" + n: (n, None, False) for n in ("clim", "clim_rouille", "fut", "carton", "ciment", "tele", "pneu", "ardoise", "sac", "chaise", "chaise_b", "borne", "citron", "pomme", "figue", "oignon", "pasteque", "pain", "ballon", "pot_a", "pot_b", "pot_c", "pot_bleu", "jerrican", "balai", "canon", "panier", "panier_b", "pelle", "caillou", "caillou_b", "rocher", "caisse_plastique", "etagere", "poissons", "journaux", "cartes", "produits")}
SCANS.update({"TN_Scan_canape": ("canape", (0.31, 0.19, 0.13), False), "TN_Scan_armoire": ("armoire", (0.60, 0.61, 0.58), True), "TN_Scan_armoire_Creme": ("armoire", (0.84, 0.82, 0.74), True)})
SCANS.update({"TN_Scan_caisse_verte": ("caisse_plastique", (0.13, 0.36, 0.20), False), "TN_Scan_caisse_bleue": ("caisse_plastique", (0.12, 0.25, 0.48), False), "TN_Scan_gravat": ("rocher", (0.52, 0.49, 0.44), False), "TN_Scan_orange": ("citron", (0.88, 0.53, 0.0), False), "TN_Scan_melon": ("citron", (0.93, 0.76, 0.22), False), "TN_Scan_tomate": ("pomme", (0.72, 0.085, 0.045), False), "TN_Scan_figue_mure": ("figue", (0.84, 0.43, 0.16), False), "TN_Scan_figue_violette": ("figue", (0.30, 0.15, 0.24), False), "TN_Scan_oignon": ("oignon", (0.70, 0.37, 0.12), False), "TN_Scan_piment": ("figue", (0.17, 0.33, 0.11), False)})
SCANS.update({f"TN_Scan_pot_{c}": (n, t, False) for c, n, t in (("vert", "pot_a", (0.16, 0.36, 0.24)), ("ocre", "pot_b", (0.80, 0.52, 0.20)), ("terre", "pot_c", (0.72, 0.38, 0.24)), ("ciel", "pot_a", (0.30, 0.55, 0.74)))})
SCANS.update({f"TN_Scan_jerrican_{c}": ("jerrican", t, False) for c, t in (("Jaune", (0.86, 0.66, 0.12)), ("Bleu", (0.16, 0.34, 0.62)))})
for _n in ("chaise", "chaise_b"):
    SCANS.update({f"TN_Scan_{_n}_{c}": (_n, t, False) for c, t in (("Bleu", (0.20, 0.38, 0.62)), ("Vert", (0.20, 0.42, 0.30)), ("Rouge", (0.62, 0.17, 0.13)))})
for _k in SCANS:
    MATIERES[_k] = _m("M" + _k[2:], rug=0.7)

# souplesse, masse volumique, comportement, chanfrein, pas de densification (voir deform.py) par famille de slot
PHYS_PAR_JEU = {
    "bend": ("Metal", "Rust", "Corrugated", "Shutter_Steel", "Shutter_Rusty", "Fence", "Grille_Curtain", "Aluminium"),
    "bend_break": ("Plastic", "Rubber"), "splinter": ("Paint_Door", "Wood"),
    "cloth": ("Fabric", "Rug", "Rope", "Wicker", "Reed", "Thatch", "Cardboard"), "plant": ("Leaf", "Ram_", "Flower", "Palm", "Bark"),
}
DETOURES = {k for k, m in MATIERES.items() if m["jeu"] and JEUX[m["jeu"]]["detoure"]}
FIL_VERTICAL = {k for k, m in MATIERES.items() if m["jeu"] and (m["jeu"].startswith("Wood") or m["jeu"] == "Paint_Door")}
