# Journal de la nuit du 26 décembre 2026

> Le bilan (ce qui marche, ce qui ne marche pas, mes choix, quoi essayer demain) sera écrit ici, en haut, à la fin.

Point de départ : étiquette Git `avant-nuit`. Pour tout annuler : `git reset --hard avant-nuit` sur ta copie locale.

## Avancement

| Partie | Étape | État | Tests |
| --- | --- | --- | --- |
| DEPLACEMENT | 1. Scène d'essai | faite | – |
| DEPLACEMENT | 2. Allures | faite | 54 vérifications réussies |

## Comment lancer les tests

Menu **Tunis Noir > Essais > Lancer tous les essais**. Le jeu démarre dans la scène `Essai` sans toucher à la scène ouverte, joue les tests en accéléré et s'arrête. Résultats dans la console et dans `Logs/Essais.txt`, photos dans `Logs/Photos`.

## Mes choix

- **Dossier `docs`** : il existait déjà en minuscules et Windows ne fait pas la différence. Les documents sont donc dans `docs/`.
- **`ThirdPersonController` reste sur le personnage** parce que les armes, les voitures et les passants s'en servent. Il ne fait plus que résumer l'état : le mouvement est dans `MoteurDeplacement`, les touches dans `CommandesJoueur`. Tes scènes existantes marchent sans rien changer.
- **Allure par défaut : le trot.** Avant, on marchait par défaut et Maj faisait courir.
- **Viser fait passer au pas** (1,4 m/s × arme), parce que `GLOCK_17.md` interdit de viser en courant. Viser et sprinter en même temps : la dernière touche pressée gagne.
- **C** sert encore à s'accroupir, en plus de Ctrl. **B** à la manette ne sert plus à s'accroupir : c'est « lâcher ».
- **Passants** : ils tombent si on les percute en sprint, plus au trot (seuil de 3 à 5 m/s), sinon l'allure normale les renversait tous.

## Problèmes notés

Aucun pour l'instant.
