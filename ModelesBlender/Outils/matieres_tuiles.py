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
    "Brick": ("Tas_Brique_Stries", 0.9, 9, 0.90, 0, dict(brique=1)), "Brick_Old": ("Anc_Brick_Old", 1.2, 16, None, 0, dict(sat=0.7)),
    "Wall_Worn": ("worn_plaster_wall", 1.8, 9, None, 0, dict(sat=0.6)), "Wall_Stone_Bare": ("plaster_stone_wall_02", 2.12, 40, None, 0, {}),
    "Wall_Stucco": ("white_stucco_02", 1.8, 6, 0.92, 1, {}), "Wall_Ribbed": ("ribbed_concrete_wall", 2.0, 30, 0.90, 1, {}),
    "Brick_Thin": ("exterior_wall_cladding", 2.0, 8, 0.82, 1, {}), "Wall_Hollow_Block": ("ribbed_block_wall", 1.9, 12, None, 0, dict(sat=0.45)),
    "Wall_Red_Old": ("red_plaster_weathered", 2.0, 4, None, 0, {}), "Tile_Mosaic": ("rounded_square_tiled_wall", 2.0, 2.5, 0.35, 0, {}),
    "Stone_Tile": ("stone_tile_wall", 2.0, 3, 0.45, 1, {}), "Wood_Crackled": ("wood_peeling_paint_weathered", 0.76, 1.5, 0.80, 0, {}),
    "Wall_Peeling": ("cracked_concrete_wall", 1.4, 9, None, 0, {}), "Wall_Damaged": ("damaged_plaster", 1.85, 14, None, 0, dict(sat=0.8)),
    "Stone_Rubble": ("Anc_Stone_Rubble", 2.0, 40, None, 0, dict(sat=0.8)), "Stone_Cladding": ("Anc_Stone_Cladding", 1.9, 12, None, 0, {}),
    "Marble_Dark": ("Anc_Marble_Dark", 1.6, 0.2, 0.24, 0, {}), "Granite": ("Anc_Granite", 1.0, 0.2, 0.32, 0, {}),
    "Tile_Deco": ("Anc_Tile_Deco", 1.3, 2.0, 0.22, 0, dict(carreaux=8, trait=1.5)), "Tile_Deco_B": ("Anc_Tile_Deco_B", 1.2, 2.0, 0.22, 0, dict(carreaux=8, trait=1.0)), "Tile_Deco_C": ("Anc_Tile_Deco_C", 1.2, 2.0, 0.22, 0, dict(carreaux=8, trait=1.4)), "Tile_Deco_D": ("Anc_Tile_Deco_D", 1.2, 2.0, 0.22, 0, dict(carreaux=8, trait=1.3)),
    "Glaze": ("Anc_Tile_White", 0.6, 1.2, 0.18, 1, {}), "Tile_Floor": ("terrazzo_tiles", 2.0, 1.5, 0.38, 0, {}),
    "Tile_Cement": ("Tiles131", 1.5, 1.5, 0.45, 0, {}), "Tile_Checker": ("Anc_Tile_Checker", 1.6, 2.0, 0.30, 0, {}), "Tile_Facade": ("Anc_Tile_Facade", 2.0, 4, 0.40, 0, {}), "Tile_Sky": ("Anc_Tile_Sky", 1.0, 2.0, 0.20, 0, {}),
    "Roof_Clay": ("clay_roof_tiles_02", None, 45, 0.82, 0, {}), "Roof_Glazed": ("clay_roof_tiles_02", None, 45, 0.30, 1, {}), "Terracotta": ("Anc_Terracotta", 0.6, 1.2, 0.80, 1, {}),
    "Shutter_Steel": ("painted_metal_shutter", 2.0, 14, 0.48, 1, {}), "Shutter_Rusty": ("rusted_shutter", 1.8, 14, 0.75, 0, {}),
    "Corrugated": ("corrugated_iron", 1.12, 18, None, 0, {}), "Corrugated_Old": ("corrugated_iron", 1.12, 18, None, 0, dict(rouillee=1)),
    "Grille_Curtain": ("Anc_Grille_Curtain", 0.4, 2, 0.45, 1, {}), "Fence_Mesh": ("Anc_Fence_Mesh", 0.6, 3, 0.5, 0, {}), "Fence_Welded": ("Anc_Fence_Welded", 1.0, 3, 0.5, 1, {}),
    "Roof_Membrane": ("bitumen", 4.0, 4, 0.88, 0, {}), "Solar_Panel": ("Anc_Solar_Panel", 1.3, 0.5, 0.14, 0, {}), "Rubber": ("Anc_Rubber", 0.75, 0.6, 0.80, 1, {}),
    "Fabric_Canvas": ("Anc_Fabric_Canvas", 0.4, 0.6, 0.90, 1, {}), "Fabric_Stripes": ("Anc_Fabric_Stripes", 1.0, 0.6, 0.90, 0, {}), "Fabric_Check": ("Anc_Fabric_Check", 0.5, 0.6, 0.92, 0, dict(sat=0.62)), "Fabric_Check_Blue": ("Anc_Fabric_Check_Blue", 0.5, 0.6, 0.92, 0, dict(sat=0.42)),
    "Fabric_Linen": ("rough_linen", 0.5, 0.8, 0.92, 1, {}), "Fabric_Towel": ("Anc_Fabric_Towel", 0.5, 2.0, 0.95, 1, {}), "Rug": ("Anc_Rug", 0.6, 4, 0.95, 0, {}), "Rug_Pattern": ("Anc_Rug_Pattern", 0.8, 4, 0.95, 0, {}),
    "Wicker": ("Anc_Wicker", 0.35, 4, 0.70, 0, {}), "Reed": ("bamboo_wall", None, 12, 0.72, 0, {}), "Thatch": ("Anc_Thatch", 0.9, 15, 0.93, 1, {}), "Rope": ("Anc_Rope", 0.2, 4, 0.92, 0, {}), "Cardboard": ("Anc_Cardboard", 0.6, 0.3, 0.90, 0, {}),
    "Palm_Bark": ("Anc_Palm_Bark", 1.5, 15, 0.92, 0, {}), "Palm_Trunk": ("Anc_Palm_Trunk", 1.3, 10, 0.92, 0, {}), "Bark": ("bark_willow_02", 1.0, 18, 0.92, 0, dict(sat=0.75)),
    "Sand": ("park_sand", 2.0, 10, 0.94, 0, {}), "Rubble": ("concrete_debris", 2.0, 45, 0.93, 0, dict(sat=0.9)), "Gravel": ("gravel_stones", 3.0, 28, 0.90, 0, dict(gain=(5.4, 4.7, 3.7))), "Ice": ("gravel_stones", 1.5, 14, 0.20, 1, {}), "Powder": ("park_sand", 1.1, 5, 0.96, 1, {}),
    **{"Tas_" + k: ("Tas_" + k, None, p, None, 0, {}) for k, p in (("Orange", 60), ("Citron", 45), ("Tomate", 55), ("Pomme", 55), ("Piment", 36), ("Figue", 40), ("Oignon", 60), ("Mais", 4), ("Brique_Trous", 30), ("Brique_Stries", 6))},
    # matières d'usure, communes à toutes les pièces (Usure.blend) : ce qu'on voit là où la peinture, le vernis ou l'émail est parti
    "Usure_Rouille": ("rust_coarse_01", 0.9, 1.6, 0.90, 0, dict(moy=(108, 70, 46), contraste=0.85)), "Usure_Bois": ("Wood086", 1.3, 1.6, 0.92, 0, dict(moy=(134, 121, 102), contraste=0.9)),
    "Usure_Mortier": ("brushed_concrete", 1.2, 3.0, 0.93, 0, dict(moy=(168, 160, 146), contraste=1.2)), "Usure_Terre_Cuite": ("Anc_Terracotta", 0.5, 1.4, 0.86, 0, dict(moy=(172, 122, 92), contraste=1.2)),
    "Enduit_Propre": ("painted_plaster_wall", 2.4, 2.0, 0.80, 0, dict(moy=(222, 219, 211), contraste=0.8)),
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
    if o.get("contraste"):
        m = k.c.mean((0, 1))
        k.c = np.clip(m + (k.c - m) * o["contraste"], 0.004, 0.95).astype(F)
    if o.get("moy"):
        k.moyenne(o["moy"])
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
    if o.get("rouillee"):                                                # vieille tôle : galvanisé terni, rouille par plaques qui coule dans le creux des ondes
        q = source(S, "rust_coarse_01", H, W, px, 1.6, taille_m=0.9, periode=(False, False))
        g, m2 = bruit(H, W, W / 3, 4, 71), bruit(H, W, W / 24, 5, 72)
        coule = bruit(H // 16, W, W / 40, 4, 73)
        coule = np.repeat(coule, 16, 0)[:H]                              # étiré dans le sens de l'eau
        t = pas(0.47, 0.66, 0.50 * g + 0.26 * m2 + 0.24 * coule)
        zinc = k.c * np.array([0.60, 0.60, 0.585], F)
        rq = q.c * np.array([1.0, 0.86, 0.78], F) * (0.65 + 0.6 * m2)[..., None]
        halo = pas(0.36, 0.55, 0.50 * g + 0.26 * m2 + 0.24 * coule) * 0.45                # autour, le zinc jaunit
        zinc = zinc * (1 - halo[..., None]) + zinc * np.array([1.0, 0.72, 0.48], F) * halo[..., None]
        k.c = (zinc * (1 - t[..., None]) + rq * t[..., None]).astype(F)
        k.r = np.clip(0.55 + 0.33 * t + 0.10 * (z - 0.5), 0.2, 0.96).astype(F)
        k.n = k.n * (1 - 0.35 * t[..., None]) + q.n * 0.35 * t[..., None]
        k.n = (k.n / np.linalg.norm(k.n, axis=-1, keepdims=True)).astype(F)
    if o.get("brique"):                                                  # brique creuse rouge de 30 x 15, un rang sur deux décalé, mortier gris qui bave, terre cuite plus ou moins cuite
        k0 = source(S, src, H, W, px, prof, taille_m=tx, periode=(True, True))      # déjà raccordée d'un bord à l'autre : pas de fondu, il traversait un rang
        k.c, k.n, k.h, k.r, k.o = k0.c, k0.n, k0.h, k0.r.copy(), k0.o
        nx, ny = 3, 4
        bw, bh = W // nx, H // ny
        for v in range(1, ny, 2):
            for c_ in ("c", "n", "h", "r", "o"):
                a = getattr(k, c_)
                a[v * bh:(v + 1) * bh] = np.roll(a[v * bh:(v + 1) * bh], bw // 2, 1)
        y, x = np.meshgrid(np.arange(H), np.arange(W), indexing="ij")
        v = np.minimum(y // bh, ny - 1)
        u = (x + (v % 2) * (W - bw // 2)) % W
        n_ = u // bw
        h_ = lambda q: np.random.default_rng(q).random((ny, nx + 1)).astype(F)[v, n_]
        teinte = np.array([[0.34, 0.130, 0.072], [0.37, 0.155, 0.088], [0.29, 0.105, 0.060]], F)[(h_(5) * 2.99).astype(int)]
        lum = k.c @ LUM
        k.c = teinte * (lum / lum.mean() * (0.86 + 0.28 * h_(6)) * (0.86 + 0.28 * bruit(H, W, W / 7, 5, 85)))[..., None]
        dx, dy = np.minimum(u % bw, bw - u % bw) / px * 1000, np.minimum(y % bh, bh - y % bh) / px * 1000
        g = bruit(H, W, W / 30, 4, 81)
        d = np.minimum(dx, dy) - 3.0 - 9.0 * g                           # demi-joint de 3 à 12 mm, bord irrégulier
        j = 1 - pas(-1.0, 1.6, d)
        m = source(S, "brushed_concrete", H, W, px, 2.0, taille_m=1.2, periode=(False, False))
        ml = m.c @ LUM
        mort = np.array([0.40, 0.375, 0.335], F) * (ml / ml.mean() * (0.88 + 0.24 * fin))[..., None]
        bave = pas(0.60, 0.80, bruit(H, W, W / 9, 5, 83)) * pas(40.0, 5.0, np.minimum(dx, dy)) * 0.65      # bavures de mortier et poussière de ciment
        j = np.maximum(j, bave)
        k.c = (k.c * (1 - j[..., None]) + mort * j[..., None]).astype(F)
        k.h = (np.where(np.minimum(dx, dy) < 14, np.maximum(k.h, np.median(k.h) - 0.0), k.h) * (1 - j) + (np.median(k.h) - 3.0 + 5.0 * (g - 0.5) + 2 * bave) * j).astype(F)
        k.o = np.clip(k.o * (1 - j) + j * 0.92, 0, 1).astype(F)
        gx, gy = np.gradient(k.h, axis=1) * px / 1000, np.gradient(k.h, axis=0) * px / 1000
        nn = np.stack([-gx, gy, np.ones_like(gx)], -1)
        k.n = (nn / np.linalg.norm(nn, axis=-1, keepdims=True)).astype(F)
    if nom in ("Corrugated", "Fence_Mesh", "Grille_Curtain"):
        k.m = np.clip(1.15 - 2.2 * (k.c.max(-1) - k.c.min(-1)) / (k.c.max(-1) + 1e-4), 0, 1) * 0.85
    if o.get("carreaux"):                                                # faïence peinte à la main : bleu cobalt profond, chaque carreau a sa cuisson, quelques-uns sont passés, joints encrassés
        c = o["carreaux"]
        e = np.clip((k.c.max(-1) - k.c.min(-1)) / (k.c.max(-1) + 1e-4) * o["trait"], 0, 1)[..., None]      # le trait bleu, sans le fond
        fond = np.array([0.80, 0.77, 0.68], F) * np.clip(k.c @ LUM / 0.80, 0.55, 1.08)[..., None]
        bleu = np.array([0.012, 0.050, 0.235], F) * (0.75 + 0.7 * fin)[..., None]
        k.c = (fond * (1 - e) + bleu * e).astype(F)
        y, x = np.meshgrid(np.arange(H) * c // H, np.arange(W) * c // W, indexing="ij")
        h_ = lambda q: np.random.default_rng(q).random((c, c)).astype(F)[y, x]
        k.c = k.c * (0.86 + 0.20 * h_(41))[..., None] * (1 + (h_(42)[..., None] - 0.5) * np.array([0.05, 0.0, -0.07], F))
        passe = (h_(43) > 0.93)[..., None] * 0.35                        # carreau remplacé ou délavé
        k.c = k.c * (1 - passe) + np.array([0.55, 0.54, 0.50], F) * passe
        fx, fy = np.arange(W) * c / W % 1, np.arange(H) * c / H % 1
        b = np.minimum(np.minimum(fx, 1 - fx)[None, :], np.minimum(fy, 1 - fy)[:, None]) * W / c / px * 1000      # distance au joint, en mm
        j = np.exp(-b / 2.2) * (0.55 + 0.45 * z)
        k.c = (k.c * (1 - j[..., None]) + np.array([0.30, 0.27, 0.22], F) * j[..., None]).astype(F)
        k.r = np.clip(k.r + 0.55 * j + 0.10 * (h_(44) - 0.5), 0.08, 0.95).astype(F)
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
    c = np.repeat(l[..., None], 3, -1)
    sale = bruit(H, W, 150, 31, 5)
    cj = np.array([0.42, 0.40, 0.355], F) * (0.85 + 0.25 * sale)[..., None]
    c = c * (1 - joint[..., None]) + cj * joint[..., None]
    h = k.h - k.h.mean() - 1.3 * joint + r.normal(0, 0.16, (n, n)).astype(F)[i] * (1 - joint)
    nrm = joindre(normale_de(lisser(h, 0.8), px, 1.0), g.n)
    ao = np.clip(1 - 0.45 * lisser(joint, 5) - 0.25 * joint, 0, 1)
    fin = bruit(H, W, 34, 41, 5)
    rug = np.clip(0.13 + 0.10 * sale + 0.06 * (fin - 0.5), 0.07, 0.5) * (1 - joint) + 0.88 * joint
    place = np.clip(0.5 + ((bruit(H, W, 26, 21, 4) - 0.735) * 14 - b * 0.50 + 1.6 * (manque < 0.14)[i]) * 0.11, 0, 1) * (1 - joint)      # 1 = l'émail saute en premier ; la carte _Usure sert de masque
    q = Couche(c.astype(F), nrm, h.astype(F), rug.astype(F), ao.astype(F))
    q.p = (1 - joint).astype(F)
    livrer("Tile_White", q, px, ["Anc_Tile_Deco", "Anc_Tile_White"], None, tx, tx, plus={"Usure": place.astype(F)})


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
    filet = np.rot90(bruit(W, H, 9, 9, 4, 0.55, 90.0)) * pas(0.40, 0.75, np.rot90(bruit(W, H, 60, 10, 3, 0.5, 30.0))) * np.clip(1.15 - 0.9 * y, 0, 1)      # longues coulures parties du haut, de plus en plus pâles
    coin = np.exp(-np.hypot(np.minimum(x, 1 - x), 1 - y) / 0.10) * (0.4 + 0.9 * n1)      # poussière amassée dans les angles du bas
    sale = np.clip(0.085 * bord * pas(0.30, 0.75, n1) + 0.025 * A[0] + 0.02 * A[1] * n1 + 0.012 * A[2] + 0.035 * pas(0.50, 0.85, filet) + 0.11 * coin + 0.012 * n1, 0, 0.8).astype(F)
    h = (bruit(H, W, 700, 11, 2) - 0.5) * 0.9 + (bruit(H, W, 230, 12, 2) - 0.5) * 0.10
    k = Couche(np.repeat((0.16 + 0.10 * n2 * sale)[..., None], 3, -1).astype(F) * np.array([1.0, 0.92, 0.78], F), joindre(normale_de(h, N, 0.9), normale_de(sale * 0.05, N, 0.6)), h, np.clip(0.025 + 0.012 * n1, 0.02, 0.8), 1 - 0.3 * np.clip(bord, 0, 1))
    livrer("Verre", k, N, ["SurfaceImperfections012", "SurfaceImperfections013", "SurfaceImperfections018"], None, 1.0, 1.0, plus={"Salete": sale})


def Grille_Ventilo():
    """Grille de ventilateur de climatiseur, une image = la grille entière (50 cm) : anneaux de fil de 3 mm soudés sur huit rayons, peinture photographiée. Rouille des soudures : carte _Usure."""
    H = W = N
    tx = 0.50
    px = W / tx
    k = source(S, "blue_metal_plate", H, W, px, 0.15, taille_m=1.2, periode=(False, False))
    y, x = np.meshgrid((np.arange(H, dtype=F) + 0.5) / px * 1000 - 250, (np.arange(W, dtype=F) + 0.5) / px * 1000 - 250, indexing="ij")      # mm
    r, a = np.hypot(x, y), np.arctan2(y, x)
    fil = lambda d, q: np.sqrt(np.clip(q * q - d * d, 0, None))            # demi-rond d'un fil de rayon q
    pas_an = 15.0
    d = np.abs((r - 52) % pas_an - pas_an / 2)
    an = np.where((r > 52) & (r < 232), fil(d, 1.7), 0) + 0
    ang = (a + 0.20 * np.clip(r / 240, 0, 1)) % (np.pi / 4)                # rayons un peu vrillés, comme les vraies grilles moulées
    dr = np.minimum(ang, np.pi / 4 - ang) * r
    ray = np.where((r > 46) & (r < 238), fil(dr, 2.4), 0)
    tour = fil(np.abs(r - 239), 4.2)
    moyeu = np.where(r < 50, 3.0 + 2.0 * np.sqrt(np.clip(1 - (r / 50) ** 2, 0, 1)), 0) - 1.2 * np.exp(-((r - 30) / 1.6) ** 2)
    h = np.maximum(np.maximum(an + 1.6 * (an > 0), ray), np.maximum(tour, moyeu)).astype(F)
    op = (h > 0.05).astype(F)
    soude = np.exp(-(dr / 7) ** 2) * (an > 0) * (r > 52)
    b1, b2 = bruit(H, W, 210, 4, 4), bruit(H, W, 18, 7, 5, 0.7)
    place = np.clip(soude * (0.35 + 0.65 * b1) * 0.8 + 0.40 * pas(0.62, 0.90, b1) * (y > 0) + 0.35 * (b2 - 0.5), 0, 1)      # soudures d'abord, puis le bas
    l = k.c @ LUM
    c = np.repeat((np.clip(l / l.mean(), 0.7, 1.25) * 0.62)[..., None], 3, -1)
    c *= (0.80 + 0.20 * pas(0.0, 1.4, h))[..., None]
    q = Couche(c.astype(F), joindre(normale_de(lisser(h, 0.7), px, 1.0), k.n), h, np.clip(0.36 + 0.22 * (b1 - 0.5) + 0.12 * (b2 - 0.5), 0.15, 0.95).astype(F), np.clip(0.55 + 0.45 * pas(0.0, 2.0, h), 0, 1).astype(F))
    q.p = np.ones_like(q.h)
    livrer("Grille_Ventilo", q, px, ["blue_metal_plate"], op, 1.0, 1.0, plus={"Usure": place.astype(F)})


if __name__ == "__main__":
    a = sys.argv[1:]
    L = ["Verre", "Tile_White", "Grille_Ventilo", *T]
    if a and "/" in a[0]:
        i, m = map(int, a[0].split("/"))
        L = L[i::m]
    elif a:
        L = a
    t = time.time()
    for q in L:
        {"Verre": Verre, "Tile_White": Tile_White, "Grille_Ventilo": Grille_Ventilo}.get(q, lambda: une(q))()
    print(len(L), "matières en", round(time.time() - t), "s")
