"""Traces laissées sur le mur par une pièce : coulures sous un appui, rouille sous une fixation, eau sous un climatiseur.

Un seul objet « <nom>.Traces » par pièce, enfant de la pièce, à 2 mm du mur. Il ne compte pas dans les dimensions : le jeu peut le cacher.
Chaque trace a une cause ; une pièce sur trois n'en a presque pas (60 % de surface calme).
"""
import random
import zlib

import bpy

import groupes

Y = -0.002
SUR_PIECE = {}                                                            # nom -> [(x, y, z du haut, largeur, hauteur)] : coulures de rouille posées sur la pièce elle-même

EAU = {}                                                                  # même chose, en crasse grise : là où l'eau goutte d'une moulure


def _r(nom):
    return random.Random(zlib.crc32(("traces" + nom).encode()))


def poser(nom, cat, lo, hi, meta, tags, ancres, parties, ech=(1.0, 1.0, 1.0)):
    """Rend l'objet des traces, ou None. lo, hi : boîte de la pièce dans son repère (mur à y = 0). ech : retour aux dimensions de la liste, appliqué aussi aux coulures posées sur la pièce."""
    r = _r(nom)
    D = []

    def d(zone, x, z_haut, w, h, y=Y):
        """Un filet, centré sur x."""
        import decals_zones as dz
        a = dz.ZONES[zone]
        W, H = a[2] - a[0] - 0.006, a[3] - a[1] - 0.006
        D.append(groupes.decal(zone, (x - w / 2, y - 0.0003 * (len(D) if y == Y else len(D) % 3), z_haut - h), etire=w / W, etire_v=h / H, miroir=r.random() < 0.5))

    def rideau(x0, x1, z_haut, h):
        """Crasse lavée par la pluie sur toute une largeur, étirée au plus de 40 %."""
        import decals_zones as dz
        L = x1 - x0
        zone = "coulure_large" if L < 0.75 else r.choice(("coulures_a", "coulures_b"))
        a = dz.ZONES[zone]
        W = a[2] - a[0] - 0.008
        n = max(1, round(L / W))
        for i in range(n):
            D.append(groupes.decal(zone, (x0 + L * i / n, Y - 0.0003 * len(D), z_haut - h), etire_v=h / (a[3] - a[1] - 0.006), etire=L / n / W, miroir=r.random() < 0.5))
    L = hi[0] - lo[0]
    if cat == "WIN" and "Sill" in parties:                               # la pluie lave l'appui et salit dessous
        k = r.random()
        if k < 0.55:
            rideau(lo[0] + 0.01, hi[0] - 0.01, -0.03, r.uniform(0.5, 1.0))
        if k > 0.40:                                                     # l'eau sort par un bout de l'appui
            for x in ((lo[0] + 0.05,), (hi[0] - 0.05,), (lo[0] + 0.05, hi[0] - 0.05))[r.randrange(3)]:
                d("coulure_fine", x, -0.03, 0.26, r.uniform(0.4, 0.64))
    elif cat in ("RAIL", "SHUT", "AWN", "SIGN", "DET") and "fer" in tags:
        pts = [a["pos"] for a in ancres if a["type"] == "fixing"][:6]
        for p in pts:
            if abs(p[1]) < 0.05 and r.random() < 0.7:
                d(r.choice(("rouille_a", "rouille_b", "rouille_c")), p[0], p[2] + 0.02, 0.16, r.uniform(0.25, 0.7))
    elif cat == "BALC":
        z = meta["_sous_dalle"]                                          # la dalle goutte à un bout, et noircit le mur sous elle
        d("coulure_fine", r.choice((lo[0] + 0.16, hi[0] - 0.16)), z, 0.26, r.uniform(0.6, 0.9))
        rideau(lo[0] + 0.05, hi[0] - 0.05, z, r.uniform(0.35, 0.6))
    elif cat == "FACADE" and "Cornice" in nom and L > 1.5:               # l'eau quitte le larmier et salit le mur dessous, surtout à un bout
        d("coulure_fine", r.choice((lo[0] + 0.30, hi[0] - 0.42)), lo[2], 0.26, r.uniform(0.35, 0.6))
        rideau(lo[0] + 0.02, hi[0] - 0.02, lo[2], r.uniform(0.22, 0.36))
    for x, y, z, w, h in EAU.get(nom, ()):
        d("coulure_fine", x * ech[0], z * ech[2], w, h, y * ech[1])
    mur = len(D)
    for x, y, z, w, h in SUR_PIECE.get(nom, ()):
        d(r.choice(("rouille_a", "rouille_b", "rouille_c")), x * ech[0], z * ech[2], w, h, y * ech[1])
    if not D:
        return None
    # un seul maillage
    V, F, U = [], [], []
    for o in D:
        n = len(V)
        V += [tuple(v.co) for v in o.data.vertices]
        F += [tuple(i + n for i in p.vertices) for p in o.data.polygons]
        U += [tuple(l.uv) for l in o.data.uv_layers[0].data]
    me = bpy.data.meshes.new(nom + ".Traces")
    me.from_pydata(V, [], F)
    uv = me.uv_layers.new(name="UVMap")
    for l, u in zip(uv.data, U):
        l.uv = u
    if mur < len(D):                                                     # traînées sur la tôle : seconde matière, seulement si la pièce en a
        me.materials.append(groupes.matiere_decals(fort=True))
        if mur:
            me.materials.append(groupes.matiere_decals())
            for p in me.polygons:
                p.material_index = 1 if p.index < mur else 0
    else:
        me.materials.append(groupes.matiere_decals())
    for o in D:
        m = o.data
        bpy.data.objects.remove(o)
        bpy.data.meshes.remove(m)
    t = bpy.data.objects.new(nom + ".Traces", me)
    t["tn_part"] = "Traces"
    return t
