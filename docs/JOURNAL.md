# Journal : règles de travail

Règles demandées pour le jeu, avec leur date. Le détail des nuits de travail est dans `JOURNAL_NUIT.md`.

## 29 décembre 2026 : l'usure est séparée de la matière de base

On ne peint plus la rouille ni la saleté dans la texture de base. Chaque asset sépare trois choses :

1. **La base** : une matière propre, mais un peu vécue (nuances de ton, traces de pinceau, fines rayures). Ni rouille, ni crasse, ni éclat de peinture.
2. **L'usure** : une matière à part (rouille, saleté, peinture écaillée), la même pour tous les assets.
3. **Le masque** : il dit où l'usure apparaît. Soudures, bas de la pièce, vis, bords.

**Intensité** : un seul réglage par objet, de 0 (propre) à 1 (très abîmé).

**Images de contrôle** : toujours à 0, à 0,4 et à 1.

**Exception** : les objets rouillés par nature (vieille tôle, fers à béton) gardent leur rouille dans la base.

La règle vaut aussi pour les assets déjà faits : on corrige leurs matières, on ne refait pas leur forme.

### Comment c'est fait

- **Un seul fichier pour l'usure** : `ModelesBlender/Matieres/Usure.blend` (fabriqué par `Outils/faire_usure.py`). Il contient la rouille, le bois nu, le mortier et la terre cuite. Les fichiers de pièces le **lient** : corriger la rouille là-bas la corrige partout.
- **Un seul nombre par pièce** : la propriété `usure` de l'objet racine (0,4 par défaut). Les morceaux, les versions allégées et les traces sur le mur la suivent.
- **Masque** : la couleur des points `Masques` (rouge : arêtes, bas, vis ; vert : creux et soudures ; bleu : eau), plus la carte `_Usure` pour les carreaux, les grilles soudées et les objets scannés.
- **Objets scannés** (borne à incendie, fût, jerrican, armoire électrique) : la rouille et les éclats de la photo sont retirés de la base et mis dans le masque (`Outils/separer_scans.py`).
- **Contrôle automatique** : une pièce sans réglage, ou qui recopie l'usure au lieu de la lier, est refusée.

### Rouillés, bruts ou ruinés par nature (l'exception)

Vieille tôle ondulée, rideau de fer « Rusty », fers à béton, rails, ancres, canon, armature du store déchiré, murs des ruines. Le réglage n'y change que la saleté.

### Coulures de rouille (29 décembre 2026)

Une coulure part toujours d'une vraie tache placée au-dessus d'elle, jusqu'à 24 cm, et s'efface en descendant. Chaque pièce porte pour cela une carte UV de plus, `UVHaut` (où est le haut dans la carte d'usure). **Si on change les entrées du groupe `UsurePiece`, il faut refaire toute la bibliothèque**, sinon des pièces s'affichent blanches.

Décidé, pas encore fait : séparer le réglage en deux, **dégradation** (peinture écaillée, rouille, coulures) et **saleté** (poussière, crasse, eau).

### Notation des pièces (règle du 29 décembre 2026)

- **Note minimum : 12 sur 16, aucun 0** (abaissée de 13 à 12 le 30 décembre 2026). Une note obtenue avec l'ancienne règle, sans les photos propres, ne suffit pas : le modèle est renoté.
- Le critère **Usure** se juge sur l'image à **0,4**, jamais sur la version propre à 0.
- Les **sept autres critères** se jugent sur les deux versions, à 0 et à 0,4. Si elles diffèrent, la plus basse compte.
- Le juge reçoit donc deux photos de plus : `11_propre_50cm.jpg` et `11_propre_3m.jpg`.

### Tissus : linge, rideaux, bâches, auvents, parasols (règle du 29 décembre 2026)

Seulement les pièces déjà dans la liste, aucun nouvel asset.

- **Carte d'épaisseur** : claire où la lumière passe, sombre sur les coutures, les ourlets et les plis.
- **Couleurs de points réservées au vent**, dans une couche à part : rouge = liberté de mouvement (0 aux accroches, 1 au bord libre), vert = décalage propre à chaque morceau.
- **Maillage régulier**, selon la taille : moins de 2,5 m, un point tous les 10 cm ; plus grand, un point tous les 20 cm, plus serré seulement près du bord libre.
- **Triangles de tissu** : 600 au maximum en `_LOD0`, environ 150 en `_LOD1`, une dizaine en `_LOD2`.
- **Plis au repos** issus d'une simulation, puis figés. Les petits plis passent dans la normal map.
- **Une seule épaisseur**, visible des deux côtés. Le tissu reste **opaque** : pas de vraie transparence.
- **Essai de translucidité** dans Blender, soleil derrière.

Comment c'est fait (`tn_kit/tissu.py`) :

- chaque nappe est simulée une fois (poids, souffle au début, accroches), figée dans `Matieres/_Tissus/`, puis relue ;
- une seule image d'épaisseur pour tous les tissus, `Tissus_Epaisseur.png`, lue par la couche `UVTissu` : aucune matière en plus. Après une construction : `tissus_composer.py` ;
- la couche de couleurs s'appelle `Vent`. Elle est à part : les couleurs de l'usure ne changent pas ;
- le plafond de triangles passe avant l'espacement des points : une toile de 6 m a des points un peu plus écartés que 20 cm ;
- au LOD2, une corde à linge compte deux triangles par vêtement : elle dépasse un peu la dizaine ;
- un tissu peut s'écarter de la liste de 9 cm au plus en **profondeur** : un vrai pli a une profondeur, l'ancienne toile plate n'en avait pas. Largeur et hauteur restent tenues ;
- `soleil_derriere.py` fait l'essai de translucidité, soleil devant puis derrière ;
- le tapis, la nappe de table, les drapeaux et les vêtements des étals ne sont pas dans la règle : inchangés.

### Tôle peinte : rien de peint dans la couleur (29 décembre 2026)

La matière commune du fer peint gardait des piqûres et des traînées du scan dans sa couleur : une tôle propre faisait plâtre. Elles sont retirées à la source. La tôle a maintenant des creux très larges, visibles seulement au reflet.

### Imperfections à ajouter (décidé le 30 décembre 2026, pas encore fait)

À faire après la validation des modèles témoins. Photos sous licence libre, aucun nouveau modèle. Garder des murs calmes : pas tout partout.

**Dans la matière, sous Blender** (dépend de la forme de la pièce) :
- air marin : métal piqué, sel dans les creux, peinture cloquée ;
- soleil : couleurs passées ;
- mains et passage : crasse autour des poignées, bas de porte noirci.

**Images posées dans Unity** (dépend du lieu ; ici on prépare seulement les images) :
- dégâts des eaux : auréoles de plafond, moisissures, algues et mousse ;
- réparations : raccords de peinture et de ciment ;
- restes d'affiches et de colle, graffitis inventés, sans marque ni vrai nom ;
- sols : huile, chewing-gums, traces de pneus, eau sale ;
- fumée et graisse, traces de feu.

Les impacts de balles existent déjà dans Unity : on n'y touche pas.

### Tour de notes des témoins (30 décembre 2026)

- **Seuil à 11/16 sans aucun 0**, demandé par l'utilisateur pour aller plus vite. En échange, il vérifie tout après coup sur `docs/Planches_Realistes/VERIFICATION.html`.
- **Cinq photos par modèle au lieu de huit** pour le juge. Les trois autres sont faites après validation.
- **Ce qui coûte du temps** : les pièces qui remplissent toute l'image (climatiseur, enseigne, garage), trois fois plus lentes. Débruiter avec la carte graphique ne gagne rien.
- **Verrou sur la file** (`lot5.sh`) : trois Blender ont tourné ensemble une à deux minutes, à cause d'une attente mal écrite. Ce n'est plus possible.
- **Fentes noires des moulures** : en grignotant les arêtes, les deux bords d'un filet étroit pouvaient se croiser et retourner la face. Corrigé dans `finition.py`, à contrôler avec `atelier/fente.py`.
- **Auvent** : les bras traversaient la toile. Leur coude se règle maintenant sur la toile mesurée.
- **Plis cassés** (`cuire_froisse.py`) : une toile de 1,2 m simulée dans un cadre trop petit. Sert à toutes les toiles.
- **Linge mouillé** : vraie simulation, à la place de bosses calculées.
- **Eau** : la bassine a sa matière, `TN_Water_Soap`. `TN_Water` (fontaine) ne change pas : l'utilisateur écrira son propre script d'eau dans Unity.
- **Fruits** : la coupe sous le tas était calculée dans le mauvais repère, d'où des coquilles vides. Ils sont entiers ; calibre et maturité varient. L'étal passe à 62 000 triangles au plus (il était à 40 000), les versions allégées prennent le relais de loin.
- **Orange** : le rendu délave un orange trop vif vers le rose. Partir d'une teinte plus jaune et plus sombre.
- **Bassine** : dix notes avant 11. Ce qui a débloqué : un motif de tissu, des bords de linge sous l'eau, une eau claire. Répéter de petites retouches ne faisait rien gagner.
- **GitHub** : connexion à environ 22 Ko/s en envoi, un envoi de plus de 1 Mo peut être coupé (erreur 408). Découper en petits commits (`atelier/envoi.sh`).
- **Facettes retournées** : la lumière de quelques petites faces sous les avancées était à l'envers. `finition.py` reprend celle de la face ; plus aucune sur les 205 façades.
- **Traits en éventail** : une plaque de pierre découpée en longs triangles reçoit une arête usée sur chacun. Dessiner de vraies pierres d'arc, pas une plaque trouée.
- **Usure à 0,4** : renforcée, elle se confondait avec le neuf.
- **Planches** : environ 30 secondes par image. `planche.py --petits=1` agrandit les pièces de moins de 60 cm ; `planche_toutes.py` fait la page numérotée.
- **Relecture des planches** : le budget de triangles abîmait quelques pièces (socle à 8 pans réduit à 4, vitrine vidée de ses gâteaux, arbre sans feuilles). Regarder `niveau` dans le journal de construction : à 7 ou plus, vérifier l'image et relever le budget dans `trier.py` seulement si la perte se voit.
- **Formes à pans voulus** : jusqu'à 8 côtés, `core.py` ne les simplifie plus.
- **Murs à deux tons** : un linteau ou un angle dans le même plan qu'un grand mur prend maintenant la matière du mur (`finition.py`).
- **Arcades et claustras** : elles sont elles-mêmes le mur ; le mur d'essai au même endroit les cachait sur les photos. Les fenêtres murées ont maintenant un vrai trou derrière elles.
- **Limite des tissus** relevée avec l'accord de l'utilisateur : bassine 6 300 / 1 800 / 120 triangles, 1 300 pour auvents, charrettes, kiosque et store.
- **Page des 913 pièces** : complète, relue catégorie par catégorie. Étiquette « prêt » ou « à refaire » selon l'âge des photos par rapport au modèle (`planche_toutes.py`).
- **Mémoire** : un rendu de planche prend 1,9 à 2,4 Go. `planches.sh` attend 3,5 Go libres et s'arrête sous 3,3 Go au lieu de lancer quand même.
- **ROOF, SHOP, STREET reconstruites** : 180 pièces sur 180 reçues au contrôle, photos refaites (linteau, coupole verte, oranges, bornes).
- **L'utilisateur ne vérifie pas les 913 pièces** (trop long). À la place : `docs/Planches_Realistes/SELECTION.html`, 20 pièces à 50 cm et 3 m (`planche_verif.py --choix`) ; chaque remarque s'applique à toutes les pièces du même genre.
- **Notes par agents, à la demande de l'utilisateur** (20 pièces parmi les plus risquées, seuil 11/16 sans zéro) : 8 reçues au premier passage, **14 sur 20 après correction**. Notes dans `docs/Preuves/notes.json`.
- **Sous la barre** : balcon à claustras 10 et brasero 10 (retouchés après la note, pas renotés), enseigne 10, parasol de paille 9, bougainvillier 9 (plantes gardées), vieux canapé 8.
- **Corrections communes** : murs percés d'un seul enduit (`finition.py`, `core.py`), clous de porte allégés pour survivre à la simplification, festons arrondis et poteaux reculés, canapé arrondi avant cuisson, kiosque meublé.
- **13 familles reconstruites** (BALC DOOR WIN FACADE ROOF RAIL SHOP STREET TERR AWN DET LIFE SIGN) : toutes les pièces reçues au contrôle. Photos de la grande page à refaire pour ces familles, sauf AWN et BALC.
- **Vitre** : trame très légère dans le reflet des photos d'essai, cause pas trouvée (ni l'image de relief, ni l'agrandissement de la photo de rue). À regarder dans Unity.
- **Unity** : ville recalculée, les 228 commerces sont dans le bâtiment prévu. Série complète sans fenêtre : 2 937 OK, 71 échecs ; les essais ratés relancés avec une fenêtre : 299 OK, 1 échec (`RespectEtPeur`), qui passe relancé seul (6 OK). Lancement : `EssaisSansFenetre.Lancer -essais …`, avec une fenêtre pour la souris, le tir, les photos et le son.
- **Objets utilisables** : règles dans `docs/OBJETS_INTERACTIFS.md`, liste dans `docs/ASSETS_A_TROUVER.html`, code dans `tn_kit/g_objets.py`, famille ITEM. Première pièce : la caisse enregistreuse, en cours (chiffres et serrures à corriger).
- **Pharmacie** : 19 pièces (`tn_kit/g_pharmacie.py`) : comptoir, rayon vide ou plein, rangées de produits, colonne et tiroirs, réfrigérateur et sa porte, médicaments, tensiomètre. Caisse corrigée. Les objets ITEM sont réglés à 0,10 d’usure au lieu de 0,4 : ils sont à l’intérieur. 29 pièces sur 29 reçues au contrôle, pas encore notées par un juge.
- **Tri de toutes les pièces par six juges** (30 décembre 2026, sur les photos de la page) : 942 pièces, **459 bonnes, 409 douteuses, 58 ratées, 16 trop peu visibles**. Détail pièce par pièce : `docs/Preuves/tri_juges.json`. C'est un tri à distance, pas une note sur 16. 11 des 35 pièces déjà validées sont critiquées. Ordre des corrections : causes communes (vitres, courbes, carrelage, peinture, pierre, verre cassé), pièces ratées, plantes, puis vraie note avec photos de près.

## La lumière (`docs/LUMIERE.md`)

- **Étape 1, qualité** : `CapacitesRendu`, trois fiches `Resources/Reglages/Lumiere`, `LumiereDuJeu` qui les pose sur URP et rend tout en partant. Forward+, HDR, Linear et DirectX 12 étaient déjà là.
- **Attend Unity 6.7** (le projet est en 6000.6.12) : rebonds (partie 4), reflets dans l'image (partie 5), AgX, contact précis, DLSS. Un seul endroit les ouvre : `CapacitesRendu`.
- **Mesures** : dans l'éditeur, en 1920 × 1080, avec et sans, faute de pouvoir construire le jeu pendant que l'éditeur est ouvert. Résultats dans `docs/LUMIERE_MESURES.md`.
- **Étape 2, tri par la carte graphique** : mesuré, plus lent de 1 à 2 ms sur ce PC, donc coupé. Les deux premières mesures étaient fausses (Unity le refusait en silence) ; l'essai `LumTri` vérifie maintenant qu'il tourne.
- **Étape 3, clarté des matières** : menu `Tunis Noir > Lumière > Contrôle des matières`. 20 teintes corrigées, six `Metallic` intermédiaires ramenés à 0 ou 1. Aucune texture touchée.
- **Laissé tel quel** : la 406 (10 matières un peu sous 3 %, demande de ne pas toucher à l'apparence des véhicules), et avec l'étiquette `HorsControle` les cheveux, le fond du trou et le sachet noir, dont la texture est noire. Les shaders de la ville ne passent pas dans l'outil : leurs couleurs sont dans leur palette.
- **Étape 4, soleil et ciel** : `CielTunis` calcule la course, la force et la couleur ; `JourEtNuit` et `CielMeteo` s'en servent (pas de second gestionnaire). Heures du tableau vérifiées à 2 minutes près. Couvert × 0,25, sable × 0,4.
- **Choix** : le ciel et l'ambiance restent calculés à chaque image, et non 4 fois par seconde : c'est ce que faisait déjà la météo, et cela ne coûte rien.
- **Étape 5, ombres** : distances, cascades et bords par qualité ; plus d'ombre au-delà de 25 m sous 30 cm (`PetitesOmbres`). Contact : même image, **4 ms de moins** par image.
- **Ombres simplifiées** : entre 40 et 150 m, la ville projette le volume du bâtiment ; de près, ses vrais murs, pour l'ombre des embrasures. `OutilOmbreSimple` sert aux autres modèles. Pas encore vu sur de vraies façades : l'avenue est en blocs gris.
- **PNJ et voitures** : une voiture projette l'ombre de son niveau de détail du moment ; les personnages n'ont pas de version allégée.
- **Étape 6, exposition** : `ExpositionJeu` est seul à toucher `Post Exposure`. Les yeux qui s'habituent (`LumiereConduite`) marchent aussi à pied, la chaleur de la canicule passe par lui. Neutral, halos, grain 0,08, tramage. Réglage `luminosite` dans `OptionsDuJoueur`.
- **Essais** : le banc coupe `ExpositionJeu`, comme il coupait déjà le jour et la nuit ; les essais `Lum…` le rendent.
- **Étape 7, ambiance** : trois couleurs dans toutes les scènes, le sol à 60 % du ciel. `ZoneInterieure` : ambiance à 15 %, objet par objet (la pièce reste sombre vue de la rue), passage de 1,5 m, image éclaircie de 0,8. `GroupesLumiere` : une lampe d'intérieur n'éclaire que sa pièce, sauf porte ouverte.
- **À savoir pour poser une pièce** : la boîte couvre l'intérieur et son plâtre, pas le mur de façade, sinon la façade s'assombrit côté rue.
- **Contact** : intensité ramenée de 0,4 à 0,24, il faisait un trait noir dans les coins.
- **Rayons** (étape 10) et **reflets dans l'image** : sautés, Unity 6000.6 ne les a pas.
- **Étape 8, lampes** : `LampeVille` et cinq fiches ; `GestionnaireLampes` garde 32 vraies lampes au plus, les autres deviennent une tache au sol, puis un point. 1 lampe sur 25 en panne, 1 sur 60 hésite, une lampe cassée le reste 3 jours. `Gyrophare` est prêt, sans police pour s'en servir.
- **Étape 9, phare au coin de rue** : la lumière d'une voiture cachée arrive sur le mur avant elle, avec les ombres.
- **Choix** : aucune lampe posée dans la vraie ville, cela viendra avec la carte. Les fenêtres existaient déjà dans le shader de la ville : seules les heures ont été réglées.
- **Reste** : l'appareil photo du téléphone travaille en 8 bits, les taches au sol y sont plus pâles.
- **Étape 11, reflets** : sondes fixes (une par pièce, une par rue) refaites une à la fois quand le moment change ; une sonde suit la voiture du joueur. Les reflets en temps réel étaient coupés dans les réglages du projet : `LumiereDuJeu` les ouvre pendant le jeu et rend la valeur. Sur la voiture blanche, l'effet se voit très peu.
- **Étape 12, air et tissus** : cônes (12 au plus), jour qui entre par une ouverture (`RayonDeJour`), reflets d'objectif, shader `Tunis Noir/Tissu` (le store de la scène `Essai` l'utilise). Visibilité par beau temps 8 000 m et par vent de sable 300 m, comme dans `LUMIERE.md` et non `METEO.md` ; soir de canicule 3 000 m.
- **Lampes** : une lampe qui apparaît en pleine nuit est déjà chaude.
- **Étape 13, image reconstruite** : `TailleImage`, 60, 67 ou 77 % selon la qualité, adaptée toute seule. Seule la caméra du joueur est réduite. Quand la caméra tourne vite, la voiture rend son vrai mouvement, sinon elle laisserait une traînée.
- **Étape 14, éclairement** : `Eclairement`, sept rayons cinq fois par seconde. Il remplace la règle de la nuit pour la reconnaissance et les témoins du joueur : un témoin à 10 m, la nuit sous l'orage, passe de 40 à 24 (l'essai `RueMeteo` suit la nouvelle règle). `VueDUnGarde` est prête, mais aucun garde n'utilise encore de distance de vue.
- **Étape 15** : `OmbrePortee` et `GuetDOmbre` (à poser sur un garde à pied), `SourcesEblouissantes` et `Ebloui` (2 s, puis 6 s de repos), `CompteurElectrique`. Pas de police ni de rideau de magasin : seulement des événements. Le conducteur ébloui est aussi un événement : la conduite reste en lecture seule. Une personne gênée par le soleil détourne la tête, elle ne se déplace pas.
- **Étape 16, moments** : `OmbreTrottoir`, `PhareEtLamparos`, `RueDeMariage`, `YeuxDeChat` (aucun chat dans le jeu), télés ensemble les soirs de match, réaction d'un passant à une coupure. Sons de soupir et d'applaudissements : à trouver. À poser sur la carte plus tard.
- **Étape 17, qualité** : `ChoixDeQualite` mesure vingt secondes de nuit, une seule fois. Réglages dans `OptionsDuJoueur` ; il n'y a pas encore de menu, seulement le panneau F10.
- **Grande vérification : commencée, pas finie.** Arrêtée pendant le premier lot (`Lum*`). Deux échecs, `OmbresDuSoleil` et `PiecesEtAmbiance` : lancés après une mesure sur l'avenue, ils restent dans la scène de La Goulette au lieu d'`Essai`. À corriger : revenir dans `Essai` après `SurLAvenue`, ou lancer ces mesures à part.
- **Prochaine étape** : corriger cet enchaînement, relancer tous les essais par lots, puis la liste « Tests » de `LUMIERE.md` et les budgets par niveau de qualité. Les essais de son (`Vie`, `Melange`) sont à lancer son ouvert.

## 31 décembre 2026 : nouvelle version de LUMIERE.md, puis le ciel (CIEL.md)

- **LUMIERE.md, changements** : `Courant` s'appelle maintenant `ReseauElectrique` et coupe aussi un seul immeuble (le compteur passe par lui). Rideau de commerce après 2 min réelles, ombre des trottoirs toutes les 30 s, qualité automatique à 75 et 60 images par seconde (temps de calcul, pas cadence de l'écran). Visibilité et lumière de `METEO.md` rendues : 10 km au grand soleil, 150 m dans le sable.
- **Ciel, étapes 1 à 9** : `Astres` remplace `CielTunis` ; `Lune` (âge sauvegardé, verrou de mission) ; `Atmosphere` (trois tables) ; `CarteNuages` et `NuagesCiel` ; `HorizonCiel`, `LueurVille`, `Etoiles`, `PresagesCiel`, `DetailsCiel` ; fiches `FicheCiel` et `QualiteCiel`. Panneau F6.
- **Choix** : l'ozone absorbe plus le rouge que dans l'article d'origine (rouge d'un écran, 610 nm au lieu de 680), sinon l'heure bleue était violette. La clarté générale du ciel suit une courbe, ses couleurs viennent du calcul. Dans la rue, la force de l'ambiance reste celle de `LUMIERE.md`, sa couleur vient du ciel. L'horizon jaune avant le sable est celui de `MurDeSable`. Vers le centre-ville : 255°, réglable sur `LueurVille`. Le groupe électrogène n'existe pas encore.
- **Manque** : les anciennes photos de nuages ne servent plus au ciel, elles sont gardées. Origine de `Lune.jpg` à retrouver.
- **Vérifié à la fin** : ciel, lumière, météo, orage, vent, neige, inondation, route mouillée. **Pas relancés**, à la demande : saluts, nage, portes, téléphone, radio, armes, La Goulette et le reste, que ce travail n'a pas touchés.
- **Reste à corriger** : la nuit de neige a un sol trop bleu sous un ciel brun. `OmbreQuiTrahit` (un garde remarque l'ombre) échoue de temps en temps, 2 fois sur 7, cause non trouvée. Pluie : 1,6 à 1,9 ms pour 1,5. Déluge avec 25 passants : 19,5 ms pour 16,7 (18 à 22 avant). Lumière en qualité basse la nuit : 3,1 ms pour 2,5. Vent à 130 km/h (`Vent`) : à relancer son ouvert.
- **Pas vérifié** : liste « Tests » de `CIEL.md` et de `LUMIERE.md` non cochée ligne par ligne ; panneau F6 et boutons de photos à essayer en jouant.

## 31 décembre 2026 : retours en jouant (caméra, gestes, fluidité)

- **Caméra à pied** : 15 % plus proche partout, sauf en visée. **Messages** « monter dans la voiture » et « la voiture s'arrête » retirés.
- **Genoux** : ils ne partent plus sur le côté à l'arrêt (16 cm, ramené à 0,5 cm).
- **Roulade** : deux animations provisoires. En course, plongeon puis roulade avant (Quaternius, CC0). Après une chute de plus de 2,5 m, même sans courir : pieds d'abord, puis roulade au contact du sol (CMU). Pas la place devant, ou pas de sol au bout : il se reçoit sur ses pieds, une main au sol. Cela remplace la règle « 3 à 5 m, en sprint » de `DEPLACEMENT.md`.
- **Élan** : sans toucher au stick, il fait deux pas de plus en plus lents après une roulade. Un ordre, un mur ou un vide l'arrête.
- **Sortie d'une voiture qui roule** : roulade sur le flanc ; distance et nombre de pas selon la vitesse. Au-delà de 30 km/h, il s'effondre, comme avant.
- **Grimper** : de 2,4 à 3,3 m, il pose un pied contre le mur, pousse, attrape le bord et se hisse. Le pied est tenu sur le vrai mur. Coûte 18 de souffle.
- **Allures** : `CourbeAllure`, l'effort monte et se relâche en 0,2 s au lieu d'arriver d'un coup ; fondu de 0,28 s entre les animations. L'arrêt est donc un peu plus long que dans `DEPLACEMENT.md` (sprint 2,1 m au lieu de 1,5). Réglages : `douceurDepart`, `douceurArret`, `fonduDesAllures`. De la course à la marche, un pas de plus (`freinageVersLaMarche`).
- **Chargement** : `EcranDeChargement`, écran noir au lancement. Il prépare chaque matière (75 à La Goulette), fait un tour de caméra, attend le sol sous le joueur, laisse les corps se poser, puis fondu. 3,6 s mesurées à La Goulette ; plus long la première fois qu'un shader est compilé. Dans l'éditeur, plus d'objets bleus : on attend le shader. Les essais n'y passent pas.
- **Après la roulade en course**, il retrouve son sprint en 0,3 s au lieu de 0,1 s : effet voulu de l'adoucissement.
- **À surveiller** : au couvert, tir à l'aveugle au coin gauche, une jambe a dépassé une fois sur deux essais. Cause non cherchée.
