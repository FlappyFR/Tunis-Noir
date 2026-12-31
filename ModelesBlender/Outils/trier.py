"""Classe les modèles existants dans docs/TRI_MODELES.csv (partie 2 de MODELES_REALISTES.md). python -I trier.py <manifest.json> <sortie.csv>

Budgets de triangles : partie 11 du document, par famille. Le script est la liste complète du travail, rien n'est effacé.
"""
import collections
import csv
import json
import re
import sys

# préfixe de nom -> (budget de triangles LOD0, matières)
BUDGET = [("FENCE_Wall_DiscCross", 4200), ("FENCE_Wall_LowScrollGrille", 5200), ("FENCE_Wall_GreenRidge", 2800), ("STREET_Barrier_SidewalkHoop", 3000), ("STREET_Kerb_RedWhite", 1500), ("STREET_Bollard_Yellow", 700), ("STREET_Drain_KerbInlet", 700), ("STREET_Sign_Direction", 1600), ("PLANT_Agave_Flowering", 3400), ("PLANT_PricklyPear", 5600), ("SHOP_Fixture_Mannequin", 3000), ("BALC_Balconette", 2300), ("PLANT_Tree_FalsePepper", 5200), ("ROOF_Parapet_BalusterWindow", 2600), ("ROOF_MinaretBalcony", 4200), ("ROOF_RebarStarters", 1500), ("ROOF_Pergola_ConcreteStepped", 1500), ("DET_Downpipe_MeterBox", 1500), ("FACADE_Band_Cornice_RedTiles", 1900), ("GARAGE_Front_Carved", 5200), ("GARAGE_Front_Bank", 3600), ("BALC_CurvedScroll", 9000), ("RAIL_DiamondScroll", 1500), ("BALC_TwinColumns", 5600), ("RAIL_BrickBalusters", 1300), ("FENCE_Gate_DoubleArchedScroll", 4200), ("FENCE_Gate_DoubleDiamond", 2600), ("FENCE_Gate_PedestrianArched", 1100), ("SHUT_SixLeaf_PF", 2600), ("SHUT_SixLeaf", 2200), ("SHUT_LiftFlap", 1900), ("SHUT_RollerCrooked", 900), ("SHUT_Curved", 1100), ("DOOR_TwinGlass", 4600), ("DOOR_Coffers", 1500), ("DOOR_Ribbon", 2000), ("DOOR_FanArch", 2000), ("DOOR_ServiceWave", 1700), ("WIN_WaveGrille", 2600), ("WIN_DiamondGrille", 1800), ("WIN_GreekStone", 4200), ("WIN_Ringed", 2200), ("WIN_SandSurround", 1400), ("WIN_GreyStrip", 1200), ("WIN_BrickedUp", 1300), ("WIN_Boarded", 1200), ("WIN_Empty", 1100), ("WIN_StairLattice", 1600), ("WIN_FlowerPanes", 3000), ("BALC_MuretClaustra", 4200), ("BALC_Rounded_W300_D110", 3000), ("BALC_HalfMoon", 3800), ("BALC_Planter", 1700), ("ROOF_PigeonLoft", 2600), ("ROOF_Pergola_Reed", 3000), ("ROOF_Tank_Stand", 2400), ("ROOF_Tank_Pair", 3200), ("ROOF_Trellis", 1700), ("ROOF_AerialMast", 1400), ("ITEM_Medicine_Box", 700), ("ITEM_Medicine_Blister", 1800), ("ITEM_Medicine_BloodPressure", 2600), ("ITEM_Cash_", 1300), ("ITEM_CashRegister_Key", 400), ("TERR_Seat_Stool", 1300), ("TERR_Table_PlasticRound", 2400), ("TERR_Table_BrassTray", 2600), ("TERR_Table_Tablecloth", 2200), ("TERR_Set_PlasticRound", 4500), ("TERR_Set_Restaurant", 6400), ("SHOP_Fixture_DrinksFridge", 6500), ("SHOP_Fixture_Firewood", 6500), ("LIFE_StreetGoal", 1500), ("PORT_Gear_FishBoxes", 3800), ("PORT_Gear_FishingRods", 3200), ("RAIL_AtticVases", 1700), ("RAIL_TileClaustra", 1700), ("RAIL_Cover_Rug", 1400), ("SHOP_Fixture_BirdCage", 2600), ("SHOP_Fixture_Scale", 1900), ("SHOP_Fixture_IceCream", 4200), ("SHOP_Fixture_DrinksFridge", 4500), ("SHOP_Fixture_Firewood", 4200), ("SHOP_Fixture_PastryCase", 7500), ("SHOP_Stall_Rugs", 3000), ("SHOP_Stall_BeachToys", 6500), ("DET_AC_Window", 1500), ("DET_GasWater", 1500), ("DET_Intercom", 1500), ("DET_StreetLamp", 1300), ("DET_DoorBell", 700), ("DET_DoorCurtain_Strips", 1800), ("SIGN_Banner", 1300), ("SIGN_Totem", 900), ("STREET_Lamp_Road", 1800), ("STREET_Barrier_Lifting", 1100), ("STREET_Kiosk_Ice", 3400), ("FENCE_Gate_DoubleScroll", 9000), ("FENCE_Gate_PedestrianScroll", 4000), ("FENCE_Gate_PedestrianSun", 3600), ("SHUT_Mashrabiya", 11000), ("DOOR_IronFlower", 3500), ("DOOR_Keyhole", 2100), ("FACADE_Column_Doric", 1400), ("FACADE_Bay_Rounded", 1600), ("FACADE_Screen_Honeycomb", 1200), ("PLANT_Tree_Fi", 9000), ("PLANT_Tree_Oran", 9000), ("PLANT_Tree_O", 9000), ("PLANT_Tree_H", 7000), ("PLANT_Tree_Mimosa", 8000), ("PLANT_Tree_Bare", 5000), ("PLANT_Hedge", 3600), ("PLANT_Bougain", 3600), ("PLANT_Vine", 2600), ("PLANT_Potted_Geranium", 2200), ("PLANT_Prickly", 2800), ("FACADE_Column_Marble", 2600), ("FACADE_Column_Twin", 3600), ("FACADE_Column_Round", 1100), ("FACADE_TileHood", 1900), ("FACADE_Band_Cornice_G", 1700), ("FACADE_Band_Frieze_Waves", 1300), ("FACADE_Pediment", 1300), ("FACADE_Blocked_Block", 900), ("STREET_Bollard_Chain", 3600), ("STREET_TrafficLight_Mast", 2600), ("STREET_TrafficLight", 1600), ("STREET_Pole_Transformer", 2000), ("STREET_Pole", 1500), ("STREET_PostBox", 1200), ("SIGN_Projecting_Barber", 1300), ("SIGN_Projecting_Pharmacy", 900), ("ROOF_WaterTank", 2400), ("ROOF_Solar", 2200), ("ROOF_Dish", 1500), ("DET_Dish", 1500), ("DET_WaterPipe", 1300), ("DET_Cable_Sag", 1300), ("DET_WallLight_Lantern", 900), ("DET_HouseNumber", 900), ("RAIL_Grille_Window_Waves", 3000), ("RAIL_Grille_Window_Flowers", 3400), ("TERR_Service", 2800), ("SHOP_Cart_PricklyPear", 8500), ("SHOP_Cart", 4200), ("SIGN_Road_", 900), ("PORT_Net_Pile", 5200), ("RUIN_BrokenColumn", 2400), ("SHOP_Tray_Jasmine", 2800), ("SHOP_Fixture_WaterPacks", 7000), ("TERR_Seat_Sedari", 2600), ("TERR_Service_FishMeal", 1600), ("ROOF_Life_Clutter", 1900), ("FACADE_Console_Carved", 2200), ("STREET_PhoneBooth", 1500), ("STREET_Barrier_Crowd", 1500), ("FACADE_Column_Twisted", 3300), ("SHOP_Fixture_Mannequin", 2600), ("STREET_Fuel_Pump", 2200), ("SIGN_FeatherFlag", 900), ("FACADE_Panel_TreeVase", 2000), ("FACADE_Pilaster_Gilded", 1800), ("STREET_ATM", 1200), ("FACADE_Column_Twisted", 2700), ("SHOP_Fixture_Mannequin", 2600), ("STREET_Fuel_Pump", 2200), ("SIGN_FeatherFlag", 900), ("FACADE_Panel_TreeVase", 2000), ("FACADE_Pilaster_Gilded", 1800), ("STREET_ATM", 1200), ("DOOR_Step_Stair", 700), ("FACADE_Surround_Arched", 560), ("ITEM_Pharmacy_Shelf_Full", 9000), ("ITEM_Pharmacy_Row", 2600), ("ITEM_Pharmacy_Shelf", 900), ("ITEM_Pharmacy_Drawer_Full", 1800), ("ITEM_Pharmacy_Drawer", 700), ("ITEM_Pharmacy_Fridge_Body", 2600), ("ITEM_Medicine_Box", 120), ("ITEM_Medicine", 1400), ("ITEM_CashRegister_Body", 6500), ("ITEM_CashRegister_Closed", 5500), ("ITEM_CashRegister_Drawer", 1200), ("ITEM_CashRegister_Tray", 2600), ("ITEM_CashRegister_Key", 300), ("ITEM_Cash", 900), ("ITEM_", 4000), ("DOOR_StuddedKhoukha", 5200), ("DOOR_Traditional", 5200), ("DOOR_MetalDouble", 1700), ("DOOR_WroughtIron", 1750), ("DOOR_SunDouble", 1950), ("GARAGE_ShopShutter", 1400), ("GARAGE_RollUp", 1100), ("STREET_Lamp_CastIron_1", 7500), ("STREET_Lamp_CastIron_2", 13500), ("STREET_Lamp_CastIron_3", 19000), ("RAIL_Hearts", 6200), ("SHUT_PersienneFlap", 1600), ("WIN_TallWhite", 1250), ("WIN_TallBlue", 1250), ("SHOP_Cart_Corn", 3600), ("DET_Awning", 2000), ("GARAGE_ShopShutter", 1300), ("GARAGE_Front", 2900), ("DET_AC_Split", 2900), ("AWN_Folding", 4600), ("RAIL_Grille_Window_Curved", 1700), ("FACADE_Band_Cornice_Genoise", 450), ("FACADE_Band_Cornice_GreenTiles", 460), ("FACADE_Column_Twisted", 1000), ("FACADE_Claustra", 1000), ("FACADE_Screen_Scales", 1500), ("FACADE_Screen", 1000), ("WIN_Pane", 550), ("WIN_GlassBlocks", 800), ("WIN_Onion", 1700), ("WIN_SegmentBarred", 1400), ("WIN_", 900), ("SHUT_Persienne", 1300), ("SHUT_Mashrabiya", 1200), ("SHUT_FoldingSteel", 900), ("SHUT_", 600), ("DOOR_Step_Stair_Straight_H300", 600), ("DOOR_Step", 460), ("DOOR_ScrollDouble", 2750), ("DOOR_TallScroll", 2500), ("DOOR_ArchedBlue", 6800), ("DOOR_IronFlower", 2900), ("DOOR_", 1500), ("GARAGE_Front", 2900), ("GARAGE_", 900), ("BALC_Corbels", 2600), ("BALC_MuretClaustra", 2600), ("BALC_", 1500), ("RAIL_Post", 120),
          ("RAIL_Cover", 600), ("RAIL_Grille_Window_Circles", 2800), ("RAIL_Grille_Window_Hearts", 2600), ("RAIL_Hearts", 3400), ("RAIL_Grille", 1500), ("RAIL_", 900), ("FACADE_Band_Frieze", 600), ("FACADE_Band_Cornice_Modillions", 1900), ("FACADE_Band_Cornice", 900), ("FACADE_Band", 300), ("FACADE_Panel_TreeVase", 1500), ("FACADE_Arcade", 1900), ("FACADE_Column", 800), ("FACADE_Surround", 500), ("FACADE_", 900), ("FENCE_Gate_DoubleScroll", 3200), ("FENCE_Gate_DoubleCircles", 9000), ("FENCE_Gate_Double", 2000), ("FENCE_Gate", 1500), ("FENCE_", 600),
          ("DET_GasBottle", 1500), ("DET_AC", 800), ("DET_Dish", 800), ("DET_ExhaustDuct", 760), ("DET_", 600), ("AWN_Terrace", 3000), ("AWN_", 900), ("ROOF_Parapet", 600), ("ROOF_Slab", 100), ("ROOF_StairRoom", 1500), ("ROOF_StairHead_Domed", 1700), ("ROOF_Dome_Ribbed", 4600), ("ROOF_Dome", 1600), ("ROOF_Extension", 2000), ("ROOF_Pergola", 1200), ("ROOF_WaterTank", 1500), ("ROOF_Tank", 1700), ("ROOF_", 1000), ("SIGN_LightBox", 1200), ("SIGN_Road", 400), ("SIGN_", 600),
          ("STREET_Lamp_CastIron_1", 3400), ("STREET_Lamp_CastIron_2", 5800), ("STREET_Lamp_CastIron_3", 7600), ("STREET_Bollard_Sphere", 1600), ("STREET_Fuel_Canopy", 1300), ("STREET_Kiosk", 2500), ("SIGN_Fascia", 900), ("STREET_BusShelter", 1500), ("STREET_Fountain", 1500), ("STREET_Lamp_StringLights", 1400), ("STREET_TrafficLight_Mast", 1200), ("STREET_", 900), ("TERR_Seat_PlasticStack", 2000), ("TERR_Set_Straw", 4900), ("TERR_Set_Restaurant", 4900), ("TERR_Set", 2500), ("TERR_Chicha", 1100), ("TERR_Parasol_Thatch", 2200), ("TERR_Parasol", 1500), ("TERR_", 900), ("SHOP_Crate_Melon", 1250), ("SHOP_Stall_Fruit", 62000), ("SHOP_Crate_Fruit", 6000), ("SHOP_Crate_Watermelon", 2200), ("SHOP_Cart_PricklyPear", 7000), ("SHOP_Stall_Fish", 5000), ("SHOP_Stall_Pottery", 4200), ("SHOP_Stall_Baskets", 6000), ("SHOP_Stall_BeachToys", 5200), ("SHOP_Stall", 3000), ("SHOP_Cart", 2500), ("SHOP_Fixture_FirewoodBundles", 2450), ("SHOP_Fixture_PastryCase", 4200), ("SHOP_Fixture", 1950), ("SHOP_", 900),
          ("PORT_OctopusPots", 4800), ("PORT_Float_Floats", 2600), ("PORT_Net", 2800), ("PORT_Beach_ReedBar", 2200), ("PORT_Float", 2200), ("PORT_Gear_QuayCrane", 2400), ("PORT_Gear_Anchor", 2400), ("PORT_", 1500), ("PLANT_Tree", 4000), ("PLANT_Palm_Date", 7200), ("PLANT_Palm_Headless", 4000), ("PLANT_Palm", 3000), ("PLANT_Bougain", 2000), ("PLANT_Agave", 1500), ("PLANT_Prickly", 1800), ("PLANT_", 1200), ("LIFE_WashBasin", 18000), ("LIFE_WaterJar", 1700), ("LIFE_Kanoun", 4200), ("LIFE_OldSofa", 3000), ("LIFE_DoorstepShoes", 2600), ("LIFE_MarketTrolley", 1900), ("LIFE_OldWashing", 1700), ("LIFE_CardGame", 1300), ("LIFE_CableSpool", 1900), ("LIFE_Tyres", 1900), ("LIFE_Jerrycans", 1400), ("LIFE_", 900), ("SITE_Scaffold", 1500), ("SITE_BrickPallet", 1000), ("SITE_ConcreteMixer", 9500), ("SITE_Wheelbarrow", 1700), ("SITE_Skip", 1700), ("SITE_", 900), ("RUIN_ShedFrame", 2600), ("RUIN_Rubble_Large", 4200), ("RUIN_Collapsed", 12000), ("RUIN_", 1900), ("LAND_", 8000)]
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


# taille changée exprès par rapport à l'ancienne bibliothèque : (largeur, profondeur, hauteur), raison
TAILLE_VOULUE = {
    "DOOR_Traditional_D2150x240": ((1.98, 0.331, 2.66), "arc en pierre continu : l'ancien était fait de segments droits plus bas de 9 cm"),
    "STREET_Barrier_Lifting": ((4.37, 0.48, 1.05), "la lisse passe devant le coffre, sur un vrai axe"),
    "DOOR_Step_Ramp_W120": ((1.2, 2.955, 1.222), "pente ramenée de 20 % à 11 % : un fauteuil roulant peut la monter"),
}
