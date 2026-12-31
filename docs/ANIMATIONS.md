# Animations et modèles utilisés

Tout ce qui est « provisoire » doit être remplacé avant la sortie du jeu. Une version publique est refusée tant qu'il en reste (une « Development Build » reste possible).

## Remplacer une animation

1. Mets le nouveau fichier dans `Assets/Animations/Base`, en Humanoid.
2. Ouvre `Assets/Resources/Reglages/CatalogueAnimations` et glisse-le dans la case « clip » du geste.
3. Les vitesses, les appuis des pieds et la foulée sont mesurés tout seuls. Aucun code à toucher.
4. Décoche « provisoire » si elle est définitive, puis menu **Tunis Noir > Animations > Mettre à jour docs ANIMATIONS.md**.

Pour comparer deux animations en jouant : touche **F2**, puis les cases « Autre animation ».

## Modèles

| Modèle | Rôle | Origine | Statut |
| --- | --- | --- | --- |
| zezette | Joueur | Modèle du projet | provisoire |
| Male_Adult_01 | Second modèle, pour vérifier que rien ne dépend du premier | [Microsoft Rocketbox](https://github.com/microsoft/Microsoft-Rocketbox), licence MIT | provisoire |
| Male_Adult_03, 05 et 08 | Moncef l'épicier, Am Salah le pêcheur et Walid le serveur, trois habitants qui connaissent le joueur (`Assets/Characters/Habitants`) | [Microsoft Rocketbox](https://github.com/microsoft/Microsoft-Rocketbox), licence MIT | provisoire |

`zezette` a été gardé : son squelette Humanoid est complet (mains, doigts, deux os de colonne, haut du torse) et ses proportions sont celles des acteurs des captures. Il lui manque seulement les os des yeux : leur part du regard est donnée à la tête.

Deux autres modèles possibles :

- [Rocketbox Male_Adult_08 ou Male_Adult_14](https://github.com/microsoft/Microsoft-Rocketbox/tree/master/Assets/Avatars/Adults) : même squelette que Male_Adult_01, tenues de ville.
- [Personnages Mixamo](https://www.mixamo.com/#/?type=Character) : compte Adobe gratuit nécessaire.

Changer de personnage : choisis le modèle dans la fenêtre Project, puis menu **Tunis Noir > Personnage > Changer l'apparence du joueur**. L'ancien reste dans `Player.prefab`, désactivé.

## Animations à pied et dans l'eau

Les captures viennent surtout de [LAFAN1](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) (Ubisoft), dont la licence interdit l'usage commercial : **prototype seulement**. Les découpes exactes sont dans `Outils/Animations/recettes.json`. Les fichiers bruts ne sont pas dans le dépôt.

<!-- LISTE AUTOMATIQUE : ne pas modifier entre ces deux lignes -->

101 gestes ont une animation.

| Geste | Animation | Origine | Durée | Vitesse d'origine | Statut | Autre possibilité |
| --- | --- | --- | --- | --- | --- | --- |
| Attente | Attente | [LAFAN1 sprint1_subject4 1712-1940](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 7.60 s |  | provisoire | [Mixamo « Standing Idle » (animation d'origine du projet)](https://www.mixamo.com) |
| AttenteAppui | AttenteAppui | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 6.20 s |  | provisoire |  |
| AttenteBras | AttenteBras | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 2.50 s |  | provisoire |  |
| AttenteRegard | AttenteRegard | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 4.60 s |  | provisoire |  |
| AttenteEpaules | AttenteEpaules | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 3.40 s |  | provisoire |  |
| AttenteEssouffle | AttenteEssouffle | [LAFAN1 sprint1_subject4 4080-4400](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 10.67 s |  | provisoire |  |
| Pivot90G | Pivot90G | [LAFAN1 run1_subject2 5022-5062](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.33 s |  | provisoire |  |
| Pivot90D | Pivot90D | [LAFAN1 walk2_subject1 6708-6746](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.27 s |  | provisoire |  |
| Pivot180G | Pivot180G | [LAFAN1 walk2_subject1 6656-6700](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.47 s |  | provisoire |  |
| Pivot180D | Pivot180D | [LAFAN1 multipleActions1_subject4 3373-3419](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.53 s |  | provisoire |  |
| PivotAccroupi90G | PivotAccroupi90G | Poses clés faites pour le projet, départ LAFAN1 aiming1_subject1 en miroir | 1.00 s |  | provisoire |  |
| PivotAccroupi90D | PivotAccroupi90D | Poses clés faites pour le projet, départ LAFAN1 aiming1_subject1 | 1.00 s |  | provisoire |  |
| Marche | Marche | [LAFAN1 walk1_subject5 418-450](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.07 s | 1.37 m/s | provisoire | [Mixamo « Walking » (animation d'origine du projet)](https://www.mixamo.com) |
| DepartMarche | DepartMarche | [LAFAN1 walk1_subject2 6070-6104](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.13 s |  | provisoire |  |
| ArretMarche | ArretMarche | [LAFAN1 walk1_subject2 6306-6346](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.33 s |  | provisoire |  |
| Trot | Trot | [LAFAN1 run2_subject4 1640-1663](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 0.77 s | 3.56 m/s | provisoire | [Mixamo « Running » (animation d'origine du projet)](https://www.mixamo.com) |
| DepartTrot | DepartTrot | [LAFAN1 sprint1_subject2 4700-4746](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.53 s |  | provisoire |  |
| ArretTrot | ArretTrot | [LAFAN1 run1_subject2 3985-4040](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.83 s |  | provisoire |  |
| Sprint | Sprint | [LAFAN1 sprint1_subject2 3587-3604](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 0.57 s | 5.10 m/s | provisoire | [Mixamo « Running » (animation d'origine du projet)](https://www.mixamo.com) |
| ArretSprint | ArretSprint | [LAFAN1 sprint1_subject4 2476-2535](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.97 s |  | provisoire |  |
| DemiTourG | DemiTourG | [LAFAN1 run2_subject4 5975-6050 en miroir](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 2.50 s |  | provisoire |  |
| DemiTourD | DemiTourD | [LAFAN1 run2_subject4 5975-6050](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 2.50 s |  | provisoire |  |
| Accroupi | Accroupi | [LAFAN1 aiming1_subject1 3164-3196](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 2.13 s |  | provisoire |  |
| AccroupiMarche | AccroupiMarche | [LAFAN1 walk3_subject5 7023-7068](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.50 s | 0.97 m/s | provisoire |  |
| AccroupiRapide | AccroupiRapide | [LAFAN1 walk3_subject5 1000-1029](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 0.97 s | 1.82 m/s | provisoire |  |
| EntrerAccroupi | EntrerAccroupi | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 0.35 s |  | provisoire |  |
| SortirAccroupi | SortirAccroupi | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 0.40 s |  | provisoire |  |
| ViseeAvant | ViseeAvant | [LAFAN1 walk1_subject5 418-450](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.07 s | 1.37 m/s | provisoire |  |
| ViseeAvantDroite | ViseeAvantDroite | [LAFAN1 aiming2_subject2 2287-2321 en miroir](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.13 s | 1.06 m/s | provisoire |  |
| ViseeDroite | ViseeDroite | [LAFAN1 walk1_subject1 6694-6742 en miroir](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.60 s | 0.74 m/s | provisoire |  |
| ViseeArriereDroite | ViseeArriereDroite | [LAFAN1 aiming1_subject4 311-358](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.57 s | 0.66 m/s | provisoire |  |
| ViseeArriere | ViseeArriere | [LAFAN1 aiming1_subject4 6480-6512](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.07 s | 0.90 m/s | provisoire |  |
| ViseeArriereGauche | ViseeArriereGauche | [LAFAN1 aiming1_subject4 311-358 en miroir](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.57 s | 0.66 m/s | provisoire |  |
| ViseeGauche | ViseeGauche | [LAFAN1 walk1_subject1 6694-6742](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.60 s | 0.75 m/s | provisoire |  |
| ViseeAvantGauche | ViseeAvantGauche | [LAFAN1 aiming2_subject2 2287-2321](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.13 s | 1.06 m/s | provisoire |  |
| RouladeTorpille | RouladeTorpille | [LAFAN1 pushAndStumble1_subject3 5459-5522](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.08 s |  | provisoire |  |
| SautDepart | SautDepart | [LAFAN1 jumps1_subject5 6138-6156](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 0.60 s |  | provisoire |  |
| SautEnLair | SautEnLair | Poses clés faites pour le projet, départ LAFAN1 obstacles2_subject1 | 0.90 s |  | provisoire |  |
| ReceptionSouple | ReceptionSouple | [LAFAN1 jumps1_subject5 6152-6167](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 0.50 s |  | provisoire |  |
| ReceptionFlechie | ReceptionFlechie | [LAFAN1 obstacles2_subject1 6303-6344](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.37 s |  | provisoire |  |
| ReceptionLourde | ReceptionLourde | [LAFAN1 obstacles4_subject4 5217-5272](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.55 s |  | provisoire |  |
| Roulade | Roulade | CMU 127_23 1-60 | 1.20 s |  | provisoire |  |
| VolAllonge | VolAllonge | [LAFAN1 pushAndStumble1_subject3 5648-5664](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 0.53 s |  | provisoire |  |
| RouladeReprise | RouladeReprise | [Quaternius UAL Roll_RM 13-36](https://quaternius.com/packs/universalanimationlibrary.html) | 0.80 s |  | provisoire |  |
| SautCourseG | SautCourseG | [LAFAN1 obstacles2_subject2 5085-5109 en miroir](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 0.80 s |  | provisoire |  |
| SautCourseD | SautCourseD | [LAFAN1 obstacles2_subject2 5085-5109](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 0.80 s |  | provisoire |  |
| Enjamber | Enjamber | Poses clés faites pour le projet, départ LAFAN1 obstacles2_subject2 en miroir | 0.62 s |  | provisoire |  |
| Monter | Monter | [LAFAN1 obstacles6_subject1 5611-5646](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 0.75 s |  | provisoire |  |
| SeHisser | SeHisser | [LAFAN1 obstacles6_subject1 5610-5688](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.15 s |  | provisoire |  |
| AttraperBord | AttraperBord | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 0.50 s |  | provisoire |  |
| EchelleMonter | EchelleMonter | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 1.20 s |  | provisoire |  |
| MonterPas | MonterPas | [LAFAN1 obstacles1_subject5 2364-2391](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 0.70 s |  | provisoire |  |
| AppuiMur | AppuiMur | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 0.62 s |  | provisoire |  |
| DescendreMain | DescendreMain | [LAFAN1 obstacles1_subject2 5187-5214](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 0.70 s |  | provisoire |  |
| DescendreAssis | DescendreAssis | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 1.05 s |  | provisoire |  |
| DescendreSuspendre | DescendreSuspendre | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 1.52 s |  | provisoire |  |
| SuspenduAttente | SuspenduAttente | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 3.20 s |  | provisoire |  |
| SuspenduRemonter | SuspenduRemonter | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 1.40 s |  | provisoire |  |
| RattraperBord | RattraperBord | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 0.60 s |  | provisoire |  |
| DoigtsGlissent | DoigtsGlissent | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 1.00 s | 0.20 m/s | provisoire |  |
| ReleverDos | ReleverDos | [LAFAN1 multipleActions1_subject1 272-322](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.67 s |  | provisoire |  |
| ReleverVentre | ReleverVentre | [LAFAN1 ground2_subject3 5478-5524](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.53 s |  | provisoire |  |
| Trebucher | Trebucher | [LAFAN1 pushAndFall1_subject4 262-312](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.67 s |  | provisoire |  |
| TrebucherArriere | TrebucherArriere | [LAFAN1 pushAndStumble1_subject5 688-724](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.20 s |  | provisoire |  |
| Vaciller | Vaciller | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 1.30 s |  | provisoire |  |
| Surplace | Surplace | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 1.50 s | 0.77 m/s | provisoire |  |
| Brasse | Brasse | CMU 126_05 177-230 | 1.77 s | 0.42 m/s | provisoire |  |
| Crawl | Crawl | CMU 126_11 319-386 | 2.23 s |  | provisoire |  |
| SurplaceDessous | SurplaceDessous | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 2.40 s | 0.44 m/s | provisoire |  |
| NageLente | NageLente | CMU 126_04 217-267 | 1.67 s | 0.67 m/s | provisoire |  |
| NageRapide | NageRapide | CMU 126_11 319-386 | 2.23 s |  | provisoire |  |
| ManqueAir | ManqueAir | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 0.80 s | 1.49 m/s | provisoire |  |
| PlongeonCanard | PlongeonCanard | Poses clés faites pour le projet, départ LAFAN1 cmu_126_04 | 1.00 s |  | provisoire |  |
| PlongeonTete | PlongeonTete | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 0.70 s |  | provisoire |  |
| SautPieds | SautPieds | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 0.70 s |  | provisoire |  |
| SortieBord | SortieBord | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 1.40 s |  | provisoire |  |
| SolDos | SolDos | [LAFAN1 fallAndGetUp2_subject3 2794-2829](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 2.60 s |  | provisoire |  |
| SolVentre | SolVentre | [LAFAN1 fallAndGetUp2_subject3 3668-3709](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 2.73 s |  | provisoire |  |
| SolCote | SolCote | [LAFAN1 fallAndGetUp2_subject3 3998-4038](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 2.67 s |  | provisoire |  |
| SolAssis | SolAssis | [LAFAN1 fallAndGetUp2_subject3 223-283](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 2.85 s |  | provisoire |  |
| SolInerte | SolInerte | [LAFAN1 fallAndGetUp1_subject1 4170-4205](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 3.33 s |  | provisoire |  |
| Ramper | Ramper | [LAFAN1 ground2_subject3 5270-5381](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.95 s | 0.27 m/s | provisoire |  |
| RamperAssis | RamperAssis | [LAFAN1 ground2_subject3 1932-1959](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 0.90 s | 0.56 m/s | provisoire |  |
| GenouATerreG | GenouATerreG | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 1.75 s |  | provisoire |  |
| GenouATerreD | GenouATerreD | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 en miroir | 1.75 s |  | provisoire |  |
| PlieDouleur | PlieDouleur | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 2.00 s |  | provisoire |  |
| ReleverBlesse | ReleverBlesse | [LAFAN1 fallAndGetUp2_subject3 3284-3394](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 2.93 s |  | provisoire |  |
| Soigner | Soigner | Poses clés faites pour le projet, départ LAFAN1 fallAndGetUp2_subject3 | 3.60 s |  | provisoire |  |
| ChuteGenoux | ChuteGenoux | [LAFAN1 pushAndFall1_subject4 1364-1408](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.47 s |  | provisoire |  |
| ChuteAssis | ChuteAssis | [LAFAN1 fallAndGetUp1_subject1 984-1019](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.07 s |  | provisoire |  |
| ChuteCote | ChuteCote | [LAFAN1 fallAndGetUp2_subject3 3936-3994](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.38 s |  | provisoire |  |
| ChuteTourne | ChuteTourne | [LAFAN1 pushAndFall1_subject4 3262-3306](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 0.92 s |  | provisoire |  |
| ChuteEmporte | ChuteEmporte | [LAFAN1 pushAndFall1_subject4 806-850](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.22 s |  | provisoire |  |
| ChuteMur | ChuteMur | Poses clés faites pour le projet, départ LAFAN1 sprint1_subject4 | 1.80 s |  | provisoire |  |
| CoupDePoingD | CoupDePoingD | [LAFAN1 fightAndSports1_subject4 1252-1284](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.07 s |  | provisoire |  |
| CoupDePoingG | CoupDePoingG | [LAFAN1 fightAndSports1_subject4 1252-1284 en miroir](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.07 s |  | provisoire |  |
| ChuteGenouxM | ChuteGenouxM | [LAFAN1 pushAndFall1_subject4 1364-1408 en miroir](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.47 s |  | provisoire |  |
| ChuteAssisM | ChuteAssisM | [LAFAN1 fallAndGetUp1_subject1 984-1019 en miroir](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.07 s |  | provisoire |  |
| ChuteCoteM | ChuteCoteM | [LAFAN1 fallAndGetUp2_subject3 3936-3994 en miroir](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.38 s |  | provisoire |  |
| ChuteTourneM | ChuteTourneM | [LAFAN1 pushAndFall1_subject4 3262-3306 en miroir](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 0.92 s |  | provisoire |  |
| ChuteEmporteM | ChuteEmporteM | [LAFAN1 pushAndFall1_subject4 806-850 en miroir](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) | 1.22 s |  | provisoire |  |

<!-- FIN DE LA LISTE AUTOMATIQUE -->
