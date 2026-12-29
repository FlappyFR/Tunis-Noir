"""ArchiLibrary La Goulette — pièces architecturales générées dans Blender (un lot = un appel de construire.py)."""
import json
import os
import uuid

import bpy

from . import core


def catalog_id(cat):
    return str(uuid.uuid5(uuid.NAMESPACE_URL, "tunisian-building-kit/" + cat))


def write_catalogs(source_dir):
    """Catalogues de l'Asset Browser de Blender (à la racine de la bibliothèque Source/)."""
    from .kit import CATEGORIES
    lines = ["# Catalogues de l'Asset Browser (ArchiLibrary)", "VERSION 1", ""]
    lines.append(f"{catalog_id('root')}:ArchiLibrary:ArchiLibrary")
    for cat, _ in CATEGORIES:
        lines.append(f"{catalog_id(cat)}:ArchiLibrary/{cat}:ArchiLibrary-{cat}")
    with open(os.path.join(source_dir, "blender_assets.cats.txt"), "w", encoding="utf-8", newline="\n") as fh:
        fh.write("\n".join(lines) + "\n")


def mark_assets(k):
    """Marque chaque asset (LOD0) pour l'Asset Browser : catalogue, tags, description."""
    for e in k.entries:
        o = k.objects[e["name"]]
        if e.get("kind") in ("interactive", "assembly"):
            o = bpy.data.collections[o["tn_assembly"]]       # ensemble articulé : asset de collection
        o.asset_mark()
        ad = o.asset_data
        ad.catalog_id = catalog_id(e["category"])
        ad.description = f"{e['category']} / {e['variant']} — {e['size'][0]} x {e['size'][1]} x {e['size'][2]} m"
        for t in e["tags"][:8]:
            ad.tags.new(t, skip_if_exists=True)


def write_slots(k, export_dir):
    """Export/material_slots.json : liste des slots M_* (noms constants) et leur couleur neutre."""
    out = {}
    for key, (col, rough, metal, alpha, emit) in core.MATERIALS.items():
        name = core.SLOTS[key]
        out[name] = dict(neutral_color=list(col), roughness=rough, metallic=metal, alpha=alpha,
                         emissive=emit > 0, used_by=sum(1 for e in k.entries if name in e["materials"]))
    with open(os.path.join(export_dir, "material_slots.json"), "w", encoding="utf-8", newline="\n") as fh:
        json.dump(dict(note="Slots de matériaux des FBX (noms constants). Textures 2K livrées : voir materials.json ; "
                            "neutral_color = couleur de repli sans texture.", slots=out),
                  fh, indent=2, ensure_ascii=False)
