"""
Noyau du kit modulaire de bâtiments tunisiens.

Conventions (voir README.md) :
  - Unités : mètres. Blender Z-up.
  - Façade : le module s'étend le long de +X, sa face extérieure est le plan y = 0,
    l'extérieur est vers -Y, l'épaisseur du mur part vers +Y.
  - Pivot : coin bas-gauche de la face extérieure (x=0, y=0, z=0).
  - Inserts (fenêtres, portes) : pivot = coin bas-gauche de l'ouverture, face extérieure.
  - Grille : largeurs multiples de 0.5 m, étage 3.0 m, mur 0.25 m.
"""
import bpy
import bmesh
import json
import math
from contextlib import contextmanager
from mathutils import Matrix, Vector

from .palette import MATIERES, DETOURES, FIL_VERTICAL, SCANS

# --------------------------------------------------------------------------- #
# Dimensions de référence
# --------------------------------------------------------------------------- #
H = 3.0        # hauteur d'un étage (module de mur)
T = 0.25       # épaisseur des murs
SEG = 0.5      # pas de la grille / longueur d'un segment de garde-corps
KIT_VERSION = "2.0.0"

# Ouvertures normalisées : un insert n'est compatible qu'avec l'ouverture de même id.
OPENINGS = {
    "WS":  dict(w=0.6, h=0.6, sill=1.6, kind="window"),         # salle d'eau
    "WN":  dict(w=0.8, h=1.2, sill=0.9, kind="window"),         # étroite
    "WM":  dict(w=1.2, h=1.3, sill=0.9, kind="window"),         # standard
    "WL":  dict(w=1.6, h=1.3, sill=0.9, kind="window"),         # large
    "WXL": dict(w=2.4, h=1.3, sill=0.9, kind="window"),         # très large
    "PF":  dict(w=1.4, h=2.2, sill=0.0, kind="french_window"),  # porte-fenêtre
    "D1":  dict(w=1.0, h=2.2, sill=0.0, kind="door"),
    "D2":  dict(w=1.5, h=2.4, sill=0.0, kind="door"),
    "G1":  dict(w=2.6, h=2.4, sill=0.0, kind="garage"),
    "SH":  dict(w=2.8, h=2.7, sill=0.0, kind="shop"),
    # --- ajouts La Goulette (2.0), relevés sur les photos ---
    "WT":  dict(w=1.0, h=2.0, sill=0.5, kind="window"),         # haute à petits carreaux (maisons italiennes)
    "WB":  dict(w=1.0, h=0.5, sill=1.9, kind="window"),         # lucarne barreaudée
    "D3":  dict(w=1.8, h=2.8, sill=0.0, kind="door"),           # grande porte cochère
    "DR":  dict(w=0.8, h=2.0, sill=0.0, kind="door"),           # porte de terrasse, local technique
    "SW":  dict(w=3.6, h=2.7, sill=0.0, kind="shop"),           # grande vitrine, café
}

# Matières : table unique dans palette.py (textures téléchargées, teintes, slots M_*).
MATERIALS = {k: (tuple(min(1.0, x) for x in m["teinte"]), m["rug"], m["metal"] or 0.0, m["alpha"], m["emit"])
             for k, m in MATIERES.items()}
SLOTS = {k: m["slot"] for k, m in MATIERES.items()}


def slot(key):
    return SLOTS[key]


def _set_input(node, names, value):
    for n in names:
        if n in node.inputs:
            node.inputs[n].default_value = value
            return


def get_material(key):
    """Matière de repli des boîtes de collision (les vraies matières viennent de matieres_pieces.py)."""
    return bpy.data.materials.get("Collision") or bpy.data.materials.new("Collision")


# --------------------------------------------------------------------------- #
# MeshBuilder : accumule de la géométrie propre (sans booléens)
#
# Chaque primitive de haut niveau (box, beam, cyl, lathe, prism, polyline, wall)
# est ENREGISTRÉE avec sa transformation. On peut ainsi rejouer la construction :
#   - à un niveau de détail inférieur (LOD1, LOD2) : petites pièces supprimées,
#     cylindres moins segmentés, faces arrière supprimées pour les éléments de façade ;
#   - en mode "collision" : seuls les volumes structurels sont gardés, en boîtes.
# --------------------------------------------------------------------------- #
BAR_STEP = 0.25      # boucles le long des barreaux, tubes, fils (assez pour plier, sans gaspiller)
LOD_RULES = {
    0: dict(min_size=0.0, seg_div=1, min_seg=3),
    1: dict(min_size=0.06, seg_div=2, min_seg=6),     # poignées, clous, vis disparaissent
    2: dict(min_size=0.25, seg_div=3, min_seg=4),     # seuls les volumes lisibles restent
}
COLLISION_MIN_THICK = 0.08
DAMP_CUT = 0.6      # hauteur de la zone d'humidité en pied de mur (couleur de sommet G)
STREAK_LEN = 1.2    # longueur maximale des coulures sous une fenêtre (couleur de sommet R)
COLLISION_MIN_SIZE = 0.4


def _bbox_size(pts):
    xs, ys, zs = zip(*pts)
    return max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs)


_SCANS = {}


def lire_scan(nom, lod):
    """Points, faces, UV et normales d'un scan allégé, à un niveau donné."""
    if (nom, lod) not in _SCANS:
        import os
        p = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), "Scans", nom + ".blend")
        with bpy.data.libraries.load(p) as (a, b):
            b.meshes = [f"{nom}.{lod}"]
        me = b.meshes[0]
        uv, cn = me.uv_layers[0].data, me.corner_normals
        _SCANS[nom, lod] = ([tuple(v.co) for v in me.vertices], [tuple(q.vertices) for q in me.polygons], [[tuple(uv[i].uv) for i in q.loop_indices] for q in me.polygons],
                            [[tuple(cn[i].vector) for i in q.loop_indices] for q in me.polygons])
        bpy.data.meshes.remove(me)
    return _SCANS[nom, lod]


def _prim(fn):
    """Enregistre l'appel de premier niveau et applique les règles de LOD / collision."""
    name = fn.__name__

    def wrapper(self, *a, **k):
        top = self._depth == 0
        if top:
            self.n_op += 1
        if top and self.recording:
            self.ops.append((name, a, dict(k), self.stack[-1].copy()))
        # lod_min / lod_max (phase 6) : pièce réservée à certains LOD (ex. plaque simplifiée qui
        # remplace au LOD2 des lames ou un treillis trop denses). Hors de [lod_min, lod_max] : ignorée.
        lmin, lmax = k.pop("lod_min", 0), k.pop("lod_max", 2)
        if top and not (lmin <= self.lod <= lmax):
            return None
        if top and not self._accept(name, a, k):
            return None
        self._depth += 1
        i0, j0 = len(self.f), len(self.v)
        try:
            return fn(self, *a, **k)
        finally:
            self._depth -= 1
            if top and len(self.f) > i0:                  # morceau : (rang, forme, arguments, faces, sommets), lu par finition.py
                self.morceaux.append((self.n_op, name, a, i0, len(self.f), j0, len(self.v)))
    wrapper.__name__ = name
    wrapper.__doc__ = fn.__doc__
    return wrapper


def _droits(R, angle=0.052, fleche=0.004):
    """Retire les rangs où aucun point ne tourne de plus de 3 degrés ni ne s'écarte de 4 mm du chemin droit."""
    out, i = [R[0]], 1
    saute = []
    while i < len(R) - 1:
        droit = True
        for a, p, b in zip(out[-1], R[i], R[i + 1]):
            a, p, b = Vector(a), Vector(p), Vector(b)
            u, v, w = p - a, b - p, b - a
            if u.length < 1e-6 or v.length < 1e-6 or w.length < 1e-6 or u.angle(v) > angle:
                droit = False
                break
        if droit:
            for q in saute + [R[i]]:
                for a, p, b in zip(out[-1], q, R[i + 1]):
                    a, w = Vector(a), Vector(b) - Vector(a)
                    if (Vector(p) - a - w * ((Vector(p) - a).dot(w) / w.length_squared)).length > fleche:
                        droit = False
                        break
                if not droit:
                    break
        if droit:
            saute.append(R[i])
        else:
            out.append(R[i])
            saute = []
        i += 1
    return out + [R[-1]]


class MB:
    def __init__(self, lod=0, mode="render", front_only=False, no_back=False):
        self.v, self.f, self.fm, self.fs, self.mats = [], [], [], [], []
        self.auto_faces = []          # faces dont l'orientation est recalculée (prismes)
        self.fton = {}                # nappes : (numéro du rameau, nuance)
        self.fseg = {}                # nombre de côtés des formes tournées, par face
        self.fnor = {}                # normales imposées par face (feuillages : houppe éclairée comme un volume)
        self.tis = {}                 # tissus : place dans la carte d'épaisseur, liberté au vent et décalage, par sommet
        self.fuv = {}                 # UV1 imposés par face (surfaces de révolution lisses)
        self.stack = [Matrix.Identity(4)]
        self.morceaux, self.n_op = [], 0
        self.ops = []
        self.recording = True
        self._depth = 0
        self.lod = lod
        self.mode = mode
        self.front_only = front_only  # LOD2 façade : seules les faces tournées vers la rue
        self.no_back = no_back        # LOD1 façade : faces tournées vers l'intérieur supprimées
        self.streaks = []             # zones de coulure sous les ouvertures : (x0, x1, z_haut, longueur, y)
        self.rigid = False            # éclats d'explosion : pas de densification (ils ne plient pas)

    # -- rejouer -------------------------------------------------------------- #
    def replay(self, lod=0, mode="render", front_only=False, no_back=False):
        m = MB(lod=lod, mode=mode, front_only=front_only, no_back=no_back)
        m.recording = False
        m.rigid = self.rigid
        for name, a, k, M in self.ops:
            m.stack = [M]
            getattr(m, name)(*a, **k)
        m.stack = [Matrix.Identity(4)]
        return m

    def _seg(self, seg, rayon=None):
        from . import reglages
        if rayon and seg > 4:                                              # assez de côtés pour rester à 2 mm du vrai rond
            vrai = math.pi / math.acos(max(0.2, 1 - reglages.FLECHE * (0.35 if reglages.FIN else 1.0) / max(rayon, 0.004)))
            c = reglages.COUPE_ROND
            seg = max(5, round(min(max(seg, vrai), (44 if reglages.FIN else 32) if seg <= 32 else 56) * c), min(round(vrai), 12 if rayon > 0.09 else 8 if rayon > 0.03 else 7 if rayon > 0.012 and c > 0.85 else 5))
        else:
            seg = min(seg, reglages.COTES) if seg <= 14 else max(8, round(seg * reglages.RONDEUR))
        r = LOD_RULES[self.lod]
        return min(seg, max(r["min_seg"], seg // r["seg_div"])) if self.lod else seg   # jamais plus qu'au LOD0

    def _accept(self, name, a, k):
        if self.mode == "collision":
            if name in ("box", "rbox"):
                s = sorted(abs(b - c) for b, c in zip(a[0], a[1]))
                return s[0] >= COLLISION_MIN_THICK and s[2] >= COLLISION_MIN_SIZE
            return name in ("wall", "prism")
        from . import reglages
        if not self.lod and name in ("box", "rod", "beam", "tube", "cyl"):              # patte scellée dans le mur : jamais retirée, sinon la grille flotte
            y = [(self.stack[-1] @ Vector(q)).y for q in a[:2]]
            if -0.003 <= max(y) <= 0.06 and min(y) < -0.02:
                return True
        min_size = max(LOD_RULES[self.lod]["min_size"], reglages.PETIT)
        if not self.lod and reglages.MINCE and name == "box":                          # budget serré : les joints fins passent dans l'image
            e0, ep, _ = sorted(abs(b - c) for b, c in zip(a[0], a[1]))
            if e0 < reglages.MINCE and ep < 0.03:
                return False
        if self.lod and name in ("box", "rbox", "rod", "beam", "tube", "sweep"):      # de loin, un filet mince disparaît
            if name in ("box", "rbox"):
                e0, ep, _ = sorted(abs(b - c) for b, c in zip(a[0], a[1]))
                if (e0 < 0.0055 and ep < 0.035) if self.lod == 1 else (e0 < 0.014 and ep < 0.05):
                    return False
            else:
                ep = a[2] * (2 if name == "tube" else 1) if name != "sweep" else a[1] * 2
            if ep < (0.0085 if self.lod == 1 else 0.0135):
                return False
        if min_size <= 0:
            return True
        return self._op_size(name, a, k) >= min_size

    @staticmethod
    def _op_size(name, a, k):
        if name in ("box", "rbox"):
            return max(abs(b - c) for b, c in zip(a[0], a[1]))
        if name == "sweep":
            return max(_bbox_size(a[0])) + 2 * a[1]
        if name == "dome":
            return 2 * a[1]
        if name in ("rod", "tube"):
            return max((Vector(a[1]) - Vector(a[0])).length, a[2])
        if name == "sheet":
            ys, zs = zip(*a[2])
            return max(a[1] - a[0], max(zs) - min(zs))
        if name in ("beam", "cyl"):
            L = (Vector(a[1]) - Vector(a[0])).length
            r = a[2] * (1 if name == "beam" else 2)
            return max(L, r)
        if name == "lathe":
            prof = a[0]
            return max(max(p[0] for p in prof) * 2, max(p[1] for p in prof) - min(p[1] for p in prof))
        if name in ("prism", "slab"):
            pts = a[0]
            us, vs = zip(*pts)
            return max(max(us) - min(us), max(vs) - min(vs), abs(a[2] - a[1]))
        if name == "ruban":
            xs, zs = zip(*[(p[0], p[1]) for p in a[0]])
            return max(max(xs) - min(xs), max(zs) - min(zs)) + a[1]
        if name == "polyline":
            return max(_bbox_size(a[0]))
        if name == "card":
            return max(_bbox_size(a[0]))
        if name in ("scan", "tissu"):
            return 1e9
        if name == "raw":
            return max(_bbox_size(a[0]))
        return 1e9  # wall : toujours gardé

    # -- transformations ---------------------------------------------------- #
    @contextmanager
    def xf(self, m):
        self.stack.append(self.stack[-1] @ m)
        try:
            yield
        finally:
            self.stack.pop()

    def at(self, x=0.0, y=0.0, z=0.0, rz=0.0, rx=0.0, ry=0.0):
        m = Matrix.Translation((x, y, z))
        if rz:
            m = m @ Matrix.Rotation(math.radians(rz), 4, "Z")
        if ry:
            m = m @ Matrix.Rotation(math.radians(ry), 4, "Y")
        if rx:
            m = m @ Matrix.Rotation(math.radians(rx), 4, "X")
        return self.xf(m)

    # -- primitives bas niveau --------------------------------------------- #
    def _mat(self, name):
        if name not in MATERIALS:
            raise KeyError(f"Matériau inconnu : {name}")
        if name not in self.mats:
            self.mats.append(name)
        return self.mats.index(name)

    def _add(self, pts):
        m = self.stack[-1]
        base = len(self.v)
        for p in pts:
            self.v.append(tuple(m @ Vector(p)))
        return base

    def face(self, idx, mat, smooth=False, auto=False):
        if auto:
            self.auto_faces.append(len(self.f))
        self.f.append(tuple(idx))
        self.fm.append(self._mat(mat))
        self.fs.append(smooth)

    def quad(self, pts, mat, normal):
        """Quad orienté explicitement (normale locale attendue)."""
        p = [Vector(q) for q in pts]
        n = (p[1] - p[0]).cross(p[2] - p[0])
        if n.dot(Vector(normal)) < 0:
            pts = list(reversed(pts))
        b = self._add(pts)
        self.face([b, b + 1, b + 2, b + 3], mat)

    # -- primitives --------------------------------------------------------- #
    @_prim
    def box(self, a, b, mat):
        x0, x1 = sorted((a[0], b[0]))
        y0, y1 = sorted((a[1], b[1]))
        z0, z1 = sorted((a[2], b[2]))
        if min(x1 - x0, y1 - y0, z1 - z0) < 1e-5:
            return
        if self.mode == "collision":
            mat = "TN_Concrete"
        b0 = self._add([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0),
                        (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)])
        top = self._depth == 1
        if self.front_only and top:
            faces = ((0, 1, 5, 4),)
        elif self.no_back and top:
            faces = ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (3, 0, 4, 7))
        else:
            faces = ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7))
        for q in faces:
            self.face([b0 + i for i in q], mat)

    @_prim
    def rbox(self, a, b, mat, r=0.01, seg=3, plane="XZ"):
        """Boîte aux coins ARRONDIS (rayon r) dans le plan donné, extrudée selon le 3e axe :
        rosaces, plaques, boîtiers, climatiseurs. Plan XZ = coins arrondis vus de face (axe Y)."""
        if self.mode == "collision":
            return self.box(a, b, mat)
        from . import reglages
        ax = {"XZ": (0, 2, 1), "XY": (0, 1, 2), "YZ": (1, 2, 0)}[plane]
        lo = [min(a[i], b[i]) for i in range(3)]
        hi = [max(a[i], b[i]) for i in range(3)]
        u0, u1, v0, v1 = lo[ax[0]], hi[ax[0]], lo[ax[1]], hi[ax[1]]
        r = min(r, (u1 - u0) / 2 * 0.999, (v1 - v0) / 2 * 0.999)
        if r <= 1e-4 or min(hi[i] - lo[i] for i in range(3)) < 1e-5:
            return self.box(a, b, mat)
        vrai = 0.25 * math.pi / math.acos(max(0.2, 1 - 0.0016 / max(r, 0.002)))      # coin arrondi : à 1,6 mm du vrai rond
        sg = max(1, self._seg(seg) if self.lod else round(max(seg, min(vrai, 6)) * reglages.COUPE_ROND))
        if self.lod >= 2:
            sg = 1
        pts = []
        for cu, cv, a0 in ((u1 - r, v0 + r, -90), (u1 - r, v1 - r, 0), (u0 + r, v1 - r, 90), (u0 + r, v0 + r, 180)):
            for i in range(sg + 1):
                t = math.radians(a0 + 90 * i / sg)
                pts.append((cu + r * math.cos(t), cv + r * math.sin(t)))
        w0, w1 = lo[ax[2]], hi[ax[2]]

        def p3(u, v, w):
            p = [0.0, 0.0, 0.0]
            p[ax[0]], p[ax[1]], p[ax[2]] = u, v, w
            return tuple(p)
        n = len(pts)
        f0 = self._add([p3(u, v, w0) for u, v in pts])
        f1 = self._add([p3(u, v, w1) for u, v in pts])
        self.face([f0 + i for i in reversed(range(n))], mat, auto=True)
        self.face([f1 + i for i in range(n)], mat, auto=True)
        for i in range(n):
            j = (i + 1) % n
            self.face([f0 + i, f0 + j, f1 + j, f1 + i], mat, auto=True)

    @_prim
    def sweep(self, path, r, mat, seg=8, closed=False, r_end=None):
        """Tube de section RONDE le long d'une polyligne (béquille cintrée, anneau de heurtoir, poignée
        en D, bras) ; repère transporté (pas de torsion) ; r_end : rayon final (pièce effilée)."""
        if self.mode == "collision":
            return
        from . import reglages
        seg = self._seg(seg, max(r, r_end or 0))
        path = _arrondir([Vector(p) for p in path]) if not closed else path
        tol = reglages.TOLERANCE * (1 + 3 * self.lod)
        if closed:                                                         # un anneau reste rond : 12 côtés au moins de près
            c = sum((Vector(p) for p in path), Vector()) / len(path)
            R = max((Vector(p) - c).length for p in path)
            tol = min(tol, (0.008 if R > 0.12 and not self.lod else 0.028) * (1 + self.lod) * R)      # un volant tenu en main : vingt-quatre côtés
        P = _alleger([Vector(p) for p in path], tol)
        n = len(P)
        if n < 2:
            return
        T = []
        for i in range(n):
            if closed:
                d = P[(i + 1) % n] - P[i - 1]
            else:
                d = P[min(n - 1, i + 1)] - P[max(0, i - 1)]
            T.append(d.normalized())
        ref = Vector((0, 0, 1)) if abs(T[0].z) < 0.9 else Vector((1, 0, 0))
        N = (ref - T[0] * ref.dot(T[0])).normalized()
        total = sum((P[i + 1] - P[i]).length for i in range(n - 1)) or 1.0
        acc = 0.0
        rings = []
        for i in range(n):
            if i:
                acc += (P[i] - P[i - 1]).length
                N = (N - T[i] * N.dot(T[i])).normalized()
            B = T[i].cross(N)
            rr = r if r_end is None else r + (r_end - r) * acc / total
            rings.append(self._add([tuple(P[i] + (N * math.cos(2 * math.pi * k / seg) +
                                                  B * math.sin(2 * math.pi * k / seg)) * rr)
                                    for k in range(seg)]))
        pairs = list(zip(rings, rings[1:])) + ([(rings[-1], rings[0])] if closed else [])
        lo = [0.0]
        for i in range(len(pairs)):
            lo.append(lo[-1] + (P[(i + 1) % n] - P[i]).length)
        for i, (a_, b_) in enumerate(pairs):
            for k in range(seg):
                k2 = (k + 1) % seg
                self.face([a_ + k, a_ + k2, b_ + k2, b_ + k], mat, smooth=True)
                c = 2 * math.pi * r / seg
                self.fuv[len(self.f) - 1] = [(lo[i], k * c), (lo[i], (k + 1) * c), (lo[i + 1], (k + 1) * c), (lo[i + 1], k * c)]
        if not closed:
            self.face([rings[0] + k for k in reversed(range(seg))], mat)
            self.face([rings[-1] + k for k in range(seg)], mat)

    @_prim
    def dome(self, c, r, mat, normal=(0, -1, 0), h=None, seg=8, steps=3):
        """Tête BOMBÉE (clou, rivet, bouton, tête de vis) posée en c, bombée vers `normal`."""
        if self.mode == "collision":
            return
        h = r * 0.55 if h is None else h
        m, _ = self._frame_to(c, tuple(Vector(c) + Vector(normal)))
        st = 1
        with self.xf(m):                                  # petit dôme : un anneau et une calotte, le fond est caché
            if seg > 8 and not self.lod:                  # rivet vu de près : vraie calotte ronde
                self.lathe([(r, 0.0), (r * 0.90, h * 0.48), (r * 0.58, h * 0.84), (0.0, h)], mat, seg=seg, smooth=True, cap0=False, cap1=False)
            else:
                self.lathe([(r, 0.0), (r * 0.62, h)], mat, seg=min(seg, 8), smooth=True, cap0=False, cap1=True)

    @_prim
    def quads(self, quads, mat):
        """Liste de quads [(p0, p1, p2, p3), ...] dans l'ordre trigonométrique vu de l'extérieur
        (enveloppes calculées : gabarits de bâtiments)."""
        for q in quads:
            b = self._add(q)
            self.face([b, b + 1, b + 2, b + 3], mat)

    @_prim
    def card(self, pts, mat, uv=(0.0, 0.0, 1.0, 1.0), rot=0):
        """Carte plane (feuille, fleur, image détourée) : 4 points dans l'ordre bas-gauche, bas-droit,
        haut-droit, haut-gauche ; uv = rectangle (u0, v0, u1, v1) dans l'image ; rot = quarts de tour.
        Une seule face : le matériau détouré est à deux faces."""
        if self.mode == "collision":
            return
        u0, v0, u1, v1 = uv
        q = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
        q = q[rot % 4:] + q[:rot % 4]
        b = self._add(pts)
        self.face([b, b + 1, b + 2, b + 3], mat, smooth=True)
        self.fuv[len(self.f) - 1] = q

    @_prim
    def cards(self, items, mat):
        """Beaucoup de cartes d'un coup : items = [(4 points, (u0, v0, u1, v1))]. LOD1 : une carte sur deux,
        LOD2 : une sur quatre, agrandies pour garder le volume."""
        if self.mode == "collision":
            return
        k = {0: 1, 1: 2}.get(self.lod, 4)
        g = {0: 1.0, 1: 1.3}.get(self.lod, 1.7)
        for pts, uv in items[::k]:
            if g != 1.0:
                c = sum((Vector(p) for p in pts), Vector()) / 4
                pts = [tuple(c + (Vector(p) - c) * g) for p in pts]
            u0, v0, u1, v1 = uv
            b = self._add(pts)
            self.face([b, b + 1, b + 2, b + 3], mat, smooth=True)
            self.fuv[len(self.f) - 1] = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]

    @_prim
    def nappes(self, items, mat):
        """Rameaux et palmes : items = [(rangs de points, (u0, v0, u1, v1), normales ou None (False : palme), nuance 0-1)]. u suit un rang, v va d'un rang à l'autre.
        LOD1 : une nappe sur deux, plus grande, moins de rangs ; LOD2 : une sur quatre, à plat."""
        if self.mode == "collision":
            return
        k = {0: 1, 1: 2}.get(self.lod, 3 if items and items[0][2] is False else 4)
        g = {0: 1.0, 1: 1.28}.get(self.lod, 1.65)
        for no, (rows, (u0, v0, u1, v1), nor, ton) in enumerate(items[::k]):
            n = len(rows)
            I = list(range(n)) if self.lod == 0 else [0, n // 2, n - 1] if (self.lod == 1 and n > 2) else [0, n - 1]
            if g != 1.0 and nor is not False:
                P = [Vector(p) for r in rows for p in r]
                c = sum(P, Vector()) / len(P)
                rows = [[tuple(c + (Vector(p) - c) * g) for p in r] for r in rows]
            m = len(rows[0])
            b = self._add([p for i in I for p in rows[i]])
            for a, (i, j) in enumerate(zip(I, I[1:])):
                for q in range(m - 1):
                    w = b + a * m + q
                    F4 = [w, w + 1, w + m + 1, w + m]
                    ordre = (0, 1, 2, 3)
                    if nor:                                              # la face regarde du même côté que la houppe
                        p0, p1, p3 = Vector(rows[i][q]), Vector(rows[i][q + 1]), Vector(rows[j][q])
                        if (p1 - p0).cross(p3 - p0).dot(Vector(nor[i][q])) < 0:
                            ordre = (1, 0, 3, 2)
                    self.face([F4[x] for x in ordre], mat, smooth=True)
                    fi = len(self.f) - 1
                    U = lambda x: u0 + (u1 - u0) * x / (m - 1)
                    V_ = lambda y: v0 + (v1 - v0) * y / (n - 1)
                    c4 = [(U(q), V_(i)), (U(q + 1), V_(i)), (U(q + 1), V_(j)), (U(q), V_(j))]
                    self.fuv[fi] = [c4[x] for x in ordre]
                    self.fton[fi] = (no, ton)
                    if nor:
                        n4 = [nor[i][q], nor[i][q + 1], nor[j][q + 1], nor[j][q]]
                        self.fnor[fi] = [n4[x] for x in ordre]

    @_prim
    def scan(self, cle, taille=None, fin=0, centre=False, sol=None, rond=0.0):
        """Objet scanné et allégé (Scans/<nom>.blend), ramené à la taille voulue (largeur, profondeur, hauteur). fin=1 : prend le niveau plus léger. centre : l'origine est au milieu. sol = (point, normale) dans le repère de l'objet : ce qui est entièrement dessous est caché, on l'enlève."""
        if self.mode == "collision":
            return
        P, F, U, N = min((lire_scan(SCANS[cle][0], k) for k in range(min(2, self.lod + fin) + 1)), key=lambda q: len(q[1]))
        lo, hi = [min(p[k] for p in P) for k in range(3)], [max(p[k] for p in P) for k in range(3)]
        e = [(taille[k] / (hi[k] - lo[k]) if taille else 1.0) for k in range(3)]
        c = [(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, (lo[2] + hi[2]) / 2 if centre else lo[2]]
        Q = [tuple((p[k] - c[k]) * e[k] for k in range(3)) for p in P]
        if rond and centre and taille:                                    # fruit rond : les bosses du modèle de départ s'effacent, sans triangle en plus
            def boule(q):
                d = [2 * q[k] / taille[k] for k in range(3)]
                l = max(1e-6, sum(x * x for x in d) ** 0.5)
                return tuple(q[k] * (1 - rond + rond * 1.03 / l) for k in range(3))
            Q = [boule(q) for q in Q]
            N = [[tuple((1 - rond) * x[k] + rond * (P[i][k] - c[k]) * 2 / (hi[k] - lo[k]) for k in range(3)) for i, x in zip(f, n)] for f, n in zip(F, N)]
        R = self.stack[-1].to_3x3()
        if sol:
            o, h = Vector(sol[0]), Vector(sol[1])
            haut = [(Vector(q) - o).dot(h) > 0 for q in Q]                  # dans le repère de l'objet : juste même si la pièce est ensuite étirée
            G = [k for k, f in enumerate(F) if any(haut[i] for i in f)]
            F, U, N = [F[k] for k in G], [U[k] for k in G], [N[k] for k in G]
            garde = sorted({i for f in F for i in f})
            rang = {i: k for k, i in enumerate(garde)}
            Q, F = [Q[i] for i in garde], [tuple(rang[i] for i in f) for f in F]
        b = self._add(Q)
        for f, u, n in zip(F, U, N):
            self.face([b + i for i in f], cle, smooth=True)
            self.fuv[len(self.f) - 1] = u
            self.fnor[len(self.f) - 1] = [tuple((R @ Vector([x[k] / e[k] for k in range(3)])).normalized()) for x in n]

    @_prim
    def image(self, niveaux, cle, lisse=True):
        """Forme libre avec ses propres coordonnées d'image : niveaux = [(points, faces, uv par face)], du plus détaillé au plus léger. Matière répétée : uv en mètres."""
        if self.mode == "collision":
            return
        P, F, U = niveaux[min(self.lod, len(niveaux) - 1)]
        b = self._add(P)
        for f, u in zip(F, U):
            self.face([b + i for i in f], cle, smooth=lisse)
            self.fuv[len(self.f) - 1] = [tuple(q) for q in u]

    @_prim
    def tissu(self, a, mat, part=1.0, colonnes=None, rangs=None, vent=None):
        """Nappe de tissu simulée puis figée (tissu.py). Une seule épaisseur. part : part des triangles de tissu de la pièce ; colonnes, rangs : découpe imposée au LOD0."""
        if self.mode == "collision":
            return
        from . import tissu as ts
        nx, ny = ts.decoupe(a, self.lod, part)
        if self.lod == 0:
            nx, ny = colonnes or nx, rangs or ny
        P, N, Q, T, R = ts.relever(a, nx, ny)
        b = self._add([tuple(p) for r in P for p in r])
        rot = self.stack[-1].to_3x3()
        N = [[tuple((rot @ Vector(n)).normalized()) for n in r] for r in N]
        g = float(ts._hasard(vent or f"{a.cle}{self.n_op}").random())
        haut = float(Q[..., 1].max())
        for i in range(ny + 1):
            for j in range(nx + 1):
                self.tis[b + i * (nx + 1) + j] = (float(T[i, j, 0]), float(T[i, j, 1]), float(R[i, j]), g)
        for i in range(ny):
            for j in range(nx):
                q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
                self.face([b + y * (nx + 1) + x for y, x in q], mat, smooth=True)
                k = len(self.f) - 1
                self.fuv[k] = [(float(Q[y, x, 0]), haut - float(Q[y, x, 1])) for y, x in q]
                self.fnor[k] = [N[y][x] for y, x in q]

    @_prim
    def grid(self, rows, mat, thick=0.0, smooth=True, closed=False, entier=False, axe=False):
        """Nappe libre (toile, tapis, tôle courbe, coque) : rows = lignes de points 3D de même longueur,
        du bas vers le haut, vues de face de gauche à droite. thick > 0 : deux faces décalées + chants."""
        if self.mode == "collision":
            return
        k = {0: 1, 1: 2}.get(self.lod, 3)
        def garde(seq):
            out = list(seq[::k])
            return out if (len(seq) - 1) % k == 0 else out + [seq[-1]]
        R = [garde(r) for r in garde(rows)]
        if smooth and not entier:                                         # rang ou colonne qui ne tourne pas : inutile, on le retire en entier (jamais de morceaux inégaux)
            R = _droits(R)
            R = [list(c) for c in zip(*_droits([list(c) for c in zip(*R)]))]
        n, m = len(R), len(R[0])
        F = [self._add(r) for r in R]
        # UV continus en mètres : longueur le long des lignes et des colonnes
        us = [[0.0] * m for _ in range(n)]
        vs = [[0.0] * m for _ in range(n)]
        for i in range(n):
            for j in range(1, m):
                us[i][j] = us[i][j - 1] + (Vector(R[i][j]) - Vector(R[i][j - 1])).length
        for j in range(m):
            for i in range(1, n):
                vs[i][j] = vs[i - 1][j] + (Vector(R[i][j]) - Vector(R[i - 1][j])).length
        if axe:                                                           # corps cintré : la longueur se mesure sur son axe, sinon le grain file en biais
            vs = [[sum(l) / m] * m for l in vs]
        mid = sum(us[n // 2]) / m if m else 0.0
        def uv(i, j):
            return (us[i][j] - us[i][-1] / 2 + mid, vs[i][j])
        def paires(q):
            return list(range(q - 1))
        for i in paires(n):
            for j in paires(m):
                self.face([F[i] + j, F[i] + j + 1, F[i + 1] + j + 1, F[i + 1] + j], mat, smooth)
                self.fuv[len(self.f) - 1] = [uv(i, j), uv(i, j + 1), uv(i + 1, j + 1), uv(i + 1, j)]
        if thick <= 0:
            return
        # face arrière décalée selon la normale moyenne
        nor = [[Vector() for _ in range(m)] for _ in range(n)]
        for i in paires(n):
            for j in paires(m):
                a, b_, c_, d_ = (Vector(R[i][j]), Vector(R[i][j + 1]), Vector(R[i + 1][j + 1]), Vector(R[i + 1][j]))
                nn = (c_ - a).cross(d_ - b_)
                for (x, y) in ((i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j)):
                    nor[x][y] += nn
        B = []
        for i in range(n):
            B.append(self._add([tuple(Vector(R[i][j]) - (nor[i][j].normalized() if nor[i][j].length else Vector((0, 1, 0))) * thick) for j in range(m)]))
        for i in paires(n):
            for j in paires(m):
                self.face([B[i] + j, B[i + 1] + j, B[i + 1] + j + 1, B[i] + j + 1], mat, smooth)      # même premier coin que devant : même diagonale, le dos ne perce jamais la face
                self.fuv[len(self.f) - 1] = [uv(i, j), uv(i + 1, j), uv(i + 1, j + 1), uv(i, j + 1)]
        for j in paires(m):
            self.face([F[0] + j + 1, F[0] + j, B[0] + j, B[0] + j + 1], mat)
            self.face([F[n - 1] + j, F[n - 1] + j + 1, B[n - 1] + j + 1, B[n - 1] + j], mat)
        if not closed:
            for i in paires(n):
                self.face([F[i], F[i + 1], B[i + 1], B[i]], mat)
                self.face([F[i + 1] + m - 1, F[i] + m - 1, B[i] + m - 1, B[i + 1] + m - 1], mat)

    def _frame_to(self, p0, p1):
        p0, p1 = Vector(p0), Vector(p1)
        d = p1 - p0
        L = d.length
        n = d.normalized()
        up = "Y" if abs(n.y) < 0.99 else "X"
        q = n.to_track_quat("Z", up)
        return Matrix.Translation(p0) @ q.to_matrix().to_4x4(), L

    @_prim
    def room(self, x0, x1, z0, z1, y0, depth, mat="TN_Interior"):
        """Petite boîte OUVERTE vers -Y (fond, côtés, sol, plafond), faces tournées vers l'intérieur.
        UV en mètres (comme le reste). Sert de fond derrière vitrages et portes."""
        if self.mode == "collision":
            return
        y1 = y0 + depth
        quads = [  # (sommets, normale attendue)
            ([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], (0, -1, 0)),   # fond
            ([(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)], (1, 0, 0)),    # côté gauche
            ([(x1, y0, z0), (x1, y0, z1), (x1, y1, z1), (x1, y1, z0)], (-1, 0, 0)),   # côté droit
            ([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], (0, 0, 1)),    # sol
            ([(x0, y0, z1), (x0, y1, z1), (x1, y1, z1), (x1, y0, z1)], (0, 0, -1)),   # plafond
        ]
        if self.front_only and self._depth == 1:
            quads = quads[:1]
        for pts, n in quads:
            p = [Vector(q) for q in pts]
            if (p[1] - p[0]).cross(p[2] - p[0]).dot(Vector(n)) < 0:
                pts = list(reversed(pts))
            b = self._add(pts)
            self.face([b, b + 1, b + 2, b + 3], mat)

    @_prim
    def beam(self, p0, p1, w, d=None, mat="TN_Metal_Dark"):
        """Barre de section rectangulaire w x d entre deux points."""
        d = w if d is None else d
        m, L = self._frame_to(p0, p1)
        if L < 1e-5:
            return
        with self.xf(m):
            self.box((-w / 2, -d / 2, 0), (w / 2, d / 2, L), mat)

    def _len_div(self, L, step):
        """Subdivisions le long d'une pièce déformable : tous les `step` m au LOD0, moitié au LOD1,
        aucune au LOD2."""
        from . import reglages
        n = max(1, round(L / max(step, reglages.PAS_BARRE)))
        return {0: n, 1: max(1, n // 2)}.get(self.lod, 1)

    @_prim
    def rod(self, p0, p1, w, d=None, mat="TN_Metal_Dark", step=0.1, bouts=True):
        """Barre de section w x d entre deux points, SUBDIVISÉE sur sa longueur (topologie pour plier :
        barreaux, lisses, fils). Pas de boucle aux extrémités inutile : n anneaux de 4 sommets."""
        d = w if d is None else d
        m, L = self._frame_to(p0, p1)
        if L < 1e-5:
            return
        n = self._len_div(L, step)
        sec = [(-w / 2, -d / 2), (w / 2, -d / 2), (w / 2, d / 2), (-w / 2, d / 2)]
        with self.xf(m):
            rings = [self._add([(x, y, L * i / n) for x, y in sec]) for i in range(n + 1)]
            for a, b in zip(rings, rings[1:]):
                for k in range(4):
                    k2 = (k + 1) % 4
                    self.face([a + k, a + k2, b + k2, b + k], mat)
            if bouts:                                                      # bouts=False : encastrés, on ne les voit jamais
                self.face([rings[0] + 3, rings[0] + 2, rings[0] + 1, rings[0]], mat)
                self.face([rings[-1], rings[-1] + 1, rings[-1] + 2, rings[-1] + 3], mat)

    @_prim
    def tube(self, p0, p1, r, mat="TN_Metal_Galva", seg=8, step=0.1):
        """Tube rond subdivisé sur sa longueur (main courante, fils, poteaux de grillage)."""
        m, L = self._frame_to(p0, p1)
        if L < 1e-5:
            return
        seg = self._seg(seg, r)
        n = self._len_div(L, step)
        with self.xf(m):
            rings = [self._add([(r * math.cos(2 * math.pi * k / seg), r * math.sin(2 * math.pi * k / seg),
                                 L * i / n) for k in range(seg)]) for i in range(n + 1)]
            for i, (a, b) in enumerate(zip(rings, rings[1:])):
                for k in range(seg):
                    k2 = (k + 1) % seg
                    self.face([a + k, a + k2, b + k2, b + k], mat, smooth=True)
                    c, u0, u1 = 2 * math.pi * r / seg, L * i / n, L * (i + 1) / n
                    self.fuv[len(self.f) - 1] = [(u0, k * c), (u0, (k + 1) * c), (u1, (k + 1) * c), (u1, k * c)]
            self.face([rings[0] + k for k in reversed(range(seg))], mat)
            self.face([rings[-1] + k for k in range(seg)], mat)

    @_prim
    def sheet(self, x0, x1, prof, mat, stepx=0.25, thick=0.004):
        """Nappe mince (maille de grillage, à texture détourée) : extrusion le long de X d'un profil
        [(y, z), ...] dans le plan YZ, épaisseur `thick`, subdivisée tous les `stepx` m en X et à
        chaque point du profil : elle peut être pliée ou déformée. Deux faces (avant / arrière)."""
        k = {0: 1, 1: 2}.get(self.lod, 4)
        pr = prof[::k] if len(prof) > 2 else prof
        if pr[-1] != prof[-1]:
            pr = pr + [prof[-1]]
        nx = max(1, round((x1 - x0) / stepx))
        nx = {0: nx, 1: max(1, nx // 2)}.get(self.lod, max(1, nx // 4))
        xs = [x0 + (x1 - x0) * i / nx for i in range(nx + 1)]
        # normales du profil (dans YZ) pour décaler les deux faces
        offs = []
        for i, (y, z) in enumerate(pr):
            a = pr[max(0, i - 1)]
            b = pr[min(len(pr) - 1, i + 1)]
            ty, tz = b[0] - a[0], b[1] - a[1]
            ln = math.hypot(ty, tz) or 1.0
            offs.append((-tz / ln * thick / 2, ty / ln * thick / 2))     # vers -Y (face avant) pour un profil montant
        grids = []
        for s in (1, -1):
            grids.append([self._add([(x, y + s * oy, z + s * oz) for x in xs])
                          for (y, z), (oy, oz) in zip(pr, offs)])
        F, B = grids
        nxp = len(xs)
        for j in range(len(pr) - 1):
            for i in range(nxp - 1):
                self.face([F[j] + i, F[j] + i + 1, F[j + 1] + i + 1, F[j + 1] + i], mat)
                self.face([B[j] + i + 1, B[j] + i, B[j + 1] + i, B[j + 1] + i + 1], mat)
        for j in range(len(pr) - 1):                                  # chants gauche et droit
            self.face([F[j], F[j + 1], B[j + 1], B[j]], mat)
            e = nxp - 1
            self.face([F[j + 1] + e, F[j] + e, B[j] + e, B[j + 1] + e], mat)
        for i in range(nxp - 1):                                      # chants bas et haut
            self.face([F[0] + i + 1, F[0] + i, B[0] + i, B[0] + i + 1], mat)
            t = len(pr) - 1
            self.face([F[t] + i, F[t] + i + 1, B[t] + i + 1, B[t] + i], mat)

    @_prim
    def lathe(self, profile, mat, seg=16, smooth=True, cap0=True, cap1=True):
        """Révolution d'un profil [(rayon, z), ...] autour de l'axe Z local."""
        seg = self._seg(seg, max(p[0] for p in profile) if smooth else None) if smooth or seg > 8 else seg      # huit pans voulus restent huit pans : simplifiés, un tambour devenait carré
        rings = []
        for r, z in profile:
            r = max(r, 1e-4)
            rings.append(self._add([(r * math.cos(2 * math.pi * i / seg),
                                     r * math.sin(2 * math.pi * i / seg), z)
                                    for i in range(seg)]))
        # UV1 continus pour les surfaces lisses : u = angle x rayon, v = longueur du profil
        # (1 unité = 1 m) ; couture placée côté +Y local (arrière / face cachée).
        unwrap = smooth and seg >= 6
        s_acc = [0.0]
        for (r0, z0), (r1, z1) in zip(profile, profile[1:]):
            s_acc.append(s_acc[-1] + math.hypot(r1 - r0, z1 - z0))
        i0 = round(seg / 4)
        for ri, (a, b) in enumerate(zip(rings, rings[1:])):
            for i in range(seg):
                j = (i + 1) % seg
                self.face([a + i, a + j, b + j, b + i], mat, smooth)
                if smooth:
                    self.fseg[len(self.f) - 1] = seg
                if unwrap:
                    ki = (i - i0) % seg
                    ra, rb = max(profile[ri][0], 1e-4), max(profile[ri + 1][0], 1e-4)
                    U = lambda k, r: -2 * math.pi * r * (k - seg / 2) / seg   # centré sur l'avant
                    self.fuv[len(self.f) - 1] = [(U(ki, ra), s_acc[ri]), (U(ki + 1, ra), s_acc[ri]),
                                                 (U(ki + 1, rb), s_acc[ri + 1]), (U(ki, rb), s_acc[ri + 1])]
        if cap0:
            self.face([rings[0] + i for i in reversed(range(seg))], mat)
        if cap1:
            self.face([rings[-1] + i for i in range(seg)], mat)

    @_prim
    def cyl(self, p0, p1, r, mat, seg=12, smooth=True):
        m, L = self._frame_to(p0, p1)
        if L < 1e-5:
            return
        with self.xf(m):
            self.lathe([(r, 0.0), (r, L)], mat, seg=seg, smooth=smooth)

    @_prim
    def prism(self, pts, a0, a1, mat, plane="XZ"):
        """Extrusion d'un polygone 2D étoilé depuis pts[0] (triangulé en éventail)."""
        def p3(u, v, a):
            if plane == "XZ":
                return (u, a, v)
            if plane == "YZ":
                return (a, u, v)
            return (u, v, a)  # XY
        if self.mode == "collision":
            us, vs = zip(*pts)
            lo, hi = p3(min(us), min(vs), min(a0, a1)), p3(max(us), max(vs), max(a0, a1))
            if sorted(abs(x - y) for x, y in zip(lo, hi))[0] >= COLLISION_MIN_THICK:
                self.box(lo, hi, mat)
            return
        n = len(pts)
        f0 = self._add([p3(u, v, a0) for u, v in pts])
        f1 = self._add([p3(u, v, a1) for u, v in pts])
        if _convex_2d(pts):
            self.face([f0 + i for i in range(n)], mat, auto=True)
            self.face([f1 + i for i in reversed(range(n))], mat, auto=True)
        else:
            for i in range(1, n - 1):
                self.face([f0, f0 + i, f0 + i + 1], mat, auto=True)
                self.face([f1, f1 + i + 1, f1 + i], mat, auto=True)
        for i in range(n):
            j = (i + 1) % n
            self.face([f0 + i, f0 + j, f1 + j, f1 + i], mat, auto=True)

    @_prim
    def slab(self, pts, y0, y1, mat, edge=None):
        """Plaque d'épaisseur y0..y1 (axe Y) d'un polygone (x, z) quelconque, même non convexe (éclats de
        verre) : faces triangulées par découpage d'oreilles (mathutils.geometry.tessellate_polygon)."""
        if self.mode == "collision":
            return
        from mathutils.geometry import tessellate_polygon
        n = len(pts)
        tris = tessellate_polygon([[Vector((u, v, 0.0)) for u, v in pts]])
        f0 = self._add([(u, y0, v) for u, v in pts])
        f1 = self._add([(u, y1, v) for u, v in pts])
        for a, b, c in tris:
            self.face([f0 + a, f0 + b, f0 + c], mat, auto=True)
            self.face([f1 + a, f1 + c, f1 + b], mat, auto=True)
        for i in range(n):
            j = (i + 1) % n
            self.face([f0 + i, f0 + j, f1 + j, f1 + i], edge or mat, auto=True)

    @_prim
    def raw(self, verts, faces, mats):
        """Géométrie brute (sommets, faces, matériau par face) : reprise d'éléments existants
        (détails d'un vantail recopiés dans sa pièce d'explosion)."""
        if self.mode == "collision":
            return
        b = self._add(verts)
        for f, m in zip(faces, mats):
            self.face([b + i for i in f], m)

    @_prim
    def ruban(self, pts, w, mat="TN_Metal_Dark", y=0.0, d=None, bouts=True, fin=1.0):
        """Fer plat ou carré qui suit des points (x, z) dans le plan y ; angles raccordés, points en trop retirés selon le budget."""
        if self.mode == "collision":
            return
        from . import reglages
        d = w if d is None else d
        P = [Vector((p[0], p[1])) for p in pts]
        ferme = len(P) > 3 and (P[0] - P[-1]).length < 1e-5
        P = P if ferme else _arrondir(P)
        tol = reglages.TOLERANCE * (1 + 3 * self.lod)
        if n_tours(P) > 0.45:                                              # volute, rond : douze côtés par tour au moins de près
            demi = 0.5 * max(max(p.x for p in P) - min(p.x for p in P), max(p.y for p in P) - min(p.y for p in P))
            tol = min(tol, reglages.ROND * (0.5 if reglages.FIN else 1.0) * (1 + 1.6 * self.lod) * demi)
        r0, c0 = 0.0, None
        if ferme:                                                          # rond parfait : ses côtés restent égaux
            c0 = sum(P[:-1], Vector((0.0, 0.0))) / (len(P) - 1)
            q = [(p - c0).length for p in P]
            r0 = max(q) if max(q) - min(q) < 0.02 * max(q) and len(P) > 7 else 0.0
        if r0:
            m = max(6, round(math.pi / math.acos(1 - min(0.13, tol * fin / r0))))
            s, t = 1 if (P[0] - c0).cross(P[1] - c0) > 0 else -1, math.atan2(P[0].y - c0.y, P[0].x - c0.x)
            P = [c0 + Vector((r0 * math.cos(t + s * 2 * math.pi * k / m), r0 * math.sin(t + s * 2 * math.pi * k / m))) for k in range(m + 1)]
        else:
            P = _alleger(P, tol * fin)
        if ferme:
            P = P[:-1]
        n = len(P)
        if n < 2:
            return
        g, dr, lo = [], [], [0.0]
        for i in range(n):
            a = P[i - 1] if (ferme or i > 0) else P[i]
            b = P[(i + 1) % n] if (ferme or i < n - 1) else P[i]
            t0, t1 = (P[i] - a), (b - P[i])
            t0 = t0.normalized() if t0.length > 1e-9 else t1.normalized()
            t1 = t1.normalized() if t1.length > 1e-9 else t0
            t = t0 + t1
            t = t.normalized() if t.length > 1e-6 else t0
            nn = Vector((-t.y, t.x))
            k = min(2.0, 1.0 / max(0.35, nn.dot(Vector((-t0.y, t0.x)))))
            g.append(P[i] + nn * w / 2 * k)
            dr.append(P[i] - nn * w / 2 * k)
            lo.append(lo[-1] + (P[(i + 1) % n] - P[i]).length)
        v = [(q.x, yy, q.y) for i in range(n) for q, yy in ((g[i], y - d / 2), (dr[i], y - d / 2), (dr[i], y + d / 2), (g[i], y + d / 2))]
        b0 = self._add(v)
        c = (0.0, w, w + d, 2 * w + d, 2 * (w + d))
        for i in range(n if ferme else n - 1):
            a, b = b0 + 4 * i, b0 + 4 * ((i + 1) % n)
            for k in range(4):
                self.face([a + k, a + (k + 1) % 4, b + (k + 1) % 4, b + k], mat, smooth=True, auto=True)
                self.fuv[len(self.f) - 1] = [(lo[i], c[k]), (lo[i], c[k + 1]), (lo[i + 1], c[k + 1]), (lo[i + 1], c[k])]
        if not ferme and bouts:
            self.face([b0 + k for k in range(4)], mat, auto=True)
            self.face([b0 + 4 * n - 1 - k for k in range(4)], mat, auto=True)

    @_prim
    def polyline(self, pts, w, mat, d=None):
        for a, b in zip(pts, pts[1:]):
            self.beam(a, b, w, d, mat)

    @_prim
    def wall(self, W, holes, mat="TN_WallPaint", h=H, t=T, y0=0.0, ox=0.0, z0=0.0):
        """Mur percé d'ouvertures rectangulaires (x, z, w, h), en COQUE propre :
        face avant, face arrière, tableaux des ouvertures et tranches. Aucune face
        interne (contrairement à un empilement de blocs)."""
        if self.mode == "collision":
            # trous infranchissables (claustras, fentes, < 40 cm) : collision pleine, peu de pièces
            holes = [hh for hh in holes if min(hh[2], hh[3]) >= COLLISION_MIN_SIZE]
        xs = sorted({0.0, W, *[c for hh in holes for c in (hh[0], hh[0] + hh[2])]})
        # Découpes horizontales de support pour les couleurs de sommets (dégradés) :
        # humidité en pied de mur, coulures sous les appuis de fenêtre.
        streak = [(hx, hz, hw, min(STREAK_LEN, hz)) for hx, hz, hw, hh_ in holes if hz > 0.05]
        cuts = [] if self.mode == "collision" else sorted(
            {c for c in [DAMP_CUT] + [hz - L for _, hz, _, L in streak] if 0.05 < c < h - 0.05})
        if len(holes) > 3 and self.mode != "collision" and self.lod == 0 and mat == "TN_WallPaint":                     # claustra : les bandes se coupent aux mêmes hauteurs, leurs bords se soudent et le raccord disparaît
            cuts = sorted({*cuts, *[c for _, hz, _, hh_ in holes for c in (hz, hz + hh_) if 0.05 < c < h - 0.05]})
        rects = []
        for xa, xb in zip(xs, xs[1:]):
            if xb - xa < 1e-6:
                continue
            zr = [(0.0, h)]
            for hx, hz, hw, hh_ in holes:
                if hx <= xa + 1e-6 and hx + hw >= xb - 1e-6:
                    zr = subtract_ranges(zr, (hz, hz + hh_))
            for za, zb in zr:
                zz = [za] + [c for c in cuts if za + 0.05 < c < zb - 0.05] + [zb]
                for a_, b_ in zip(zz, zz[1:]):
                    rects.append((xa, xb, a_, b_))
        y1 = y0 + t
        X = lambda x: ox + x
        Z = lambda z: z0 + z
        M = self.stack[-1]
        for hx, hz, hw, L in streak:
            p0, p1 = M @ Vector((X(hx), y0, Z(hz))), M @ Vector((X(hx + hw), y0, Z(hz)))
            self.streaks.append((min(p0.x, p1.x), max(p0.x, p1.x), p0.z, L, p0.y))
        if self.mode == "collision":
            for xa, xb, za, zb in rects:
                self.box((X(xa), y0, Z(za)), (X(xb), y1, Z(zb)), mat)
            return
        for xa, xb, za, zb in rects:
            self.quad([(X(xa), y0, Z(za)), (X(xb), y0, Z(za)), (X(xb), y0, Z(zb)), (X(xa), y0, Z(zb))], mat, (0, -1, 0))
            if not (self.front_only or self.no_back):
                self.quad([(X(xa), y1, Z(za)), (X(xb), y1, Z(za)), (X(xb), y1, Z(zb)), (X(xa), y1, Z(zb))], mat, (0, 1, 0))
        # tableaux (faces intérieures des ouvertures) : gardés même en LOD2
        for hx, hz, hw, hh_ in holes:
            x0_, x1_, za, zb = X(hx), X(hx + hw), Z(hz), Z(hz + hh_)
            if hx > 1e-6:
                self.quad([(x0_, y0, za), (x0_, y1, za), (x0_, y1, zb), (x0_, y0, zb)], mat, (1, 0, 0))
            if hx + hw < W - 1e-6:
                self.quad([(x1_, y0, za), (x1_, y1, za), (x1_, y1, zb), (x1_, y0, zb)], mat, (-1, 0, 0))
            if hz > 1e-6:
                self.quad([(x0_, y0, za), (x1_, y0, za), (x1_, y1, za), (x0_, y1, za)], mat, (0, 0, 1))
            if hz + hh_ < h - 1e-6:
                self.quad([(x0_, y0, zb), (x1_, y0, zb), (x1_, y1, zb), (x0_, y1, zb)], mat, (0, 0, -1))
        if self.front_only:
            return
        # tranches (dessus, dessous, extrémités)
        for xa, xb, za, zb in rects:
            if zb >= h - 1e-6:
                self.quad([(X(xa), y0, Z(h)), (X(xb), y0, Z(h)), (X(xb), y1, Z(h)), (X(xa), y1, Z(h))], mat, (0, 0, 1))
            if za <= 1e-6:
                self.quad([(X(xa), y0, Z(0)), (X(xb), y0, Z(0)), (X(xb), y1, Z(0)), (X(xa), y1, Z(0))], mat, (0, 0, -1))
            if xa <= 1e-6:
                self.quad([(X(0), y0, Z(za)), (X(0), y1, Z(za)), (X(0), y1, Z(zb)), (X(0), y0, Z(zb))], mat, (-1, 0, 0))
            if xb >= W - 1e-6:
                self.quad([(X(W), y0, Z(za)), (X(W), y1, Z(za)), (X(W), y1, Z(zb)), (X(W), y0, Z(zb))], mat, (1, 0, 0))

    # -- conversion en objet Blender --------------------------------------- #
    def is_empty(self):
        return not self.f

    def bounds(self):
        xs, ys, zs = zip(*self.v)
        return (min(xs), min(ys), min(zs)), (max(xs), max(ys), max(zs))

    def tri_count(self):
        return sum(len(f) - 2 for f in self.f)

    def to_mesh(self, name, uv=True, clean=True):
        if uv and clean and self.mode == "render":
            import finition
            self.deform_info = None
            return finition.maillage(self, name)
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        for m in self.mats:
            me.materials.append(get_material(m))
        me.polygons.foreach_set("material_index", self.fm)
        me.polygons.foreach_set("use_smooth", self.fs)
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.faces.ensure_lookup_table()
        uvl = fixed = None
        if uv:
            # UV imposés posés AVANT le nettoyage : ils suivent les coins qui survivent à la fusion
            uvl = bm.loops.layers.uv.new("UVMap")
            fixed = bm.faces.layers.int.new("tn_fixed_uv")
            for fi, uvs in self.fuv.items():
                f = bm.faces[fi]
                f[fixed] = 1
                for loop, (u, v) in zip(f.loops, uvs):
                    loop[uvl].uv = (u, v)
        if self.auto_faces:
            bmesh.ops.recalc_face_normals(bm, faces=[bm.faces[i] for i in self.auto_faces])
        if clean:
            bmesh.ops.dissolve_degenerate(bm, dist=1e-5, edges=bm.edges[:])      # faces nulles = normales nulles
            # 1) fusion des sommets confondus, 2) suppression des paires de faces
            #    identiques dos à dos (faces internes entre deux pièces jointives)
            bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-4)
            seen = {}
            for f in bm.faces:
                key = frozenset(v.index for v in f.verts)
                seen.setdefault(key, []).append(f)
            dup = [f for fs in seen.values() if len(fs) > 1 for f in fs]
            if dup:
                bmesh.ops.delete(bm, geom=dup, context="FACES_ONLY")
            # 3) faces coplanaires cachées (phase 6) : voir hidden_coplanar_faces
            keep = {i for i, m in enumerate(self.mats) if m in NO_CULL_MATS}
            hid = hidden_coplanar_faces(bm, keep, CULL_STATS)
            if hid:
                bmesh.ops.delete(bm, geom=hid, context="FACES_ONLY")
            loose = [v for v in bm.verts if not v.link_faces]
            if loose:
                bmesh.ops.delete(bm, geom=loose, context="VERTS")
        self.deform_info = None
        if uv and clean and FINISH and self.mode == "render":
            # réalisme et préparation aux déformations (voir deform.py)
            from . import deform
            if not self.rigid:
                deform.densify(bm, self.mats, self.lod)
            if self.lod == 0:
                deform.bevel(bm, self.mats)
                # les chanfreins laissent des faces nulles (triangles plats) : normales et tangentes fausses dans le jeu
                bmesh.ops.dissolve_degenerate(bm, dist=2e-5, edges=bm.edges[:])
                nulles = [f for f in bm.faces if f.calc_area() < 1e-9]
                if nulles:
                    bmesh.ops.delete(bm, geom=nulles, context="FACES_ONLY")
                bm.normal_update()
            self.deform_info = deform.tag(bm, self.mats)
        if uv:
            # Projection PLANAIRE dans le plan de chaque face, à l'échelle réelle : 1 unité UV = 1 m.
            # Aucun étirement, même sur les faces inclinées ; le haut de la face = le haut des UV ;
            # le sens de lecture est correct vu de l'extérieur (pas de miroir).
            couche = pieces_couchees(bm, self.mats)
            for f in bm.faces:
                if f[fixed]:
                    continue
                right, up = face_basis(f.normal)
                ax = couche.get(f.index)
                if ax is not None and abs(up[ax]) < 0.5:     # pièce de bois horizontale : le fil suit la pièce
                    right, up = up, -right
                for loop in f.loops:
                    c = loop.vert.co
                    loop[uvl].uv = (c.dot(right), c.dot(up))
        if fixed is not None:
            bm.faces.layers.int.remove(fixed)
        bm.to_mesh(me)
        bm.free()
        me.update()
        return me


FINISH = True     # chanfreins + densification + données de déformation (désactivable pour les tests)

# Matériaux jamais supprimés ni pris comme « couvercle » : boîte intérieure ouverte, faces tournées vers
# l'intérieur.
NO_CULL_MATS = {"TN_Interior"} | DETOURES
CULL_STATS = {"hidden": 0, "cofacing": 0, "cofacing_other_mat": 0}


def _arrondir(P):
    """Tracé cintré donné par quelques points : une vraie courbe passe par ces points. Les angles francs et les lignes droites ne bougent pas."""
    n = len(P)
    if n < 4:
        return P
    d = [P[i + 1] - P[i] for i in range(n - 1)]
    l = [x.length for x in d]
    if min(l) < 1e-6 or max(l) > 3.0 * min(l):
        return P
    a = [math.degrees(d[i].angle(d[i + 1])) for i in range(n - 2)]
    if min(a) < 7 or max(a) > 52:
        return P
    out = []
    for i in range(n - 1):
        p0 = P[i - 1] if i else P[0] * 2 - P[1]
        p3 = P[i + 2] if i + 2 < n else P[-1] * 2 - P[-2]
        p1, p2 = P[i], P[i + 1]
        k = max(1, math.ceil(max(a[max(0, i - 1)], a[min(n - 3, i)]) / 14))
        for j in range(k):
            t = j / k
            out.append(0.5 * ((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
    return out + [P[-1]]


def n_tours(P):
    """Tours faits par un tracé plan (somme des angles)."""
    t = 0.0
    for a, b, c in zip(P, P[1:], P[2:]):
        u, v = b - a, c - b
        if u.length > 1e-9 and v.length > 1e-9:
            t += u.angle(v)
    return t / (2 * math.pi)


def _alleger(P, tol):
    """Retire les points qui s'écartent de moins de tol de la ligne (Douglas-Peucker)."""
    if tol <= 0 or len(P) < 3:
        return P
    if (P[0] - P[-1]).length < 1e-5:                                     # boucle : deux moitiés
        k = max(range(len(P)), key=lambda i: (P[i] - P[0]).length)
        return _alleger(P[:k + 1], tol)[:-1] + _alleger(P[k:], tol)
    a, b = P[0], P[-1]
    ab = b - a

    def e(p):
        t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-12)))
        return (p - a - ab * t).length
    k = max(range(1, len(P) - 1), key=lambda i: e(P[i]))
    if e(P[k]) <= tol:
        return [a, b]
    return _alleger(P[:k + 1], tol)[:-1] + _alleger(P[k:], tol)


def _convex_2d(poly):
    s0 = 0
    n = len(poly)
    for i in range(n):
        (x1, y1), (x2, y2), (x3, y3) = poly[i], poly[(i + 1) % n], poly[(i + 2) % n]
        c = (x2 - x1) * (y3 - y2) - (y2 - y1) * (x3 - x2)
        if abs(c) < 1e-9:
            continue
        s = 1 if c > 0 else -1
        if s0 and s != s0:
            return False
        s0 = s
    return True


def _inside_2d(p, poly, eps=1e-6):
    s0 = 0
    n = len(poly)
    for i in range(n):
        (x1, y1), (x2, y2) = poly[i], poly[(i + 1) % n]
        c = (x2 - x1) * (p[1] - y1) - (y2 - y1) * (p[0] - x1)
        L = math.hypot(x2 - x1, y2 - y1) or 1.0
        if abs(c) / L < eps:
            continue
        s = 1 if c > 0 else -1
        if s0 and s != s0:
            return False
        s0 = s
    return True


def hidden_coplanar_faces(bm, keep_mats=(), stats=None):
    """Faces inutiles entre pièces jointives, dans un même plan :
    - face CACHÉE : contenue dans une face de normale OPPOSÉE (deux volumes collés l'un contre l'autre,
      de tailles différentes) ; elle regarde l'intérieur de l'autre volume. Si les deux faces se
      contiennent mutuellement, les deux sont cachées.
    - face en DOUBLE : contenue dans une face de même orientation et de même matériau (scintillement).
      Matériaux différents : laissées (signalées dans stats).
    La face qui contient doit être convexe. Les matériaux keep_mats ne sont jamais touchés."""
    groups = {}
    for f in bm.faces:
        if f.material_index in keep_mats or f.normal.length < 0.5:
            continue
        n = f.normal
        sgn = 1 if (round(n.x, 4), round(n.y, 4), round(n.z, 4)) > (0, 0, 0) else -1
        nn = n * sgn
        key = (round(nn.x, 3), round(nn.y, 3), round(nn.z, 3), round(nn.dot(f.verts[0].co), 3))
        groups.setdefault(key, []).append((f, sgn))
    out = set()
    for key, fs in groups.items():
        if len(fs) < 2:
            continue
        nn = Vector(key[:3]).normalized()
        t = nn.orthogonal().normalized()
        b = nn.cross(t)
        P = [([(v.co.dot(t), v.co.dot(b)) for v in f.verts], f, s, f.calc_area()) for f, s in fs]
        conv = [_convex_2d(p[0]) for p in P]
        for i, (pa, fa, sa, aa) in enumerate(P):
            if fa in out:
                continue
            for j, (pb, fb, sb, ab) in enumerate(P):
                if i == j or not conv[j] or ab + 1e-9 < aa:
                    continue
                if sa == sb and (fb in out or fa.material_index != fb.material_index):
                    if sa == sb and fa.material_index != fb.material_index and stats is not None \
                            and all(_inside_2d(p, pb) for p in pa):
                        stats["cofacing_other_mat"] += 1
                    continue
                if not all(_inside_2d(p, pb) for p in pa):
                    continue
                if sa != sb:
                    out.add(fa)
                    if stats is not None:
                        stats["hidden"] += 1
                    if abs(ab - aa) < 1e-7 and conv[i] and all(_inside_2d(p, pa) for p in pb):
                        out.add(fb)
                        if stats is not None:
                            stats["hidden"] += 1
                else:
                    if abs(ab - aa) < 1e-9 and j > i:
                        continue                      # deux faces identiques : on garde la première
                    out.add(fa)
                    if stats is not None:
                        stats["cofacing"] += 1
                break
    return list(out)


def transformed(parts):
    """Nouveau MB ENREGISTRÉ (rejouable pour les LOD) réunissant des MB sous des matrices :
    parts = [(mb, Matrix)]. Sert à fusionner des pièces (version _Static) ou à ramener une
    pièce dans le repère de son pivot (version _Interactive)."""
    out = MB()
    for mb, P in parts:
        for name, a, k, M in mb.ops:
            out.stack = [P @ M]
            getattr(out, name)(*a, **k)
    out.stack = [Matrix.Identity(4)]
    return out


def pieces_couchees(bm, mats):
    """{face: axe} des pièces de bois plus longues à l'horizontale que hautes (traverses, lames, bancs)."""
    ids = {i for i, m in enumerate(mats) if m in FIL_VERTICAL}
    if not ids:
        return {}
    bm.faces.index_update()
    out, vu = {}, set()
    for f0 in bm.faces:
        if f0.index in vu or f0.material_index not in ids:
            continue
        pile, comp = [f0], []
        vu.add(f0.index)
        while pile:
            f = pile.pop()
            comp.append(f)
            for e in f.edges:
                for g in e.link_faces:
                    if g.index not in vu and g.material_index in ids:
                        vu.add(g.index)
                        pile.append(g)
        co = [v.co for f in comp for v in f.verts]
        ext = [max(p[k] for p in co) - min(p[k] for p in co) for k in range(3)]
        ax = 0 if ext[0] >= ext[1] else 1
        if ext[ax] > 1.3 * ext[2]:
            for f in comp:
                out[f.index] = ax
    return out


def face_basis(n):
    """Repère (droite, haut) du plan d'une face, vu de l'extérieur.
    haut = verticale projetée dans le plan (ou +Y / -Y pour les faces horizontales)."""
    n = Vector(n).normalized()
    up = Vector((0.0, 0.0, 1.0)) - n * n.z
    if up.length < 1e-3:
        up = Vector((0.0, 1.0 if n.z > 0 else -1.0, 0.0))
    up.normalize()
    right = up.cross(n).normalized()
    return right, up


# --------------------------------------------------------------------------- #
# Helpers partagés
# --------------------------------------------------------------------------- #
def subtract_ranges(ranges, cut):
    out = []
    c0, c1 = cut
    for a, b in ranges:
        if c1 <= a or c0 >= b:
            out.append((a, b))
            continue
        if c0 > a:
            out.append((a, c0))
        if c1 < b:
            out.append((c1, b))
    return out


def wall_with_openings(mb, W, holes, mat="TN_WallPaint", h=H, t=T, y0=0.0, ox=0.0, z0=0.0):
    """Raccourci historique vers MB.wall (coque propre, enregistrée pour les LOD)."""
    mb.wall(W, holes, mat=mat, h=h, t=t, y0=y0, ox=ox, z0=z0)



def cm(v):
    return f"{int(round(v * 100)):03d}"


def arc_points(cx, cz, r, a0, a1, n):
    from . import reglages
    n = reglages.pas_arc(n)
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
             cz + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def arch_infill(mb, w, h, y0, y1, mat="TN_WallPaint", n=10):
    """Remplit les écoinçons supérieurs d'une ouverture pour la rendre cintrée."""
    r = w / 2
    left = [(0.0, h)] + arc_points(r, h - r, r, 180, 90, n)
    right = [(w, h)] + arc_points(r, h - r, r, 90, 0, n)
    mb.prism(left, y0, y1, mat)
    mb.prism(right, y0, y1, mat)


def d_handle(mb, p0, p1, mat, standoff=0.035, r=0.008, normal=(0, -1, 0), seg=10):
    """Poignée de tirage en D (tube rond cintré) entre deux points de fixation p0, p1 posés sur la
    surface, décollée de `standoff` vers `normal`, avec deux embases rondes."""
    a, b, n = Vector(p0), Vector(p1), Vector(normal).normalized()
    d = b - a
    L = d.length
    if L < 1e-4:
        return
    u = d / L
    k = min(standoff, L * 0.3)
    pts = [a, a + n * standoff * 0.55, a + n * standoff * 0.92 + u * k * 0.25, a + n * standoff + u * k,
           b + n * standoff - u * k, b + n * standoff * 0.92 - u * k * 0.25, b + n * standoff * 0.55, b]
    mb.sweep([tuple(p) for p in pts], r, mat, seg=seg)
    for p in (a, b):
        mb.cyl(tuple(p - n * 0.001), tuple(p + n * 0.006), r * 1.8, mat, seg=seg)


def latch(mb, x, z, y, mat, length=0.12, normal=(0, -1, 0)):
    """Loquet / verrou en applique : platine arrondie, pêne rond, bouton de manœuvre."""
    s = -1 if normal[1] < 0 else 1
    mb.rbox((x - length / 2, y, z - 0.022), (x + length / 2, y + s * 0.004, z + 0.022), mat, r=0.008)
    mb.cyl((x - length / 2 + 0.01, y + s * 0.012, z), (x + length / 2 + 0.03, y + s * 0.012, z), 0.0065, mat, seg=10)
    mb.sweep([(x, y + s * 0.012, z), (x, y + s * 0.03, z + 0.004), (x, y + s * 0.036, z + 0.02)], 0.004, mat, seg=8)
    mb.dome((x, y + s * 0.036, z + 0.02), 0.007, mat, normal=(0, 0, 1), h=0.006, seg=8, steps=2)
    for xx in (x - length / 2 + 0.012, x + length / 2 - 0.012):
        for zz in (z - 0.013, z + 0.013):
            mb.dome((xx, y + s * 0.004, zz), 0.003, mat, normal=normal, seg=6, steps=1)


def rim_lock(mb, x0, x1, z0, z1, y_in, y_out, mat, lever_dir=-1, lever_mat="TN_Metal_Galva"):
    """Serrure en applique : boîtier aux coins arrondis (y_in = face posée, y_out = face avant),
    barillet rond et béquille ronde cintrée sur la face avant."""
    mb.rbox((x0, y_in, z0), (x1, y_out, z1), mat, r=min(0.012, (x1 - x0) / 4))
    s = 1 if y_out > y_in else -1
    cx, cz = (x0 + x1) / 2, z0 + (z1 - z0) * 0.3
    mb.cyl((cx, y_out, cz), (cx, y_out + s * 0.006, cz), 0.011, lever_mat, seg=14)        # barillet
    mb.cyl((cx, y_out + s * 0.006, cz), (cx, y_out + s * 0.007, cz), 0.007, "TN_Metal_Dark", seg=10)
    hz = z0 + (z1 - z0) * 0.68
    mb.cyl((cx, y_out, hz), (cx, y_out + s * 0.03, hz), 0.0075, lever_mat, seg=10)
    yc = y_out + s * 0.03
    d = lever_dir
    mb.sweep([(cx, yc, hz), (cx + d * 0.03, yc + s * 0.002, hz), (cx + d * 0.08, yc - s * 0.004, hz - 0.003),
              (cx + d * 0.1, yc - s * 0.014, hz - 0.005)], 0.0085, lever_mat, seg=10, r_end=0.0075)


def rail_cap(mb, x0, x1, y, z0, z1, w, mat, seg=6):
    """Main courante à profil DEMI-ROND (fer forgé) le long de X : semelle plate de largeur w,
    dessus arrondi ; remplace un simple parallélépipède."""
    r = min(w / 2, z1 - z0)
    pts = [(y - w / 2, z0), (y + w / 2, z0)]
    for i in range(seg + 1):
        t = math.pi * i / seg
        pts.append((y + r * math.cos(t) * (w / 2) / r, z1 - r + r * math.sin(t)))
    mb.prism(pts, x0, x1, mat, plane="YZ")
