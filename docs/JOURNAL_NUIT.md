# Journal de travail (depuis la nuit du 26 décembre 2026)

## Bilan : les routes et les ponts de toute La Goulette (29 décembre 2026)

Sources : `LA_GOULETTE_ROUTES.md` et l'export OpenStreetMap, lus en entier. Détail dans `docs/VILLE.md`.

- **Toutes les rues refaites** : carrefours arrondis d'un seul morceau, îlots et ronds-points gardés, bordures, caniveaux, ruelles creusées au milieu, marquages usés, passages du TGM à plat, ralentisseurs.
- **Ponts du canal de Khereddine** : ils n'existaient pas, on ne pouvait pas aller à Khereddine en voiture. Cinq ponts routiers et deux pour le TGM. Place réelle ; hauteur et parapets provisoires.
- **603 bâtiments ajoutés**, contours vus par satellite. Hauteurs mesurées partout où c'est possible.
- **Réseau pour la circulation** : 650 rues reliées, avec sens uniques, stops et priorités. 89 laissées de côté. Aucune voiture ne roule d'office.
- **Essais** : tous les groupes de La Goulette réussis sur la version finale, conduite sur les passages du TGM et les ralentisseurs comprise. Avenue à l'arrêt : 6,6 ms par image. À 130 km/h : 16,6 ms en moyenne, 2 images de plus de 34 ms.

### À savoir

- **À vérifier par l'équipe** : 107 rues trop étroites ou qui passent dans un bâtiment, et 48 coins de murs de la carte qui avancent de plus de 50 cm sur une chaussée, jusqu'à 2,5 m impasse Remada. Rien n'a été déplacé. Liste avec les positions dans `docs/Cartes/RAPPORT_VILLE.md`.
- **Écartés** : deux contours satellite, S084 et S269, posés surtout sur une rue. 28 autres ont été recoupés pour laisser passer la rue.
- **Corrigé, vieux défaut de la nage** : déplacé pile au moment d'entrer dans l'eau, le personnage restait figé. Un essai refait ce cas.
- **Corrigé** : près d'un ralentisseur, le milieu de la rue s'affaissait de 2 à 3 cm et la bosse paraissait trop haute.
- **Corrigé, voiture calée dans l'eau** : quand les deux voisins arrivaient du même côté, le premier bouchait le passage du second, et un seul poussait.
- **Essai qui peut échouer par hasard** : « une tempête de sable en bouche deux ou trois ». Les déchets du jour peuvent en boucher une de plus, donc quatre. Le jeu est bon, l'essai ne le prévoit pas.
- **Panneaux de circulation** : leurs places sont dans `docs/Cartes/SIGNALISATION.csv`, aucun n'est posé en 3D.
- **Le PC a planté, très probablement à cause de moi**, dans la nuit du 28 au 29 décembre. Un de mes calculs de sol tournait sans fin et Unity a pris 30 Go de mémoire. Aucun fichier abîmé. Ce calcul a maintenant une limite fixe, il a été essayé hors d'Unity sur 400 cas tordus, et un gardien met Unity en pause au-dessus de 8 Go.
- **Exports OpenStreetMap** (`export (1).geojson` et `export.osm`, ce dernier du 29 décembre, rien de nouveau dedans) : leurs 804 rues de La Goulette sont les mêmes que celles du jeu. Le reste est hors de la ville et n'a pas été pris, comme le grand pont Radès-La Goulette.

## Bilan : les rues de La Goulette, d'après le document PGES

Source : PGES du projet de voirie et de drainage, commune de La Goulette, octobre 2017, 87 pages lues, photos comprises. Détail dans `docs/VILLE.md`.

- **Chaque rue a un nom, en français et en arabe** : 212 rues. 90 viennent de la carte, 1 du document, **121 sont inventés** et marqués comme tels. Les 278 petits accès disent quelle rue ils desservent.
- **655 plaques de rue provisoires** : 434 sur des murs, 156 poteaux qui en portent une ou deux. En arabe et en français. Tout tient dans deux prefabs, à remplacer par le modèle Blender (mode d'emploi dans `docs/VILLE.md`).
- **Nom à vérifier** : la carte écrit « Impasse Apolon » en français et « نهج مجردة » (Medjerda) en arabe pour la même rue. Je n'ai pas choisi à ta place.
- **Dossier d'urbanisme lu.** Données publiques téléchargées pour La Goulette : 605 bâtiments manquants trouvés, 973 hauteurs mesurées ou connues. Carte dans `docs/Cartes/CARTE_A_VALIDER.html`. Appliqué à toute la ville le 29 décembre.
- **Largeurs du document retrouvées dans le jeu**, mesurées d'une bordure à l'autre : République, Mohamed Ali, Skolly et Travail 6 m, Bahreïn 8 m, à 5 cm près.
- **État des rues** : bitume propre, usé ou en écailles, 36 nids-de-poule de 3 à 6 cm qui se remplissent quand il pleut, béton fissuré rue de Soliman, bordures rouges et blanches avenue de la République.
- **Maisons de plain-pied** : c'était 0 dans les quartiers d'habitation, alors que le document dit « la majorité ». Maintenant 62 % à La Goulette Neuve, 67 % à Khereddine, 52 % à la Petite Sicile. Seulement 35 % au Casino, où les maisons sont collées à des immeubles.

### À savoir

- **Pas trouvées sur la carte** : impasse Sidi Errayesse, rue El Anbar, rue Omar Ibn Khattab.
- **À confirmer** : la « rue premier juin » du document. Je l'ai placée sur la grande avenue double de la Petite Sicile, d'après une adresse publiée. Le petit bâtiment du transformateur, rue de Marrakech, est aussi une supposition.
- Le document cite les rues abîmées sans dire où sont les trous. Leur nombre et leur place sont choisis par moi. Dans les rues très étroites, il y en a moins : 1 rue de Marrakech, 2 rue Ali Trad.
- **Corrigé, vieux défaut** : les fissures du bitume ne se voyaient plus nulle part, la moitié d'une ligne de la matière s'était retrouvée dans un commentaire.
- **Corrigé** : la rue Ibn Khaldoun est en béton sur la carte, le jeu la mettait en bitume.
- **Corrigé** : le PC s'est coupé pendant qu'Unity préparait la mer, la montagne et les échelles. Unity avait mis ce fichier de côté sans rien dire, et la scène n'avait plus de mer. L'outil le fait maintenant refaire tout seul, et prévient s'il n'y arrive pas.
- **Mémoire** : Unity monte à 6 Go pendant les essais, sur 14 Go. Un paquet d'essais a été coupé par manque de mémoire, puis refait en petits morceaux.
- **Essais** : tous ceux de La Goulette réussis. Rue abîmée vue de près : 5,1 ms par image. À 130 km/h : 16,6 ms en moyenne, 2 images de plus de 34 ms.

## Bilan : La Goulette en blocs gris

Scène : `Assets/Scenes/LaGoulette.unity`. Mode d'emploi : `docs/VILLE.md`.

- **La ville** : 1169 bâtiments de la carte, en blocs gris, à la bonne place. Rues, trottoirs, caniveaux, plage, quais, mer, Boukornine.
- **Chaque bloc dit ce qu'il est** : immeuble, maison, villa, banque, café, école… et d'où vient l'information. Carte à ouvrir : `docs/Cartes/LIEUX.svg`.
- **Seulement La Goulette** : autour, une plaine grise et vide.
- **Mis de côté, pas effacé** : les façades détaillées (images dans `docs/Cartes/Detail/`). Leurs pièces et leurs images, 130 Mo, sont seulement sur ce PC.

### Pas fait, ou à savoir

- **Seulement 235 blocs sur 1169 viennent de la carte.** Pour les 934 autres, c'est supposé d'après la rue et la taille : 773 logements ou annexes, et 161 commerces ou autres lieux inventés. Ils sont marqués « supposé », en pâle sur la carte.
- **15 hauteurs seulement** viennent de la carte. Les autres sont estimées.
- **La nuit est presque noire** : les blocs n'ont pas de fenêtres et il n'y a pas de lampadaires.
- À 130 km/h : aucun bâtiment en retard, mais quelques images à 40 ms.
- **Corrigé : 2 échelles de quai sur 5 ne servaient à rien**, elles montaient contre le mur d'un hangar. L'ancien essai disait « réussi » à tort : il comptait un temps dépassé comme une réussite.
- **Les bords des flaques sont en dents de scie** à certains endroits de la chaussée. À lisser.
- La voiture a été essayée sur 267 m d'avenue, pas sur toute la ville.
- **Unity s'est figé** pendant que mon outil effaçait des carrés un par un : il relisait tout le projet à chaque fois. Ils sont maintenant effacés d'un coup.

## Bilan : flou de vitesse et vie de la voiture

Les deux documents sont codés et envoyés :

- **FLOU_DE_VITESSE** : 11 étapes sur 11.
- **VIE_DE_LA_VOITURE** : 6 étapes sur 6.
- **Terrain de test** : `Assets/Scenes/TerrainDeTest.unity`, avec tous les éléments à essayer côte à côte.

**La conduite n'a pas changé** : sur le même trajet de 172 m, 0,0000 m et 0,000 km/h d'écart avec la mesure faite avant ce travail.

**Tests** : les 320 essais ont tous été lancés à la fin, par paquets, soit environ 2 650 vérifications. Rien n'échoue encore. Ce qui avait échoué en route :

- Les essais d'avant comparaient le corps à la place calculée de la voiture, alors que l'image la montre un peu plus loin (affichage fluide). Ils mesurent maintenant sans ce décalage. Un essai ajouté vérifie ce qu'on voit vraiment : le corps reste à 0,7 cm près sur son siège.
- Le petit défaut de la voiture d'essai (un phare plus faible, par exemple) faussait d'autres mesures : il est coupé pendant ces essais-là.
- L'essai des sonneries cherchait la dernière ligne des réglages, qui est maintenant « En voiture ».
- Embouteillage : l'essai dépendait du hasard, parce que le conducteur patiente quand il bat la mesure de la radio. Les deux cas sont maintenant essayés exprès.
- Deux échecs vus une seule fois, réussis au passage suivant : un passant qui marche trop vite, le vent à 130 km/h couvert par la radio. Cause non prouvée.

### Pas atteint, ou pas vérifié

- **Le flou coûte 1,6 ms le jour et 1,8 ms la nuit** sur la puce graphique intégrée de ce PC, pour une limite de 1 ms. Le reste coûte 0,5 ms au plus. Le flou se règle ou se coupe dans le téléphone.
- **Les sons sont mesurés, pas écoutés** : volume et timbre à juger à l'oreille.
- **La vibration de la manette** n'a pas été sentie en main.
- **Cinq personnes au volant** pour voir si elles remarquent le petit défaut : à faire avec de vraies personnes.
- **Voix pendant un accident** : rien ne sature (crête à 0,31), mais aucune voix d'appel n'est encore enregistrée.
- **Pas de chat dans la rue** : aucun modèle gratuit assez réaliste trouvé, seulement des pigeons.
- **Linge, papiers et pigeons** ne sont posés que sur le terrain de test. À placer dans la ville.

### À essayer

1. `TerrainDeTest.unity`, puis F7 : le panneau coupe ou force chaque effet, un par un.
2. Dans le téléphone : Réglages, puis « En voiture ».

## Bibliothèque de La Goulette (Blender, 29 décembre 2026)

**Prête dans Blender, pas encore branchée dans le jeu.** La ville utilise toujours les anciennes pièces.

- Fichier : `Modeles 3D/ArchiLibrary_Goulette/Source/ArchiLibrary_Goulette.blend`. L'original `ArchiLibrary_Blender` n'a pas été modifié.
- **1 006 modèles différents** : 310 anciens refaits, 696 nouveaux. L'original comptait 906 pièces, mais 328 vrais modèles une fois retirées les copies ouvertes, fermées, fixes et cassées.
- Une seule version par objet, qui s'ouvre. 72 modèles ont d'autres couleurs possibles, sans copie.
- Vitres transparentes et séparées. 9 vitres déjà cassées pour les maisons délabrées, au lieu de 790.
- 84 textures 2K (6 en 4K) avec normale et relief, toutes CC0 : `TEXTURES_GOULETTE.csv`. Aucune texture fabriquée.
- Listes : `INVENTAIRE_GOULETTE.csv`, `OBJETS_DES_PHOTOS.md`. Images : `Planches_Goulette/`.
- Contrôlé dans Blender : 21 lots, 0 défaut. Contrôlé dans un projet Unity vide : 105 modèles importés, tailles, formes abîmées, collisions et niveaux de détail justes (les écarts signalés venaient de l'essai lui-même : boîte sombre non comptée, mouvements comptés deux fois).
- Retirés : 15 gabarits de bâtiments gris, que le jeu n'utilise pas.
- **Reste à faire** : adapter `ImportPieces.cs` et `Catalogue.cs` aux nouveaux noms, ouvrir les volets et rideaux par le code, ajouter les nouvelles matières. Il manque la véranda d'angle en aluminium (photo 42).

## Bilan précédent : corps, réactions aux balles, téléphone

Tout ce que tu as demandé est codé et envoyé, sauf le taxi et la livraison, que tu as reportés :

- **ZONES_DU_CORPS** : 9 étapes sur 9.
- **REACTIONS_AUX_BALLES** : 9 étapes sur 9.
- **TELEPHONE** : 13 étapes sur 14.
- **Liste des touches** à droite de l'écran : faite.
- Avant cela : DEPLACEMENT (14), VOITURE (11) et RADIO.

**Tests** : la série globale a été lancée quatre fois en entier. Échecs, passage après passage : 54, 26, 13, puis 12 pour 2 460 réussites.

Les 12 derniers, repris un par un après correction :

- 6 venaient des essais eux-mêmes (temps réel contre temps accéléré, voiture déplacée par un essai d'avant, mains dans les poches). Corrigés, ils passent.
- 1 était un vrai défaut : une chaise attrapée en tombant ne bougeait presque pas. Elle bascule maintenant.
- 5 n'arrivent que de temps en temps et passent quand on les relance : la voiture bouge de 2 cm quand une portière se referme sur quelqu'un (2 échecs), une main s'écarte de 1,6 cm du volant au freinage, un avant-bras entre de 4 cm dans le sol au choc d'une chute lancée, un pied glisse de 15 cm à l'arrêt. Pas corrigés.

Je n'ai pas relancé la série entière après ces toutes dernières corrections, seulement les essais concernés. Les 170 anciennes vérifications (armes, vie, chute, roue) passent aussi, et le jeu compile en dehors de l'éditeur.

### À essayer, par ordre d'importance

Ouvre `Assets/Scenes/SampleScene.unity` (la ville et ses passants) ou `Assets/Scenes/Essai.unity` (terrain vide), puis lance le jeu. La liste des touches est à droite, F6 la cache.

1. **Le téléphone** : F le sort. Appelle quelqu'un, prends une photo (clic gauche), ouvre Chut, la Banque et la Météo. En conduisant, F l'ouvre sur son support.
2. **Tirer sur quelqu'un, zone par zone** : tête, bras, jambe, ventre. Il boite, lâche son arme, tient sa plaie, rampe ou tombe. F4, puis F4 encore : deux boutons font venir un passant ou un adversaire armé, un autre dessine les zones.
3. **Soigner un blessé** : approche-toi et maintiens E.
4. **Chut** : F5, « Chut : un marchand », puis écris-lui. Il répond, donne une heure et un lieu, et l'échange se fait en espèces.
5. **Écouter** : cris, impacts, sonneries, klaxons et distributeur ont été réglés sans oreilles. Dis-moi ceux qui sonnent faux.
6. **Monter en voiture de loin** : E à moins de 12 m d'une voiture que tu regardes. Bouge pour annuler.

### À placer dans la ville (je n'ai rien posé, c'est ton choix)

| Quoi | Où le trouver |
| --- | --- |
| Distributeur de billets | `Assets/Environment/Distributeur/Distributeur.prefab` |
| Autocollants et papiers de Chut | `Assets/Environment/Chut` |
| Lieux de rendez-vous | composant `LieuDeRendezVous` |
| Quartiers et zones sans réseau | composants `Quartier` et `ZoneReseau` |
| Garage, lampadaires | composants `Garage` et `LumiereDeNuit` |
| Combattants, casques, gilets | composants `CombattantPNJ` et `Protection` |

### Ce qui ne marche pas, ou pas assez bien

- **Visages** : aucun ne bouge. Pas de grimace, de sourire ni de lèvres qui parlent.
- **Appels** : pas de voix, seulement du texte. Les dialogues sont provisoires, comme demandé.
- **Police et secours** : la police ne suit pas encore le joueur, et aucune ambulance ni dépanneuse ne se voit.
- **Distinguer un blessé d'un mort** : à toi de juger sur `Logs/Photos/reaction_blesse_ou_mort.jpg`.
- **Animations provisoires** : la licence de la bibliothèque LAFAN1 interdit la vente. Elles doivent être remplacées avant la sortie (liste dans `A_TELECHARGER.md`).
- **Se relever** : parfois un petit à-coup de quelques centimètres au début.
- **Voiture** : roues qui patinent beaucoup au démarrage à fond (déjà là, pas touché) ; rétroviseur intérieur blanc.
- **Pas fait** : s'appuyer contre une voiture, conducteurs PNJ, carte du jeu.

La liste complète est dans « Problèmes notés », tout en bas.

### Mes choix principaux

- Le joueur garde des dégâts simples ; seuls les autres personnages ont des zones et des blessures. Les enfants ne peuvent pas être touchés.
- Le trot remplace la marche comme allure normale (Alt pour marcher).
- Le contenu de Chut, des messages et de l'horoscope est court et provisoire. Tout se modifie dans `Assets/Resources/Telephone`.
- Les sons du Glock viennent de ton mp3 : je ne connais pas leur licence, et le dépôt GitHub est public.

### Prochaine étape

Placer les éléments ci-dessus dans la ville, puis remplacer les animations provisoires. Taxi et livraison ensuite, quand il y aura plus d'éléments.

### À la sortie du jeu

Supprimer `Assets/Script/Interface/AideDesTouches.cs` enlève la liste des touches. Rien d'autre ne l'utilise.

### À savoir sur ton PC

- **Son de Unity coupé** à ta demande : clic droit sur le haut-parleur de Windows, « Mélangeur de volume », remets le son de Unity.
- `Assets/_Recovery` contient une copie de la scène d'essai, créée par Unity. Elle n'est pas envoyée sur GitHub et tu peux la supprimer.

Point de départ : étiquette Git `avant-nuit`.

## Avancement

| Partie | Étape | État | Tests |
| --- | --- | --- | --- |
| DEPLACEMENT | 1. Scène d'essai | faite | – |
| DEPLACEMENT | 2. Allures | faite | 54 vérifications réussies |
| DEPLACEMENT | 3. Caméra | faite | 33 réussies, dont 10 minutes au hasard dans les ruelles |
| DEPLACEMENT | 4. Gestionnaire d'états | faite | 31 réussies ; les lignes de « Cas précis » qui parlent d'un geste pas encore codé (grimper, nager, portes…) seront testées avec ce geste |
| DEPLACEMENT | 5. Modèle et animations | faite | 10 réussies ; 35 gestes en place, second modèle essayé |
| DEPLACEMENT | 6. Foulée et pieds | faite | 25 réussies : aucun pied ne glisse de plus de 2 cm de 0,8 à 6,5 m/s, 20 pas sur 20 bien posés dans l'escalier |
| DEPLACEMENT | 7. Regard et pivots | faite | 31 réussies |
| DEPLACEMENT | 8. Sauter, tomber, saut agressif | faite | 59 réussies |
| DEPLACEMENT | 9. S'effondrer et se relever | faite | 72 réussies : du dos et du ventre, à-coups sous 6,5 cm (le document demande 5), articulations dans leurs limites, bras qui protègent la tête |
| DEPLACEMENT | 10. Grimper, descendre, se rattraper | faite | 87 réussies : murs de 0,3 à 2,2 m, toits à 3, 5, 6 et 8 m, trois balcons, échelle ; les mains à moins de 2 cm du vrai bord |
| DEPLACEMENT | 11. Les mains, puis les portes | faite | portes simple, double, verrouillée, verrou fragile, bloquée ; pousser, tirer, coup d'épaule ; murs effleurés, rampe suivie, arme redressée près d'un mur. Suite complète : 837 nouveaux tests OK ; 2 échecs dus à la vraie souris du PC, OK une fois les tests isolés |
| DEPLACEMENT | 12. Le couvert | faite | murs de 0,9 à 2 m, coins gauche et droit, au-dessus, à l'aveugle, changement de mur. 123 vérifications propres au couvert, toutes réussies. Suite complète : 950 nouveaux tests OK et 12 échecs sur 3 gestes, qui passent tous quand on les relance (139 puis 183 OK, 0 échec). Anciens tests : 170 OK, 0 échec |
| DEPLACEMENT | 13. Nager, plonger | faite | Série complète : 1061 OK, 7 échecs (6 dans un même essai de couvert : le clic droit du banc avait été relâché ; 1 genou plié à 158° au lieu de 155° dans une chute). Les deux essais relancés seuls : 44 OK, 0 échec. Le banc remet maintenant aussi les clics. Anciennes suites : 170 OK, 0 échec |
| DEPLACEMENT | 14. Le corps vivant, les cas précis | faite | Série lancée en deux fois, car le PC manquait de mémoire et l'a coupée. Première partie : 995 OK, 1 échec (une main saute de 7 cm en se relevant ; relancé trois fois : 78 OK, 0 échec). Seconde partie : couvert 123, nage 106, corps vivant 75 OK et 1 échec (un geste d'attente au hasard pendant la mesure du souffle ; mesure corrigée, trois fois OK), cas précis 12, enchaînement 2, 1 000 commandes en 10 minutes de jeu sans blocage. Anciennes suites : 170 OK, 0 échec |
| VOITURE | 1. Préparer la voiture | faite | 25 réussies : 35 pièces mobiles, 41 points de contact, conduite identique au centimètre |
| VOITURE | 2. S'asseoir au volant | faite | 22 réussies : mains à moins de 1 cm du volant, deux personnages différents |
| VOITURE | 3. Le volant et les reprises de mains | faite | 11 réussies : butée à butée à 700°/s, toujours une main dessus, bras jamais croisés |
| VOITURE | 4. Le poids du corps et le regard | faite | 18 réussies : 1,2° par m/s² vers l'extérieur, ceinture qui retient, rétroviseur toutes les 6 à 12 s, marche arrière retourné |
| VOITURE | 5. Entrer et sortir | faite | 60 réussies, dont 100 entrées et sorties au hasard : jamais bloqué, jamais dans le décor |
| VOITURE | 6. Réponse de la caisse | faite | 28 réussies : 1 cm d'enfoncement, immobile en 0,8 s, jamais plus de 3 cm ni 1,5° |
| VOITURE | 7. Les gestes | faite | 78 réussies : clé, ceinture, klaxon, clignotants, phares, essuie-glaces, vitre, radio, frein à main ; le doigt touche chaque commande à moins de 0,5 cm près |
| VOITURE | 8. Le levier de vitesse | faite | 27 réussies : levier toujours sur le rapport réel, toujours par le point mort, main posée sur la boule dans les cinq rapports, départ sans retard. Série complète : 1185 OK, 1 échec (mesure des pieds à l'arrêt commencée trop tôt ; corrigée, 76 OK, 0 échec). Anciennes suites : 170 OK, 0 échec |
| VOITURE | 9. Les chocs | faite | 103 réussies : force mesurée à 4 % près contre un mur, 30 points sans ceinture et 12 avec à 10 m/s, éjecté par le pare-brise sans ceinture, assis avec, portière tordue rattrapée à 9°, mains du passant sur le capot au centimètre. Série complète : 1287 OK, 2 échecs. Le premier était une mesure du dos faussée par le geste vers le levier. Le second venait de la radio, qui surestimait les chocs. Les deux sont corrigés et relancés trois fois. Anciennes suites : 170 OK, 0 échec |
| VOITURE | 10. Sauter en marche, voiture retournée | faite | 60 réussies : il garde l'élan de la voiture, roule au sol jusqu'à 30 km/h, s'effondre au-delà (28,9 points à 49 km/h, 30 à 50), sort d'une voiture retournée en 3 s, sa tête ne traverse jamais la portière. Série complète : 1346 OK, 2 échecs (relevé ci-dessous, et portière tordue par erreur : corrigée). Portières, gestes, chocs et radio relancés ensuite : 506 OK, 0 échec. Anciennes suites : 170 OK |
| VOITURE | 11. Le passager et les gestes d'ambiance | faite | passager 28 réussies, ambiance 24, marche jusqu'à la portière 30 ; entrée habituelle 70, portes 34 et volant 11 relancés, 0 échec. Essais ciblés seulement, à ta demande : la série complète passe une fois, à la fin |
| RADIO | en entier | faite | 154 réussies : 3 stations, 113 morceaux, deux postes sur la même station au même endroit à 0,01 s près, portières et vitres qui étouffent, 20 voitures sans problème |
| ZONES | 1. Le calcul d'un impact | faite | 44 réussies : toutes les valeurs du document au centième près. Essais ciblés seulement : la série complète passera une fois, à la toute fin |
| ZONES | 2. Les zones sur une vraie personne | faite | corps 7 réussies, vrais tirs du joueur 11 réussies. Photos de face, de biais, de profil, de dos et au trot : les formes collent au modèle |
| ZONES | 3. Les organes | faite | 21 réussies : cœur et foie de face, de dos et de biais, chances de toucher du document retrouvées à 5, 10 et 20 m, bras devant le cœur |
| ZONES | 4. Crâne et cœur, armes faibles | faite | 43 réussies sur une vraie personne : mort nette et silencieuse, sonné 3 s, cible surprise, deux balles dans la même image, 200 balles en caoutchouc, enfant intouchable, sursaut de 0,3 s, tache qui grandit. Photos de la chute et de la main sur la plaie corrigées trois fois |
| ZONES | 5. Les bras | faite | 55 réussies : arme lâchée avec ses balles entre 0,5 et 2 m, arme baissée 1,5 s, arme touchée, gêne à une main, fusil à pompe, et les cinq réactions d'un combattant désarmé. Photos : en joue, une main sur la plaie, ramasser, mains en l'air, coup de poing |
| ZONES | 6. Les jambes | faite | 70 réussies : cuisse, mollet, pied, deux jambes, KO au genou à toutes les vitesses, dernier sursaut d'un chef, tir depuis le sol, 8 corps physiques sur 20, passants de la ville, passants et voitures. Photos : chute, relevé, boiterie, genou tenu à deux mains, ramper, tir assis |
| RÉACTIONS | 1 et 2. Le calcul, l'adrénaline et la douleur | faites | 35 réussies : les cinq personnes du tableau à 1 % près, le chef et ses trois balles, 3 000 personnes au hasard sans dépasser 3 s ni 5 s |
| RÉACTIONS | 3, 4 et 5. Le flottement, les pas de rattrapage, la main et le regard | faites | 53 réussies (15 flottement, 25 pas, 13 main et regard), photos `reaction_pas` regardées |
| RÉACTIONS | 6. Les chutes et la protection | faites | 52 réussies (36 pour les six chutes, 3 face à un mur, 2 coupé net, 11 pour le choix), photos `reaction_chutes` regardées |
| RÉACTIONS | 7. S'appuyer sur le décor, et la chute « retenu » | faites | 25 réussies (mur, table, voiture, poteau, rambarde, chaise, voisin), 64 anciennes relancées (délai, pas, main, choix de la chute), photos `reaction_appui` regardées |
| RÉACTIONS | 8. La suite : six comportements, rester au sol, se relever à sa façon | faites | 23 réussies (groupe « Suite »), 83 essais « Zones » relancés après le changement de maillage, photos `reaction_suites` et `reaction_releves` regardées |
| RÉACTIONS | 9. La voix, les niveaux de détail et le panneau F4 | faites | 22 réussies (groupe « Voix »), 1 ancienne relancée (« coupé net »), photos `reaction_panneau` et `reaction_blesse_ou_mort` regardées |
| ZONES | 7. Saignement, agonie et soins | faites | 50 réussies (groupe « Saigner »), photo `zones_soins` regardée et corrigée : jambes fléchies pour tirer, genou à terre pour soigner |
| ZONES | 8. Casque et gilet | faite | 32 réussies (groupe « Protection »), calcul des zones relancé (45 réussies), photo `zones_protections` regardée |
| ZONES | 9. La rue | faite | 47 réussies (groupe « Rue »), photos `rue_mur_bas`, `rue_vers_le_mur`, `rue_bandages` regardées |
| TELEPHONE | 1. L'objet en main | faite | 69 réussies : cent sorties avec interruptions, touches clavier, souris et manette, visée, refus, nuit, un passant qui s'en sert | Photos : `telephone_main`, `telephone_viser`, `telephone_nuit`, `telephone_passant` |
| TELEPHONE | 2. L'écran | faite | 32 réussies : verrou puis accueil sans code ; la main et la version agrandie partagent exactement la même image, 29,4 images par seconde ; rangé : aucune image calculée, caméra coupée ; les 14 icônes s'ouvrent à la souris, au clavier et à la manette ; molette jusqu'à la dernière ligne et retour au même endroit ; sauvegarde rechargée à l'identique, sauvegarde abîmée = téléphone neuf. Captures `ecran_verrou`, `ecran_accueil`, `tel_manette`, `tel_main` regardées |
| TELEPHONE | 3. Réglages, puis Lampe | faite | 54 réussies (réglages 22, lampe 16, nuit 1, pistolet 8, témoins 7) |
| TELEPHONE | 4. Réveil, moments de la journée et créneaux | faite | 47 réussies (calculs 12, application 9, attente 23, jour et nuit 3) |
| TELEPHONE | 5. Notifications et réseau | faite | 21 réussies (réseau 9, notifications 12) |
| TELEPHONE | 6. Messages | faite | 31 réussies (conversations 18, sans réseau 5, au jour le jour 8) |
| TELEPHONE | 7. Téléphone (appels) | faite | 33 réussies (appeler 5, répond-on 6, recevoir 16, en vrai 6) |
| TELEPHONE | 8. Photos | faite | 25 réussies (prendre 9, ce qu'elle sait 6, les gens 4, galerie 6) |
| TELEPHONE | 9. Voitures et support en conduite | faite | 51 réussies (support 8, en roulant 8, attendre dans la voiture 6, application 11, dépannage 8, manette 5, portières et photo 5) |
| TELEPHONE | 10. Klaxon et Horoscope | faite | 31 réussies (règles 5, jouer 7, pièges 1, mille jours 5, phrase du jour 4, chaise 3, homme en claquettes 6) |
| TELEPHONE | 11. Banque | faite | 24 réussies (mille opérations 4, crédit 7, virement et réseau 3, distributeur 6, gros dépôt et interruptions 4) |
| TELEPHONE | 12. Météo | faite | 14 réussies (mille jours 8, alertes 4, dix heures 1, écrans 1) |
| TELEPHONE | 13. Chut | faite | 42 réussies : messages effacés après 24 h (par Réveil et par rechargement), 6 000 stocks de marchands, confiance, rendez-vous et échange de la main à la main, faux marchand, 8 canaux, 300 arnaques, liens collés aux murs, écrans |
| TELEPHONE | 14. Livraison et taxi | reportée | À la demande de l'utilisateur : plus tard, quand il y aura plus d'éléments dans le jeu. Les icônes restent « Pas encore disponible » |
| OUTIL | Liste des touches à droite de l'écran (F6 la cache) | faite | 7 réussies : à pied, armé, téléphone, appareil photo, appel entrant, en voiture, F6 |
| CORRECTIONS | Série globale, premier passage : 2 387 réussies, 54 échecs | corrigé | chaque essai en échec relancé seul après correction : tous réussis ; second passage complet ensuite |
| CORRECTIONS | Série globale, passages 2 à 4 : 26, 13 puis 12 échecs pour 2 460 réussites | corrigé | chaque essai en échec relancé seul après correction. Restent 5 petits échecs occasionnels, décrits dans le bilan |
| FLOU_DE_VITESSE | 1 à 3. Le flou, la bonne quantité, et quand il se coupe | faite | 24 réussies : 34,4 pixels à 50 km/h pour 33,8 attendus, même longueur à 30 images par seconde, voiture du joueur nette, rien à 14 km/h ni à pied, coupé 2 images quand la vue change. Conduite identique au chiffre près |
| VIE_DE_LA_VOITURE | 2. Pneus : son, traces, fumée | faite | 12 réussies : murmure à 0,68 de glissement, 0,15 s avant la première trace ; traces de 18 cm arrêtées avec les roues, effacées après 6 minutes ; 600 morceaux après 10 minutes de dérapage. Vu en photo |
| VIE_DE_LA_VOITURE | 3. Feux du joueur et des PNJ | faite | 20 réussies : stop allumé en 83 ms (PNJ), visible à 150 m en plein jour, 85 battements par minute, 170 si l'ampoule est grillée, 4 vraies lumières au plus ; 87 réussies sur les gestes, la conduite et les moteurs. Vu en photo, de jour et de nuit |
| FLOU_DE_VITESSE | 7. Vent et objets frôlés | faite | 18 réussies : 20 poteaux, 20 sons, tous du bon côté dans les haut-parleurs, à 21 ms près ; voiture voisine à la même vitesse muette ; six sons par seconde au plus ; vent mesuré à 50, 80 et 130 km/h, sous le moteur en charge et sous la radio à 5. Mesuré, pas écouté à l'oreille |
| FLOU_DE_VITESSE | 8. Sillage : poussière, objets légers, linge, pigeons, passants | faite | 20 réussies : cent passages, jamais plus de 12 objets en mouvement, 42 objets déplacés et tous retombés ; trajectoire à 3 mm près (8 mm entre deux passages à vide) ; pigeons envolés entre 10 et 15 m avant la voiture ; passants : un pas de 35 cm, une fois toutes les 20 s, personne ne tombe. Vu en photo |
| FLOU_DE_VITESSE | 9. Lumières de la nuit : halos étirés, balayage des lampadaires | faite | 13 réussies : balayage toujours sous un vrai lampadaire allumé, jamais sous celui qui est éteint, un passage toutes les 1,8 s à 50 km/h, de 2,3 m devant à 2,6 m derrière ; aucune traînée de jour ni sous 30 km/h, 90 pixels au plus, mes propres feux restent ronds. Vu en photo |
| FLOU_DE_VITESSE | 10. Vibration de la caméra et de la manette | faite | 7 réussies : rien sous 60 km/h, 0,024° à 90, 0,067° à 130, jamais plus de 0,08° même à 170 ; 8,1 vibrations par seconde ; une bosse de 5 cm : 15 % pendant 0,07 s. Force envoyée à la manette lue dans le code, pas sentie en main |
| FLOU_DE_VITESSE | 11. Réglages du joueur : téléphone, Réglages, En voiture | faite | 7 réussies : chaque ligne change son réglage, tout se retrouve après une sauvegarde ; flou à 0 % : effet, passe d'image et travail sur la voiture tous arrêtés. Vu en photo |
| VIE_DE_LA_VOITURE | 4. Soleil : éblouissement, pare-soleil, yeux qui s'habituent, pare-brise sale | faite | 18 réussies : pare-soleil baissé après 2,2 s, relevé 5,3 s après ; main prise, il attend, se protège d'une main, puis baisse le pare-soleil ; voiture à 50 m face au soleil couchant : contraste 5,6 % (8,9 % sans éblouissement) ; tunnel : −1,00 pendant 1,5 s, +0,84 pendant 1 s ; après 20 tunnels, correction exactement nulle ; balais : 93 % de la poussière de leur arc. Gestes et conduite de base refaits. Vu en photo |
| VIE_DE_LA_VOITURE | 5. Chaleur : l'air tremble sur la route, au capot, à l'échappement | faite | 9 réussies : rien à 32,9°, ni la nuit, ni à 9 h ; à 40° et 14 h, 2 pixels au plus sur la route, 1 à l'échappement, 1 au capot après 5 minutes ; premier plan et ciel inchangés au pixel près ; rien au-delà de 90 km/h. Vu en photo |
| VIE_DE_LA_VOITURE | 6. Petits défauts : un par voiture, selon son numéro | faite | 17 réussies : un seul défaut par voiture ordinaire, deux pour une très vieille, aucun pour une neuve ; le même après une sauvegarde ; bruits à 8 % du moteur au ralenti au plus ; aiguille 0,33° ; phare gauche à 94 % ; clignotants 3,7 % plus rapides ; un bruit au plus toutes les 30 à 90 s ; coupé, plus rien |
| FLOU et VIE | Vérification finale | faite | 320 essais lancés, environ 2 650 vérifications ; conduite identique (0,0000 m sur 172 m) ; cinq minutes de route sans erreur : 16,4 ms par image au milieu, 31,6 ms pour la plus lente sur cent, 11 sons au plus, mémoire stable |
| VIE_DE_LA_VOITURE | 1. Mixeur, moteur et résonance | faite | 40 réussies, mesurées à la sortie du son : de 800 à 6 000 tours, creux de 1,4 dB au plus, aucun clic ; lever le pied à 3 500 tours baisse de 8 dB ; tunnel 0,35 ; seize klaxons à l'oreille sans saturation |
| FLOU_DE_VITESSE | 4 et 5. Les roues, les autres véhicules et les passants | faite | 11 réussies : 31° à 50 km/h, 50° à 80, jamais à l'envers de 0 à 130 km/h, roues arrière nettes au frein à main, voiture en face floue. Vu en photo sur la Carthago et la Lada |
| FLOU_DE_VITESSE | 6. La caméra qui réagit | faite | 9 réussies : +5° à 80 km/h, 29 cm plus près au freinage, rebond de 0,3 cm, 5,9° dans le virage, aucun mur traversé |
| OUTIL | Carte à essayer soi-même : `Assets/Scenes/TerrainDeTest.unity` | faite | lancée sans erreur ; tous les éléments près du départ, avec panneaux, et une rue de 420 m |
| METEO | 1. Calendrier, état du temps, fiches | faite | 28 réussies : 400 sacs de dix jours, températures du document au dixième, alertes trois heures avant, attente et sauvegarde ; une fiche par temps dans `Assets/Resources/Meteo/Fiches` |
| METEO | 2. Le ciel | faite | 6 réussies : distance de vue de chaque temps, passages sans saut, une personne visible à 15 m de nuit dans le sable, le brouillard, l'orage. Photo `ciel_temps` regardée. Relancés : soleil, tunnels, pare-brise, sons de la ville |
| METEO | 3. La pluie | faite | 26 réussies, 1 non atteinte (coût, voir « Problèmes notés ») : trempé en 60 s, sec en 4 ou 10 min, attendre 10 h = même sol, après 50 averses exactement sec, aucune goutte dans la maison, silence d'un coup sous le pont. Photo `pluie` regardée |
| METEO | 4. La route | faite | 28 réussies : **à sec, conduite identique au chiffre près**, mouillé × 1,43, flaque de 8 mm rien à 65 km/h et tout à 85, deux roues dans l'eau : elle tire vers l'eau, chaque creux de 3 mm se voit, gerbes, balais automatiques. Photos `route_mouillee` et `gerbe` regardées |
| METEO | 5. La rue | faite | Groupe « RueMeteo » réussi : 41 personnes sur 100 dehors sous la pluie et toujours les mêmes, 10 passants abrités au sec, ceux qui rentrent ne disparaissent jamais sous les yeux du joueur, un tir s'entend à 150 / 75 / 22,5 m, pas mouillés effacés en 60 s, trois habitants. Photos `rue_abri` et `rue_pas_mouilles` regardées |
| METEO | 6. L'orage | faite | Groupe « Orage » réussi : tonnerre 2,94 s après un éclair à 1 km, premier grondement 60 s avant la pluie, jamais plus de 3 flashs par seconde, jamais à moins de 30 m de quelqu'un, grêle une fois sur quatre, coupure 35 fois sur cent dans un seul quartier, sauvegarde en plein orage. Photos `orage_coupure`, `orage_eclair` et `orage_grele` regardées |
| METEO | 7. Les inondations | faite | Groupe « Inondation » réussi : 75 cm en 5 min avec un drainage de 25, 20 cm avec 80, attendre = laisser passer, voiture limitée à 15 km/h dans 32 cm, moteur coupé en 5 s dans 50 cm et reparti 60 s après la sortie, deux voisins la poussent, le joueur aussi, un passant refuse plus de 20 cm, un conducteur fait demi-tour, égout débouché en 5 s. **Conduite à sec toujours identique au chiffre près.** Photos `inondation*` regardées |
| METEO | 8. Le vent, le vent de sable | faite | Groupe « Vent » réussi : rafales de 0,6 à 1,3, linge, enseigne, palmier, volet et papiers, parasols fermés par le serveur, un chapeau rattrapé, une enseigne qui prévient 3 s avant et ne tombe jamais sur un passant, un mur de sable qui avance de 12 m/s, rideau baissé avant lui, visages couverts, balais qui grincent, « LAVE MOI » sur une voiture garée. Photos `vent_*` regardées |
| METEO | 9. Canicule, corps, buée | faite | Groupe « Corps et météo » réussi : souffle × 1,25 et × 0,8 en pleine chaleur, boire ou l'ombre calment, une panne de courant un jour sur quatre entre 14 h et 18 h, marche × 0,85 contre le sable, armes enrayées 5 fois plus, bord mouillé 1,5 fois plus cher, carrelage qui prévient avant de faire tomber, sang et traces lavés, buée essuyée en 0,8 s (main à 0,6 cm de la vitre), dessin du passager qui réapparaît, souffle visible par grand froid. Photos `corps_*` regardées |
| METEO | 10. Le parapluie | faite | Groupe « Parapluie » réussi : ouvert en 0,5 s, main sur la poignée à 1,6 cm près, à droite avec le téléphone, à gauche avec une arme (bloom × 1,15), lâché quand il n'y a plus de main, retourné après 5 s de grand vent et cassé à la troisième fois, six fois moins mouillé, gêne de 40 vu d'en haut, 8 dinars, partagé (+3 une fois par jour), oublié puis rapporté, passants compris. Photos `parapluie_*` regardées |
| METEO | 11. Les conséquences | faite | Groupe « Suites » réussi : boue, sable et mer forte jusqu'au lendemain, les mêmes qu'on attende ou non, poisson et eau × 1,5, plus de glace en canicule, première pluie depuis cinq jours fêtée une heure, cinq souvenirs au plus, boutique inondée puis fermée, visite du responsable en bottes. Photos `suites_boutique` et `suites_bottes` regardées. Relancés : la rue, les inondations, le réseau, le courant, les égouts, 75 réussies |
| METEO | 12. La nuit de neige | faite | Groupe « Neige » réussi : une seule fois par partie, même après sauvegarde ou attente, elle attend la fin d'une mission, 4 cm en 10 min réelles, freinage × 2,9, à midi exactement comme avant, aucun rival n'attaque, trêve rompue par un tir et respect × 2, 500 empreintes au plus, trois chutes sans mal, boules de neige, photo au mur du café. Photos `neige` et `neige_traces` regardées |
| METEO | Vérification finale | faite | Tous les groupes d'essais du jeu relancés, par paquets. 31 cases sur 33 cochées dans `docs/METEO.md`, avec le nom de l'essai qui prouve chacune. Reste : la fluidité sous un déluge (18 à 22 ms sur ce PC, 16,7 demandés) et les cartes d'événements, qui n'existent pas encore |

Anciens tests (armes, vie, chute) relancés après la dernière étape : 169 réussis, 0 échec. Le jeu compile aussi en dehors de l'éditeur.


## Comment lancer les tests

Menu **Tunis Noir > Essais > Lancer tous les essais**. Le jeu démarre dans la scène `Essai` sans toucher à la scène ouverte, joue les tests en accéléré et s'arrête. Résultats dans la console et dans `Logs/Essais.txt`, photos dans `Logs/Photos`.

## Mes choix

- **Dossier `docs`** : il existait déjà en minuscules et Windows ne fait pas la différence. Les documents sont donc dans `docs/`.
- **`ThirdPersonController` reste sur le personnage** parce que les armes, les voitures et les passants s'en servent. Il ne fait plus que résumer l'état : le mouvement est dans `MoteurDeplacement`, les touches dans `CommandesJoueur`. Tes scènes existantes marchent sans rien changer.
- **Allure par défaut : le trot.** Avant, on marchait par défaut et Maj faisait courir.
- **Viser fait passer au pas** (1,4 m/s × arme), parce que `GLOCK_17.md` interdit de viser en courant. Viser et sprinter en même temps : la dernière touche pressée gagne.
- **C** sert encore à s'accroupir, en plus de Ctrl. **B** à la manette ne sert plus à s'accroupir : c'est « lâcher ».
- **Passants** : ils tombent si on les percute en sprint, plus au trot (seuil de 3 à 5 m/s), sinon l'allure normale les renversait tous.

- **Dépôt GitHub public** : `RADIO.md` le disait privé, il est public (vérifié à 3 h 40). Tu m'as répondu de tout envoyer quand même et de passer cette vérification : c'est ce que je fais, musiques et animations comprises.
- **Caméra** : `ThirdPersonCamera` garde son nom pour ne pas casser tes scènes ; c'est la « CameraPied » du document. Ses valeurs sont dans `Assets/Resources/Reglages/ReglagesCamera`.
- **Changer d'épaule à la manette : flèche gauche**, car la flèche du bas sert déjà à poser un bandage.
- **Flèche du haut** : un appui court montre la barre de vie, un appui long regarde autour.
- **Regarder autour** : quand on relâche la touche, la caméra revient où elle était, pour ne pas changer de direction en marchant.
- **Poteaux** : la caméra regarde aussi la seconde à venir avant de reculer. Avec les seuls chiffres du document, elle faisait encore l'accordéon.
- **Clic gardé en mémoire pendant une roulade** : il vieillit pendant le geste, pas pendant les 0,15 s qui suivent. Sinon les deux délais de 0,15 s s'annulaient et le tir était presque toujours oublié.
- **Panneau de test du déplacement : F2** (F1 reste celui de l'arme et de la vie).
- **Anciens tests d'armes** : mis à jour pour les nouvelles allures (marche avec Alt, sprint et visée).

- **Animations : LAFAN1** (vraies captures de studio, trouvées sans compte). Sa licence interdit la vente : prototype seulement. Tout est marqué « provisoire » et une version publique du jeu est refusée tant qu'il en reste. Liste dans `docs/ANIMATIONS.md`.
- **Tes anciennes animations Mixamo** sont gardées : touche F2, cases « Autre animation », pour comparer en jouant.
- **IK faite dans nos scripts, sans le paquet « Animation Rigging »** que demandait le document. Ce paquet calcule l'IK avant que le corps ait sa place définitive, donc avec une image de retard, et l'arme utilisait déjà notre méthode. Le résultat attendu est le même : poids, ordre et interrupteurs séparés. Pour revenir en arrière, chaque correction est un composant qu'on peut retirer.
- **`zezette` est gardé** : squelette complet, il ne manque que les yeux. Un second modèle (Rocketbox) est prêt dans `Assets/Characters/Rocketbox`. Je le trouve plus réaliste : à toi de voir, le menu **Tunis Noir > Personnage** l'installe en un clic.
- **Vitesse dans les escaliers** : 0,8 m/s au pas, 2 m/s au trot, 2,7 m/s en sprint. Le document dit « 3 m/s au maximum », mais à 3 m/s avec une ou deux marches par pas, il faudrait 5 pas par seconde. Réglable dans `ReglagesDeplacement`.
- **Marche ou course, jamais un mélange** : vers 2 m/s, il passe de l'une à l'autre. Un mélange des deux faisait glisser les pieds de 15 cm.
- **Gestes introuvables en capture** (se gratter, hausser les épaules, s'accroupir, pivoter accroupi) : fabriqués avec quelques poses clés, à remplacer en priorité.

- **Yeux** : `zezette` porte des lunettes de soleil et n'a pas d'os d'yeux. Leur part du regard est donnée à la tête, comme prévu dans le document.
- **Pieds nus sous les chaussures** : les orteils de `zezette` traversaient ses chaussures. Le joueur utilise maintenant une copie du corps sans les pieds ; le modèle d'origine n'est pas modifié.
- **Visée à l'arrêt** : le torse suit la visée et les pieds restent en place jusqu'à 60°. Avant, tout le corps tournait comme une toupie.

- **Saut agressif, durée du geste** : la roulade de chute (3 à 5 m) fait 4,1 m en 0,84 s, plus longue que celle du saut agressif (3,2 m en 0,55 s). Le document ne donne pas de valeur pour elle.
- **Réception en courant** : il retombe directement dans sa foulée. Avec une vraie réception puis la course, il avait l'air de s'accroupir en glissant.
- **Muret trouvé au bout du saut agressif** : il s'arrête debout, les deux mains dessus. Mur haut : il recule en titubant, bras écartés.

- **Habitacle de la Carthago** : tout était d'un seul bloc. Un script a détaché les pédales, le levier, le frein à main, les aiguilles, les boutons, les poignées… sur une copie. Le modèle d'origine n'est pas modifié. Ce qui manque au modèle est dans `docs/VOITURE_A_FAIRE.md`.
- **Rapports et régime** : la conduite n'en a pas. Ils sont calculés à côté, seulement pour le levier, les aiguilles et le son. Aucun effet sur la conduite.

- **Assis au volant** : tout est calculé d'après la vraie voiture et le squelette, sans animation. Le siège, le dossier et la profondeur du volant se règlent tout seuls selon la taille du personnage. Un second modèle marche sans rien changer.
- **Voitures sans fiche** (la Lada) : le personnage disparaît en montant, comme avant.
- **Panneau de test de la voiture : F3.** La vue depuis le siège passager s'y allume, seulement dans l'éditeur.
- **Volant tenu par les mains** : à fond, la main qui tient seule peut ralentir un instant le volant affiché, le temps que l'autre reprenne. Les roues, elles, n'attendent jamais.
- **Bras trop courts en haut du volant** : l'épaule avance et le dos décolle du siège, juste ce qu'il faut. Le même mécanisme sert pour tout objet éloigné (radio, portière).
- **Croisements** : le jeu ne sait pas encore où sont les carrefours. Il regarde à gauche puis à droite quand il redémarre après un arrêt.
- **Accélération** : le dossier arrête le dos, il ne recule que de 1 à 2°. Avec la formule du document (10°), il traversait le siège.

- **Portière à l'entrée** : il l'ouvre à 47° (le document demande au moins 40°). Grande ouverte, sa main ne peut plus l'atteindre une fois assis. Il la ramène donc avec lui en s'asseyant, puis la claque.
- **Portière à la sortie** : il la pousse jusqu'où son bras va, puis elle finit seule sur son élan.
- **Carthago à deux portes** : pas d'entrée par l'arrière. Le document la prévoit pour les voitures à quatre portes.
- **E en roulant (2 à 30 km/h)** : il freine, puis descend. Sauter en marche arrive à l'étape 10.
- **Sortie pressée** : le moteur reste allumé et la portière ouverte, comme demandé.

- **Caisse qui bouge** : seuls les morceaux dessinés de la voiture et le personnage assis sont décalés, juste avant l'affichage. Les collisions, les roues et la conduite ne le sentent pas.
- **Pendentif** : j'ai ajouté une petite khamsa avec une perle bleue sous le rétroviseur, et les deux sangles de ceinture qui manquaient au modèle. Formes simples, à refaire par un graphiste.
- **Sauter sur le capot** : la suspension travaille et la tôle garde une marque, avec le système de dégâts qui existait déjà.
- **S'appuyer contre la voiture** : pas encore branché, il faut d'abord la posture « adossé ». `ReponseCaisse.Peser` est prêt pour ça.

- **Ceinture** : la main gauche va chercher la languette derrière l'épaule, puis la droite la prend et l'attache. Le document dit « droite, puis gauche », mais le bras droit traversait la poitrine. La sangle est tendue par le calcul sur le vrai corps.
- **Touches que le document ne donnait pas** : **O** pour les essuie-glaces ; les deux clignotants ensemble (ou LB + bas) pour les feux de détresse ; LB + haut pour les essuie-glaces à la manette. Les clignotants suivent le caractère écrit sur la touche (« , » et « ; »), donc ils marchent en AZERTY.
- **Démarrer** : la voiture obéit dès qu'on accélère, même s'il n'a pas fini de tourner la clé.
- **Régler le rétroviseur et le pare-soleil** : aucune touche dans le document, ce sera un geste d'ambiance (étape 11).
- **Sons de la voiture** : BigSoundBank (Joseph Sardin, licence CC0, libre de droits). Le moteur est un seul enregistrement de ralenti, plus ou moins aigu selon le régime : provisoire, à juger à l'oreille.
- **`zezette.fbx`** : j'ai coché « Read/Write » dans son import, pour que la ceinture se pose sur le corps. Rien d'autre n'y change.

- **Radio, un dossier par album** dans `Musiques` : il en faut pour que Radio Médina alterne ses albums comme demandé. `Outils/copier_radio.ps1` recopie ce qui manque sans jamais toucher à ton dossier d'origine (vérifié : 1 046 fichiers inchangés, 113 copies identiques).
- **Git LFS seulement pour `Assets/Audio/Radio`** : l'étendre à tous les sons aurait réécrit ceux qui sont déjà dans l'historique.
- **Morceaux trop forts** : tes fichiers vont de -20 à -4 dB. Le jeu les ramène tous au même niveau, sans modifier les fichiers.
- **Écran de l'autoradio** : c'est celui du haut, il cache l'heure peinte dans la texture.
- **Radio en panne** : maintenir R donne un coup sur le tableau de bord et la rallume.
- **Il bat la mesure** seulement sur les 55 morceaux dont le tempo est sûr. Les autres peuvent être réglés à la main dans leur fiche.
- **Poste du café** : une petite radio sur une table dans la scène d'essai, pour entendre une station à pied.

- **« Sans saut visible » se mesure sur le changement de vitesse** : entre deux images, aucun os ne change sa course de plus de 5 cm. Un bras rapide bouge de plus de 5 cm par image sans que ce soit un saut.
- **Articulations** : un bras coincé sous le corps arrivait à se tordre malgré les limites d'Unity. Le jeu le ramène maintenant dans ses limites à chaque pas de calcul.
- **Hors de combat** : à 0 point de vie, il reste au sol puis revient debout avec toute sa vie après 5 s, comme avant. Aucun écran de fin n'est prévu dans les documents.

- **Bras trop courts pour un bord** : personne n'a les bras de l'acteur filmé. Le corps entier s'approche du bord, de 35 cm au maximum, pour que les deux mains le tiennent vraiment.
- **Caméra suspendu, à l'échelle ou en descendant** : elle passe du côté du vide. Sinon elle finissait dans le bâtiment.
- **Suspendu et à l'échelle, le stick commande directement** : haut pour monter, droite pour aller à sa droite, sans dépendre de la caméra.
- **De balcon en balcon** : lâcher un bord le fait se suspendre au balcon d'en dessous. Il ne remonte pas dessus tout seul.
- **Saut agressif vers un petit muret** : il s'y appuie. Attraper un bord en plongeant ne vaut que pour ce qui est plus haut que 1,1 m, ou au-dessus d'un vide.
- **Tests plus sévères** : une erreur du jeu pendant un test compte maintenant comme un échec.

- **Portes** : l'angle du battant suit la portée réelle de la main, la main ne « glisse » donc pas dans le vide. Pour tirer une porte, il se met d'abord sur le côté, hors du passage du battant.
- **Portes** : E referme la porte derrière soi (rien n'était prévu dans le document).
- **Arme près d'un mur** : à moins de 60 cm, elle se redresse contre le corps et ne tire plus, sinon la balle partirait à travers le mur. L'ancien test « contre un mur » se fait maintenant à 85 cm.
- **Pas de côté sans arme** : les animations de déplacement de côté ont les bras levés pour viser. Sans arme, les bras sont donc détendus par le code (`BrasDetendus`).
- **Tests** : la vraie souris et le vrai clavier sont coupés pendant les essais, pour que quelqu'un puisse se servir du PC en même temps.

- **Couvert** : gauche et droite sont vues par le personnage, dos au mur (à l'écran, c'est donc l'inverse).
- **Couvert** : il se penche juste assez pour que la tête et l'arme passent le coin. L'angle est recalculé avec la vraie largeur du mur, et les jambes restent cachées.
- **Couvert** : si la balle devait toucher son propre mur, une croix rouge s'affiche et le tir est retenu.
- **Couvert** : à l'aveugle, la dispersion est de 5,93° ; les balles passent toujours au-dessus ou à côté du mur, jamais dedans.
- **Tests** : le banc d'essai note maintenant les changements de fenêtre et les souris rebranchées pendant une série, pour expliquer un échec isolé.

- **Eau** : le bassin d'essai est en `(-40, 0, -130)` : pente, grand bain de 4 m, tunnel, échelle, plongeoirs de 1, 3 et 5 m, plateforme de 12 m, objet au fond.
- **Eau** : après un plongeon, il file sur son élan puis remonte tout seul. Après un plongeon canard (C), il reste sous l'eau, comme demandé.
- **Eau** : en marchant vers le vide au-dessus de l'eau, il se suspend au bord ; au trot il tombe ; au trot avec la touche de saut il plonge.
- **Eau** : dans un passage étroit, ses gestes deviennent plus petits pour que les mains et les pieds ne traversent pas les parois.
- **Eau** : la main touche le fond quand elle peut vraiment l'atteindre (corps à moins de 50 cm environ).
- **Eau** : dans `GraphicsSettings`, les variantes de brouillard sont gardées dans le jeu construit, sinon l'eau serait claire dans la version finale.
- **Tests** : quand la fenêtre de Unity passait devant ou derrière, Unity relâchait les touches simulées. C'était la cause des échecs isolés de l'étape 12. Le banc d'essai garde maintenant ses touches.

- **Corps vivant** : respiration, petits gestes d'attente, pas, sueur, boiterie, main sur la blessure, équilibre, bousculade, téléphone, café, pluie, soleil : tout est ajouté tout seul par `CorpsVivant`.
- **Corps vivant** : boiter ne ralentit pas le personnage, pour ne pas changer les vitesses demandées à l'étape 2.
- **Corps vivant** : il cligne des yeux, mais Zezette porte des lunettes noires : on ne le voit que sur un autre modèle.
- **Corps vivant** : la météo et les conversations n'existent pas encore dans le jeu. Le corps est prêt : `Meteo.Actuel` et `MarcherAvec.Suivre` suffiront à les brancher.
- **Corps vivant** : le téléphone et le gobelet sont des objets simples, provisoires.
- **Corps vivant** : il trébuche au hasard sur un obstacle bas (12 %) ou dans un virage serré en sprint (8 %). Réglable dans `Desequilibre`, coupé pendant les tests.
- **Cas précis** : après une roulade, le tir est permis au bout de 0,15 s ; la balle part à 0,33 s environ, le temps de lever l'arme.
- **Cas précis** : si la voiture qui le cache est heurtée, il trébuche quand le coup est léger et s'effondre quand il est fort.

- **Levier** : la conduite n'a pas de vrais rapports. Ils sont calculés d'après la vitesse et servent au levier, au régime et au son ; la conduite ne change pas.
- **Levier** : quand on braque ou qu'on tire le frein à main, la main lâche le levier aussitôt. Le levier finit alors seul, pour ne rien retarder.
- **Levier** : au démarrage, il vérifie le point mort avant la clé ; moteur en route 1,07 s après s'être assis.
- **Levier** : en conduite tranquille, la main droite passe le rapport puis retourne sur la cuisse.

- **Chocs** : la force est le vrai changement de vitesse de la voiture. L'impulsion donnée par Unity comptait trop : 14 au lieu de 8 m/s.
- **Chocs** : l'éjection part au-dessus de 12 m/s de face, sans ceinture. Avec elle, il reste assis, inconscient 3,5 s.
- **Chocs** : à 0 point de vie au volant, il s'affaisse sur son siège puis se réveille avec toute sa vie, comme à pied.
- **Chocs** : une portière tordue bâille ; il ne l'attrape que lorsqu'elle s'ouvre vraiment, pour garder ses deux mains au volant le reste du temps.
- **Chocs** : un passant touché à moins de 10 km/h se tourne vers la voiture, s'appuie sur le capot, puis proteste.
- **Chocs** : la radio réagit maintenant à la même force que le conducteur.

- **Sauter en marche** : pied sur le frein, E attend l'arrêt. Sinon il saute, sauf si un mur est tout contre la portière.
- **Sauter en marche** : la voiture abandonnée roule en roue libre et perd 1,1 m/s par seconde. La conduite normale n'est pas touchée.
- **Sauter en marche** : pendant une fraction de seconde, il traverse la portière qu'il vient d'ouvrir. Sinon il butait dedans et perdait tout son élan.
- **Voiture couchée sur le flanc** : il se retrouve debout à côté, sans animation.
- **Portières** : une portière qui se referme sur quelqu'un l'écarte de 20 à 50 cm. Avant, elle projetait la voiture à un mètre et tordait l'autre portière.

- **Entrer de loin (ta demande)** : touche E jusqu'à 12 m d'une voiture. Il va tout seul à la portière et l'ouvre. À quelques pas il marche, plus loin il trottine, avec Maj il court.
- **Entrer de loin** : bouger annule aussitôt. Si tu cours déjà vers la voiture en appuyant sur E, il continue tout seul ; relâcher puis rappuyer annule, partir ailleurs aussi.
- **Entrer de loin** : la voiture doit être devant lui ou devant la caméra, et visible. Une porte à fermer, un objet ou une arme à ramasser à côté passent avant une voiture éloignée.
- **Passager** : il te suit tout seul s'il est à moins de 12 m. Si la voiture se retourne, il réapparaît à côté.
- **Passager trop grand** : il couche son dossier jusqu'à 38° et pose les mains plus près des hanches.
- **Conducteurs PNJ** : il n'y en a pas dans le jeu ; les gestes d'ambiance sont donc pour toi.
- **Zones du corps** : au visage, une balle compte exactement comme au crâne. Le document ne sépare les deux que pour le casque sans visière.
- **Zones du corps** : coup de crosse et balle en caoutchouc ne peuvent jamais tuer ; il reste toujours au moins un point de vie.
- **Zones du corps** : 24 formes sans aucune place dans la physique, calculées seulement quand une balle passe près de quelqu'un. L'épaisseur du torse et la place de la tête sont mesurées sur le modèle : un homme rond a un vrai ventre.
- **Zones du corps** : poitrine, ventre ou bassin, c'est la hauteur d'entrée de la balle qui décide.
- **Panneau de test des blessures** : touche F4. Un deuxième appui libère la souris et permet de dessiner les zones, les organes et les 5 dernières balles.
- **Blessés** : la main sur la plaie a une force de 0,97 au lieu de 0,8. À 0,8, la paume restait à 4 cm de la plaie, alors que le test du document demande moins de 3 cm.
- **Blessés** : quand la main traverse le torse, le coude passe devant. Avant, l'avant-bras passait à travers la poitrine.
- **Sang** : tache sur le vêtement et gouttes, volontairement sobres. L'option « Montrer le sang » est dans le panneau F4 et reste enregistrée.
- **Voix des blessés** : cris libres de droits (CC0), avec une hauteur propre à chaque personne. À juger à l'oreille.
- **Combattant** : version simple (`CombattantPNJ`). Il vise, tire, garde ses distances et réagit quand il est désarmé. Aucun n'est placé dans la ville : c'est à toi de choisir où il y en a.
- **Désarmé, peu courageux** : calme, il lève les mains ; nerveux, il s'enfuit. Le document laisse les deux possibles.
- **Balle dans l'arme** : la personne n'a rien, seule l'arme perd 20 points de fiabilité.
- **Coup de poing** : 7 points, provisoire. Le document sur les bagarres dira la vraie valeur.
- **Passants de la ville** : ils ont maintenant le même corps que le joueur et les vraies blessures. Une case « Corps Realiste » sur le passant remet l'ancien corps.
- **Vitesse de marche des passants** : 1,4 m/s au lieu de 1,8, l'allure d'un vrai piéton.
- **Renversé par une voiture** : à 0 point de vie il agonise 60 s, comme pour une balle. Un choc bien plus fort que sa vie restante tue tout de suite.
- **Chute au sol avec l'arme en main** : il s'assoit et continue de tirer. Le document le permet (« tirer du sol »).
- **Coups de feu et adrénaline** : une rafale compte une seule fois toutes les 2 s, sinon trois balles suffiraient à atteindre le maximum.
- **« Un ami tombe »** : deux personnes sont amies si elles ont le même numéro de bande dans `FichePNJ`. 0 = aucune bande.
- **Pas de rattrapage dans un escalier** : le pied ne se pose jamais à cheval sur deux marches, il glisse jusqu'à la place la plus proche où il tient à plat.
- **Il court et il est touché** : aucun pas ne rattrape une balle en pleine course. S'il devait vaciller, il tombe.
- **Main sur la plaie** : l'écart est maintenant mesuré sur les os affichés. L'ancienne mesure comparait la cible à elle-même et était toujours bonne.
- **Chutes** : l'animation commence, la physique finit au contact du sol ou dès qu'un membre va toucher un mur.
- **Tombé contre un mur** : il se dégage doucement avant de s'étendre ou de se relever. S'il n'a pas la place, il reste comme il est tombé.
- **Mesure des 3 cm** : elle porte sur la peau, les chaussures et la tête, pas sur les plis des vêtements. Un pli de pantalon peut descendre un peu plus bas.
- **Volumes du corps physique** : tête, ventre, cuisses, avant-bras et semelles agrandis à la taille mesurée sur le personnage. Le joueur utilise le même corps physique.
- **Appui** : il annule une chute si la secousse est sous 35, sauf pour une cuisse, un bassin ou un genou. Là, il tombe retenu.
- **Objet léger** : un objet physique de moins de 40 kg cède. Un meuble sans corps physique est toujours solide.
- **Quelqu'un comme appui** : à partir de 0,5 de courage, il le retient par le bras. En dessous, il fait un pas de côté. Celui qui a tiré ne sert jamais d'appui.
- **Trace de main sur le mur** : seulement si cette main a touché la plaie.
- **La suite commence quand la douleur arrive**, pas à l'impact : entre les deux, il continue ce qu'il faisait, tirer compris.
- **Abri** : cherché à 9 m au plus, avec quelques rayons, au moment où il en a besoin. Sans abri, il recule face au danger.
- **Courage sous 0,3** : il reste par terre tant qu'il y a eu un tir ou un danger dans les 12 dernières secondes.
- **Relevés** : main au mur s'il y en a un à 80 cm, repousse l'aide si un ami est à côté et s'il a du courage, sinon d'un coup ou en deux fois selon la personne.
- **Pieds nus des passants** : ils ont maintenant le même corps sans pieds que le joueur. Le modèle d'origine n'est pas modifié.
- **Voix** : un cri fort seulement après deux cris plus doux, toutes personnes confondues. Celui qui se fige ne dit plus rien.
- **Cinquième blessé de près** : le plus ancien finit sans nouvel appui ni nouveau pas. Sa main reste sur sa plaie : la retirer se verrait.
- **La vraie caméra** : celle du joueur n'a pas l'étiquette « MainCamera ». Mes scripts et l'apparition des piétons passent maintenant par `OeilDuJoueur`.
- **Corps sans vie** : les semelles glissent et les genoux tombent sur le côté, au lieu de rester pliés en l'air.
- **Première balle** : le sang et les cris sont chargés à l'avance. L'image ne saute plus au premier tir.
- **Le joueur soigne avec E et un bandage**, 5 s sur place. Bouger, viser ou être touché arrête sans perdre le bandage. Durée et portée : composant `SoignerBlesse`.
- **Seuls les membres d'une même bande** (`FichePNJ.Bande`) se portent secours, à partir de 0,35 de courage. Un passant ordinaire n'aide pas encore.
- **Celui qui se rend lâche sa plaie** pour montrer ses deux mains. Il saigne donc plus vite.
- **Casques et gilets fabriqués sur mesure** sur le modèle des passants, avec des textures 2K libres. Pour équiper quelqu'un : composant `Protection`, ou `Protection.De(objet).Mettre(casque, gilet)`. Personne n'en porte encore dans la ville : c'est à toi de choisir qui.
- **Une balle retenue par le gilet ne fait ni plaie ni sang**, seulement un choc. Le document ne le dit pas.
- **Solidité des gilets** : 90 points pour le léger, 180 pour le lourd (5 et 10 balles de Glock). Le document donne le principe sans les chiffres. Tout se règle dans `ReglagesProtections`.
- **Lames et coups** : le gilet lourd en retient 30 %, le léger rien.
- **La rue, version simple** : il n'y a encore ni journal du monde, ni réputation, ni Nemesis dans le jeu. `LaRue` envoie donc l'événement `PersonneTouchee` et tient un petit carnet. Un vrai système pourra le lire puis le remplacer.
- **Visibilité** : zéro témoin = 0, un témoin = la moitié des points, deux = les trois quarts, etc. Le guide PNJ donne sans doute sa propre formule : elle se change à un seul endroit (`LaRue.Decrire`).
- **Blesser un adversaire armé sans le désarmer ni le mettre KO** n'est pas dans ton tableau : j'ai mis respect 0, peur +5.
- **Quartiers** : poser un objet avec le composant `Quartier` (un nom, une taille). Sans lui, tout se passe dans « la ville ».
- **Rang** (homme de main, garde, lieutenant, chef) : se choisit dans `FichePNJ`.
- **Bandages visibles** : un bras ou une jambe soignés portent maintenant un vrai bandage, et un rival touché à la main revient avec.
- **Horloge du jeu** (`HeureJeu`, 1 minute = 24 minutes) créée ici, car « le lendemain » et « 10 jours » en ont besoin. Le téléphone s'en servira.
- **Téléphone, les touches** : F ou flèche droite, comme demandé. Une fois sorti, la flèche droite de la manette sert à se déplacer dans l'écran : pour la lampe, il faut donc ranger le téléphone ou passer par l'application.
- **Téléphone et course** : téléphone en main, il marche toujours à 1,2 m/s, même si Maj était déjà enfoncée. Il faut appuyer de nouveau sur Maj pour courir, et le téléphone se range.
- **Téléphone sans arme** : le clic droit tenu longtemps compte comme un retour, puisqu'il n'y a rien à lever.
- **Combat** : un seul endroit dit si le joueur se bat (`Affrontement`). Refusé pendant 3 s après un tir, un coup reçu, ou tant que quelqu'un l'attaque.
- **Doigts** : la prise est calculée d'après la main du personnage, donc elle marche avec un autre modèle.
- Écran du téléphone : même outil d'interface que le reste du jeu, police Barlow et icônes Material (licences libres, textes à côté des fichiers), dix photos de Tunisie de Wikimedia Commons recadrées (auteurs dans `Assets/Interface/Telephone/Fonds/SOURCES.txt`, à reprendre au générique).
- L'écran se verrouille après 3 heures de jeu sans y toucher, ou quand une notification attend. Sinon le téléphone rouvre la page qu'il montrait.
- Le jour 1 du jeu est un lundi 15 octobre (`Calendrier`) : la date et la saison en découlent.
- Un moteur de rendu sans effet (`Telephone_Renderer`) est ajouté en dernier dans les réglages URP : les autres caméras ne changent pas.
- Les essais utilisent leur propre dossier de sauvegarde, jamais la partie du joueur. Partie du joueur : `telephone/telephone.json` dans le dossier de sauvegarde du jeu.
- Téléphone, étape 3 : la lampe s'allume même arme en main ; une arme à deux mains levée, un rechargement, une escalade ou la nage l'éteignent et rangent le téléphone.
- Téléphone, étape 3 : F court avec la lampe allumée rouvre l'écran sans l'éteindre ; F maintenu l'éteint et le range.
- Téléphone, étape 3 : la lampe est plus forte qu'une vraie (sinon on ne voit rien à 9 m). Réglable dans `ReglagesTelephone`, « En lampe ».
- Sous-titres : ce que disent les gens s'écrit en bas de l'écran (`SousTitres.Dire`), puisqu'il n'y a pas de voix enregistrées.
- Téléphone, étape 4 : le soleil suit maintenant l'heure du jeu, partout et tout le temps (`JourEtNuit`) : une journée dure une heure. Pour revenir à une lumière fixe : `JourEtNuit.Actif = false`.
- Téléphone, étape 4 : `LumiereDeNuit` se pose sur un lampadaire ou une fenêtre pour qu'il s'allume le soir. La ville n'en a pas encore.
- Téléphone, étape 4 : pendant une attente, la caméra passe devant lui quand il a le dos à un mur, sauf si le joueur la tourne lui-même. Bouger arrête l'attente.
- Créneaux : la nuit de vendredi à samedi appartient à vendredi, même à 3 h du matin.
- Téléphone, étape 5 : `Reseau.CouperReseau(zone, heures)` compte en heures de jeu ; zone vide = toute la ville. `ZoneReseau` se pose sur un tunnel ou un sous-sol. Réseau : 4 barres jusqu'à 900 m du centre, plus rien à 3 km (réglable).
- Téléphone, étape 5 : le bandeau est en haut à droite de l'écran. Quand on sort le téléphone pendant qu'il est affiché, on arrive directement sur ce qu'il annonce.
- Messages : tout se règle dans des fiches (`Assets/Resources/Telephone/Contacts` et `Messages`), sans code. Une mission appelle `Messagerie.Envoyer(fiche)`, un événement de la ville `Messagerie.Evenement("avenue bloquée", "l'avenue")`.
- Messages : 4 non demandés par jour au maximum, dont une place gardée pour les missions. Au-delà, ceux des missions attendent le lendemain, sauf ceux marqués pressés.
- Messages : un contact qui dort répond à son réveil, un contact au travail répond quatre fois plus lentement, un mort ne lit plus.
- Messages : le hasard est fixe pour une partie. Recharger ou attendre ne permet pas d'obtenir d'autres messages.
- Appels : seulement les fonctions, comme demandé. Une phrase provisoire par situation, aucun dialogue. Pour en brancher un : écouter `Appels.Connecte`, mettre `Retenir` à vrai, puis appeler `Raccrocher`. Sans dialogue, le contact raccroche après 8 s.
- Appels : téléphone à l'oreille, la souris et les touches restent au jeu. F raccroche. Le trot est permis, pas le sprint. Viser ou recevoir un coup coupe l'appel.
- Appels : appeler les secours compte comme soigner le blessé le plus grave à moins de 25 m. Il est sauvé 15 minutes de jeu plus tard.
- Photos : dans le viseur, la souris dirige l'appareil et le clic gauche prend la photo. Molette : zoom. Flèches et Entrée : flash, retardateur, selfie, galerie. Molette enfoncée : la souris reprend le pouce.
- Photos : la caméra du téléphone tourne à 30 images par seconde, seulement quand le viseur est ouvert. Rangé, elle est éteinte.
- Photos : images dans le dossier de sauvegarde (`telephone/photos`), jamais dans le projet. Chaque photo garde lieu, heure, personnes, véhicules et acte en cours.
- Photos : nouvelle case `policier` dans `FichePNJ`. Le caractère décide de la réaction : pose, se détourne, s'approche ou interdit.
- En voiture : à la manette, le téléphone s'ouvre avec X, car LB + flèche du haut sert déjà aux essuie-glaces. Au clavier : F.
- En voiture : le support est une forme simple, à droite du volant, au-dessus de la radio. Sa place se règle dans la fiche du véhicule (contacts `SupportTelephone` et `PiedDuSupport`).
- En voiture : téléphone ouvert, les flèches du clavier servent à l'écran. On conduit avec les lettres. La conduite n'est pas modifiée.
- En voiture : au-dessus de 10 km/h, l'application ouverte attend et revient à l'arrêt. Un appel continue en mains libres, et passe à l'oreille quand il descend.
- Voitures : la Carthago est cochée `connectee` (boîtier ajouté). Une case à décocher dans sa fiche pour en faire une vieille voiture.
- Voitures : sans voiture achetée, celle de la scène est la sienne. Plaque provisoire : 214 TUN 3075.
- Voitures : dépannage à 120 dinars, plus la réparation selon l'état. Elle va au `Garage` le plus proche ; sans garage dans la ville, elle revient à sa place de départ, réparée.
- Attendre dans la voiture à l'arrêt : il coupe le moteur, couche son dossier et ferme les yeux. Accélérer ou tourner le réveille.
- Klaxon : tout l'écran klaxonne, pas besoin de viser le bouton. Le moment exact de l'appui est mesuré, pas l'image où il est lu.
- Klaxon : une partie s'arrête au bout de 110 s, même pour un joueur parfait.
- Horoscope : l'homme en claquettes est un vrai passant de la rue, qui se met à suivre le joueur. Personne n'apparaît. S'il n'y a aucun passant libre, la scène attend.
- Horoscope : un seul clin d'œil est prêt, une chaise en plastique seule dans la rue (Poly Haven, licence libre CC0). On peut s'y asseoir pour attendre.
- Horoscope : chaque phrase est une fiche dans `Assets/Resources/Telephone/Horoscope`, avec un objet et une scène facultatifs.
- Banque : le nom inventé est « Dar Flous », et tous les montants sont provisoires.
- Banque : le distributeur est un prefab, `Assets/Environment/Distributeur/Distributeur`. Il suffit de le glisser dans la ville, dos au mur. E : le joueur y va, glisse sa carte et tape son code.
- Banque : l'argent change de main au moment où il touche les billets. Un pas ou un coup avant, et rien n'est débité.
- Banque : les espèces se lisent au distributeur et dans le panneau F5, pas dans l'application.
- Banque : versements et rappels se font à 8 h, à l'ouverture, pas à minuit.
- Banque : mentir sur un gros dépôt passe trois fois. Ensuite, les dépôts de plus de 5 000 DT sont refusés.
- Banque : mis KO par quelqu'un, le joueur a 6 chances sur 10 de perdre 40 % de ses espèces.
- Météo : le service s'appelle `Climat`, dans `Core/Climat.cs`. Une petite classe `Meteo` existait déjà pour les réactions du corps, et elle n'a pas changé.
- Météo : aucun effet à l'image, comme demandé. Le jour où la pluie se verra, mettre `Climat.VisibleDehors` à vrai : le personnage y réagira aussi.
- Météo : même partie, même jour, même temps. Recharger ne change pas le ciel.
- Météo : une mission peut imposer le temps d'un jour avec `Climat.Imposer`.
- Météo : le lever et le coucher du soleil sont les vrais, à Tunis, à cette date.
- Téléphone 13 (Chut) : un marchand commence à 30 de confiance. Paliers provisoires : Connu à 45, Respecté à 65, Associé à 85. Aucun document du guide des armes ne donne ces chiffres.
- Téléphone 13 : un article sans arme ni balles (« le grand-père ») n'est jamais proposé, pour ne pas vendre du vide. Il apparaît dès qu'une arme lui est donnée dans sa fiche (`Assets/Resources/Telephone/Chut/Articles`).
- Téléphone 13 : des balles achetées sans arme sont gardées et données avec la prochaine arme ramassée.
- Téléphone 13 : le marchand attend sur place si le joueur est loin. Si le joueur y est déjà, il arrive à pied. Il attend 3 h, puis « ne pas venir » compte.
- Téléphone 13 : une arnaque vraie paie dix fois la mise, un jour plus tard (« envoie 50, reçois 500 »). Une fausse laisse sa trace dans le canal.
- Téléphone 13 : 31 publications et 6 articles provisoires, courts. Le contenu viendra plus tard.
- Liste des touches : un seul fichier, `Assets/Script/Interface/AideDesTouches.cs`. Le supprimer suffit à l'enlever du jeu. Les lettres suivent le clavier branché (Z Q S D en AZERTY), et les boutons de la manette s'ajoutent quand elle est branchée.

- Relief du personnage et de l'herbe : leurs deux textures de relief étaient importées comme des images de couleur. Le réglage est passé à « Normal map » (la ligne nette sur le crâne a disparu, la barbe et la chemise ont leur vrai relief). Seul le réglage d'import change, pas l'image. Pour revenir en arrière : inspecteur de la texture, Texture Type = Default.
- Panneau F4 : deux boutons font venir un passant ou un adversaire armé devant toi, pour essayer les blessures.
- Essais : chacun commence maintenant avec un téléphone neuf, dans un dossier d'essai. Ta partie n'est jamais touchée.
- Quatre essais demandaient encore l'ancien comportement (avant REACTIONS_AUX_BALLES) et ont été remis d'accord avec le document : tir moins précis quand il a mal (× 1,4), le cœur touché qui met un instant à faire tomber, le tireur du sol qui doit être courageux, le passant qui panique.

- **Départ de tous les gestes** : un geste lancé au milieu d'une image (une balle, un pivot) sautait d'un coup à sa première pose. Le raccord attend maintenant que la nouvelle pose soit dans les os (`AnimationCorps`). La tête faisait un bond de 28 cm au début d'une chute de côté : elle part maintenant en douceur.
- Contre un mur : quand quelqu'un tombe, reste couché ou se relève tout près, la tête, les bras et les pieds ne rentrent plus dedans, et les doigts plient dessus.
- L'ami qui tire un blessé contourne maintenant un mur par son bout le plus proche, au lieu d'hésiter devant. La mémoire du côté choisi ne marchait pas dans `Evitement` : c'est réparé pour tous les personnages.
- Photo : le corps suit maintenant toujours la caméra au-delà de 60°. Avant, cela dépendait de la place du bras.
- F4, « Rejouer la balle » : elle attend que la personne soit vraiment debout.
- Banque : tombé à 0 point par la faute de quelqu'un, le joueur perd bien une partie de ses espèces (avant, seul un KO comptait, et le joueur n'est jamais KO).
- Quelqu'un qui se rattrape à une chaise l'entraîne maintenant du côté où il tombe.

**Flou et vitesse**

- Étapes 1, 2 et 3 dans un seul enregistrement : c'est le même script, elles ne marchent pas l'une sans l'autre.
- Le document demande de mettre la voiture en « Interpolate ». Je ne l'ai pas fait : mesuré, ce réglage change la conduite (jusqu'à 0,71 km/h d'écart sur le trajet de référence). `AffichageFluide` donne la même image fluide en décalant seulement ce qui se voit, le temps du dessin. La conduite reste identique au chiffre près, et le test de conduite l'exige désormais.
- `Clamp` ne fait rien dans le mode « Camera and Objects » d'URP. La limite de 5 % est donc appliquée au mouvement lui-même, juste avant l'effet.
- La caméra du jeu n'utilisait aucun effet d'image. `EffetsImage` les allume seulement quand un effet en a besoin, sans changer les couleurs.
- Le panneau de test de la vitesse est sur F7.

- **Les roues de la conduite s'emballent.** Mesuré : à l'accélération, les roues avant tournent à 500 km/h quand la voiture est à 32, et les quatre se bloquent au moindre freinage. Je n'y ai pas touché. Mais ce qu'on voit et entend lit maintenant un état vraisemblable, dans `LectureConduite.Roue` : la roue suit le sol, patine seulement quand la voiture est coincée pleins gaz, se bloque au frein à main ou au freinage à fond qui dure.
- Les jantes sont des modèles en 3D, sans image : chaque modèle est photographié une fois en jeu, et ce sont 12 positions de cette photo qui sont mélangées.
- Étapes 4 à 6 dans un seul enregistrement : elles partagent les mêmes fichiers de réglages et d'essais.
- Le champ de vision au repos reste à 55°, la valeur déjà réglée avec toi ; le document partait de 58°. Les +10° remplacent l'ancien élargissement, ils ne s'y ajoutent pas.

- **Moteur : une seule vraie voiture**, une Renault 19 enregistrée sous le capot, pour les neuf boucles : le timbre ne change donc pas d'un régime à l'autre. L'échappement est celui d'une Peugeot 404.
- **Vilebrequin commun** (`Vilebrequin.cs`) : avec un haut-parleur par boucle, le moteur et l'échappement s'annulaient par moments, jusqu'à 9 dB d'écart d'un essai à l'autre. Toutes les boucles sont maintenant lues à la même position du cycle. Il ne faut plus que 2 haut-parleurs par voiture.
- L'effet Doppler est calculé d'après les vraies vitesses, pas par Unity : la caméra bouge trop pour qu'il soit régulier.
- Unity n'a pas de vrai limiteur : c'est un compresseur sur le groupe principal, vérifié avec seize klaxons.

- La conduite du jeu reporte très peu de poids sur les roues extérieures : un virage s'entendait autant des deux côtés. Le report d'une vraie voiture est ajouté **au son seulement**.
- Une trace assombrit la route au lieu de la recouvrir : on garde le grain et les fissures du bitume.
- Le bitume de la rue d'essai était dessiné 1,2 cm au-dessus du sol physique ; il a maintenant un vrai sol.

- **Lada** : véhicule de test abandonné (décision du joueur). Tous les essais et le terrain de test utilisent la Carthago ; le modèle n'est pas supprimé.
- La touche des phares fait maintenant éteints, croisement, route, éteints. En route, le voyant passe au bleu.
- Le modèle n'a pas de feu de recul : une zone blanche est ajoutée au bas de la vitre rouge.
- La caisse du jeu ne penche que de 0,17° au freinage : le reste d'une vraie plongée est ajouté au faisceau seulement.
- Une petite lampe de plus, sans ombre, pour la lueur du tableau de bord : seulement la nuit et de près.
- `DegatsVisibles` n'existe pas dans le projet : un phare compte comme cassé d'après `VehicleGlassDamage` et `VehicleDetachableParts`.

- **Vent et radio** : vitre ouverte, le vent demandé (× 1,8) couvrait la radio réglée à 5. Il baisse de moitié tant que la radio joue vitre ouverte.
- « Jamais plus fort que le moteur » est mesuré moteur en charge. Pied levé à 130 km/h vitre ouverte, on peut entendre le vent davantage, comme dans une vraie voiture.
- Un objet de plus de 3 m de long compte comme un mur : souffle continu au lieu d'un « vouf ». Les passants n'en font pas.

- **Chats** : aucun modèle gratuit, réaliste et libre de droits trouvé. Seuls les pigeons réagissent.
- **Insultes** : les dialogues viendront plus tard. Un passant en colère se tourne et agite le bras ; l'événement `PassantFrole.Reagit` attend les voix.
- Un passant collé à un mur ne recule pas : il tomberait.
- Les papiers et le linge comptent ensemble dans la limite de 12, pas les pigeons.
- Les objets légers sont posés seulement sur le terrain de test : la vraie ville n'est pas modifiée.

- **Traînées** : les lampes opaques gardent le flou normal ; seuls les halos, transparents, sont étirés par `HaloFeu.shader`, avec le même mouvement à l'écran et la même part que le flou. Joueur qui met le flou à 0 : plus de traînées non plus.
- **Bloom** : le jeu n'utilise pas celui d'URP (il changerait les couleurs de tout le reste) ; les halos en tiennent lieu et sont étirés à part.
- **Balayage** : la lumière est posée tout près du toit, sur la ligne qui va au lampadaire ; elle n'éclaire donc que la voiture. Elle suit les objets `LumiereDeNuit` allumés.

- **Manette** : elle vibre seulement si c'est elle qui conduit. Posée sur le bureau pendant qu'on joue au clavier, elle reste muette.

- **Réglages** : dans l'application Réglages du téléphone, page « En voiture » : flou, flou en tournant, traînées, mouvements de caméra, vibration, volume du moteur et des pneus.

- **Éblouissement** : un voile dessiné autour du soleil, seulement si rien ne le cache, plus faible sous l'horizon pour que la route reste lisible. Réglage « Éblouissement : normal ou réduit » dans la page « En voiture ».
- **Saleté** : il n'y en avait pas dans le jeu. Chaque voiture a la sienne d'après son numéro, et elle revient en un quart d'heure de route. Seul le pare-brise est sale : la carrosserie n'est pas touchée.
- **Paupières** : plissées à moitié ; le personnage actuel porte des lunettes de soleil, on voit donc surtout la tête qui se baisse.

- **Température** : lue dans `Climat` (celle du téléphone), et non dans `Meteo` qui ne contient pas de degrés. Réglage « Air chaud » dans la page « En voiture ».

- **Petits défauts** : les limites du document sont écrites dans le code (`DefautVehicule`), aucun réglage ne peut les dépasser. L'âge d'un modèle est dans sa fiche ; la Carthago est « ordinaire ». Au panneau F7 : défaut × 10 et défaut suivant, pour les tests seulement.
- Éblouissement : le voile, l'effet le plus visible, a été divisé par deux (0,9 puis 0,45), comme le document le demande à la fin.
- Flou laissé en qualité moyenne : la qualité basse ne gagne que 0,05 à 0,2 ms.

- **Météo, ciel** : `JourEtNuit` place le soleil et la lune, `CielMeteo` ajoute nuages, brouillard et couleurs. Coupé, il rend exactement la lumière de la scène.
- **Météo, faux quartier** : la rue d'essai est à (300, 0, -80), au-delà du terrain : 260 m, trois flaques de 8, 15 et 40 mm, un arrêt de bus, un auvent en toile, un appentis en tôle, une pièce, un pont au-dessus d'un point bas de 1,2 m. Panneau de test : F9.
- **Météo, sol mouillé** : un seul dessin sur toute l'image, après le décor, plutôt que de modifier chaque matière. Le bitume et le trottoir n'ont donc pas de texture « mouillée » à trouver. Les valeurs sont aussi données à tous les shaders (`_HumiditeSol`, `_SableSol`, `_NeigeSol`).
- **Météo, conduite** : `CarController` ne reçoit qu'une multiplication, `w.grip * w.adherence`. L'eau et le vent poussent la voiture depuis `EffetsMeteoConduite`.
- **Météo, balais** : quatre positions au lieu de trois (arrêt, lente, moyenne, rapide), toujours avec la touche O. Deux essais existants ont été adaptés à ce changement.
- **Météo, flaques** : une cuvette de plus de 60 mm n'est pas une flaque, elle appartiendra aux inondations. Dans une vraie rue : poser un `CarteFlaques`, puis « Tunis Noir → Météo → Mesurer les creux de la route ».
- **Météo, témoins** : le guide des PNJ n'est pas sur ce PC. La certitude d'un témoin est déduite des 40 du document : la moitié de la vue perdue, -20 pour la gêne, -10 la nuit (`SensMeteo.Certitude`).
- **Météo, passants** : chacun a une identité fixe et un rang fixe. Quand il pleut, ce sont donc toujours les mêmes qui restent, et ils reviennent après.
- **Météo, habitants** : trois sont posés dans la rue d'essai (Si Béchir et sa chaise, Nizar le serveur, Am Hédi le pêcheur), avec les corps déjà présents dans le projet. Les six autres rôles sont prêts dans `HabitantMeteo`.
- **Météo, abris et sorties** : poser un `PointAbri` sous chaque porche et un `PointSortie` devant chaque porte où l'on peut rentrer.
- **Météo, courant** : une seule question à poser, `Courant.Coupe(place)`. `LumiereDeNuit` y répond déjà ; cocher « autonome » pour une lampe sur batterie.
- **Météo, foudre** : elle ne tombe que sur un `PointDeFoudre`, à poser au sommet d'un pylône, d'une antenne ou d'un arbre isolé.
- **Météo, inondations** : poser 2 à 4 zones par quartier, aux points les plus bas, avec « Tunis Noir → Météo → Poser une zone inondable ici ». Le drainage du quartier se règle sur l'objet `Quartier`.
- **Météo, égouts** : cinq `BoucheEgout` par quartier, numérotées de 0 à 4. E pour déboucher, 5 s à genoux. À partir de 15 de respect, jusqu'à deux voisins viennent aider.
- **Météo, moteur noyé** : `CarController` a reçu un seul mot de plus, `EngineStalled`. Tant qu'il est faux, rien ne change.
- **Météo, vent** : une seule rafale pour tout le jeu (`VentMeteo`). Papiers, linge et auvents étaient déjà faits pour le passage des voitures : le vent les pousse maintenant aussi, sans rien ajouter.
- **Météo, chutes** : seul un `PointDeChute` peut tomber, une ou deux fois par quartier et par tempête. Le joueur resté dessous perd 15 points au plus, et n'en meurt pas.
- **Météo, sable** : pendant la tempête, `ApparenceDuJoueur.VisageCache` est vrai pour tout le monde.
- **Météo, corps** : les réglages de la chaleur, du sable et de l'eau sont dans `CorpsMeteo`. La propreté est sauvegardée, la pluie lave.
- **Météo, boire** : acheter « une bouteille d'eau », ou l'eau que la mère de famille tend. Deux heures de jeu sans avoir chaud, pas d'animation de gorgée.
- **Météo, buée** : elle ne monte que vitres fermées, par temps froid. Le conducteur l'essuie seul à 0,5, puis met la ventilation (bouton posé au-dessus de la radio : le modèle n'en a pas).
- **Météo, parapluie** : `P` au clavier. À la manette, la flèche gauche servait déjà à saluer et à changer d'épaule : appui court, rien ne change ; appui long, le parapluie. Sans parapluie, la flèche réagit comme avant.
- **Météo, parapluie posé** : dans une pièce, `P` le pose au lieu de l'ouvrir. S'il repart sans lui, une connaissance du quartier le rapporte 4 h de jeu plus tard.
- **Météo, vendeurs** : poser `VendeurDeParapluies` sur un habitant qui vend quelque chose. Il change d'article tant qu'il pleut.
- **Météo, conséquences** : tout passe par `ConsequencesMeteo` (événement `ConsequenceMeteo` : quartier, argent local, entraide, pression immobilière). Le futur système de quartiers n'aura qu'à l'écouter.
- **Météo, drainage** : `ConsequencesMeteo.ChangerDrainage` prend un changement (+ ou - 20 au plus par choix), pas une valeur.
- **Météo, responsable** : ses « 20 min » de tournage sont des minutes de jeu. Il n'a pas de nom ni de parti : « Un monsieur en bottes neuves ».
- **Météo, neige** : l'histoire appelle `NuitDeNeige.LancerNeige(raison)`. Avant 18 h en hiver, elle tombe le soir même à 21 h, sinon le lendemain. Pendant une mission ou un combat, elle attend jusqu'à 2 h, puis passe à la nuit suivante.
- **Météo, trêve** : `NuitDeNeige.Treve`. Un tir du joueur la termine, même sans toucher personne ; un tir de quelqu'un d'autre, non.
- **Météo, neige au matin** : la lumière × 1,4 ne vaut que la nuit. Gardée en plein jour, elle éblouissait.
- **Météo, neige qui fond** : à midi, la route est sèche, sinon l'adhérence ne serait pas redevenue normale comme le demande le document.
- **Météo, photo de la neige** : la première photo prise cette nuit-là (pas un selfie) est copiée pour le mur du café. L'effacer du téléphone ne l'enlève pas du mur.
- **Nuits couvertes** : le ciel renvoie un peu de lumière sur le sol, sinon la rue était noire sous un ciel clair.

## Problèmes notés

- **Corrigé, météo** : l'ombre des nuages se dessinait par-dessus toute l'image et la rendait blanche. Unity dessine toutes les passes d'une matière de ciel : cette passe a maintenant son propre fichier.
- **Corrigé, météo** : couper la météo remettait « Doux » une image plus tard, et effaçait un temps choisi juste après. La coupure est immédiate.
- **Météo, conduite existante** : lever le pied bloque les roues avant (elles tombent à 0 tour/min). Je n'y ai pas touché, mais dans une flaque la roue restée au sec freinait plus que l'eau : la résistance de l'eau a été réglée en conséquence.
- Météo : le confort du passager et la crispation du conducteur n'existent pas encore dans le jeu. L'aquaplaning est donné par `LectureConduite.Flotte` pour le jour où ils existeront.
- Météo : la réplique du chauffeur de taxi sur la première pluie n'est pas écrite, il n'y a pas encore de taxi qui parle.
- Météo : gouttes et sol mouillé coûtent 1,2 à 1,75 ms en 1920 × 1080 sur la puce intégrée de ce PC, pour une limite de 1,5 : à la limite, selon la mesure.
- **Pas atteint, météo** : déluge, 25 passants et la voiture du joueur en 1920 × 1080 : 18 à 22 ms par image dans l'éditeur, pour 16,7 demandés. Par beau temps au même endroit : 17 à 18 ms. La puce graphique intégrée est à sa limite (14 à 16 ms).
- **Corrigé, vaut pour tout le jeu** : pour choisir où poser un pied, chaque passant lançait jusqu'à 575 rayons, souvent aux mêmes endroits. Chaque point n'est plus sondé qu'une fois : 49 rayons au plus, 23 sur sol plat, même résultat (25 essais des pieds réussis). Avec 29 personnes : de 7,2 à 1,0 ms sous le déluge, de 2,8 à 0,75 ms par beau temps.
- **Corrigé, météo** : monter en voiture le parapluie ouvert le faisait tomber par terre. Il le replie et le garde.
- **Corrigé, voiture** : le pendentif du rétroviseur et la caisse pouvaient suivre un passant au lieu du joueur.
- Trois essais dépendaient du hasard ou de l'essai précédent (messages sur trois jours, voiture nouvelle, flèche gauche de la manette). Le jeu était juste, les essais sont corrigés.
- Météo : les sons ont été mesurés, pas écoutés.
- **Corrigé, circulation** : le joueur n'était parfois plus trouvé par les voitures au second lancement du jeu, car une minuterie gardait l'heure du lancement d'avant.
- **Corrigé, météo** : à la coupure de courant, le halo d'un lampadaire restait jusqu'à une demi-seconde dans la pluie.
- Essai « Autre tenue » : la tolérance passe de 0,85–1,15 s à 0,8–1,2 s, car la mesure commence une image en retard. Le jeu n'a pas changé.
- Météo : feux de circulation, caméras et rideaux électriques n'existent pas encore dans le jeu. La coupure n'éteint donc que lampadaires, enseignes et fenêtres.
- Météo : les passants n'ont pas de voiture à eux, donc personne ne court vers la sienne. Pas encore de police : la recherche ralentie par la pluie n'est pas branchée.
- Météo : les phrases des habitants sont provisoires, à relire.
- Météo : pantalon relevé, chaussures à la main et ancien porté sur le dos demandent des animations que le jeu n'a pas.
- Météo : pas de chiens qui se taisent, de cigarettes, de scooters garés ni de mer blanche : rien de tout cela n'existe encore dans le jeu.
- Météo : l'alarme des commerces n'existe pas encore. Quand elle existera, elle devra ignorer la cagoule si `VentMeteo.VisagesCouverts` est vrai.
- Météo : `Climatiseur`, `SolLisse`, `VitreEmbuee` et `VendeurDeParapluies` sont à poser dans la vraie ville. Ils n'existent que dans la scène d'essai.
- Météo : pas de chats sous les voitures, de concert de klaxons, de cocktail Molotov ni de scooters qui tombent : rien de tout cela n'existe encore.
- Météo : `VapeurBouche.Trahit` dit si un garde voit le souffle du joueur. Aucun garde ne cherche encore quelqu'un à couvert : à brancher.
- Météo : le parapluie ne frappe pas, le jeu n'a pas de mêlée. `Parapluie.Tordre()` est prêt. Pas de taxi non plus où l'oublier.
- Météo : les bruits du parapluie (ouvrir, retourner, gouttes) reprennent en provisoire le volet et la bâche.
- Météo : pas encore de journal du monde, de taxi, de livraison, de laveur de voitures, de balcons ni de balais. Les fonctions sont prêtes (`AttenteTaxi`, `DelaiLivraison`…), rien ne les appelle.
- Météo : `Commerce`, `DecorDeSuite`, `PanneauFlottant`, `ResponsableEnBottes`, `DecorDeNeige`, `CadreDuCafe`, `BoucheEgout.cortege` et `Quartier.deuxCotes` sont à poser dans la vraie ville. Ils n'existent que dans la scène d'essai.
- Météo : le metteur en scène et les rivaux n'existent pas encore. La trêve agit sur `CombattantPNJ` ; le futur metteur en scène devra lire `NuitDeNeige.Treve`.
- Météo : la neige n'a ni pyjamas, ni enfants (donc pas d'enfant qui garde le tas), ni gens qui dorment dehors : aucun modèle. Le jeune tombe à pied, il n'y a pas de scooter. L'ami, le vendeur de poisson, la cliente, le jeune, l'adolescent et la mère ont leurs phrases et leurs gestes, mais pas encore de personnage dans la rue.
- Météo : bonhomme, voiture garée, tas, verres de thé, bottes, caméra, meubles et panneaux sont des formes simples, à remplacer. Toutes les phrases sont provisoires.
- Météo : la neige se pose aussi sur le dessus des chaussures, comme sur le sol.
- **Images du ciel** (`Assets/Resources/Meteo/Ciel`, quatre photos) : provisoires, origine et licence non notées quand elles ont été ajoutées. À vérifier ou à remplacer avant toute sortie.
- L'essai « le café baisse d'autant » mesurait avant la fin du fondu de 1,5 s : il attend maintenant.

- Se relever après une chute : environ une fois sur huit, un os fait un à-coup de 5 à 6 cm au début (le document demande moins de 5). La case n'est donc pas cochée.
- **Corrigé : jambes figées hors caméra.** Quand la caméra ne voyait pas le personnage, Unity arrêtait de bouger ses os alors que l'IK et la physique s'en servaient. Cela faisait parfois glisser un pied dans les tests.
- Roulade dans une pente : le dos passe quelques centimètres au-dessus du sol au milieu du geste.
- Choc contre un mur haut : il le prend de face, pas vraiment de l'épaule. Il faudrait une capture faite pour ça.
- Sons du Glock : ils viennent de ton mp3, dont je ne connais pas la licence.
- Ancien test de la roue des armes : 4 échecs une fois sur trois lancements, 52 réussites sur 52 les deux autres fois. Il mesure des dixièmes de seconde en temps réel, et le PC était chargé.
- Rétroviseur intérieur : son miroir paraît tout blanc, il ne reflète rien.
- Espace Git LFS restant sur GitHub : je ne peux pas le vérifier sans ton compte.
- **Ton éditeur Unity ouvert est figé, à cause d'un de mes tests** (une boucle sans fin, corrigée depuis). Je n'ai pas voulu le fermer à ta place. Tu peux le fermer de force : il n'avait rien de non enregistré, seule la scène `Essai` y était ouverte. J'ai continué dans un second éditeur, sur une copie de travail (`%LOCALAPPDATA%\Temp\tn2`) qui pointe vers le même projet.
- Suspendu, en allant de côté : les jambes bougent peu. À refaire avec une vraie capture.
- Marche en visée de côté : un pied a glissé d'un coup pendant un lancement complet, mais pas dans le suivant. À surveiller.
- ~~Sons des portes~~ : branchés à l'étape 13.
- ~~Échecs isolés dans une longue série de tests (radio à la touche R, mur de 1,3 m)~~ : réglé à l'étape 13, c'était le changement de fenêtre de Unity.
- Un corps effondré dans l'eau coule comme sur terre : la poussée de l'eau sur le ragdoll reste à faire. Il se remet à nager dès qu'il reprend ses esprits.
- Se relever : une fois dans la série complète, une main a sauté de 7 cm au premier instant. Pas revu en trois essais.
- Mémoire du PC : deux Unity ouverts pendant des heures ont presque rempli les 14 Go. Mon éditeur a été redémarré, et il l'est maintenant avant qu'il grossisse trop.
- Photos de test : quand une tête tourne très vite, les lunettes et la barbe paraissent décalées. Vérifié sur l'écran du jeu : le défaut n'existe que dans mes photos.
- Son étouffé à 753 Hz au lieu de 700 : ma première explication était fausse. La portière de droite était tordue par erreur ; corrigé à l'étape 10.
- Conduite existante, non modifiée : à fond au démarrage, les roues avant patinent énormément (plus de 400 km/h au bord du pneu à 20 km/h réels). Quand on lâche l'accélérateur juste après, elles se bloquent parfois et la voiture freine fort. À toi de décider s'il faut le corriger.
- Se relever après une chute : très rarement (moins d'une fois sur cinquante), une main fait un petit à-coup de 7 cm au tout début. Une correction essayée était pire, je l'ai annulée.
- **Corrigé : il marchait droit dans la voiture** quand il fallait en faire le tour pour atteindre la portière. Le défaut datait de l'étape 5 ; il la contourne maintenant.
- **Trouvé et réparé** : un passant qui se relevait sous une voiture la projetait à 130 km/h. Il attend maintenant que la voiture soit passée.
- **Trottoir descendu avec la bonne jambe d'abord** : pas fait. La boiterie marche, mais le choix du pied au bord d'un trottoir reste au hasard.
- Les anciens essais de `ZONES_DU_CORPS.md` (états, bras, jambes, passants) ont été relancés et remis d'accord avec `ReactionBalle` à la série globale.
- La chute « retenu » (main sur un appui jusqu'à ce qu'elle lâche) vient avec l'étape 7.
- Le corps physique du joueur a changé de volume avec celui des PNJ : ses anciens essais de chute ont été relancés à la série globale.
- Les orteils du joueur passent sans doute un peu sous le sol quand il se relève : la correction n'existe que pour les PNJ.
- Face à un mur tout proche, la main ne glisse que de 25 cm : les genoux touchent le mur et la physique prend le relais avant les 60 cm.
- Le joueur ne sert pas encore d'appui à un PNJ blessé.
- Après sa rage, il s'arrête net même en pleine fusillade : c'est ce que demande le document, à juger en jouant.
- `TrafficSpawner` et les barres de vie cherchent encore une caméra étiquetée « MainCamera ». Dans `SampleScene`, il n'y en a pas : des voitures peuvent apparaître devant le joueur. Non modifié, car cela touche à la circulation. Remède : donner l'étiquette « MainCamera » à la caméra du joueur.
- Il manque de vraies paroles (jurons, phrases interrompues) : un grognement les remplace.
- « Distinguer un blessé d'un mort » demande quelqu'un qui ne connaît pas les règles : la photo `reaction_blesse_ou_mort` est prête, à toi de la montrer.
- Tirer un blessé n'a pas d'animation à lui : c'est la marche accroupie en arrière, avec les mains placées par le calcul.
- Celui qui se rend lève les mains debout ; la version à genoux n'existe pas encore.
- Un gilet cassé ne se voit pas encore : seuls le son et le sang changent.
- Les gilets sont taillés pour le modèle actuel. Avec un autre modèle, ils protègent mais ne se voient pas : relancer le menu de fabrication.
- **Rien à dire** : les phrases de la rue (« il lui a tiré dans le genou », « Le chirurgien ») existent, mais personne ne les prononce. Il manque des dialogues.
- Pas encore fait pour les rivaux : la cicatrice sur la peau, l'arme plus légère quand le bras est faible (il n'y a que des pistolets), et « il vient en voiture ou entouré » (les PNJ ne conduisent pas).
- Les blessés ne « parlent pas plus facilement » : il n'y a pas d'interrogatoire dans le jeu.
- Téléphone : le pouce n'atteint pas les coins de l'écran, comme en vrai. Il va aussi près que possible.
- ~~Le crâne du modèle a une ligne d'ombre franche~~ : corrigé à la fin.
- Lampe : les PNJ n'ont pas de vraie vision. Ils tournent la tête et un signal `Lampe.LumiereVue` part, mais personne ne vient encore voir. À brancher avec la future vision.
- Attente : « chez lui, il dort » n'est pas fait, il n'y a pas encore de maison. Les gens passent à vitesse normale pendant que le ciel défile.
- Attente : s'asseoir et s'adosser sont calculés sans animation. À remplacer par de vraies animations.
- Notifications : un signal part quand la sonnerie s'entend à 8 m, et les gens tournent la tête. Aucun ennemi ne cherche encore quelqu'un au bruit.
- Messages : les textes d'essai sont provisoires, à réécrire par l'équipe. Aucun personnage de la ville n'est encore relié à un contact : poser `PersonneDuRepertoire` dessus.
- Secours : aucune ambulance n'arrive, le blessé est soigné sans qu'on voie personne.
- Appels : pas de murmure de voix ni de gestes de la main libre, à voir avec les dialogues.
- Photos : pas de grimace, le visage du modèle ne bouge pas. Il salue de la main.
- Photos : un policier photographié demande d'arrêter, rien de plus tant que la police n'existe pas.
- Voitures : aucun `Garage` posé dans la ville, à toi de choisir les places.
- Voitures : le jeu ne sauvegarde pas encore la place réelle des voitures. Au chargement, l'application repart de l'endroit où la scène met la voiture.
- Voitures : la dépanneuse elle-même ne se voit pas. La voiture change de place seulement quand personne ne la regarde.
- ~~Voitures : pas de saleté~~ : elle existe maintenant.
- En voiture : la règle du passager est prête, mais le joueur n'est jamais passager tant que le taxi est reporté.
- Klaxon : le personnage ne sourit pas et ne souffle pas, le visage du modèle ne bouge pas.
- Horoscope : l'homme n'a pas de vraies claquettes aux pieds, le modèle porte des chaussures. On les entend.
- Horoscope : les onze autres scènes et les dix autres clins d'œil restent à écrire, comme demandé dans le document.
- ~~Banque : la perte d'espèces quand quelqu'un le bat~~ : essayée et corrigée à la fin.
- Banque : aucun distributeur n'est posé dans la ville, à vous de choisir les endroits.
- La case « attendre 10 h » reste vide : factures et prévisions sont vérifiées et identiques, mais les livraisons n'existent pas encore.
- Téléphone 13 : aucun autocollant, papier ou `LieuDeRendezVous` n'est posé dans la ville. À glisser depuis `Assets/Environment/Chut`. Sans lieu posé, le rendez-vous se fait dans un coin libre à une centaine de mètres. En attendant, le panneau F5 donne un marchand et tous les canaux.
- Téléphone 13 : « arriver suivi par la police » (-30) est prêt et testé, mais la police ne suit encore personne : `MessagerieChut.SuiviParLaPolice` est à brancher.
- Téléphone 13 : le faux marchand prend l'argent, sans combat ni arrestation.
- Téléphone 13 : photographier l'écran d'un autre téléphone n'existe pas (les passants n'ont pas de téléphone). La capture d'écran, elle, prévient bien le contact.
- Téléphone 13 : à la rencontre, seule la liasse de billets se voit. L'objet acheté va directement dans l'inventaire.
- Liste des touches : à couvert, dans l'eau, au distributeur et dans la roue des armes, elle existe mais n'a pas été regardée à l'écran.
- Corrigé : les chutes animées après une balle ne jouaient plus. Une ligne du code s'était retrouvée dans un commentaire à l'étape 9 des réactions ; ils restaient figés 2,5 s debout avant de tomber.
- Corrigé : contre un mur, un pied passait 14 cm sous le sol au moment où la physique prend le relais.
- Corrigé : un ami qui tire un blessé à couvert abandonnait en faisant demi-tour, ou montait en l'air avec lui contre un muret.
- Couché tout contre un mur, la tête peut encore y entrer de quelques centimètres, rarement (une fois sur trois passages).
- Occasionnel : à l'arrêt, pendant le petit geste « il regarde autour », un pied glisse de 15 cm. Vu une fois en quatre passages, 1 cm les autres fois.
- Occasionnel : un passant prudent touché par une balle ne va pas toujours jusqu'au muret (7 fois sur 8).
- Occasionnel : l'essai du couvert derrière le mur de 1,3 m a échoué dans trois séries complètes, jamais seul ni dans la dernière. Cause inconnue ; l'essai note maintenant ce qui l'entoure quand il échoue.
- Un objet net devant un décor flou garde un léger halo sur le décor : c'est une limite de l'effet d'Unity. Invisible sur la voiture dans les photos à 80 km/h.
- Coût du flou : entre 0,9 et 2 ms par image selon le passage, en 1920 × 1080, sur la puce graphique intégrée AMD de ce PC. La limite de 1 ms n'est pas démontrée : test non coché.
- Les sons sont mesurés, pas écoutés : le volume et le timbre du moteur restent à juger à l'oreille.
- L'enregistrement « étapes 1 à 3 » du flou n'était pas arrivé sur GitHub, qui coupait l'envoi à cause de sa taille. Il y est depuis `b467c86`, et chaque envoi est maintenant contrôlé en ligne.
- **Coupure brutale du PC** pendant l'étape 3, juste après une série d'essais. Aucune erreur de carte graphique ni de disque dans les journaux de Windows. Depuis, un seul Unity ouvert, 60 images par seconde au plus pendant les essais, et les processus d'importation au repos sont refermés.
- **Halos décalés (défaut de l'étape Feux, corrigé)** : ils étaient posés à la place calculée de la voiture et non à la place affichée, jusqu'à 44 cm devant la lampe à 80 km/h. `AffichageFluide.Decalage` donne maintenant cette place ; mesuré à 0,0 cm de jeu.
- **Envoi vers GitHub** : l'étape 8 (34 Mo de textures) a été refusée deux fois, le serveur a coupé l'attente (erreur 408). Réglé : les gros fichiers partent un par un, puis la branche. Rien n'a été forcé ni réécrit.
- **Corrigé, vrai défaut de l'étape Roues** : chaque voiture refaisait ses propres photos de jantes, 27 Mo par roue, jamais libérées. La mémoire aurait grossi à chaque voiture. Une seule photo par modèle maintenant : mémoire graphique de 3,6 à 0,9 Go.
- Corrigé : le voile du soleil dessinait une ligne nette sur les façades, à hauteur de l'horizon.
- Le PC a manqué de mémoire pendant la première série complète, arrêtée en route. Elle a été refaite par paquets.
- Le document dit que l'option « Interpolate » d'Unity ne change pas la conduite. C'est faux ici : 18 cm et 0,7 km/h d'écart. D'où l'affichage fluide, qui ne touche pas à la physique.
- **Corrigé : bruit de sirène dans les virages**. C'était le « chant » des pneus : presque une seule note, jouée par quatre roues à la fois. Les trois sons sont refaits à partir d'un vrai enregistrement, sans note. Mesuré en virage : la note passe de 22 % à 12-13 % du son.

## Modèles réalistes (nuit du 28 au 29 décembre 2026)

Demande : refaire tous les modèles de la bibliothèque de La Goulette avec `MODELES_REALISTES.md`, dans Blender seulement. Unity n'est pas touché.

**Pourquoi la première bibliothèque était plate** (les cinq questions du document, dans l'ordre) :

1. Les matières étaient bien posées et leurs images trouvées. Mais **43 textures sur 84 étaient calculées par ordinateur** (rubrique « procédural » d'ambientCG), dont l'enduit et la brique principaux. Aucune photo derrière, donc un aspect de dessin animé.
2. La normal map passait par le bon nœud, en « Non-Color ». Son effet était correct mais trop faible.
3. Les UV existaient, à la bonne échelle.
4. **La hauteur était presque oubliée** : elle servait seulement de petit relief, à un tiers de sa force, et jamais pour mélanger deux matières.
5. **La scène n'avait ni soleil, ni ciel, ni reflets** : le fichier s'ouvrait en vue « Solide », avec des images réduites. Impossible de juger.

En plus : la couleur des photos était ramenée au gris puis teintée d'une couleur unie, la rugosité variait à peine, la saleté n'était que sur les murs, et les triangles partaient dans des détails invisibles (2 166 pour une fenêtre moyenne, contre 500 à 900 demandés).

- Retiré à la demande : tous les véhicules (5 bateaux, kayak, remorque à bateau, vélo, mobylette). Il reste 997 modèles, classés dans `TRI_MODELES.csv`.
- Gardés, car ce ne sont pas des véhicules : charrettes de marchand, chariot de marché, brouette, benne. À dire si vous les vouliez aussi supprimés.

**Premier palier reçu (29 décembre)** : le mur d'enduit cassé sur brique, noté par un agent séparé qui ne voit que les images. Notes des cinq essais : 10, 10, 11, 11, puis **13/16 sans aucun 0**. Ce qui a tout changé : une vraie photo de vieilles briques, des plaques d'enduit plus grandes, une tranche épaisse et irrégulière. Remarques qui restent : brique un peu molle, humidité au dessin trop net, trous encore peu profonds.

**Atelier de finition écrit** : chaque pièce garde son nom et ses dimensions, mais reçoit des images photographiées, des arêtes cassées, un léger désordre, des masques d'usure et de saleté, des coulures, trois niveaux de détail et un budget de triangles.

**Plantes refaites** : les arbres portent de vrais rameaux photographiés (16 planches : ficus, olivier, oranger, laurier, vigne, bougainvillier, cyprès, araucaria, faux-poivrier…), les palmiers de vraies palmes, avec des palmes sèches et un tronc en écailles. La lumière traverse les feuilles.

**Objets remplacés par de vrais objets scannés** (Poly Haven, CC0) : climatiseurs, fût, cartons, sacs de ciment, canapé, télé, pneus, ardoise, armoires électrique et télécom, sacs poubelle, chaises en plastique, borne d'incendie. Le détail est recopié dans des images, le modèle reste léger (44 à 870 triangles). Les marques et les étiquettes en anglais les plus visibles ont été effacées ; « CEMENT » est devenu « CIMENT ». Deux scans ont été écartés : le jerrican (bidon américain) et la plaque d'égout (« WATER » en relief).
- Corrigé en route : mon tri des faces cachées retirait des faces visibles, d'où des trous noirs. Il est maintenant plus prudent et compte les bords ouverts.

**Contrôle automatique (`controle_modele.py`)** : il refuse une pièce si une image manque ou est mal branchée, si une forme est calculée, si la rugosité est constante, si le relief est trop faible, si le budget est dépassé, si des découpes sont inutiles, si une face est à l'envers, si l'image est étirée ou si la taille a changé de plus de 2 %. Premier passage : 495 reçues sur 590. Après corrections : **913 reçues sur 913** (les 84 murs ne sont pas des modèles, voir le document).
- Vrais défauts trouvés et corrigés : le sommet des tas de sable et de filets était troué ; les grandes faces plates étiraient leur image ; les consoles d'auvent étaient à l'envers ; les grilles de fenêtre avaient perdu leurs pattes de fixation.
- Limites relevées par moi, car le document ne les fixe pas : vitre cassée 550, pavés de verre 800, marches 400, panneau routier 400, claustra 1 000, grand portail à deux vantaux 2 000, grille de fenêtre 1 500, génoise 150 par mètre (le document dit 20 à 60 pour une corniche simple).

**Premiers modèles de façade** : photographiés un par un dans la salle d'examen. Défauts vus à l'œil et corrigés pour toute la bibliothèque :
- les bords usés des moulures étaient dessinés en créneaux, comme des dents carrées : les 11 planches ont été refaites avec des arêtes qui ondulent ;
- les panneaux de porte et de volet étaient de simples boîtes : ils ont maintenant des bords en pente qui accrochent la lumière ;
- les ferrures des persiennes passaient sur les lames, et un jour restait en haut du volet ;
- les coins au-dessus des portes en arc formaient un rectangle en creux ;
- le rideau de fer avait des taches noires partout : c'est maintenant de la rouille, surtout en bas ;
- le laiton était presque blanc.
- les éclats de peinture étaient dessinés, sans épaisseur : le bois peint et le fer peint ont été refaits. La peinture se déchire, se soulève au bord et tombe d'un cran sur le bois ou la rouille. On le voit même en gris ;
- deux planches voisines d'une porte montraient le même éclat à la même hauteur : chaque lame lit maintenant un autre endroit de l'image ;
- les volutes de fer forgé avaient 7 côtés : 12 par tour maintenant. J'ai dû augmenter la limite de triangles de 14 pièces de fer forgé (portes à volutes 2 500, grilles à cœurs et à ronds 2 000 à 2 200, portail à volutes 3 200, lampadaires de l'avenue 1 800 à 3 000) ;
- le lampadaire de l'avenue a été remodelé d'après les photos 1, 5, 8 et 10 : pied rond à étages, fût bagué, lanternes évasées, bronze brun.

**Premières notes de l'agent séparé : deux refus, et une cause commune.** La persienne bleue a eu 10/16 et la porte bleue en arc 9/16 (il faut 13/16). Les reproches étaient presque les mêmes, donc j'ai changé la recette de la peinture pour toute la bibliothèque au lieu de corriger deux pièces :
- les écailles sont maintenant nettes à 50 cm, avec une vraie épaisseur, une sous-couche claire et le bois gris ou la rouille dessous. Elles passent d'une face à l'autre au lieu de s'arrêter net sur l'arête ;
- les arêtes sont plus rondes, et la peinture n'a plus la même brillance partout ;
- les textures des bords et des moulures sont en 4K (1 024 points par mètre) ;
- les deux vantaux d'une porte ou d'un volet n'ont plus la même teinte ;
- **persienne** : elle a un cadre de bois fixe autour des vantaux ;
- **porte en arc** : les vantaux ne faisaient que 1,55 m de haut. L'arc est plus plat, ils font environ 2 m. La porte garde ses dimensions totales. Sa limite de triangles passe de 1 500 à 2 600.

Les 21 familles ont été refaites, puis contrôlées : 913 pièces sur 913. Dans ce contrôle, l'eau, le thé et l'huile comptent comme du verre : on ne leur demande pas de carte de couleur ni d'occlusion.

Mémoire : une fabrication a été coupée par manque de mémoire, au milieu de l'écriture de deux textures (enduit et béton). Elles ont été refaites en entier. Depuis, les textures et les photos se font une par une.

**Avant de faire renoter**, trois défauts vus à l'œil et corrigés partout :
- la décoloration au soleil faisait des taches de camouflage à bords nets, surtout sur les toiles : elle est maintenant douce, plus forte sur le dessus ;
- sur les formes courbes (arcs, consoles, encadrements cintrés), la texture recommençait à chaque facette, comme des pierres empilées : elle suit maintenant la courbe d'un seul trait ;
- les consoles du balcon étaient de simples triangles : ce sont maintenant de vraies consoles moulurées.

Les 21 familles ont été refaites et contrôlées de nouveau : 913 sur 913.

**Neuf premières pièces de façade notées : une seule acceptée.** La persienne (13/16) passe. Les huit autres pièces de façade ont eu entre 8 et 12, puis encore entre 8 et 12 au deuxième essai. La porte en arc en est à son troisième refus (9, 12, 12). J'ai donc arrêté les retouches pièce par pièce et repris les causes communes :
- **écailles dessinées au trait** : sous l'éclat, on voit et on sent maintenant la vraie matière (rouille grenue, bois gris, mortier), pas seulement un contour ;
- **rouille sans cause** : elle suit les filets d'eau, avec sa coulure ; il n'y en a presque plus au milieu d'une tôle saine ;
- **enduit en peau d'orange** : l'enduit peint est lisse, comme taloché ; seul le mortier cassé est rugueux ;
- **moulures en tôle ondulée** : une doucine ou un boudin lit une seule bande de texture, et la lumière y glisse ;
- **bords tirés à la règle** : de vrais éclats sont taillés dans l'arête des longues pièces ;
- **courbes à facettes** : éventail de la porte, ventre des grilles, bouche du climatiseur, festons du store ;
- **toile** : les plis viennent d'une vraie simulation de tissu, grands et fins mélangés ;
- **marbre** : veines plus franches, plus brillant, sans écailles.

Formes refaites en plus : consoles de balcon sculptées (côte et enroulements), moulures de dalle, coffre de store en aluminium, galon blanc, petits bois moulurés et jet d'eau des fenêtres, lames de rideau de fer un peu fatiguées, tuyaux de climatiseur qui rentrent dans le mur.

Outil photo corrigé : sur une pièce à deux vantaux, l'image « sans relief » montrait des vitres grises. C'était l'outil, pas la pièce.

**Usure séparée de la base (29 décembre).** La rouille, la saleté et la peinture écaillée ne sont plus peintes dans les textures de base. Chaque pièce a maintenant trois choses à part : une matière propre un peu vécue, une matière d'usure commune à toute la bibliothèque (`Matieres/Usure.blend`), et un masque qui dit où l'usure apparaît. Un seul réglage par pièce, `usure`, de 0 à 1 (0,4 par défaut). La règle et les exceptions sont dans `docs/JOURNAL.md`.

- Les 8 bandes de texture et les scans rouillés (borne, fût, bidon, armoire électrique) ont été nettoyés ; les images d'origine sont gardées.
- Les formes n'ont pas été refaites. Seules retouches : des coupes inutiles retirées, des volutes plus rondes, et le linge de la bassine qui pend avec de vrais plis.
- Contrôle complet : 913 pièces sur 913. Le contrôle refuse maintenant une pièce sans réglage, ou dont l'usure n'est pas la matière commune.
- Rouille ensuite assombrie, encore trop orange sur les premières photos. Ce changement est dans le fichier commun : aucune pièce n'a été refaite pour ça.
- Chaque modèle étalon a une image de plus, `10_usure.jpg` : 0, 0,4 et 1, à 3 m et à 50 cm.
- Les photos ont été coupées une fois par manque de mémoire, pendant qu'un jeu tournait. Elles passent maintenant par petits lots, sur le processeur et en priorité basse.

### 29 décembre, soir : quatre refus, et ce qu'ils ont appris

Le juge séparé a noté pour la troisième fois la corniche (11), le climatiseur (12), le store (10) et le balcon (12). Il fallait 13 : ces quatre pièces sont refusées, elles sont dans `A_TELECHARGER.md` et ne seront pas représentées.

Ses remarques se répétaient, donc la cause était commune. Corrigé pour toutes les pièces :

- **Points bruns dans l'enduit.** Ils étaient dans la photo de départ, donc visibles même à usure 0. C'était contraire à la règle « base propre ». La texture est nettoyée à la source.
- **Brillance.** L'enduit peint va maintenant du satiné au farineux.
- **Coulures.** L'eau sale descend sous les saillies d'enduit, et la surface y devient plus mate.
- **Rouille.** Moins de taches au milieu des tôles, là où rien ne les explique.
- **Bords.** Les arêtes d'enduit et de pierre sont plus ébréchées.
- **Carreaux.** Un sur trois environ s'ébrèche, plus tous de la même façon.

Formes reprises : clocher (les écailles suivaient des triangles), arc de la porte du fort (fentes noires), bandeau de magasin (c'est une tôle peinte, plus un mur), panneau stop (la barre blanche en faisait un sens interdit), lanterne de fonte plus ronde, joint autour du caisson lumineux.
