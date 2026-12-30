"""La salle d'examen : même ciel, même soleil rasant, mêmes caméras pour toutes les pièces.

    blender -b --factory-startup -P salle.py          -> crée Examen/Examen.blend

Ciel : Palerme, fin d'après-midi, rue à l'ombre (Poly Haven, CC0) ; le soleil est une lampe à 15° de haut, venue de la gauche, presque
parallèle à la façade (lumière rasante). Façade : plan y = 0, extérieur vers -Y. Ne jamais l'embellir pour sauver un modèle.
"""
import math
import os
import sys

import bpy
from mathutils import Euler, Vector

ICI = os.path.dirname(os.path.abspath(__file__))
RACINE = os.path.dirname(ICI)
SOURCES = os.path.join(RACINE, "Sources")
AZIMUT, HAUTEUR = 62.0, 15.0          # soleil : angle avec la perpendiculaire au mur, hauteur sur l'horizon
DISTANCES = {"50cm": 0.5, "3m": 3.0, "15m": 15.0, "60m": 60.0}
OBJECTIF = {"50cm": 35, "3m": 35, "15m": 50, "60m": 85}


def image(chemin, donnees=False):
    i = bpy.data.images.load(chemin, check_existing=True)
    i.colorspace_settings.name = "Non-Color" if donnees else "sRGB"
    return i


def carte(d, role):
    for e in (".jpg", ".png", ".exr"):
        if os.path.exists(os.path.join(d, role + e)):
            return os.path.join(d, role + e)


def matiere_simple(nom, dossier, taille, teinte=None):
    """Matière d'une source scannée, sans mélange (sol, fond)."""
    m = bpy.data.materials.new(nom)
    m.use_nodes = True
    nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    g = nt.nodes.new("ShaderNodeUVMap")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (1 / taille, 1 / taille, 1)
    nt.links.new(g.outputs[0], mp.inputs[0])

    def tex(role, donnees=True):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = image(carte(dossier, role), donnees)
        nt.links.new(mp.outputs[0], t.inputs[0])
        return t
    nt.links.new(tex("couleur", False).outputs[0], b.inputs["Base Color"])
    nt.links.new(tex("rugosite").outputs[0], b.inputs["Roughness"])
    n = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(tex("normale").outputs[0], n.inputs["Color"])
    nt.links.new(n.outputs[0], b.inputs["Normal"])
    return m


def gris(nom, v, rug=0.8):
    m = bpy.data.materials.new(nom)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (v, v, v, 1)
    b.inputs["Roughness"].default_value = rug
    return m


def plan(nom, x0, x1, y0, y1, mat, col):
    me = bpy.data.meshes.new(nom)
    me.from_pydata([(x0, y0, 0), (x1, y0, 0), (x1, y1, 0), (x0, y1, 0)], [], [(0, 1, 2, 3)])
    uv = me.uv_layers.new(name="UVMap")
    for i, c in enumerate(((x0, y0), (x1, y0), (x1, y1), (x0, y1))):
        uv.data[i].uv = c
    me.materials.append(mat)
    o = bpy.data.objects.new(nom, me)
    col.objects.link(o)
    return o


def silhouette(col):
    """Personne de 1,75 m, volontairement neutre : elle ne sert qu'à juger l'échelle."""
    import bmesh
    bm = bmesh.new()

    def boule(c, r):
        n = len(bm.verts)
        bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=12, radius=1)
        bm.verts.ensure_lookup_table()
        for v in bm.verts[n:]:
            v.co = Vector((v.co.x * r[0] + c[0], v.co.y * r[1] + c[1], v.co.z * r[2] + c[2]))
    boule((0, 0, 1.635), (0.078, 0.095, 0.115))
    boule((0, 0, 1.49), (0.055, 0.055, 0.09))
    boule((0, 0, 1.28), (0.20, 0.12, 0.20))
    boule((0, 0, 1.05), (0.165, 0.11, 0.22))
    for s in (-1, 1):
        boule((s * 0.085, 0, 0.70), (0.085, 0.09, 0.32))
        boule((s * 0.09, 0, 0.27), (0.06, 0.065, 0.29))
        boule((s * 0.095, -0.05, 0.04), (0.05, 0.13, 0.045))
        boule((s * 0.235, 0, 1.18), (0.05, 0.055, 0.22))
        boule((s * 0.255, -0.03, 0.88), (0.04, 0.045, 0.19))
    me = bpy.data.meshes.new("Silhouette_175")
    bm.to_mesh(me)
    bm.free()
    me.materials.append(gris("Examen_Silhouette", 0.12, 0.9))
    for p in me.polygons:
        p.use_smooth = True
    o = bpy.data.objects.new("Silhouette_175", me)
    r = o.modifiers.new("Fondre", "REMESH")
    r.mode, r.voxel_size, r.use_smooth_shade = "VOXEL", 0.018, True
    col.objects.link(o)
    return o


def reglages(sc):
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 64
    sc.cycles.use_adaptive_sampling = True
    sc.cycles.adaptive_threshold = 0.02
    sc.cycles.use_denoising = True
    sc.cycles.denoiser = "OPENIMAGEDENOISE"
    sc.cycles.max_bounces, sc.cycles.diffuse_bounces, sc.cycles.glossy_bounces = 8, 3, 3
    sc.cycles.transmission_bounces, sc.cycles.transparent_max_bounces = 6, 64
    sc.cycles.caustics_reflective = sc.cycles.caustics_refractive = False
    sc.cycles.sample_clamp_indirect = 8
    sc.render.use_persistent_data = True
    sc.render.resolution_x = sc.render.resolution_y = 1000
    sc.render.image_settings.file_format = "JPEG"
    sc.render.image_settings.quality = 90
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = "AgX - Medium High Contrast"
    sc.view_settings.exposure = 0.35


def creer():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.name = "Examen"
    reglages(sc)
    col = bpy.data.collections.new("Salle")
    sc.collection.children.link(col)
    # ciel
    w = bpy.data.worlds.new("Ciel_Palerme")
    sc.world = w
    w.use_nodes = True
    nt = w.node_tree
    bg = next(n for n in nt.nodes if n.type == "BACKGROUND")
    env = nt.nodes.new("ShaderNodeTexEnvironment")
    env.image = bpy.data.images.load(os.path.join(SOURCES, "palermo_sidewalk", "palermo_sidewalk.hdr"))
    env.interpolation = "Cubic"                                          # agrandie dans une vitre, l'image montrait ses pixels comme une trame de tissu
    mp = nt.nodes.new("ShaderNodeMapping")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp.inputs["Rotation"].default_value = (0, 0, math.radians(-20))
    nt.links.new(tc.outputs["Generated"], mp.inputs[0])
    nt.links.new(mp.outputs[0], env.inputs[0])
    nt.links.new(env.outputs[0], bg.inputs[0])
    bg.inputs[1].default_value = 0.55
    # soleil bas, chaud, ombres nettes
    l = bpy.data.lights.new("Soleil", "SUN")
    l.energy, l.angle, l.color = 5.2, math.radians(0.55), (1.0, 0.80, 0.58)
    s = bpy.data.objects.new("Soleil", l)
    d = Vector((math.sin(math.radians(AZIMUT)) * math.cos(math.radians(HAUTEUR)), math.cos(math.radians(AZIMUT)) * math.cos(math.radians(HAUTEUR)), -math.sin(math.radians(HAUTEUR))))
    s.rotation_mode = "QUATERNION"
    s.rotation_quaternion = d.to_track_quat("-Z", "Y")
    col.objects.link(s)
    # sol, repères
    plan("Sol_Bitume", -40, 40, -70, 12, matiere_simple("Examen_Bitume", os.path.join(SOURCES, "asphalt_02"), 3.0), col)
    reperes = bpy.data.collections.new("Reperes")
    sc.collection.children.link(reperes)
    o = silhouette(reperes)
    o.location = (-1.9, -0.45, 0)
    me = bpy.data.meshes.new("Cube_1m")
    me.from_pydata([(x, y, z) for z in (0, 1) for x, y in ((0, 0), (1, 0), (1, 1), (0, 1))], [], [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)])
    me.materials.append(gris("Examen_Cube", 0.35))
    c = bpy.data.objects.new("Cube_1m", me)
    c.location = (2.2, -1.15, 0)
    reperes.objects.link(c)
    p = plan("Panneau_Gris_18", -0.15, 0.15, -0.2, 0.2, gris("Examen_Gris18", 0.18), reperes)
    p.rotation_euler = Euler((math.radians(90), 0, 0))
    p.location = (-1.25, -0.02, 1.1)
    # caméras
    for nom, dist in DISTANCES.items():
        cd = bpy.data.cameras.new("Cam_" + nom)
        cd.lens, cd.sensor_width, cd.clip_start = OBJECTIF[nom], 36, 0.02
        co = bpy.data.objects.new("Cam_" + nom, cd)
        co.location = (0, -dist, 1.55)
        co.rotation_euler = Euler((math.radians(90), 0, 0))
        col.objects.link(co)
    sc.camera = bpy.data.objects["Cam_3m"]
    os.makedirs(os.path.join(RACINE, "Examen"), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(RACINE, "Examen", "Examen.blend"), relative_remap=True, compress=True)


if __name__ == "__main__":
    creer()
    print("SALLE créée", [o.name for o in bpy.data.objects])
