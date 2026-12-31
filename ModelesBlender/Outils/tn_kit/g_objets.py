"""Objets qu'on utilise dans le jeu : ils s'ouvrent, se vident, se prennent (docs/OBJETS_INTERACTIFS.md).

Chaque partie mobile est une pièce à part, dessinée autour de son propre pivot. Une pièce « Closed » d'un seul bloc sert au décor.
L'avant est vers -y. Rien n'est écrit ni marqué.
"""
import math

from .neuf import Atelier, ancre

W, N, GR, GA = "TN_Plastic_White", "TN_Plastic_Black", "TN_Plastic_Grey", "TN_Alu_Coffre"
# caisse enregistreuse : demi-largeur, demi-profondeur, hauteur du coffre, dessous
CX, CY, CH, CB, EP = 0.205, 0.215, 0.118, 0.014, 0.003
PENTE = math.degrees(math.atan2(0.055, 0.205))


# --------------------------------------------------------------------------- #
# Caisse enregistreuse
# --------------------------------------------------------------------------- #
def _coffre(mb, ouvert=True):
    for sx in (-1, 1):                                                         # patins de caoutchouc
        for sy in (-1, 1):
            mb.cyl((sx * (CX - 0.035), sy * (CY - 0.035), 0), (sx * (CX - 0.035), sy * (CY - 0.035), CB), 0.012, "TN_Rubber", seg=10)
    if not ouvert:
        mb.box((-CX, -CY, CB), (CX, CY, CH), W)
        return
    mb.box((-CX, -CY, CB), (CX, CY, CB + EP), W)                               # tôle pliée : fond, côtés, dos, dessus
    mb.box((-CX, -CY, CH - EP), (CX, CY, CH), W)
    for sx in (-1, 1):
        mb.box((sx * CX, -CY, CB + EP), (sx * (CX - EP), CY, CH - EP), W)
        mb.box((sx * (CX - EP), -CY + 0.03, 0.045), (sx * (CX - 0.012), CY - 0.03, 0.053), GA)      # glissières
    mb.box((-CX + EP, CY - EP, CB + EP), (CX - EP, CY, CH - EP), W)
    mb.box((-0.025, CY - 0.035, 0.05), (0.025, CY - EP, 0.075), GA)            # gâche électrique : le loquet du tiroir s'y prend


def _touches(mb, x0, cols, rangs, mats, pas=0.0165, v0=0.022, larges=()):
    """Un pavé de touches, dans le repère du clavier incliné (x, v le long de la pente)."""
    w = cols * pas
    mb.box((x0 - 0.003, v0 - 0.003, 0.0), (x0 + w + 0.001, v0 + rangs * pas + 0.001, 0.0012), N)
    faites = set()
    for (c, r, n, h, mat) in larges:
        mb.box((x0 + c * pas, v0 + r * pas, 0.0012), (x0 + (c + n) * pas - 0.002, v0 + (r + h) * pas - 0.002, 0.0065), mat)
        faites |= {(c + i, r + j) for i in range(n) for j in range(h)}
    for r in range(rangs):
        for c in range(cols):
            if (c, r) not in faites:
                a, b = x0 + c * pas, v0 + r * pas
                mb.box((a, b, 0.0012), (a + pas - 0.002, b + pas - 0.002, 0.0062), mats(c, r))


def _chiffres(mb, x, z, y, texte, h=0.014):
    """Afficheur à segments : des bâtonnets lumineux, pas une image."""
    S = {"0": "abcdef", ".": "p"}
    w, e = h * 0.5, h * 0.11
    seg = {"a": (0, h - e, w, h), "d": (0, 0, w, e), "b": (w - e, h / 2, w, h), "c": (w - e, 0, w, h / 2), "e": (0, 0, e, h / 2), "f": (0, h / 2, e, h), "p": (0, 0, e, e)}
    for ch in texte:
        for s in S[ch]:
            a, b, c, d = seg[s]
            mb.box((x + a, y - 0.0008, z + b), (x + c, y, z + d), "TN_Led_Green")
        x += w * (0.45 if ch == "." else 1.4)


def _serrure(mb, r):
    """Barillet : collerette bombée, rainure d'ombre, rotor en retrait, fente."""
    mb.lathe([(r, 0.0), (r, 0.002), (r * 0.86, 0.0042), (r * 0.70, 0.0042), (r * 0.68, 0.0016)], GA, seg=20, cap1=False)
    mb.cyl((0, 0, 0), (0, 0, 0.0018), r * 0.72, N, seg=20)
    mb.cyl((0, 0, 0), (0, 0, 0.0034), r * 0.60, GA, seg=20)
    mb.box((-0.0009, -r * 0.42, 0.003), (0.0009, r * 0.42, 0.0037), N)


def _tete(mb):
    """Le haut : clavier en pente, bloc de l'imprimante, afficheurs, serrure."""
    b = CH
    mb.prism([(0.195, b), (-0.190, b), (-0.205, b + 0.012), (-0.205, b + 0.030), (-0.196, b + 0.040), (0.010, b + 0.095), (0.034, b + 0.165), (0.050, b + 0.172), (0.180, b + 0.180), (0.195, b + 0.168)], -0.190, 0.190, W, plane="YZ")
    mb.box((-0.186, -0.186, b - 0.0005), (0.186, 0.19, b + 0.003), N)          # joint d'ombre entre la tête et le coffre
    with mb.at(0, -0.196, b + 0.040, rx=PENTE):
        _touches(mb, -0.160, 2, 7, lambda c, r: "TN_Plastic_Red" if r < 3 else "TN_Plastic_Blue")
        _touches(mb, -0.098, 3, 7, lambda c, r: GR, larges=((0, 0, 2, 1, GR),))
        _touches(mb, -0.022, 5, 7, lambda c, r: "TN_Plastic_Blue" if r == 6 else W)
        _touches(mb, 0.088, 3, 7, lambda c, r: "TN_Plastic_Blue" if r == 6 else GR, larges=((0, 0, 3, 2, "TN_Plastic_Green"),))
        mb.box((0.040, 0.160, 0), (0.090, 0.178, 0.001), "TN_Screen_Off")
        _serrure(mb, 0.0125)
    a = math.degrees(math.atan2(0.024, 0.070))
    with mb.at(0, 0.010, b + 0.095, rx=-a):                                    # face avant du bloc, un peu couchée
        mb.rbox((-0.150, -0.004, 0.012), (-0.050, 0.004, 0.062), GR, r=0.004)
        mb.box((-0.136, -0.0046, 0.022), (-0.064, -0.0038, 0.050), N)          # fente du papier
        mb.rbox((0.012, -0.004, 0.012), (0.165, 0.004, 0.062), N, r=0.005)
        mb.box((0.018, -0.0048, 0.017), (0.159, -0.0038, 0.057), "TN_Screen_Off")
        _chiffres(mb, 0.112, 0.030, -0.0048, "0.00")
    n = 7                                                                      # le ticket sort et se recourbe
    mb.grid([[(x, 0.022 - 0.030 * math.sin(i / n * 1.5), b + 0.128 + 0.040 * math.sin(i / n * 2.0)) for x in (-0.129, -0.100, -0.071)] for i in range(n + 1)], W, thick=0.0006)
    mb.cyl((0.115, 0.115, b + 0.170), (0.115, 0.115, b + 0.215), 0.011, W, seg=14)      # afficheur du client, sur son pied
    with mb.at(0.115, 0.115, b + 0.215, rz=-12):
        mb.rbox((-0.062, -0.017, 0.0), (0.062, 0.017, 0.046), N, r=0.006)
        for s in (-1, 1):
            mb.box((-0.054, s * 0.0172, 0.007), (0.054, s * 0.0178, 0.039), "TN_Screen_Off")
        _chiffres(mb, 0.008, 0.015, -0.0178, "0.00")


def _cable(mb):
    P = [(-0.12, CY - 0.004, 0.17), (-0.12, CY + 0.022, 0.165), (-0.122, CY + 0.034, 0.12), (-0.118, CY + 0.032, 0.05), (-0.105, CY + 0.030, 0.012), (-0.07, CY + 0.034, 0.005), (0.0, CY + 0.030, 0.005)]
    mb.sweep(P, 0.0035, N, seg=6)


def caisse_corps(mb):
    _coffre(mb)
    _tete(mb)
    _cable(mb)
    return [ancre("Point_Tiroir", "socket", (0, -CY, CB + EP)), ancre("Point_Cle", "socket", (0.0, -0.196, CH + 0.044)),
            ancre("Point_MainGauche", "socket", (-CX, 0, 0.02)), ancre("Point_MainDroite", "socket", (CX, 0, 0.02)),
            ancre("Point_Vendeur", "socket", (0, -0.65, 0)), ancre("Point_Client", "socket", (0, 0.9, 0))]


TW, TD, TH = 0.193, 0.375, 0.090                                               # tiroir : demi-largeur, profondeur, hauteur de façade


def caisse_tiroir(mb):
    """Pivot : bas de la façade, au centre. Il glisse vers -y, de 30 cm."""
    mb.rbox((-TW - 0.004, -0.006, 0.0), (TW + 0.004, 0.004, TH + 0.006), W, r=0.003)
    mb.box((-TW, 0.004, 0.004), (TW, TD, 0.0065), GA)
    for sx in (-1, 1):
        mb.box((sx * TW, 0.004, 0.0065), (sx * (TW - 0.002), TD, 0.062), GA)
        mb.box((sx * TW, 0.02, 0.0285), (sx * (TW + 0.006), TD - 0.01, 0.0345), GA)      # galets et rail
    mb.box((-TW + 0.002, TD - 0.002, 0.0065), (TW - 0.002, TD, 0.062), GA)
    mb.box((-0.012, TD, 0.036), (0.012, TD + 0.014, 0.046), GA)                # loquet
    with mb.at(0, -0.006, 0.030, rx=90):                                       # serrure
        _serrure(mb, 0.0135)
    return [ancre("Point_Bac", "socket", (0, 0.010, 0.0065)), ancre("Point_Glisse", "socket", (0, -0.30, 0))]


BILLETS = [(-0.139 + i * 0.0927, 0.262) for i in range(4)]
PIECES = [(-0.1492 + i * 0.0746, 0.070) for i in range(5)]


def caisse_bac(mb):
    """Le bac à monnaie, qu'on soulève. Pivot : avant, au centre, dessous."""
    x, y0, y1, h, e = 0.187, 0.004, 0.355, 0.050, 0.0025
    mb.box((-x, y0, 0), (x, y1, e), N)
    for s in (-1, 1):
        mb.box((s * x, y0, e), (s * (x - e), y1, h), N)
    for y in (y0, 0.136, y1 - e):
        mb.box((-x + e, y, e), (x - e, y + e, h), N)
    for i in range(1, 4):
        mb.box((-x + i * 0.0935 - e / 2, 0.136 + e, e), (-x + i * 0.0935 + e / 2, y1 - e, h - 0.004), N)
    for i in range(1, 5):
        mb.box((-x + i * 0.0748 - e / 2, y0 + e, e), (-x + i * 0.0748 + e / 2, 0.136, h - 0.008), N)
    for bx, by in PIECES:                                                      # fond creusé des cases à pièces
        n = 6
        mb.grid([[(bx - 0.0355 + 0.071 * i / 2, 0.007 + 0.129 * j / n, 0.004 + 0.022 * (2 * j / n - 1) ** 2) for i in range(3)] for j in range(n + 1)], N)
    for bx, by in BILLETS:                                                     # pinces à billets
        mb.box((bx - 0.004, y1 - 0.012, h - 0.008), (bx + 0.004, y1 - 0.004, h), GA)
        mb.sweep([(bx, y1 - 0.008, h - 0.004), (bx, y1 - 0.05, h + 0.004), (bx, by - 0.02, 0.026), (bx, by - 0.035, 0.030)], 0.0016, GA, seg=6)
    return [ancre(f"Point_Billets_{i + 1}", "socket", (bx, by, e)) for i, (bx, by) in enumerate(BILLETS)] + [ancre(f"Point_Pieces_{i + 1}", "socket", (bx, by, 0.004)) for i, (bx, by) in enumerate(PIECES)]


def liasse(mb, mat, n=6, h=0.011):
    """Une pile de billets un peu désordonnée, qu'on prend. Pivot : dessous, au centre. Dessin inventé : aucun vrai billet copié."""
    from .aides import rnd_de
    r = rnd_de("liasse" + mat)
    P = "TN_Fabric_Linen"                                                      # le papier ; la couleur n'est que l'encre
    for i in range(n):
        with mb.at(r.uniform(-0.0015, 0.0015), r.uniform(-0.002, 0.002), h * i / n, rz=r.uniform(-1.8, 1.8)):
            L = [-0.071 + 0.142 * j / 6 for j in range(7)]
            c = 0.0025 * (i + 1) / n
            mb.grid([[(x, y, c * (y / 0.071) ** 2) for x in (-0.034, 0.034)] for y in L], P, thick=h / n * 0.93)
            if i < n - 1:
                continue
            z = lambda y: c * (y / 0.071) ** 2 + h / n * 0.5 + 0.00035
            def encre(pts, m=mat, dz=0.0):                                     # aplat d'encre qui suit la courbure du billet
                mb.raw([(x, y, z(y) + dz) for x, y in pts], [tuple(range(len(pts)))], [m])
            def rect(x0, y0, x1, y1, m=mat, dz=0.0):
                k = max(1, round((y1 - y0) / 0.024))
                for j in range(k):
                    a, b = y0 + (y1 - y0) * j / k, y0 + (y1 - y0) * (j + 1) / k
                    encre([(x0, a), (x1, a), (x1, b), (x0, b)], m, dz)
            for s in (-1, 1):                                                  # double filet du bord, bandeaux des bouts
                rect(min(s * 0.0295, s * 0.0310), -0.068, max(s * 0.0295, s * 0.0310), 0.068)
                rect(-0.0295, min(s * 0.056, s * 0.068), 0.0295, max(s * 0.056, s * 0.068))
            for k in range(11):                                                # guilloches : filets ondulés
                x = -0.026 + k * 0.0052
                for j in range(8):
                    a, b = -0.052 + j * 0.013, -0.052 + (j + 1) * 0.013
                    u, v = (0.0016 * math.sin(q * 160 + k * 0.7) for q in (a, b))
                    encre([(x + u, a), (x + u + 0.0008, a), (x + v + 0.0008, b), (x + v, b)])
            R = lambda q, e=1.0: [(q * 0.82 * math.cos(2 * math.pi * k / 24) * (1 + 0.05 * (k % 2) * e), 0.012 + q * math.sin(2 * math.pi * k / 24) * (1 + 0.05 * (k % 2) * e)) for k in range(24)]
            encre(R(0.0245), mat, 0.0002)                                      # médaillon : minaret carré et vagues, dessin à nous
            encre(R(0.0215, 0), P, 0.0004)
            rect(-0.0045, -0.004, 0.0045, 0.017, mat, 0.0006)
            rect(-0.0060, 0.017, 0.0060, 0.0188, mat, 0.0006)
            rect(-0.0028, 0.0188, 0.0028, 0.0245, mat, 0.0006)
            encre([(-0.0034, 0.0245), (0.0034, 0.0245), (0.0, 0.0300)], mat, 0.0006)
            for k in range(3):
                rect(-0.013 + k * 0.001, -0.0068 - k * 0.0022, 0.013 - k * 0.001, -0.0058 - k * 0.0022, mat, 0.0006)
            v = {"TN_Linen_Red": "20", "TN_Fabric_Blue": "10", "TN_Fabric_Green": "50"}.get(mat, "10")
            S = {"0": "abcdef", "1": "bc", "2": "abged", "5": "afgcd"}
            for x0, y0, t in ((-0.026, -0.0535, 0.0125), (0.0135, 0.0578, 0.0085), (-0.026, 0.0578, 0.0085), (0.0135, -0.0665, 0.0085)):      # la valeur, en grand et aux coins
                w, e, m = t * 0.5, t * 0.16, mat if t > 0.01 else P
                if t > 0.01:
                    rect(x0 - 0.002, y0 - 0.002, x0 + 2.6 * w + 0.001, y0 + t + 0.002, P, 0.0003)
                g = {"a": (0, t - e, w, t), "d": (0, 0, w, e), "b": (w - e, t / 2, w, t), "c": (w - e, 0, w, t / 2), "e": (0, 0, e, t / 2), "f": (0, t / 2, e, t), "g": (0, t / 2 - e / 2, w, t / 2 + e / 2)}
                for q, ch in enumerate(v):
                    for s in S[ch]:
                        a, b, cc, d = g[s]
                        rect(x0 + q * w * 1.4 + a, y0 + b, x0 + q * w * 1.4 + cc, y0 + d, m, 0.0005)


def monnaie(mb, mat, r, e, n=9):
    """Un petit tas de pièces. Pivot : dessous, au centre."""
    from .aides import rnd_de
    q = rnd_de(f"monnaie{r}")
    for i in range(n):
        x, y = q.uniform(-0.018, 0.018), q.uniform(-0.028, 0.028)
        with mb.at(x, y, 0.001 + (i // 4) * e * 1.15, rx=q.uniform(-9, 9), ry=q.uniform(-9, 9)):
            mb.lathe([(r * 0.95, 0), (r, e * 0.15), (r, e * 0.85), (r * 0.95, e), (r * 0.86, e), (r * 0.83, e * 0.80), (0.0, e * 0.80)], mat, seg=24, cap1=False)      # listel relevé, champ creux
            mb.lathe([(r * 0.40, e * 0.80), (r * 0.36, e * 0.98), (0.0, e * 1.02)], mat, seg=8, cap0=False, cap1=False, lod_max=0)      # motif frappé


def cle(mb):
    """Pivot : le bout qui entre dans la serrure, la clé pointe vers +y."""
    mb.box((-0.0035, -0.004, -0.0008), (0.0035, 0.018, 0.0008), GA)
    A, B = [], []                                                              # anneau percé
    for k in range(20):
        a = 2 * math.pi * k / 20
        A.append((0.011 * math.cos(a), -0.015 + 0.011 * math.sin(a)))
        B.append((0.0036 * math.cos(a), -0.0195 + 0.0036 * math.sin(a)))
    V = [(x, y, z) for z in (-0.001, 0.001) for q in (A, B) for x, y in q]
    F = []
    for k in range(20):
        j = (k + 1) % 20
        F += [(k, 20 + k, 20 + j, j), (40 + k, 40 + j, 60 + j, 60 + k), (k, j, 40 + j, 40 + k), (20 + k, 60 + k, 60 + j, 20 + j)]
    mb.raw(V, F, [GA] * len(F))
    for k, d in enumerate((0.0009, 0.0016, 0.0006, 0.0013)):                   # dents taillées
        mb.box((0.0035, 0.004 + k * 0.0034, -0.0008), (0.0035 + d, 0.0062 + k * 0.0034, 0.0008), GA)


def caisse_fermee(mb):
    """Pour le décor : un seul bloc, rien dedans."""
    _coffre(mb, ouvert=False)
    _tete(mb)
    _cable(mb)
    mb.rbox((-TW - 0.004, -CY - 0.006, CB + 0.005), (TW + 0.004, -CY, CB + EP + TH + 0.004), W, r=0.003)
    with mb.at(0, -CY - 0.006, CB + EP + 0.030, rx=90):
        _serrure(mb, 0.0135)


def build(kit):
    a = Atelier(kit, "Items", etages="rdc", placement="shop")
    c = ["interactif", "caisse", "cabossable"]
    a("CashRegister_Body", caisse_corps, c)
    a("CashRegister_Drawer", caisse_tiroir, c + ["glisse"])
    a("CashRegister_Tray", caisse_bac, c + ["ramassable"])
    a("CashRegister_Key", cle, c + ["ramassable"], collision="none")
    a("CashRegister_Closed", caisse_fermee, ["caisse", "cabossable"])
    for en, m in (("Red", "TN_Linen_Red"), ("Blue", "TN_Fabric_Blue"), ("Green", "TN_Fabric_Green")):
        a(f"Cash_Notes_{en}", lambda mb, m=m: liasse(mb, m), ["interactif", "argent", "ramassable"], collision="none")
    a("Cash_Coins_Brass", lambda mb: monnaie(mb, "TN_Metal_Brass", 0.0117, 0.0018), ["interactif", "argent", "ramassable"], collision="none")
    a("Cash_Coins_Silver", lambda mb: monnaie(mb, GA, 0.0145, 0.0021), ["interactif", "argent", "ramassable"], collision="none")
