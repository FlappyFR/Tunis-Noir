"""Refait une famille de pièces : anciennes formes, nouvelle finition (finition.py), images photographiées (matieres_pieces.py).

    blender -b --factory-startup -P refaire.py -- <CODE> [--noms=expression] [--sortie=chemin.blend] [--essai]

<CODE> : WIN, DOOR, SHUT... Un fichier Pieces/<CODE>.blend par famille, une fiche Pieces/<CODE>.json (dimensions, triangles, matières).
Mêmes noms, mêmes dimensions que la liste docs/TRI_MODELES.csv ; ni mur, ni véhicule.
"""
import csv
import importlib
import json
import math
import os
import re
import sys
import time

ICI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, ICI)
import bpy                                                               # noqa: E402
from mathutils import Matrix                                             # noqa: E402

import finition                                                          # noqa: E402
import groupes                                                           # noqa: E402
import traces                                                            # noqa: E402
import trier                                                             # noqa: E402
import tn_kit                                                            # noqa: E402
from tn_kit import aides, assembly, core, deform, etats, kit as K, reglages, weathering   # noqa: E402

RACINE = groupes.RACINE
PROJET = os.path.dirname(RACINE)
CTX = finition.CTX
# modules à lancer pour chaque famille
MODULES = {
    "AWN": ["g_photos", "g_toits"],
    "BALC": ["grilles", "fences", "boundary", "balconies", "g_garde"],
    "DET": ["details", "g_photos", "g_portes", "g_toits2"],
    "DOOR": ["doors", "g_portes"],
    "FACADE": ["walls", "facades", "g_facades", "g_toits2"],
    "FENCE": ["grilles", "fences", "boundary", "balconies", "g_devantures", "g_garde", "g_photos", "g_rue2"],
    "GARAGE": ["garages", "g_devantures"],
    "ITEM": ["g_objets", "g_pharmacie"],
    "LAND": ["g_vie"],
    "LIFE": ["g_vie"],
    "PLANT": ["g_photos", "g_plantes"],
    "PORT": ["g_port"],
    "RAIL": ["grilles", "fences", "boundary", "balconies", "g_garde", "g_photos", "g_volets"],
    "ROOF": ["roofs", "g_facades", "g_photos", "g_toits", "g_toits2"],
    "RUIN": ["g_photos", "g_vie"],
    "SHOP": ["g_boutique", "g_photos"],
    "SHUT": ["shutters", "g_volets"],
    "SIGN": ["g_photos", "g_rue"],
    "SITE": ["g_vie"],
    "STREET": ["g_photos", "g_rue", "g_rue2"],
    "TERR": ["g_boutique", "g_photos"],
    "WALL": ["walls", "facades"],
    "WIN": ["windows", "g_fenetres"],
}
SUR_MUR = {"WIN", "SHUT", "DOOR", "GARAGE", "BALC", "DET", "AWN", "FACADE"}
AU_SOL = {"DOOR", "GARAGE", "FENCE", "STREET", "TERR", "SHOP", "ITEM", "PORT", "LIFE", "SITE", "LAND", "RUIN"}
RACCORD = re.compile(r"^(RAIL_|FENCE_|FACADE_Band|FACADE_Corner|ROOF_Parapet|BALC_)")
SANS_LIMITE = re.compile(r"^LAND_")
PARTAGE = {"Glass", "Hinges"}


def liste():
    p = os.path.join(PROJET, "docs", "TRI_MODELES.csv")
    return {r["Modele"]: r for r in csv.DictReader(open(p, encoding="utf-8-sig"), delimiter=";")}


def nom_de(famille, variante, suffixe=""):
    cat, pre = K.FAMILIES[famille]
    return K.CODES[cat] + "_" + "_".join(K.opening_token(t) for t in (pre + variante).split("_")) + suffixe


class Travail:
    def __init__(self, code, motif=None):
        self.code, self.motif = code, re.compile(motif) if motif else None
        self.tri = liste()
        self.bilan = {}

    def garder(self, nom, famille):
        if famille in PARTAGE:
            return True
        t = self.tri.get(nom)
        return bool(t) and nom.startswith(self.code + "_") and not t["Classe"].startswith("Mur") and (self.motif is None or bool(self.motif.search(nom)))


T = None


def contexte(nom, famille, tags, meta, pivots):
    cat = nom.split("_")[0]
    v = {k: meta[k] for k in ("w", "h") if k in meta}
    CTX.update(coups=set(), nom=nom, cat=cat, mur=cat in SUR_MUR or (cat in ("RAIL",) and "Grille" in nom) or "wall" in tags, sol=cat in AU_SOL and "upper" not in tags, ouverture=(v["w"], v["h"]) if len(v) == 2 and cat in ("WIN", "DOOR", "GARAGE") else None,
               reste=0, piece="", chanfrein=True, pivots=pivots, raccord=bool(RACCORD.match(nom)), bas_mur=False, coupe=0.5 if cat in ("DOOR", "GARAGE") else 0.0, lame_cassee=None, poignee=None)


def niveau_pour(nom, fabriques, budget):
    """La forme la plus fine qui tient dans le budget, sans jamais faire disparaître une partie entière."""
    reglages.PLAFOND = (9.0, 9.0)
    tous = None
    for i in [-1, *range(len(reglages.NIVEAUX))]:
        reglages.FIN, i = i < 0, max(i, 0)
        reglages.niveau(i)
        CTX["lame_cassee"], CTX["niveau"] = None, i
        L = fabriques()
        pleins = {q for q, m in L if m.f}
        if tous is None:
            tous = pleins
        elif pleins != tous:
            reglages.PLAFOND = reglages.NIVEAUX[i - 1][3:5]
            reglages.niveau(i)
            L = fabriques()
        t = finition.compter(L)
        if reglages.FIN and t > budget * 0.90:
            continue
        if t <= budget * 0.97:
            break
        if i == 1 and CTX["coupe"] and t > budget * 1.5:                 # trop lourd : les coupes de masques sautent d'abord
            CTX["coupe"] = 0.0
    CTX["lame_cassee"] = None
    CTX["reste"] = max(0, budget - t)
    return i, t


_replay = core.MB.replay


def replay(self, lod=0, *a, **k):
    fin = reglages.FIN
    if lod:
        reglages.FIN = False
        reglages.niveau(CTX["niveau"] + (1 if lod == 1 else 3))
    try:
        return _replay(self, lod, *a, **k)
    finally:
        reglages.FIN = fin
        reglages.niveau(CTX.get("niveau", 0))


def budget_de(nom, famille):
    if famille in PARTAGE:
        return 60
    return 100000 if SANS_LIMITE.match(nom) else trier.budget(nom)


_add = K.Kit.add


def add(self, family, variant, mb, tags=(), meta=None, anchors=(), subdir=None, lod_source=None):
    nom = nom_de(family, variant)
    if not T.garder(nom, family) or nom in self.objects:
        return None
    t0 = time.time()
    contexte(nom, family, set(tags), meta or {}, {nom: ((0, 0, 0), "")})
    CTX["niveau"] = 0

    def rejouer():
        m = _replay(mb, 0)
        m.ops = mb.ops
        return m
    if nom.startswith("PLANT_") or any(q[0] == "scan" for q in mb.ops):  # feuillage neuf, objets scannés : ramenés exactement aux dimensions de la liste
        for _ in range(2):
            lo, hi = rejouer().bounds()
            q = T.tri[nom]
            S = Matrix.Diagonal([float(q[c].replace(",", ".")) / max(1e-3, b - a) for c, a, b in zip(("Largeur_m", "Profondeur_m", "Hauteur_m"), lo, hi)] + [1.0])
            mb.ops = [(n, x, k, S @ M) for n, x, k, M in mb.ops]
        mb = rejouer()
    b, ech = budget_de(nom, family), (1.0, 1.0, 1.0)
    i, t = niveau_pour(nom, lambda: [(nom, rejouer())], b)
    if family not in PARTAGE and (not SANS_LIMITE.match(nom) or "Turret" in nom):               # la simplification a pu rogner un rond ou un bord : retour aux dimensions de la liste
        lo, hi = rejouer().bounds()
        E = [float(T.tri[nom][c].replace(",", ".")) / max(1e-3, v - u) for c, u, v in zip(("Largeur_m", "Profondeur_m", "Hauteur_m"), lo, hi)]
        if any(abs(x - 1) > 0.004 for x in E) and all(0.85 < x < 1.18 for x in E):
            S, ech = Matrix.Diagonal(E + [1.0]), E
            mb.ops = [(n, x, k, S @ M) for n, x, k, M in mb.ops]
            niveau_pour(nom, lambda: [(nom, rejouer())], b)
    o = _add(self, family, variant, rejouer(), tags, meta, anchors, subdir, lod_source)
    if family not in PARTAGE:
        suite(self, nom, i, b, t0, ech)
    return o


_ens = assembly.add_assembly


def add_assembly(kit, family, variant, asm, tags=(), meta=None, anchors=(), subdir="Frames", suffix="", kind="interactive"):
    nom = nom_de(family, variant, suffix)
    if not T.garder(nom, family) or nom in kit.objects:
        return None
    t0 = time.time()
    rideau(nom, asm, meta or {})
    contexte(nom, family, set(tags), meta or {}, {f"{nom}_{p['name']}": (tuple(p["pivot"]), p["name"]) for p in asm.parts})
    CTX["niveau"] = 0
    h = next((p for p in asm.parts if p["name"].startswith("Handle")), None)
    CTX["poignee"] = tuple(h["pivot"]) if h else None
    b = budget_de(nom, family)
    fixes = sum(max(12, 4 * p.get("carreaux", (1, 1))[0] * p.get("carreaux", (1, 1))[1]) for p in asm.parts if p["glass"]) + sum(len(kit.objects[p["shared"][0]].data.polygons) * 2 for p in asm.parts if p["shared"] and p["shared"][0] in kit.objects)

    def tous():
        return [(f"{nom}_{p['name']}", core.transformed([(p["mb"], Matrix.Translation(-p["pivot"]))])) for p in asm.parts if p["mb"] is not None and not p["glass"] and not p["shared"]]
    i, t = niveau_pour(nom, tous, b - fixes)
    o = _ens(kit, family, variant, asm, tags, meta, anchors, subdir, suffix, kind)
    suite(kit, nom, i, b, t0)
    return o


def rideau(nom, asm, meta):
    """Derrière la vitre : un voilage, un rideau tiré à moitié ou un store baissé, puis le fond sombre. Une fenêtre sur cinq reste nue."""
    I = next((p for p in asm.parts if p["name"] == "Interior"), None)
    if I is None or not asm.has_glass() or not nom.startswith(("WIN_", "DOOR_")) or "w" not in meta:
        return
    r = finition._rnd(nom, "rideau")
    w, h, k = meta["w"], meta["h"], r.random()
    y, z0, mb = 0.205, 0.02 if h > 1.8 else 0.0, I["mb"]
    n = max(4, min(9, round(w / 0.16)))
    if nom.startswith("DOOR_"):
        n = 3
    if nom.startswith("DOOR_"):
        k *= 0.6                                                         # une porte vitrée a presque toujours un voilage
    if k < 0.42:                                                         # voilage sur toute la largeur
        aides.pli(mb, 0.01, w - 0.01, z0, h - 0.01, y, "TN_Fabric_Linen", amp=0.022)
    elif k < 0.66:                                                       # deux pans écartés
        for a, b in ((0.01, w * r.uniform(0.18, 0.34)), (w * r.uniform(0.68, 0.84), w - 0.01)):
            aides.pli(mb, a, b, z0, h - 0.01, y, "TN_Fabric_Linen", amp=0.030, part=0.5)
    elif k < 0.80:                                                       # store à demi baissé
        aides.pli(mb, 0.01, w - 0.01, h * r.uniform(0.35, 0.7), h - 0.01, y, "TN_Fabric_Linen", amp=0.004, jeu=0.008)


def suite(kit, nom, niv, budget, t0, ech=(1.0, 1.0, 1.0)):
    """Traces sur le mur, mesures, contrôle des dimensions."""
    e = kit.entries[-1]
    o = kit.objects[nom]
    q = T.tri[nom]
    dims = [float(q[c].replace(",", ".")) for c in ("Largeur_m", "Profondeur_m", "Hauteur_m")]
    if nom in trier.TAILLE_VOULUE:
        dims = list(trier.TAILLE_VOULUE[nom][0] or dims)
    ecart = max(abs(a - b) for a, b in zip(e["size"], dims))
    rel = max((abs(a - b) / max(b, 0.05) for a, b in zip(e["size"], dims)))
    if e["meta"].get("coulures"):                                         # portail : pas de mur derrière, mais ses propres coulures
        traces.SUR_PIECE[nom] = e["meta"]["coulures"]
    if CTX["mur"] or traces.SUR_PIECE.get(nom) or traces.EAU.get(nom):
        if CTX["cat"] == "BALC":
            P = [o.matrix_world @ v.co - o.matrix_world.translation for v in o.data.vertices] if o.type == "MESH" else []
            e["meta"]["_sous_dalle"] = round(min((p.z for p in P if p.x < e["bounds_min"][0] + 0.03), default=e["bounds_min"][2]), 3)
        t = traces.poser(nom, CTX["cat"], e["bounds_min"], e["bounds_max"], e["meta"], set(e["tags"]) | ({"fer"} if any("Metal" in m for m in e["materials"]) else set()), e["anchors"], {p["name"] for p in e.get("parts", [])}, ech)
        if t:
            t.parent = o
            for c in o.users_collection:
                c.objects.link(t)
    e["budget"], e["niveau"] = budget, niv
    T.bilan[nom] = dict(tris=e["lods"], budget=budget, niveau=niv, dims=e["size"], attendu=dims, ecart_mm=round(ecart * 1000), ecart_rel=round(rel, 3), matieres=e["materials"], s=round(time.time() - t0, 1))
    depasse = " DEPASSE" if (e["triangles"] or 0) > budget * 1.001 else ""
    print(f"PIECE {nom} {e['lods']['LOD0']}/{budget} LOD1 {e['lods']['LOD1']} LOD2 {e['lods']['LOD2']} niveau {niv} écart {round(ecart * 1000)} mm {round(time.time() - t0, 1)} s{depasse}", flush=True)


def regler_usure():
    """Chaque pièce porte UN nombre « usure », de 0 (propre) à 1 (abandonnée), 0,4 par défaut. On le règle sur la racine : les morceaux, les LOD et les traces sur le mur suivent."""
    L = [o for o in bpy.data.objects if o.type == "MESH" and ".UCX_" not in o.name]
    T0 = {}
    for o in L:
        r = o
        while r.parent:
            r = r.parent
        if r is o and ".LOD" in o.name:
            r = bpy.data.objects.get(o.name.split(".LOD")[0], o)
        T0[o] = r
    for o in set(L) | set(T0.values()):
        groupes.regler(o)
        if o.name.startswith(("ITEM_", "TERR_Service_", "SHOP_Tray_", "SHOP_Fixture_WaterPacks", "SIGN_FeatherFlag")):                                    # objet d'intérieur, à l'abri : presque propre
            for k in groupes.REGLAGES:
                o[k] = 0.10
        for k, d in groupes.REGLAGES.items():
            o.id_properties_ui(k).update(min=0.0, max=1.0, soft_min=0.0, soft_max=1.0, default=groupes.NORMALE, description=d)
    for o, r in T0.items():
        if r is not o:
            for k in groupes.REGLAGES:
                d = o.driver_add(f'["{k}"]').driver
                d.type = "SUM"
                v = d.variables.new()
                v.type = "SINGLE_PROP"
                v.targets[0].id, v.targets[0].data_path = r, f'["{k}"]'


def main():
    global T
    a = sys.argv[sys.argv.index("--") + 1:]
    o = {x[2:].split("=")[0]: (x.split("=", 1) + ["oui"])[1] for x in a if x.startswith("--")}
    code = [x for x in a if not x.startswith("--")][0]
    T = Travail(code, o.get("noms"))
    t0 = time.time()
    for x in list(bpy.data.objects):
        bpy.data.objects.remove(x, do_unlink=True)
    for m in list(bpy.data.materials):
        bpy.data.materials.remove(m)
    # les anciennes règles de souplesse et de salissure sont remplacées par finition.py
    deform.anchor = lambda *a, **k: None
    weathering.apply = lambda *a, **k: None
    core.MB.replay = replay
    K.Kit.add = add
    assembly.add_assembly = add_assembly
    k = K.Kit("Library")
    mods = o["modules"].split(",") if "modules" in o else MODULES[code]
    for m in mods:
        M = importlib.import_module("tn_kit." + m)
        for g in list(sys.modules.values()):                             # les modules ont copié la fonction à l'import
            if getattr(g, "__name__", "").startswith("tn_kit.") and getattr(g, "add_assembly", None) is _ens:
                g.add_assembly = add_assembly
        avant = len(k.entries)
        M.build(k)
        if m == "g_fenetres" and code == "SHUT":
            M.build_volets(k)
        print("MODULE", m, len(k.entries) - avant, "pièces", round(time.time() - t0), "s", flush=True)
    for e in [e for e in k.entries if e["family"] in PARTAGE]:
        n = e["name"]
        for x in [x for x in bpy.data.objects if x.name == n or x.name.startswith((n + ".LOD", n + ".UCX"))]:
            bpy.data.objects.remove(x, do_unlink=True)
        k.objects.pop(n)
        k.entries.remove(e)
    for e in k.entries:
        if e["meta"].get("couleurs"):
            e["meta"]["couleurs"] = [{core.SLOTS[p]: core.SLOTS[q] for p, q in c.items()} for c in e["meta"]["couleurs"]]
    etats.appliquer(k)
    tn_kit.mark_assets(k)
    k.scene.name = "Library"
    regler_usure()
    sortie = o.get("sortie") or os.path.join(RACINE, "Pieces", code + ".blend")
    os.makedirs(os.path.dirname(sortie), exist_ok=True)
    bpy.data.libraries.write(sortie, {k.scene}, compress=True, path_remap="RELATIVE_ALL")
    json.dump(dict(famille=code, pieces=k.entries, bilan=T.bilan), open(sortie[:-6] + ".json", "w", encoding="utf-8"), ensure_ascii=False)
    att = {n for n in T.tri if T.garder(n, "")}
    print("MANQUE", sorted(att - set(k.objects)))
    print("FAMILLE", code, len(k.entries), "pièces", sum(e["triangles"] or 0 for e in k.entries), "triangles, faces cachées retirées", finition.BILAN["cachees"], "arêtes cassées", finition.BILAN["chanfreins"], round(time.time() - t0), "s", flush=True)


if __name__ == "__main__":
    main()
