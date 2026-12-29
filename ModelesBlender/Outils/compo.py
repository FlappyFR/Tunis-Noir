"""Assemble des matières SCANNÉES en une matière complète du jeu (numpy, sans Blender).

Rien n'est peint ni inventé : la couleur vient toujours d'une photo. On cale l'échelle réelle, on superpose des couches par la hauteur
(la couche du dessus reste dans les creux et casse net sur les bosses), puis on enregistre :
    Matieres/<Nom>/<Nom>_Couleur.jpg _Normal.png _Rugosite.jpg _Occlusion.jpg _Hauteur.png (16 bits) _Metal.jpg _Teinte.jpg   (4K)
    Matieres/<Nom>/2K/ : les mêmes, réduites (512 pixels par mètre pour 4 m)
_Teinte dit où la peinture peut changer de couleur (blanc) : le bois, la rouille et le mortier gardent la leur.
Les hauteurs se comptent en MILLIMÈTRES pendant le calcul.
"""
import json
import os

import numpy as np
import OpenImageIO as oiio

ICI = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else os.getcwd()
F = np.float32


def lin(c):
    c = np.asarray(c, F)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4).astype(F)


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055).astype(F)


def _chemin(d, role):
    for e in (".jpg", ".png", ".exr"):
        p = os.path.join(d, role + e)
        if os.path.exists(p):
            return p


def lire(p, w, h):
    b = oiio.ImageBuf(p)
    s = b.spec()
    if (s.width, s.height) != (w, h):
        b = oiio.ImageBufAlgo.resize(b, roi=oiio.ROI(0, w, 0, h, 0, 1, 0, min(3, s.nchannels)))
    a = b.get_pixels(oiio.FLOAT)
    return a[..., :3] if a.shape[2] >= 3 else a[..., 0]


def lisser(a, r, etire=1.0):
    """Flou gaussien périodique (rayon en pixels), par transformée de Fourier. etire > 1 : plus long dans la longueur."""
    if r <= 0:
        return a
    h, w = a.shape[:2]
    fy, fx = np.fft.fftfreq(h)[:, None], np.fft.rfftfreq(w)[None]
    g = np.exp(-2 * (np.pi * r) ** 2 * ((fx * etire) ** 2 + fy ** 2)).astype(F)
    if a.ndim == 3:
        return np.stack([lisser(a[..., k], r, etire) for k in range(a.shape[2])], -1)
    return np.fft.irfft2(np.fft.rfft2(a) * g, s=(h, w)).astype(F)


def bruit(h, w, taille_px, graine, octaves=4, rug=0.55, etire=1.0):
    """Image de bruit périodique (0 à 1, moyenne 0,5) : sert seulement de MASQUE de mélange."""
    r = np.random.default_rng(graine)
    out, amp, tot = np.zeros((h, w), F), 1.0, 0.0
    for o in range(octaves):
        n = lisser(r.standard_normal((h, w)).astype(F), max(0.7, taille_px / 2.5 / 2 ** o), etire)
        out += amp * n / (n.std() + 1e-9)
        tot += amp * amp
        amp *= rug
    out /= np.sqrt(tot)
    return (0.5 + 0.5 * np.vectorize(__import__("math").erf, otypes=[F])(np.linspace(-4, 4, 4096)))[np.clip((out + 4) / 8 * 4095, 0, 4095).astype(np.int32)].astype(F)


def pas(a, b, x):
    t = np.clip((x - a) / (b - a + 1e-9), 0, 1)
    return (t * t * (3 - 2 * t)).astype(F)


class Couche:
    """c couleur linéaire, n normale (xyz), h hauteur (mm), r rugosité, o occlusion, m métal, p peinture (0 à 1)."""

    def __init__(self, c, n, h, r, o, m=None, p=None):
        self.c, self.n, self.h, self.r, self.o = c, n, h, r, o
        self.m = np.zeros_like(h) if m is None else m
        self.p = np.zeros_like(h) if p is None else p

    def teinter(self, gain=(1, 1, 1), gamma=1.0, sat=1.0):
        l = self.c @ np.array([0.2126, 0.7152, 0.0722], F)
        c = l[..., None] + (self.c - l[..., None]) * sat
        self.c = np.clip(np.clip(c, 0, None) ** gamma * np.asarray(gain, F), 0, 1).astype(F)
        return self

    def moyenne(self, cible, poids=None):
        """Ramène la couleur moyenne (sRGB 0-255) à la cible, sans toucher au détail."""
        m = np.average(self.c.reshape(-1, 3), axis=0, weights=None if poids is None else poids.ravel())
        self.c = np.clip(self.c * (lin(np.array(cible) / 255) / (m + 1e-6)), 0, 0.96).astype(F)
        return self


def source(dossier, nom, H, W, px_m, prof_mm, taille_m=None, dec=(0, 0), tourne=0, miroir=False, periode=(True, True)):
    """Pose une matière scannée, répétée à sa taille réelle, sur une image H x W de px_m pixels par mètre.
    La taille est ajustée (quelques %) pour que le motif se raccorde aux bords quand periode est vrai."""
    d = os.path.join(dossier, nom)
    s = json.load(open(os.path.join(d, "source.json"), encoding="utf-8"))
    t = taille_m or (s["taille_m"][0] if s.get("taille_m") else 1.0)
    nx, ny = W / px_m / t, H / px_m / t
    w = round(W / max(1, round(nx))) if periode[0] else round(t * px_m)
    h = round(H / max(1, round(ny))) if periode[1] else round(t * px_m)
    if tourne % 2:
        w, h = h, w
    c, n, hh = lin(lire(_chemin(d, "couleur"), w, h)), lire(_chemin(d, "normale"), w, h) * 2 - 1, lire(_chemin(d, "hauteur"), w, h)
    r = lire(_chemin(d, "rugosite"), w, h)
    o = lire(_chemin(d, "occlusion"), w, h) if _chemin(d, "occlusion") else np.ones((h, w), F)
    m = lire(_chemin(d, "metal"), w, h) if _chemin(d, "metal") else np.zeros((h, w), F)
    hh, r, o, m = [x if x.ndim == 2 else x[..., 0] for x in (hh, r, o, m)]
    a, b = np.percentile(hh[::4, ::4], [1, 99])
    hh = (hh - (a + b) / 2) / (b - a + 1e-6) * prof_mm
    L = [c, n, hh, r, o, m]
    if tourne:
        L = [np.rot90(x, tourne) for x in L]
        for _ in range(tourne % 4):                                  # la direction des normales tourne avec l'image
            L[1] = np.stack([-L[1][..., 1], L[1][..., 0], L[1][..., 2]], -1)
    if miroir:
        L = [x[:, ::-1] for x in L]
        L[1] = L[1] * np.array([-1, 1, 1], F)
    h, w = L[0].shape[:2]
    iy = (np.arange(H) + int(dec[1] * px_m)) % h
    ix = (np.arange(W) + int(dec[0] * px_m)) % w
    L = [x[iy][:, ix].astype(F) for x in L]
    return Couche(*L)


def normale_de(h, px_m, force=1.0):
    """Normale OpenGL calculée depuis une hauteur en mm."""
    mm = 1000.0 / px_m
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / (2 * mm) * force
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / (2 * mm) * force
    n = np.stack([-dx, dy, np.ones_like(h)], -1)
    return (n / np.linalg.norm(n, axis=-1, keepdims=True)).astype(F)


def joindre(n1, n2):
    """Vrai mélange de deux normales (« whiteout ») : aucun relief n'est aplati."""
    n = np.stack([n1[..., 0] + n2[..., 0], n1[..., 1] + n2[..., 1], n1[..., 2] * n2[..., 2]], -1)
    return (n / (np.linalg.norm(n, axis=-1, keepdims=True) + 1e-9)).astype(F)


def melanger(bas, haut, masque, epaisseur, px_m, nettete=0.6, ombre=0.45):
    """Pose `haut` (épaisseur en mm) sur `bas`. masque : 1 = la couche du haut est partie. Le bord suit les deux reliefs."""
    d = (haut.h - haut.h.mean()) * 0.6 - (bas.h - bas.h.mean()) * 0.6 + (0.5 - masque) * max(epaisseur, 1.0) * 3
    t = pas(-nettete, nettete, d)                                    # 1 = couche du haut
    T = t[..., None]
    marche = t * epaisseur
    h = bas.h * (1 - t) + (haut.h + marche) * t
    pli = normale_de(lisser(marche, 0.8), px_m, 0.8)
    n = joindre(bas.n * (1 - T) + haut.n * T, pli)
    creux = np.clip(lisser(t, 0.0025 * px_m + 0.4 * epaisseur * px_m / 1000) - t, 0, 1) * (1 - t)     # ombre fine au pied du bord
    s = (1 - ombre * 1.6 * creux)
    return Couche((bas.c * (1 - T) + haut.c * T) * s[..., None], n, h, bas.r * (1 - t) + haut.r * t, (bas.o * (1 - t) + haut.o * t) * (1 - 0.8 * creux), bas.m * (1 - t) + haut.m * t, bas.p * (1 - t) + haut.p * t), t


def occlusion(h, px_m, force=1.0):
    """Creux que la lumière atteint mal, calculés depuis la hauteur (mm) à trois échelles."""
    o = np.ones_like(h)
    for mm in (3, 9, 27):
        r = mm / 1000 * px_m
        o *= 1 - np.clip((lisser(h, r) - h) / (mm * 1.1), 0, 1) * 0.55 * force
    return o


def _ecrire(p, a, bits=8, q=95):
    a = np.clip(a, 0, 1)
    if a.ndim == 2:
        a = a[..., None]
    t = np.uint16 if bits == 16 else np.uint8
    x = np.ascontiguousarray((a * (65535 if bits == 16 else 255) + 0.5).astype(t))
    s = oiio.ImageSpec(x.shape[1], x.shape[0], x.shape[2], oiio.UINT16 if bits == 16 else oiio.UINT8)
    s.attribute("Compression", f"jpeg:{q}" if p.endswith(".jpg") else "zip:4")
    o = oiio.ImageOutput.create(p)
    if not o or not o.open(p, s) or not o.write_image(x):
        raise IOError(p)
    o.close()


def reduire(a, n=2):
    h, w = a.shape[:2]
    return a.reshape(h // n, n, w // n, n, *a.shape[2:]).mean((1, 3), dtype=F)


def tout_ecrire(d, nom, cartes):
    """Cartes 4K et 2K, écrites en parallèle (quatre à la fois, pour la mémoire)."""
    from concurrent.futures import ThreadPoolExecutor

    def une(q):
        c, (x, ext, bits) = q
        _ecrire(os.path.join(d, f"{nom}_{c}.{ext}"), x, bits)
        y = reduire(x)
        if c == "Normal":
            y = y * 2 - 1
            y = y / np.maximum(np.linalg.norm(y, axis=-1, keepdims=True), 1e-6) * 0.5 + 0.5
        _ecrire(os.path.join(d, "2K", f"{nom}_{c}.{ext}"), y, bits, 92)
    with ThreadPoolExecutor(4) as e:
        list(e.map(une, cartes.items()))


def enregistrer(racine, nom, k, px_m, sources, note="", dossier="Matieres", prof_max=30.0, metal=None, extra=None):
    """Écrit les cartes 4K et 2K et la fiche. La hauteur remplit toute l'échelle ; sa profondeur réelle est notée en mm."""
    d = os.path.join(racine, dossier, nom)
    os.makedirs(os.path.join(d, "2K"), exist_ok=True)
    a, b = np.percentile(k.h[::4, ::4], [0.2, 99.8])
    prof = float(min(b - a, prof_max))
    h01 = np.clip((k.h - a) / (b - a + 1e-6), 0, 1)
    mets = metal if metal is not None else bool(k.m.max() > 0.05)
    cartes = {"Couleur": (srgb(np.clip(k.c, 0.002, 0.93)), "jpg", 8), "Normal": (k.n * 0.5 + 0.5, "png", 8), "Rugosite": (np.clip(k.r, 0.03, 0.98), "jpg", 8), "Occlusion": (np.clip(k.o, 0, 1), "jpg", 8), "Hauteur": (h01, "png", 16)}
    if mets:
        cartes["Metal"] = (k.m, "jpg", 8)
    if k.p.max() > 0.05:
        cartes["Teinte"] = (k.p, "jpg", 8)
    tout_ecrire(d, nom, cartes)
    H, W = k.h.shape
    lum = srgb(k.c[::8, ::8] @ np.array([0.2126, 0.7152, 0.0722], F)) * 255
    f = dict(nom=nom, taille_m=[round(W / px_m, 3), round(H / px_m, 3)], pixels=[W, H], pixels_par_m=px_m, pixels_par_m_2k=px_m / 2, profondeur_mm=round(prof, 1),
             clarte=dict(moyenne=round(float(lum.mean())), p5=round(float(np.percentile(lum, 5))), p95=round(float(np.percentile(lum, 95)))),
             rugosite=dict(moyenne=round(float(k.r.mean()), 2), p5=round(float(np.percentile(k.r[::8, ::8], 5)), 2), p95=round(float(np.percentile(k.r[::8, ::8], 95)), 2)),
             cartes=sorted(cartes), sources=sources, note=note, **(extra or {}))
    json.dump(f, open(os.path.join(d, "fiche.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("MATIERE", nom, "clarté", f["clarte"], "rugosité", f["rugosite"], "profondeur", f["profondeur_mm"], "mm", flush=True)
    return f


def importer(chemin):
    """Charge ce module même sous python -I."""
    return None
