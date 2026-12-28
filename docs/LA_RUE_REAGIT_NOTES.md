# La rue réagit : choix et limites

Notes prises pendant la construction de `LA_RUE_REAGIT.md`. Quand le document laissait un doute, la solution la plus simple a été retenue. Tous les nombres sont dans `ReglagesRue`.

## On te reconnaît

- **Les trois habitants** sont dans `Assets/Characters/Habitants` : Moncef l'épicier, Walid le serveur, Am Salah le pêcheur. Pour en ajouter un : un passant, une `FichePNJ` et une `Reconnaissance` avec une clé unique.
- **G et la flèche gauche** avaient déjà un rôle, arme sortie (lâcher l'arme, changer d'épaule). Elles ne saluent donc que les mains vides. Personne ne salue un joueur qui tient une arme.
- **Un habitant voit passer le joueur jusqu'à 10 m**, même sans le reconnaître. Sans cela, un inconnu ne deviendrait jamais une tête connue.
- **Saluer le premier** compte comme répondre : +2, une fois par jour.
- **Ceux qui ont peur** n'attendent pas de réponse et ne se vexent pas.
- **Le nom du joueur** n'existe pas encore : chaque habitant a son petit nom pour lui (« mon fils », « champion », « capitaine »). Le jour où il existe : `nomDuJoueur` dans `ReglagesRue`.
- **Cagoule, coiffeur et tenues** n'existent pas encore dans le jeu. `ApparenceDuJoueur` a les valeurs prêtes, sans rien de visible ; le panneau F8 les change.
- **Un proche vient parler** une fois par jour au plus.
- **Les gestes sont calculés** (IK), pas joués depuis un fichier d'animation : ils s'adaptent à tous les personnages.
- **Limite :** la familiarité est enregistrée, mais pas encore le respect ni la peur (`LaRue`), qui repartent à zéro au lancement.

Test : scène `Essai`, « Rue des habitants », panneau **F8**. Essais automatiques : groupe `Habitants`.
