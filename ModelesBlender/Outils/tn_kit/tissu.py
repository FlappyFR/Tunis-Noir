"""Tissus : linge, rideaux, bâches, auvents, parasols. Chaque nappe est simulée une fois (tissu pendu à ses accroches), figée, puis relue.
nappe(...) -> forme figée (cache Matieres/_Tissus/*.npz), sa place dans la carte d'épaisseur commune, sa liberté au vent.
composer() -> Matieres/_Tissus/Tissus_Epaisseur.png : claire où la lumière passe, sombre sur les ourlets, les coutures et les plis."""
import hashlib
import json
import math
import os
import time
import numpy as np

RACINE = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
DOSSIER = os.path.join(RACINE, "Matieres", "_Tissus")
COTE, PXM = 4096, 160                                                     # atlas de 4096 points, 6 mm par point
VERSION = 1
OUVERTES = {}


def _hasard(cle):
    return np.random.default_rng(int(hashlib.md5(cle.encode()).hexdigest()[:8], 16))


# --------------------------------------------------------------------------- #
# Simulation : grille de points, longueurs tenues, poids, un souffle qui tombe
# --------------------------------------------------------------------------- #
def _liens(ny, nx):
    """Paires de points par groupes sans point commun : (i0, i1, sorte)."""
    I = np.arange(ny * nx).reshape(ny, nx)
    out = []
    def pose(a, b, axe, pas, sorte):
        g = np.indices(a.shape)[axe] // pas % 2
        for k in (0, 1):
            if (g == k).any():
                out.append((a[g == k], b[g == k], sorte))
    pose(I[:, :-1], I[:, 1:], 1, 1, "fil")
    pose(I[:-1], I[1:], 0, 1, "fil")
    pose(I[:-1, :-1], I[1:, 1:], 0, 1, "biais")
    pose(I[:-1, 1:], I[1:, :-1], 0, 1, "biais")
    if nx > 2:
        pose(I[:, :-2], I[:, 2:], 1, 2, "pli")
    if ny > 2:
        pose(I[:-2], I[2:], 0, 2, "pli")
    return out


def _simuler(P, Q, fixe, borne, raideur, cle, duree=3.0, gravite=9.81):
    ny, nx = P.shape[:2]
    r = _hasard(cle)
    x = P.reshape(-1, 3).astype(np.float64).copy()
    q = Q.reshape(-1, 2)
    w = np.where(fixe.ravel(), 0.0, 1.0)
    L = [(a, b, np.linalg.norm(q[a] - q[b], axis=1), s) for a, b, s in _liens(ny, nx)]
    pas = float(np.median(L[0][2]))
    # souplesse (XPBD) : le fil ne s'étire pas, le biais cède un peu, le pli résiste à peine
    alpha = {"fil": 0.0, "biais": 6e-7, "pli": 4e-6 / raideur * (0.05 / pas)}
    h = 1.0 / 540
    n = int(duree / h)
    v = np.zeros_like(x)
    ph = r.uniform(0, 6.28, (4, 3))
    fr = r.uniform(3.0, 9.0, (4, 3))
    e = float(np.ptp(q, axis=0).max())
    x[w > 0] += r.normal(0, 0.0015, (int((w > 0).sum()), 3))
    g = np.array([0.0, 0.0, -gravite])
    for k in range(n):
        t = k * h
        a = np.repeat(g[None], len(x), 0)
        fort = max(0.0, 1.0 - t / (0.45 * duree))
        if fort > 0:                                                     # souffle irrégulier au début, coupé bien avant la fin
            for m in range(4):
                a[:, 1] += 2.2 * fort * np.sin(x @ (fr[m] / max(0.6, e * 0.6)) + ph[m, 0] + 5.0 * t * (1 + m * 0.4))
        v += h * a
        v *= math.exp(-h * (1.2 if t < 0.55 * duree else 5.0))
        x0 = x.copy()
        x += h * v * w[:, None]
        for i, j, l, s in L:
            d = x[i] - x[j]
            m = np.sqrt((d * d).sum(1)) + 1e-12
            W = w[i] + w[j]
            c = m - l
            if s == "pli":
                c = np.minimum(c, 0.0)                                   # un pli ne résiste qu'à la fermeture
            z = (c / (W + alpha[s] / (h * h) + 1e-12) / m)[:, None] * d
            x[i] -= z * w[i][:, None]
            x[j] += z * w[j][:, None]
        if borne is not None:
            libre = w > 0
            x[libre] = borne(x[libre])
        v = (x - x0) / h
    return x.reshape(ny, nx, 3)


# --------------------------------------------------------------------------- #
class Nappe:
    """P : points figés (rangs du haut vers le bas), Q : mètres de tissu, R : liberté au vent, N : normales, T : place dans l'atlas."""


def _verrou(f):
    def g(*a, **k):
        p = os.path.join(DOSSIER, "verrou")
        os.makedirs(DOSSIER, exist_ok=True)
        t0 = time.time()
        while True:
            try:
                os.close(os.open(p, os.O_CREAT | os.O_EXCL))
                break
            except (FileExistsError, PermissionError):
                if time.time() - t0 > 30:                                # laissé par un lancement coupé
                    try:
                        os.remove(p)
                    except OSError:
                        pass
                time.sleep(0.05)
        try:
            return f(*a, **k)
        finally:
            try:
                os.remove(p)
            except OSError:
                pass
    return g


@_verrou
def _place(cle, lm, hm):
    """Rectangle réservé dans l'atlas (points) : étagères par hauteur, jamais déplacées."""
    f = os.path.join(DOSSIER, "atlas.json")
    A = json.load(open(f, encoding="utf-8")) if os.path.exists(f) else dict(places={}, etageres=[], bas=8)
    if cle in A["places"]:
        return A["places"][cle]
    w, h = int(math.ceil(lm * PXM)) + 6, int(math.ceil(hm * PXM)) + 6
    hc = int(math.ceil(h / 32.0) * 32)
    e = next((e for e in A["etageres"] if hc <= e[1] <= hc * 1.8 and e[2] + w <= COTE), None)
    if e is None:
        if A["bas"] + hc > COTE - 16 or w > COTE:
            raise RuntimeError("atlas des tissus plein")
        e = [A["bas"], hc, 0]
        A["etageres"].append(e)
        A["bas"] += hc
    A["places"][cle] = [e[2], e[0], w, h]
    e[2] += w
    tmp = f + ".tmp"
    json.dump(A, open(tmp, "w", encoding="utf-8"))
    os.replace(tmp, f)
    return A["places"][cle]


def _flou(a, r):
    if r < 0.3:
        return a
    n = max(1, int(3 * r))
    k = np.exp(-0.5 * (np.arange(-n, n + 1) / r) ** 2)
    k /= k.sum()
    for axe in (0, 1):
        p = [(0, 0)] * a.ndim
        p[axe] = (n, n)
        # bord prolongé par symétrie centrale : l'ourlet ne rentre pas vers l'intérieur
        if a.shape[axe] > n:
            b = np.pad(a, p, "reflect", reflect_type="odd")
        else:
            b = np.pad(a, p, "edge")
        a = np.apply_along_axis(lambda c: np.convolve(c, k, "valid"), axe, b)
    return a


def _normales(P):
    du, dv = np.gradient(P, axis=1), np.gradient(P, axis=0)
    n = np.cross(dv, du)
    return n / (np.linalg.norm(n, axis=-1, keepdims=True) + 1e-12)


def _colonne(x, n):
    return np.asarray([x(k / (n - 1)) for k in range(n)], float) if callable(x) else np.full(n, float(x))


def nappe(nom, depart, fixe, ampleur=(1.0, 1.0), borne=None, raideur=1.0, coutures=(), ourlets="hbgd", souple=1.0, serre=False, cassure=None, bas=None, duree=3.0, pas=None, gravite=9.81, fin=None):
    """depart(u, v) -> point 3D au départ (et des accroches) : ses longueurs sont celles du tissu, à l'ampleur près ((largeur, hauteur), nombres ou fonctions de v et de u).
    fixe(u, v) -> vrai si le point est accroché. u de gauche à droite, v du haut vers le bas, 0 à 1. coutures : positions u des lés.
    cassure : rang v gardé net à la découpe. bas : hauteur du point le plus bas, tenue exactement."""
    g = lambda n, m: np.array([[depart(u, v) for u in np.linspace(0, 1, m)] for v in np.linspace(0, 1, n)], float)
    lu = lambda A: np.linalg.norm(np.diff(A, axis=1), axis=-1)
    lv = lambda A: np.linalg.norm(np.diff(A, axis=0), axis=-1)
    A = g(25, 49)
    l, h = float(lu(A).sum(1).max()), float(lv(A).sum(0).max())
    fin = fin or (0.034 if max(l, h) < 2.5 else 0.066)                       # maille simulée ; plus serrée pour un petit linge chiffonné
    nx, ny = (int(min(64 if fin in (0.034, 0.066) else 160, max(8, round(d / fin)))) + 1 for d in (l, h))
    P = g(ny, nx)
    F = np.array([[bool(fixe(u, v)) for u in np.linspace(0, 1, nx)] for v in np.linspace(0, 1, ny)])
    au, av = _colonne(ampleur[0], ny), _colonne(ampleur[1], nx)
    x = np.concatenate([np.zeros((ny, 1)), np.cumsum(lu(P), 1)], 1) * au[:, None]
    y = np.concatenate([np.zeros((1, nx)), np.cumsum(lv(P), 0)], 0) * av[None]
    l, h = float(x[:, -1].max()), float(y[-1].max())
    Q = np.stack([x + (l - x[:, -1:]) / 2, y], -1)                          # le tissu à plat, en mètres
    if pas is None:
        pas = 0.10 if max(l, h) < 2.5 else 0.20
    m = hashlib.md5(np.round(P, 4).tobytes() + np.round(Q, 4).tobytes() + F.tobytes())
    m.update(repr((VERSION, raideur, tuple(coutures), ourlets, bas, duree, gravite, None if borne is None else [float(q) for q in borne(np.array([[0.3, -0.5, 0.2], [0.3, 0.5, 0.2]])).ravel()])).encode())
    cle = f"{nom}_{m.hexdigest()[:8]}"
    if cle in OUVERTES:
        return OUVERTES[cle]
    f = os.path.join(DOSSIER, cle + ".npz")
    os.makedirs(DOSSIER, exist_ok=True)
    if not os.path.exists(f):
        t0 = time.time()
        X = _simuler(P, Q, F, borne, raideur, cle, duree, gravite)
        tmp = f[:-4] + f".{os.getpid()}.tmp.npz"
        np.savez_compressed(tmp, P=X.astype(np.float32))
        os.replace(tmp, f)
        print(f"TISSU {cle} {nx}x{ny} {time.time() - t0:.1f} s", flush=True)
    a = Nappe()
    a.cle, a.l, a.h, a.serre, a.cassure, a.pas, a.P, a.Q, a.F = cle, l, h, serre, cassure, pas, np.load(f)["P"].astype(float), Q, F
    if F.any():
        K = Q[F]
        D = np.sqrt(((Q[:, :, None, :] - K[None, None]) ** 2).sum(-1)).min(-1)
    else:
        D = np.zeros((ny, nx))
    a.R = np.clip(D / max(1e-6, D.max()), 0, 1) ** 1.15
    if bas is not None:                                                    # la toile s'est un peu tassée ou creusée : son point bas revient à la hauteur voulue
        a.P[..., 2] += (bas - a.P[..., 2].min()) * a.R / max(1e-6, a.R[np.unravel_index(int(a.P[..., 2].argmin()), a.R.shape)])
    a.R = a.R * souple
    X, Y, w, hh = _place(cle, l, h)
    u, v = np.meshgrid(np.linspace(0, 1, nx), np.linspace(0, 1, ny))
    a.T = np.stack([(X + 3 + u * (w - 6)) / COTE, 1 - (Y + 3 + v * (hh - 6)) / COTE], -1)
    t = os.path.join(DOSSIER, cle + ".epaisseur.npy")
    if not os.path.exists(t):
        np.save(t, _epaisseur(a, w, hh, coutures, ourlets))
    OUVERTES[cle] = a
    return a


def froisse(nom, C, serre, rayon, raideur=8.0, n=14, haut=0.055, fond=0.122, duree=1.3):
    """Linge carré (C à plat) qui trempe dans une bassine (centre 0, 0) : tassé, il se plisse sur le linge du dessous (n bosses) ; ses bords plongent sous l'eau, seules les bosses dépassent."""
    r = _hasard(nom)
    B = []
    for _ in range(n):
        q, a = rayon * 0.80 * math.sqrt(r.uniform(0, 1)), r.uniform(0, 6.28)
        B.append((q * math.cos(a), q * math.sin(a), r.uniform(0.028, 0.055), r.uniform(0.5, 1)))
    O = [(r.uniform(0, 6.28), r.uniform(30, 85), r.uniform(0, 6.28)) for _ in range(9)]

    def depart(u, v):
        x, y, e = (u - 0.5) * C, (v - 0.5) * C, 2 * max(abs(u - 0.5), abs(v - 0.5))
        return x * serre, y * serre, fond + haut * 0.7 + 0.006 * sum(math.sin((x * math.cos(t) + y * math.sin(t)) * f + p) for t, f, p in O) - 0.05 * max(0, e - 0.7) / 0.3

    def borne(x):
        x = x.copy()
        d = np.hypot(x[:, 0], x[:, 1])
        x[:, :2] *= np.minimum(1, rayon / np.maximum(d, 1e-6))[:, None]
        plafond = 0.196 - 0.070 * np.clip((np.minimum(d, rayon) / rayon - 0.55) / 0.42, 0, 1)
        sol = fond + haut * np.max([h * np.exp(-((x[:, 0] - a) ** 2 + (x[:, 1] - b) ** 2) / s ** 2) for a, b, s, h in B], 0)
        x[:, 2] = np.clip(x[:, 2], np.minimum(sol, plafond - 0.006), plafond)
        return x
    return nappe(nom, depart, lambda u, v: False, ampleur=(1.12, 1.12), borne=borne, raideur=raideur, souple=0.0, duree=duree, gravite=9.81, fin=0.0115, pas=0.014)


def sur_bord(nom, angle, large, pend, rb=0.365, zb=0.1925, ep=0.0165):
    """Linge mouillé à cheval sur le bord roulé d'une bassine : froncé sur le bord, il pend en plis libres dehors."""
    r = _hasard(nom)
    p = r.uniform(0, 6.28, 4)
    C = [(0.285, 0.140), (0.318, 0.158), (0.340, 0.186), (0.349, 0.203), (0.360, 0.2095), (0.374, 0.2085), (0.385, 0.2010), (0.3895, 0.190)]      # le tour du bord, épousé
    l = [0.0]
    for a, b in zip(C, C[1:]):
        l.append(l[-1] + math.dist(a, b))
    tour = l[-1]
    T = tour + pend

    def depart(u, v):
        s, w = v * T, (u - 0.5) * large
        if s <= tour:
            k = max(i for i in range(len(l) - 1) if l[i] <= s + 1e-9)
            t = min(1.0, (s - l[k]) / (l[k + 1] - l[k]))
            q, z = C[k][0] + (C[k + 1][0] - C[k][0]) * t, C[k][1] + (C[k + 1][1] - C[k][1]) * t
        else:
            q, z = C[-1][0], C[-1][1] - (s - tour)
        pli = max(0.0, 0.55 * math.sin(w * 112 + p[0] + 1.3 * v) + 0.35 * math.sin(w * 187 + p[1] - 2 * v) + 0.25 * math.sin(w * 61 + p[2]))      # crêtes seulement : le creux touche le plastique
        n = 0.0290 * pli * (0.45 + 0.55 * min(1.0, s / tour))
        e = max(0.0, min(1.0, (s / tour - 0.35) / 0.5))                    # crête vers le haut sur le bord, vers l'extérieur ensuite
        a = angle + w / 0.385 + 0.05 * (v - 0.4) * math.sin(p[3])
        q, z = q + n * e, z + n * (1 - e)
        return q * math.cos(a), q * math.sin(a), z

    def borne(x):
        x = x.copy()
        d = np.hypot(x[:, 0], x[:, 1]) + 1e-9
        a, b = d - rb, x[:, 2] - zb
        m = np.hypot(a, b) + 1e-9
        k = np.maximum(1, (ep + 0.006) / m)
        q = np.maximum(rb + a * k, np.where(x[:, 2] < zb - 0.006, 0.352, 0))
        x[:, :2] *= (q / d)[:, None]
        x[:, 2] = np.maximum(zb + b * k, 0.012)
        return x
    return nappe(nom, depart, lambda u, v: v * T <= tour, ampleur=(1.0, 1.0), borne=borne, raideur=3, souple=0.35, duree=1.6, fin=0.0105, pas=0.013)


def bande(a, haut, ecart):
    """Ruban cousu au bas d'une nappe : même forme, même vent, un peu devant. haut(u) : où il commence."""
    b = Nappe()
    b.__dict__.update(a.__dict__)
    ny, nx = a.P.shape[:2]
    N = _normales(a.P)
    for c in ("P", "Q", "T", "R"):
        A = getattr(a, c)
        L = []
        for k in range(3):
            q = [np.clip((haut(j / (nx - 1)) * (1 - k / 2) + k / 2) * (ny - 1), 0, ny - 1) for j in range(nx)]
            i = [min(int(x), ny - 2) for x in q]
            L.append([(A[m, j] + (N[m, j] * ecart if c == "P" else 0)) * (1 - (x - m)) + (A[m + 1, j] + (N[m + 1, j] * ecart if c == "P" else 0)) * (x - m) for j, (x, m) in enumerate(zip(q, i))])
        setattr(b, c, np.array(L))
    b.F = np.zeros((3, nx), bool)
    b.cle, b.serre, b.cassure = a.cle + "_galon", False, None
    return b


def couture(a, u0, u1, ecart=0.0042):
    """Bande cousue de haut en bas d'une nappe (ourlet, recouvrement de deux lés) : même forme, même vent, un peu bombée."""
    b = Nappe()
    b.__dict__.update(a.__dict__)
    ny, nx = a.P.shape[:2]
    N = _normales(a.P)
    for c in ("P", "Q", "T", "R"):
        A = getattr(a, c)
        L = []
        for k, e in ((0, 0.0014), (1, ecart), (2, 0.0014)):
            x = (u0 + (u1 - u0) * k / 2) * (nx - 1)
            i = min(int(x), nx - 2)
            f = x - i
            L.append((A[:, i] + (N[:, i] * e if c == "P" else 0)) * (1 - f) + (A[:, i + 1] + (N[:, i + 1] * e if c == "P" else 0)) * f)
        setattr(b, c, np.stack(L, 1))
    b.F = np.zeros((ny, 3), bool)
    b.cle, b.serre, b.cassure = a.cle + "_couture", False, None
    return b


def _epaisseur(a, w, h, coutures, ourlets):
    """Part de lumière qui traverse : 1 clair, 0 bouché."""
    u, v = np.meshgrid(np.clip((np.arange(w) - 2.5) / (w - 6), 0, 1), np.clip((np.arange(h) - 2.5) / (h - 6), 0, 1))
    P, Q = a.P, a.Q
    ny, nx = P.shape[:2]
    fx, fy = u * (nx - 1), v * (ny - 1)
    i, j = np.clip(fy.astype(int), 0, ny - 2), np.clip(fx.astype(int), 0, nx - 2)
    s, t = fy - i, fx - j
    lire = lambda k: (k[i, j] * (1 - t) + k[i, j + 1] * t) * (1 - s) + (k[i + 1, j] * (1 - t) + k[i + 1, j + 1] * t) * s
    # plis : là où la toile simulée tourne serré, elle se double
    du = np.maximum(np.linalg.norm(np.diff(Q, axis=1), axis=-1).mean(), 1e-3)
    dv = np.maximum(np.linalg.norm(np.diff(Q, axis=0), axis=-1).mean(), 1e-3)
    k = np.zeros(P.shape[:2])
    k[:, 1:-1] = np.maximum(k[:, 1:-1], np.linalg.norm(P[:, 2:] - 2 * P[:, 1:-1] + P[:, :-2], axis=-1) / du ** 2)
    k[1:-1] = np.maximum(k[1:-1], np.linalg.norm(P[2:] - 2 * P[1:-1] + P[:-2], axis=-1) / dv ** 2)
    e = 0.86 - 0.42 * lire(_flou(np.clip(k / 14.0, 0, 1), 0.7))
    large = lire(np.repeat(np.linalg.norm(np.diff(Q, axis=1), axis=-1).sum(1)[:, None], nx, 1))
    haut = lire(np.repeat(Q[-1, :, 1][None], ny, 0))
    dist = {"h": v * haut, "b": (1 - v) * haut, "g": u * large, "d": (1 - u) * large}
    for c in ourlets:                                                      # ourlet : trois épaisseurs sur 22 mm, et sa piqûre
        z = dist[c]
        o = np.clip((0.024 - z) / 0.005, 0, 1)
        e = e * (1 - o) + e * 0.36 * o
        e *= 1 - 0.35 * np.exp(-((z - 0.021) / 0.0035) ** 2)
    for q in coutures:                                                     # lés cousus l'un sur l'autre
        o = np.clip((0.014 - np.abs(u - q) * large) / 0.005, 0, 1)
        e = e * (1 - o) + e * 0.42 * o
    return np.clip(e, 0.03, 1).astype(np.float32)


@_verrou
def composer():
    import sys
    sys.path.insert(0, os.path.join(RACINE, "Outils"))
    from compo import _ecrire
    f = os.path.join(DOSSIER, "atlas.json")
    A = json.load(open(f, encoding="utf-8")) if os.path.exists(f) else dict(places={}, bas=0)
    M = np.full((COTE, COTE), 0.80, np.float32)
    n = 0
    for c, (x, y, w, h) in A["places"].items():
        p = os.path.join(DOSSIER, c + ".epaisseur.npy")
        if os.path.exists(p):
            M[y:y + h, x:x + w] = np.load(p)
            n += 1
    M[-8:, :8] = 0.0                                                       # coin réservé : tout ce qui n'est pas une nappe (coussin, matelas) lit ici, et reste bouché
    _ecrire(os.path.join(DOSSIER, "Tissus_Epaisseur.png"), M, 8)
    json.dump(dict(nom="_Tissus", taille_m=[COTE / PXM, COTE / PXM], pieces=n, sources=["simulation de tissu du projet (tn_kit/tissu.py)"], note="clair : la lumière passe ; sombre : ourlets, coutures, plis"),
              open(os.path.join(DOSSIER, "fiche.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("EPAISSEUR", n, "nappes, atlas rempli à", f"{A['bas'] / COTE:.0%}")


# --------------------------------------------------------------------------- #
# Découpe : nombre de points par niveau
# --------------------------------------------------------------------------- #
CAP = (600, 150, 10)


def decoupe(a, lod, part):
    """Un point tous les 10 cm (20 cm au-delà de 2,5 m), dans la part de triangles que la pièce a pour ce morceau."""
    pas = a.pas
    x, y = max(1.0, a.l / pas), max(1.0, a.h / pas)
    if a.serre and pas > 0.1:
        y *= 1.25
    cap = max(2.0, CAP[lod] * part)
    k = min(1.0, math.sqrt(cap / (2.0 * math.ceil(x) * math.ceil(y))))
    nx, ny = max(1, round(x * k)), max(1, round(y * k))
    while 2 * nx * ny > cap and nx * ny > 1:
        if nx / x >= ny / y and nx > 1 or ny == 1:
            nx -= 1
        else:
            ny -= 1
    return nx, ny


def relever(a, nx, ny):
    """Points, normales, uv en mètres, place dans l'atlas et liberté, sur une grille (ny + 1) x (nx + 1)."""
    my, mx = a.P.shape[:2]
    P = _flou(a.P, 0.28 * min((mx - 1) / nx, (my - 1) / ny))
    P[a.F] = a.P[a.F]                                                     # les accroches ne bougent pas
    N = _normales(P)
    u = np.linspace(0, 1, nx + 1)
    v = np.linspace(0, 1, ny + 1)
    if a.serre and ny > 3:
        v = 1 - (1 - v) ** 1.35                                           # plus serré vers le bord libre
    if a.cassure is not None and ny > 1:
        v[1 + int(np.argmin(np.abs(v[1:-1] - a.cassure)))] = a.cassure
    fy, fx = v * (my - 1), u * (mx - 1)
    i, j = np.clip(fy.astype(int), 0, my - 2), np.clip(fx.astype(int), 0, mx - 2)
    s, t = (fy - i)[:, None], (fx - j)[None]
    def lire(A):
        s_, t_ = (s[..., None], t[..., None]) if A.ndim == 3 else (s, t)
        g = lambda di, dj: A[np.ix_(i + di, j + dj)]
        return (g(0, 0) * (1 - t_) + g(0, 1) * t_) * (1 - s_) + (g(1, 0) * (1 - t_) + g(1, 1) * t_) * s_
    n = lire(N)
    n /= np.linalg.norm(n, axis=-1, keepdims=True) + 1e-12
    R = lire(a.R)
    for y, x in np.argwhere(a.F):                                         # le point le plus proche d'une pince ne bouge pas du tout
        y, x = int(np.argmin(np.abs(fy - y))), int(np.argmin(np.abs(fx - x)))
        R[y, x] = 0.0
    return lire(P), n, lire(a.Q), lire(a.T), R
