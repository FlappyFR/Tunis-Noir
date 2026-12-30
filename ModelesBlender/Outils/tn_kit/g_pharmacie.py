"""La pharmacie : comptoir, rayons, colonne à tiroirs, réfrigérateur, médicaments (docs/OBJETS_INTERACTIFS.md).

Ce qui s'ouvre ou se prend est une pièce à part, dessinée autour de son pivot. L'avant est vers -y. Aucune marque, aucun texte.
"""
import math

from .aides import rnd_de
from .neuf import Atelier, ancre

W, N, GR, AL, BO = "TN_Plastic_White", "TN_Plastic_Black", "TN_Plastic_Grey", "TN_Alu_Coffre", "TN_Wood"
COUL = ("TN_Plastic_Blue", "TN_Plastic_Red", "TN_Plastic_Green", "TN_Plastic_Orange", "TN_Plastic_Yellow", GR)


def boite(mb, x, y, z, w, d, h, c, style=0):
    """Une boîte de médicament : carton blanc, bande de couleur. y = face avant."""
    mb.box((x, y, z), (x + w, y + d, z + h), W)
    e = 0.0010
    if style == 0:
        mb.box((x - e, y - e, z), (x + w * 0.24, y + d + e, z + h + e), c)
    elif style == 1:
        mb.box((x - e, y - e, z + h * 0.62), (x + w + e, y + d + e, z + h * 0.86), c)
    elif style == 2:
        mb.box((x - e, y - e, z - 0), (x + w + e, y + d + e, z + h * 0.34), c)
    else:
        mb.box((x + w * 0.62, y - e, z + h * 0.2), (x + w * 0.9, y, z + h * 0.8), c)


def flacon(mb, x, y, z, r, h, corps, bouchon=W, etiquette=True, seg=14):
    with mb.at(x, y, z):
        mb.lathe([(r * 0.92, 0), (r, h * 0.03), (r, h * 0.66), (r * 0.86, h * 0.75), (r * 0.42, h * 0.82), (r * 0.42, h * 0.86)], corps, seg=seg)
        mb.lathe([(r * 0.50, h * 0.85), (r * 0.52, h * 0.87), (r * 0.52, h * 0.99), (r * 0.48, h)], bouchon, seg=seg)
        if etiquette:
            mb.lathe([(r + 0.0009, h * 0.14), (r + 0.0009, h * 0.58)], W, seg=seg, cap0=False, cap1=False)


def rangee(mb, larg, prof, haut, graine):
    """Une rangée de produits, serrés par groupes identiques comme en vraie pharmacie. Pivot : avant gauche, dessous."""
    r = rnd_de("pharma" + graine)
    x = 0.004
    while x < larg - 0.05:
        c, st = r.choice(COUL), r.randrange(4)
        if r.random() < 0.24:
            q, h = r.uniform(0.017, 0.026), min(haut, r.uniform(0.09, 0.15))
            for _ in range(r.randint(2, 4)):
                if x + 2 * q > larg:
                    break
                flacon(mb, x + q, 0.03 + q + r.uniform(0, 0.008), 0, q, h, r.choice((W, "TN_Plastic_Brown", W)), c, seg=10)
                x += 2 * q + 0.003
            continue
        w, h, d = r.uniform(0.045, 0.095), r.uniform(0.035, min(0.12, haut * 0.8)), min(prof, r.uniform(0.09, 0.16))
        pile = max(1, min(4, int(haut * r.uniform(0.5, 0.95) / h)))
        for _ in range(r.randint(1, 3)):
            if x + w > larg:
                break
            y = 0.012 + r.uniform(0, 0.012)
            for k in range(pile - (r.random() < 0.35 and pile > 1)):
                boite(mb, x + r.uniform(-0.001, 0.001), y + r.uniform(-0.003, 0.003), k * (h + 0.0004), w, d, h, c, st)
            x += w + r.uniform(0.002, 0.006)
        x += r.uniform(0.0, 0.012)


RW, RD, RH = 1.0, 0.34, 2.20
NIV = [0.12 + i * 0.29 for i in range(7)]


def rayon(mb, plein=False):
    """Rayonnage de pharmacie. Pivot : sol, milieu du dos."""
    x, e = RW / 2, 0.018
    for s in (-1, 1):
        mb.box((s * x, -RD, 0), (s * (x - e), 0, RH), W)
    mb.box((-x + e, -0.008, 0.08), (x - e, -0.002, RH - 0.03), GR)
    mb.box((-x + e, -RD + 0.03, 0), (x - e, -RD + 0.045, 0.085), N)            # plinthe en retrait
    mb.box((-x + e, -RD, RH - 0.03), (x - e, 0, RH), W)
    for i, z in enumerate(NIV):
        p = RD if i < 2 else RD - 0.04
        mb.box((-x + e, -p, z - 0.018), (x - e, -0.008, z), W)
        mb.box((-x + e, -p - 0.004, z - 0.026), (x - e, -p, z + 0.010), AL)    # porte-étiquettes
        mb.box((-x + e + 0.01, -p - 0.0045, z - 0.020), (x - e - 0.01, -p - 0.0038, z + 0.004), W)
        if plein:
            with mb.at(-x + e + 0.004, -p + 0.006, z):
                rangee(mb, RW - 2 * e - 0.01, 0.2, 0.22, "ABC"[i % 3] + str(i))
    mb.box((-x + e, -RD + 0.03, RH - 0.042), (x - e, -RD + 0.055, RH - 0.03), "TN_Light_Emissive")
    return [ancre(f"Point_Rangee_{i + 1}", "socket", (-x + e + 0.004, -(RD if i < 2 else RD - 0.04) + 0.006, z)) for i, z in enumerate(NIV)]


KW, KD, KH = 1.80, 0.60, 1.05


def comptoir(mb):
    """Pivot : sol, au centre. Le client est vers -y, le pharmacien vers +y : rangements ouverts de son côté."""
    x, y, e = KW / 2, KD / 2, 0.025
    mb.box((-x + 0.05, -y + 0.06, 0), (x - 0.05, y - 0.06, 0.09), N)
    mb.rbox((-x, -y, 0.09), (x, -y + e, 0.80), W, r=0.006)
    mb.box((-x + 0.02, -y + 0.004, 0.80), (x - 0.02, -y + e, 0.812), N)        # joint creux sous le bandeau
    mb.rbox((-x, -y - 0.004, 0.812), (x, -y + e, KH - 0.035), BO, r=0.004)
    for s in (-1, 1):
        mb.box((s * x, -y + e, 0.09), (s * (x - e), y, KH - 0.035), W)
    mb.box((-x + e, -y + e, 0.09), (x - e, y - 0.02, 0.112), W)
    for u in (-0.30, 0.30):
        mb.box((u - 0.01, -y + e, 0.112), (u + 0.01, y - 0.02, KH - 0.035), W)
    for a, b in ((-x + e, -0.31), (-0.29, 0.29), (0.31, x - e)):
        mb.box((a, -y + e, 0.52), (b, y - 0.03, 0.538), W)
    mb.rbox((-x - 0.02, -y - 0.03, KH - 0.035), (x + 0.02, y + 0.02, KH), BO, r=0.008, plane="YZ")
    mb.rbox((-0.34, -y - 0.16, 0.74), (0.34, -y, 0.765), BO, r=0.006, plane="YZ")      # tablette pour poser son sac
    for u in (-0.26, 0.26):
        mb.box((u - 0.012, -y - 0.12, 0.70), (u + 0.012, -y, 0.74), AL)
    return [ancre("Point_Caisse", "socket", (0.55, 0.02, KH), 180), ancre("Point_Vendeur", "socket", (0, y + 0.45, 0)), ancre("Point_Client", "socket", (0, -y - 0.55, 0)), ancre("Point_Alarme", "socket", (0.2, y - 0.05, KH - 0.04))]


TW, TD, TH, TN = 0.52, 0.72, 2.10, 14                                          # colonne à tiroirs


def colonne(mb):
    """La grande colonne à tiroirs derrière le comptoir, vide. Pivot : sol, au milieu de l'avant ; elle s'enfonce vers +y."""
    x, e = TW / 2, 0.018
    for s in (-1, 1):
        mb.box((s * x, 0, 0), (s * (x - e), TD, TH), W)
    mb.box((-x + e, TD - e, 0), (x - e, TD, TH), W)
    mb.box((-x + e, 0, TH - 0.03), (x - e, TD - e, TH), W)
    mb.box((-x + e, 0.03, 0), (x - e, TD - e, 0.09), N)
    p = (TH - 0.03 - 0.10) / TN
    for i in range(TN):
        for s in (-1, 1):
            mb.box((s * (x - e), 0.02, 0.10 + i * p + 0.05), (s * (x - e - 0.010), TD - 0.04, 0.10 + i * p + 0.058), AL)
    return [ancre(f"Point_Tiroir_{i + 1}", "socket", (0, 0, round(0.10 + i * p, 4))) for i in range(TN)]


def tiroir(mb, garni=False):
    """Pivot : bas de la façade, au centre. Il glisse vers -y, de 60 cm."""
    x, h, p = TW / 2 - 0.003, (TH - 0.13) / TN - 0.004, 0.64
    mb.rbox((-x, -0.018, 0.002), (x, 0, h), W, r=0.003)
    mb.rbox((-0.09, -0.040, h - 0.046), (0.09, -0.018, h - 0.036), AL, r=0.004, plane="XY")
    mb.box((-0.075, -0.0186, 0.024), (0.075, -0.0178, 0.062), W)
    q = x - 0.030
    mb.box((-q, 0, 0.010), (q, p, 0.0125), GR)
    for s in (-1, 1):
        mb.box((s * q, 0, 0.0125), (s * (q - 0.003), p, 0.085), GR)
    mb.box((-q, p - 0.003, 0.0125), (q, p, 0.085), GR)
    for i in range(1, 4):
        mb.box((-q + 0.003, i * p / 4, 0.0125), (q - 0.003, i * p / 4 + 0.0025, 0.070), GR)
    if garni:
        r = rnd_de("tiroir")
        for i in range(4):
            u = -q + 0.006
            while u < q - 0.05:
                w, c = r.uniform(0.022, 0.05), r.choice(COUL)
                if u + w > q - 0.004:
                    break
                boite(mb, u, i * p / 4 + 0.008, 0.0126, w, r.uniform(0.10, 0.14), r.uniform(0.055, 0.085), c, 1)
                u += w + 0.002
    return [ancre("Point_Contenu", "socket", (0, p / 2, 0.0125)), ancre("Point_Glisse", "socket", (0, -0.60, 0))]


FW, FD, FH = 0.62, 0.62, 1.88                                                  # réfrigérateur


def frigo(mb):
    """Pivot : sol, au centre. Creux, clayettes de fil, moteur en bas."""
    x, y, e, b = FW / 2, FD / 2, 0.045, 0.24
    for s in (-1, 1):
        for t in (-1, 1):
            mb.cyl((s * (x - 0.06), t * (y - 0.07), 0), (s * (x - 0.06), t * (y - 0.07), 0.05), 0.018, N, seg=10)
        mb.box((s * x, -y, 0.05), (s * (x - e), y, FH), W)
    mb.box((-x + e, y - e, 0.05), (x - e, y, FH), W)
    mb.box((-x + e, -y, b - 0.03), (x - e, y - e, b), W)
    mb.box((-x + e, -y, FH - 0.13), (x - e, y - e, FH), W)
    mb.box((-x + e, -y + 0.01, 0.05), (x - e, -y + 0.02, b - 0.03), GR)
    for i in range(7):
        mb.box((-x + 0.09, -y + 0.004, 0.072 + i * 0.019), (x - 0.09, -y + 0.010, 0.080 + i * 0.019), N)
    mb.box((-0.10, -y - 0.001, FH - 0.088), (0.10, -y, FH - 0.048), "TN_Screen_Off")      # thermomètre
    for i in range(5):
        z = b + 0.10 + i * 0.27
        for v in (-y + 0.05, -0.02, y - e - 0.02):
            mb.rod((-x + e, v, z), (x - e, v, z), 0.006, mat=AL)
        for k in range(13):
            u = -x + e + 0.02 + k * (FW - 2 * e - 0.04) / 12
            mb.rod((u, -y + 0.05, z + 0.005), (u, y - e - 0.02, z + 0.005), 0.0035, mat=AL)
    mb.box((-x + e + 0.03, -y + 0.05, FH - 0.142), (x - e - 0.03, -y + 0.09, FH - 0.13), "TN_Light_Emissive")
    return [ancre("Point_Porte", "hinge", (-x, -y, b - 0.03))] + [ancre(f"Point_Clayette_{i + 1}", "socket", (0, 0, b + 0.107 + i * 0.27)) for i in range(5)]


def frigo_porte(mb):
    """Pivot : la charnière, en bas à gauche. La porte s'ouvre vers -y."""
    w, h, c = FW, FH - 0.13 - 0.21 + 0.03, 0.055
    for a, b in (((0, 0), (c, h)), ((w - c, 0), (w, h)), ((c, 0), (w - c, c)), ((c, h - c), (w - c, h))):
        mb.box((a[0], -0.045, a[1]), (b[0], -0.008, b[1]), W)
        mb.box((a[0] + 0.012, -0.008, a[1] + 0.012), (b[0] - 0.012, 0, b[1] - 0.012), N)      # joint souple
    mb.box((c - 0.006, -0.030, c - 0.006), (w - c + 0.006, -0.022, h - c + 0.006), "TN_Glass")
    mb.rbox((w - 0.040, -0.082, h * 0.40), (w - 0.018, -0.070, h * 0.68), AL, r=0.008)
    for z in (h * 0.42, h * 0.66):
        mb.cyl((w - 0.029, -0.072, z), (w - 0.029, -0.044, z), 0.006, AL, seg=10)
    return [ancre("Point_Main", "socket", (w - 0.029, -0.076, h * 0.54))]


def plaquette(mb):
    mb.rbox((-0.030, -0.045, 0), (0.030, 0.045, 0.0006), AL, r=0.004, plane="XY")
    for i in range(2):
        for j in range(5):
            mb.dome((-0.014 + i * 0.028, -0.034 + j * 0.017, 0.0006), 0.0062, W, normal=(0, 0, 1), h=0.0045, seg=12, steps=2)


def tensiometre(mb):
    """Pivot : dessous, au centre."""
    mb.prism([(0.055, 0), (-0.055, 0), (-0.058, 0.018), (0.040, 0.062), (0.055, 0.056)], -0.07, 0.07, W, plane="YZ")
    with mb.at(0, -0.058, 0.018, rx=math.degrees(math.atan2(0.044, 0.098))):
        mb.rbox((-0.058, 0.026, 0), (0.030, 0.096, 0.0012), N, r=0.005, plane="XY")
        mb.box((-0.052, 0.032, 0.0012), (0.024, 0.090, 0.0018), "TN_Screen_Off")
        mb.lathe([(0.013, 0), (0.013, 0.003), (0.011, 0.0045), (0, 0.0048)], "TN_Plastic_Blue", seg=18)
        with mb.at(0.050, 0.055, 0):
            mb.lathe([(0.009, 0), (0.009, 0.003), (0, 0.0042)], GR, seg=14)
    mb.sweep([(-0.066, 0.02, 0.012), (-0.10, 0.03, 0.008), (-0.13, -0.01, 0.004), (-0.17, -0.02, 0.004), (-0.20, 0.02, 0.012), (-0.215, 0.03, 0.03)], 0.0035, N, seg=8)
    n = 20
    mb.grid([[(-0.27 + (0.050 + 0.002 * i / n) * math.cos(6.6 * i / n), v, 0.054 + (0.050 + 0.002 * i / n) * math.sin(6.6 * i / n)) for v in (-0.065, 0.0, 0.065)] for i in range(n + 1)], "TN_Fabric_Blue", thick=0.005)      # brassard


def build(kit):
    a = Atelier(kit, "Items", etages="rdc", placement="shop")
    t = ["pharmacie"]
    a("Pharmacy_Counter_W180", comptoir, t + ["masonry"])
    a("Pharmacy_Shelf_Empty", rayon, t + ["interactif", "ecrasable"])
    a("Pharmacy_Shelf_Full", lambda mb: rayon(mb, True), t + ["ecrasable"])
    for g in "ABC":
        a(f"Pharmacy_Row_{g}", lambda mb, g=g: rangee(mb, 0.95, 0.2, 0.22, "R" + g), t + ["interactif", "ramassable"], collision="none")
    a("Pharmacy_DrawerColumn", colonne, t + ["interactif"])
    a("Pharmacy_Drawer_Empty", tiroir, t + ["interactif", "glisse"])
    a("Pharmacy_Drawer_Full", lambda mb: tiroir(mb, True), t + ["interactif", "glisse"])
    a("Pharmacy_Fridge_Body", frigo, t + ["interactif", "cabossable"])
    a("Pharmacy_Fridge_Door", frigo_porte, t + ["interactif", "cabossable"])
    m = t + ["interactif", "medicament", "ramassable"]
    for i, (en, c, d) in enumerate((("Blue", COUL[0], (0.075, 0.022, 0.045)), ("Red", COUL[1], (0.060, 0.030, 0.090)), ("Green", COUL[2], (0.110, 0.025, 0.055)), ("Orange", COUL[3], (0.050, 0.050, 0.100)))):
        a(f"Medicine_Box_{en}", lambda mb, i=i, c=c, d=d: boite(mb, -d[0] / 2, -d[1] / 2, 0, *d, c, i), m, collision="none")
    a("Medicine_Blister", plaquette, m, collision="none")
    a("Medicine_Syrup", lambda mb: flacon(mb, 0, 0, 0, 0.031, 0.155, "TN_Plastic_Brown", seg=24), m, collision="none")
    a("Medicine_PillJar", lambda mb: flacon(mb, 0, 0, 0, 0.024, 0.085, "TN_Plastic_Orange", seg=22), m, collision="none")
    a("Medicine_BloodPressure", tensiometre, m, collision="none")
