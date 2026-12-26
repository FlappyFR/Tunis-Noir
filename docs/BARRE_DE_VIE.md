# Tunis Noir : la barre de vie du personnage

Ce fichier décrit la santé du joueur et son affichage à l'écran. Il complète `GLOCK_17.md`.

- Regarde d'abord ce qui existe déjà dans le projet. Si un script `Sante` existe, **complète-le**, n'en crée pas un deuxième.
- Le code doit pouvoir servir avec toutes les armes et tous les personnages : la santé reçoit un montant de dégâts, sans savoir quelle arme l'a causé.

## L'idée

Le joueur a 100 points de vie, partagés en **4 segments de 25**. Une petite blessure se soigne seule. Une grosse blessure fait perdre un segment, et il faut alors un vrai soin.

La barre doit être discrète : elle disparaît quand tout va bien.

## Règles de la santé

### Réglages

| Réglage | Valeur | Origine |
| --- | --- | --- |
| Points de vie maximum | 100 | Guide des armes |
| Nombre de segments | 4, de 25 points chacun | Guide des armes |
| Attente avant de se remplir | 10 s sans prendre de dégâts | Guide des armes |
| Vitesse de remplissage | 5 points par seconde | À ajuster en jouant |
| Seuil critique | 25 points ou moins | À ajuster en jouant |

### Se remplir tout seul

Un segment **entamé** se remplit seul. Un segment **vide** reste vide. La santé remonte donc jusqu'à un plafond, puis s'arrête.

```
plafond = arrondi supérieur (pointsDeVie / 25) × 25
```

| Points de vie | Plafond | Ce qui se passe après 10 s |
| --- | --- | --- |
| 81,51 | 100 | Remonte à 100 |
| 63,02 | 75 | Remonte à 75, puis s'arrête |
| 50 | 50 | Ne remonte pas : le troisième segment est vide |
| 7,55 | 25 | Remonte à 25, puis s'arrête |

- Chaque nouveau dégât remet le compteur de 10 s à zéro et arrête le remplissage.
- Une fois au plafond, la valeur est fixée exactement (75, et pas 74,9998).

### Soins

| Soin | Points rendus | Utilisation |
| --- | --- | --- |
| Bandage | 25 | 3 s sur place, interrompu par un dégât (réglage de départ) |
| Pharmacie | 50 | Dans la boutique |
| Infirmier | Tout | Sur place, et il peut poser des questions |

- La santé ne dépasse jamais 100.
- Un bandage interrompu n'est pas perdu.
- Après un soin, un segment entamé se remplit seul comme d'habitude.

### Recevoir des dégâts

- La santé reçoit un montant **déjà calculé** par l'arme : distance et tête comprises. Elle ne refait pas ce calcul.
- À 0, le personnage est hors de combat : l'événement `HorsDeCombat` part **une seule fois**, et il ne reçoit plus ni dégâts ni soins.

Exemple avec un Glock 17 (18,49 points par balle au corps) :

| Balle | Points restants | Affichage |
| --- | --- | --- |
| Aucune | 100 | 4 segments pleins |
| 1 | 81,51 | Quatrième segment entamé |
| 2 | 63,02 | Quatrième vide, troisième à 52 % |
| 3 | 44,53 | Troisième vide, deuxième à 78 % |
| 4 | 26,04 | Deuxième presque vide, à 4 % |
| 5 | 7,55 | Il ne reste que 30 % du premier : état critique |
| 6 | 0 | Hors de combat |

## Affichage

### Forme

- Une barre de vie classique : des rectangles simples, sans décor.
- Quatre segments côte à côte, en bas à gauche de l'écran.
- Pour un écran de 1920 × 1080 : 60 × 10 pixels par segment, 4 pixels d'écart, 48 pixels de marge au bord.
- La taille s'adapte à la résolution, y compris sur un écran 16:10 ou ultra-large.
- **Aucun chiffre** à l'écran, sauf dans le panneau de test.
- Laisse un emplacement libre juste au-dessus : l'état du gilet pare-balles s'y affichera plus tard.

### Couleurs de départ

Toutes modifiables dans l'inspecteur.

| État | Couleur |
| --- | --- |
| Segment rempli | `#F2EDE3` |
| Segment vide | `#1C1C1C`, opacité 45 % |
| Dégâts qui viennent d'être pris | `#E0A030` |
| Soin en cours | `#4FA3A5` |
| État critique | `#C8402F` |

La couleur ne doit jamais être le seul signal : un segment vide a aussi un contour, et l'état critique change aussi le rythme et le son.

### Apparaître et disparaître

- La barre apparaît en 0,15 s quand la santé change, quand une arme est sortie, ou quand on appuie sur une touche.
- Elle disparaît en 0,5 s si la santé est **stable depuis 4 s** et qu'aucune arme n'est sortie.
- Elle reste toujours visible en état critique.
- Une option permet de la garder affichée en permanence.

### Animations

| Moment | Effet |
| --- | --- |
| Dégât | La valeur baisse tout de suite. La partie perdue reste en orange 0,4 s, puis se vide |
| Segment perdu | Petite secousse du segment et bruit sec |
| Remplissage | La barre monte en continu, sans à-coups |
| Segment regagné | Bref éclat du segment |
| État critique | Le dernier segment pulse une fois par seconde, bords de l'écran assombris, battement de cœur |

- Pas de clignotement rapide : jamais plus de 2 pulsations par seconde.
- Une option désactive la secousse et l'effet sur les bords de l'écran.

## Organisation du code

| Élément | Type | Rôle |
| --- | --- | --- |
| `ReglagesSante` | ScriptableObject | Tous les réglages du tableau plus haut, modifiables dans l'inspecteur |
| `Sante` | MonoBehaviour | Points de vie, plafond, remplissage, dégâts, soins |
| `BarreDeVie` | MonoBehaviour | Affichage seulement |
| `EffetsSante` | MonoBehaviour | Bords de l'écran, battement de cœur, sons |

- `Sante` ne connaît **pas** l'interface. `BarreDeVie` écoute ses événements et ne modifie jamais les points de vie.
- Les PNJ utilisent le même `Sante`, sans barre. Une case « se remplit seul » permet de désactiver le remplissage, par exemple pour les mannequins de test.
- Utilise le système d'interface déjà présent dans le projet. S'il n'y en a pas, prends uGUI (Canvas).
- Ne recalcule pas l'affichage à chaque image quand rien ne change.

### Événements

| Événement | Informations transmises |
| --- | --- |
| `SanteChangee` | Ancienne valeur, nouvelle valeur, plafond |
| `SegmentPerdu` | Numéro du segment |
| `SegmentRegagne` | Numéro du segment |
| `EtatCritique` | Vrai ou faux |
| `HorsDeCombat` | Personnage, auteur du dégât |

## Ordre de création

### Étape 1 : la santé, sans affichage

Crée ou complète `Sante` et `ReglagesSante`, avec le plafond et le remplissage.

**C'est fini quand** le tableau du Glock se vérifie dans l'inspecteur, et que 63,02 remonte à 75 sans aller plus loin.

### Étape 2 : la barre

Affiche les quatre segments, puis l'apparition et la disparition.

**C'est fini quand** on comprend son état d'un coup d'œil, sans chiffre, et que la barre s'efface quand tout va bien.

### Étape 3 : les sensations

Ajoute la trace orange, la secousse, l'éclat, l'état critique et des emplacements vides pour les sons.

**C'est fini quand** un testeur sait qu'il va mal sans regarder la barre.

### Étape 4 : les soins

Ajoute le bandage, puis deux fonctions simples pour la pharmacie et l'infirmier. Pas de boutique ni de PNJ pour l'instant.

**C'est fini quand** un bandage à 50 points amène à 75, et qu'un dégât pendant la pose l'interrompt.

### Panneau de test

Une touche affiche : points de vie exacts, plafond, temps restant avant le remplissage. Ajoute des boutons : perdre 10, perdre 18,49, perdre 100, poser un bandage, tout remettre à neuf.

## Tests automatiques

- [ ] Plafond : 100 pour 81,51 ; 75 pour 63,02 ; 50 pour 50 ; 25 pour 7,55
- [ ] Pas de remplissage avant 10 s, et compteur remis à zéro par un nouveau dégât
- [ ] De 63,02 à 75 en 2,4 s environ une fois le remplissage lancé
- [ ] La santé ne dépasse jamais 100 et ne descend jamais sous 0
- [ ] `HorsDeCombat` envoyé une seule fois, même si deux balles arrivent dans la même image
- [ ] Un gros dégât, de 90 à 10, envoie bien trois `SegmentPerdu`

## À ne pas faire maintenant

- Les gilets pare-balles, sauf leur emplacement vide
- Les blessures aux bras et aux jambes
- L'écran de mort, l'hôpital et la réapparition
