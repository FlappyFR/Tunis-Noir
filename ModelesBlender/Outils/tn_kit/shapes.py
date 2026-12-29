"""Phase 3 — gabarits de bâtiments (BuildingShapes).

Un gabarit est un VOLUME nu : ni fenêtres, ni portes, ni décor. Il sert de base de silhouette
pour un immeuble résidentiel tunisien, sur laquelle on posera ensuite les modules de façade.

Construction : le volume est l'union de blocs (rectangles au sol x étages). L'espace est découpé
en cellules par une grille commune (bords des blocs en X/Y, niveaux d'étage et coupe d'humidité
en Z). Chaque cellule pleine est une boîte ; le nettoyage de MB.to_mesh supprime les faces
dos à dos entre cellules voisines : il ne reste que l'enveloppe extérieure, fermée, sans
T-jonction (toutes les faces partagent la même grille).

Repère : pivot au coin avant-gauche du pied du bâtiment (0, 0, 0). La rue est du côté -Y :
la façade principale est dans le plan y = 0 (sauf retraits), le bâtiment s'étend vers +Y.
Toutes les dimensions sont des multiples de 0.5 m (trame des modules de mur) et les hauteurs
des multiples de 3 m (hauteur d'étage core.H).
"""
from .core import H, MB, DAMP_CUT, cm

MAT = "TN_Concrete"            # slot neutre du gros œuvre : M_Concrete
GRID = 0.5


def _blk(x0, x1, y0, y1, f0, f1):
    """Bloc : x0..x1, y0..y1 (m), étages f0..f1-1 (0 = rez-de-chaussée)."""
    for v in (x0, x1, y0, y1):
        if abs(v / GRID - round(v / GRID)) > 1e-6:
            raise ValueError(f"cote hors trame 0.5 m : {v}")
    return (x0, x1, y0, y1, f0, f1)


# --------------------------------------------------------------------------- #
# Catalogue des gabarits                                                       #
# (nom, blocs, description, tags)                                              #
# --------------------------------------------------------------------------- #
SHAPES = [
    ("NarrowRect", [_blk(0, 6, 0, 15, 0, 4)],
     "Immeuble étroit sur parcelle en lanière : 6 m de façade, 15 m de profondeur, R+3.",
     ["narrow", "rect"]),
    ("WideRect", [_blk(0, 18, 0, 10, 0, 4)],
     "Immeuble large et peu profond : 18 m de façade (6 travées de 3 m), R+3.",
     ["wide", "rect"]),
    ("Deep", [_blk(0, 7.5, 0, 24, 0, 3)],
     "Immeuble très profond : 7.5 m de façade pour 24 m de profondeur, R+2.",
     ["deep", "rect"]),
    ("RecessedFront", [_blk(0, 3, 0, 14, 0, 4), _blk(3, 9, 1.5, 14, 0, 4), _blk(9, 12, 0, 14, 0, 4)],
     "Façade en retrait : la partie centrale (6 m) est reculée de 1.5 m sur toute la hauteur.",
     ["recessed"]),
    ("ProjectingFront", [_blk(0, 12, 1, 12, 0, 1), _blk(0, 12, 0, 12, 1, 4)],
     "Façade en avancée : les étages débordent de 1 m sur le rez-de-chaussée (encorbellement).",
     ["projecting", "overhang"]),
    ("LShape", [_blk(0, 15, 0, 7.5, 0, 4), _blk(0, 7.5, 7.5, 15, 0, 4)],
     "Plan en L : deux ailes de 7.5 m d'épaisseur, cour ouverte à l'arrière droite.",
     ["l_shape", "courtyard"]),
    ("UShape", [_blk(0, 15, 0, 6, 0, 3), _blk(0, 4.5, 6, 15, 0, 3), _blk(10.5, 15, 6, 15, 0, 3)],
     "Plan en U : patio arrière de 6 m x 9 m entre deux ailes, R+2.",
     ["u_shape", "courtyard"]),
    ("OffsetVolumes", [_blk(0, 9, 0, 12, 0, 4), _blk(9, 15, 2, 14, 0, 3)],
     "Volumes décalés : un bloc principal R+3 et un bloc latéral R+2 reculé de 2 m.",
     ["offset"]),
    ("SetbackTop", [_blk(0, 12, 0, 12, 0, 3), _blk(1.5, 10.5, 3, 12, 3, 4)],
     "Dernier étage en retrait : terrasse de 3 m en façade et de 1.5 m sur les côtés.",
     ["setback", "terrace"]),
    ("TerraceSmallTop", [_blk(0, 12, 0, 14, 0, 4), _blk(6, 12, 9, 14, 4, 5)],
     "Grande terrasse sur le toit avec une petite pièce à l'arrière (6 m x 5 m).",
     ["terrace", "roof_room"]),
    ("SteppedDepth", [_blk(0, 4.5, 0, 15, 0, 4), _blk(4.5, 9, 1.5, 15, 0, 4), _blk(9, 13.5, 3, 15, 0, 4)],
     "Plusieurs niveaux de profondeur : la façade recule de 1.5 m à chaque travée de 4.5 m.",
     ["stepped", "depth_levels"]),
    ("TerracedBack", [_blk(0, 10.5, 0, 16, 0, 2), _blk(0, 10.5, 0, 12, 2, 3), _blk(0, 10.5, 0, 8, 3, 4)],
     "Gradins arrière : chaque étage supérieur recule de 4 m côté jardin (terrasses étagées).",
     ["stepped", "terrace"]),
    ("TallNarrow", [_blk(0, 6, 0, 10, 0, 6)],
     "Proportions : immeuble haut et étroit, 6 m x 10 m, R+5.",
     ["narrow", "tall", "proportion"]),
    ("SquareLow", [_blk(0, 10.5, 0, 10.5, 0, 2)],
     "Proportions : maison carrée basse, 10.5 m x 10.5 m, R+1.",
     ["square", "low", "proportion"]),
    ("LongShallow", [_blk(0, 21, 0, 6, 0, 3)],
     "Proportions : barre longue et mince, 21 m x 6 m, R+2.",
     ["long", "shallow", "proportion"]),
]


# --------------------------------------------------------------------------- #
# Grille de cellules                                                           #
# --------------------------------------------------------------------------- #
class Cells:
    def __init__(self, blocks):
        self.blocks = blocks
        xs, ys, zs = {0.0}, {0.0}, {0.0, DAMP_CUT}
        for x0, x1, y0, y1, f0, f1 in blocks:
            xs |= {x0, x1}
            ys |= {y0, y1}
            zs |= {f * H for f in range(f0, f1 + 1)}
        self.xs, self.ys, self.zs = sorted(xs), sorted(ys), sorted(zs)
        nx, ny, nz = len(self.xs) - 1, len(self.ys) - 1, len(self.zs) - 1
        self.n = (nx, ny, nz)
        self.solid = set()
        for i in range(nx):
            for j in range(ny):
                for k in range(nz):
                    cx = (self.xs[i] + self.xs[i + 1]) / 2
                    cy = (self.ys[j] + self.ys[j + 1]) / 2
                    cz = (self.zs[k] + self.zs[k + 1]) / 2
                    if any(x0 < cx < x1 and y0 < cy < y1 and f0 * H < cz < f1 * H
                           for x0, x1, y0, y1, f0, f1 in blocks):
                        self.solid.add((i, j, k))

    def lo_hi(self, i, j, k):
        return ((self.xs[i], self.ys[j], self.zs[k]), (self.xs[i + 1], self.ys[j + 1], self.zs[k + 1]))

    def boxes(self):
        """Décomposition gloutonne des cellules pleines en grandes boîtes (collisions convexes)."""
        left = set(self.solid)
        out = []
        for c in sorted(self.solid, key=lambda c: (c[2], c[1], c[0])):
            if c not in left:
                continue
            i, j, k = c
            i1 = i
            while (i1 + 1, j, k) in left:
                i1 += 1
            j1 = j
            while all((a, j1 + 1, k) in left for a in range(i, i1 + 1)):
                j1 += 1
            k1 = k
            while all((a, b, k1 + 1) in left for a in range(i, i1 + 1) for b in range(j, j1 + 1)):
                k1 += 1
            for a in range(i, i1 + 1):
                for b in range(j, j1 + 1):
                    for d in range(k, k1 + 1):
                        left.discard((a, b, d))
            out.append(((self.xs[i], self.ys[j], self.zs[k]), (self.xs[i1 + 1], self.ys[j1 + 1], self.zs[k1 + 1])))
        return out

    def merge_boxes(self, boxes):
        """Fusionne les boîtes empilées de même emprise (la coupe d'humidité n'a pas à couper les collisions)."""
        changed = True
        boxes = [list(map(list, b)) for b in boxes]
        while changed:
            changed = False
            for a in boxes:
                for b in boxes:
                    if a is b:
                        continue
                    if a[0][:2] == b[0][:2] and a[1][:2] == b[1][:2] and abs(a[1][2] - b[0][2]) < 1e-6:
                        a[1][2] = b[1][2]
                        boxes.remove(b)
                        changed = True
                        break
                if changed:
                    break
        return [(tuple(a[0]), tuple(a[1])) for a in boxes]

    # -- surfaces exposées (méta-données pour poser les modules) -------------- #
    def _exposed(self):
        """Faces extérieures : (axe, signe, coord du plan, cellule)."""
        out = []
        dirs = [(0, -1), (0, 1), (1, -1), (1, 1), (2, 1)]
        for c in self.solid:
            for ax, s in dirs:
                nb = list(c)
                nb[ax] += s
                if tuple(nb) in self.solid:
                    continue
                coords = (self.xs, self.ys, self.zs)[ax]
                plane = coords[c[ax] + (1 if s > 0 else 0)]
                out.append((ax, s, plane, c))
        return out

    def facades_and_roofs(self):
        groups = {}
        for ax, s, plane, c in self._exposed():
            groups.setdefault((ax, s, round(plane, 4)), []).append(c)
        facades, roofs = [], []
        names = {(1, -1): "Front", (1, 1): "Back", (0, -1): "Left", (0, 1): "Right"}
        for (ax, s, plane), cells in sorted(groups.items()):
            # composantes connexes dans le plan
            cells = set(cells)
            other = [a for a in range(3) if a != ax]
            while cells:
                stack = [cells.pop()]
                comp = list(stack)
                while stack:
                    c = stack.pop()
                    for o in other:
                        for d in (-1, 1):
                            nb = list(c)
                            nb[o] += d
                            nb = tuple(nb)
                            if nb in cells:
                                cells.remove(nb)
                                stack.append(nb)
                                comp.append(nb)
                lo = [min(self.lo_hi(*c)[0][a] for c in comp) for a in range(3)]
                hi = [max(self.lo_hi(*c)[1][a] for c in comp) for a in range(3)]
                if ax == 2:
                    roofs.append(dict(z=plane, min=[lo[0], lo[1]], max=[hi[0], hi[1]],
                                      area=round(sum((self.lo_hi(*c)[1][0] - self.lo_hi(*c)[0][0]) *
                                                     (self.lo_hi(*c)[1][1] - self.lo_hi(*c)[0][1]) for c in comp), 3)))
                else:
                    u = 0 if ax == 1 else 1
                    facades.append(dict(side=names[(ax, s)], plane=plane, axis="XYZ"[ax],
                                        u_min=lo[u], u_max=hi[u], z_min=lo[2], z_max=hi[2],
                                        width=round(hi[u] - lo[u], 3), floors=round((hi[2] - lo[2]) / H, 3)))
        for i, f in enumerate(sorted(facades, key=lambda f: (f["side"], f["plane"], f["u_min"], f["z_min"]))):
            f["name"] = f"{f['side']}_{i:02d}"
        facades.sort(key=lambda f: f["name"])
        roofs.sort(key=lambda r: (-r["z"], r["min"]))
        for i, r in enumerate(roofs):
            r["name"] = f"Roof_{i:02d}"
        return facades, roofs


def shape_mb(cells):
    """Enveloppe : seules les faces des cellules pleines bordées par le vide sont émises."""
    quads = []
    for c in sorted(cells.solid):
        (x0, y0, z0), (x1, y1, z1) = cells.lo_hi(*c)
        i, j, k = c
        sides = {
            (0, -1): [(x0, y1, z0), (x0, y0, z0), (x0, y0, z1), (x0, y1, z1)],
            (0, 1): [(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)],
            (1, -1): [(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)],
            (1, 1): [(x1, y1, z0), (x0, y1, z0), (x0, y1, z1), (x1, y1, z1)],
            (2, -1): [(x0, y0, z0), (x0, y1, z0), (x1, y1, z0), (x1, y0, z0)],
            (2, 1): [(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)],
        }
        for (ax, s), q in sides.items():
            nb = [i, j, k]
            nb[ax] += s
            if tuple(nb) not in cells.solid:
                quads.append(q)
    mb = MB()
    mb.quads(quads, MAT)
    return mb


def shape_name(variant, cells):
    W = cells.xs[-1] - cells.xs[0]
    D = cells.ys[-1] - cells.ys[0]
    floors = max(f1 for *_, f1 in cells.blocks)
    return f"{variant}_W{cm(W)}_D{cm(D)}_F{floors}"


def build(kit):
    for variant, blocks, desc, tags in SHAPES:
        cells = Cells(blocks)
        mb = shape_mb(cells)
        facades, roofs = cells.facades_and_roofs()
        floors = max(f1 for *_, f1 in blocks)
        boxes = cells.merge_boxes(cells.boxes())
        anchors = [dict(name=f"Floor_{f:02d}", type="floor_level", pos=(0.0, 0.0, f * H),
                        props=dict(floor=f)) for f in range(floors + 1)]
        anchors += [dict(name=r["name"], type="roof_terrace",
                         pos=((r["min"][0] + r["max"][0]) / 2, (r["min"][1] + r["max"][1]) / 2, r["z"]),
                         props=dict(size_x=r["max"][0] - r["min"][0], size_y=r["max"][1] - r["min"][1]))
                    for r in roofs]
        meta = dict(description=desc, floors=floors, floor_height=H, grid=GRID,
                    footprint=[cells.xs[-1], cells.ys[-1]],
                    blocks=[dict(x=[b[0], b[1]], y=[b[2], b[3]], floors=[b[4], b[5]]) for b in blocks],
                    facades=facades, roofs=roofs,
                    collision_boxes=[[list(a), list(b)] for a, b in boxes])
        kit.add("BuildingShapes", shape_name(variant, cells), mb,
                tags=["building_shape", "template", "ground"] + tags, meta=meta, anchors=anchors)
