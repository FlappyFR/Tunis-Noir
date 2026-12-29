"""Où se trouve chaque décalcomanie dans l'atlas Trims/Decals_Mur (4 x 4 m, 1024 px/m). Mètres depuis le coin haut gauche : x0, y0, x1, y1."""
TAILLE = 4.0
ZONES = {
    "coulures_a": (0.00, 0.00, 1.30, 1.18), "coulures_b": (1.32, 0.00, 2.62, 1.18), "fuite": (2.64, 0.00, 2.94, 1.18),
    "rouille_a": (2.96, 0.00, 3.30, 1.18), "rouille_b": (3.32, 0.00, 3.64, 1.18), "rouille_c": (3.66, 0.00, 3.98, 1.18),
    "ciment_a": (0.00, 1.20, 1.12, 2.20), "ciment_b": (1.14, 1.20, 1.84, 1.72), "ciment_saignee": (1.86, 1.20, 2.12, 2.20), "ciment_c": (1.14, 1.74, 1.84, 2.20),
    "fissure_a": (2.14, 1.20, 3.04, 2.20), "fissure_b": (3.06, 1.20, 3.98, 2.20),
    "eclaboussures": (0.00, 2.24, 4.00, 2.74), "sable": (0.00, 2.78, 4.00, 3.28),
    "oiseaux": (0.00, 3.32, 0.80, 3.98), "main": (0.82, 3.32, 1.22, 3.98), "sel": (1.24, 3.32, 2.24, 3.98),
    "halo_a": (2.26, 3.32, 2.46, 3.64), "halo_b": (2.48, 3.32, 2.68, 3.64), "halo_c": (2.26, 3.66, 2.46, 3.98), "halo_d": (2.48, 3.66, 2.68, 3.98),
    "coulure_fine": (2.70, 3.32, 3.00, 3.98), "ciment_scellement": (3.02, 3.32, 3.34, 3.64), "ciment_scellement_b": (3.02, 3.66, 3.34, 3.98), "coulure_large": (3.36, 3.32, 3.98, 3.98),
}
