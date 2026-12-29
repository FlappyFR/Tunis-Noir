"""Vitres : objet indépendant, verre float de 4 mm, toujours INTACT une fois posé.

Repère d'une vitre : pivot au coin bas-gauche, au milieu de l'épaisseur ; la vitre s'étend
vers +X (largeur) et +Z (hauteur) ; épaisseur GLASS_T centrée sur y = 0.
La vitre entre de BITE (1 cm) dans la feuillure de chaque côté : ses bords restent cachés.

Les fenêtres, portes et vitrines ne contiennent QUE des vitres intactes, chacune objet séparé
(y compris dans les versions _Static) : le moteur peut casser exactement la vitre touchée.

Pièces de rechange pour la casse (jamais posées dans les fenêtres) :
  WIN_Glass_<L>x<H>_Cracked_<Impact>    impact de balle : petit trou, toile d'araignée, tout tient
  WIN_Glass_<L>x<H>_Shattered_<Impact>  vitre éclatée : centre tombé, éclats restés dans le cadre
  Impact : C (centre), UL, UR, LL, LR (quarts haut-gauche, haut-droit, bas-gauche, bas-droit).
  Même pivot et même emprise que la vitre intacte : on remplace l'une par l'autre, en choisissant
  l'impact le plus proche du point touché (coordonnées dans meta.impact, en mètres, repère vitre).

Motif de casse du verre recuit (float) : zone broyée au point d'impact, 9 à 15 fissures RADIALES
légèrement sinueuses jusqu'aux bords, fissures CONCENTRIQUES irrégulières et parfois interrompues,
de plus en plus espacées en s'éloignant de l'impact. Le motif Shattered prolonge exactement le
motif Cracked du même impact.

Le TYPE de verre (clair, dépoli, teinté, armé...) ne change pas la géométrie : il dépend du
matériau du slot M_Glass, dans le moteur.
"""
import math
import random

from mathutils import Matrix, Vector

GLASS_T = 0.004
BITE = 0.01
CRACK = 0.0004                     # demi-largeur d'une fissure (fissure visible de 0.8 mm)
STATES = ("Intact",)               # état des vitres posées dans les fenêtres / portes / vitrines
FRACTURES = ("Cracked", "Shattered")
IMPACTS = {"C": (0.5, 0.5), "UL": (0.27, 0.73), "UR": (0.73, 0.73), "LL": (0.27, 0.27), "LR": (0.73, 0.27)}


def glass_name(w, h, state, impact=None):
    return f"Glass_{round(w * 100)}x{round(h * 100)}_{state}" + (f"_{impact}" if impact else "")


# --------------------------------------------------------------------------- #
# Géométrie 2D (plan X-Z de la vitre)
# --------------------------------------------------------------------------- #
def _clip(poly, w, h):
    """Sutherland-Hodgman : polygone découpé par le rectangle [0, w] x [0, h]."""
    def cut(pts, inside, inter):
        out = []
        for i, p in enumerate(pts):
            q = pts[i - 1]
            if inside(p):
                if not inside(q):
                    out.append(inter(q, p))
                out.append(p)
            elif inside(q):
                out.append(inter(q, p))
        return out

    def ix(c):
        return lambda a, b: (c, a[1] + (b[1] - a[1]) * (c - a[0]) / (b[0] - a[0]))

    def iz(c):
        return lambda a, b: (a[0] + (b[0] - a[0]) * (c - a[1]) / (b[1] - a[1]), c)
    for inside, inter in ((lambda p: p[0] >= 0, ix(0.0)), (lambda p: p[0] <= w, ix(w)),
                          (lambda p: p[1] >= 0, iz(0.0)), (lambda p: p[1] <= h, iz(h))):
        if not poly:
            return []
        poly = cut(poly, inside, inter)
    return poly


def _area(poly):
    return 0.5 * sum(poly[i - 1][0] * p[1] - p[0] * poly[i - 1][1] for i, p in enumerate(poly))


def _convex(poly):
    sgn = 0
    n = len(poly)
    for i in range(n):
        a, b, c = poly[i - 1], poly[i], poly[(i + 1) % n]
        cr = (b[0] - a[0]) * (c[1] - b[1]) - (b[1] - a[1]) * (c[0] - b[0])
        if abs(cr) < 1e-12:
            continue
        s = 1 if cr > 0 else -1
        if sgn and s != sgn:
            return False
        sgn = s
    return True


def _inset(poly, d):
    """Rapproche chaque sommet du centre de d (crée la fissure entre éclats voisins)."""
    cx = sum(p[0] for p in poly) / len(poly)
    cz = sum(p[1] for p in poly) / len(poly)
    out = []
    for x, z in poly:
        L = math.hypot(x - cx, z - cz)
        k = max(0.0, (L - d) / L) if L > 1e-9 else 0.0
        out.append((cx + (x - cx) * k, cz + (z - cz) * k))
    return out


def _dedupe(poly, eps=1e-6):
    out = []
    for p in poly:
        if not out or math.hypot(p[0] - out[-1][0], p[1] - out[-1][1]) > eps:
            out.append(p)
    if len(out) > 1 and math.hypot(out[0][0] - out[-1][0], out[0][1] - out[-1][1]) <= eps:
        out.pop()
    return out


def _simplify(poly, n):
    """n sommets répartis le long d'un polygone convexe (sous-ensemble de ses sommets : reste convexe)."""
    k = len(poly)
    return [poly[round(i * k / n) % k] for i in range(n)]




def fracture_cells(w, h, ix, iz, seed):
    """Éclats d'un impact en (ix, iz). Renvoie [(polygone, anneau, touche_le_bord)] ;
    anneau -1 = zone broyée autour de l'impact."""
    rnd = random.Random(seed)
    far = max(math.hypot(x - ix, z - iz) for x in (0, w) for z in (0, h)) * 1.08
    n_rad = max(9, min(15, round(9 + 4 * math.sqrt(w * h))))
    a0 = rnd.uniform(0, 2 * math.pi)
    step = 2 * math.pi / n_rad
    base = sorted(a0 + step * (i + rnd.uniform(-0.2, 0.2)) for i in range(n_rad))
    lim = 0.13 * step                                        # sinuosité bornée : deux radiales ne se croisent jamais
    radii = [0.03 * rnd.uniform(0.8, 1.2)]
    while radii[-1] < far:
        radii.append(radii[-1] * rnd.uniform(1.5, 1.9))
    radii[-1] = far * 1.25                                   # dernier anneau hors de la vitre
    K = len(radii)
    P = []                                                   # P[i][k] : point de la radiale i sur l'anneau k
    for a in base:
        drift, pts = 0.0, []
        for k, r in enumerate(radii):
            rr = r if k == K - 1 else r * (1 + rnd.uniform(-0.08, 0.08))
            pts.append((ix + rr * math.cos(a + drift), iz + rr * math.sin(a + drift)))
            drift = max(-lim, min(lim, drift + rnd.uniform(-0.05, 0.05)))   # fissure radiale sinueuse
        P.append(pts)
    Mid = []                                                 # point intermédiaire de chaque arc
    present = []
    for i in range(n_rad):
        j = (i + 1) % n_rad
        a1 = base[i]
        a2 = base[j] + (2 * math.pi if j == 0 else 0.0)
        am = (a1 + a2) / 2
        row, pres = [], []
        for k, r in enumerate(radii):
            rr = r if k == K - 1 else r * (1 + rnd.uniform(-0.1, 0.1))
            row.append((ix + rr * math.cos(am), iz + rr * math.sin(am)))
            p = 0.92 if k <= 2 else (0.65 if k <= 4 else 0.4)
            pres.append(k == 0 or k == K - 1 or rnd.random() < p)
        Mid.append(row)
        present.append(pres)
    raw = []
    for i in range(n_rad):
        j = (i + 1) % n_rad
        raw.append(([(ix, iz), P[i][0], Mid[i][0]], -1))                     # zone broyée
        raw.append(([(ix, iz), Mid[i][0], P[j][0]], -1))
        levels = [k for k in range(K) if present[i][k]]
        for ka, kb in zip(levels, levels[1:]):
            poly = [P[i][k] for k in range(ka, kb + 1)] + [Mid[i][kb]] + \
                   [P[j][k] for k in range(kb, ka - 1, -1)] + [Mid[i][ka]]
            raw.append((poly, ka))
    cells = []
    for poly, ring in raw:
        if _area(poly) < 0:
            poly = list(reversed(poly))
        c = _dedupe(_clip(poly, w, h))
        if len(c) < 3 or abs(_area(c)) < 1.5e-5:
            continue
        edge = any(min(x, w - x, z, h - z) < 1e-6 for x, z in c)
        cells.append((c, ring, edge))
    return cells


EDGE = "TN_Glass_Edge"      # tranches des éclats : slot à part (fissures claires qui accrochent la lumière)


def _shard(mb, poly, y0, y1, mat, tilt=None):
    """Éclat : détaillé au LOD0, réduit à 4 sommets au-delà (les petits disparaissent seuls au LOD2)."""
    def put(p):
        if len(p) > 4:
            mb.slab(p, y0, y1, mat, edge=EDGE, lod_max=0)
            q = _simplify(p, 4)
            if abs(_area(q)) > 1e-5:
                mb.slab(q, y0, y1, mat, edge=EDGE, lod_min=1)
        else:
            mb.slab(p, y0, y1, mat, edge=EDGE)
    if tilt is None:
        put(poly)
        return
    with mb.xf(tilt):
        put(poly)


def pane(mb, w, h, state="Intact", mat="TN_Glass", impact=None):
    """Vitre dans le repère courant de mb (pivot bas-gauche, milieu de l'épaisseur).
    state : Intact (vitre posée) ou Cracked / Shattered (pièces de rechange, impact = clé de IMPACTS)."""
    y0, y1 = -GLASS_T / 2, GLASS_T / 2
    if state == "Intact":
        mb.raw([(0, y0, 0), (w, y0, 0), (w, y0, h), (0, y0, h), (0, y1, 0), (w, y1, 0), (w, y1, h), (0, y1, h)], [(0, 1, 2, 3), (5, 4, 7, 6)], [mat] * 2)      # les chants sont dans la feuillure
        return
    fx, fz = IMPACTS[impact or "C"]
    ix, iz = w * fx, h * fz
    seed = f"{round(w * 1000)}x{round(h * 1000)}{impact}"
    cells = fracture_cells(w, h, ix, iz, seed)
    rnd = random.Random(seed + state)
    if state == "Cracked":
        for poly, ring, edge in cells:
            if ring == -1 and rnd.random() < 0.55:
                continue                                   # trou de la balle
            p = _inset(poly, CRACK)
            if abs(_area(p)) < 1e-6:
                continue
            dy = rnd.uniform(-0.00025, 0.00025)            # éclats pas tout à fait coplanaires : reflets cassés
            _shard(mb, p, y0 + dy, y1 + dy, mat)
        mb.box((0, y0, 0), (w, y1, h), mat, lod_min=2)    # de loin : la fissure ne se voit plus
        return
    # Shattered : le centre tombe, les éclats tenus par le cadre restent, parfois basculés vers l'intérieur
    for poly, ring, edge in cells:
        if ring <= 0:
            continue
        if ring == 1 and rnd.random() < 0.8:
            continue
        if not edge and rnd.random() < (0.45 if ring <= 3 else 0.15):   # les grands éclats loin du trou tiennent
            continue
        if edge and rnd.random() < 0.12:
            continue
        p = _inset(poly, CRACK * 1.5)
        if abs(_area(p)) < 1e-6:
            continue
        tilt = None
        if not edge or rnd.random() < 0.3:
            cx = sum(q[0] for q in p) / len(p)
            cz = sum(q[1] for q in p) / len(p)
            d = Vector((cx - ix, 0.0, cz - iz))
            if d.length > 1e-6:
                axis = Vector((-d.z, 0.0, d.x)).normalized()  # perpendiculaire à la direction de l'impact
                ang = math.radians(rnd.uniform(1.5, 7.0))
                fx_, fz_ = max(p, key=lambda q: (q[0] - ix) ** 2 + (q[1] - iz) ** 2)
                c = Vector((fx_, 0.0, fz_))                    # bascule autour du bord encore tenu
                tilt = Matrix.Translation(c) @ Matrix.Rotation(ang, 4, axis) @ Matrix.Translation(-c)
        _shard(mb, p, y0, y1, mat, tilt)


def carreaux(me, w, h, nx, nz):
    """La même vitre, coupée au droit des petits bois : chaque carreau a sa propre crasse sur ses quatre bords (l'image de verre recommence à chaque carreau, retournée au hasard)."""
    import bmesh
    import bpy
    nom = f"{me.name}_{nx}x{nz}"
    if nom in bpy.data.meshes:
        return bpy.data.meshes[nom]
    q = me.copy()
    q.name = nom
    b = bmesh.new()
    b.from_mesh(q)
    for n, L, a in ((nx, w, 0), (nz, h, 2)):
        for i in range(1, n):
            c, d = [0.0, 0.0, 0.0], [0.0, 0.0, 0.0]
            c[a], d[a] = L * i / n, 1.0
            bmesh.ops.bisect_plane(b, geom=b.verts[:] + b.edges[:] + b.faces[:], dist=1e-5, plane_co=c, plane_no=d)
    uv = b.loops.layers.uv.get("UVMap") or b.loops.layers.uv[0]
    for f in b.faces:
        m = f.calc_center_median()
        i, k = min(nx - 1, int(m.x / w * nx)), min(nz - 1, int(m.z / h * nz))
        r = random.Random(f"{nom}{i}{k}")
        miroir, e, o = r.random() < 0.5, r.uniform(0.86, 1.0), r.random()
        for l in f.loops:
            u, v = l.vert.co.x / w * nx - i, l.vert.co.z / h * nz - k
            u = 1 - u if miroir else u
            l[uv].uv = (u * e + o * (1 - e), v)
    b.to_mesh(q)
    b.free()
    return q
