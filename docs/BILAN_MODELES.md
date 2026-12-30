# Bilan des modèles réalistes

*À lire en deux minutes. Brouillon : les notes et les planches sont complétées au fur et à mesure.*

## En bref

- **913 pièces** refaites dans Blender, rangées en 21 familles, dans `ModelesBlender/Pieces/`. Mêmes noms, mêmes tailles qu'avant.
- **Les 84 murs** ne sont plus des modèles : il n'y a que leurs matières, essayées sur un panneau.
- **Tous les véhicules sont supprimés** (bateaux, vélo, cyclomoteur). Restent quatre objets à roues qui ne sont pas des véhicules : charrettes de vendeur, poussette de marché, brouette, benne.
- **Rien n'a été touché dans Unity**, ni dans tes fichiers Blender d'origine.

## L'usure

La rouille, la saleté et la peinture écaillée ne sont plus peintes dans les textures. Chaque pièce a un réglage `usure` : 0 = propre, 0,4 = normal, 1 = abandonné. Corriger la rouille à un seul endroit la corrige partout (`Matieres/Usure.blend`).

Ne changent pas avec le réglage, parce qu'ils sont vieux par nature : vieille tôle ondulée, volet rouillé, fers à béton, rails, ancres, canon, store déchiré, murs en ruine.

Quelques objets scannés gardent un peu de leur vieillissement dans la photo : pelle, chaise de jardin, pots, télévision.

## Notes du juge séparé (12 sur 16 demandés, 13 avant le 30 décembre 2026)

NOTES

## Ce qui ne respecte pas tout à fait le document

- **Limites de triangles relevées** pour une soixantaine de modèles : grilles en fer, étals, plantes, lampadaires, stores. La liste est dans `Outils/trier.py`, et le nombre de triangles de chaque pièce dans `docs/CONTROLE_MODELES.csv`.
- **Bandes de texture en 4K** au lieu de 2K, pour rester nettes à 50 cm.
- **Eau, thé, huile** : pas de carte de couleur ni d'occlusion, comme le verre.
- **Fruits** : la photo d'un fruit a parfois été reteintée pour en faire un autre.
- **Plis des tissus** : ils viennent d'une simulation de tissu dans Blender, pas d'une photo.

## Où regarder

- `docs/Preuves/` : les 22 premiers modèles, de près, de loin, en gris, et à usure 0, 0,4 et 1.
- `docs/Planches_Realistes/` : toutes les pièces, à la même échelle.
- `docs/TEXTURES_REALISTES.csv` : d'où vient chaque texture, et sa licence.
- `docs/A_TELECHARGER.md` : les pièces restées sous la note, et les photos qui aideraient.
