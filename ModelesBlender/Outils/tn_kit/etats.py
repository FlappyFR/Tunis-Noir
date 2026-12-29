"""États prêts pour le jeu : déformations (shape keys) et données de porte.

Les bosses fines restent calculées par le jeu au point d'impact (DeformableMesh). Les shape keys donnent
les GRANDES déformations, celles qu'on reconnaît de loin, valeur 0 -> 1 :
  vantaux, panneaux   Choc_Bas (pare-chocs, 50 cm du sol)  Choc_Centre (épaule, bélier)
                      Force (pied-de-biche côté serrure)   Tordu   Gonfle (bois mouillé)
  rideaux métalliques Choc_Bas  Arrache (coin bas sorti du guide)  Gondole (tassé)
  toiles, stores      Charge_Eau (poche d'eau)  Vent
  grillages, tôles    Enfonce  Affaisse
  mobilier de rue     Choc  Penche  Ecrase (plastique, carton)   poteaux : Plie
La vitre n'a pas de shape key : elle se remplace par ses pièces Cracked / Shattered.
"""
import json
import math

import numpy as np

import bpy

ROT_PLIE = math.radians(38)


def _bosse(co, c, r, prof, axe=1):
    d = ((co[:, 0] - c[0]) / r[0]) ** 2 + ((co[:, 2] - c[2]) / r[1]) ** 2
    k = np.exp(-d * 1.6)
    out = co.copy()
    out[:, axe] += prof * k * (1 + 0.12 * np.sin(co[:, 0] * 41) * np.sin(co[:, 2] * 37))
    # la tôle est tirée vers le creux
    out[:, 0] -= (co[:, 0] - c[0]) * 0.10 * k * min(1.0, abs(prof) / 0.12)
    out[:, 2] -= (co[:, 2] - c[2]) * 0.10 * k * min(1.0, abs(prof) / 0.12)
    return out


def _b(co):
    return co.min(axis=0), co.max(axis=0)


def vantail(co, boite, bois):
    lo, hi = boite
    w, h = max(1e-3, hi[0] - lo[0]), max(1e-3, hi[2] - lo[2])
    libre = hi[0] if abs(hi[0]) >= abs(lo[0]) else lo[0]              # le gond est à x = 0
    u = np.clip(co[:, 0] / libre, 0, 1) if abs(libre) > 1e-3 else np.zeros(len(co))
    t = np.clip((co[:, 2] - lo[2]) / h, 0, 1)
    cx = (lo[0] + hi[0]) / 2
    e = {"Choc_Bas": _bosse(co, (cx, 0, lo[2] + min(0.5, h * 0.4)), (max(0.3, w * 0.42), 0.32), 0.07 if bois else 0.15),
         "Choc_Centre": _bosse(co, (cx + (libre - cx) * 0.35, 0, lo[2] + min(1.1, h * 0.5)), (0.3, 0.3), 0.03 if bois else 0.075)}
    f = co.copy()
    f[:, 1] -= (0.035 if bois else 0.06) * u ** 3 * np.exp(-((co[:, 2] - lo[2] - min(1.02, h * 0.5)) / 0.32) ** 2)
    e["Force"] = f
    f = co.copy()
    f[:, 1] += (0.03 if bois else 0.12) * u * (t - 0.35) * 1.6
    f[:, 2] -= 0.02 * u
    e["Tordu"] = f
    if bois:
        f = co.copy()
        f[:, 1] -= 0.018 * np.sin(math.pi * t) * np.sin(math.pi * np.clip(u, 0, 1)) + 0.012 * (1 - t) ** 4
        e["Gonfle"] = f
    return e


def rideau(co, boite):
    lo, hi = boite
    w, h = hi[0] - lo[0], max(1e-3, hi[2] - lo[2])
    cx = (lo[0] + hi[0]) / 2
    u = (co[:, 0] - lo[0]) / max(w, 1e-3)
    t = np.clip((co[:, 2] - lo[2]) / h, 0, 1)
    e = {"Choc_Bas": _bosse(co, (cx, 0, lo[2] + min(0.55, h * 0.4)), (max(0.35, w * 0.33), 0.45), 0.24)}
    f = co.copy()
    k = u ** 2 * (1 - t) ** 2
    f[:, 1] -= 0.38 * k
    f[:, 2] += 0.22 * k
    f[:, 0] -= 0.05 * k * w
    e["Arrache"] = f
    f = co.copy()
    f[:, 1] += 0.035 * np.sin(t * math.pi * 7) * np.sin(math.pi * u) * (1 - 0.5 * t)
    f[:, 2] += 0.05 * (1 - t) * np.sin(math.pi * u)
    e["Gondole"] = f
    return e


def nappe(co, boite):
    """Grillage, tôle ou canisse debout."""
    lo, hi = boite
    w, h = hi[0] - lo[0], max(1e-3, hi[2] - lo[2])
    u = (co[:, 0] - lo[0]) / max(w, 1e-3)
    t = np.clip((co[:, 2] - lo[2]) / h, 0, 1)
    e = {"Enfonce": _bosse(co, ((lo[0] + hi[0]) / 2, 0, lo[2] + min(0.6, h * 0.45)), (w * 0.33, 0.5), 0.32)}
    f = co.copy()
    f[:, 1] += 0.30 * t ** 2 * np.sin(math.pi * u)
    f[:, 2] -= 0.16 * t ** 2 * np.sin(math.pi * u)
    e["Affaisse"] = f
    return e


def toile(co, boite):
    lo, hi = boite
    u = (co[:, 0] - lo[0]) / max(1e-3, hi[0] - lo[0])
    v = (hi[1] - co[:, 1]) / max(1e-3, hi[1] - lo[1])
    s = np.sin(math.pi * np.clip(u, 0, 1)) * np.sin(math.pi * np.clip(v, 0, 1))
    d = min(0.28, 0.16 * max(hi[0] - lo[0], hi[1] - lo[1]) / 2)
    a, b = co.copy(), co.copy()
    a[:, 2] -= d * s
    b[:, 2] += d * 0.9 * s + 0.05 * v * np.sin(u * math.pi * 5)
    return {"Charge_Eau": a, "Vent": b}


def barreaux(co, boite):
    """Remplage d'une grille, d'un garde-corps ou d'une clôture : enfoncé, puis arraché (tient par le bas)."""
    lo, hi = boite
    w, h = max(1e-3, hi[0] - lo[0]), max(1e-3, hi[2] - lo[2])
    u, t = (co[:, 0] - lo[0]) / w, np.clip((co[:, 2] - lo[2]) / h, 0, 1)
    a = co.copy()
    a[:, 1] += min(0.30, 0.22 * max(w, h)) * np.sin(math.pi * np.clip(u, 0, 1)) * np.exp(-((t - 0.5) / 0.30) ** 2)
    return {"Enfonce": a, "Arrache": _pencher(co, lo[2], 38)}


def parasol(co, boite):
    """Parasol replié le long de son mât (sens du code : fermer = jouer cette forme)."""
    h = boite[1][2] - 0.06
    ro = np.hypot(co[:, 0], co[:, 1])
    R = ro.max()
    a = np.arctan2(co[:, 1], co[:, 0])
    k = (co[:, 2] > h - 0.80) & (ro > 0.045)
    u = np.clip(ro / R, 0, 1)
    out = co.copy()
    r2 = (0.035 + 0.085 * np.sin(math.pi * 0.85 * u)) * (1 + 0.28 * np.cos(8 * a))
    out[k, 0], out[k, 1] = (r2 * np.cos(a))[k], (r2 * np.sin(a))[k]
    out[k, 2] = (h - ro * 0.98 + np.minimum(0, co[:, 2] - (h - 0.42 * u)))[k]
    return {"Ferme": out}


def store_plie(co, boite):
    """Store banne rentré dans son coffre : seul le lambrequin dépasse."""
    av = -boite[0][1]
    t = np.clip((-co[:, 1] - 0.12) / max(1e-3, av - 0.12), 0, 1)
    k = co[:, 1] < -0.12
    out = co.copy()
    out[k, 1] = (-0.12 - 0.05 * t)[k]
    out[k, 2] = (co[:, 2] + (0.02 + 0.42 * av * (-co[:, 1] / av)) * 1.0)[k]
    return {"Replie": out}


def plante(co, boite, dur, arbre):
    """Végétal : couché par le vent, et écrasé (véhicule, joueur qui tombe dessus). Le pot (dur) ne bouge pas : il casse par code."""
    lo, hi = boite
    h = max(1e-3, hi[2] - lo[2])
    t = np.clip((co[:, 2] - lo[2]) / h, 0, 1)
    a, b = co.copy(), co.copy()
    a[:, 1] += 0.10 * h * t ** 2
    a[:, 0] += 0.02 * h * t * np.sin(co[:, 2] * 5 + co[:, 0] * 7)
    a[:, 2] -= 0.02 * h * t ** 2
    if dur.any():
        a[dur] = co[dur]
    if arbre or h > 3.0:
        return {"Vent": a}
    z0 = co[dur, 2].max() if dur.any() else lo[2]                      # bord du pot, sinon le sol
    haut = np.maximum(0, co[:, 2] - z0)
    b[:, 2] = np.where(co[:, 2] > z0, z0 + haut * 0.30, co[:, 2])
    b[:, :2] *= 1 + 0.22 * np.clip(haut / h, 0, 1)[:, None]
    b[dur] = co[dur]
    return {"Vent": a, "Ecrase": b}


def _plier(co, z0, ang):
    out = co.copy()
    k = co[:, 2] > z0
    z = co[k, 2] - z0
    # coude arrondi sur 25 cm
    a = ang * np.clip(z / 0.25, 0, 1)
    zz = np.where(z < 0.25, np.sin(a) / max(ang, 1e-6) * 0.25, 0.0)
    yy = np.where(z < 0.25, (1 - np.cos(a)) / max(ang, 1e-6) * 0.25, 0.0)
    s, c = math.sin(ang), math.cos(ang)
    zc, yc = s / ang * 0.25, (1 - c) / ang * 0.25
    zz = np.where(z >= 0.25, zc + (z - 0.25) * c - co[k, 1] * -0.0, zz)
    yy = np.where(z >= 0.25, yc + (z - 0.25) * s, yy)
    y0 = co[k, 1]
    out[k, 2] = z0 + zz - y0 * np.sin(a)
    out[k, 1] = yy + y0 * np.cos(a)
    return out


def poteau(co, boite):
    lo, hi = boite
    h = hi[2] - lo[2]
    return {"Plie": _plier(co, lo[2] + min(0.55, h * 0.3), ROT_PLIE), "Penche": _pencher(co, lo[2], 9)}


def _pencher(co, z0, deg):
    a = math.radians(deg)
    out = co.copy()
    z = co[:, 2] - z0
    out[:, 1] = co[:, 1] * math.cos(a) + z * math.sin(a)
    out[:, 2] = z0 + z * math.cos(a) - np.minimum(0, 0) - co[:, 1] * math.sin(a)
    return out


def objet(co, boite, mou):
    lo, hi = boite
    c = (lo + hi) / 2
    ext = hi - lo
    e = {}
    f = co.copy()
    k = np.exp(-(((co[:, 0] - c[0]) / max(0.12, ext[0] * 0.35)) ** 2 + ((co[:, 2] - lo[2] - min(0.5, ext[2] * 0.5)) / 0.35) ** 2))
    v = np.clip((hi[1] - co[:, 1]) / max(ext[1], 1e-3), 0, 1)            # la face avant recule, l'arrière non
    f[:, 1] += min(0.22, ext[1] * 0.45) * k * v
    f[:, 0] += 0.06 * ext[0] * k * np.sign(co[:, 0] - c[0]) * v * 0.5
    e["Choc"] = f
    if mou:
        f = co.copy()
        z = (co[:, 2] - lo[2]) / max(ext[2], 1e-3)
        f[:, 2] = lo[2] + ext[2] * 0.38 * z * (1 + 0.18 * np.sin(co[:, 0] * 23) * np.cos(co[:, 1] * 19))
        g = 1 + 0.16 * np.sin(math.pi * np.clip(z, 0, 1))
        f[:, 0], f[:, 1] = c[0] + (co[:, 0] - c[0]) * g, c[1] + (co[:, 1] - c[1]) * g
        e["Ecrase"] = f
    return e


# --------------------------------------------------------------------------- #
DURS = ("M_Terracotta", "M_Ceramic", "M_Soil", "M_Metal", "M_Paint", "M_Tile", "M_Plastic", "M_Concrete", "M_Wall", "M_Rust")


def sommets_durs(me):
    """Sommets du pot, du bac, de la terre : tout ce qui n'est pas végétal."""
    ids = {i for i, m in enumerate(me.materials) if m and m.name.startswith(DURS)}
    out = np.zeros(len(me.vertices), bool)
    for p in me.polygons:
        if p.material_index in ids:
            out[list(p.vertices)] = True
    return out


def poser(objs, fn, avec_durs=False):
    """Crée les shape keys sur l'objet LOD0 et ses LOD (mêmes formules, mêmes noms)."""
    if not objs:
        return []
    n0 = len(objs[0].data.vertices)
    if n0 < 4:
        return []
    ref = np.empty(n0 * 3, np.float32)
    objs[0].data.vertices.foreach_get("co", ref)
    boite = _b(ref.reshape(-1, 3))
    noms = []
    for o in objs:
        me = o.data
        if me.shape_keys or len(me.vertices) < 4:
            continue
        co = np.empty(len(me.vertices) * 3, np.float32)
        me.vertices.foreach_get("co", co)
        formes = fn(co.reshape(-1, 3), boite, sommets_durs(me)) if avec_durs else fn(co.reshape(-1, 3), boite)
        o.shape_key_add(name="Repos", from_mix=False)
        if o is objs[0]:                                     # une forme qui ne bouge rien ne sert à rien
            utiles = {q for q, pts in formes.items() if np.abs(np.asarray(pts) - co.reshape(-1, 3)).max() > 0.006}
        for nom, pts in formes.items():
            if nom not in utiles:
                continue
            k = o.shape_key_add(name=nom, from_mix=False)
            k.data.foreach_set("co", np.asarray(pts, np.float32).ravel())
            k.value = 0.0
        if len(me.shape_keys.key_blocks) == 1:
            o.shape_key_clear()
        noms = noms or [q for q in formes if q in utiles]
    return noms


def _lods(base):
    return [o for o in (bpy.data.objects.get(base + s) for s in ("", ".LOD1", ".LOD2")) if o is not None and o.type == "MESH"]


BOIS = ("M_Wood", "M_Paint_Door")
VERROU = [(("M_Wood", "M_Paint_Door"), 3), (("M_Aluminium", "M_Plastic", "M_PVC"), 2), (("M_Metal", "M_Shutter", "M_Rust"), 7)]


def porte(e, p, boite):
    """Valeurs du composant Porte du jeu, prêtes à copier."""
    lo, hi = boite
    mo = p["motion"]
    pri = p["materials"][0] if p["materials"] else ""
    coups = next((n for pre, n in VERROU if pri.startswith(pre)), 3)
    poignee = next((q for q in e["parts"] if q["name"].startswith("Handle") and q["parent"] == p["name"]), None)
    amp = mo["max"] if abs(mo["max"]) >= abs(mo["min"]) else mo["min"]
    gauche = abs(hi[0]) >= abs(lo[0])
    autres = [q["name"] for q in e["parts"] if q["name"] != p["name"] and (q.get("motion") or {}).get("axis") == "Z" and q["name"].startswith("Leaf") and q["parent"] == p["parent"]]
    return dict(battant=p["name"], gond="gauche" if gauche else "droite", largeur=round(float(hi[0] - lo[0]), 3), hauteur=round(float(hi[2] - lo[2]), 3),
                epaisseur=round(float(min(0.08, hi[1] - lo[1])), 3), hauteurPoignee=round(poignee["pivot"][2] if poignee else 1.02, 3),
                ouvreVersLAvant=bool((amp > 0) == gauche), ouvertureMaximum=round(abs(amp)), frottement=90, verrou="Ferme",
                coupsAvantDeCeder=coups, jumelle=autres[0] if autres else None)


PLAT = {"Doors", "GarageDoors", "Shutters", "Gates", "Grilles", "ShopFronts"}


def appliquer(k):
    """Parcourt toutes les pièces du lot et pose les états qui conviennent."""
    n = 0
    for e in k.entries:
        fam, tags = e["family"], set(e["tags"])
        if fam == "Glass" or "fracture" in tags:
            continue
        etats = {}
        if e["kind"] == "interactive":
            portes = []
            for p in e["parts"]:
                if p["glass"] or p["shared"]:
                    continue
                nm = p["name"]
                objs = _lods(f"{e['name']}.{nm}")
                if not objs or not objs[0].data.vertices:
                    continue
                mats = p["materials"]
                bois = bool(mats) and mats[0].startswith(BOIS)
                mo = p["motion"] or {}
                noms = []
                if nm in ("Infill", "Bars", "Mesh", "Wires") and "masonry" not in tags:
                    noms = poser(objs, barreaux)
                elif nm in ("Curtain",):
                    noms = poser(objs, rideau)
                elif nm.startswith(("Leaf", "Wicket", "Panel")) and fam in PLAT:
                    noms = poser(objs, lambda c, b, bois=bois: vantail(c, b, bois))
                    if mo.get("type") == "hinge" and mo.get("axis") == "Z" and not mo.get("coupled") and fam in ("Doors", "Gates", "GarageDoors", "Grilles"):
                        co = np.empty(len(objs[0].data.vertices) * 3, np.float32)
                        objs[0].data.vertices.foreach_get("co", co)
                        d = porte(e, p, _b(co.reshape(-1, 3)))
                        portes.append(d)
                        objs[0]["tn_porte"] = json.dumps(d, ensure_ascii=False)
                if noms:
                    etats[nm] = noms
            if portes:
                e["portes"] = portes
        elif e["kind"] == "mesh":
            fn = None
            if "toile" in tags:
                fn = toile
            elif "plante" in tags:
                fn = lambda c, b, d, arbre="tree" in tags: plante(c, b, d, arbre)
            elif "poteau" in tags:
                fn = poteau
            elif tags & {"chainlink", "welded", "nappe"} and not tags & {"post", "structure"}:
                fn = nappe
            elif "cabossable" in tags or "ecrasable" in tags:
                fn = lambda c, b, mou="ecrasable" in tags: objet(c, b, mou)
            elif fam == "Grilles" and "infill" not in tags and "static" not in tags:
                fn = None
            plus = parasol if "parasol" in tags and "poteau" in tags else store_plie if "folding" in tags and "toile" in tags else None
            if fn and plus:
                fn = lambda c, b, f=fn, g=plus: {**f(c, b), **g(c, b)}
            if fn:
                noms = poser(_lods(e["name"]), fn, "plante" in tags and "toile" not in tags)
                if noms:
                    etats["Body"] = noms
        if etats:
            e["etats"] = etats
            n += 1
    return n
