"""Objets scannés dont la photo porte déjà rouille et éclats : on sépare. La base redevient une peinture entière, la place de l'usure part dans une carte _Usure.

    python -I separer_scans.py [nom ...]

L'image d'origine est gardée à côté (_Origine) : le calcul repart toujours d'elle.
"""
import os
import shutil
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(sys.argv[0])))
from compo import F, lin, lire, lisser, pas, srgb                         # noqa: E402
from compo import _ecrire                                                 # noqa: E402
R = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LUM = np.array([0.2126, 0.7152, 0.0722], F)
N = 2048


def teinte(c):
    s = c.sum(-1, keepdims=True) + 1e-4
    return c / s


# nom -> (couleur de la peinture en sRGB, écart de teinte où l'usure commence, où elle est complète, garder : pixels d'une autre matière)
def etiquette(c, l):
    return (l > 0.45) & (c.max(-1) - c.min(-1) < 0.12)                    # papier blanc, plastique clair


S = {
    "borne": ((226, 98, 74), 0.10, 0.22, lambda c, l: l < 0.045),         # le caoutchouc et la fonte noire des bouchons restent
    "fut": ((66, 100, 140), 0.05, 0.12, lambda c, l: np.zeros(l.shape, bool)),
    "jerrican": ((166, 56, 44), 0.09, 0.19, lambda c, l: etiquette(c, l) | (l < 0.012)),
    "armoire": ((138, 170, 116), 0.045, 0.10, lambda c, l: etiquette(c, l) | (c[..., 0] > 0.42) & (c[..., 2] < 0.12) | (lisser(((c.max(-1) - c.min(-1)) / (c.max(-1) + 1e-4) < 0.24).astype(F), 5) > 0.55)),      # bandes d'avertissement, socle de ciment et tôle nue
}


# autocollants et chiffres peints, en fractions de l'image (x0, y0, x1, y1) : la photo d'origine reste, jamais de rouille en forme de panneau
GARDER = {"armoire": ((0.32, 0.165, 0.395, 0.235), (0.335, 0.595, 0.41, 0.675), (0.545, 0.525, 0.65, 0.58), (0.015, 0.21, 0.115, 0.305))}


def une(nom):
    d = os.path.join(R, "Matieres", "Scan_" + nom, "2K")
    p = {}
    for carte in ("Couleur", "Rugosite"):
        f = next(x for x in os.listdir(d) if x.startswith(f"Scan_{nom}_{carte}.") and "Origine" not in x)
        o = os.path.join(d, f.replace(carte, carte + "Origine"))
        if not os.path.exists(o):
            shutil.copyfile(os.path.join(d, f), o)
        p[carte] = (os.path.join(d, f), o)
    c = lire(p["Couleur"][1], N, N)
    c = lin(np.asarray(c, F))
    r = np.asarray(lire(p["Rugosite"][1], N, N), F)
    r = r if r.ndim == 2 else r[..., 0]
    ref, a, b, autre = S[nom]
    ref = lin(np.array(ref, F) / 255)
    l = c @ LUM
    e = np.linalg.norm(teinte(c) - teinte(ref), axis=-1)
    m = pas(a, b, e) * (1 - autre(c, l))
    m = np.clip(lisser(m.astype(F), 1.2), 0, 1)
    sain = (m < 0.15) & (e < a)
    med = np.median(c[sain], axis=0) if sain.sum() > 500 else ref
    detail = np.clip(l / (lisser(l.astype(F), 30) + 1e-4), 0.85, 1.12)[..., None]
    propre = med * detail
    k = pas(0.02, 0.35, m)[..., None]
    zone = np.zeros((N, N), F)
    for x0, y0, x1, y1 in GARDER.get(nom, ()):
        zone[int(y0 * N):int(y1 * N), int(x0 * N):int(x1 * N)] = 1
    zone = np.clip(lisser(zone, 8), 0, 1)
    m = m * (1 - zone)
    k = k * (1 - zone[..., None])
    c2 = c * (1 - k) + propre * k
    rm = float(np.median(r[sain])) if sain.sum() > 500 else 0.5
    r2 = r * (1 - k[..., 0]) + rm * k[..., 0]
    # place de l'usure, graduée : 1 = part en premier. Le grain vient de la photo elle-même
    note = lisser((m * (0.25 + np.clip(e / b, 0, 2.5))).astype(F), 1.5)
    q = np.quantile(note[::4, ::4], [0.55, 0.84, 0.995])                  # à 0,4 : un sixième de la surface ; à 1 : un peu moins de la moitié
    note = note * (1 - zone)
    place = np.interp(note, [0.0, max(q[0], 1e-3), max(q[1], 2e-3), max(q[2], 3e-3)], [0.0, 0.25, 0.5, 1.0])
    _ecrire(p["Couleur"][0], srgb(np.clip(c2, 0.002, 0.95)), 8, 93)
    _ecrire(p["Rugosite"][0], np.clip(r2, 0.05, 0.98), 8, 93)
    _ecrire(os.path.join(d, f"Scan_{nom}_Usure.jpg"), place.astype(F), 8, 93)
    print("SCAN", nom, "usure", round(float(m.mean()) * 100), "% de l'image", flush=True)


for q in sys.argv[1:] or S:
    une(q)
