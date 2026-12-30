"""Planche de vérification : chaque témoin à 50 cm et à 3 m, sa dernière note et le défaut restant. python planche_verif.py -> docs/Planches_Realistes/VERIFICATION.html"""
import html
import json
import os
import sys

R = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
P = os.path.join(R, "docs", "Preuves")
NOMS = {"GARAGE_Front_BlueShutter_SH280x270": "Façade de garage, rideau bleu", "TERR_Set_StrawSky_4": "Terrasse de café, paille et bleu", "PORT_Gear_Anchor": "Ancre", "RAIL_Hearts_Seg050": "Grille à cœurs",
        "DET_AC_Split_Large": "Climatiseur", "SIGN_LightBox_W260": "Enseigne lumineuse", "SITE_ConcreteMixer": "Bétonnière", "LAND_Monument_AnchorFountain": "Fontaine à l'ancre", "FENCE_Gate_DoubleCircles_GD300x200": "Portail à cercles",
        "WIN_TallWhite_WM120x130": "Fenêtre blanche", "SHUT_PersienneFlap_WM120x130": "Persienne", "FACADE_Band_Cornice_Modillions_W300": "Corniche à modillons", "BALC_Corbels_W300_D100": "Balcon sur consoles",
        "DOOR_ArchedBlue_D2150x240": "Porte bleue en arc", "RAIL_Grille_Window_Curved_WM120x130": "Grille de fenêtre bombée", "ROOF_Parapet_MerlonsFrieze_Stepped_W100": "Bord de toit à merlons", "STREET_Lamp_CastIron_3": "Lampadaire à trois lanternes",
        "SHOP_Stall_Fruit": "Étal de fruits", "LIFE_WashBasin": "Bassine et linge", "RUIN_CollapsedSlab": "Dalle effondrée", "AWN_Folding_W240": "Auvent de boutique"}
CHOIX = {"SHOP_Crate_Watermelon": "Caisse de pastèques", "LIFE_KanounBrazier": "Brasero et théière", "ROOF_Dome_Koubba_220": "Coupole blanche", "DOOR_StuddedKhoukha_D2150x240": "Porte cloutée", "DOOR_GlazedAlu_D1100x220": "Porte vitrée en alu",
         "WIN_Onion_WM120x130": "Fenêtre en bulbe", "SHUT_Mashrabiya_WM120x130": "Moucharabieh", "BALC_MuretClaustra_W300_D100": "Balcon à claustras", "RAIL_Zellige_Seg050": "Garde-corps à zellige", "AWN_Terrace_W400": "Auvent de terrasse",
         "GARAGE_Front_Hanout_SH280x270": "Façade de petite épicerie", "SIGN_Fascia_W240": "Bandeau de boutique", "TERR_Parasol_Thatch_Beach": "Parasol de paille", "STREET_Kiosk_News": "Kiosque à journaux", "STREET_Bench_Zellige": "Banc à zellige",
         "DET_GasBottle": "Bouteille de gaz", "LIFE_OldSofa": "Vieux canapé", "PLANT_Bougainvillea_W240": "Bougainvillier", "FENCE_Gate_DoubleWoodBlue_GD300x200": "Portail en bois bleu", "PORT_Beach_BathHut": "Cabine de plage"}
SEL = "--choix" in sys.argv                                                  # page courte : une pièce au moins par grande catégorie, sans note
if SEL:
    NOMS = {k: v for k, v in CHOIX.items() if os.path.exists(os.path.join(P, k, "3_3m.jpg"))}
N = json.load(open(os.path.join(P, "notes.json"), encoding="utf-8"))
L = []
for i, (k, nom) in enumerate(NOMS.items(), 1):
    d = (N.get(k) or [{"note": "?", "manque": "pas encore noté"}])[-1]
    t = int(max([os.path.getmtime(os.path.join(P, k, f)) for f in ("2_50cm.jpg", "3_3m.jpg") if os.path.exists(os.path.join(P, k, f))] or [0]))
    im = "".join(f'<a href="../Preuves/{k}/{f}"><img src="../Preuves/{k}/{f}?{t}" alt="{html.escape(nom)}, {c}" loading="lazy"><span>{c}</span></a>' for f, c in (("2_50cm.jpg", "à 50 cm"), ("3_3m.jpg", "à 3 m")))
    L.append(f'<article><header><b>{i}</b><h2>{html.escape(nom)}</h2><strong class="{"ok" if d.get("recu") else "non"}">{"" if SEL else str(d["note"]) + "/16"}</strong></header><div class="im">{im}</div>{"" if SEL else "<p>Reste : " + html.escape(d.get("manque", "")) + ".</p>"}<small>{k}</small></article>')
S = os.path.join(R, "docs", "Planches_Realistes")
os.makedirs(S, exist_ok=True)
open(os.path.join(S, "SELECTION.html" if SEL else "VERIFICATION.html"), "w", encoding="utf-8", newline="\n").write("""<!DOCTYPE html><html lang="fr"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>Vérification des modèles</title><style>
body{margin:0;padding:28px;background:#1d2023;color:#e9e6df;font:16px/1.5 system-ui,sans-serif}h1{margin:0 0 4px;font-size:28px}body>p{margin:0 0 24px;max-width:70ch;color:#b9b5ab}
main{display:grid;grid-template-columns:repeat(auto-fill,minmax(min(100%,620px),1fr));gap:24px}article{background:#282c30;border-radius:8px;overflow:hidden}header{display:flex;align-items:center;gap:12px;padding:12px 16px}
header b{color:#8fb8d6;font-size:20px}h2{margin:0;font-size:19px;flex:1}strong{font-size:18px}.ok{color:#8fd19a}.non{color:#f0b35a}.im{display:grid;grid-template-columns:1fr 1fr;gap:2px}a{position:relative;display:block}img{width:100%;display:block}
span{position:absolute;left:8px;bottom:8px;background:#000a;color:#fff;padding:1px 8px;border-radius:4px;font-size:13px}article p{margin:10px 16px 0}small{display:block;margin:4px 16px 14px;color:#a09c92}</style>
<h1>""" + ("20 pièces à regarder" if SEL else "Vérification des 21 modèles") + """</h1><p>""" + ("Une pièce au moins par grande catégorie. Dis-moi les numéros qui ne te plaisent pas et pourquoi : la remarque sera appliquée à toutes les pièces du même genre. Un clic agrandit l'image." if SEL else """Dis-moi les numéros à refaire et ce qui ne va pas : ton avis passe avant la note. Vert : validé. Orange : pas encore. Un clic agrandit l'image.""") + """</p><main>""" + "".join(L) + "</main></html>")
print("ok", len(L), "modèles,", sum(bool((N.get(k) or [{}])[-1].get("recu")) for k in NOMS), "validés")
