"""Plis cassés d'une toile : un carré de 1,2 m simulé, un peu trop grand pour son cadre, qui flambe en vraies arêtes. Sans Blender : python cuire_froisse.py
-> Matieres/_Plis/Plis_Froisse.png (hauteur sur 16 bits, répétée en miroir) et sa fiche."""
import importlib.util
import json
import os
import struct
import sys
import zlib
import numpy as np

ICI = os.path.dirname(os.path.abspath(__file__))
s = importlib.util.spec_from_file_location("tissu", os.path.join(ICI, "tn_kit", "tissu.py"))
ts = importlib.util.module_from_spec(s)
s.loader.exec_module(ts)
SORTIE = os.path.join(os.path.dirname(ICI), "Matieres", "_Plis")
COTE, N, PX, SERRE, HAUT = 1.2, 109, 1024, 0.972, 0.011


def png(f, a):
    """Image grise, 8 ou 16 bits."""
    b = 16 if a.dtype == np.uint16 else 8
    raw = b"".join(b"\0" + r.astype(">u2" if b == 16 else "u1").tobytes() for r in a)
    c = lambda t, d: struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d))
    with open(f, "wb") as h:
        h.write(b"\x89PNG\r\n\x1a\n" + c(b"IHDR", struct.pack(">IIBBBBB", a.shape[1], a.shape[0], b, 0, 0, 0, 0)) + c(b"IDAT", zlib.compress(raw, 9)) + c(b"IEND", b""))


def agrandir(a, n):
    """Courbe de Catmull-Rom sur chaque axe : les arêtes restent vives, sans marches."""
    for axe in (0, 1):
        a = np.moveaxis(a, axe, 0)
        m = len(a)
        x = np.linspace(0, m - 1, n)
        i = np.clip(x.astype(int), 0, m - 2)
        t = (x - i).reshape(-1, *[1] * (a.ndim - 1))
        p0, p1, p2, p3 = a[np.maximum(i - 1, 0)], a[i], a[i + 1], a[np.minimum(i + 2, m - 1)]
        a = np.moveaxis(0.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t ** 2 + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3), 0, axe)
    return a


if __name__ == "__main__":
    r = ts._hasard("froisse")
    u = np.linspace(0, COTE, N)
    Q = np.stack(np.meshgrid(u, u), -1)
    c = Q - COTE / 2
    z = sum(np.sin((c @ [np.cos(a), np.sin(a)]) * f + p) for a, f, p in zip(r.uniform(0, 6.28, 14), r.uniform(12, 70, 14), r.uniform(0, 6.28, 14)))
    P = np.dstack([c * SERRE, 0.0016 * z])
    F = np.zeros((N, N), bool)
    F[[0, -1]] = F[:, [0, -1]] = True
    X = ts._simuler(P, Q, F, lambda x: np.column_stack([x[:, :2], np.clip(x[:, 2], -HAUT, HAUT)]), 6.0, "froisse", 0.9, 0.0)
    h = agrandir(ts._flou(X[..., 2:3], 0.9)[4:-4, 4:-4, 0], PX)                 # le grain de la maille s'efface, le pli reste
    lo, hi = np.percentile(h, 0.2), np.percentile(h, 99.8)
    png(os.path.join(SORTIE, "Plis_Froisse.png"), (np.clip((h - lo) / (hi - lo), 0, 1) * 65535).astype(np.uint16))
    json.dump(dict(nom="_Plis froissés", taille_m=[round(COTE * (N - 9) / (N - 1), 3)] * 2, profondeur_mm=round(float(hi - lo) * 1000, 2), sources=["simulation de tissu (cuire_froisse.py)"], note="répétée en miroir"), open(os.path.join(SORTIE, "froisse.json"), "w", encoding="utf-8"), indent=1, ensure_ascii=False)
    print("profondeur", round(float(hi - lo) * 1000, 2), "mm")
    if len(sys.argv) > 1:                                                 # aperçu éclairé de côté
        e = COTE / PX
        gy, gx = np.gradient(h, e)
        l = (-gx * -0.7 - gy * -0.4 + 0.6) / np.sqrt(gx ** 2 + gy ** 2 + 1)
        png(sys.argv[1], (np.clip(l, 0, 1) * 255).astype(np.uint8))
