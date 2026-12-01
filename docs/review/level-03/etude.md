# LEVEL-03 — Recoins de navigation de `demo` : étude et options

> Étude publiée sur mengpo1/pain#13 (commentaire 7307972238) et arbitrée sur le même ticket (D1 à D4). Elle est
> versionnée ici avec LEVEL-03B ([README.md](README.md)), sans changement de fond, accompagnée de ses images et de
> sa sonde. Les planches avant/après qu'elle cite (`avant_apres_*.png`) sont celles de LEVEL-03B. Elles sont
> tirées du jeu compilé sur la branche, aux positions de la variante A : la variante est devenue la correction.

Ticket : mengpo1/pain#13. Base : `main` 37ac6ce. **Étude seule** : aucun fichier de jeu, de moteur, d'IA ni de
test n'est modifié. Les expériences ont été faites dans un arbre de travail jetable, hors dépôt. Le dossier
[`sonde/`](sonde/) contient de quoi les rejouer ; il n'est ni compilé ni exécuté par la suite de tests.

Unités : une tuile mesure 32 unités. Un corps (joueur, voyou, garde) a un diamètre de 20 unités, le chien
de 18 et la brute de 28.

## En bref

- **Les 95 positions d'IA-01 ne sont pas 95 pièges.**
  - Rejouée à l'identique sur `main`, la méthode d'IA-01 en retrouve exactement 95, dont 93 distinctes.
  - Elles tombent dans **11 poches**.
  - Un balayage plus dense (5 départs par tuile, deux durées de poussée) en trouve 954, toutes dans
    **12 poches** liées à **16 meubles**.
- **Aucun piège physique.** Depuis chaque poche, le joueur ressort à pied, dans 6 à 15 directions sur 16.
- **Une cause unique, la grille de l'A\*.**
  - Chaque poche est un espace libre où un corps tient, mais dont la tuile et ses 8 voisines sont bloquées
    pour l'A\*.
  - La boîte d'un meuble bloque toute tuile qu'elle touche, même de 1,6 unité.
  - Près d'un mur, ces tuiles forment avec celles du mur un anneau fermé autour d'un espace d'au moins
    20 unités.
  - Le pathfinder ne cherche une sortie que parmi les 8 voisines de la tuile de départ (IA-01).
- **Classement :**
  - (b) **11 poches** où l'A\* n'a aucun chemin alors que la sortie à pied existe ;
  - (c) **1 poche**, la baignoire, où le seul chemin passe par la porte et trois autres pièces ;
  - (c) **2 positions** près de la table, où l'IA suit un chemin dans lequel son corps ne passe pas.
- **Effet réel.**
  - Un ennemi dans une poche ne bouge plus tant que le joueur n'est pas en ligne droite praticable.
  - Joueur dans la même pièce : il reste immobile pour 32 à 90 % des cases. Joueur dans une autre pièce :
    toujours.
  - **Démontré dans le vrai jeu, sans script :** voyou à la batte derrière la plante du hall, en poursuite,
    **0 unité parcourue en 12 s**, dans Action comme dans Signal.
- **Fréquence en jeu ordinaire : faible.**
  - Sur 120 parties du pilote automatique, des ennemis entrent dans des poches (surtout la brute, bousculée
    au corps à corps), mais **aucun n'y reste 3 s**.
  - Aucun coup ne projette un ennemi debout dans une poche (0 sur 219).
  - Le blocage suppose que le joueur s'éloigne hors de la ligne droite d'un ennemi déjà dans la poche.
- **Signal.**
  - `demo` y est proposé, avec des murs pleins. **10 des 12 poches y existent déjà**, depuis la création du
    niveau : `demo.json` n'a pas changé depuis 1ad61fd.
  - Les murs fins ont élargi les écarts de 12 unités et ajouté 2 poches propres à Action : les bornes
    d'arcade et la plante des bureaux.
- **Un remède par les données est démontré (variante A, essai hors dépôt).**
  - **15 meubles** plaqués contre la face des murs pleins.
  - Action : 12 → **0 poche**. Signal : 10 → **0 poche bloquante**.
  - Aucun chevauchement de mur, 23/23 trajets conservés.
  - Suite complète : 394/395 ; seule l'empreinte thermique de `demo` change.
- **Recommandation : option A dans `demo.json` pour Action.** Pour Signal, deux mécanismes vérifiés, à
  arbitrer :
  - **S1**, étendre la correction à Signal (recommandé) ;
  - **S2**, geler Signal et Noct par une surcharge de la seule liste `props` (395/395 sans toucher aux
    tests).
- Pas de changement du pathfinding dans ce lot. Un ticket IA séparé et facultatif est proposé.

## A — Reproduction

### Méthode

- **Balayage physique** (`DemoSweep`).
  - Le joueur est poussé par la vraie physique depuis chaque tuile praticable : depuis son centre et 4 points
    décalés de 8 unités, dans 16 directions, pendant 0,33 s et 0,75 s (53 277 poussées).
  - Chaque position finale située dans une tuile bloquée pour l'A\* est classée selon sa sortie en ligne
    droite (`Physics.CanWalkStraight`) vers une voisine praticable : avec le corps, avec le rayon − 0,5, avec
    le centre seul, ou aucune.
  - Même balayage aux rayons 9 (chien) et 14 (brute), et dans Signal.
- **Poches** (`DemoStudy`).
  - Les positions sans sortie pour le corps sont réunies si elles sont à 16 unités ou moins l'une de l'autre,
    avec une ligne libre entre elles.
  - Une poche est donc un espace physique, et non un groupe de tuiles : la plante des bureaux et la benne de
    la rue, séparées par un mur, forment deux poches.
- **Pièce réelle.** Le joueur sort de la poche à pied. La pièce est le remplissage, arrêté aux portes, depuis
  la première tuile praticable atteinte.
- **Poursuites.**
  - Un ennemi réel est posé dans la poche. Il est alerté à chaque pas, pour que seule la navigation compte.
  - Le joueur, immobile, est placé tour à tour sur chaque case de la pièce, pendant 5 s.
  - Mesures : atteint ou non ; immobile s'il ne s'est jamais écarté de plus de 12 unités.
  - **Témoin :** le même ennemi sur la case praticable la plus proche, vers les mêmes cases.
  - **Inverse :** le joueur dans la poche, l'ennemi venant de chaque case de la pièce, pendant 6 s.
- **Jeu ordinaire.**
  - 120 parties complètes jouées par une copie du pilote automatique du jeu. Banc d'essai seulement : le
    joueur ne subit pas de dégâts et ne peut pas être achevé, sinon il meurt en 5 s et ne joue rien.
  - Deux scénarios ciblés : attirer l'ennemi dans la poche puis partir, et le frapper en direction de la
    poche.
- **Captures.** Le vrai jeu, sur des copies du contenu hors dépôt dont seuls le départ du joueur et les
  ennemis changent. Mod `calibration_measure`, comme pour LEVEL-01 et LEVEL-02.

### Les 12 poches

![Plan de demo (main) : tuiles bloquées par les meubles en rose, positions sans sortie en rouge, sortie par
la porte seulement en orange](carte_poches_action.png)

*Tracé à partir des données du jeu : bandes de mur, boîtes de collision des meubles (numérotés), tuiles
bloquées pour l'A\* par un meuble (rose) ou un mur (gris), portes (bleu), positions finales du balayage
sans sortie (rouge) ou avec une sortie par la porte seulement (orange).*

| Poche | Pièce | Meubles : n°, position, taille (tuiles) | Écart au mur, fin / plein (unités) | Positions sans sortie : balayage / méthode IA-01 | Dans Signal |
|---|---|---|---|---|---|
| P1 | Salon, angle nord-est | plante n° 4, (13.2, 1.8), 0,8 × 0,8 | 40,8 / 28,8, haut et droite | 89 / 12 | oui |
| P2 | Cuisine, mur nord | plan de travail n° 6, (18.6, 1.5), 1,9 × 0,8 ; cuisinière n° 7, (21.6, 1.5), 0,9 × 0,8 | 31,2 / 19,2 ; niche de 51,2 entre les deux | 191 / 14 | oui (la niche) |
| P3 | Cuisine, angle nord-est | réfrigérateur n° 8, (24.3, 1.6), 0,8 × 0,8 | 34,4 / 22,4 en haut ; 37,6 / 25,6 à droite | 73 / 7 | oui |
| P4 | Bar, mur nord | comptoir n° 15, (35, 1.5), 3 × 0,8 | 31,2 / 19,2 | 57 / 6 | oui |
| P5 | Cuisine, sous la table | table n° 9, (20.5, 6.2), 1,9 × 0,9 ; chaises n° 10 et 11, (19.6 et 21.4, 7.4), 0,5 × 0,5 | niche de 41,6 entre les chaises ; 16 entre table et chaises | 28 / 6 | oui |
| P6 | Bar, mur est | bornes d'arcade n° 16 et 17, (37.8, 6.4 et 7.6), 0,8 × 0,8 | 21,6 / 9,6 | 42 / 4 | non (9,6 < corps) |
| P7 | Bar, angle sud-ouest | plante n° 18, (27.8, 8.4) | 40,8 / 28,8 à gauche ; 34,4 / 22,4 en bas | 88 / 8 | oui |
| P8 | Hall, angle nord-ouest | plante n° 21, (1.8, 11.8) | 40,8 / 28,8 | 93 / 12 | oui |
| P9 | Hall, angle nord-est | plante n° 22, (13.2, 11.8) | 40,8 / 28,8 | 96 / 12 | oui |
| P10 | Salle de bains, mur est | baignoire n° 24, (19.4, 12.6), 1 × 2 | 31,2 / 19,2 ; déborde de 3,2 dans la rangée 14 | 20, centre seul / 0 | oui |
| P11 | Bureaux, angle sud-est | plante n° 34, (37.8, 16.6) | 21,6 / 9,6 à droite ; 28 / 16 en bas | 71 / 5 | non (9,6 < corps) |
| P12 | Rue, angle nord-est | benne n° 36, (36.6, 19.6), 1,9 × 0,9 | 32,8 / 20,8 en haut ; 42,4 / 30,4 à droite | 106 / 9 | oui |
| **Total** | | **16 meubles** | | **954 / 95** | **10 sur 12** |

- **Ce qui ne crée aucune poche.** Les 22 autres meubles (lampe, canapés, télévision, billard, bureaux, voitures,
  classeurs, toilettes) et les parties ouvertes des murs fins. Les 15 619 autres positions finales dans une
  tuile bloquée ont une sortie pour le corps.
- **Mêmes résultats pour les autres tailles.**
  - Chien (rayon 9) : les 12 poches.
  - Brute (rayon 14) : 11 poches, pas les bornes d'arcade, car le passage de 21,6 unités est plus étroit
    qu'elle.

### Ce que fait un ennemi dans chaque poche (Action, voyou)

| Poche | Le joueur en ressort à pied | Chemins A\* vers les cases de la pièce | Voyou dans la poche : immobile | Témoin : atteint | Joueur dans la poche : atteint depuis | Catégorie |
|---|---|---|---|---|---|---|
| P1 | 11 directions / 16 | 0 / 105 | 64 / 105 (61 %) | 105 / 105 | 41 / 105 | b |
| P2 | 15 / 16 | 0 / 62 | 26 / 62 (42 %) | 62 / 62 | 52 / 62 | b |
| P3 | 11 / 16 | 0 / 62 | 40 / 62 (65 %) | 61 / 62 | 22 / 62 | b |
| P4 | 14 / 16 | 0 / 84 | 68 / 84 (81 %) | 84 / 84 | 16 / 84 | b |
| P5 | 6 / 16 | 0 / 62 | 54 / 62 (87 %) | 61 / 62 | 16 / 62 | b ; c à côté |
| P6 | 13 / 16 | 0 / 84 | 76 / 84 (90 %) | 84 / 84 | 8 / 84 | b |
| P7 | 11 / 16 | 0 / 84 | 36 / 84 (43 %) | 84 / 84 | 48 / 84 | b |
| P8 | 11 / 16 | 0 / 82 | 32 / 82 (39 %) | 82 / 82 | 50 / 82 | b |
| P9 | 11 / 16 | 0 / 82 | 26 / 82 (32 %) | 82 / 82 | 56 / 82 | b |
| P10 | 14 / 16 | 27 / 27, **par la porte** | 0, mais 16 / 27 non atteintes en 5 s | 27 / 27, 0,41 s en moyenne | 23 / 27 | c |
| P11 | 11 / 16 | 0 / 99 | 41 / 99 (41 %) | 99 / 99 | 58 / 99 | b |
| P12 | 11 / 16 | 0 / 204 | 73 / 204 (36 %) | 184 / 204 | 127 / 204 | b |

*Position la plus fréquente de chaque poche. Le voyou atteint le joueur uniquement depuis les cases en
ligne droite praticable. Joueur dans une autre pièce : immobile dans 100 % des cas, sauf en P10. Chiffres
voisins pour le chien et la brute, et dans Signal pour les poches communes.*

### Les quatre catégories demandées

- **a) Impossibilité physique de sortir : aucune.** Chaque poche se quitte à pied, par le chemin d'entrée.
- **b) Sortie physique, mais aucun chemin A\* : 11 poches, 934 positions.**
  - Scénario reproductible : `DemoStuckScene` et la capture ci-dessous.
  - Voyou à la batte en (14.5625, 10.4375), derrière la plante n° 22, comportement `guard`, sans alerte
    forcée. Le joueur est immobile en (10, 13), en vue.
  - Le voyou passe en `Chase`, puis reste en (482, 350) : 0 unité parcourue en 12 s.
  - Même résultat depuis les 12 cases essayées, et dans Signal, en (470, 362).
  - Il sort en 0,2 s dès que le joueur monte de deux tuiles et n'a plus la plante entre eux.
- **c) Chemin A\* existant, mais impossible ou absurde à suivre.**
  - **P10, la baignoire (20 positions).**
    - Sa boîte déborde de 3,2 unités dans la rangée 14 : la seule voisine praticable est la tuile de la
      porte (21, 14), atteinte par le seul centre.
    - Le chemin de 36 à 39 étapes traverse les bureaux, le bar et la cuisine pour revenir dans la salle de
      bains : 5,7 s, 6,3 s ou plus de 8 s pour une case à trois tuiles, contre 0,41 s pour le témoin.
  - **À côté de P5, 2 positions.**
    - `Physics.CanWalkStraight` teste les murs avec trois rayons parallèles, mais les meubles avec la seule
      ligne centrale.
    - Une sortie « corps » y passe par l'écart de 16 unités entre la table et une chaise. Le voyou s'y engage,
      glisse dans la niche P5 et y reste.
    - Ailleurs, les poursuites partant d'une tuile bloquée avec une sortie pour le corps réussissent :
      313 sur 315.
- **d) Artefacts d'échantillonnage.**
  - Les 95 positions d'IA-01 et les 954 de ce balayage échantillonnent les **mêmes poches**. Leur nombre ne
    mesure que la densité du balayage : 1 départ par tuile et 0,33 s pour IA-01.
  - La description d'IA-01, « petits meubles à cheval sur quatre tuiles », est juste pour les plantes. La
    cause est plus large : toute boîte qui franchit une limite de tuile près d'un mur, comme le plan de
    travail, le comptoir, la baignoire ou la benne.

![Le vrai jeu, main : un voyou à la batte derrière la plante n° 22 du hall, en poursuite, à 2,5 s puis à 10 s ;
en haut Action, en bas Signal](ennemi_bloque_hall.png)

*Aucun script d'IA : le voyou voit le joueur, qui reste immobile au centre, et le poursuit sans bouger. En
Signal, il est marqué d'un cadre de cible en haut à droite.*

### Situations de jeu ordinaires

- **Comment un ennemi entre dans une poche.**
  - **En suivant le joueur qui s'y glisse :** voyou dans 36 essais sur 72, brute 25 sur 66, chien 37 sur 72.
  - **Bousculé au corps à corps :** dans 40 parties au poing du pilote automatique, la brute entre 2 373 fois
    dans des poches (derrière le frigo, le comptoir, le plan de travail ou la plante n° 18) et en ressort
    aussitôt.
  - **Pas d'un seul coup :**
    - 0 voyou projeté dans une poche sur 75 coups de poing, 0 brute sur 144 coups de batte ;
    - la batte tue d'un coup le voyou et le chien (100 dégâts pour 100 PV) : ce sont alors des corps.
- **Comment il y reste.** Il faut que le joueur sorte de sa ligne droite, en quittant la pièce ou en
  contournant le meuble.
  - Tant que le joueur reste proche et visible, l'ennemi le suit hors de la poche.
  - Résultat : 0 blocage sur 210 essais « attirer puis partir », et dans les 120 parties du pilote
    automatique, aucun ennemi gardé 3 s dans une poche.
- **Conséquences quand cela arrive.**
  - Un ennemi figé, qui voit le joueur sans venir.
  - Un refuge contre le corps à corps : depuis la majorité des cases de la pièce, un ennemi ne peut pas
    atteindre le joueur caché dans P1, P3, P4, P5 ou P6.
  - Les tireurs tirent quand même : dans `demo`, les meubles n'arrêtent ni les balles ni la vue.
- **Pas de blocage de partie.** L'objectif « éliminer tout le monde » reste faisable : le joueur entre dans
  chaque poche comme l'ennemi.
- **Patrouilles, portes, couverture, objectifs.**
  - Aucune patrouille ne passe par une poche : 23 trajets sur 23 existent, entre centres de tuiles.
  - Aucune couverture n'est en jeu, puisque les meubles ne bloquent ni les tirs ni la vue.
  - Seule la porte (21, 14) intervient, en P10.
- **Estimation.** Fréquence faible : il faut deux conditions successives. Gravité moyenne : l'IA paraît
  cassée quand on le voit, et le joueur dispose d'un refuge, mais la partie n'est jamais bloquée.

## B — Remèdes

### La variante A, essayée hors dépôt

- **Règle :** placer chaque meuble en cause contre la **face du mur plein**.
  - Dans Signal, il touche le mur sans le chevaucher.
  - Dans Action, il est à 12 unités de la bande du mur fin : un corps (20) ne passe plus derrière.
  - Sa boîte ne déborde plus dans la rangée ou la colonne côté pièce.
- **Deux ajustements :**
  - le plan de travail recule aussi de 0,1 tuile vers la gauche, pour ne plus toucher la colonne 20 ;
  - le réfrigérateur va jusque dans l'angle.
- **Chaises n° 10 et 11 :** elles remontent seulement de 4,8 unités et ne touchent plus la rangée 8. La niche
  sous la table s'ouvre alors sur des tuiles praticables. L'écart table-chaises passe de 16 à 11,2 unités.

| N° | Meuble | Avant | Variante A | Déplacement (tuile) |
|---|---|---|---|---|
| 4 | plante, salon | (13.2, 1.8) | (14.1, 0.9) | 0,9 ; 0,9 |
| 6 | plan de travail | (18.6, 1.5) | (18.5, 0.9) | 0,1 ; 0,6 |
| 7 | cuisinière | (21.6, 1.5) | (21.6, 0.9) | 0 ; 0,6 |
| 8 | réfrigérateur | (24.3, 1.6) | (25.1, 0.9) | 0,8 ; 0,7 |
| 10 | chaise | (19.6, 7.4) | (19.6, 7.25) | 0 ; 0,15 |
| 11 | chaise | (21.4, 7.4) | (21.4, 7.25) | 0 ; 0,15 |
| 15 | comptoir du bar | (35, 1.5) | (35, 0.9) | 0 ; 0,6 |
| 16 | borne d'arcade | (37.8, 6.4) | (38.1, 6.4) | 0,3 ; 0 |
| 17 | borne d'arcade | (37.8, 7.6) | (38.1, 7.6) | 0,3 ; 0 |
| 18 | plante, bar | (27.8, 8.4) | (26.9, 9.1) | 0,9 ; 0,7 |
| 21 | plante, hall | (1.8, 11.8) | (0.9, 10.9) | 0,9 ; 0,9 |
| 22 | plante, hall | (13.2, 11.8) | (14.1, 10.9) | 0,9 ; 0,9 |
| 24 | baignoire | (19.4, 12.6) | (20.0, 12.5) | 0,6 ; 0,1 |
| 34 | plante, bureaux | (37.8, 16.6) | (38.1, 17.1) | 0,3 ; 0,5 |
| 36 | benne | (36.6, 19.6) | (37.55, 18.95) | 0,95 ; 0,65 |

**Mesures sur la variante A.** Les tests de l'étude ont été rejoués sur une copie modifiée du contenu.

| Mesure | main | Variante A |
|---|---|---|
| Poches, Action, rayons 9 / 10 / 14 | 12 / 12 / 11 | **0 / 0 / 0** |
| Poches, Signal, rayons 9 / 10 / 14 | 10 / 11 / 8 | **0 / 1 / 0**. La seule restante, les classeurs n° 32-33, existe déjà sur main ; le chemin A\* y existe (atteint 98 / 99). |
| Poursuites depuis les tuiles bloquées avec sortie, Action / Signal | 313 / 315 ; 99 / 101 | **272 / 272 ; 57 / 57** |
| Chevauchement meuble-mur, Action / Signal | aucun / aucun | **aucun / aucun** |
| Trajets : ennemis, armes, patrouilles (Action, Noct, Signal) | 23 / 23 | **23 / 23** |
| Départs dans un meuble ou un mur | aucun | **aucun** |
| Tuiles praticables pour l'A\* | 670 | 712 |
| Entrées dans une poche en 40 parties du pilote, armes / poings | 6 / 2 373 | **0 / 0** |
| Suite complète (395 tests) | 395 | **394** : seul `ThermalProfileTests` échoue, sur `noct: level:demo changed` et `signal: level:demo changed` |

- **Les trajectoires changent forcément.**
  - Les traces de 60 s divergent dès 4 s, dans Action comme dans Signal.
  - Sur `main`, le point de patrouille (28.5, 8.5) de la brute du bar est à 9,6 unités de la plante n° 18,
    pour un rayon de 14 : la brute s'y appuie. Avec la variante A, elle l'atteint exactement.
  - Le générateur aléatoire partagé décale ensuite les autres ennemis.
  - C'est le cas de toute modification de disposition.
- **Le taux de victoire du pilote automatique ne mesure pas la navigation.**
  - Il est de 38 / 40 sur `main` et de 33 / 40 avec la variante A.
  - La brute est insensible aux armes contondantes (`"blunt": 0`). Le pilote, batte en main, s'acharne sur
    elle à l'endroit du combat, sur `main` aussi, près de la table.
  - L'écart vient de trajectoires différentes, non des poches.

![Plans : Action et Signal, main puis variante A](poches_action_signal_variante.png)

*Mêmes conventions que le plan ci-dessus. La variante A rend praticables 42 tuiles. Dans Signal, il ne reste
que les classeurs (S1), où l'A\* trouve un chemin.*

![Cuisine : Action et Signal, main puis variante A](avant_apres_K.png)

*Le vrai jeu, même cadrage. Le plan de travail, la cuisinière et le réfrigérateur sont contre le mur du haut ;
les chaises du bas remontent légèrement. La plante du salon (à gauche) gagne son angle. Dans Signal, les
meubles touchent la face du mur plein sans la chevaucher.*

![Bar : Action et Signal, main puis variante A](avant_apres_B.png)

![Hall : Action et Signal, main puis variante A](avant_apres_L.png)

![Salle de bains : Action et Signal, main puis variante A](avant_apres_S.png)

![Bureaux et rue : Action et Signal, main puis variante A](avant_apres_O.png)

### Signal et Noct

- **Profils.**
  - **Signal** (`noct_inspired`) : `demo` y est **proposé**, dans les niveaux supplémentaires hérités
    `arena` et `demo`. Murs pleins.
  - **Noct** (`noct_prototype`) : `demo` y est chargé mais **non proposé** (campagne `installation`, niveau
    supplémentaire `noct_demo`). Il reste lançable par `--level`.
- **Empreinte `ThermalProfileTests`.** Toute modification de `Content/Base/levels/demo.json` change l'entrée
  `level:demo` des deux profils.
  - Pour Noct, l'exception étroite de LEVEL-01 et LEVEL-02 (niveau non proposé, position d'avant et position
    approuvée par meuble) s'appliquerait telle quelle.
  - Pour Signal, elle ne s'applique pas : le niveau est proposé. Le test
    `The_thermal_profiles_do_not_offer_the_adjusted_action_levels` l'interdit justement. La référence
    `2285c08` ne doit pas être régénérée.
- **S1 — Étendre la correction à Signal.**
  - Une seule source : Signal reçoit les 15 déplacements.
  - Effet sur Signal : 10 poches → 0 poche bloquante, aucun chevauchement. Visuellement, les meubles touchent
    les murs pleins, au lieu de laisser 9,6 à 30,4 unités.
  - Empreinte : nouvelle exception déclarée pour `signal: level:demo`, même mécanisme que `MovedActionProps`
    (sprite, position d'avant, position approuvée, tout le reste identique à la référence). Le test
    « non proposé » doit être restreint à Noct. C'est une décision de gouvernance.
  - Noct : exception existante, étendue à `demo`.
- **S2 — Geler Signal, et Noct, par une surcharge de la seule scène.**
  - Les mods fusionnent les objets champ par champ et **remplacent les tableaux** (`ContentJson.Merge`).
  - Un fichier `levels/demo.json` dans un mod, réduit à `{ "id": "demo", "props": [ ... ] }` avec la liste
    actuelle des 38 meubles, restaure exactement les meubles d'aujourd'hui.
  - **Vérifié :** variante A dans le pack de base, plus ce fichier dans `Mods/NoctInspired` et
    `Mods/NoctPrototype` : **395 / 395**, sans aucune modification des tests ni de la référence.
  - Coûts :
    - deux fichiers ajoutés aux mods (environ 40 lignes chacun sous forme compacte), alors que la règle est
      de ne pas toucher aux fichiers des mods sans arbitrage ;
    - les meubles sont dupliqués : une future modification des meubles de `demo` n'atteindra plus Signal
      ni Noct ;
    - Signal **garde ses 10 poches**, comme le voyou immobile de la capture.
  - Variante S2' : surcharge pour Signal seulement, et exception existante pour Noct. Le test « non proposé »
    doit alors reconnaître un niveau proposé mais restauré par le profil.

### Comparaison des options

| Option | Principe | Fichiers touchés | Action | Noct | Signal | Tests de preuve | Risques |
|---|---|---|---|---|---|---|---|
| **A + S1** | 15 meubles déplacés, pour tous les profils | `demo.json` ; `ThermalProfileTests` (exception déclarée pour un niveau proposé) ; nouveaux tests de disposition | 12 → 0 poche | non proposé ; exception LEVEL-01/02 étendue | 10 → 0 poche bloquante ; meubles contre les murs ; empreinte : exception nouvelle | balayage sans poche (rayons 9, 10, 14) ; aucun chevauchement dans les deux profils ; trajets ; exception vérifiée position par position | changement assumé du contenu jouable de Signal |
| **A + S2** | idem, Signal et Noct gelés | `demo.json` ; `Mods/NoctInspired/levels/demo.json` et `Mods/NoctPrototype/levels/demo.json` ; tests de disposition | 12 → 0 poche | strictement inchangé | strictement inchangé, poches comprises | idem, plus l'égalité des meubles surchargés avec la référence | deux fichiers de mods ; données dupliquées |
| **A partielle** | seulement certains meubles (indépendants les uns des autres) | `demo.json` | poches restantes | selon S1 ou S2 | selon S1 ou S2 | idem | défaut partiellement corrigé |
| **B, collision par les données** | changer `size` sans bouger l'image : le rendu dessine l'image à sa taille propre | `demo.json` | ne vaut que pour les 4 plantes : boîte réduite de 0,8 à 0,6 tuile, dans une seule tuile ; rien pour les autres meubles | comme S1 ou S2 | comme S1 ou S2 | idem | la boîte est centrée sur l'image : réduire n'éloigne pas un meuble d'un mur ; agrandir crée des murs invisibles côté pièce ; un corps entrerait de 4 à 5 unités dans le feuillage. **Non recommandé.** |
| **C, pathfinding** | ticket IA séparé, **non codé ici** : sorties au-delà des 8 voisines, test des meubles avec la largeur du corps, préférer une sortie du corps à une porte atteinte par le centre | `Pathfinder.cs`, `Physics.cs` | tous les niveaux | comportement modifié, comme IA-01 R3 | comportement modifié | balayages de tous les profils, poursuites témoins | touche l'IA de tous les profils ; inutile pour `demo` si A est retenue |
| **D, statu quo** | documenter la limite | aucun | 12 poches | inchangé | 10 poches | aucun | défaut connu : ennemi figé, refuge contre le corps à corps |

## Recommandation

- **Option A pour Action**, limitée à `Content/Base/levels/demo.json`. Raisons :
  - les 12 poches disparaissent pour les trois tailles d'ennemis, sans moteur ni IA ;
  - la règle est simple et vérifiable : le meuble touche la face du mur plein ;
  - aucun trajet ni départ n'est perdu ;
  - c'est la méthode de LEVEL-01 et LEVEL-02.
- **Pour Signal, je recommande S1.** Raisons :
  - le défaut y est le même et il est mesuré, jusqu'au voyou figé de la capture ;
  - la correction n'y crée aucun chevauchement ;
  - S1 évite de dupliquer les données.
  - C'est toutefois un changement du contenu jouable de Signal. Si la préservation stricte de Signal prime,
    **S2 est prêt et vérifié** (395 / 395).
- **Pas d'option C dans l'immédiat.** Les données suffisent pour `demo`. Un ticket IA pourra traiter plus
  tard la limite générale, si d'autres niveaux la montrent.
- **Après arbitrage**, la mise en œuvre comprendra :
  - la PR des déplacements retenus, avec des tests de disposition sur le modèle de `CornerPlantLayoutTests` ;
  - la CI sous Ubuntu, Windows et macOS ;
  - des captures avant/après et un protocole de vérification manuelle sur macOS.

## Arbitrages demandés

1. **Action** : A (les 15 meubles), A partielle (lesquels), ou statu quo ?
2. **Signal** : S1 (correction étendue, nouvelle exception d'empreinte pour un niveau proposé), S2 (gel par
   surcharge dans les deux mods) ou S2' (surcharge pour Signal, exception pour Noct) ?
3. **Disposition** : la règle « contre la face du mur plein » vous convient-elle ? Préférez-vous une autre
   position pour certains meubles, par exemple la benne ou la baignoire, qui changent un peu leur pièce ?
4. **Ticket IA séparé** pour la limite générale : sorties au-delà des 8 voisines et largeur du corps pour les
   meubles. Maintenant, plus tard ou non ?

## Limites

- **Échantillonnage.** Le balayage couvre 16 directions et 5 départs par tuile, pas toutes les trajectoires.
  Le « 0 poche » de la variante A vaut pour cet échantillonnage.
- **Positions de la variante A.** Elles suivent une règle, pas un travail de level design ; leur aspect reste
  à valider.
- **macOS.**
  - L'étude a été faite sous Linux, dans un conteneur. Rien n'a été compilé ni modifié dans le dépôt.
  - [`sonde/README.md`](sonde/README.md) explique comment revoir l'ennemi figé dans le vrai jeu sous macOS.
