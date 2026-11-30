# LEVEL-02 — Recoins de collision dans `warehouse` et `offices`

Ticket : mengpo1/pain#11. Base : `main` 12201e7. Seuls les JSON des deux niveaux changent. Le moteur, l'IA,
la physique, le combat et les graphismes ne changent pas.

## En bref

- **Reproduit sur `main`.** Les recoins relevés par IA-01 existent toujours.
  - Ils viennent tous de **quatre plantes posées dans des angles de pièces**, à 18,4 unités des deux bandes
    de mur. C'est un écart plus étroit qu'un personnage (20 unités).
  - C'est exactement le cas de la plante de `first_night` corrigée par LEVEL-01.
- **Problème d'IA, pas de physique.**
  - Le joueur peut toujours ressortir de ces recoins en marchant : aucun blocage physique.
  - Depuis 7 de ces positions, en revanche, l'A* n'a **aucun chemin**, et un ennemi qui y est poussé
    **reste immobile**.
- **Correction.** Chaque plante est rapprochée de 12 unités de ses deux murs, selon l'orientation de son
  angle. Elle retrouve l'écart de 6,4 unités qu'elle avait avec les murs pleins.
  - Après correction : **aucune** position sans sortie dans les deux niveaux.
  - Les caisses et les tables, posées au milieu des pièces, ne bougent pas.
- **Profils thermiques.** L'exception étroite de LEVEL-01 est étendue aux quatre plantes, chacune avec sa
  position d'avant et sa position approuvée. La référence `2285c08` n'est pas régénérée, et les mods ne
  sont pas modifiés.

## Reproduction (avant, `main` 12201e7)

- **Méthode.** C'est le balayage du corps entier d'IA-01 et de LEVEL-01 :
  - le joueur est poussé par la vraie physique dans 16 directions, pendant 0,33 s, depuis chaque tuile
    praticable du niveau ;
  - pour chaque position finale dans une tuile bloquée, on cherche une sortie praticable en ligne droite
    vers une case voisine (`Physics.CanWalkStraight`), d'abord avec le rayon du corps, puis avec ce
    rayon moins 0,5, puis avec le seul centre.
- **Deux mesures supplémentaires pour chaque position sans sortie pour le corps :**
  - **A\*.** Existe-t-il un chemin vers le départ du joueur (`FindPath` avec le rayon) ?
  - **Physique.**
    - Le joueur, placé là, marche dans 16 directions pendant 0,5 s : atteint-il une tuile praticable ?
    - Un voyou placé là, alerté, quitte-t-il sa tuile en 3 s ?

| Niveau | Positions dans une tuile bloquée | Sans sortie pour le corps | Sortie trouvée au rayon − 0,5 | Sortie seulement pour le centre | Aucune sortie, même pour le centre (A* sans chemin) |
|---|---|---|---|---|---|
| `warehouse` | 3 888 | 8 positions distinctes | 3 | 1 | 4 |
| `offices` | 3 822 | 7 positions distinctes | 2 | 2 | 3 |

| Plante (n° de meuble) | Angle | Positions | Exemple, A* sans chemin |
|---|---|---|---|
| `warehouse` n° 46, (39, 20) | pièce D, haut gauche | 4 | (1249,2 ; 637,9) et (1245,9 ; 641,2) |
| `warehouse` n° 47, (46, 20) | pièce D, haut droit | 4 | (1506,0 ; 638,0) et (1506,1 ; 641,2) |
| `offices` n° 20, (10, 1) | open space, haut gauche | 4 | (321,2 ; 29,9) et (317,9 ; 33,2) |
| `offices` n° 21, (42, 12) | open space, bas droit | 3 | (1378,0 ; 418,0) |

- **Toutes ces positions sont entre une plante et ses deux murs.** L'écart y est de 18,4 unités, contre
  6,4 avec les murs pleins.
- **Joueur :** il peut toujours en ressortir à pied.
- **Voyou :** il en sort chaque fois que l'A* trouve un chemin (8 positions). Il reste bloqué partout
  ailleurs (7 positions).
- **Aucune autre position n'a ce défaut.** Les 44 caisses de `warehouse`, en rangées au milieu du hall, et
  les 20 tables, au milieu des pièces, ne créent aucun recoin.
- **La sonde de reproduction** est conservée hors dépôt. Les tests `CornerPlantLayoutTests`, joués sur
  `main`, reproduisent les recoins de façon déterministe (voir « Tests »).

## Correction

| Niveau | Plante | Avant | Après | Murs rapprochés |
|---|---|---|---|---|
| `warehouse` | pièce D, haut gauche | `[39, 20]` | `[38.625, 19.625]` | gauche, haut |
| `warehouse` | pièce D, haut droit | `[46, 20]` | `[46.375, 19.625]` | droite, haut |
| `offices` | open space, haut gauche | `[10, 1]` | `[9.625, 0.625]` | gauche, haut |
| `offices` | open space, bas droit | `[42, 12]` | `[42.375, 12.375]` | droite, bas |

- **Calcul.** 12 unités (0,375 tuile), la largeur de la marge libérée par les murs fins, vers les deux
  murs de chaque angle.
  - La boîte de collision (19,2 unités) se retrouve à 6,4 unités de chaque bande, comme des murs pleins.
  - Le sprite visible (29 unités) reste à 1,5 unité des bandes, sans les toucher.
- **Effets.**
  - Chaque plante bloque la même tuile de sol pour la grille, et ses voisines restent praticables.
  - Les plantes ne bloquent ni les tirs ni la vue : aucune couverture ne change.
  - Les portes les plus proches sont à 3 ou 4 tuiles.
  - La plante bas droite d'`offices` s'éloigne de la mallette de l'objectif, à une tuile en diagonale.
  - Aucune patrouille ne passe par ces angles.
- **Rien d'autre ne change :** ni ennemis, ni armes, ni objets, ni portes, ni zones, ni objectifs, ni
  déclencheurs. Chaque plante porte un commentaire dans le JSON.

![Les quatre angles : murs pleins d'origine, main, correction](plantes_angles.png)

*Le vrai jeu, même cadrage dans chaque ligne. Méthode de LEVEL-01 : copie du contenu hors dépôt dont seuls
le départ du joueur et les ennemis changent, mod `calibration_measure`, capture à l'image 700. Pour les
murs pleins, `thickness` est retiré des tuiles de mur.*

## Profils thermiques

- **Héritage.** `noct` et `signal` chargent `warehouse` et `offices`, mais ne les **proposent** ni dans
  leur campagne ni dans leurs niveaux supplémentaires. Ces niveaux restent **lançables par `--level`**
  (`GameHost.CreateFirstScreen`). Dans cette combinaison de développement, avec les murs pleins de ces
  profils, les plantes déplacées peuvent chevaucher les murs de 5,6 unités.
- **Exception étendue.**
  - `ThermalProfileTests.MovedActionProps` déclare maintenant cinq objets : la plante de LEVEL-01 et les
    quatre de LEVEL-02, chacun avec sa position d'avant et sa position approuvée.
  - Comme `warehouse` et `offices` ont deux plantes chacun, chaque objet est retrouvé par son sprite
    **et** sa position approuvée. Une plante qui dériverait n'y est plus, et le test échoue.
  - Ensuite, les plantes sont remises à leur place d'avant (`try/finally`). Tout le reste du niveau doit
    être identique, octet pour octet, à la référence `2285c08`, et c'est le cas pour les deux niveaux.
  - `The_thermal_profiles_do_not_offer_the_adjusted_action_levels` couvre maintenant aussi `warehouse` et
    `offices`.

## Tests

- **`CornerPlantLayoutTests`, 10 tests :**
  - chaque plante est à 6,4 unités de ses deux bandes, comme des murs pleins, et bloque la même tuile ;
  - **aucun corps n'est coincé derrière une plante.**
    - Le joueur est poussé dans 16 directions depuis les tuiles proches de chaque angle.
    - Sans chevauchement de mur ni de meuble.
    - Toujours une sortie praticable pour le corps.
  - **les niveaux se jouent comme avant :**
    - des chemins de la taille d'un corps existent vers chaque ennemi, arme et objet (dont la mallette),
      et vers la zone de sortie ;
    - les tronçons de patrouille existent ;
    - personne ne commence dans un mur ou un meuble ;
    - le nombre de meubles et de plantes est inchangé.

  Ce sont des chemins de grille, avec un départ testé au rayon du corps. Le volume du corps est vérifié
  par le test physique.
- **Avant / après.**
  - Sur `main`, 8 des 10 tests échouent :
    - corps coincés en `(1246, 638)`, `(318, 30)` et `(1378, 418)` ;
    - au quatrième angle, corps comprimé dans le mur ;
    - plantes absentes de leur position approuvée.
  - Les deux tests de trajets passent déjà sur `main` : les trajets existaient.
  - Avec la correction, les 10 tests passent.
- **Sonde rejouée après correction :** 0 position sans sortie pour le corps dans les deux niveaux (3 908
  et 3 842 positions).
- **Non-régression.**
  - Suite complète en Release : **395 tests passent**, sans avertissement de compilation. Elle comprend
    IA-01, SCORE-01, LEVEL-01 et l'instantané thermique.
  - Simulation de `warehouse` et `offices` comparée à `main` : état complet de tous les acteurs, chaque
    seconde pendant 60 s, joueur immobile puis joueur qui marche et frappe. **Les 4 traces sont
    identiques octet pour octet.**
  - Test de fumée de la CI rejoué localement : les 6 lancements réussissent, et les captures des trois
    niveaux d'action sont identiques au pixel près à celles de `main`. Les plantes sont hors du cadre.

## Limites

- **Le joueur n'était jamais piégé.** Le défaut touchait l'IA : un ennemi poussé dans un recoin y restait
  sans chemin. Il y avait aussi l'aspect visuel des plantes qui flottent.
- **Le balayage échantillonne.** Il couvre 16 directions depuis chaque tuile praticable, pas toutes les
  trajectoires possibles.
- **`demo`** a des recoins d'un autre type, relevés par IA-01 : de petits meubles à cheval sur quatre
  tuiles. Ils sont hors périmètre et relèvent d'un lot distinct.

## Vérification manuelle sur macOS

```bash
dotnet build TopDown.slnx -c Release
```

```bash
dotnet src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll --profile action --level warehouse
```

```bash
dotnet src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll --profile action --level offices
```

1. **`warehouse`.**
   - Depuis le parking, traverser le hall jusqu'à la porte (42, 19) de la pièce D, en bas à droite.
   - Les plantes de ses deux angles hauts **touchent presque les murs**. Sur `main`, elles flottent à
     environ 13 unités visibles.
   - Pousser le personnage dans chaque angle : **impossible de passer derrière**.
2. **`offices`.**
   - Entrer dans l'open space par la porte (9, 5).
   - La plante de l'angle haut gauche, puis celle de l'angle bas droit, près de la mallette, **touchent
     presque les murs**.
   - Pousser le personnage contre elles : **impossible de passer derrière**. La mallette se ramasse
     normalement.
3. Le reste des niveaux est inchangé. Pas besoin de `--mods`.
