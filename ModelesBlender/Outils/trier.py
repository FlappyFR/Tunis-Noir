"""Classe les modèles existants dans docs/TRI_MODELES.csv (partie 2 de MODELES_REALISTES.md). python -I trier.py <manifest.json> <sortie.csv>

Budgets de triangles : partie 11 du document, par famille. Le script est la liste complète du travail, rien n'est effacé.
"""
import collections
import csv
import json
import re
import sys

# préfixe de nom -> (budget de triangles LOD0, matières)
BUDGET = [("FACADE_Band_Cornice_Genoise", 450), ("FACADE_Claustra", 1000), ("FACADE_Screen_Scales", 1500), ("FACADE_Screen", 1000), ("WIN_Pane", 550), ("WIN_GlassBlocks", 800), ("WIN_", 900), ("SHUT_Persienne", 1300), ("SHUT_Mashrabiya", 1200), ("SHUT_FoldingSteel", 900), ("SHUT_", 600), ("DOOR_Step", 400), ("DOOR_ScrollDouble", 2500), ("DOOR_TallScroll", 2500), ("DOOR_IronFlower", 2600), ("DOOR_", 1500), ("GARAGE_Front", 1500), ("GARAGE_", 900), ("BALC_", 1500), ("RAIL_Post", 120),
          ("RAIL_Cover", 600), ("RAIL_Grille_Window_Circles", 2200), ("RAIL_Grille_Window_Hearts", 2000), ("RAIL_Hearts", 1100), ("RAIL_Grille", 1500), ("RAIL_", 900), ("FACADE_Band_Frieze", 600), ("FACADE_Band", 300), ("FACADE_Arcade", 1200), ("FACADE_Column", 800), ("FACADE_Surround", 500), ("FACADE_", 900), ("FENCE_Gate_DoubleScroll", 3200), ("FENCE_Gate_Double", 2000), ("FENCE_Gate", 1500), ("FENCE_", 600),
          ("DET_AC", 800), ("DET_Dish", 800), ("DET_", 600), ("AWN_", 900), ("ROOF_Parapet", 600), ("ROOF_Slab", 100), ("ROOF_StairRoom", 1500), ("ROOF_Extension", 2000), ("ROOF_Pergola", 1200), ("ROOF_", 1000), ("SIGN_Road", 400), ("SIGN_", 600),
          ("STREET_Lamp_CastIron_1", 1800), ("STREET_Lamp_CastIron_2", 2400), ("STREET_Lamp_CastIron_3", 3000), ("STREET_Kiosk", 2500), ("STREET_BusShelter", 1500), ("STREET_", 900), ("TERR_Seat_PlasticStack", 2000), ("TERR_Set", 2500), ("TERR_Parasol", 900), ("TERR_", 900), ("SHOP_Stall", 3000), ("SHOP_Cart", 2500), ("SHOP_Fixture", 1500), ("SHOP_", 900),
          ("PORT_", 1500), ("PLANT_Tree", 4000), ("PLANT_Palm", 3000), ("PLANT_Bougain", 2000), ("PLANT_Agave", 1500), ("PLANT_Prickly", 1800), ("PLANT_", 1200), ("LIFE_", 900), ("SITE_Scaffold", 1500), ("SITE_BrickPallet", 1000), ("SITE_", 900), ("RUIN_", 1200), ("LAND_", 8000)]
# murs : seule leur matière est gardée
MURS = re.compile(r"^(WALL_|FACADE_Clad_|FACADE_Wall|FENCE_Wall_|RUIN_Wall)")
# un modèle Poly Haven (CC0, scanné ou soigné) fait mieux
REMPLACE = {"DET_AC": "exterior_aircon_unit", "DET_ElectricMeterBox": "power_box_01", "DET_WallLight": "industrial_wall_lamp / industrial_wall_sconce", "DET_Planter": "planter_box_01..03", "DET_GasBottle": "small_lpg_tank",
            "GARAGE_ShopShutter": "rollershutter_door (relief)", "SHUT_RollerPVC": "rollershutter_window_01..03 (relief)", "STREET_Lamp": "street_lamp_01 / street_lamp_02", "STREET_Cabinet": "utility_box_01 / utility_box_02",
            "STREET_Pole": "modular_electricity_poles", "STREET_Barrier": "concrete_road_barrier", "STREET_Bench": "painted_wooden_bench / modular_street_seating", "STREET_Hydrant": "fire_hydrant", "STREET_Manhole": "water_manhole_cover",
            "STREET_Trash": "trashbag", "STREET_Bin": "metal_trash_can", "TERR_Seat_Plastic": "plastic_monobloc_chair_01", "TERR_Set": "outdoor_table_chair_set_01", "LIFE_OldSofa": "sofa_02", "LIFE_OldTelevision": "Television_01",
            "LIFE_Tyres": "old_tyre", "LIFE_Jerrycans": "plastic_jerrycan", "LIFE_CardboardBoxes": "cardboard_box_01", "LIFE_BroomBucket": "wooden_broom / wooden_bucket_01", "SITE_CementBags": "cement_bag", "SITE_Ladder": "wooden_ladder",
            "SHOP_Crate": "wooden_crate_01 / plastic_crate_01..03", "SIGN_Chalkboard": "standing_chalkboard_01", "PLANT_Potted": "potted_plant_01/02/04 + planter_pot_clay", "PLANT_Tree": "island_tree_02 / tree_small_02 (matières)",
            "PLANT_Hedge": "shrub_02", "PLANT_Weeds": "weed_plant_02 / grass_medium_01"}
# silhouette trop pauvre pour être seulement rhabillée
REFAIRE = re.compile(r"^(PLANT_Bougainvillea|PLANT_Vine|PLANT_Palm|PLANT_PricklyPear|PLANT_Agave|PLANT_Cycas|SHUT_CanvasBlind|AWN_|DET_Awning|DET_DoorCurtain|LIFE_Pallets|SITE_SandPile|SITE_GravelPile|RUIN_Rubble|RUIN_Collapsed|RUIN_Fallen|PORT_Net|ROOF_Clothesline)")


def budget(n):
    return next(b for p, b in BUDGET if n.startswith(p))


def classe(m):
    n, t = m["name"], m["triangles"] or 0
    b = budget(n) if not MURS.match(n) else 0
    if MURS.match(n):
        return "Mur : matière seulement", b, "aucun mur n'est modélisé ; sa matière passe sur le panneau d'essai"
    r = next((v for k, v in REMPLACE.items() if n.startswith(k)), None)
    if r:
        return "À remplacer", b, "meilleure source : " + r + " (Poly Haven, CC0) ; dimensions et nom gardés"
    if REFAIRE.match(n):
        return "À refaire", b, "silhouette trop raide ou trop régulière"
    if t > b:
        return "À simplifier", b, f"{t} triangles pour {b} : relief fin à passer dans les images"
    return "À habiller", b, "bonne forme ; UV, matières, arêtes et usure à refaire"


def main(src, dst):
    M = json.load(open(src, encoding="utf-8"))["modules"]
    c = collections.Counter()
    with open(dst, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.writer(f, delimiter=";")
        w.writerow(["Modele", "Famille", "Classe", "Largeur_m", "Profondeur_m", "Hauteur_m", "Triangles_avant", "Budget", "Pourquoi"])
        for m in sorted(M, key=lambda m: m["name"]):
            k, b, p = classe(m)
            c[k] += 1
            w.writerow([m["name"], m["name"].split("_")[0], k, *[str(x).replace(".", ",") for x in m["size"]], m["triangles"], b or "", p])
    print(len(M), "modèles :", dict(c))


if __name__ == "__main__":
    main(*sys.argv[1:])
