# Tunis Noir : le Glock 17

Ce fichier décrit les propriétés du Glock 17 : ses statistiques, la façon dont il tire (au repos, au jugé, en visée) et la roue pour le choisir.

- Regarde d'abord ce qui existe déjà dans le projet et adapte-toi.
- Le code doit pouvoir servir à d'autres armes : rien ne doit être propre au Glock, sauf sa fiche.

## Caractéristiques

| Propriété | Valeur |
| --- | --- |
| Type | Pistolet |
| Mode de tir | Coup par coup (un clic, une balle) |
| Chargeur | 17 balles |
| Bruit du tir | S'entend à 150 m |

## Statistiques (0 à 100)

Seules ces notes sont enregistrées. Toutes les autres valeurs sont **calculées** par les formules.

| Statistique | Note | Ce qu'elle règle |
| --- | --- | --- |
| Dégâts | 43 | Points de vie retirés par balle |
| Précision | 55 | Bloom : ouverture du cône de tir |
| Portée | 38 | Distance avant que les dégâts baissent |
| Cadence | 58 | Temps minimum entre deux tirs |
| Mobilité | 86 | Déplacement, temps pour lever l'arme, tir au jugé |
| Contrôle | 68 | Recul |
| Recharge | 62 | Durée d'une recharge |
| Discrétion | 71 | Distance à laquelle on remarque l'arme sortie |
| Fiabilité | 89 | Risque d'enrayage |

## Calculs communs aux deux façons de tirer

| Valeur | Formule | Glock 17 |
| --- | --- | --- |
| Dégâts par balle | `Degats² / 100` | 18,49 |
| Portée (m) | `5 + 0.03 × Portee²` | 48,32 |
| Coups par minute | `30 + 0.09 × Cadence²` | 332,76 |
| Temps entre deux tirs (s) | `60 / coupsParMinute` | 0,180 |
| Durée de recharge (s) | `5 - 0.04 × Recharge` | 2,52 |
| Risque d'enrayage par tir (%) | `(100 - Fiabilite)² / 1000` | 0,121 |
| Arme remarquée à (m) | `60 - 0.5 × Discretion` | 24,5 |

L'enrayage est en **pourcentage** : 0,121 % correspond à une probabilité de 0,00121.

## Les trois postures

| Posture | Quand | Ce qu'elle permet |
| --- | --- | --- |
| **Au repos** | Par défaut. L'arme est baissée le long du corps | Marcher, courir, sprinter. Tir impossible |
| **Au jugé** | Le joueur clique sans viser. L'arme se lève à la hanche et le coup part | Tirer en restant mobile, avec un cône large et un recul plus fort |
| **En visée** | Le joueur garde la touche de visée enfoncée | Tirer avec précision, en se déplaçant lentement |

Lever l'arme prend presque le même temps au jugé et en visée : le jugé est juste un peu plus rapide.

### Calculs

| Valeur | Formule | Glock 17 |
| --- | --- | --- |
| Lever en visée, depuis le repos (s) | `0.6 - 0.0045 × Mobilite` | 0,213 |
| Lever au jugé, depuis le repos (s) | `0.85 × leverVisee` | 0,181 |
| Passer du jugé à la visée (s) | `0.5 × leverVisee` | 0,107 |
| Bloom en visée (°) | `0.05 + 6 × (1 - Precision / 100)²` | 1,265 |
| Bloom au jugé (°) | `bloomVisee + 1 + 5 × (1 - Mobilite / 100)` | 2,965 |
| Vitesse au repos et au jugé (%) | `70 + 0.3 × Mobilite` | 95,8 |
| Vitesse en visée (%) | `vitesseJuge × (0.4 + 0.3 × Mobilite / 100)` | 63,04 |
| Recul en visée (°) | `0.1 + 3 × (1 - Controle / 100)` | 1,06 |
| Recul au jugé (°) | `reculVisee × (1.6 - 0.4 × Controle / 100)` | 1,408 |

- Le bloom est l'ouverture **totale** du cône : une balle s'écarte au maximum de la moitié de cet angle.
- Les vitesses sont en pourcentage de la vitesse normale du personnage sans arme.

### Tirer au jugé

1. L'arme est au repos. Le joueur clique.
2. Elle se lève en 0,181 s, puis le coup part tout seul. Le clic est gardé en mémoire, même si le bouton est déjà relâché.
3. L'arme reste levée. Les tirs suivants partent sans délai, limités seulement par la cadence.
4. Elle revient au repos.

Un premier tir au jugé part donc 0,181 s après le clic, et le deuxième 0,180 s plus tard au minimum.

### Revenir au repos

Après un tir au jugé, l'arme se baisse dès que l'**une** de ces conditions est remplie :

| Condition | Valeur |
| --- | --- |
| Aucun tir, joueur immobile ou non | 2 s |
| Marche ou course sans tirer | 1 s |
| Sprint | Immédiatement |

- Chaque tir remet les deux compteurs à zéro.
- Le compteur de marche se remet aussi à zéro si le joueur s'arrête.
- L'arme met 0,3 s à se baisser. Un clic pendant ce temps la relève.
- Relâcher la visée fait passer au jugé, puis au repos selon les mêmes règles.
- Après une recharge, l'arme est au jugé et les compteurs repartent de zéro.

### Passer du jugé à la visée

L'arme est déjà levée. Le bloom, la vitesse et le recul changent progressivement, et on peut tirer à tout moment :

```
progression = tempsEcoule / (0.5 × leverVisee)      (entre 0 et 1)
valeur      = valeurJuge + (valeurVisee - valeurJuge) × progression
```

À mi-chemin, le bloom du Glock est donc de 2,115°. Le retour de la visée au jugé prend le même temps.

Depuis le repos, on peut viser directement : l'arme se lève en 0,213 s. Un clic pendant ce temps est gardé en mémoire et le coup part une fois l'arme levée, avec la précision de la visée.

### Effet du mouvement sur le bloom

| Mouvement | Au jugé | En visée |
| --- | --- | --- |
| Immobile | × 1 | × 1 |
| Marche | × 1,15 | × 1,4 |
| Course | × 1,4 | Impossible, l'arme repasse au jugé |
| Sprint | Impossible, l'arme est au repos | Impossible, l'arme est au repos |

### Effet des tirs répétés sur le bloom

- Chaque tir ajoute 15 % du bloom de départ, jusqu'à × 2.
- Retour à la normale en 0,4 s sans tirer.

```
bloomFinal = bloom × mouvement × tirsRepetes
tirsRepetes = min(2, 1 + 0.15 × tirsRecents)
```

Exemple : au jugé, en marchant, après 3 tirs rapides : 2,965 × 1,15 × 1,45 = 4,94°.

### Ce que cela donne

Largeur de la zone où les balles peuvent tomber, joueur immobile et premier tir :

| Distance | Au jugé | En visée |
| --- | --- | --- |
| 5 m | 26 cm | 11 cm |
| 10 m | 52 cm | 22 cm |
| 20 m | 104 cm | 44 cm |
| 50 m | 259 cm | 110 cm |

Un torse fait environ 50 cm de large. Le Glock est donc fiable au jugé jusqu'à 10 m, et en visée jusqu'à un peu plus de 20 m.

## Fonctionnement

**Tir.** Instantané, par raycast, 150 m au maximum. Il part du centre de la caméra pour trouver le point visé, puis du canon vers ce point. Un clic trop rapide est ignoré.

**Dégâts.** Corps × 1, tête × 2,5. Identiques au jugé et en visée. Ils baissent avec la distance :

```
si distance ≤ portee         : facteur = 1
si distance ≥ 2 × portee     : facteur = 0.5
sinon                        : facteur = 1 - 0.5 × (distance - portee) / portee
degatsFinaux = degats × zone × facteur
```

**Recul.** La visée monte à chaque tir, avec un écart horizontal au hasard de 20 % de cette valeur. Elle redescend de 6° par seconde quand on arrête de tirer. Le recul déplace la visée, le bloom disperse les balles : ce sont deux systèmes séparés.

**Réticule.** Au repos, un simple point discret. Au jugé, il s'ouvre et se ferme selon le bloom. En visée, il se resserre.

**Recharge.** Les balles restantes retournent dans la réserve. Chargeur vide : bruit sec, pas de recharge automatique.

**Enrayage.** La balle ne part pas. La touche de recharge débloque l'arme en 1,5 s.

## La roue des armes

Une roue classique, pour choisir son arme. Pour l'instant, elle contient seulement **les mains nues** et **le Glock 17** ; les autres cases sont vides.

### Contenu

| Élément | Valeur de départ |
| --- | --- |
| Nombre de cases | 8, modifiable dans l'inspecteur |
| Case 0, en haut | Mains nues, toujours disponible |
| Case 1 | Glock 17 |
| Autres cases | Vides : grisées et impossibles à choisir |
| Au centre | Nom de l'arme, balles dans le chargeur et en réserve (17 / 34) |

### Utilisation

| Action | Clavier et souris | Manette |
| --- | --- | --- |
| Ouvrir la roue | Maintenir Tab | Maintenir LB |
| Choisir une case | Bouger la souris | Stick droit |
| Valider | Relâcher Tab | Relâcher LB |
| Annuler | Clic droit | B |
| Alterner entre la dernière arme et les mains nues | Appui court sur Tab | Appui court sur LB |

Si ces touches sont déjà prises dans le projet, propose-en d'autres.

- Un appui de moins de 0,2 s est un appui court : la roue ne s'ouvre pas.
- Pendant que la roue est ouverte, la caméra ne tourne plus, le tir et la visée sont bloqués, mais le joueur peut marcher.
- Le temps ne ralentit pas. Un réglage « échelle de temps » vaut 1 par défaut et permet d'essayer un ralenti.
- Relâcher au centre, sur une case vide ou sur l'arme déjà en main ne change rien.

### Trouver la case choisie

`x` et `y` sont la direction de la souris ou du stick, entre -1 et 1. La case 0 est en haut et on tourne dans le sens des aiguilles d'une montre.

```
largeurCase = 360 / nombreDeCases
angle       = atan2(x, y) en degrés, + 360 si négatif
case        = partieEntiere((angle + largeurCase / 2) / largeurCase) modulo nombreDeCases
```

Si la longueur de la direction est inférieure à 0,3, aucune case n'est choisie : c'est la zone morte du centre.

| Direction (x ; y) | Angle | Case, avec 8 cases |
| --- | --- | --- |
| 0 ; 1 | 0° | 0 (mains nues) |
| 0,5 ; 1 | 26,57° | 1 (Glock 17) |
| 1 ; 0 | 90° | 2 |
| -1 ; 0 | 270° | 6 |
| 0,1 ; 0,1 | Zone morte | Aucune |

### Changer d'arme

1. L'arme en main est rangée : 0,3 s.
2. La nouvelle est sortie : 0,5 s.
3. Elle arrive **au repos**. Le premier tir demande donc encore de la lever.

- Passer du Glock aux mains nues ne prend que le temps de ranger.
- Changer d'arme interrompt une recharge : les balles restent dans la réserve.
- Le chargeur et l'enrayage sont conservés : une arme rangée enrayée ressort enrayée.

Les durées, la zone morte et le nombre de cases sont des réglages de départ, à ajuster en jouant.

## Organisation du code

| Élément | Type | Rôle |
| --- | --- | --- |
| `FicheArme` | ScriptableObject | Nom, neuf notes, chargeur, mode de tir, bruit. Jamais modifiée en jeu |
| `EtatArme` | Classe sérialisable | Balles dans le chargeur, réserve, arme enrayée ou non |
| `ConversionStats` | Classe statique | Toutes les formules, et rien d'autre |
| `ReglagesTir` | ScriptableObject | Valeurs communes à toutes les armes : effets du mouvement, tirs répétés, délais de retour au repos, retour du recul, durée de déblocage |
| `ArmeAFeu` | MonoBehaviour | Tir, recharge, enrayage |
| `PostureTir` | MonoBehaviour | Au repos, au jugé, en visée, et les passages de l'une à l'autre |
| `BloomEtRecul` | MonoBehaviour | Dispersion et mouvement de la visée |
| `InventaireArmes` | MonoBehaviour | Armes portées, arme en main, changement d'arme |
| `RoueDesArmes` | MonoBehaviour | Affichage et choix d'une case, et rien d'autre |

`RoueDesArmes` lit le contenu de `InventaireArmes` : ajouter une arme ne demande aucune modification de la roue.

`ArmeAFeu` ne lit pas le clavier directement : elle reçoit des ordres (`Tirer`, `Recharger`, `Viser`).

## Ordre de création

1. **Les données** : la fiche, les formules et le Glock 17.
2. **Le tir** : cadence, recharge, et trois mannequins de 100 points de vie à 5, 20 et 60 m.
3. **Les trois postures** : repos, jugé, visée, et le retour automatique au repos.
4. **Les sensations** : réticule, recul, enrayage, emplacements pour les sons.
5. **La roue des armes** : l'inventaire, puis la roue avec les mains nues et le Glock.

## Tests

- [ ] Toutes les formules donnent les valeurs du Glock (tolérance de 0,01, et de 0,001 pour l'enrayage)
- [ ] 6 balles au corps ou 3 à la tête pour 100 points de vie
- [ ] 18,49 de dégâts à 48 m, 9,25 à 96,64 m
- [ ] Le bloom vaut 2,965° au jugé, 2,115° à mi-chemin et 1,265° en visée
- [ ] Le joueur se déplace à 95,8 % au jugé et à 63,04 % en visée
- [ ] Deux clics à moins de 0,180 s d'écart ne tirent qu'une balle
- [ ] Avec 5 balles dans le chargeur et 10 en réserve, une recharge donne 15 et 0
- [ ] Depuis le repos, le premier tir au jugé part 0,181 s après le clic, le suivant sans délai de levée
- [ ] L'arme revient au repos après 2 s sans tirer, ou après 1 s de marche sans tirer
- [ ] Un tir à 1,9 s remet le compteur à zéro
- [ ] Un sprint met l'arme au repos et empêche de tirer
- [ ] La roue donne les cases du tableau pour les cinq directions, et reste juste avec 4 ou 6 cases
- [ ] Relâcher sur une case vide ou au centre ne change pas d'arme
- [ ] Un appui court range le Glock, un deuxième le ressort avec le même nombre de balles
- [ ] Le Glock sort au repos, 0,5 s après les mains nues
- [ ] Impossible de tirer pendant que la roue est ouverte
