# Tunis Noir : le téléphone

Ce fichier décrit le téléphone du joueur et ses quatorze applications : Téléphone, Messages, Photos, Voitures, Taxi, Banque, Météo, Lampe, Réveil, Livraison, Chut, Horoscope, Klaxon et Réglages. La **carte n'en fait pas partie** : elle a sa propre touche.

- Regarde d'abord ce qui existe déjà : interface, sauvegarde, contrôles, `GestionnaireEtats`, `MainsIK`, `FicheVehicule`. Complète, ne recrée pas.
- Le code doit pouvoir servir à d'autres applications et à d'autres personnages. Un PNJ peut aussi tenir un téléphone.

## L'idée

C'est un **vrai objet**, que le personnage sort de sa poche et tient dans la main. Ce n'est pas un menu qui met le jeu en pause.

Trois règles :

1. **Le monde continue.** On peut marcher, être surpris ou rater quelque chose pendant qu'on lit.
2. **L'écran répond tout de suite.** Le pouce suit l'action, il ne la retarde jamais.
3. **Ajouter une application doit être facile** : une fiche, un écran, et rien d'autre à modifier.

## 1. Tenir le téléphone

### Le sortir et le ranger

| Temps | Le personnage | Le téléphone |
| --- | --- | --- |
| 0 s | La main gauche va vers la poche | – |
| 0,25 s | Elle attrape le téléphone | L'objet apparaît dans la main |
| 0,5 s | Il le lève devant lui, tête baissée | L'écran s'allume, la version agrandie apparaît |
| 0,6 s | Le pouce est prêt | On peut s'en servir |

Le ranger prend 0,35 s. Les boutons appuyés pendant la sortie sont gardés en mémoire et exécutés dès 0,6 s.

- Il se tient de la **main gauche**. La droite garde l'arme au repos, ou reste libre.
- L'IK place la main à 35 cm du visage, légèrement sous le menton. Le coude reste près du corps.
- Le **pouce** vise l'endroit touché sur l'écran, ramené à sa zone de mouvement. Pour écrire un message, les deux mains servent si la droite est libre.
- La tête regarde l'écran avec un poids de 0,6. Toutes les 3 à 5 s en marchant, il lève les yeux pour voir où il va.
- La nuit, l'écran éclaire faiblement son visage et ses doigts.
- Quand quelqu'un marche vers lui ou qu'une voiture approche, `Regard` passe avant l'écran.

### Bouger en même temps

| Situation | Règle |
| --- | --- |
| Marcher | Possible, à 1,2 m/s |
| Trotter, sprinter | Range le téléphone, sauf pendant un appel |
| Appel en cours | Marche, trot et portes possibles. Le téléphone est à l'oreille |
| Viser, tirer, ouvrir la roue des armes | Range le téléphone immédiatement |
| Être touché ou bousculé fort | Le range ou coupe l'appel |
| Grimper, nager, se battre | Refusé |
| À couvert | Possible |

Utilise le canal « Haut du corps » de `GestionnaireEtats`.

### En voiture

- Le téléphone se pose sur un **support** du tableau de bord. S'il n'y en a pas, ajoute un point vide et une forme simple.
- La main droite le touche, comme la radio : regard, main, contact, retour. Elle attend la fin d'un changement de vitesse.
- Au-dessus de 10 km/h, seuls les appels sont possibles, en mains libres. Les autres applications attendent l'arrêt.
- À l'arrêt, tout fonctionne. La vue passe à la version agrandie, sans changer la caméra.
- Cette limite concerne le conducteur. Un **passager**, par exemple dans un taxi, garde son téléphone en main et peut tout faire.

### Commandes

| Action | Clavier et souris | Manette |
| --- | --- | --- |
| Sortir, à pied | F | Flèche droite |
| Sortir, en voiture | F | LB + flèche du haut |
| Se déplacer dans l'écran | Souris, ou flèches | Flèches |
| Valider | Clic gauche, ou Entrée | A |
| Retour | Clic droit court, ou Retour arrière | B |
| Ranger | F, ou retour depuis l'accueil | B depuis l'accueil, ou B maintenu |
| Tourner la caméra, téléphone en main | Clic molette maintenu | Stick droit |
| Allumer ou éteindre la lampe, à pied | F maintenu | Flèche droite maintenue |
| Décrocher | F | La touche qui sort le téléphone |
| Refuser un appel | F maintenu | La même, maintenue |

**Quand le téléphone est sorti**, ces touches lui appartiennent : un clic ne tire pas, A ne fait pas sauter et les flèches ne changent ni la radio ni l'épaule de la caméra. Dès qu'il est rangé, elles reprennent leur rôle.

- **Viser reste possible à tout moment :** clic droit **maintenu** plus de 0,15 s, ou la gâchette de visée. Le téléphone se range et l'arme se lève. Seule exception : la lampe allumée, avec une arme de poing.
- Sprinter, sauter au clavier ou ouvrir la roue des armes le range aussi.
- « Maintenu » signifie plus de 0,4 s, sauf pour viser.
- Pendant que ça sonne, F et son équivalent à la manette servent seulement à décrocher ou à refuser, jamais à allumer la lampe, que le téléphone soit en main ou dans la poche.
- Dans Photos, le stick droit et la souris dirigent l'appareil.
- À pied, le personnage se déplace toujours avec ZQSD ou le stick gauche.
- En cas de conflit, choisis une autre touche et note-le.

### L'heure du jeu

Regarde d'abord si le jeu a déjà une horloge. Sinon, crée un seul service `HeureJeu` : **1 minute réelle = 24 minutes de jeu**, donc une journée dure une heure. C'est un réglage.

Dans ce fichier, « heures de jeu » suit cette horloge. Toutes les autres durées sont réelles.

### La carte, à part

La carte s'ouvre **directement**, sans sortir le téléphone : **M** au clavier, **Select** à la manette à pied, Select maintenu en voiture, où l'appui court change déjà de vue.

- Réserve seulement la touche et une fonction `OuvrirCarte(raison)`. La carte aura son propre fichier.
- Taxi et Voitures peuvent l'appeler pour choisir ou montrer un lieu. Tant qu'elle n'existe pas, ils utilisent une simple liste de lieux.

## 2. L'écran

- **Une seule image, affichée à deux endroits :** sur le téléphone dans la main, et en grand en bas à droite. Les deux montrent toujours la même chose.
- Format 540 × 1170 pixels. La version agrandie occupe 62 % de la hauteur de l'écran du joueur, avec une taille réglable.
- L'image se met à jour à 30 images par seconde, seulement quand l'écran est allumé.
- Utilise l'outil d'interface déjà présent dans le projet.

### Ce qu'on voit partout

- **En haut :** l'heure du jeu, le réseau, la batterie à titre décoratif, un point si une notification attend.
- **Accueil :** fond d'écran et icônes, quatre par ligne. Quatre applications restent fixes en bas : Téléphone, Messages, Photos, Voitures.
- **Écran verrouillé :** l'heure, la date et les notifications. Il s'ouvre directement, sans code.
- Style sobre, lisible, inventé. N'imite aucune marque réelle et n'utilise aucun logo existant.
- Les icônes sont des formes simples. Les fonds d'écran sont de vraies images trouvées sur internet : n'en fabrique pas. Tout est provisoire.

### Le réseau

| Barres | Où | Effet |
| --- | --- | --- |
| 3 à 4 | En ville | Normal |
| 1 à 2 | Loin du centre, sous-sol | Voix hachée, photos envoyées avec du retard |
| 0 | Tunnel, zone isolée, ou panne | Aucun appel. Les messages partent et arrivent au retour du réseau |

Une fonction `CouperReseau(zone, duree)` permet à l'événement « Réseau téléphonique coupé » du guide PNJ de s'en servir.

### Les notifications

1. Le téléphone vibre dans la poche. Le personnage baisse légèrement la tête ou touche sa poche, s'il ne fait rien d'important.
2. Un petit bandeau s'affiche 4 s, avec l'application et le nom.
3. Sortir le téléphone pendant ce temps ouvre directement le message.

- Jamais de bandeau pendant un combat : ils attendent 10 s de calme.
- Trois notifications de suite sont regroupées.
- Le son dépend des réglages : sonnerie, vibreur ou silence. En sonnerie, les **PNJ proches l'entendent** à 8 m, ce qui peut trahir quelqu'un de caché.

## 3. Téléphone

Quatre onglets : favoris, récents, contacts, clavier.

### Appeler

| Étape | Durée | Détail |
| --- | --- | --- |
| Composer | 0,5 s | Le téléphone monte à l'oreille |
| Sonnerie | 2 à 12 s | Selon la personne |
| Conversation | Variable | Sous-titres, 2 ou 3 réponses possibles |
| Fin | 0,4 s | Il regarde l'écran, puis range le téléphone |

**Répond-on ?** Chaque contact décide selon sa vie :

| Situation du contact | Résultat |
| --- | --- |
| Libre, bonne relation | Décroche en 2 à 5 s |
| Au travail | Décroche tard, parle vite, ou rappelle plus tard |
| Il dort | Ne répond pas, ou répond fâché |
| Il est à côté du joueur | Il sort **son** téléphone, regarde, et parle en vrai |
| Relation très mauvaise | Refuse l'appel |
| Mort, arrêté ou numéro changé | Message du réseau |

- S'il ne répond pas, il peut rappeler ou écrire dans les 2 heures de jeu.
- Les horaires et les relations viennent de `FichePNJ`, s'ils existent déjà. Sinon, donne-leur des valeurs simples, faciles à remplacer.
- Les PNJ proches entendent la conversation à 5 m. Parler bas, en étant accroupi, réduit cette distance à 2 m.
- Crée aussi un contact **Secours**. Appeler pour un blessé déclenche l'événement déjà prévu dans `ZONES_DU_CORPS.md`.

### Recevoir un appel

Le joueur a 15 s pour décrocher. Un refus et un appel manqué ne racontent pas la même chose : le contact peut réagir différemment.

## 4. Messages

- Une conversation par contact, avec les bulles, l'heure, « lu » et une photo de profil simple.
- Le joueur répond avec **2 ou 3 réponses proposées**, qui changent la suite. Il peut aussi ne jamais répondre, et cela compte comme une réponse après un certain temps.
- « Écrit… » s'affiche pendant un temps réaliste : 1 s, plus 0,04 s par caractère, 6 s au maximum.
- On peut envoyer une photo, ou sa position.
- Des groupes sont possibles, jusqu'à 6 personnes.

### D'où viennent les messages

| Origine | Exemple |
| --- | --- |
| Histoire ou mission | Un rendez-vous |
| Vie du contact | « Tu passes au café ce soir ? » |
| Événement de la ville | « Ne passe pas par l'avenue, c'est bloqué » |
| Acte du joueur | « On m'a dit que c'était toi, hier » |

- Les marchands d'armes et les affaires louches n'écrivent **jamais** ici : ils passent par Chut.
- Un message est une **fiche** : contact, condition, texte, réponses, délai, suite. On en ajoute sans toucher au code.
- Au maximum 4 messages non demandés par jour de jeu : au-delà, le joueur ne les lit plus.
- Crée 3 contacts d'essai et 5 conversations courtes. L'équipe écrira les vrais textes plus tard, en français avec du tunisien.

## 5. Photos

### Prendre une photo

- Le personnage tient le téléphone devant lui. Le jeu **reste à la troisième personne** : on le voit cadrer, et le viseur s'affiche sur l'écran agrandi.
- La souris ou le stick droit dirige l'appareil. Le corps suit au-delà de 60°.
- Zoom de 1 à 4, flash, retardateur de 3 s, et **selfie** : le bras se tend, il regarde l'objectif.
- Le déclencheur agit en moins de 0,1 s. L'image rejoint ensuite la galerie en bas à gauche.
- Image de 1080 × 1440 pixels, en JPG. La caméra du téléphone ne calcule son image que lorsque l'application est ouverte.

### Ce que la photo sait

Chaque photo garde aussi des informations : le lieu, le jour et l'heure, les personnes, les véhicules et l'acte en cours. Une personne ou un objet compte s'il est visible à 30 % au moins et à moins de 40 m, sans zoom.

Elle peut donc servir de **preuve**, plus tard, sans rien recoder.

### Réactions

| Personne photographiée | Réaction |
| --- | --- |
| Sociable | Pose, ou fait une grimace |
| Timide | Se détourne |
| Fort tempérament | « Tu filmes quoi, là ? », puis s'approche |
| Policier | Demande d'arrêter |

### La galerie

- Regarder, zoomer, envoyer, supprimer, mettre en fond d'écran.
- 200 photos au maximum. Les plus anciennes sont proposées à la suppression, jamais supprimées toutes seules.
- **Avant et après :** quand le joueur photographie à nouveau un lieu, à moins de 5 m du même endroit et dans la même direction à 20° près, le jeu propose de comparer les deux images. C'est l'idée prévue dans le guide PNJ.

## 6. Voitures

La liste des voitures du joueur, avec une photo, un nom qu'il peut changer et la plaque.

| Information ou action | Détail |
| --- | --- |
| **État** | Carrosserie, vitres et portières, lus dans `DegatsVisibles`. Saleté, si elle existe |
| **Où elle est** | Le dernier endroit où il l'a garée, avec la distance et la rue |
| **La retrouver** | Un repère discret jusqu'à 30 m, puis plus rien |
| **Verrouiller, déverrouiller** | Voitures récentes seulement, à moins de 40 m : clignotants et petit bip |
| **La faire sonner** | Klaxon et feux pendant 3 s, à moins de 80 m |
| **Dépannage** | Une dépanneuse l'emporte au garage le plus proche |
| **Radio** | Station et volume choisis au démarrage |

- Une case `Connectee` dans `FicheVehicule` dit si elle accepte les commandes à distance. Une vieille voiture n'affiche que ses informations.
- **Une voiture n'apparaît jamais par magie** à côté du joueur. Le dépannage demande 3 heures de jeu et un prix provisoire. Si le compte est vide, il devient une facture. Elle change de place seulement quand personne ne la voit.
- Si elle est volée ou déplacée sans lui, l'application montre encore l'ancien endroit. Il découvre la place vide.
- Si le joueur ne possède pas encore de voiture dans le jeu, considère la voiture existante comme la sienne.

## 7. Réglages

| Réglage | Choix |
| --- | --- |
| Fond d'écran | 10 images fournies, ou une photo du joueur. Accueil et verrouillage séparés |
| Apparence | Claire, sombre, ou selon l'heure |
| Couleur des accents | 6 couleurs |
| Coque | 6 couleurs, visibles sur l'objet dans la main |
| Sonnerie | 5 sons, avec une écoute |
| Mode | Sonnerie, vibreur, silence |
| Volume | 10 crans |
| Taille du texte | Normale, grande, très grande |
| Taille de l'écran agrandi | 50 à 80 % |
| Sonnerie par contact | Dans la fiche du contact |

Tout s'applique immédiatement et se sauvegarde. Une photo supprimée qui servait de fond est remplacée par le premier fond fourni.

## 8. Taxi

### Commander

1. Choisir une destination : lieux récents, lieux enregistrés, ou un point sur la carte quand elle existera.
2. Voir le prix estimé, l'attente et le nom du chauffeur.
3. Confirmer. Un message annonce l'arrivée, avec la plaque.

```
prix = priseEnCharge + kilometres × prixParKm      (× 1.5 entre 21 h et 5 h)
```

Valeurs provisoires : prise en charge de 1 dinar et 0,8 dinar par kilomètre. Pour 6 km : **5,8 dinars le jour, 8,7 la nuit**.

- Le taxi apparaît hors de vue, à 120 m au moins, puis **arrive vraiment** par la route. Attente de 30 s à 2 minutes, plus longue la nuit, sous l'orage et loin du centre.
- Il attend 90 s, klaxonne une fois, puis repart. L'annulation est gratuite avant son arrivée.
- C'est une voiture jaune avec un lumineux sur le toit. Pars d'un véhicule existant ou d'un modèle gratuit, provisoire.

### Le trajet

- Le joueur monte **à l'arrière droit**, avec les gestes de `VOITURE.md`.
- Pendant la course, il peut regarder dehors, utiliser son téléphone, demander de changer la radio, de se dépêcher (+30 %), de changer de destination ou de s'arrêter ici.
- **Passer le trajet :** possible après 5 s. L'écran s'assombrit, l'heure du jeu avance autant que si on avait regardé le trajet, et le prix ne change pas. Impossible si quelqu'un le poursuit.
- S'il n'existe pas encore de conduite automatique pour les PNJ, n'en crée pas une complète : le taxi arrive et repart sur un court trajet simple, et le reste passe par l'écran sombre. Note-le.

### Le chauffeur

- Il a une `FichePNJ` : bavard ou silencieux, prudent ou pressé. Il parle de la circulation, du temps qu'il fait, du match ou du quartier traversé.
- Un bon échange fait revenir le même chauffeur plus souvent, et il reconnaît le joueur.
- Il **refuse** la course si le joueur a une arme visible, une cagoule ou des taches de sang. Il peut aussi refuser un quartier dangereux la nuit.
- **Pas assez d'argent :** la commande est refusée avant l'arrivée du taxi. Si le prix a augmenté en route, le joueur donne ce qu'il a, le chauffeur râle et s'en souvient.
- **Sauvegarder pendant une course :** au chargement, le joueur est sur le trottoir du départ, sans course et sans rien avoir payé.
- Le paiement se fait en espèces ou par la banque. Partir sans payer envoie un événement au journal, et ce chauffeur ne revient plus.

## 9. Banque

### Deux sortes d'argent

| | Espèces | Compte |
| --- | --- | --- |
| Où | Dans la poche | Dans l'application |
| Sert à | Tout, surtout au souk et au marché noir | Taxi, dépannage, grands magasins, virements |
| Si le joueur est battu | Il peut en perdre | Protégé |
| Laisse une trace | Non | Oui, dans l'historique |

Regarde d'abord si l'argent existe déjà dans le projet. Sinon, crée un `Portefeuille` simple avec ces deux valeurs.

### L'application

- **Accueil :** solde, qu'on peut cacher d'un geste, et les 3 dernières opérations.
- **Historique :** nom, date, montant et catégorie. 200 opérations au maximum.
- **Virement :** choisir un contact, un montant, puis garder le doigt appuyé 1 s pour confirmer. Le contact répond par message.
- **Factures :** dépannage, garage, loyer s'il existe un jour. Un rappel 2 jours avant.
- **Crédit :** un seul à la fois, avec un remboursement par semaine.

```
total     = montant × 1.15
versement = total / 10
```

Pour 2 000 dinars : 2 300 à rendre, soit **230 par semaine** pendant 10 semaines. Deux versements manqués bloquent les nouveaux crédits et baissent le ton des messages.

- **Déposer et retirer** se fait à un **distributeur**, dans la rue, pas dans le téléphone. Le geste rend le joueur vulnérable : il tourne le dos.
- Un dépôt de plus de 5 000 dinars d'un coup déclenche une question de la banque. Le joueur peut répondre, mentir ou renoncer.
- Garde les montants en **millimes**, en nombre entier, jamais en nombre à virgule : un dinar vaut 1 000 millimes. Affiche `1 250,500 DT`.
- Une opération est faite en entier ou pas du tout. Sans réseau, elle est refusée et rien n'est débité.
- La banque est inventée. Tous les montants sont provisoires.

## 10. Météo

- **Maintenant :** température, ressenti, vent, mer, lever et coucher du soleil.
- **Aujourd'hui :** heure par heure. **Ensuite :** 5 jours.
- Le fond de l'application montre le temps qu'il fait, avec un mouvement léger.
- Une **alerte** arrive 3 heures de jeu avant une canicule, un orage, un vent de sable ou une mer agitée. Ce sont les événements de climat du guide PNJ.

| Prévision pour | Chance d'être juste |
| --- | --- |
| Aujourd'hui | 95 % |
| Demain | 85 % |
| Dans 2, 3 et 4 jours | 75, 65 et 55 % |

Une prévision fausse se trompe d'un cran, jamais du tout au tout : un orage devient de la pluie, pas un ciel bleu.

| Saison | Nuit | Jour | Temps fréquent |
| --- | --- | --- | --- |
| Hiver | 8° | 16° | Pluie, vent, éclaircies |
| Printemps | 12° | 22° | Soleil, averses |
| Été | 22° | 33° | Grand soleil, canicule, vent de sable |
| Automne | 16° | 26° | Orages courts, douceur |

- L'application **lit** la météo du jeu, elle ne la décide pas. Si aucune n'existe, crée un petit service `Meteo` qui donne seulement ces informations, sans ciel, pluie ni effet visuel pour l'instant.
- Les chauffeurs, les marchands et les messages peuvent lire la même météo pour en parler.

## 11. Klaxon, le mini-jeu

**Le feu passe au vert. Klaxonne avant la voiture de derrière.** C'est tout, c'est bête, et c'est exactement pour ça qu'on y retourne.

1. Un feu rouge, une voiture vue de derrière et un conducteur qui attend.
2. Au bout de 1 à 4 s, le feu passe au vert.
3. Un seul bouton : **klaxonner**.

| Moment | Résultat |
| --- | --- |
| Avant le vert | Le conducteur de devant sort la tête et râle. Une vie en moins |
| Assez vite | « Tuuut ! » La voiture bondit, manche gagnée |
| Trop tard | Celui de derrière klaxonne avant toi. Une vie en moins |

```
tempsPourKlaxonner = maximum(0.18, 0.6 × 0.93 ^ manchesGagnees)
```

Au début : 0,60 s. Après 10 manches : 0,29 s. Le minimum de 0,18 s est atteint après 17 manches. Trois vies par partie, et le score est le nombre de manches gagnées.

**Les pièges**, à partir de la 4e manche, un seul à la fois :

- un vendeur en t-shirt vert passe devant le feu ;
- le feu clignote, puis reste rouge ;
- un autre klaxon retentit au loin ;
- un chat traverse et tout le monde attend ;
- le conducteur de devant klaxonne **toi**.

**Autour du jeu**

- Un temps de réaction parfait, sous 0,2 s, fait trembler l'écran et donne un titre idiot : « Roi du rond-point ».
- Trois contacts ont leur propre record. Quand le joueur en bat un, il reçoit un message vexé, puis le contact améliore parfois son score.
- Le son sort du téléphone : les PNJ à moins de 5 m se retournent, sauf en mode silence.
- Le personnage sourit quand il gagne et souffle quand il perd, si le modèle le permet.
- Une partie démarre en 1 s, dure moins de 2 minutes et se met en pause dès qu'on range le téléphone.
- Dessin simple, formes colorées. Mesure le temps réel, pas le nombre d'images.

## 12. Lampe

Elle s'allume depuis son icône, depuis l'écran verrouillé, ou **directement avec F maintenu**, même téléphone dans la poche.

### La tenir

- Quand la lampe est allumée, l'écran agrandi se ferme et les touches du jeu redeviennent normales. Un appui court sur F rouvre l'écran, lampe toujours allumée.
- La main gauche tient le téléphone à hauteur de poitrine, l'arrière vers l'avant. Avec l'IK, elle **suit la caméra** : 60° de chaque côté, 40° en haut et en bas. Au-delà, le buste tourne.
- La main suit avec 0,1 s de retard et bouge légèrement avec les pas. La lumière vit donc avec lui.
- Marche, trot, accroupi, portes et couvert sont possibles. En sprint, le bras balance et la lumière aussi.
- Grimper, nager ou recharger une arme à deux mains l'éteint.

### Avec une arme

| Arme | Lampe |
| --- | --- |
| Arme de poing | Oui. Le poignet gauche se place sous le poignet droit, et la lumière suit le canon. Bloom × 1,15, car il ne tient l'arme que d'une main |
| Arme de mêlée à une main | Oui, la lampe reste devant |
| Arme à deux mains | Non. Le téléphone se range dès qu'il la lève |

### La lumière

- Cône de 60°, portée de 12 m, blanc légèrement froid, plus fort au centre.
- Une seule lumière avec des ombres, celle du joueur. En plein jour, elle ne sert presque à rien.
- La lampe part du vrai bord du téléphone : un mur ou une main devant l'objectif la cache vraiment.

### Les autres la voient

| Situation | Effet |
| --- | --- |
| La nuit, à moins de 40 m et sans obstacle | On remarque le joueur, même accroupi |
| La lumière passe sur un mur, sans voir le joueur | Un garde vient voir à moins de 15 m |
| En plein visage, à moins de 5 m | La personne lève la main et plisse les yeux 1 s, puis s'énerve |
| Éteinte brusquement | Un garde garde la dernière position vue |

Si les PNJ n'ont pas encore de vision, envoie seulement l'événement `LumiereVue` avec la position, et note-le.

## 13. Réveil

Faire passer le temps jusqu'à l'heure voulue. C'est ce qui rend agréables les missions **du matin, de jour ou de nuit**.

### Les moments de la journée

| Moment | Heures |
| --- | --- |
| Matin | 6 h à 11 h |
| Journée | 11 h à 18 h |
| Soir | 18 h à 22 h |
| Nuit | 22 h à 6 h |

Ces quatre moments servent à tout le jeu. Range-les dans `HeureJeu`.

### L'application

- Une grande molette pour l'heure, et des raccourcis : **Matin (8 h), Midi (12 h), Soir (20 h), Nuit (23 h)**.
- Si une mission attend un moment précis, elle apparaît en premier : « Rendez-vous au port, à partir de 22 h. **Attendre jusqu'à 21 h 45** ».
- Deux boutons : **Attendre**, qui fait passer le temps, et **Me prévenir**, qui fait seulement sonner le téléphone à l'heure dite.

```
attente      = (heureVoulue - heureActuelle + 24) modulo 24
dureeAffichee = minimum(6, 2 + 0.4 × attente)      (en secondes reelles)
```

De 14 h 30 à 1 h du matin : 10 h 30 d'attente, montrées en 6 s.

### Ce qu'on voit

Pas d'écran noir : la caméra reste sur le personnage et **la ville défile autour de lui**. Les ombres tournent, les gens passent, les lumières s'allument. Il change de position deux ou trois fois.

| Où il est | Ce qu'il fait |
| --- | --- |
| Près d'un banc, d'une chaise ou d'un muret, à moins de 3 m | Il s'assoit. L'IK place le bassin, le dos et les pieds |
| Près d'un mur | Il s'adosse, un pied contre le mur |
| Dans une voiture arrêtée | Il incline le siège et ferme les yeux |
| Chez lui | Il dort |
| Ailleurs | Il s'accroupit, puis s'étire en se relevant |

### Quand c'est refusé

En combat, poursuivi, dans l'eau, blessé au sol, en voiture qui roule, avec un passager de mission, ou si un ennemi est à moins de 30 m. Une phrase simple dit pourquoi.

### Ce qui avance avec le temps

- Tout ce qui lit `HeureJeu` avance vraiment : météo, factures, dépannage, contacts, commerces, livraisons, sang des blessés.
- Un appel ou un événement prévu pendant ce temps **arrête l'attente** à ce moment-là. On ne peut donc rien rater sans le savoir.
- Attendre ne soigne pas. Le souffle est plein au réveil.
- Les PNJ proches ne sont pas simulés un par un : place-les simplement là où leur horaire les met à la nouvelle heure.

### Les missions

Une mission peut recevoir un `CreneauMission` : moments autorisés, jours, et météo si besoin.

- Hors créneau, son point de départ reste visible, avec la raison : « La nuit seulement ».
- Commencée à temps, elle ne s'arrête jamais parce que l'heure a changé, sauf si c'est voulu.
- Si aucun système de mission n'existe, crée seulement `CreneauMission` et ses tests.

## 14. Livraison

Commander à manger, et se faire livrer **là où on est**.

- Huit plats provisoires : fricassé, brik, lablabi, kafteji, sandwich, pizza, café, eau. Prix fictifs, plus 2 dinars de livraison.
- Délai de 60 à 150 s, plus long sous la pluie ou au moment d'un match.
- On suit le livreur sur une petite ligne de progression, avec ses messages : « Je suis en bas », « C'est où exactement ? ».
- **Le livreur** arrive en scooter, casque sur la tête et sac sur le dos. Si les PNJ ne savent pas conduire, il apparaît hors de vue et finit à pied, le casque à la main. Ne crée pas de conduite de deux-roues.
- Trois livreurs, toujours les mêmes, avec leur caractère. Un bon pourboire les rend plus rapides et plus bavards.

| Situation | Réaction du livreur |
| --- | --- |
| Sur un toit avec un escalier | Il monte, arrive essoufflé et fait une remarque |
| Sur un toit sans accès | Il crie d'en bas, attend 60 s, puis pose le sac par terre |
| Le joueur bouge | Il suit la position pendant 3 minutes, puis abandonne |
| Fusillade | Il pose le sac, insulte tout le monde et s'enfuit |
| Le joueur se cache | Il crie son nom dans la rue. **Tout le monde l'entend** à 15 m |
| Le joueur a une arme visible | Il laisse le sac à 5 m et refuse le pourboire |
| Il est blessé ou volé par le joueur | L'application le bannit pendant 5 jours de jeu |

**Manger** prend 3 à 5 s, en marchant ou assis. Un repas remplit tout de suite le segment de vie **entamé**, jamais un segment vide, et accélère le retour du souffle de 25 % pendant 5 minutes. Un repas dure 2 h de jeu : manger dix sandwichs de suite ne sert à rien, et le personnage le fait savoir.

## 15. Horoscope

Une phrase absurde par jour. Et parfois, elle dit vrai.

- À la première ouverture, le joueur choisit sa date de naissance, donc son signe.
- Chaque matin à 6 h : une phrase, une couleur du jour et trois notes sur 5 : **Amour, Argent, Klaxon**.
- Aucune phrase ne revient avant 30 jours, dès que l'équipe en aura écrit assez. En attendant, les douze passent toutes avant de revenir. On peut l'envoyer à un contact, qui répond avec le sien.

| Chance | Ce qui se passe dans la journée |
| --- | --- |
| 70 % | Rien du tout |
| 20 % | Un clin d'œil : un détail de la rue y ressemble |
| 10 % | **Ça arrive vraiment**, sous forme de petite scène |

Le jeu ne dit jamais que la prédiction s'est réalisée. Le joueur doit s'en rendre compte tout seul.

Douze phrases pour commencer :

| Phrase | Ce qui peut arriver |
| --- | --- |
| Méfie-toi d'un homme en claquettes. | Il te suit trois rues, puis te demande l'heure |
| Un chat te juge. Il a raison. | Un chat s'assoit et te fixe |
| Quelqu'un te doit de l'argent. Lui le sait. | Un inconnu change de trottoir en te voyant |
| Ne réponds pas au troisième appel. | Trois appels d'un numéro inconnu |
| Aujourd'hui, tu trouveras une chaise. | Une chaise seule au milieu de la rue |
| Ta voiture a un secret. | Un ticket oublié dans la boîte à gants |
| On parle de toi au café. En bien, bizarrement. | Deux clients se taisent quand tu entres |
| Le pain sera décevant. | La boulangerie n'en a plus |
| Un vieil homme a la réponse. Tu n'as pas la question. | Il dit « quarante-deux dinars » et s'en va |
| Évite les échelles et les beaux-frères. | Un homme se dispute au pied d'une échelle |
| Tu vas gagner. On ne sait pas quoi. | Un marchand t'offre un café |
| Reste assis cinq minutes. | Rien. C'était un bon conseil |

- Chaque phrase est une fiche : texte, clin d'œil et scène facultatifs. L'équipe en ajoutera.
- Une scène passe par le metteur en scène s'il existe. Sinon, crée une seule scène complète, l'homme en claquettes, et garde les autres pour plus tard.
- Une scène d'horoscope ne blesse jamais le joueur et ne bloque aucune mission.

## 16. Chut, la messagerie chiffrée

Des pseudos, des messages qui s'effacent et des canaux où personne ne vérifie rien. Nom et logo inventés, à ne pas rapprocher d'une marque réelle.

### Les discussions privées

- On n'y trouve **personne en cherchant**. Un contact s'ajoute quand quelqu'un le donne : une rencontre, un service, un papier trouvé.
- Les gens ont un pseudo et une image simple, jamais leur vrai nom. Le joueur peut découvrir plus tard qui se cache derrière.
- Les messages **s'effacent après 24 h de jeu**. Un compte à rebours discret s'affiche. L'adresse d'un rendez-vous se retient donc, ou se note sur la carte.
- Photographier l'écran d'un autre téléphone ou faire une capture prévient le contact : confiance en baisse.
- Pas d'appel, pas de vraie photo, et une orthographe à eux.

### Les marchands d'armes

Chut remplace le « message vague » du guide des armes. Les paliers restent les mêmes : Débutant, Connu, Respecté, Associé.

1. Le joueur écrit. Le marchand répond avec un délai selon l'heure, parfois en pleine nuit.
2. Il propose **ce qu'il a en ce moment** : 2 à 4 objets de son palier, sous des noms de code. Le stock change tous les 3 jours, comme le lieu.
3. Le joueur choisit et peut négocier **une fois**.
4. Le marchand donne un lieu et un créneau, souvent la nuit. Un bouton ouvre directement **Réveil** à la bonne heure.
5. Sur place : l'attente, puis l'échange, comme dans le guide. Le paiement se fait toujours en espèces.

| Ce que fait le joueur | Confiance (0 à 100) |
| --- | --- |
| Achat sans problème | +8 |
| Être à l'heure | +3 |
| Plus de 2 h de retard | -10 |
| Ne pas venir | -20 |
| Arriver suivi par la police | -30 |
| Faire une capture d'écran | -15 |
| Parler d'eux à quelqu'un | -40, et il disparaît |

- Sous 10, il bloque le joueur. Un seul contact par marchand : s'il disparaît, il faut en trouver un autre.
- Noms de code provisoires, à inventer dans le jeu : « les livres », « le grand-père », « le petit bruyant ». Aucune information technique réelle.
- **Le faux marchand :** un nouveau contact sur huit est un piège, de la police ou d'une bande. Trois indices permettent de le deviner : il répond trop vite, il accepte tous les prix, il écrit trop bien.

### Les canaux

On les rejoint par un lien trouvé dans la ville : autocollant, mur, message d'un ami. On peut lire, et parfois répondre. Ils sont **sans notification** au départ.

| Canal | Ce qu'on y lit | Type |
| --- | --- | --- |
| **La Vérité Vraie** | Les pigeons de l'avenue sont remplacés chaque lundi. Compare les pattes. | Complot |
| **Le Treizième Mois** | Il existe un mois caché entre août et septembre. Les banques le savent. | Complot |
| **Le TGM n'existe pas** | As-tu déjà vu deux trains en même temps ? Réfléchis. | Complot |
| **Argent Facile 100 % Légal** | Envoie 50, reçois 500. Témoignage : « ça marche, signé moi » | Arnaque |
| **Vends Pont** | Pont de Radès, bon état, peu servi, cause déménagement. | Arnaque |
| **Le Loto de Demain** | Les numéros de demain, disponibles après-demain. | Arnaque |
| **Objets Trouvés (chut)** | « Roue presque neuve. » C'est la tienne. | Affaires louches |
| **Le Bruit du Port** | Phrases courtes, heures, noms de bateaux. | Sérieux, sans le dire |

- Les complots sont **absurdes et inventés**. Aucun ne vise un peuple, une religion, une maladie ou une vraie personne, et aucun ne reprend une vraie théorie.
- 1 à 3 publications par jour et par canal, avec des commentaires de pseudos qu'on finit par reconnaître. L'administrateur n'a jamais tort.
- Le joueur peut commenter avec 3 réponses : y croire, se moquer, ou inventer pire. Certaines de ses inventions sont **reprises par le canal** le lendemain.

### Les arnaques

- Le joueur peut vraiment perdre de l'argent : 20 % de son compte au maximum par arnaque, et jamais deux fois avec la même.
- Une arnaque sur dix est vraie, et paie. C'est pour ça qu'on hésite.
- Après une perte, l'arnaqueur laisse toujours une trace : une photo, une rue, une faute d'orthographe répétée. Elle peut servir à le retrouver.

### Des missions plus tard

Une publication peut contenir une `AmorceMission`. Pour l'instant, l'amorce s'affiche, le joueur peut répondre « Ça m'intéresse », et le jeu enregistre son choix. **Aucune mission n'est à créer.**

| Point de départ | Ce qui pourrait suivre |
| --- | --- |
| La Vérité Vraie cherche quelqu'un pour surveiller un pigeon | Le toit donne sur un vrai trafic |
| Vends Pont accepte un rendez-vous de nuit | Un autre acheteur est déjà là, et il a payé |
| Argent Facile disparaît avec l'argent de tout le canal | Retrouver l'administrateur avec les autres victimes |
| Objets Trouvés vend ta propre roue | La racheter, ou suivre le vendeur |
| Le Bruit du Port donne une heure et un quai | Une livraison, si on a compris le message |

Le principe : **une histoire idiote mène à une affaire sérieuse, et une affaire sérieuse finit parfois sur une idiotie.**

## 17. Animations nécessaires

Provisoires, à chercher ou à fabriquer comme dans `DEPLACEMENT.md`. L'IK place la main, le pouce et le regard.

| Animations | Nombre |
| --- | --- |
| Sortir, ranger | 2 |
| Tenir et toucher l'écran, écrire à deux mains | 2 |
| Porter à l'oreille, parler | 2 |
| Prendre une photo, selfie | 2 |
| Sentir une vibration | 1 |
| Taxi : monter et descendre à l'arrière, payer le chauffeur | 3 |
| Utiliser un distributeur | 1 |
| Tenir la lampe, seule et avec une arme de poing | 2 |
| Attendre : assis, adossé, siège incliné, dormir, s'étirer | 5 |
| Manger, boire, recevoir un sac | 3 |
| Livreur : tendre le sac, le poser et partir | 2 |
| **Total** | **25** |

Au téléphone, un PNJ ou le joueur fait aussi quelques pas, regarde ailleurs et parle avec sa main libre.

## Organisation du code

| Élément | Type | Rôle |
| --- | --- | --- |
| `Telephone` | MonoBehaviour | Allumé ou non, application ouverte, retour |
| `TelephoneEnMain` | MonoBehaviour | Sortir, ranger, IK, support en voiture |
| `EcranTelephone` | MonoBehaviour | L'image unique, affichée aux deux endroits |
| `FicheApplication` | ScriptableObject | Nom, icône, écran, autorisée en conduisant, nécessite le réseau |
| `ApplicationTelephone` | Classe de base | Ouvrir, fermer, retour, notification |
| `EtatTelephone` | Classe | Tout ce qui se sauvegarde |
| `CentreNotifications` | Service | File d'attente, regroupement, calme après un combat |
| `Reseau` | Service | Barres par zone, pannes |
| `FicheContact` | ScriptableObject | Nom, numéro, photo, PNJ lié, sonnerie |
| `FicheMessage` | ScriptableObject | Condition, texte, réponses, suite |
| `AppareilPhoto` | MonoBehaviour | Viseur, prise de vue, informations |
| `GarageJoueur` | Service | Voitures possédées, position, état |
| `CourseTaxi` | MonoBehaviour | Commande, arrivée, trajet, paiement |
| `Portefeuille` | Service | Espèces, compte, opérations, crédit |
| `Meteo` | Service | Temps actuel, prévisions, alertes |
| `HeureJeu` | Service | Horloge unique, si elle n'existe pas déjà. Moments de la journée, `AvancerJusqua(heure)` |
| `Attente` | MonoBehaviour | Position, défilement du temps, interruption |
| `CreneauMission` | Classe | Moments, jours et météo autorisés |
| `Livraison` | MonoBehaviour | Commande, livreur, réactions, repas |
| `Horoscope` | Service | Phrase du jour, chances, scènes |
| `MessagerieChut` | MonoBehaviour | Discussions, effacement, captures |
| `Marchand` | Classe | Palier, confiance, stock, rendez-vous. Réutilise `Vendeur` s'il existe |
| `FicheCanal`, `FichePublication` | ScriptableObject | Canaux, publications, amorces |
| `JeuKlaxon` | MonoBehaviour | Manches, pièges, records |
| `Lampe` | MonoBehaviour | Lumière, cible de la main, visibilité |

- Une application ne parle jamais directement à une autre. Partager une photo passe par `Telephone`.
- Aucune application ne lit les touches elle-même.
- Images enregistrées dans le dossier de sauvegarde, jamais dans `Assets` ni sur Git.

## Ordre de création

1. **L'objet en main** : sortir, ranger, IK, règles d'interruption.
2. **L'écran** : accueil, navigation à la souris, au clavier et à la manette, sauvegarde.
3. **Réglages**, puis **Lampe.** Ce sont les plus simples : elles vérifient que tout s'applique, se sauvegarde et tient bien dans la main.
4. **Réveil**, avec l'horloge et les moments de la journée. Beaucoup de choses en dépendent.
5. **Notifications et réseau.**
6. **Messages.**
7. **Téléphone.**
8. **Photos**, puis les informations, puis avant et après.
9. **Voitures**, puis le support en conduite.
10. **Klaxon** et **Horoscope.** Ils ne dépendent de presque rien : garde-les pour une pause, ou s'il reste du temps.
11. **Banque**, avec le portefeuille et un distributeur.
12. **Météo.**
13. **Chut** : les discussions, les marchands, puis les canaux.
14. **Livraison**, puis **Taxi**, en dernier : ils utilisent presque tout le reste.

Pour tester, continue dans la scène `Essai` et ajoute les éléments au fur et à mesure des besoins. Le panneau de test permet d'envoyer un message, de lancer un appel, de changer l'heure ou le temps qu'il fait, de donner de l'argent et de couper le réseau.

## Tests

- [x] Sortir puis ranger 100 fois, avec des interruptions au hasard : aucun blocage, aucun téléphone resté dans la main
- [x] Viser range le téléphone et lève l'arme en moins de 0,2 s de plus que d'habitude
- [x] Clic droit court : retour, sans jamais lever l'arme. Clic gauche : jamais de tir
- [ ] Aucune touche de la manette ne fait deux choses à la fois quand le téléphone est sorti
- [x] Un appui pendant la sortie est exécuté à 0,6 s
- [x] Les deux écrans montrent toujours la même image
- [ ] Tout se fait au clavier et à la souris, et tout se fait à la manette
- [ ] En voiture, la station de radio ne change pas quand on ouvre le téléphone
- [ ] À 50 km/h, seuls les appels sont disponibles
- [x] Un message envoyé sans réseau arrive au retour du réseau, une seule fois et dans l'ordre
- [x] Aucun bandeau pendant un combat, puis ils arrivent après 10 s de calme
- [ ] Sauvegarder et recharger : conversations, photos, fonds et réglages identiques
- [x] Un contact proche décroche avec son propre téléphone
- [ ] Une photo de deux personnes et d'une voiture garde bien les trois. Une personne cachée derrière un mur n'y est pas
- [ ] Supprimer la photo utilisée en fond d'écran ne provoque aucune erreur
- [ ] Une voiture appelée au dépannage n'apparaît et ne disparaît jamais sous les yeux du joueur
- [ ] M ouvre la carte sans sortir le téléphone. En voiture, Select court change la vue et Select maintenu ouvre la carte
- [ ] Une course de 6 km coûte 5,8 dinars le jour et 8,7 la nuit
- [ ] Le taxi n'apparaît jamais dans le champ de vision, et le joueur descend toujours sur un sol réel et libre
- [ ] Passer le trajet ou le regarder : même prix et même heure d'arrivée, à 5 % près
- [ ] Une arme visible ou une cagoule : le chauffeur refuse, et rien n'est débité
- [ ] Mille opérations au hasard : le total reste exact au millime près
- [ ] Couper le réseau pendant un virement ne fait jamais disparaître ni doubler l'argent
- [ ] Crédit de 2 000 : dix versements de 230, puis plus rien
- [ ] Sur 1 000 jours simulés, la prévision du lendemain est juste entre 82 et 88 % du temps
- [x] F maintenu allume la lampe en moins de 0,7 s, téléphone dans la poche
- [x] La lumière suit la caméra sans que le bras traverse le corps, même à 60° sur le côté
- [x] Avec un pistolet, la lumière et le canon visent le même point à 10 m, à 20 cm près
- [x] Pendant un appel entrant, F maintenu refuse l'appel et n'allume pas la lampe
- [ ] Klaxon : même difficulté à 30, 60 et 120 images par seconde
- [ ] Klaxonner avant le vert ne compte jamais comme une victoire
- [x] De 14 h 30 à 1 h : 10 h 30 d'attente, affichées en 6 s. De 8 h à 8 h : 0 h
- [ ] Attendre 10 h donne exactement les mêmes factures, prévisions et livraisons que laisser tourner le jeu 10 h
- [x] Un appel prévu à 18 h arrête une attente lancée de 14 h à 23 h, à 18 h
- [x] Une mission « nuit » s'ouvre à 22 h et se ferme à 6 h, y compris au passage de minuit
- [x] Attendre est refusé en combat, et la raison s'affiche
- [ ] Le livreur termine toujours : sac remis, posé ou commande annulée. Il ne reste jamais bloqué
- [ ] Deux repas à la suite : le deuxième ne donne rien
- [ ] Sur 1 000 jours simulés : environ 70, 20 et 10 % pour l'horoscope, et les douze phrases passent toutes avant qu'une seule ne revienne
- [ ] Un message de Chut disparaît après 24 h de jeu, même en passant par Réveil ou par un rechargement
- [ ] Un marchand ne propose jamais une arme au-dessus de son palier
- [ ] Une arnaque ne prend jamais plus de 20 % du compte
- [ ] « Ça m'intéresse » reste enregistré après un rechargement, et ne provoque rien d'autre
- [x] Ajouter une application vide demande une fiche et un écran, sans modifier `Telephone`
- [x] Téléphone rangé, il ne coûte rien : aucune image calculée

## À ne pas faire maintenant

- La carte : elle aura son propre fichier
- Les effets visuels de la météo
- Appeler un taxi en levant le bras dans la rue
- Les missions venues de Chut : seulement leurs points de départ
- Un éditeur de missions complet
- D'autres applications
- La batterie qui se vide, l'écran cassé et le vol du téléphone
- Le téléphone des PNJ, sauf quand un contact décroche
- Les voix enregistrées : des sous-titres et un léger murmure suffisent

## À régler en jouant

Commence par la vitesse pour le sortir, la taille de l'écran agrandi et le nombre de messages par jour. Si le joueur ouvre le téléphone sans y penser, c'est réussi. S'il soupire en recevant un message, il y en a trop.
