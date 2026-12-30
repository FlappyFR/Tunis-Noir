"""Enregistrement court des nouvelles pièces de La Goulette + formes d'arcs."""
import math

from .core import MB, OPENINGS

PI = math.pi

# Fiche commune (BATIMENTS.md) : valeurs par défaut, complétées pièce par pièce
FICHE = dict(style="goulette", standing="moyen", etages="tous", poids=1.0)


class Atelier:
    """a = Atelier(kit, "Terrace"); a("Chair_X", fonction, ["chair"], poids=2)

    fonction(mb) dessine la pièce et peut renvoyer une liste d'ancres. Fiche : style, standing, etages,
    poids (fréquence), collision ("none" / "boxes" / boîte englobante par défaut) ou boites=[(a, b)]."""

    def __init__(self, kit, famille, **fiche):
        self.kit, self.famille, self.fiche = kit, famille, {**FICHE, **fiche}

    def __call__(self, nom, fn, tags=(), subdir=None, boites=None, **meta):
        mb = MB()
        anc = fn(mb)
        m = {**self.fiche, **meta}
        if boites is not None:
            m["collision_boxes"] = boites
        self.kit.add(self.famille, nom, mb, tags=list(tags), meta=m, anchors=anc or (), subdir=subdir)


def teintes(base, *autres):
    """Autres couleurs possibles d'un même modèle : le moteur change la matière, on ne copie pas la pièce."""
    return [{base: a} for a in autres]


def ouv(oid):
    o = OPENINGS[oid]
    return o["w"], o["h"]


def ancre(nom, typ, pos, rot_z=0.0, **props):
    return dict(name=nom, type=typ, pos=pos, rot_z=rot_z, props=props)


# --------------------------------------------------------------------------- #
# Arcs : points (x, z) de gauche à droite, naissances à z = zi, ouverture centrée sur cx, largeur w
# --------------------------------------------------------------------------- #
def arc(kind, cx, zi, w, n=16):
    from . import reglages
    n = reglages.pas_arc(n)
    r = w / 2
    if kind.startswith("Anse"):                           # anse de panier : largeur w, flèche donnée (Anse0.38)
        f = float(kind[4:])
        return [(cx - r * math.cos(PI * i / n), zi + f * math.sin(PI * i / n)) for i in range(n + 1)]
    if kind == "Plein":                                   # plein cintre
        return [(cx - r * math.cos(PI * i / n), zi + r * math.sin(PI * i / n)) for i in range(n + 1)]
    if kind == "Segment":                                 # arc surbaissé
        f = w * 0.18
        R = (r * r + f * f) / (2 * f)
        a = math.asin(r / R)
        return [(cx + R * math.sin(-a + 2 * a * i / n), zi - (R - f) + R * math.cos(-a + 2 * a * i / n)) for i in range(n + 1)]
    if kind == "Outrepasse":                              # fer à cheval tunisien
        R = r * 1.12
        a0 = math.acos(r / R)
        zc = zi + R * math.sin(a0)
        T = PI + 2 * a0
        return [(cx - R * math.cos(-a0 + T * i / n), zc + R * math.sin(-a0 + T * i / n)) for i in range(n + 1)]
    if kind == "Brise":                                   # arc brisé
        R = w * 0.72
        m = n // 2
        a1 = math.acos((R - r) / R)
        g = [(cx - r + R - R * math.cos(a1 * i / m), zi + R * math.sin(a1 * i / m)) for i in range(m + 1)]
        return g + [(2 * cx - x, z) for x, z in reversed(g[:-1])]
    if kind == "Oignon":                                  # accolade / bulbe (portes et baies néo-mauresques)
        m = n // 2
        g = []
        A = ((1.0, 0.0), (1.13, 0.16), (1.0, 0.42), (0.5, 0.585)), ((0.5, 0.585), (0.25, 0.6675), (0.07, 0.70), (0.0, 0.79))      # deux courbes qui se suivent sans coude : le ventre, puis la pointe
        for i in range(m + 1):
            t = 2 * i / m
            c, t = (A[0], t) if t < 1 else (A[1], t - 1)
            b = ((1 - t) ** 3, 3 * t * (1 - t) ** 2, 3 * t * t * (1 - t), t ** 3)
            g.append((cx - r * sum(k * p[0] for k, p in zip(b, c)), zi + w * sum(k * p[1] for k, p in zip(b, c))))
        return g + [(2 * cx - x, z) for x, z in reversed(g[:-1])]
    raise KeyError(kind)


def haut_arc(kind, w):
    return max(z for _, z in arc(kind, 0, 0, w))


def mur_arc(mb, x0, x1, z0, z1, y0, y1, w, zi, kind, mat, n=16, cx=None):
    """Pan de mur (plan XZ, épaisseur y0..y1) ouvert jusqu'en bas par un arc de largeur w, naissance zi."""
    cx = (x0 + x1) / 2 if cx is None else cx
    pts = [(x0, z0), (cx - w / 2, z0)] + arc(kind, cx, zi, w, n) + [(cx + w / 2, z0), (x1, z0), (x1, z1), (x0, z1)]
    net = [p for i, p in enumerate(pts) if math.dist(p, pts[i - 1]) > 1e-4]          # points en double : triangulation fausse
    mb.slab(net, y0, y1, mat)
    return [((x0, y0, z0), (cx - w / 2, y1, z1)), ((cx + w / 2, y0, z0), (x1, y1, z1)),
            ((cx - w / 2, y0, zi + haut_arc(kind, w) * 0.9), (cx + w / 2, y1, z1))]


def bandeau_arc(mb, cx, zi, w, kind, e, y0, y1, mat, z0=None, n=16):
    """Moulure qui suit l'arc (et les piédroits jusqu'à z0), largeur e vers l'extérieur."""
    a = arc(kind, cx, zi, w, n)
    dedans = ([(cx - w / 2, z0)] if z0 is not None else []) + a + ([(cx + w / 2, z0)] if z0 is not None else [])
    k = (w + 2 * e) / w
    kz = 1 + e / float(kind[4:]) if kind.startswith("Anse") else k
    dehors = ([(cx - w / 2 - e, z0)] if z0 is not None else []) + [(cx + (x - cx) * k, zi + (z - zi) * kz) for x, z in a] + (
        [(cx + w / 2 + e, z0)] if z0 is not None else [])
    m = len(dedans)
    v, f = [], []
    for p, q in zip(dedans, dehors):
        v += [(p[0], y0, p[1]), (q[0], y0, q[1]), (q[0], y1, q[1]), (p[0], y1, p[1])]
    for i in range(m - 1):
        a_, b = 4 * i, 4 * (i + 1)
        for j in range(4):
            f.append((a_ + j, b + j, b + (j + 1) % 4, a_ + (j + 1) % 4))
    f += [(0, 1, 2, 3), (4 * m - 1, 4 * m - 2, 4 * m - 3, 4 * m - 4)]
    from .aides import brut
    brut(mb, v, f, mat)


def moulure_main(mb, x0, x1, pts, mat, fixe=()):
    """Moulure tirée au gabarit par un maçon : elle flotte de deux millimètres sur sa longueur. Les bouts restent exacts, pour que deux pièces se suivent.
    pts = [(y, z)] ; fixe : numéros des points qui touchent le mur et ne bougent pas."""
    from .aides import brut
    n, L = len(pts), x1 - x0
    m = max(1, round(L / 0.42)) if mb.lod == 0 and mb.mode != "collision" else 1
    v = []
    for i in range(m + 1):
        t = i / m
        e = min(1.0, 4 * t, 4 * (1 - t))
        dy = 0.0020 * e * (math.sin(7.3 * t * L + 0.6) + 0.6 * math.sin(3.1 * t * L + 2.0)) / 1.6
        dz = 0.0024 * e * (math.sin(5.1 * t * L + 1.9) + 0.7 * math.sin(2.3 * t * L)) / 1.7
        v += [(x0 + L * t, y + (0.0 if k in fixe else dy), z + (0.0 if k in fixe else dz)) for k, (y, z) in enumerate(pts)]
    f = [(g * n + i, g * n + (i + 1) % n, (g + 1) * n + (i + 1) % n, (g + 1) * n + i) for g in range(m) for i in range(n)]
    brut(mb, v, f + [tuple(range(n)), tuple(range((m + 1) * n - 1, m * n - 1, -1))], mat)


def corniche(mb, x0, x1, prof, mat, retours=False):
    """Moulure droite : profil [(saillie, z), ...] du bas vers le haut, le long de X, contre le mur."""
    pts = [(0.0, prof[0][1])] + [(-s, z) for s, z in prof] + [(0.0, prof[-1][1])]
    moulure_main(mb, x0, x1, pts, mat, fixe=(0, len(pts) - 1))
