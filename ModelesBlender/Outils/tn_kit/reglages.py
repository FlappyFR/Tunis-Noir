"""Finesse des formes, changée pièce par pièce par refaire.py pour tenir le budget de triangles."""
COTES = 10          # côtés au plus d'un tube ou d'une petite pièce ronde
RONDEUR = 1.0       # part des segments gardés sur les grandes courbes
PAS_BARRE = 0.6     # découpe des barreaux sur leur longueur (m)
PETIT = 0.006       # une pièce plus petite disparaît (m)
MINCE = 0.0         # un filet plus mince disparaît (m)
PLAFOND = (9.0, 9.0)  # au-delà, une partie entière disparaîtrait
TOLERANCE = 0.0008  # écart permis au vrai tracé d'un fer cintré (m)
NIVEAUX = [(10, 1.0, 0.6, 0.006, 0, 0.0008)] * 3 + [(8, 0.8, 0.6, 0.012, 0, 0.002), (6, 0.65, 1.2, 0.018, 0.0031, 0.0035), (6, 0.5, 3.0, 0.026, 0.0041, 0.005), (5, 0.45, 9.0, 0.036, 0.0051, 0.007), (4, 0.4, 9.0, 0.05, 0.0061, 0.010), (4, 0.34, 9.0, 0.075, 0.0085, 0.011), (3, 0.28, 9.0, 0.10, 0.011, 0.012)]


FLECHE = 0.0022     # écart permis entre un tube et le vrai rond (m) : le nombre de côtés suit le rayon
FIN = False         # courbes fines : essayé en premier, gardé si le budget le permet (LOD0 seulement)
COUPE_ROND = 1.0    # part gardée quand le budget serre
ROND = 0.006       # écart permis sur une volute, en part de son rayon : 29 côtés par tour, 21, 16, 12 puis 10 quand le budget serre


def pas_arc(n):
    """Un arc à nombre pair de segments est doublé en courbes fines ; un nombre impair est voulu (claveaux)."""
    return min(2 * n, 48) if FIN and n >= 8 and n % 2 == 0 else n


def niveau(i):
    global ROND, COUPE_ROND
    ROND = 0.006 if i == 0 else 0.0112 if i == 1 else 0.0195 if i == 2 else 0.034 if i < 7 else 0.047
    COUPE_ROND = (1.0, 1.0, 1.0, 1.0, 0.9, 0.8, 0.72, 0.64, 0.56, 0.5)[min(i, 9)]
    global COTES, RONDEUR, PAS_BARRE, PETIT, MINCE, TOLERANCE
    COTES, RONDEUR, PAS_BARRE, PETIT, MINCE, TOLERANCE = NIVEAUX[min(i, len(NIVEAUX) - 1)]
    PETIT, MINCE = min(PETIT, PLAFOND[0]), min(MINCE, PLAFOND[1])
