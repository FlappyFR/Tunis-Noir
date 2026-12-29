"""Matières répétées des pièces (carreaux, tôles, tissus, feuilles, verre...), en 2K, depuis les scans. python -I matieres_tuiles.py [i/n] [nom ...]

Chaque matière reçoit : relief à l'échelle réelle, creux recalculés, rugosité qui varie, voile de saleté léger. Les jeux « neutres » deviennent
gris clair (0,62) avec une carte _Teinte : la couleur vient de la pièce.
"""
import os
import sys
import time
sys.path.insert(0, os.path.dirname(os.path.abspath(sys.argv[0])))
from compo import *                                                      # noqa: E402,F403
from compo import _ecrire, _chemin                                       # noqa: E402
R = os.path.dirname(ICI)
S = os.path.join(R, "Sources")
LUM = np.array([0.2126, 0.7152, 0.0722], F)
# nom -> (source, taille m, profondeur mm, rugosité moyenne ou None, neutre, réglages)
T = {
    "Brick": ("Anc_Brick", 1.5, 10, None, 0, dict(sat=0.7)), "Brick_Old": ("Anc_Brick_Old", 1.2, 16, None, 0, dict(sat=0.7)),
    "Wall_Peeling": ("cracked_concrete_wall", 1.4, 9, None, 0, {}), "Wall_Damaged": ("damaged_plaster", 1.85, 14, None, 0, dict(sat=0.8)),
    "Stone_Rubble": ("Anc_Stone_Rubble", 2.0, 40, None, 0, dict(sat=0.8)), "Stone_Cladding": ("Anc_Stone_Cladding", 1.9, 12, None, 0, {}),
    "Marble_Dark": ("Anc_Marble_Dark", 1.6, 0.2, 0.24, 0, {}), "Granite": ("Anc_Granite", 1.0, 0.2, 0.32, 0, {}),
    "Tile_Deco": ("Anc_Tile_Deco", 0.8, 2.0, 0.22, 0, {}), "Tile_Deco_B": ("Anc_Tile_Deco_B", 0.8, 2.0, 0.22, 0, {}), "Tile_Deco_C": ("Anc_Tile_Deco_C", 0.8, 2.0, 0.22, 0, {}), "Tile_Deco_D": ("Anc_Tile_Deco_D", 0.8, 2.0, 0.22, 0, {}),
    "Glaze": ("Anc_Tile_White", 0.6, 1.2, 0.18, 1, {}), "Tile_Floor": ("terrazzo_tiles", 2.0, 1.5, 0.38, 0, {}),
    "Tile_Cement": ("Tiles131", 1.5, 1.5, 0.45, 0, {}), "Tile_Checker": ("Anc_Tile_Checker", 1.6, 2.0, 0.30, 0, {}), "Tile_Facade": ("Anc_Tile_Facade", 2.0, 4, 0.40, 0, {}), "Tile_Sky": ("Anc_Tile_Sky", 1.0, 2.0, 0.20, 0, {}),
    "Roof_Clay": ("clay_roof_tiles_02", None, 45, 0.82, 0, {}), "Roof_Glazed": ("clay_roof_tiles_02", None, 45, 0.30, 1, {}), "Terracotta": ("Anc_Terracotta", 0.6, 1.2, 0.80, 1, {}),
    "Shutter_Steel": ("painted_metal_shutter", 2.0, 14, 0.48, 1, dict(rouille=1)), "Shutter_Rusty": ("rusted_shutter", 1.8, 14, 0.75, 0, {}),
    "Corrugated": ("corrugated_iron", 1.12, 18, None, 0, {}), "Corrugated_Old": ("rusty_corrugated_iron", None, 18, 0.75, 0, {}),
    "Grille_Curtain": ("Anc_Grille_Curtain", 0.4, 2, 0.45, 1, {}), "Fence_Mesh": ("Anc_Fence_Mesh", 0.6, 3, 0.5, 0, {}), "Fence_Welded": ("Anc_Fence_Welded", 1.0, 3, 0.5, 1, {}),
    "Roof_Membrane": ("bitumen", 4.0, 4, 0.88, 0, {}), "Solar_Panel": ("Anc_Solar_Panel", 1.3, 0.5, 0.14, 0, {}), "Rubber": ("Anc_Rubber", 0.75, 0.6, 0.80, 1, {}),
    "Fabric_Canvas": ("Anc_Fabric_Canvas", 0.4, 0.6, 0.90, 1, {}), "Fabric_Stripes": ("Anc_Fabric_Stripes", 1.0, 0.6, 0.90, 0, {}), "Fabric_Check": ("Anc_Fabric_Check", 0.5, 0.6, 0.92, 0, dict(sat=0.62)), "Fabric_Check_Blue": ("Anc_Fabric_Check_Blue", 0.5, 0.6, 0.92, 0, dict(sat=0.42)),
    "Fabric_Linen": ("rough_linen", 0.5, 0.8, 0.92, 1, {}), "Fabric_Towel": ("Anc_Fabric_Towel", 0.5, 2.0, 0.95, 1, {}), "Rug": ("Anc_Rug", 0.6, 4, 0.95, 0, {}), "Rug_Pattern": ("Anc_Rug_Pattern", 0.8, 4, 0.95, 0, {}),
    "Wicker": ("Anc_Wicker", 0.35, 4, 0.70, 0, {}), "Reed": ("bamboo_wall", None, 12, 0.72, 0, {}), "Thatch": ("Anc_Thatch", 0.9, 15, 0.93, 1, {}), "Rope": ("Anc_Rope", 0.2, 4, 0.92, 0, {}), "Cardboard": ("Anc_Cardboard", 0.6, 0.3, 0.90, 0, {}),
    "Palm_Bark": ("Anc_Palm_Bark", 1.5, 15, 0.92, 0, {}), "Palm_Trunk": ("Anc_Palm_Trunk", 1.3, 10, 0.92, 0, {}), "Bark": ("bark_willow_02", 1.0, 18, 0.92, 0, dict(sat=0.75)),
    "Sand": ("park_sand", 2.0, 10, 0.94, 0, {}), "Rubble": ("concrete_debris", 2.0, 45, 0.93, 0, dict(sat=0.9)), "Gravel": ("gravel_stones", 3.0, 28, 0.90, 0, dict(gain=(5.4, 4.7, 3.7))), "Ice": ("gravel_stones", 1.5, 14, 0.20, 1, {}), "Powder": ("park_sand", 1.1, 5, 0.96, 1, {}),
    **{"Tas_" + k: ("Tas_" + k, None, p, None, 0, {}) for k, p in (("Orange", 60), ("Citron", 45), ("Tomate", 55), ("Pomme", 55), ("Piment", 36), ("Figue", 40), ("Oignon", 60), ("Mais", 4), ("Brique_Trous", 30), ("Brique_Stries", 6))},
    "Croute": ("Croute", 0.25, 2.0, None, 0, {}), "Interior_Floor": ("Anc_Interior_Floor", 2.0, 1, 0.35, 0, {}), "Interior": ("Anc_Interior", 2.0, 1, 0.88, 1, {}),
    **{k: ("Anc_" + k, 1.0, 0.5, 0.58, 0, {}) for k in ("Leaf_Oval", "Leaf_Small", "Leaf_Sprig", "Leaf_Vine", "Leaf_Blade", "Leaf_Dry", "Leaf_Grass", "Flower")},
}
N = 2048


def _opacite(d, w, h):
    p = _chemin(d, "opacite")
    if not p:
        return None
    a = lire(p, w, h)
    return a if a.ndim == 2 else a[..., 0]


def une(nom):
    src, taille, prof, rug, neutre, o = T[nom]
    d = os.path.join(S, src)
    s = json.load(open(os.path.join(d, "source.json"), encoding="utf-8"))
    ref = oiio.ImageBuf(_chemin(d, "couleur")).spec()
    tx = taille or s["taille_m"][0]
    ty = tx * ref.height / ref.width
    W, H = N, max(256, int(round(N * ref.height / ref.width / 8)) * 8)
    px = W / tx
    op = _opacite(d, W, H)
    if not _chemin(d, "hauteur"):                                        # feuilles : pas de relief fourni, il reste nul
        _ecrire(os.path.join(d, "hauteur.png"), np.full((64, 64), 0.5, F), 8)
    k = source(S, src, H, W, px, prof, taille_m=tx, periode=(False, False))
    if o.get("sat"):
        k.teinter(sat=o["sat"])
    if o.get("gain"):
        k.c = np.clip(k.c * np.array(o["gain"], F), 0, 0.9)
    plante = op is not None and prof <= 0.5
    if not plante:
        k.o = np.clip(k.o * occlusion(k.h, px, 0.8), 0, 1)
        k.c *= (0.82 + 0.18 * k.o)[..., None]
    z, fin = bruit(H, W, W / 5, 3, 4), bruit(H, W, W / 60, 5, 5, 0.7)
    if rug is not None:
        k.r = np.clip(rug + (k.r - k.r.mean()) * 0.9 + 0.10 * (z - 0.5) + 0.08 * (fin - 0.5) + (0.25 * (1 - k.o) if not plante else 0), 0.06, 0.97)
    else:
        k.r = np.clip(k.r + 0.08 * (z - 0.5), 0.2, 0.97)
    if neutre:
        l = k.c @ LUM
        m = float(np.average(l, weights=None if op is None else op + 1e-4))
        sat = (k.c.max(-1) - k.c.min(-1)) / (k.c.max(-1) + 1e-4)
        rouille = pas(0.45, 0.70, sat) * o.get("rouille", 0)
        k.c = (np.repeat((np.clip(l / m, 0.12, 1.7) * 0.62)[..., None], 3, -1) * (1 - rouille[..., None]) + k.c * rouille[..., None]).astype(F)
        k.p = 1 - rouille
    k.c = k.c * (0.95 + 0.10 * z)[..., None]
    if nom in ("Corrugated", "Fence_Mesh", "Grille_Curtain"):
        k.m = np.clip(1.15 - 2.2 * (k.c.max(-1) - k.c.min(-1)) / (k.c.max(-1) + 1e-4), 0, 1) * 0.85
    livrer(nom, k, px, [src], op, tx, ty, metal=nom in ("Corrugated", "Fence_Mesh", "Grille_Curtain"))


def livrer(nom, k, px, sources, op, tx, ty, metal=False, plus=None):
    d = os.path.join(R, "Matieres", nom)
    os.makedirs(os.path.join(d, "2K"), exist_ok=True)
    a, b = np.percentile(k.h[::4, ::4], [0.2, 99.8])
    plat = b - a < 1e-4
    C = {"Couleur": (srgb(np.clip(k.c, 0.002, 0.93)), "jpg", 8), "Normal": (k.n * 0.5 + 0.5, "png", 8), "Rugosite": (np.clip(k.r, 0.03, 0.98), "jpg", 8), "Occlusion": (np.clip(k.o, 0, 1), "jpg", 8)}
    if not plat:
        C["Hauteur"] = (np.clip((k.h - a) / (b - a), 0, 1), "png", 16)
    if metal:
        C["Metal"] = (k.m, "jpg", 8)
    if k.p.max() > 0.05:
        C["Teinte"] = (k.p, "jpg", 8)
    if op is not None:
        C["Opacite"] = (op, "png", 8)
    for c, v in (plus or {}).items():
        C[c] = (v, "jpg", 8)
    for c, (x, e, bits) in C.items():
        _ecrire(os.path.join(d, "2K", f"{nom}_{c}.{e}"), x, bits, 93)
    l = srgb(k.c[::8, ::8] @ LUM) * 255
    f = dict(nom=nom, taille_m=[round(tx, 4), round(ty, 4)], pixels=[k.h.shape[1], k.h.shape[0]], pixels_par_m_2k=round(px), profondeur_mm=round(float(b - a), 1), clarte=dict(moyenne=round(float(l.mean()))),
             rugosite=dict(moyenne=round(float(k.r.mean()), 2), p5=round(float(np.percentile(k.r[::8, ::8], 5)), 2), p95=round(float(np.percentile(k.r[::8, ::8], 95)), 2)), cartes=sorted(C), sources=sources, note="")
    json.dump(f, open(os.path.join(d, "fiche.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("TUILE", nom, f["taille_m"], "clarté", f["clarte"]["moyenne"], "rugosité", list(f["rugosite"].values()), "relief", f["profondeur_mm"], "mm", flush=True)


def Tile_White():
    """Carreaux émaillés unis de 10 cm : joints de ciment et léger bombé pris sur les carreaux à décor scannés, émail pris sur la terre cuite émaillée. Chaque carreau a sa nuance."""
    H = W = N
    tx, n = 0.8, 8
    px = W / tx
    k = source(S, "Anc_Tile_Deco", H, W, px, 2.4, taille_m=tx, periode=(False, False))
    g = source(S, "Anc_Tile_White", H, W, px, 0.8, taille_m=0.8, periode=(False, False))
    y, x = np.meshgrid(np.arange(H, dtype=F) / H * n, np.arange(W, dtype=F) / W * n, indexing="ij")
    b = np.minimum(np.minimum(x % 1, 1 - x % 1), np.minimum(y % 1, 1 - y % 1)) * tx / n * 1000                 # mm jusqu'au bord du carreau
    b = b + 0.7 * (bruit(H, W, 40, 5, 4) - 0.5)
    joint = pas(1.9, 1.1, b)
    r = np.random.default_rng(11)
    i = (np.floor(y).astype(int) % n, np.floor(x).astype(int) % n)
    ton, manque = r.normal(1.0, 0.055, (n, n)).astype(F)[i], r.random((n, n))
    l = g.c @ LUM
    l = 0.62 * ton * np.clip(l / l.mean(), 0.6, 1.3)
    # éclats d'émail au bord de quelques carreaux : la terre cuite apparaît
    ecl = pas(0.0, 0.8, (bruit(H, W, 26, 21, 4) - 0.735) * 14 - b * 0.50 + 1.6 * (manque < 0.14)[i]) * (1 - joint)
    c = np.repeat(l[..., None], 3, -1)
    sale = bruit(H, W, 150, 31, 5)
    cj = np.array([0.36, 0.335, 0.29], F) * (0.55 + 0.75 * sale)[..., None]
    c = c * (1 - joint[..., None]) + cj * joint[..., None]
    c = c * (1 - ecl[..., None]) + np.array([0.46, 0.24, 0.14], F) * (0.8 + 0.4 * sale)[..., None] * ecl[..., None]
    h = k.h - k.h.mean() - 1.3 * joint - 0.8 * ecl + r.normal(0, 0.16, (n, n)).astype(F)[i] * (1 - joint)
    nrm = joindre(normale_de(lisser(h, 0.8), px, 1.0), g.n)
    ao = np.clip(1 - 0.45 * lisser(joint, 5) - 0.25 * joint, 0, 1)
    fin = bruit(H, W, 34, 41, 5)
    rug = np.clip(0.13 + 0.10 * sale + 0.06 * (fin - 0.5), 0.07, 0.5) * (1 - joint) + 0.88 * joint
    rug = rug * (1 - ecl) + 0.80 * ecl
    q = Couche(c.astype(F), nrm, h.astype(F), rug.astype(F), ao.astype(F))
    q.p = ((1 - joint) * (1 - ecl)).astype(F)
    livrer("Tile_White", q, px, ["Anc_Tile_Deco", "Anc_Tile_White"], None, tx, tx)


def Verre():
    """Une image = une vitre entière (UV 0 à 1) : crasse des bords et des angles, filets de pluie séchée, traces de chiffon, verre un peu ondulé."""
    H = W = N
    A = [lire(_chemin(os.path.join(S, "SurfaceImperfections0" + x), "opacite") or _chemin(os.path.join(S, "SurfaceImperfections0" + x), "couleur"), W, H) for x in ("12", "13", "18")]
    A = [a if a.ndim == 2 else a[..., 0] for a in A]
    A = [(a - np.percentile(a, 5)) / (np.percentile(a, 99) - np.percentile(a, 5) + 1e-5) for a in A]
    y, x = np.meshgrid(np.linspace(0, 1, H, dtype=F), np.linspace(0, 1, W, dtype=F), indexing="ij")
    b = np.minimum(np.minimum(x, 1 - x), np.minimum(y, (1 - y) * 0.8))   # le bas est plus sale (y = 1 en bas)
    n1, n2 = bruit(H, W, 420, 3, 5, 0.65), bruit(H, W, 40, 5, 5, 0.72)
    bord = np.exp(-b / 0.035) * (0.35 + 0.9 * n1) * (0.6 + 0.7 * n2)
    filet = np.rot90(bruit(W, H, 14, 9, 5, 0.6, 14.0)) * pas(0.45, 0.8, n1)
    sale = np.clip(0.40 * bord + 0.025 * A[0] + 0.02 * A[1] * n1 + 0.012 * A[2] + 0.03 * pas(0.66, 0.94, filet) + 0.012 * n1, 0, 0.8).astype(F)
    h = (bruit(H, W, 700, 11, 2) - 0.5) * 0.9 + (bruit(H, W, 230, 12, 2) - 0.5) * 0.10
    k = Couche(np.repeat((0.16 + 0.10 * n2 * sale)[..., None], 3, -1).astype(F) * np.array([1.0, 0.92, 0.78], F), joindre(normale_de(h, N, 0.9), normale_de(sale * 0.05, N, 0.6)), h, np.clip(0.025 + 0.75 * sale, 0.02, 0.8), 1 - 0.3 * np.clip(bord, 0, 1))
    livrer("Verre", k, N, ["SurfaceImperfections012", "SurfaceImperfections013", "SurfaceImperfections018"], None, 1.0, 1.0, plus={"Salete": sale})


if __name__ == "__main__":
    a = sys.argv[1:]
    L = ["Verre", "Tile_White", *T]
    if a and "/" in a[0]:
        i, m = map(int, a[0].split("/"))
        L = L[i::m]
    elif a:
        L = a
    t = time.time()
    for q in L:
        Verre() if q == "Verre" else Tile_White() if q == "Tile_White" else une(q)
    print(len(L), "matières en", round(time.time() - t), "s")
