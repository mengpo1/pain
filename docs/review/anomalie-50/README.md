# Anomalie #50 : pourquoi les simulations diffèrent d'une machine à l'autre

Étude du 23/12/2026, sur `main` @ `0555ba1`. Rapport seul : ni le jeu, ni les tests, ni les références ne sont modifiés.

## 1. Résultat

**La cause est trouvée et reproduite.** Elle a deux étages.

1. **Déclencheur : la fonction `atan2f` du système.** `Geo.ToAngle` appelle `MathF.Atan2`, que .NET délègue à la bibliothèque mathématique de la machine. Celles-ci n'arrondissent pas toutes le dernier bit de la même façon. Le conteneur de travail (Ubuntu 24.04, glibc 2.39) donne un dernier bit différent dans 16 % des appels ; le runner Linux (Ubuntu 26.04) arrondit toujours correctement.
2. **Amplificateur : le côté choisi pour exécuter un corps à terre.** Une victime tombe dans la direction du coup, donc son agresseur se trouve exactement dans l'axe du corps. `ExecutionPose.SideOf` choisit alors gauche ou droite d'après le signe d'un nombre presque nul, qui n'est que du bruit d'arrondi. Un écart d'un dernier bit retourne ce signe, et l'agresseur se place de l'autre côté : plusieurs pixels d'écart en un pas, puis un combat différent.

Une correction simple rend les 408 parties testées **identiques au bit près** sur Linux (deux versions), Windows et macOS (§ 5). Elle n'est pas appliquée : elle attend un arbitrage (§ 7).

## 2. Ce qui est prouvé

| Fait | Preuve |
|---|---|
| `atan2f` seule explique les 24 écarts Linux et Windows | Dans le conteneur, remplacer cette seule fonction (par `LD_PRELOAD`, test et jeu non modifiés) donne exactement les 496 valeurs des runners. Remplacer seulement `sinf`, `cosf`, `asinf` ou `expf` ne change aucune empreinte. |
| C'est la version de la bibliothèque, pas le processeur ni .NET | Même conteneur, même .NET, avec la glibc 2.43 d'Ubuntu 26.04 : 0 écart sur 408 avec le runner Linux. Le runner `ubuntu-24.04` redonne, lui, les valeurs du conteneur. |
| Le Mac a la même cause, avec un troisième arrondi | L'`atan2f` d'Apple diffère du résultat exact dans 5,8 % des appels. Une fois cette seule fonction remplacée, les 408 empreintes du Mac sont égales à celles des autres machines, y compris les 5 qui lui étaient propres. |
| L'amplificateur est le choix du côté | Sur 23 des 24 parties, la première différence non numérique est `ExecutionSide`, avec un tueur à moins de 0,000003 px de l'axe. |
| La 24ᵉ partie n'est pas un vrai changement | `swift/a02_opposed/sturdy` : l'écart maximal est de 0,0006 px. Il franchit seulement l'arrondi à deux décimales de l'empreinte. |

Taux d'appels dont le dernier bit diffère du résultat exact, sur 5 millions de tirages :

| Machine | atan2f | sinf | cosf | asinf | expf |
|---|---|---|---|---|---|
| Ubuntu 24.04 (glibc 2.39) | 16,1 % | 1,3 % | 1,3 % | 7,4 % | 0,06 % |
| Ubuntu 26.04 (glibc 2.43) | 0 | 1,3 % | 1,3 % | 0 | 0,06 % |
| Windows Server 2025 | 0,0001 % | 0,13 % | 0,13 % | 6,4 % | 0,009 % |
| macOS 26 ARM64 | 5,8 % | 1,3 % | 1,3 % | 1,6 % | 0,6 % |

Racine carrée et opérations `Vector2` utilisées par le jeu : aucune différence sur les quatre machines.

## 3. Premier point de divergence

- **Le tout premier écart est numérique et arrive très tôt**, entre les pas 1 et 14 (moins d'un quart de seconde). Exemple au pas 2 : `atan2f(3.332718, 99.94444)` vaut `0.033333357` dans le conteneur et `0.033333354` une fois bien arrondi. C'est l'orientation du joueur, calculée depuis sa visée. Dans d'autres parties, c'est celle d'un ennemi qui regarde le joueur (`EnemyBrain.Perceive`).
- **L'écart reste minuscule** jusqu'au premier choix de côté : quelques millionièmes au plus dans les neuf parties suivies pas à pas qui basculent ainsi.
- **Il devient visible au premier choix de côté sur l'axe.** Exemple, `armored/a03e1_double` : au pas 348 (5,8 s), l'ennemi est à +0,0000014 px de l'axe dans un cas, à −0,0000029 px dans l'autre. Il se place à droite ou à gauche, soit 3,9 px d'écart. Au pas 518, un ennemi est alerté dans une partie et pas dans l'autre, et l'issue finit par changer (30 s sans vainqueur, ou victoire à 19,05 s).

Le détail des 24 parties est dans [`mesures/premieres_divergences.txt`](mesures/premieres_divergences.txt).

## 4. Deux constats utiles pour la suite

- **Les parties « identiques » ne l'étaient pas vraiment.** Entre le conteneur et le runner Linux, les 408 parties de la chaîne diffèrent au bit près. 384 passaient seulement parce que l'empreinte arrondit à deux décimales et que l'écart n'avait pas rencontré de choix sensible. Tout nouveau contenu au sol peut donc ajouter des écarts.
- **Le côté gauche ou droit est très souvent tiré du bruit d'arrondi.** Dans les parties jouées, 222 choix de côté sur 793 (28 %) se font à moins de 0,00001 px de l'axe. Le joueur ne voit pas de défaut : les deux côtés sont valables. Mais ce choix n'a pas de règle.

## 5. Corrections possibles

### A. Fonctions portables (recommandée)

Calculer l'angle en double précision, puis arrondir : `(float)Math.Atan2(y, x)`. Même chose pour les sinus, cosinus, arc sinus et exponentielles de la simulation. Le changement touche 5 fichiers et une quinzaine de lignes : [`mesures/correctif_a.patch`](mesures/correctif_a.patch).

| Mesure | Résultat |
|---|---|
| Empreintes différentes entre les quatre machines | 0 sur 408 |
| Positions, orientations et vies, au bit près, à chaque pas | 0 partie différente sur 408 (sonde CI, scénario de test compris) |
| Changement par rapport au jeu actuel sous Linux 26.04 et Windows | 0 empreinte sur 496 |
| Changement par rapport au jeu actuel sur Mac | 5 empreintes sur 496 |
| Suite complète avec le correctif, dans le conteneur, références = valeurs actuelles des runners | 1 938 / 1 938 |
| La même, avec les références versionnées | 5 tests rouges, tous de comparaison aux anciennes empreintes, comme attendu |

Corriger `Geo.ToAngle` seule (une ligne) suffit à égaliser les empreintes, mais pas les bits : 165 parties sur 408 diffèrent encore au bit près entre Mac et Linux.

**Limite.** La norme ne garantit pas que les fonctions en double soient identiques partout. Un désaccord reste possible, mais il faudrait que le résultat en double tombe presque exactement entre deux nombres simples. Aucun cas sur 5 millions de tirages par fonction et 408 parties, sur quatre machines. Une garantie absolue demanderait d'écrire ces fonctions dans le jeu, ce qui paraît disproportionné.

### B. Côté stable (non recommandée pour cette anomalie)

Donner une règle fixe quand le tueur est dans l'axe, par exemple « à droite si l'écart est inférieur à 0,01 px ». Mesuré : il ne reste qu'un écart sur 24, la partie `a02_opposed` du § 2. Mais 89 empreintes sur 408 changent, sur toutes les machines, et un agresseur placé dans l'axe (28 % des choix mesurés) irait toujours du même côté. C'est un changement de jeu réceptionné, inutile si A est retenue.

### C. Ne rien changer

La CI recalcule déjà ses références sur chaque machine et reste valable. En revanche, les tests lancés sur le Mac du porteur sans cette étape continueront d'échouer, et un combat observé sur une machine pourra ne pas se rejouer sur une autre.

## 6. Critères de validation proposés pour A

1. Empreintes au bit près identiques sur Linux, Windows et macOS, pour toutes les parties de référence.
2. Ces empreintes comparées à un **seul** fichier versionné, sans recalcul par machine. Les anciens fichiers restent en place à côté, comme trace.
3. Mutation : remettre `MathF.Atan2` dans `Geo.ToAngle` fait échouer le test sur Ubuntu 24.04 et sur macOS. Sur Ubuntu 26.04 et Windows elle peut survivre, puisque leur `atan2f` arrondit déjà bien : il faut donc aussi un test qui interdit `MathF.Atan2`, `Sin`, `Cos`, `Asin` et `Exp` dans la simulation.
4. Le reste de la suite vert, sans aucune assertion assouplie.

**Point d'attention.** Les étapes CI actuelles comparent le jeu à l'ancienne base `fb9ce69`, recalculée sur la machine. Avec A, cette comparaison échouerait sur macOS pour les 5 parties du tableau, puisque la base garde l'ancienne `atan2f`. Le lot de correction doit donc remplacer ce recalcul par le fichier unique du critère 2.

## 7. Arbitrage demandé au porteur

**Faut-il ouvrir un lot pour la correction A ?** Recommandation : oui, avant E4, pour que les mesures des prochains lots soient comparables d'une machine à l'autre. L'effet en jeu est nul sous Windows et Linux récent. Sur Mac, il se limite à des combats qui peuvent tourner autrement, sans changement de règle ni de réglage. Il faut aussi accepter un nouveau fichier de références à côté des anciens.

## 8. Correction d'une piste écartée à tort

Le rapport INTEGRATION-01/E1 (§ 4) et l'issue #50 écartaient les jeux d'instructions, .NET et « glibc 2.39 ». Les essais portaient sur le conteneur seul, où la bibliothèque mathématique ne changeait jamais. Le runner Linux de la CI relue ici est `ubuntu-26.04`, avec une autre glibc.

## 9. Limites de l'étude

- Le Mac mesuré est le runner GitHub (ARM64). Le Mac du porteur donne les mêmes 25 empreintes, donc la conclusion s'y applique, mais la sonde n'y a pas été lancée.
- La mesure au bit près porte sur les 408 parties de la chaîne complète, 30 s chacune. Les 88 autres (profils livrés) n'ont été comparées que par empreinte : aucune ne diffère.
- L'affichage (tremblements, impacts) utilise encore `MathF`. Il ne modifie pas la simulation et n'est pas concerné par la correction A.

## 10. Reproduire

La sonde est sur la branche `claude/anomalie-50-sonde` (`tools/diag/anomalie50`), à ne pas fusionner. Résultats des quatre machines : [`mesures/sonde_ci_quatre_machines.txt`](mesures/sonde_ci_quatre_machines.txt), run CI 51441291319 (une seule exécution).

Sur macOS, dans un clone temporaire, car la sonde modifie les sources de sa copie :

```sh
git clone --branch claude/anomalie-50-sonde https://github.com/mengpo1/pain.git /tmp/pain-sonde
cd /tmp/pain-sonde
python3 tools/diag/anomalie50/instrument.py
dotnet build tools/diag/anomalie50 -c Release
dotnet tools/diag/anomalie50/bin/Release/net10.0/anomalie50.dll table
dotnet tools/diag/anomalie50/bin/Release/net10.0/anomalie50.dll first none atan2
```
