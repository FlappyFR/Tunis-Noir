# Tunis Noir : la radio

Ce fichier décrit les stations et le son. Les gestes de la main sur l'autoradio et les commandes sont dans `VOITURE.md`.

- Regarde d'abord ce qui existe déjà : sons, mixeur audio, voiture.
- Le code doit pouvoir servir ailleurs que dans une voiture : café, taxi, boutique, poste posé sur une table.

## L'idée

On dépose des fichiers dans un dossier, et la station existe. Aucun code à écrire, aucune fiche à remplir à la main.

Deux règles :

1. **La radio vit sans nous.** Les stations avancent en permanence, comme de vraies radios. On les prend en cours de route.
2. **Tout est provisoire.** Le jeu doit fonctionner sans aucun fichier audio, avec des fichiers manquants, et après leur remplacement complet.

## 1. Ajouter de la musique

### Les morceaux de départ

Ils sont sur le PC, dans `C:\Users\alike\Pictures\background music\` : 113 MP3, 507 Mo. **Copie-les** dans le projet. Ne déplace, ne renomme et ne supprime rien dans le dossier d'origine, et ne prends que ces sept dossiers.

| Station (nom provisoire) | Dossiers d'origine | Morceaux |
| --- | --- | --- |
| Radio Nuit | `broken hearts 3 (Instrumentals)`, `Luv Is Rage 2 (Instrumentals)` | 26 |
| Radio Goulette | `Flex Musix (Instrumentals)`, `Jump Out (Instrumentals)`, `Slimedude2003 (Instrumentals)` | 55 |
| Radio Médina | `EMOTIONS (Instrumentals)`, `Studio Addict (Instrumentals)` | 32 |

Écris un petit script `Outils/copier_radio.ps1` qui fait cette copie. Le relancer n'ajoute que les nouveaux morceaux, sans doublon. Garde le nom complet des fichiers, même avec des caractères comme `®`, `&` ou `'`.

### Les dossiers

```
Assets/Audio/Radio/
  Radio Nuit/
    Musiques/     Artiste - Titre (Instrumental).mp3
    Voix/         animateur, facultatif
    Pubs/         facultatif
    Jingles/      facultatif
  Radio Goulette/
    Musiques/
  Radio Médina/
    Musiques/
```

- Un dossier = une station. Son nom est celui du dossier.
- Formats acceptés : MP3, WAV et OGG.
- L'artiste et le titre viennent du nom du fichier, coupé au premier ` - `. Sans tiret, tout le nom sert de titre.
- À l'écran, retire `(Instrumental)` et `[Instrumental]`. `Destroy Lonely - jumanji (Instrumental).mp3` s'affiche donc : **Destroy Lonely**, *jumanji*.
- On peut ajouter, renommer ou retirer une station sans toucher au code.

Crée un menu **Tunis Noir > Radio > Actualiser les stations**, qui :

1. parcourt les dossiers ;
2. règle l'import des sons : lecture en continu depuis le disque (**Streaming**), Vorbis, qualité 70 % ;
3. crée ou met à jour les fiches `StationRadio` et `MorceauRadio`, sans effacer les réglages faits à la main ;
4. mesure le volume de chaque morceau ;
5. affiche un résumé : nombre de morceaux, durée, fichiers illisibles.

Si un dossier est vide, fabrique une station de test avec trois boucles simples créées par le code, de 20 s chacune et faciles à distinguer.

### Fichiers provisoires

- Chaque `MorceauRadio` a une case **Provisoire**, cochée par défaut.
- Une version finale du jeu **refuse de se construire** s'il reste un morceau provisoire, et en donne la liste. Une version de test affiche seulement un avertissement.
- **Les MP3 vont sur Git**, avec leurs fichiers `.meta` : le dépôt est privé, et toute l'équipe doit entendre la même radio.
- Utilise **Git LFS** pour les MP3, WAV et OGG. Écris la règle dans `.gitattributes` **avant** d'ajouter le premier fichier, et vérifie avec `git lfs ls-files` que les 113 morceaux y sont.
- Avant l'envoi, vérifie que le dépôt est bien privé et qu'il reste assez de place LFS. Sinon, garde l'enregistrement en local et note-le dans le journal.
- Fais un enregistrement Git séparé pour la musique, pour qu'un problème d'envoi ne bloque pas le code.
- Si un fichier n'est pas encore téléchargé, la station joue ses autres morceaux, ou les boucles de test, sans erreur.

## 2. Des stations qui avancent toutes seules

Ne fais **pas** jouer toutes les stations en silence. Calcule seulement où chacune en est :

```
position = (heureRadio + decalageStation) modulo dureeDuProgramme
```

- `heureRadio` avance avec le jeu, s'arrête en pause et est sauvegardée.
- `decalageStation` est différent pour chaque station, pour qu'elles ne commencent pas toutes en même temps.
- Avec la position, on trouve le morceau en cours et l'endroit exact où le reprendre.

**Exemple :** un programme dure 1 800 s, l'heure est 4 000 s et le décalage 300 s. La station en est à 4 300 modulo 1 800, soit **700 s**.

Deux voitures sur la même station jouent donc la même chose au même moment.

### Composer le programme

1. Mélange tous les morceaux de la station, à partir d'un nombre de départ sauvegardé.
2. Tous les morceaux passent avant qu'un seul ne revienne.
3. Évite deux morceaux de suite du même artiste, quand la station en a plusieurs. Dans Radio Médina, tout vient du même artiste : alterne alors les deux dossiers d'origine.
4. Tous les 3 morceaux, ajoute une pause : jingle, puis voix ou publicité.
5. À la fin du programme, prépare-en un nouveau, différent, et retiens l'heure à laquelle il commence.

Un fondu de 1,5 s relie deux morceaux. La voix de l'animateur peut parler sur les premières secondes d'une musique, qui baisse alors de 8 dB.

## 3. Un volume égal partout

Un MP3 récent est souvent deux fois plus fort qu'un vieux morceau. Le menu mesure donc le volume moyen de chacun et le corrige :

```
gain   = 10 ^ ((-18 - volumeMesure) / 20)
volume = 0.5 × minimum(gain, 2) × volumeRadio
```

| Volume mesuré | Gain | Volume, radio à fond |
| --- | --- | --- |
| -10 dB | 0,40 | 0,20 |
| -14 dB | 0,63 | 0,32 |
| -20 dB | 1,26 | 0,63 |
| -26 dB | 2,51, limité à 2 | 1 |

Le bouton de volume a 10 crans. Il part de 6 et suit une courbe douce : `volumeRadio = (cran / 10)²`.

## 4. Ce qu'on entend

| Où est le joueur | Son |
| --- | --- |
| Dans la voiture | Clair, en stéréo, sans distance, même si la caméra est dehors |
| Dehors, tout fermé | Étouffé : surtout les basses |
| Dehors, vitre ouverte | Plus clair |
| Dehors, portière ouverte | Presque complet |

```
frequenceMax = 700 × (8000 / 700) ^ ouverture
```

| Ouverture | Valeur | Fréquence maximale |
| --- | --- | --- |
| Tout fermé | 0 | 700 Hz |
| Vitre à moitié ouverte | 0,25 | 1 287 Hz |
| Vitre ouverte | 0,5 | 2 366 Hz |
| Portière ouverte | 1 | 8 000 Hz |

- On garde la plus grande ouverture de la voiture. Une portière qui se referme étouffe donc le son **pendant** qu'elle se ferme.
- Dehors, le son part de la voiture, faiblit à partir de 3 m et disparaît à 35 m.
- Entre dedans et dehors, la transition dure 0,4 s.
- Pendant un dialogue ou un appel, la radio baisse de 10 dB en 0,3 s, puis remonte en 1 s.

## 5. Dans la voiture

- **Contact coupé :** la radio s'arrête. Contact mis : elle reprend si elle était allumée, sur la même station et au même volume.
- **Démarreur :** l'écran faiblit et le son se coupe pendant 0,3 s.
- **Changer de station :** grésillement de 0,25 s, au contact du doigt, puis la nouvelle station monte en 0,2 s.
- **Écran :** station, puis artiste et titre qui défilent. Le même texte s'affiche en bas de l'écran du joueur pendant 3 s.
- **Choc de plus de 4 m/s :** le son saute pendant 0,2 s. **Plus de 12 m/s :** une chance sur deux que la radio se coupe. Un coup sur le tableau de bord la rallume.
- **Laisser tourner :** si on descend moteur allumé, la musique continue dans la voiture.
- **Chaque voiture a ses goûts :** sa station et son volume de départ sont dans `FicheVehicule`. Celle du joueur garde son dernier réglage.

### Suivre le rythme

`MorceauRadio` contient deux valeurs facultatives : le tempo et le moment du premier temps.

```
dureeTemps = 60 / tempo          (90 donne 0.67 s, 120 donne 0.5 s)
```

- Si elles sont remplies, le conducteur tapote le volant ou bouge la tête **en rythme**, pendant 8 à 20 s, puis s'arrête.
- Seulement en ligne droite, jamais pendant un geste, plus souvent quand le volume est fort.
- Sans tempo, il n'essaie pas : un geste à contretemps se voit tout de suite.
- Tu peux ajouter un outil qui estime le tempo, à condition de pouvoir corriger la valeur à la main.

## 6. Dans la ville

- `EmetteurRadio` se pose sur n'importe quel objet : café, taxi, étal, fenêtre d'appartement.
- Une voiture qui passe laisse entendre sa radio.
- **Trois radios au maximum** jouent vraiment en même temps, en plus de celle du joueur : les plus proches. Les autres ne font que garder leur position.

Pose un seul poste de radio dans la scène `Essai`, au moment d'arriver à cette étape.

## Organisation du code

| Élément | Type | Rôle |
| --- | --- | --- |
| `StationRadio` | ScriptableObject | Nom, morceaux, voix, publicités, décalage |
| `MorceauRadio` | ScriptableObject | Fichier, artiste, titre, gain, tempo, provisoire |
| `HorlogeRadio` | Service unique | Heure, programmes, position de chaque station, sauvegarde |
| `EmetteurRadio` | MonoBehaviour | Allumé ou non, station, volume, lecture |
| `SonHabitacle` | MonoBehaviour | Ouverture, son étouffé, dedans ou dehors |
| `AffichageRadio` | MonoBehaviour | Autoradio et texte à l'écran |
| `OutilRadio` | Éditeur | Menu, import, mesure du volume, contrôle des fichiers provisoires |

`GestesHabitacle` appelle `EmetteurRadio` au moment du contact. L'émetteur ne connaît ni les mains ni les animations.

## Ordre de création

1. `HorlogeRadio` et ses tests, sans aucun son.
2. La copie des morceaux, `OutilRadio` et les stations.
3. `EmetteurRadio` sur un simple cube, avec les commandes.
4. Volume égal, fondus, jingles.
5. Branchement dans la voiture et son étouffé.
6. Affichage, chocs, démarreur.
7. Rythme, puis poste du café.

## Tests

- [x] Programme de 1 800 s, heure 4 000 s, décalage 300 s : position 700 s
- [x] Quitter une station pendant 60 s puis revenir : elle a avancé de 60 s, à 0,1 s près
- [x] Deux voitures sur la même station sont au même endroit, à 0,1 s près
- [x] Sauvegarder puis recharger : même morceau, même position
- [x] Sur un programme complet, chaque morceau passe une fois et une seule
- [x] En pause, la radio et son horloge s'arrêtent
- [x] Une station avec un seul morceau, un dossier vide ou un fichier effacé ne provoque aucune erreur
- [x] Un morceau à -14 dB a un gain de 0,63
- [x] La portière qui se ferme étouffe le son progressivement
- [x] Vingt voitures avec la radio : pas plus de quatre lectures à la fois
- [x] Une version finale avec un morceau provisoire refuse de se construire
- [x] Les 113 morceaux sont dans le projet et suivis par Git LFS : 26, 55 et 32 par station
- [x] Le dossier d'origine n'a pas changé : mêmes fichiers, mêmes tailles
- [ ] Sur un autre ordinateur, récupérer le projet suffit pour entendre la radio
- [x] Aucun titre affiché ne contient « Instrumental »

## À ne pas faire maintenant

- Lire une playlist directement sur Internet
- Une radio personnelle dans le téléphone
- Des informations qui parlent des actions du joueur
