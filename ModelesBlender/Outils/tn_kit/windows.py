"""Fenêtres (phase 2) : pièces séparées, pivots réels, vitres indépendantes à 6 états.

Repère commun : pivot de l'asset = bas-gauche de l'ouverture, sur la face extérieure du mur
(y = 0), le mur s'étend vers +Y jusqu'à T = 0.25 m. L'asset se pose sur l'ancre d'ouverture du mur.

Pièces (selon le style) :
  Frame     dormant (fixe), pivot = pivot de l'asset
  Sill      appui (enduit / pierre), pivot = pivot de l'asset
  Sash_*    ouvrants : pivot sur le GOND (battant) ou au coin bas-gauche (coulissant)
  Glass_*   vitres, enfants de leur ouvrant (ou du dormant si fixes) : pivot au coin bas-gauche
  Handle    poignée, enfant de son ouvrant
  Bars / Grille / Trim / Infill  éléments fixes séparés (remplaçables)
  Interior  boîte de fond intérieure (M_Interior, UV 0-1), derrière le mur

Mouvements (propriété tn_motion des pivots, repère Blender, angles en degrés) :
  hinge : rotation autour de l'axe donné, de min à max (0 = fermé) ; + autour de Z = vers +Y (intérieur)
  slide : translation le long de l'axe, de min à max mètres (0 = fermé)
"""
from .core import MB, OPENINGS, T, arc_points, arch_infill
from .assembly import Assembly, add_assembly
from . import glazing

FY0, FY1 = 0.07, 0.13          # profondeur du dormant dans le tableau
INTERIOR_DEPTH = 1.0
ALU, PVC = "TN_Alu_Frame", "TN_Plastic_White"


# --------------------------------------------------------------------------- #
# Pièces de base
# --------------------------------------------------------------------------- #
GASKET = "TN_Plastic_Black"


def ring(mb, x0, z0, x1, z1, rects, bottom=True):
    """Cadre rectangulaire à PROFIL : chaque rectangle (ya, yb, ta, tb, mat) de la section (profondeur y,
    distance t depuis le bord extérieur du cadre) est tourné autour du jour. Montants pleine hauteur,
    traverses entre les montants (assemblage sans recouvrement)."""
    for ya, yb, ta, tb, mat in rects:
        zb = z0 + ta if bottom else z0
        mb.box((x0 + ta, ya, zb), (x0 + tb, yb, z1 - ta), mat)
        mb.box((x1 - tb, ya, zb), (x1 - ta, yb, z1 - ta), mat)
        mb.box((x0 + tb, ya, z1 - tb), (x1 - tb, yb, z1 - ta), mat)
        if bottom:
            mb.box((x0 + tb, ya, z0 + ta), (x1 - tb, yb, z0 + tb), mat)


def frame_geo(mb, w, h, fw=0.05, y0=FY0, y1=FY1, mat=ALU, bottom=True):
    """Dormant profilé : corps, rejingot extérieur et butée intérieure qui recouvrent le jeu de l'ouvrant,
    joint de battement noir."""
    lip = 0.004 if y1 - y0 < 0.07 else 0.007
    ring(mb, 0, 0, w, h, [(y0, y1, 0.0, fw - 0.003, mat),               # corps plein jusqu'au vantail : 3 mm de jeu, même si la feuillure saute à l'allègement
                          (y0 + 0.0015, y0 + lip, fw - 0.003, fw + 0.006, mat),
                          (y1 - lip, y1 - 0.0015, fw - 0.003, fw + 0.004, mat)], bottom)


def frame_boxes(w, h, fw=0.05, bottom=True):
    """Collision du dormant : quatre barres (le vide de l'ouverture reste libre)."""
    a, b = FY0 - 0.01, FY1 + 0.01
    boxes = [((0, a, h - fw), (w, b, h)), ((0, a, 0), (fw, b, h - fw)), ((w - fw, a, 0), (w, b, h - fw))]
    if bottom:
        boxes.append(((fw, a, 0), (w - fw, b, fw)))
    return lambda: boxes


def sash_geo(mb, x0, z0, x1, z1, y0, y1, fw, mat=ALU, glazed=True):
    """Ouvrant profilé : corps, butée de vitrage extérieure, parclose intérieure et joints EPDM noirs
    pincant la vitre (centrée dans l'épaisseur de l'ouvrant)."""
    if not glazed:
        ring(mb, x0, z0, x1, z1, [(y0, y1, 0.0, fw, mat)])
        return
    gy = (y0 + y1) / 2
    g0, g1 = gy - glazing.GLASS_T / 2 - 0.0005, gy + glazing.GLASS_T / 2 + 0.0005
    L = max(0.003, (g0 - y0) * 0.45)
    ring(mb, x0, z0, x1, z1, [(y0, y1, 0.0, 0.7 * fw, mat),
                              (y0, y0 + L, 0.7 * fw, fw + 0.002, mat),            # butée extérieure
                              (y1 - L, y1, 0.7 * fw, fw + 0.002, mat),            # parclose
                              (y0 + L, g0, 0.74 * fw, fw + 0.004, GASKET),        # joint extérieur
                              (g1, y1 - L, 0.74 * fw, fw + 0.004, GASKET)])       # joint intérieur


def add_glass(asm, name, x0, z0, x1, z1, y, parent):
    """Vitre dans le jour (x0..x1, z0..z1), engagée de BITE dans la feuillure, centrée."""
    w = round(x1 - x0 + 2 * glazing.BITE, 2)
    h = round(z1 - z0 + 2 * glazing.BITE, 2)
    gx = (x0 + x1) / 2 - w / 2
    gz = (z0 + z1) / 2 - h / 2
    asm.glass(name, gx, gz, w, h, y, parent)


def add_sash(asm, name, x0, z0, x1, z1, y0, y1, fw, pivot, motion, mat=ALU, glass=True, parent=None):
    mb = asm.part(name, pivot=pivot, parent=parent, motion=motion)
    sash_geo(mb, x0, z0, x1, z1, y0, y1, fw, mat)
    if glass:
        add_glass(asm, "Glass_" + name.split("_", 1)[1], x0 + fw, z0 + fw, x1 - fw, z1 - fw, (y0 + y1) / 2, name)
    return mb


def add_handle(asm, sash, x, z, y, mat="TN_Alu_Dark"):
    """Poignée de crémone : rosace, carré, béquille tournée vers le bas (fenêtre fermée)."""
    mb = asm.part("Handle" + sash[len("Sash"):], pivot=(x, y, z), parent=sash, collision=None)
    mb.rbox((x - 0.0125, y, z - 0.035), (x + 0.0125, y + 0.009, z + 0.035), mat, r=0.012, seg=2)  # rosace
    mb.cyl((x, y + 0.009, z + 0.012), (x, y + 0.03, z + 0.012), 0.009, mat, seg=8)       # carré / col
    mb.sweep([(x, y + 0.03, z + 0.02), (x, y + 0.031, z - 0.01), (x, y + 0.029, z - 0.06),
              (x, y + 0.024, z - 0.095), (x, y + 0.018, z - 0.108)], 0.0085, mat, seg=6, r_end=0.0095)  # béquille galbée


def add_sill(asm, w, mat="TN_Plaster_Trim"):
    """Appui en pente vers l'extérieur (écoulement), nez débordant, rejingot contre le dormant."""
    mb = asm.part("Sill")
    mb.prism([(FY0, 0.02), (-0.05, 0.004), (-0.05, -0.04), (FY0, -0.04)], -0.05, w + 0.05, mat, plane="YZ")
    mb.box((-0.06, -0.05, -0.045), (w + 0.06, -0.035, -0.035), mat)                     # larmier


def add_threshold(asm, w):
    mb = asm.part("Sill")
    mb.box((-0.03, -0.04, -0.02), (w + 0.03, FY1, 0.02), "TN_Stone")


def add_interior(asm, w, h, z0=-0.12, depth=INTERIOR_DEPTH):
    mb = asm.part("Interior", collision=None)
    mb.room(-0.12, w + 0.12, z0, h + 0.12, T, depth)


def add_frame(asm, w, h, fw=0.05, mat=ALU, bottom=True, y0=FY0, y1=FY1):
    mb = asm.part("Frame", collision=frame_boxes(w, h, fw, bottom))
    frame_geo(mb, w, h, fw, y0, y1, mat, bottom)
    return mb


# --------------------------------------------------------------------------- #
# Styles
# --------------------------------------------------------------------------- #
def casement(asm, w, h, n, mat=ALU, fw=0.05, sfw=0.045, sy=(0.08, 0.12), z_bottom=None, sill=True):
    """Battants à la française (1 ou 2 vantaux), ouverture vers l'intérieur."""
    if sill:
        add_sill(asm, w)
    fr = add_frame(asm, w, h, fw, mat, bottom=z_bottom is None)
    zb = fw if z_bottom is None else z_bottom
    y0, y1 = sy
    hm = "TN_Alu_Dark" if mat == ALU else mat
    for hx in ((fw,) if n == 1 else (fw, w - fw)):                       # paumelles (côté intérieur)
        for z in (zb + 0.12, h - fw - 0.2):
            fr.cyl((hx, y1 + 0.005, z), (hx, y1 + 0.005, z + 0.08), 0.0065, hm, seg=8)
    if n == 1:
        add_sash(asm, "Sash_L", fw, zb, w - fw, h - fw, y0, y1, sfw, pivot=(fw, y1, zb),
                 motion=dict(type="hinge", axis="Z", min=0, max=95), mat=mat)
        add_handle(asm, "Sash_L", w - fw - 0.05, (zb + h) / 2, y1)
    else:
        m = w / 2
        add_sash(asm, "Sash_L", fw, zb, m, h - fw, y0, y1, sfw, pivot=(fw, y1, zb),
                 motion=dict(type="hinge", axis="Z", min=0, max=95), mat=mat)
        add_sash(asm, "Sash_R", m, zb, w - fw, h - fw, y0, y1, sfw, pivot=(w - fw, y1, zb),
                 motion=dict(type="hinge", axis="Z", min=-95, max=0), mat=mat)
        add_handle(asm, "Sash_R", m + 0.04, (zb + h) / 2, y1)


def sliding(asm, w, h, n, z0=0.0, sill=True):
    """Coulissant aluminium à n vantaux sur deux rails alternés."""
    if sill:
        add_sill(asm, w)
    fw = 0.055
    fr = add_frame(asm, w, h, fw, bottom=z0 >= 0)
    if z0 >= 0:
        for yr in (0.0855, 0.1125):                                        # rails de roulement
            fr.box((fw, yr - 0.0015, fw - 0.004), (w - fw, yr + 0.0015, fw - 0.0005), ALU)
        for x in (0.22, w - 0.25):                                         # busettes d'évacuation
            fr.box((x, FY0 - 0.003, 0.008), (x + 0.03, FY0, 0.018), GASKET)
    ov = 0.05
    pw = (w - 2 * fw + (n - 1) * ov) / n
    for i in range(n):
        x0 = fw + i * (pw - ov)
        y0, y1 = ((0.075, 0.098) if i % 2 == 0 else (0.102, 0.125))
        name = f"Sash_{'LMR'[i] if n == 3 else 'LR'[i]}"
        add_sash(asm, name, x0, z0 + fw, x0 + pw, h - fw, y0, y1, 0.04, pivot=(x0, y0, z0 + fw),
                 motion=dict(type="slide", axis="X", min=round(fw - x0, 3), max=round(w - fw - x0 - pw, 3)))
        if i % 2 == 1:                                   # poignée côté intérieur, montant de rencontre
            add_handle(asm, name, x0 + 0.03, z0 + (h - z0) / 2, y1)


def st_casement_single(asm, w, h):
    casement(asm, w, h, 1)


def st_casement_double(asm, w, h):
    casement(asm, w, h, 2)


def st_sliding2(asm, w, h):
    sliding(asm, w, h, 2)


def st_sliding3(asm, w, h):
    sliding(asm, w, h, 3)


def st_transom(asm, w, h):
    """Grand fixe + impostes basculantes (oscillo vers l'intérieur)."""
    add_sill(asm, w)
    fw = 0.06
    zt = h - 0.38
    fr = add_frame(asm, w, h, fw)
    fr.box((fw, FY0, zt - 0.03), (w - fw, FY1, zt + 0.03), ALU)                   # traverse
    add_glass(asm, "Glass_Fixed", fw, fw, w - fw, zt - 0.03, (FY0 + FY1) / 2, "Frame")
    n = max(2, round(w / 0.8))
    pw = (w - 2 * fw) / n
    for i in range(n):
        x0 = fw + i * pw
        add_sash(asm, f"Sash_T{i + 1}", x0, zt + 0.03, x0 + pw, h - fw, 0.08, 0.12, 0.035,
                 pivot=(x0, 0.12, zt + 0.03), motion=dict(type="hinge", axis="X", min=0, max=25))


def st_barred(asm, w, h):
    """Battants + grille de barreaux extérieure (pièce séparée, remplaçable)."""
    casement(asm, w, h, 1 if w < 1.0 else 2)
    mb = asm.part("Bars")
    n = max(2, int(w / 0.12))
    sp = w / n
    for i in range(1, n):
        mb.box((i * sp - 0.008, 0.012, 0.0), (i * sp + 0.008, 0.028, h), "TN_Metal_Dark")
    for z in (0.12, h / 2, h - 0.12):
        mb.box((0.0, 0.008, z - 0.02), (w, 0.034, z + 0.02), "TN_Metal_Dark")


def st_jalousie(asm, w, h):
    """Fenêtre à lames de verre dépoli orientables (salle d'eau) : chaque lame pivote."""
    from mathutils import Matrix
    import math
    add_sill(asm, w)
    fr = add_frame(asm, w, h, 0.04)
    fr.box((0.04, 0.07, 0.04), (0.055, 0.13, h - 0.04), "TN_Alu_Dark")
    fr.box((w - 0.055, 0.07, 0.04), (w - 0.04, 0.13, h - 0.04), "TN_Alu_Dark")
    z, i = 0.09, 0
    while z < h - 0.06:
        mb = asm.part(f"Louvre_{i + 1:02d}", pivot=(0.055, 0.1, z), parent="Frame",
                      motion=dict(type="hinge", axis="X", min=-25, max=60))
        with mb.xf(Matrix.Translation((0, 0.1, z)) @ Matrix.Rotation(math.radians(-25), 4, "X")):
            mb.box((0.055, -0.045, -0.003), (w - 0.055, 0.045, 0.003), "TN_Glass_Frosted")
        z += 0.085
        i += 1


def st_arched(asm, w, h):
    """Battants sous un arc plein cintre : remplissage d'enduit + archivolte + clé (pièces fixes)."""
    casement(asm, w, h, 2)
    inf = asm.part("Infill", collision=None)
    arch_infill(inf, w, h, -0.001, FY0 - 0.002)
    tr = asm.part("Trim", collision=None)
    r = w / 2
    from .neuf import bandeau_arc
    bandeau_arc(tr, r, h - r, w, "Plein", 0.11, -0.040, 0.0, "TN_Plaster_Trim", n=20)
    for x in (-0.115, w - 0.005):                                          # l'archivolte repose sur deux petites impostes
        tr.box((x, -0.052, h - r - 0.055), (x + 0.12, 0.0, h - r), "TN_Plaster_Trim")
    tr.slab([(r - 0.050, h - 0.004), (r + 0.050, h - 0.004), (r + 0.074, h + 0.14), (r - 0.074, h + 0.14)], -0.068, 0.0, "TN_Stone_Cut")      # clé d'un seul bloc, en avant de l'arc
    return dict(overhang_x=0.11, overhang_top=0.14)


def st_lattice(asm, w, h):
    """Coulissant + grille décorative en losanges (pièce séparée)."""
    sliding(asm, w, h, 2)
    mb = asm.part("Grille")
    y = 0.022
    s = 0.28
    c = -h
    while c < w:
        z0, z1 = max(0.0, -c), min(h, w - c)
        if z1 - z0 > 0.02:
            mb.beam((z0 + c, y, z0), (z1 + c, y, z1), 0.014, 0.014, "TN_Metal_Dark")
        c += s
    c = 0.0
    while c < w + h:
        z0, z1 = max(0.0, c - w), min(h, c)
        if z1 - z0 > 0.02:
            mb.beam((c - z0, y, z0), (c - z1, y, z1), 0.014, 0.014, "TN_Metal_Dark")
        c += s
    for (a, b) in (((0, 0), (w, 0.03)), ((0, h - 0.03), (w, h)), ((0, 0), (0.03, h)), ((w - 0.03, 0), (w, h))):
        mb.box((a[0], 0.012, a[1]), (b[0], 0.032, b[1]), "TN_Metal_Dark")


def st_french_casement(asm, w, h):
    """Porte-fenêtre à deux battants : soubassement plein alu, vitrage au-dessus."""
    add_threshold(asm, w)
    fw = 0.05
    add_frame(asm, w, h, fw, bottom=False)
    m = w / 2
    for name, x0, x1, piv, mot in (("Sash_L", fw, m, (fw, 0.12, 0.02), dict(type="hinge", axis="Z", min=0, max=95)),
                                   ("Sash_R", m, w - fw, (w - fw, 0.12, 0.02), dict(type="hinge", axis="Z", min=-95, max=0))):
        mb = add_sash(asm, name, x0, 0.02, x1, h - fw, 0.08, 0.12, 0.05, pivot=piv, motion=mot, glass=False)
        mb.box((x0 + 0.05, 0.085, 0.07), (x1 - 0.05, 0.115, 0.45), ALU)            # soubassement plein
        mb.box((x0 + 0.05, 0.08, 0.45), (x1 - 0.05, 0.12, 0.5), ALU)               # traverse
        add_glass(asm, "Glass_" + name[5:], x0 + 0.05, 0.5, x1 - 0.05, h - fw - 0.05, 0.1, name)
    add_handle(asm, "Sash_R", m + 0.04, 1.05, 0.12)


def st_french_sliding(asm, w, h):
    add_threshold(asm, w)
    sliding(asm, w, h, 2, z0=-0.035, sill=False)


def st_pvc(asm, w, h):
    """Fenêtre PVC blanc oscillo-battante : profils épais, appui alu."""
    mb = asm.part("Sill")
    mb.box((-0.04, -0.06, -0.035), (w + 0.04, FY0, 0.0), ALU)
    mb.box((-0.04, -0.06, -0.05), (w + 0.04, -0.05, -0.035), ALU)
    casement(asm, w, h, 2 if w > 1.0 else 1, mat=PVC, fw=0.07, sfw=0.075, sy=(0.07, 0.135), sill=False)


STYLES = [
    # (nom, fonction, ouvertures, tags, états de vitre)
    ("CasementSingle", st_casement_single, ["WN", "WS"], ["casement", "aluminium"], glazing.STATES),
    ("CasementDouble", st_casement_double, ["WM", "WL"], ["casement", "aluminium"], glazing.STATES),
    ("Sliding2", st_sliding2, ["WM", "WL"], ["sliding", "aluminium"], glazing.STATES),
    ("Sliding3", st_sliding3, ["WXL", "WL"], ["sliding", "aluminium", "wide"], glazing.STATES),
    ("Transom", st_transom, ["WXL", "WL"], ["fixed", "transom", "wide"], glazing.STATES),
    ("Barred", st_barred, ["WS", "WN", "WM", "WL"], ["barred", "security", "ground_pref"], glazing.STATES),
    ("Jalousie", st_jalousie, ["WS", "WN"], ["louvre", "bathroom", "service"], ("Intact",)),
    ("Arched", st_arched, ["WN", "WM"], ["arched", "decorative", "traditional"], glazing.STATES),
    ("Lattice", st_lattice, ["WM", "WL"], ["grille", "decorative", "security"], glazing.STATES),
    ("FrenchCasement", st_french_casement, ["PF"], ["french_window", "casement"], glazing.STATES),
    ("FrenchSliding", st_french_sliding, ["PF"], ["french_window", "sliding"], glazing.STATES),
    ("PVCTiltTurn", st_pvc, ["WN", "WM", "WL"], ["pvc", "modern", "tilt_turn"], glazing.STATES),
]
PROTOTYPE = None          # ex. {("Sliding2", "WM")} pour ne construire qu'un sous-ensemble


def embed(mb, style, w, h):
    """Insère dans mb la version STATIQUE (vitres intactes, sans boîte intérieure) d'une fenêtre :
    pour les assets qui contiennent une fenêtre (édicules de toit)."""
    fn = next(s[1] for s in STYLES if s[0] == style)
    asm = Assembly()
    fn(asm, w, h)
    for name, a, k, M in asm.static_mb("Intact").ops:
        with mb.xf(M):
            getattr(mb, name)(*a, **k)


def _assemblies():
    for style, fn, oids, tags, states in STYLES:
        for oid in oids:
            if PROTOTYPE and (style, oid) not in PROTOTYPE:
                continue
            o = OPENINGS[oid]
            asm = Assembly()
            extra = fn(asm, o["w"], o["h"]) or {}
            add_interior(asm, o["w"], o["h"])
            meta = dict(style=style, opening=oid, w=o["w"], h=o["h"], **extra)
            yield style, oid, tags, states, asm, meta


def make_glass(kit, sizes):
    """Vitres WIN_Glass_<L>x<H>_Intact (posées, partagées par toutes les fenêtres, portes et vitrines)
    + pièces de rechange pour la casse WIN_Glass_<L>x<H>_<Cracked|Shattered>_<Impact> (déjà créées : ignorées)."""
    for w, h in sorted(sizes):
        if "WIN_" + glazing.glass_name(w, h, "Intact") in kit.objects:
            continue
        mb = MB()
        glazing.pane(mb, w, h, "Intact")
        kit.add("Glass", glazing.glass_name(w, h, "Intact"), mb, tags=["glass", "intact", "breakable"],
                meta=dict(w=w, h=h, thickness=glazing.GLASS_T, state="Intact", breakable=True,
                          glass="float 4 mm (annealed)", mass_kg=round(2500 * w * h * glazing.GLASS_T, 2),
                          pivot="bottom-left, mid-thickness"),
                subdir="Glass")


CASSEES = {"Tall": (0.45, 1.20), "Square": (0.70, 0.70), "Wide": (1.20, 0.60)}


def build_cassees(kit):
    """Vitres déjà abîmées des maisons délabrées : 3 formats, étirés par le moteur à la taille de la vitre
    remplacée (format le plus proche). Les tirs du joueur, eux, cassent la vitre par code."""
    for en, (w, h) in CASSEES.items():
        for nom, etat, imp in (("BrokenA", "Shattered", "C"), ("BrokenB", "Shattered", "UR"), ("Cracked", "Cracked", "LL")):
            mb = MB()
            glazing.pane(mb, w, h, etat, impact=imp)
            kit.add("Windows", f"Pane_{en}_{nom}", mb, tags=["glass", "ruin", "decor", "pane"],
                    meta=dict(w=w, h=h, ratio=round(w / h, 3), etirable=True, replaces="Glass_*", collision="none",
                              state="broken", standing="pauvre", pivot="bottom-left, mid-thickness"))


def build(kit):
    items = list(_assemblies())
    # 1) vitres : une par dimension et par état (partagées par toutes les fenêtres)
    make_glass(kit, {s for *_, asm, _m in items for s in asm.glass_sizes()})
    # 2) fenêtres : version interactive + version statique (cadre fusionné, vitres séparées)
    for style, oid, tags, states, asm, meta in items:
        meta = dict(meta, glass=[list(s) for s in asm.glass_sizes()])
        add_assembly(kit, "Windows", f"{style}_{oid}", asm, tags=tags + [f"opening_{oid}"], meta=meta)
