# IA-01 — Navigation des ennemis près des murs fins

Ticket : mengpo1/pain#5. Base : `main` 516db2b. Profils : action (murs fins de 8 unités), `noct` et
`signal` (tuiles pleines).

## En bref

- **Défaut démontré.**
  - Un ennemi plaqué contre un mur fin peut rester immobile indéfiniment contre ce mur.
  - Un ennemi peut aussi attendre derrière une vitre, alors que le joueur est atteignable par l'ouverture.
  - Dans un angle de pièce, un ennemi peut ne trouver aucun chemin.
  - Reproduit sur des scènes de test et sur `first_night`.
- **Correction ciblée dans `Pathfinder`.** Pas de navmesh, pas de nouvelle dépendance, pas de changement
  de `IsWalkableTile`. Les chemins entre deux tuiles praticables sont strictement identiques.
- **Aucun contenu de jeu modifié.**
  - Aucune donnée de jeu ni aucun réglage ne change : vitesses, cadences, portes, caméra, animations,
    packs.
  - L'instantané des profils thermiques est identique.
  - Seule une scène de vérification est ajoutée : mod de développement `navigation`, dans
    `tools/CalibrationScenes`.

## Cause

- **Le personnage est dans la tuile du mur.**
  - Un mur fin est une bande de 8 unités au milieu de sa tuile, avec 12 unités libres de chaque côté.
  - Un personnage a un rayon de 10. Plaqué contre la bande, son centre est donc 2 unités **dans** la
    tuile du mur.
- **La grille du pathfinder ne voit que la tuile.**
  - Le pathfinder (A* sur les centres des tuiles) marque cette tuile comme bloquée.
  - Or elle touche les **deux** côtés de la bande.
- **Au départ.**
  - L'A* partait de la tuile bloquée vers toutes ses voisines, y compris celles de l'autre côté de la
    bande.
  - Le premier point de passage pouvait donc être derrière le mur. L'ennemi poussait contre la bande et
    ne bougeait plus : recalculer donnait le même chemin.
  - Dans un angle, les seules sorties sont en diagonale. Or la règle « pas de diagonale si une
    orthogonale est bloquée » les refusait : aucun chemin.
- **À l'arrivée.**
  - Une cible dans une tuile bloquée était remplacée par la tuile praticable la plus proche du
    *départ*, sans regarder de quel côté de la bande se trouve la cible.
  - L'ennemi allait du mauvais côté, ou restait derrière la vitre en face du joueur.
- **Même mécanisme ailleurs.**
  - Il joue aussi à côté d'un meuble (tuile touchée par un meuble) et devant une porte verrouillée.
  - C'est le cas dans tous les profils, y compris `noct` et `signal`, mais beaucoup plus rarement.
  - Avant les murs fins, un personnage ne se trouvait jamais dans une tuile de mur.

Ce qui n'est **pas** en cause :

- **Pas d'oscillation.** Au plus un demi-tour par poursuite, avant comme après : le défaut est un
  blocage.
- **Les détours en bout de mur** font au plus une tuile et sont lissés par le raccourci en ligne droite.
- **Les meubles placés à 12 unités d'un mur** laissent un passage trop étroit pour un corps (20 unités).
  La grille le refusait déjà, à juste titre.

## Mesures avant / après

### Poursuites simulées

- **Conditions.** Le joueur ne bouge pas, et le voyou (`thug`) est alerté.
- **Mesure.** Temps jusqu'à ce que le voyou soit à portée d'arme.
- **Témoin.** Le même cas, avec le personnage plaqué une tuile plus loin du mur.

| Situation | Avant (`main`) | Après | Témoin |
|---|---|---|---|
| Ennemi plaqué contre une vitre, joueur de l'autre côté | jamais (0 unité parcourue en 6 s) | 1,26 s | 1,26 s |
| Joueur plaqué contre un mur, ennemi au-delà du bout du mur | jamais (passe de l'autre côté) | 0,72 s | 0,71 s |
| Les deux plaqués contre le même mur, du même côté | jamais (0 unité) | 0,53 s | — |
| Ennemi dans un angle de pièce | aucun chemin | 0,83 s | 0,77 s |
| Ennemi plaqué à côté d'une porte, joueur dans l'autre pièce | jamais (0 unité) | 0,57 s | 0,59 s |
| Ennemi plaqué contre le mur d'un couloir | jamais (0 unité) | 0,77 s | 0,77 s |
| `first_night` : ennemi plaqué contre la vitre (20, 10) côté ouest | jamais (0 unité) | 1,48 s | 1,48 s |
| `first_night` : joueur plaqué contre la même vitre côté est | jamais (attend derrière la vitre) | 1,74 s | 1,68 s |
| `first_night` : ennemi dans l'angle (10, 7) de la salle du milieu | jamais (0 unité) | 2,35 s | 2,23 s |
| Scène `nav_window` (sans alerte : il voit le joueur) | jamais (reste derrière la vitre) | 1,81 s | — |

### Balayage des niveaux livrés

- **Positions testées.** Toutes les places où un personnage tient dans une tuile bloquée, échantillonnées
  tous les 3 unités, sans toucher aucun mur, meuble ou porte.
- **Points de référence.** Le départ du joueur et les ennemis du niveau, jusqu'à 10.
- **Deux recherches par paire** : depuis la place et vers la place.
- **Ce qui est compté :**
  - *Départ traversant* : le premier tronçon du chemin coupe un obstacle.
  - *Sans chemin* : aucun chemin trouvé, alors que la place est reliée.
  - *Mauvais côté* : le chemin s'arrête là où la cible est cachée par un obstacle.

| Profil / niveau | Places | Recherches | Départ traversant (avant → après) | Sans chemin | Mauvais côté |
|---|---|---|---|---|---|
| action / `first_night` | 2 839 | 45 424 | 6 396 → 0 | 136 → 0 | 6 691 → 0 |
| action / `demo` | 8 089 | 145 602 | 8 589 → 0 | 1 629 → 0 | 11 884 → 0 |
| action / `offices` | 3 556 | 71 120 | 9 849 → 0 | 100 → 0 | 10 370 → 0 |
| action / `warehouse` | 3 520 | 70 400 | 9 082 → 0 | 150 → 0 | 9 303 → 0 |
| action / `arena` | 1 811 | 18 110 | 1 638 → 0 | 55 → 0 | 1 817 → 0 |
| noct / `installation` | 4 017 | 40 170 | 0 → 0 | 75 → 0 | 1 112 → 0 |
| noct / `noct_demo` | 3 063 | 36 756 | 34 → 0 | 36 → 0 | 776 → 0 |
| signal / `outpost` | 20 | 320 | 80 → 0 | 0 → 0 | 70 → 0 |
| signal / `tunnels` | 0 | 0 | — | — | — |

Dans `noct` et `signal`, les places concernées sont à côté des meubles et devant les portes verrouillées.

## Correction

Fichiers : `src/TopDown.Core/Ai/Pathfinder.cs`, plus une ligne dans `World/GameWorld.cs` et une dans
`Ai/EnemyBrain.cs`.

- **Le test de géométrie.**
  - Le pathfinder reçoit le test de déplacement en ligne droite du monde : `Physics.CanWalkStraight`.
  - C'est la géométrie déjà utilisée pour les collisions : `TileMap.Solids`, meubles, portes
    verrouillées.
- **Départ dans une tuile bloquée.**
  - La recherche n'en sort que vers les voisines praticables atteintes en ligne droite, d'abord avec la
    taille du marcheur, sinon avec son seul centre.
  - Si aucune ne l'est : pas de chemin, plutôt qu'un chemin à travers l'obstacle (revue R1).
  - Ce test remplace la règle des diagonales pour cette seule tuile : c'est ce qui permet de sortir d'un
    angle.
- **Arrivée dans une tuile bloquée.**
  - Le chemin finit sur une voisine praticable atteinte en ligne droite depuis la cible, puis va jusqu'à
    la cible exacte.
  - Parmi ces voisines, il prend la moins coûteuse **à atteindre** : la recherche les vise toutes à la
    fois (revue R2).
  - Si aucune ne l'est, rien ne change : anneau le plus proche, sans la cible exacte.
- **Taille du marcheur.** `EnemyBrain.Repath` transmet le rayon de l'ennemi.
- **Ce qui ne change pas.**
  - Départ et arrivée dans des tuiles praticables : chemins identiques, vérifié sur les trois profils.
  - `IsWalkableTile` : la tuile d'un mur fin reste bloquée, puisque son centre peut être plein.
  - Le pas fixe à 120 Hz, le déterminisme (aucun aléa) et les replis existants.
- **Coût.**
  - Au plus 16 tests en ligne droite par recherche, seulement depuis ou vers une tuile bloquée.
  - Mesuré : une recherche depuis une tuile bloquée prend de 25 à 80 µs, avant comme après. Mesures
    bruitées.
  - Une recherche a lieu au plus toutes les 0,45 s par ennemi, pour un pas de 8,3 ms.

## Tests

### Nouveaux tests

`tests/TopDown.Tests/ThinWallNavigationTests.cs`, 32 tests :

- **Chemins :**
  - départ plaqué contre un mur, des deux côtés ;
  - cible plaquée contre un mur, depuis 4 endroits (même côté, autre côté, bout du mur, plaqué au même
    mur) ;
  - sortie d'un angle ;
  - passage par l'embrasure à côté d'une porte ;
  - une porte verrouillée n'est pas une sortie, ni depuis le mur à côté, ni depuis l'embrasure devant
    elle ;
  - un bureau à 12 unités du mur ne laisse pas de passage. Ce test passait déjà avant : il vérifie que
    l'espace trop étroit reste refusé ;
  - revue R1 : un départ sans aucune sortie en ligne droite n'a pas de chemin ; un départ coincé dont
    seul le centre voit une sortie en sort vraiment ;
  - revue R2 : une cible entre deux voisines, dont une en cul-de-sac, est atteinte par l'autre.
- **Poursuites**, avec à chaque pas : pas de point de passage visé à travers un obstacle, au plus un
  demi-tour :
  - deux personnages plaqués contre le même mur (`thug` et `brawler`) ;
  - ennemi contre une vitre ;
  - trois situations dans `first_night` ;
  - la scène `nav_window`.
- **Tous les profils** (`first_night`, `demo`, `installation`, `noct_demo`, `outpost`, `tunnels`) :
  - balayage des tuiles bloquées : pas de départ traversant, pas d'arrivée du mauvais côté, un chemin dès
    que la place est reliée ;
  - chemins identiques à ceux de la grille seule entre tuiles praticables.

### Avant / après

- **Sur `main`, 20 des 28 tests de chemins et de poursuites échouent.**
  - Copie des tests sans l'argument de rayon, qui n'existe pas encore.
  - Les 8 qui passent déjà : les 6 tests « chemins identiques », le bureau, et le balayage de `tunnels`
    (aucune place concernée).
- **Sur le HEAD précédent de la PR (`dc96462`), les tests R1 « sans sortie » et R2 échouent.**
- **Après, les 32 passent.**

### Non-régression

- **Suite complète en Release : 358 tests.**
  - Elle comprend les anciens tests d'IA, de groupes, de portes et de murs fins, l'étalonnage, et
    l'instantané des profils thermiques.
  - Compilation sans avertissement (avertissements traités comme erreurs).
- **Test de fumée de la CI**, lancé localement sous Linux (Xvfb) :
  - les 6 lancements réussissent ;
  - captures du profil action identiques au pixel près à celles de `main` ;
  - captures thermiques : seul le grain diffère, et il diffère aussi entre deux lancements de `main` ;
  - la mission Noct jouée par le pilote automatique donne le même résultat avant et après :
    « EXTRACTION RÉUSSIE », 5 éliminations, 01:09.

## Limites

- **Le balayage échantillonne.** Il prend une place tous les 3 unités (8 dans le test automatique), pas
  toutes.
- **Un couloir plus étroit qu'une tuile n'existe pas pour la grille.**
  - Exemple : une fente entre un mur et un banc. Un personnage qui s'y trouve n'a pas de chemin, même si
    elle s'ouvre plus loin.
  - Il ne pousse plus contre le mur, mais il reste où il est tant que sa cible n'est pas en ligne droite.
  - Un petit meuble à cheval sur quatre tuiles crée aussi de tels îlots. C'est le cas de 95 positions
    plaquées dans `demo`, déjà sans chemin sur `main`.
- **L'arrivée ignore la taille de l'ennemi.**
  - Elle choisit le côté avec le seul centre de la cible.
  - Un ennemi plus large que la cible (brute, rayon 14) s'arrête contre le mur, à quelques unités d'elle.
    La portée de son arme est mesurée depuis là.
- **Deux personnages plaqués contre le même mur font un petit écart.**
  - `Physics.CanWalkStraight` compte un contact exact comme bloquant. Deux personnages plaqués contre le
    même mur ne vont donc pas l'un vers l'autre en ligne droite.
  - Le chemin s'écarte d'environ 18 unités puis revient.
  - Ce n'est pas un défaut démontré en jeu, et ce n'est pas modifié.
- **La grille reste celle des centres de tuiles.** Les détours d'au plus une tuile en bout de mur sont
  inchangés.
- **Changement de comportement dans `noct` et `signal`.** Voir « Revue d'orchestration », R3 : quelques
  blocages corrigés à côté des meubles, aucune régression mesurée, et un arbitrage à rendre.
- **macOS.**
  - Les essais ont été faits sous Linux, dans un conteneur.
  - La CI macOS se lance avec l'étiquette `macos`.
  - La vérification manuelle ci-dessous reste à faire sur macOS.

## Revue d'orchestration (R1 à R3)

### R1 — Départ bloqué sans sortie praticable pour le corps

- **Mesure sur positions réelles.**
  - Le joueur est poussé par la vraie physique dans 16 directions, depuis chaque tuile praticable des
    9 niveaux livrés.
  - Sur environ 18 000 positions dans une tuile bloquée, plus de 99 % ont une sortie praticable avec le
    rayon du corps.
  - Les autres sont de deux sortes :
    - *aucune sortie*, même pour le centre : recoins entre un meuble et un mur, 95 dans `demo` ;
    - *centre seul* : corps coincé dans un écart de 18,4 unités entre un meuble et une bande, plus étroit
      qu'un corps, dans `warehouse`, `offices` et `installation`.
- **Défaut confirmé.** Le repli « toutes les voisines » de la version précédente livrait parfois un
  premier tronçon à travers un obstacle :

  | Niveau | Premiers tronçons traversant un obstacle |
  |---|---|
  | `demo` | 25 |
  | `warehouse` | 2 |
  | `offices` | 1 |
  | `first_night` | 1 |

- **Trois politiques comparées**, avec un voyou placé sur chaque position spéciale (sorti de sa tuile en
  3 s ou non) :

  | Repli | Premiers tronçons traversant un obstacle | Sorties effectives (demo / offices / warehouse / installation / first_night) |
  |---|---|---|
  | précédent : rayon, centre, puis toutes les voisines | 29 | 9 / 4 / 4 / 3 / 2 |
  | rayon seul, sinon pas de chemin | 0 | 6 / 0 / 0 / 0 / 0 |
  | **retenu : rayon, puis centre, sinon pas de chemin** | **0** | **9 / 4 / 4 / 3 / 2** |

- **Correction.** Plus de repli « toutes les voisines » quand le test en ligne droite est disponible.
  Sans fonction géométrique, le comportement historique reste inchangé.
- **Le repli sur le centre est justifié par le déplacement effectif.**
  - Chaque chemin « centre seul » mène à une sortie réelle.
  - Supprimer ce repli ferait perdre ces sorties : le corps glisse le long du coin du meuble.
- **Tests :**
  - `A_start_with_no_straight_exit_gets_no_path_rather_than_one_through_a_wall` : fente de 22 unités
    entre un mur et un banc. Aucune sortie en ligne droite, ni pour le corps ni pour le centre : pas de
    chemin, et le voyou ne vise jamais la bande. Échoue sur `dc96462` et sur `main`.
  - `A_squeezed_start_leaves_the_way_its_centre_sees_and_gets_out` : le coincement de `warehouse`
    reconstruit à l'identique.
    - La physique y maintient le corps.
    - Aucune sortie pour le corps, une seule pour le centre.
    - Le voyou en sort et atteint sa cible en moins de 1 s, sans viser à travers un obstacle.

### R2 — Une seule voisine d'arrivée choisie trop tôt

- **Reproduit.**
  - Le joueur est sous une petite caisse, dans un couloir. Les deux tuiles du couloir de part et d'autre
    sont de son côté. La gauche est un cul-de-sac pour la grille.
  - Le chasseur, dans la pièce du dessous, est plus près de la gauche à vol d'oiseau.
  - L'ancien choix « la plus proche du départ » visait la gauche : aucun chemin.
  - C'était déjà le cas sur `main`.
- **Correction.**
  - La recherche vise toutes les voisines du bon côté à la fois. L'estimation reste admissible : distance
    à la tuile de la cible, moins une diagonale.
  - Elle s'arrête sur la première atteinte, donc la moins coûteuse.
  - Une seule recherche, pas de nouvelle structure.
  - Sans voisine atteinte en ligne droite : repli historique inchangé.
- **Test.** `A_target_beside_two_open_tiles_is_reached_through_the_one_that_leads_there`. Il vérifie :
  - que la cible tient physiquement à cet endroit ;
  - que la voisine gauche est inaccessible sur la grille et la droite accessible ;
  - que le chemin passe par la droite ;
  - que le voyou atteint la cible en moins de 4 s.

  Il échoue sur `dc96462` et sur `main`.

### R3 — Profils thermiques : ce qui change, et l'arbitrage

- **Inchangé.**
  - Données et réglages : instantané thermique identique.
  - Chemins entre deux tuiles praticables : test sur les 4 niveaux thermiques.
  - Mission Noct jouée par le pilote automatique : même résultat.
- **Seul cas modifié.** Départ ou arrivée dans une tuile bloquée par un **meuble** ou une **porte
  verrouillée**. Les murs y sont pleins : un corps n'est jamais dans leur tuile.
- **Mesure en jeu.**
  - Le joueur est poussé par la physique contre chaque meuble et chaque porte verrouillée.
  - Deux poursuites par position, l'ancien pathfinder contre le nouveau :
    - une créature qui part du point de départ du joueur et va vers la position ;
    - une créature placée sur la position, qui va vers le point de départ du joueur.

  | Niveau (créature) | Positions plaquées | Cas simulés | Identiques | Améliorés | Régressions |
  |---|---|---|---|---|---|
  | `noct_demo` (scavenger) | 322, meubles | 104 | 102 | 2 (atteint en 4,5 et 5,1 s au lieu de jamais) | 0 |
  | `installation` (scavenger) | 421, meubles | 130 | 127 | 3 (atteint en 1,45 à 4,68 s au lieu de jamais) | 0 |
  | `outpost` (husk) | 8, porte verrouillée | 12 | 12 | 0 | 0 |
  | `tunnels` | 0 | — | — | — | — |

  Quand les deux versions atteignent la cible, l'écart moyen est de 0,005 à 0,015 s.
- **Options.**
  - **A — garder la correction générique** (état actuel de la PR, recommandé).
    - Elle corrige le même défaut partout où il existe, y compris à côté des meubles du pack action
      (tests R1, R2 et balayages).
    - Dans les profils thermiques, l'effet mesuré se limite à quelques blocages supprimés, sans régression
      mesurée.
  - **B — limiter la correction aux tuiles de murs fins.**
    - Il suffit d'une condition `TileMap.IsThin` sur la tuile de départ et sur celle d'arrivée.
    - Les profils thermiques n'ont pas de murs fins : leur IA redevient strictement identique, par
      construction.
    - En contrepartie, le défaut reste à côté des meubles et des portes verrouillées dans tous les profils.
      Le test R2 et une partie des balayages devraient être retirés ou réduits.
- **À vous de choisir.** La PR reste en A jusqu'à votre décision.

## Vérification manuelle sur macOS

```bash
dotnet build TopDown.slnx -c Release
```

```bash
dotnet src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll --profile action --mods tools/CalibrationScenes --mod navigation --level nav_window
```

1. **Scène `nav_window`** (mod de développement `navigation`).
   - **Départ.**
     - Le joueur est plaqué contre la face inférieure d'une vitre.
     - Le voyou, à mains nues, est plaqué contre la face supérieure, en face de lui.
     - La vitre part du mur de gauche et s'arrête au tiers droit de la pièce.
   - **Action.** Ne pas bouger.
   - **Attendu.** En moins de 2 s environ, le voyou court vers la droite, contourne le bout de la vitre et
     vient frapper le joueur par en dessous.
   - **Avant la correction** (`main` 516db2b). Le voyou recule d'une demi-tuile et reste derrière la
     vitre, face au joueur, sans fin.
2. **Niveau réel `first_night`**, facultatif.
   - **Action.**
     - Jouer en restant collé aux murs et à la vitre entre la salle du milieu et la pièce est
       (tuiles (20, 10) et (20, 11)).
     - Se faire voir à travers la vitre par un ennemi de l'autre pièce.
   - **Attendu.** L'ennemi passe par la porte (20, 14) pour venir au contact. Il ne reste pas derrière la
     vitre, et il ne pousse pas contre un mur.

![Scène nav_window dans le jeu : en haut main 516db2b, en bas avec la correction ; à gauche au début, à droite environ 2 s après](nav_window_avant_apres.png)

*En haut, `main` : le voyou reste derrière la vitre. En bas, avec la correction : il part vers la droite
(à gauche), contourne la vitre et met le joueur au sol (à droite). Captures du jeu sous Linux.*

Pour comparer avec l'avant, dans une copie séparée :

```bash
git worktree add ../pain-avant 516db2b
```

Puis compiler et lancer la même commande depuis `../pain-avant`, en donnant à `--mods` le chemin absolu de
`tools/CalibrationScenes` de cette branche : la scène n'existe pas sur `main`.

Le menu « Diagnostics » signale deux avertissements pour cette scène : le joueur et le voyou commencent
« dans une tuile solide (vitre) ». C'est voulu. Ils sont plaqués contre la vitre, donc dans la partie libre
de sa tuile, et le validateur ne raisonne qu'en tuiles entières.
