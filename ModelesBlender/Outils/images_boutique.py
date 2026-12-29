"""Images des petites marchandises, faites avec des photos libres (CC0) : croûte de pain, journaux, emballages. Aucun mot lisible, aucune marque. python -I images_boutique.py

Résultat : Sources/Croute/ (matière à répéter) ; Matieres/Scan_journaux/ (4 unes, 2 x 2) ; Matieres/Scan_produits/ (16 emballages, 4 x 4).
"""
import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(sys.argv[0])))
from compo import *                                                      # noqa: E402,F403
from compo import _ecrire                                                # noqa: E402
R = os.path.dirname(ICI)
S = os.path.join(R, "Sources")
G = np.random.default_rng(7)


def photo(p, x0, y0, x1, y1, w, h):
    """Morceau d'une photo (cadre en fractions), ramené à w x h."""
    b = oiio.ImageBuf(os.path.join(S, p))
    s = b.spec()
    b = oiio.ImageBufAlgo.cut(b, roi=oiio.ROI(int(x0 * s.width), int(x1 * s.width), int(y0 * s.height), int(y1 * s.height), 0, 1, 0, 3))
    a = oiio.ImageBufAlgo.resize(b, roi=oiio.ROI(0, w, 0, h)).get_pixels(oiio.FLOAT)
    return a[..., :3].astype(F)


def croute():
    a = photo("Modeles/croissant/textures/croissant_diff_2k.jpg", 0.27, 0.22, 0.73, 0.62, 512, 512)
    a = a - lisser(a, 90) + a.mean((0, 1))                               # lumière égale, puis raccord en miroir
    a = np.concatenate([a, a[:, ::-1]], 1)
    a = np.concatenate([a, a[::-1]], 0)
    l = a.mean(-1)
    d = os.path.join(S, "Croute")
    os.makedirs(d, exist_ok=True)
    h = np.clip(0.5 + (lisser(l, 2) - lisser(l, 40)) * 1.6, 0, 1)
    _ecrire(os.path.join(d, "couleur.jpg"), np.clip(a, 0, 1), 8, 95)
    _ecrire(os.path.join(d, "hauteur.png"), h, 16)
    _ecrire(os.path.join(d, "rugosite.jpg"), np.clip(0.62 - 0.35 * (l - l.mean()), 0.3, 0.9), 8, 95)
    _ecrire(os.path.join(d, "normale.png"), normale_de(h * 2.0, 1024 / 0.25) * 0.5 + 0.5, 8)
    _ecrire(os.path.join(d, "occlusion.jpg"), np.clip(0.6 + 0.8 * (h - 0.35), 0, 1), 8, 95)
    json.dump(dict(site="Poly Haven", id="Croute", lien="https://polyhaven.com/a/croissant", licence="CC0", type="morceau de la photo du croissant", taille_m=[0.25, 0.25]), open(os.path.join(d, "source.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)


def lignes(w, h, corps, encre=0.62):
    """Colonne de texte vue de loin : des mots gris, flous, sans aucune lettre."""
    a = np.zeros((h, w), F)
    y = corps
    while y < h - corps:
        x = 0
        fin = w if G.random() > 0.12 else int(w * G.uniform(0.3, 0.8))
        while x < fin:
            m = int(corps * G.uniform(1.0, 4.2))
            a[y:y + max(1, int(corps * 0.55)), x:min(fin, x + m)] = encre * G.uniform(0.75, 1.0)
            x += m + max(1, int(corps * 0.6))
        y += int(corps * 1.45) + 1
    return lisser(a * (0.7 + 0.6 * bruit(h, w, 3, int(G.integers(99)), 2)), 0.6)


def finir(nom, a, rug, note, sources, relief=None):
    d = os.path.join(R, "Matieres", nom)
    os.makedirs(os.path.join(d, "2K"), exist_ok=True)
    H, W = a.shape[:2]
    n = normale_de(relief if relief is not None else (bruit(H, W, 60, 3, 4) * 0.6).astype(F), 2000, 1.0)
    for k, v, e, b in (("Couleur", np.clip(a, 0, 1), "jpg", 8), ("Normal", n * 0.5 + 0.5, "png", 8), ("Rugosite", np.clip(rug + 0.12 * (bruit(H, W, 90, 9, 4) - 0.5), 0.08, 0.95), "jpg", 8), ("Occlusion", np.ones((H, W), F), "jpg", 8)):
        _ecrire(os.path.join(d, "2K", f"{nom}_{k}.{e}"), v, b, 94)
    json.dump(dict(nom=nom, taille_m=[1.0, 1.0], pixels=[W, H], profondeur_mm=0.0, cartes=["Couleur", "Normal", "Occlusion", "Rugosite"], sources=sources, note=note), open(os.path.join(d, "fiche.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("IMAGE", nom, a.shape)


def journaux():
    W = H = 1024
    p = photo("Anc_Cardboard/couleur.jpg", 0, 0, 1, 1, W, H)
    papier = np.repeat((p.mean(-1) / p.mean())[..., None], 3, -1) * np.array([0.80, 0.785, 0.735], F)
    P = [("palermo_sidewalk", 0.30, 0.42, 0.52, 0.60), ("Tas_Orange/couleur.jpg", 0, 0, 1, 0.6), ("Poissons_FDA/Sparus_aurata.jpg", 0.05, 0.155, 0.95, 0.63), ("coral_stone_wall", 0, 0, 1, 0.6)]
    for k in range(4):
        x0, y0, w = (k % 2) * 512, (k // 2) * 512, 512
        c = papier[y0:y0 + w, x0:x0 + w]
        m = 22
        titre = [(0.62, 0.05, 0.05), (0.06, 0.14, 0.36), (0.09, 0.09, 0.09), (0.05, 0.30, 0.18)][k]
        c[m:m + 58, m:w - m] = c[m:m + 58, m:w - m] * 0.15 + np.array(titre, F) * 0.85                 # bandeau du titre, vide
        c[m + 74:m + 78, m:w - m] *= 0.3
        g = lignes(w - 2 * m, 74, 26, 0.85)
        c[m + 90:m + 164, m:w - m] *= (1 - g)[..., None]
        q = P[k]
        f = q[0] if "." in q[0] else next(os.path.join(q[0], z) for z in sorted(os.listdir(os.path.join(S, q[0]))) if z.lower().endswith((".jpg", ".png")) and "coul" in z) if os.path.isdir(os.path.join(S, q[0])) and any("coul" in z for z in os.listdir(os.path.join(S, q[0]))) else "Tas_Citron/couleur.jpg"
        im = photo(f, *(q[1:] if f != "Tas_Citron/couleur.jpg" else (0, 0, 1, 0.6)), 300, 190)
        gris = im.mean(-1, keepdims=True)
        im = np.clip((im * 0.55 + gris * 0.45) * 0.85 + 0.06, 0, 1) if k % 2 == 0 else np.clip(np.repeat(gris, 3, -1) * 0.8 + 0.08, 0, 1)
        d = 0 if k % 2 else w - 2 * m - 300
        c[200:390, m + d:m + d + 300] = im * c[200:390, m + d:m + d + 300] * 1.2
        o = m if d else m + 312
        c[200:390, o:o + 156] *= (1 - lignes(156, 190, 6))[..., None]
        for j in range(3):
            c[402:w - m, m + j * 158:m + j * 158 + 150] *= (1 - lignes(150, w - m - 402, 6))[..., None]
        c *= (0.90 + 0.14 * bruit(w, w, 120, 20 + k, 3))[..., None]
    finir("Scan_journaux", papier, 0.80, "unes de journaux sans texte : des traits gris, des photos libres", ["https://polyhaven.com (CC0)", "photo FDA (domaine public)"])


def produits():
    W = H = 1024
    a = np.zeros((H, W, 3), F)
    im = [("Tas_Tomate/couleur.jpg", (0.70, 0.05, 0.04)), ("Tas_Citron/couleur.jpg", (0.95, 0.80, 0.18)), ("Tas_Piment/couleur.jpg", (0.10, 0.34, 0.16)), ("Tas_Orange/couleur.jpg", (0.94, 0.45, 0.08)),
          ("Poissons_FDA/Scomber_colias.jpg", (0.08, 0.22, 0.48)), ("Tas_Oignon/couleur.jpg", (0.88, 0.84, 0.74)), ("Croute/couleur.jpg", (0.45, 0.24, 0.12)), ("Tas_Mais/couleur.jpg", (0.12, 0.42, 0.24)),
          ("Tas_Pomme/couleur.jpg", (0.90, 0.88, 0.84)), ("Tas_Figue/couleur.jpg", (0.42, 0.12, 0.28)), ("Tas_Tomate/couleur.jpg", (0.90, 0.88, 0.83)), ("Poissons_FDA/Pagrus_pagrus.jpg", (0.80, 0.66, 0.16)),
          (None, (0.16, 0.36, 0.62)), (None, (0.86, 0.86, 0.84)), (None, (0.70, 0.12, 0.12)), (None, (0.20, 0.46, 0.44))]
    yy, xx = np.mgrid[0:256, 0:256].astype(F) / 256
    for k, (f, t) in enumerate(im):
        c = np.ones((256, 256, 3), F) * np.array(t, F)
        c *= (0.93 + 0.12 * yy)[..., None]
        bande = np.array([(0.94, 0.92, 0.86), (0.12, 0.12, 0.13), (0.85, 0.12, 0.10), (0.92, 0.72, 0.16)][(k * 7 + k // 4) % 4], F)
        c[14:20] = c[236:242] = bande
        if f:                                                            # photo du contenu, dans un ovale
            cadre = (0.10, 0.12, 0.95, 0.62) if "FDA" in f else (0, 0, 0.6, 0.6)
            q = photo(f, *cadre, 256, 256)
            q = np.clip(q * (0.55 / max(0.2, q.mean())) ** 0.5, 0, 1)
            m = pas(1.0, 0.93, np.sqrt(((xx - 0.5) / 0.40) ** 2 + ((yy - 0.64) / 0.24) ** 2))[..., None]
            lis = pas(1.10, 1.06, np.sqrt(((xx - 0.5) / 0.40) ** 2 + ((yy - 0.64) / 0.24) ** 2))[..., None]
            c = c * (1 - lis) + bande * lis
            c = c * (1 - m) + q * m
        else:
            m = ((xx + yy * 0.6) * 5 % 1 > 0.5).astype(F)[..., None] * pas(0.45, 0.47, yy)[..., None]
            c = c * (1 - m * 0.75) + bande * m * 0.75
        e = ((np.abs(xx - 0.5) < 0.36) & (yy > 0.13) & (yy < 0.33)).astype(F)
        e = lisser(e, 0.8)[..., None]                                     # étiquette du nom : vide
        c = c * (1 - e) + np.array((0.95, 0.93, 0.88), F) * e
        z = np.zeros((256, 256), F)
        z[70:80, 70:186] = lignes(116, 10, 5, 0.5)[:10]
        c *= (1 - z)[..., None]
        c *= (0.92 + 0.12 * bruit(256, 256, 40, 60 + k, 4))[..., None]
        y, x = (k // 4) * 256, (k % 4) * 256
        c = c * 0.80 + c.mean(-1, keepdims=True) * 0.20                    # encres un peu passées
        a[y:y + 256, x:x + 256] = c
    finir("Scan_produits", a, 0.42, "16 emballages inventés, étiquettes vides, photos libres", ["https://polyhaven.com (CC0)", "photos FDA (domaine public)"])


def cartes():
    """Jeu de cartes usé : 7 faces et 1 dos (4 x 2). Points dessinés, papier photographié, coins sales."""
    w, h = 256, 384
    p = photo("Anc_Cardboard/couleur.jpg", 0, 0, 1, 1, 4 * w, 2 * h)
    a = np.repeat((p.mean(-1) / p.mean())[..., None], 3, -1) * np.array([0.80, 0.775, 0.70], F)
    y, x = np.mgrid[0:h, 0:w].astype(F)

    def signe(k, cx, cy, t, bas):
        u, v = (x - cx) / t, (y - cy) / t * (-1 if bas else 1)
        if k == 0:                                                       # carreau
            return np.abs(u) * 1.25 + np.abs(v) < 0.95
        o = lambda a0, b0, r: (u - a0) ** 2 + (v - b0) ** 2 < r * r
        if k == 1:                                                       # coeur
            return o(-0.42, -0.35, 0.48) | o(0.42, -0.35, 0.48) | ((np.abs(u) * 1.02 + v < 0.92) & (v > -0.22))
        if k == 2:                                                       # pique
            return o(-0.42, 0.25, 0.44) | o(0.42, 0.25, 0.44) | ((np.abs(u) - v * 0.92 < 0.92) & (v < 0.18) & (np.abs(u) < 0.86 + v)) | ((np.abs(u) < 0.10 + 0.32 * (v - 0.2)) & (v > 0.2) & (v < 0.95))
        return o(0, -0.42, 0.42) | o(-0.45, 0.16, 0.42) | o(0.45, 0.16, 0.42) | ((np.abs(u) < 0.10 + 0.32 * (v - 0.1)) & (v > 0) & (v < 0.95))
    P = {1: [(0, 0)], 3: [(0, -1), (0, 0), (0, 1)], 4: [(-1, -1), (1, -1), (-1, 1), (1, 1)], 5: [(-1, -1), (1, -1), (0, 0), (-1, 1), (1, 1)], 6: [(-1, -1), (1, -1), (-1, 0), (1, 0), (-1, 1), (1, 1)], 7: [(-1, -1), (1, -1), (0, -0.5), (-1, 0), (1, 0), (-1, 1), (1, 1)], 2: [(0, -1), (0, 1)]}
    for i, (n, k) in enumerate(((7, 0), (1, 2), (5, 1), (3, 3), (6, 2), (4, 0), (2, 1), (0, 0))):
        y0, x0 = (i // 4) * h, (i % 4) * w
        c = a[y0:y0 + h, x0:x0 + w]
        if n:
            m = np.zeros((h, w), bool)
            for q, z in P[n]:
                m |= signe(k, 128 + q * 58, 192 + z * 112, 27 if n > 1 else 58, z > 0)
            m |= signe(k, 26, 34, 13, False) | signe(k, w - 26, h - 34, 13, True)
            e = np.array([0.58, 0.05, 0.05] if k < 2 else [0.05, 0.05, 0.055], F)
        else:                                                            # dos : losanges croisés dans un cadre
            f = (x > 18) & (x < w - 18) & (y > 18) & (y < h - 18)
            m = f & ((((x + y) % 22 < 4) | ((x - y) % 22 < 4)) | (x < 25) | (x > w - 25) | (y < 25) | (y > h - 25) | ((((x + 11) % 22 - 11) ** 2 + ((y) % 22 - 11) ** 2) < 9))
            e = np.array([0.50, 0.07, 0.08], F)
        m = lisser(m.astype(F), 0.8)[..., None]
        c[:] = c * (1 - m * 0.94) + e * m * 0.94
        b = np.minimum(np.minimum(x, w - x), np.minimum(y, h - y))
        s = np.clip(1 - b / 26, 0, 1) * (0.35 + 0.65 * bruit(h, w, 30, 80 + i, 3)) * 0.5 + 0.10 * bruit(h, w, 90, 90 + i, 3)
        c[:] = c * (1 - s[..., None] * np.array([0.35, 0.42, 0.52], F))
    finir("Scan_cartes", a, 0.45, "sept cartes à jouer et un dos : points dessinés, papier photographié", ["ambientCG (CC0)"])


if __name__ == "__main__":
    for f in (sys.argv[1:] or ["croute", "journaux", "produits", "cartes"]):
        globals()[f]()
