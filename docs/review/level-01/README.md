# LEVEL-01 — Meubles de `first_night` après le passage aux murs fins

Ticket : mengpo1/pain#9. Base : `main` 667ddc5. Seul le JSON du niveau change. Le moteur, l'IA, le combat
et les graphismes ne changent pas.

## En bref

- **Audit.** Sur les 6 meubles et le décor de `first_night`, **un seul placement** est manifestement
  conçu contre les murs et décollé par les murs fins : la **plante de l'angle nord-ouest de la salle au
  tapis**.
  - Elle est à 18,4 unités des deux murs.
  - Elle était à 6,4 unités des murs pleins d'origine.
  - L'écart de 18,4 est plus étroit qu'un corps (20 unités). C'est la poche où un personnage pouvait
    rester coincé sans sortie.
  - Les autres meubles sont posés au milieu des pièces et ne bougent pas.
- **Correction.** La plante est déplacée de 12 unités (0,375 tuile) vers chacun des deux murs :
  `position` passe de `[11, 1]` à `[10.625, 0.625]`. Elle retrouve son écart d'origine de 6,4 unités.
  Rien d'autre ne change dans le niveau.
- **Arbitrage demandé : profils thermiques.**
  - Le ticket demande de garder leur empreinte inchangée. Or `noct` et `signal` chargent les niveaux du
    pack action, et tout changement de `first_night` modifie donc cette empreinte.
  - Je propose une exception étroite (option A ci-dessous), sans modifier leurs fichiers. Elle est à
    valider.

## Audit

### Méthode

- **Géométrie réelle du moteur.**
  - Murs : les bandes de `TileMap.Solids`, 8 unités au milieu des tuiles de mur.
  - Meubles : leur boîte de collision (`Prop.Bounds`, la taille du JSON en tuiles).
  - Portes : charnière et longueur.
- **Rendu.** Les sprites des meubles sont dessinés à leur taille en pixels (1 pixel = 1 unité), centrés
  sur la boîte. La plante est donc visible sur 29 unités pour 19,2 unités de collision.
- **Historique.** Les meubles n'ont jamais été déplacés depuis le prototype, qui avait des murs pleins :
  la face d'un mur était alors au bord de sa tuile.

### Relevé

« Bande » désigne l'écart entre la boîte du meuble et la bande pleine du mur le plus proche, dans chaque
direction. « Porte » désigne la marge entre le meuble et la course de la porte la plus proche
(distance à la charnière moins la longueur de la porte).

| # | Objet | Position (tuiles) | Taille | Bande gauche / droite / haut / bas | Porte | Rôle | Jugement |
|---|---|---|---|---|---|---|---|
| 0 | table | 14,5 ; 2 | 2 × 1 | 108 / 140 / 44 / 140 | 112 | obstacle, salle au tapis | probablement intentionnel (table au milieu de la pièce) |
| 1 | **plante** | **11 ; 1** | 0,6 × 0,6 | **18,4** / 274 / **18,4** / 178 | 177 | obstacle, angle de la salle au tapis | **candidat** (angle, à 6,4 des murs pleins à l'origine) |
| 2 | caisse | 27 ; 19 | 1 × 1 | 524 / 236 / 44 / 108 | 48 | couverture, réserve | intentionnel (pile au milieu de la pièce) |
| 3 | caisse | 28 ; 19 | 1 × 1 | 556 / 204 / 44 / 108 | 25,7 | couverture, réserve | intentionnel |
| 4 | caisse | 27 ; 20 | 1 × 1 | 524 / 236 / 76 / 76 | 70 | couverture, réserve | intentionnel |
| 5 | table | 29,5 ; 4 | 2 × 1 | 588 / 140 / 108 / 76 | 70 | obstacle, cuisine | probablement intentionnel (au milieu de la pièce) |
| décor | voiture | 3 ; 20 | sprite 116 × 58, sans collision | 34 du mur gauche, 63 du mur bas | — | décor, parking (sortie) | intentionnel |

- **Aucun meuble dans la course d'une porte :** la marge minimale est de 25,7 unités, pour la caisse 3.
- **Hors périmètre :** les armes au sol (batte, couteau, pistolet) sont des objets à ramasser, pas des
  meubles. Elles sont à 28 unités ou plus des murs.

### Preuve que la plante pose problème

- **Physique.** Le joueur est poussé par la vraie physique dans 16 directions, depuis chaque tuile
  praticable du niveau : environ 3 050 positions finales dans une tuile bloquée, avec la sonde d'IA-01.
  - Sur `main`, **4 positions** n'ont aucune sortie praticable pour le corps. Pour 2 d'entre elles, aucune
    sortie n'existe même pour le centre : le personnage est coincé.
  - **Les 4 sont dans la poche derrière la plante :** `(353, 30)`, `(367, 28)`, `(350, 33)` et `(348, 47)`.
  - Après la correction : **0**, sur 3 059 positions.
- **Visuel.** Voir ci-dessous.

## Correction

`Content/Base/levels/first_night.json`, plante : `"position": [11, 1]` devient `"position": [10.625, 0.625]`.
Un commentaire indique la raison.

- **Calcul.**
  - Boîte de collision avant : x 358,4–377,6, y 38,4–57,6, soit 18,4 unités des bandes (x 340, y 20).
  - Décalage de 12 unités, la largeur de la marge libérée par les murs fins, sur chaque axe.
  - Boîte après : x 346,4–365,6, y 26,4–45,6, soit 6,4 unités de chaque bande, l'écart d'origine.
  - Le sprite visible reste à 1,5 unité des bandes, sans les toucher.
- **Effets.**
  - La plante bloque la même tuile de sol (11, 1) pour la grille de chemins.
  - Les voisines de cette tuile restent praticables.
  - Elle ne bloque ni les tirs ni la vue, comme avant.
  - Aucun ennemi, objet, porte, zone, objectif ni déclencheur ne change.
- **Documentation.** `docs/levels.md` disait de rapprocher un meuble « d'une demi-tuile » (16 unités). La
  marge libérée est de 12 unités (0,375 tuile). La phrase est corrigée et précise que le calcul se fait
  meuble par meuble.

## Avant / après

![Angle nord-ouest de la salle au tapis : murs pleins d'origine, murs fins actuels, correction](plante_angle.png)

*Le vrai jeu, même cadrage pour les trois images : murs pleins d'origine, puis murs fins sur `main`, puis
la correction. La plante retrouve sa place dans l'angle.*

- **Méthode reproductible.**
  - Le jeu est lancé sur une copie du contenu, hors dépôt (`--content`). Le départ du joueur y est placé
    en (13, 3) et les ennemis sont retirés : la caméra cadre ainsi l'angle.
  - Le mod `calibration_measure` coupe le grain et la vignette.
  - Capture à l'image 700, après la disparition du message d'introduction.
  - Pour les murs pleins, la copie retire `thickness` des tuiles de mur.

![Test de fumée de la CI, first_night : à gauche main, à droite la correction](plante_en_jeu.png)

*Le test de fumée de la CI (pilote automatique, effets du jeu actifs) : la seule différence avec `main`
dans `first_night` est la plante, sur une zone de 88 × 90 pixels.*

## Arbitrage demandé : empreinte des profils thermiques

- **Le constat.**
  - `noct` et `signal` chargent tous les niveaux du pack action, et `ThermalProfileTests` les compare à la
    référence `2285c08`. Toute correction de `first_night` change donc cette empreinte.
  - Pourtant, aucun des deux profils ne **propose** `first_night` dans ses menus :
    - `noct` : campagne `installation`, niveau supplémentaire `noct_demo` ;
    - `signal` : campagne `outpost` et `tunnels`, niveaux supplémentaires `arena` et `demo`, hérités.
  - Le niveau reste **lançable en ligne de commande** : `--level` accepte tout niveau valide, même absent
    des menus (`GameHost.CreateFirstScreen`). Dans cette combinaison de développement
    (`--profile noct --level first_night`), la plante peut chevaucher de 5,6 unités les murs pleins de ces
    profils. C'est sans effet sur leur campagne et leurs menus.
- **Option A (préparée dans cette PR).**
  - `ThermalProfileTests` déclare l'objet déplacé (`MovedActionProps` : `first_night`, la plante, position
    d'avant `(11, 1)`, position approuvée `(10.625, 0.625)`).
  - Tant que ce niveau n'est proposé dans aucun profil thermique (ni campagne, ni niveaux
    supplémentaires), ce qu'un test vérifie, la comparaison procède en deux temps :
    - elle vérifie d'abord que la plante est exactement à sa position approuvée : une nouvelle dérive ne
      passerait pas inaperçue ;
    - puis elle la remet à sa place d'avant et exige que tout le reste du niveau soit identique, octet pour
      octet, à la référence. Le test passe.
  - Leurs fichiers ne sont pas modifiés, et leurs menus et leur campagne non plus.
  - **Arbitrage rendu :** option A, lors de la revue d'orchestration du 30 novembre 2026.
- **Option B.** Garder l'empreinte strictement inchangée, c'est-à-dire ne pas toucher au niveau. Le défaut
  reste, et cette PR se réduit à l'audit.

## Tests

- **`FirstNightLayoutTests`, 3 tests :**
  - la plante est à 6,4 unités des deux bandes, comme des murs pleins d'origine. Elle bloque la même
    tuile de sol, et ses voisines restent praticables ;
  - **aucun corps n'est coincé derrière la plante.**
    - Le joueur est poussé dans 16 directions depuis les tuiles proches de l'angle.
    - Où qu'il s'arrête, il ne chevauche ni mur ni plante.
    - Dans une tuile bloquée, il a toujours une sortie praticable pour le corps.
  - **le niveau se joue comme avant :**
    - un chemin de la taille d'un corps existe du départ vers chaque ennemi, chaque arme et la voiture
      (sortie), ainsi qu'entre les points de patrouille ;
    - personne ne commence dans un mur ou un meuble ;
    - seule la plante a bougé parmi les 6 meubles, et les nombres d'ennemis, d'armes, de portes et
      d'objectifs sont inchangés.

  Ce sont des chemins de grille (A* avec sortie de départ testée au rayon du corps), pas une simulation
  du volume complet. Le corps est vérifié par le test physique précédent.
- **Avant / après.** Sur `main`, les 3 tests échouent :
  - la plante est à 18,4 unités des murs ;
  - un corps est coincé en `(350, 30)` ;
  - la liste des meubles diffère, mais les chemins existaient déjà.

  Avec la correction, ils passent.
- **`ThermalProfileTests` :** option A, avec la position approuvée verrouillée, plus un test qui vérifie
  que les profils thermiques ne proposent pas `first_night` dans leurs menus. Il reste lançable par
  `--level`.
- **Non-régression.**
  - Suite complète en Release : **385 tests passent**, sans avertissement. Elle comprend le balayage
    d'IA-01 sur `first_night` et les tests de score, de portes et d'étalonnage.
  - Simulation de `first_night` comparée à `main` : état complet de tous les acteurs, chaque seconde
    pendant 60 s, joueur immobile puis joueur qui marche et frappe. **Les 2 traces sont identiques octet
    pour octet.**
  - Test de fumée de la CI rejoué localement : les 6 lancements réussissent.
    - `warehouse` et `offices` sont identiques au pixel près à `main`.
    - `first_night` ne diffère que par la plante.
    - Mission Noct : même résultat.

## Limites

- **Le jugement « candidat / intentionnel » reste un jugement.** Il est fondé sur la position d'origine
  contre des murs pleins et sur la géométrie. Les tables et les caisses au milieu des pièces ne sont pas
  touchées.
- **Le cadrage des captures repose sur une copie du contenu** dont seul le départ du joueur change. Le
  niveau livré n'a pas d'autre différence que la plante.
- **Les autres niveaux** (`demo`, `warehouse`, `offices`, `arena`) sont hors périmètre et ne sont pas
  audités ici. Pendant IA-01, des recoins analogues ont été relevés dans `demo`, `warehouse` et `offices`.

## Vérification manuelle sur macOS

```bash
dotnet build TopDown.slnx -c Release
```

```bash
dotnet src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll --profile action --level first_night
```

1. Depuis le départ, passer la porte de droite vers le hall, puis la porte du haut du hall vers la salle
   au tapis (garde armé).
2. Regarder l'angle haut gauche de la salle : **la plante touche presque les deux murs**. Sur `main`, elle
   flotte à environ 13 unités visibles de chaque mur, soit deux tiers d'une largeur de personnage.
3. Marcher dans l'angle, contre la plante, dans plusieurs directions : **on ne peut pas se glisser
   derrière elle**.
4. Le reste du niveau est inchangé : ennemis, portes, armes, objectifs, voiture de sortie.

Pas besoin de `--mods` pour cette vérification.
