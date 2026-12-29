"""Une seule grille de bandes pour toutes les trim sheets : changer de matière ne change jamais les UV.

Image de 4 x 4 m (4096 px : 1024 px/m ; 2K : 512 px/m). La longueur d'une pièce suit U (se répète tous les 4 m), sa largeur suit V.
Chaque bande a les bords usés et arrondis ; le PLEIN, en haut, sert aux grandes faces (jusqu'à 1,16 m de large).
"""
LARGEURS_CM = [0.8, 1.0, 1.2, 1.5, 1.8, 2.2, 2.6, 3.0, 3.5, 4.0, 4.6, 5.3, 6.0, 7.0, 8.0, 9.2, 10.5, 12.0, 14.0, 16.0, 18.5, 21.0, 24.5, 28.0, 32.0]
MARGE = 0.0078                                                           # 8 px de marge de chaque côté en 4K
TAILLE = 4.0


def table():
    """[(largeur m, v bas m, v haut m)] puis le plein."""
    out, v = [], 0.004
    for w in LARGEURS_CM:
        w /= 100
        out.append((w, v + MARGE, v + MARGE + w))
        v += w + 2 * MARGE
    return out, (v + MARGE, TAILLE - 0.012)


BANDES, PLEIN = table()


def choisir(w):
    """Bande la plus proche d'une largeur w (m) : écart de 8 % au plus. None = trop large, prendre le plein."""
    if w > 0.335:
        return None
    return min(BANDES, key=lambda b: abs(b[0] / max(w, 1e-4) - 1) if b[0] >= w else abs(w / b[0] - 1))


if __name__ == "__main__":
    print(len(BANDES), "bandes ; plein de", round(PLEIN[1] - PLEIN[0], 3), "m, à partir de", round(PLEIN[0], 3))
