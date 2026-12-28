"""L'inventaire de la bibliothèque de façades : une liste et des planches d'images (docs/BATIMENTS.md, partie 1).

Ne change jamais la bibliothèque : le fichier ouvert doit être une copie, et rien n'est enregistré.

    blender -b copie.blend -P Outils/Ville/InventairePieces.py -- <manifest.json> <dossier docs> <liste des pièces du jeu> [liste | planches | tout] [Walls,Doors...]
"""
import bpy, csv, json, math, os, sys
from mathutils import Matrix, Vector

arguments = sys.argv[sys.argv.index("--") + 1:]
MANIFESTE, DOCS, DU_JEU, QUOI = arguments[0], arguments[1], arguments[2], arguments[3] if len(arguments) > 3 else "tout"
SEULEMENT = arguments[4].split(",") if len(arguments) > 4 else None
PAR_PLANCHE, COLONNES = 24, 6
NOMS = {"Walls": "Murs", "Facades": "Décors de façade", "Windows": "Fenêtres", "Doors": "Portes", "GarageDoors": "Garages et rideaux de fer", "Shutters": "Volets", "Fences": "Clôtures",
        "Railings": "Garde-corps et grilles", "Balconies": "Balcons", "Roofs": "Toits", "Details": "Détails", "BuildingShapes": "Gabarits"}

modules = json.load(open(MANIFESTE, encoding="utf8"))["modules"]
du_jeu = {l.split("\t")[0] for l in open(DU_JEU, encoding="utf8").read().split("\n") if l}


def garder(m):
    """Ni les versions allégées, ni les collisions, ni les repères."""
    return m.type == "MESH" and "UCX_" not in m.name and ".LOD" not in m.name and "_LOD" not in m.name


def objets(nom):
    """Les maillages d'une pièce, avec leur place dans le repère de la pièce."""
    o = bpy.data.objects.get(nom)
    if o is not None:
        base = o.matrix_world.inverted()
        return o, [(m, base @ m.matrix_world) for m in [o, *o.children_recursive] if garder(m)]
    c = bpy.data.collections.get(nom)
    if c is not None:
        return None, [(m, m.matrix_world.copy()) for m in c.all_objects if garder(m)]
    return None, []


def boite(liste):
    points = [t @ Vector(p) for m, t in liste for p in m.bound_box]
    if not points: return Vector(), Vector()
    return Vector([min(p[i] for p in points) for i in range(3)]), Vector([max(p[i] for p in points) for i in range(3)])


def inventaire():
    lignes, soucis = [], 0
    for x in modules:
        o, liste = objets(x["name"])
        problemes = []
        bas, haut = boite(liste)
        triangles = 0
        for m, _ in liste:
            m.data.calc_loop_triangles(); triangles += len(m.data.loop_triangles)
        if not liste: problemes.append("absente du fichier Blender")
        echelle = "oui" if all(all(abs(s - 1) < 1e-4 for s in m.scale) for m, _ in liste) else "non"
        if echelle == "non": problemes.append("échelle non appliquée")
        if any(not m.data.uv_layers for m, _ in liste): problemes.append("sans dépliage UV")
        attendu = Vector(x["size"])
        if liste and max(abs(a - b) for a, b in zip(haut - bas, attendu)) > 0.02: problemes.append("taille différente du manifeste")
        if x.get("lods") and triangles and triangles > 12000: problemes.append("très lourde")
        soucis += bool(problemes)
        lignes.append([x["name"], NOMS.get(x["category"], x["category"]), x["family"], *[f"{v:.3f}" for v in attendu], triangles or x["triangles"], " ".join(x["materials"]),
                       "bas gauche, face extérieure" if x["category"] in ("Walls", "Facades", "Windows", "Doors", "GarageDoors", "Shutters") else "point de pose", "extérieur vers -Y (Blender), +Z (Unity)", echelle,
                       "oui" if x["name"] in du_jeu else "non", ", ".join(problemes)])
    with open(os.path.join(DOCS, "INVENTAIRE_PIECES.csv"), "w", encoding="utf-8-sig", newline="") as f:
        e = csv.writer(f, delimiter=";")
        e.writerow(["nom", "categorie", "collection", "largeur_m", "profondeur_m", "hauteur_m", "triangles", "materiaux", "origine", "orientation", "echelle_appliquee", "dans_le_jeu", "probleme"])
        e.writerows(lignes)
    print("INVENTAIRE", len(lignes), "pièces,", soucis, "avec un problème")


# ------------------------------------------------------------------ les planches
def matiere(nom, couleur):
    m = bpy.data.materials.new(nom); m.diffuse_color = couleur; return m


def silhouette(encre):
    """Une personne de 1,75 m, en silhouette plate : c'est elle qui donne l'échelle."""
    def ovale(cx, cz, rx, rz, n=20): return [(cx + rx * math.cos(a * 2 * math.pi / n), 0, cz + rz * math.sin(a * 2 * math.pi / n)) for a in range(n)]
    formes = [ovale(0, 1.635, 0.085, 0.115), [(-0.05, 0, 1.55), (0.05, 0, 1.55), (0.05, 0, 1.44), (-0.05, 0, 1.44)], [(-0.21, 0, 1.45), (0.21, 0, 1.45), (0.16, 0, 0.90), (-0.16, 0, 0.90)],
              [(-0.28, 0, 0.80), (-0.21, 0, 0.80), (-0.17, 0, 1.44), (-0.23, 0, 1.43)], [(0.28, 0, 0.80), (0.21, 0, 0.80), (0.17, 0, 1.44), (0.23, 0, 1.43)],
              [(-0.16, 0, 0.92), (-0.01, 0, 0.92), (-0.04, 0, 0.0), (-0.13, 0, 0.0)], [(0.16, 0, 0.92), (0.01, 0, 0.92), (0.04, 0, 0.0), (0.13, 0, 0.0)]]
    p, f = [], []
    for forme in formes: f.append(list(range(len(p), len(p) + len(forme)))); p += forme
    m = bpy.data.meshes.new("Silhouette"); m.from_pydata(p, [], f); m.materials.append(encre); return m


def planches():
    dossier = os.path.join(DOCS, "Planches"); os.makedirs(dossier, exist_ok=True)
    scene = bpy.data.scenes.new("Planches"); r = scene.render
    r.engine = "BLENDER_WORKBENCH"; r.image_settings.file_format = "JPEG"; r.image_settings.quality = 88; r.film_transparent = False
    scene.view_settings.view_transform = "Standard"
    o = scene.display.shading; o.light = "STUDIO"; o.color_type = "MATERIAL"; o.show_cavity = True; o.cavity_type = "BOTH"; o.show_object_outline = True; o.background_type = "VIEWPORT"; o.background_color = (0.86, 0.86, 0.84)
    scene.display.render_aa = "8"
    encre, pale = matiere("Encre", (0.03, 0.03, 0.03, 1)), matiere("Silhouette", (0.80, 0.25, 0.12, 1)); humain = silhouette(pale)
    cam = bpy.data.objects.new("Oeil", bpy.data.cameras.new("Oeil")); cam.data.type = "ORTHO"; cam.data.clip_end = 5000; scene.collection.objects.link(cam); scene.camera = cam
    vue = Matrix.Rotation(math.radians(20), 4, "X") @ Matrix.Rotation(math.radians(28), 4, "Z")  # la pièce tourne, la caméra reste droite
    total = 0
    for categorie in SEULEMENT or NOMS:
        pieces = sorted((x for x in modules if x["category"] == categorie), key=lambda x: (max(x["size"]) > 6, max(x["size"]) > 3.2, max(x["size"]) > 1.2, x["family"], x["name"]))
        for debut in range(0, len(pieces), PAR_PLANCHE):
            lot, poses, plus_l, plus_h = pieces[debut:debut + PAR_PLANCHE], [], 0.9, 1.9
            for x in lot:
                _, liste = objets(x["name"]); coins = [vue @ (t @ Vector(p)) for m, t in liste for p in m.bound_box] or [Vector()]
                bas = Vector([min(c[i] for c in coins) for i in range(3)]); haut = Vector([max(c[i] for c in coins) for i in range(3)]); poses.append((x, liste, bas, haut)); plus_l = max(plus_l, haut.x - bas.x); plus_h = max(plus_h, haut.z - bas.z)
            l, h = plus_l * 1.12 + 0.5, plus_h * 1.06; texte = max(l * 0.036, h * 0.02); h += texte * 3.2; lignes = math.ceil(len(lot) / COLONNES); faits = []
            def mettre(nom, donnees, place):
                n = bpy.data.objects.new(nom, donnees); n.matrix_world = place; scene.collection.objects.link(n); faits.append(n); return n
            def ecrire(t, x, z, taille):
                c = bpy.data.curves.new("Texte", "FONT"); c.body = t; c.size = taille; c.materials.append(encre); mettre("Texte", c, Matrix.Translation((x, -400, z)) @ Matrix.Rotation(math.pi / 2, 4, "X"))
            for k, (x, liste, bas, haut) in enumerate(poses):
                cx, cz = (k % COLONNES) * l, -(k // COLONNES) * h
                for m, t in liste: mettre(m.name, m.data, Matrix.Translation((cx + l * 0.5 - (bas.x + haut.x) / 2 + 0.2, 0, cz - bas.z)) @ vue @ t)
                mettre("Silhouette", humain, Matrix.Translation((cx + 0.32, -300, cz)))
                nom = x["name"]; ecrire(f"{debut + k + 1}", cx + l * 0.03, cz + plus_h * 1.0 - texte * 0.4, texte * 1.7); ecrire(nom if len(nom) < 44 else nom[:43] + "…", cx + l * 0.03, cz - texte * 1.3, min(texte, l * 0.94 / max(1, min(len(nom), 44)) * 1.75))
            largeur, hauteur = COLONNES * l, lignes * h + texte * 4; ecrire(f"{NOMS[categorie]}  ·  pièces {debut + 1} à {debut + len(lot)} sur {len(pieces)}  ·  même échelle pour toute la planche, silhouette de 1,75 m", l * 0.03, plus_h * 1.06 + texte * 1.4, texte * 1.5)
            cam.data.sensor_fit = "HORIZONTAL"; cam.data.ortho_scale = largeur * 1.02; cam.matrix_world = Matrix.Translation((largeur / 2, -1000, plus_h * 1.06 + texte * 3.6 - hauteur / 2)) @ Matrix.Rotation(math.pi / 2, 4, "X")
            r.resolution_x, r.resolution_y, r.resolution_percentage = 2400, max(300, round(2400 * hauteur / (largeur * 1.02))), 100
            r.filepath = os.path.join(dossier, f"{categorie}_{debut // PAR_PLANCHE + 1:02d}.jpg"); bpy.ops.render.render(write_still=True, scene=scene.name); total += 1
            for n in faits:
                d = n.data; bpy.data.objects.remove(n)
                if isinstance(d, bpy.types.Curve): bpy.data.curves.remove(d)
    print("PLANCHES", total)


if QUOI in ("liste", "tout"): inventaire()
if QUOI in ("planches", "tout"): planches()
