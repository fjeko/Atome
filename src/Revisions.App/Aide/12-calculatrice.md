# Calculatrice

Sur les exercices de **mathématiques** (cartes de la matière Maths et TD de maths, seul ou en groupe), une **calculatrice** s'ouvre en petite fenêtre par-dessus l'exercice (tire son titre pour la déplacer). Elle n'existe pas dans les autres matières.

### L'ouvrir et la fermer

- Clique sur **Calculatrice** en haut de l'écran, ou tape **Ctrl + K**.
- **Ctrl + K** une deuxième fois (ou **Échap**) la ferme et te ramène à l'exercice.
- Le curseur est tout de suite dans la ligne de calcul : tape, puis **Entrée**. Les **flèches haut et bas** reprennent les calculs précédents.
- Ton historique, les matrices que tu as définies et le dernier résultat restent en mémoire tant qu'Atome est ouvert.

### Ce qu'elle sait calculer

| Tu tapes | Ça veut dire |
| --- | --- |
| `1/3+1/6` | les **fractions exactes** : le résultat est `1/2`, pas 0,5 |
| `2*(3+4)`, `2(3+4)`, `3^2` | les quatre opérations, les parenthèses, les puissances ; le signe `×` peut être omis |
| `sqrt(16)`, `abs(-3)`, `ln(2)`, `log(100)`, `exp(1)` | racine, valeur absolue, logarithme népérien, logarithme décimal, exponentielle |
| `pi`, `e` | les constantes (le résultat devient alors une valeur approchée) |
| `Ans` | le **dernier résultat** : `Ans*2` |

Le bouton **Décimal** passe des fractions exactes aux valeurs décimales, avec la virgule : `3/8` devient `0,375`.

### Les matrices

Sur une carte ou un exercice de TD, **les matrices de l'énoncé sont déjà chargées** (A, B, M, Q… quelle que soit leur taille) : tape directement `A*B` ou `detA`. La ligne « Matrices de l'énoncé prêtes » les rappelle.

Pour en créer d'autres, ouvre l'onglet **Matrices** : choisis un nom (A, B, C…), une taille de 1×1 à 5×5, remplis la grille (3, -1/2 ou 0,25), puis **Enregistrer** (ou **Entrée** dans une case). Ensuite, écris par exemple :

| Tu tapes | Résultat |
| --- | --- |
| `A+B`, `A-B` | somme et différence |
| `3A`, `A/2` | multiplication par un nombre |
| `A*B` (ou `AB`) | produit |
| `A^3` | puissance |
| `A^-1` ou `inv(A)` | matrice inverse, en fractions exactes |
| `det(A)` ou `detA` | déterminant (parenthèses facultatives, `inv A` aussi) |
| `A^T` ou `trans(A)` | transposée |
| `I3` | matrice identité 3×3 |

Le résultat s'affiche en grille (l'historique est replié sous le résultat). Sur un TD, le bouton **Copier dans la réponse** remplit la grille de réponse quand les tailles correspondent (et que le résultat est entier). Si quelque chose ne va pas, la calculatrice t'explique en français, par exemple : *Les tailles de A (2×3) et B (2×3) ne permettent pas le produit A×B*.

### Quand elle est grisée

La règle est simple : **jusqu'à 2×2, on calcule à la main** ; dès qu'une matrice est plus grande (2×3, 3×2, 3×3…), la calculatrice est permise. Quand toutes les matrices d'une carte ou d'un exercice font au plus 2×2, elle est grisée et le panneau explique pourquoi. Les exercices de calcul à la main (somme, produit, puissance, vérifier un inverse, M² d'un graphe…) suivent la même règle. Ailleurs qu'en maths, Ctrl + K affiche « Pas de calculatrice ici ».
