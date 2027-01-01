# LEVEL-04 — Tables de la rangée 11 d'`offices` et battants de porte

- **Mandat :** mengpo1/pain#21.
- **Étude :** mengpo1/pain#15, IA-02/E0, constat A12, décision D3 = A.
- **Base :** `main` `bdfffd0593d6b52e19259ca2750d394ad36bf53e`, vérifiée avant toute modification.
- **Branche :** `claude/level-04`. Code et contenu au commit `2265fe9`, rapport au commit suivant.
- **Données :** seul `Content/Base/levels/offices.json` change, sur six lignes.
- **Inchangés :** le moteur, l'IA, les portes, les autres niveaux, les mods et l'instantané thermique.

## En bref

- **Le piège, reproduit sur `bdfffd0` :**
  - Les portes du mur de la rangée 13, aux colonnes 14, 24 et 28, s'ouvrent juste sous des tables de la rangée 11.
  - Un ennemi qui monte pousse le battant en butée à −90°. Le bout du battant s'arrête à **16 unités** du bas de la
    table, soit 13 une fois retirée la demi-épaisseur du battant. C'est moins que le plus petit ennemi (le chien, 18).
  - L'ennemi qui veut repartir vers l'ouest ne peut ni contourner le battant, ni le faire céder.
- **Correction :** les six tables de la rangée 11 passent de y = 11 à **y = 10,5**. x, taille, rotation, sprite et
  toutes les autres propriétés sont inchangés.
  - Il reste **32 unités** entre le bout du battant et la table, soit 29 une fois retirée la demi-épaisseur.
  - C'est plus que la brute, l'ennemi le plus large (28).
- **T5, une alerte puis l'IA seule, 40 essais par rayon :**
  - sur `bdfffd0` : 13, 5 et 15 ennemis retenus entre battant et table (rayons 9, 10 et 14) ;
  - sur la branche : **0, 0 et 0**.
- **Portes rejouées :** (14, 13), (24, 13) et (28, 13), dans les deux sens, battant fermé ou dans chaque butée.
  - Sur `bdfffd0` : 18 cas retenus sur 54. Ce sont tous des montées, battant fermé ou déjà ouvert au nord.
  - Sur la branche : 54 arrivées sur 54.
- **Banc `offices`, 60 poursuites par rayon, mêmes paires avant et après :**
  - sur `bdfffd0` : 8, 6 et 4 poursuites retenues, et ce sont les seules qui n'arrivent pas ;
  - sur la branche : **60/60** aux trois rayons, aucune retenue.
- **Garde thermique :** six couples avant/après nominatifs, déclarés à côté des dérogations antérieures, qui sont
  conservées. L'instantané n'est pas régénéré. Chaque table décalée est détectée, dans les deux profils.
- **Le joueur lui-même** butait contre le battant à chacune des trois portes. Il passe désormais.
- **Suite complète :** 808/808 en Release, sans avertissement.
  - Sur `bdfffd0`, les mêmes tests donnent 79 échecs.
  - 11 mutations sur 11 sont détectées.
  - Le banc IA-02A est identique octet pour octet hors `offices`.

La référence historique d'E0 est mesurée sur `1181a45` avec le protocole hors dépôt de l'étude : 14/13/7 piégés sur
40 (rayons 9, 10, 14), puis 0/0/0 avec les tables remontées. Elle est citée comme référence, **pas comme résultat**
de la branche. Les chiffres ci-dessus viennent des tests et de la sonde de ce lot, joués sur `bdfffd0` et sur la
branche.

## Base et identification des six objets

- `git rev-parse origin/main` donne `bdfffd0593d6b52e19259ca2750d394ad36bf53e`, la base attendue par le mandat.
- **Les six objets, relevés avant modification.** Ce sont les meubles n° 12 à 17 du tableau `props` (numérotés à
  partir de 0), tous `prop.table` :

| N° | Position avant | Taille | Rotation | Autres propriétés | Porte sous la table |
|---|---|---|---|---|---|
| 12 | `[13.5, 11]` | `[2, 1]` | aucune (0) | aucune | (14, 13) |
| 13 | `[18.5, 11]` | `[2, 1]` | aucune (0) | aucune | — |
| 14 | `[23.5, 11]` | `[2, 1]` | aucune (0) | aucune | (24, 13) |
| 15 | `[28.5, 11]` | `[2, 1]` | aucune (0) | aucune | (28, 13) |
| 16 | `[33.5, 11]` | `[2, 1]` | aucune (0) | aucune | — |
| 17 | `[38.5, 11]` | `[2, 1]` | aucune (0) | aucune | (38, 13), verrouillée |

- **Concordance avec l'étude.** E0 propose de « remonter les 6 tables de la rangée 11 d'une demi-tuile, à
  y = 10,5 ». Elle nomme les trois qui surplombent les portes : (13.5, 11), (23.5, 11) et (28.5, 11). C'est exactement
  ce relevé : aucun écart, donc pas d'arrêt.
- **Autres tables, qui ne bougent pas :**
  - les 12 tables des rangées 3 et 7 de l'open space ;
  - les 2 tables des salles de réunion, en rangée 17.

## Correction

```diff
-      "position": [13.5, 11],
+      "position": [13.5, 10.5],
```

- La même ligne change pour x = 18,5, 23,5, 28,5, 33,5 et 38,5. C'est tout le diff de contenu.
- Aucun commentaire n'est ajouté au JSON : le mandat demande de déplacer seulement ces objets. La raison du
  déplacement est documentée dans `OfficesDoorTableTests`, dans la garde thermique et ici.

## Passage entre battant et table

- **Les charnières.** Elles sont au bord ouest de chaque baie : x = 13,5, 23,5 et 27,5, à y = 13.
- **Battant ouvert au nord.** En butée à −90°, son bout est à y = 12,0.
- **Le bas de la table** passe de y = 11,5 à 11,0.

| Porte | Bout du battant à −90° | Bout → table, avant | Bout → table, après | Moins la demi-épaisseur (3), avant → après |
|---|---|---|---|---|
| (14, 13) | (13.5, 12.0) | 16 | **32** | 13 → **29** |
| (24, 13) | (23.5, 12.0) | 16 | **32** | 13 → **29** |
| (28, 13) | (27.5, 12.0) | 16 | **32** | 13 → **29** |

- **Ennemis du pack d'action :** chien (diamètre 18), voyou (20), brute (28).
  - Avant, aucun ne passait.
  - Après, tous passent ; la brute garde 1 unité de marge.
- **Battant ouvert au sud :** aucun meuble à moins de 32 unités de son bout.

## Chevauchements, circulation, objectifs

- **Aucun nouveau chevauchement.** Aucune table déplacée ne touche :
  - un mur : la bande du mur de la rangée 13 est à 60 unités ;
  - un autre meuble : les tables de la rangée 7 sont à 80 unités, contre 96 avant ;
  - le balayage d'une porte, c'est-à-dire la longueur du battant plus sa demi-épaisseur depuis la charnière :
    marge d'au moins 29 unités ;
  - un acteur au départ, un point de patrouille, la mallette, une arme ou la zone de sortie.
- **Profils thermiques.** Avec les murs pleins de Noct et Signal, le mur de la rangée 13 occupe y = 12,5 à 13,5. La
  table, dont le bas est à 11,0, en reste à 48 unités : aucun chevauchement non plus quand le niveau est lancé par
  `--level`.
- **Grille de l'IA.**
  - Elle perd exactement les 12 tuiles de la rangée 10 que les tables couvrent désormais : x = 13, 14, 18, 19, 23,
    24, 28, 29, 33, 34, 38 et 39.
  - Aucune autre tuile ne change d'état.
  - Le couloir des rangées 8 et 9, entre la rangée 7 et les tables, reste libre sur deux tuiles de large.
- **Trajets depuis le départ du joueur, rayons 9, 10 et 14.**
  - Les 1 025 tuiles praticables restent toutes atteintes.
  - Sur 16 objectifs (sortie, mallette, chaque ennemi, chaque point de patrouille) :
    - 12 trajets sont inchangés ;
    - 4 s'allongent d'au plus 18,75 unités, au plus vers le voyou `open_2`.
  - 129 tuiles ont un trajet plus long, d'au plus 37,5 unités, à la tuile (20, 10) qui touche une table.
- **Le niveau en jeu.**
  - Pendant 60 s du vrai niveau, le voyou `open_2` patrouille d'un bout à l'autre de la rangée 9, entre (41, 9) et
    (11, 9).
  - Aucun ennemi ne chevauche un meuble solide.
- **Le joueur.** Il part de (x, 15), monte par chacune des trois portes (le battant va en butée au nord), puis marche
  vers l'ouest sous les tables.
  - Sur `bdfffd0`, il s'arrête contre le battant, en x ≈ 13,86, 23,86 et 27,86.
  - Sur la branche, il le dépasse.

## T5 : une alerte, puis l'IA seule

- **Protocole (`OfficesDoorTableTests.Trials`, graine fixe).**
  - 40 essais par rayon.
  - Départ : une tuile des salles de réunion, rangées 14 à 20, au sud du mur de la rangée 13.
  - Joueur immobile et invulnérable, en rangée 12, colonnes 10 à 33, au nord du mur, sous les tables.
  - Une seule alerte au départ (`AlertTo`), puis rien n'est forcé. 20 s par essai.
- **Ennemi retenu.** Il est resté à moins de 2 unités pendant 3 s, en contact (à 1 unité près) avec un battant ouvert
  à 80° ou plus **et** avec une table. Le contrôle se fait à chaque pas, pas seulement à la fin.

| Rayon (ennemi) | `bdfffd0` : arrivés / retenus / autres | Branche : arrivés / retenus / autres |
|---|---|---|
| 9 (chien) | 27 / **13** / 0 | 40 / **0** / 0 |
| 10 (voyou) | 34 / **5** / 1 | 39 / **0** / 1 |
| 14 (brute) | 15 / **15** / 10 | 30 / **0** / 10 |

- **Où les ennemis sont retenus sur `bdfffd0`.** Toujours aux trois portes : contre les battants de (13.5, 13),
  (23.5, 13) ou (27.5, 13), et contre les tables (13.5, 11), (23.5, 11) ou (28.5, 11). Ils sont retenus dès
  0,4 à 5 s.
- **Les 11 « autres ».** Ce sont les mêmes 11 cas, identiques sur `bdfffd0` et sur la branche.
  - L'ennemi part, s'éloigne de 8 à 15 tuiles, puis revient à son poste sans atteindre le joueur : il a perdu la cible
    après l'unique alerte.
  - Ce comportement ne dépend pas des tables. Il relève de la récupération des blocages et des recherches de
    `EnemyBrain` (IA-03/E0, non autorisé), pas de ce lot.
- **Référence E0, historique.** Sur `1181a45`, le protocole de l'étude donnait 14/13/7 piégés sur 40, puis 0/0/0 avec
  les tables remontées. Le protocole et la base diffèrent : ces chiffres ne se comparent pas un à un avec ceux du
  tableau.
- **Détail :** [`mesures/offices_summary_*.txt`](mesures/) et [`mesures/offices_detail_*.tsv`](mesures/), lignes
  `T5`.

## Portes rejouées, dans les deux sens et dans chaque état

- **Montée.** L'ennemi part de (x, 15), sous la porte, vers le joueur en (x − 3, 12) : il traverse vers le nord puis
  va vers l'ouest, sous les tables.
- **Descente.** Le trajet inverse : l'ennemi arrive de l'ouest sous les tables, puis descend.
- **États du battant.** Fermé, ouvert en butée au nord (−90°) ou ouvert en butée au sud (+90°).
- **Mesure.** Une alerte, puis l'IA seule, 20 s par cas.
- **Total.** 3 portes × 2 sens × 3 états × 3 rayons = 54 cas.

| Rayon | `bdfffd0` : arrivés / retenus | Branche : arrivés / retenus |
|---|---|---|
| 9 | 12 / 6 | 18 / 0 |
| 10 | 12 / 6 | 18 / 0 |
| 14 | 12 / 6 | 18 / 0 |

- **Les 18 cas retenus sur `bdfffd0`.** Ce sont toutes les montées avec le battant fermé ou déjà ouvert au nord, aux
  trois portes, pour les trois rayons. L'ennemi est retenu dès 0,4 à 0,8 s.
- **En descente**, l'ennemi venu de l'ouest pousse le battant ouvert au nord vers sa fermeture : le battant cède, et
  l'ennemi passe déjà sur `bdfffd0`.
- **Les témoins.** Le test `Witness_with_the_tables_back_the_replay_holds_the_enemy` remet les tables en y = 11 sur
  la branche et retrouve le piège aux trois portes. Il prouve que le détecteur n'est pas aveugle sur le nouveau
  contenu.

## Banc `offices`

- **Les paires.** 60 poursuites par rayon, avec la graine `1000 + r` et une distance d'au moins 96 unités, comme le
  banc IA-02A.
  - Les extrémités sont tirées parmi les tuiles praticables **avec les tables à l'une comme à l'autre rangée**.
  - Les 60 paires sont donc les mêmes sur `bdfffd0` et sur la branche.
- **Les deux modes.**
  - Navigation : l'ennemi est informé de la position du joueur à chaque pas, pendant 15 s.
  - Réel : rien n'est forcé, pour les paires en vue à moins de 300 unités.

| Rayon | Navigation, `bdfffd0` : arrivées / retenues / autres | Navigation, branche | Réel (paires en vue), `bdfffd0` → branche |
|---|---|---|---|
| 9 | 52 / **8** / 0 | **60** / 0 / 0 | 2/2 → 2/2 |
| 10 | 54 / **6** / 0 | **60** / 0 / 0 | 4/4 → 4/4 |
| 14 | 56 / **4** / 0 | **60** / 0 / 0 | 10/10 → 10/10 |

- **Banc IA-02A complet** (sonde `NavigationProbes.Bench`, inchangée) :
  - Sur `bdfffd0`, le fichier produit est identique octet pour octet à `docs/review/ia-02a/mesures/banc_ia02a.tsv`.
  - Sur la branche, les 1 621 lignes hors `offices` sont **identiques octet pour octet**.
  - Pour `offices`, en navigation, les arrivées passent de 51, 56 et 53 à **60, 60 et 60**. Ce banc tire ses paires
    parmi les tuiles praticables du niveau chargé, donc ses paires `offices` changent.
  - Fichiers : [`mesures/banc_ia02a_comparaison.txt`](mesures/banc_ia02a_comparaison.txt) et
    [`mesures/banc_ia02a_2265fe9.tsv`](mesures/banc_ia02a_2265fe9.tsv).
- **Trajet E0 d'`offices`**, (29, 15) → (27, 11), mis à part par IA-02A :
  - en navigation, l'ennemi est retenu sur `bdfffd0` et arrive en 0,51 s (chien) et 0,59 s (voyou) sur la branche ;
  - en mode réel, le mur cache le joueur et l'ennemi ne part pas, avant comme après. Ce n'est pas un piège.
  - Fichiers : [`mesures/e0_replay_*.txt`](mesures/).

## Garde thermique

- **Pourquoi une déclaration.** `offices` est chargé par Noct et Signal, qui ne le proposent pas. Son déplacement
  passe donc par la règle de LEVEL-01, LEVEL-02 et LEVEL-03B.
- **`ThermalProfileTests.MovedOfficesTables`** déclare exactement six couples nominatifs :
  `("offices", "prop.table", avant, après)`, de `(13.5, 11) → (13.5, 10.5)` à `(38.5, 11) → (38.5, 10.5)`.
- **La comparaison.** Chaque table est retrouvée par son sprite **et** sa position approuvée. Les huit objets déclarés
  d'`offices` (deux plantes de LEVEL-02 et ces six tables) sont alors remis à leur place d'avant. Tout le reste du
  niveau est comparé à la référence historique `2285c08`.
- **Les dérogations antérieures sont conservées telles quelles :**
  - `MovedActionProps` : 5 plantes ;
  - `MovedDemoProps` : 15 meubles ;
  - `DeclaredExtraLevels`.

  Les trois tableaux sont réunis par `AllMoves`.
- **L'instantané `tests/TopDown.Tests/Snapshots/thermal_profiles.json` n'est pas régénéré**, et il est absent du diff.
- **Falsifications.**
  - **Individuelles.** `The_guard_catches_any_of_the_6_offices_tables_shifted` : 6 tables × 2 profils.
    - Chaque table décalée de 0,05 tuile donne exactement l'écart
      `level:offices: 0 prop.table at its approved place (x, 10.5)`.
  - **Dans `The_guard_catches_any_other_change`**, × 2 profils :
    - une autre table d'`offices` déplacée ;
    - une table déplacée redimensionnée ;
    - une table ajoutée à une place approuvée.
- **Sur `bdfffd0`, la garde est rouge**, avec l'écart `0 prop.table at its approved place <13.5, 10.5>` : elle exige
  les six déplacements, pas seulement leur absence.

## Tests

- **Nouveau fichier `OfficesDoorTableTests`, 75 cas.**
  - `The_six_tables_of_row_11_stand_half_a_tile_higher_and_are_otherwise_unchanged` : les six tables, la taille, la
    rotation, les drapeaux et les 14 autres tables, sur 22 meubles.
  - `An_open_leaf_ends_32_units_below_its_table` : 3 portes, avec un témoin à 16 unités.
  - `No_moved_table_overlaps_anything`.
  - `Circulation_and_objectives_are_kept` : 3 rayons.
  - `The_patrol_between_the_tables_still_goes_end_to_end`.
  - `The_player_crosses_each_door_northward_and_turns_west_under_the_tables` : 3 portes.
  - `T5_one_alert_then_the_AI_alone_no_enemy_is_held_between_a_leaf_and_a_table` : 3 rayons × 40 essais.
  - `T5_each_door_under_a_table_lets_an_enemy_by_both_ways_in_every_state` : 54 cas.
  - `Witness_with_the_tables_back_the_replay_holds_the_enemy` : 3 portes.
  - `The_offices_bench_has_no_chase_held_by_a_leaf_and_a_table` : 3 rayons × 60 poursuites, aucune retenue, toutes
    arrivées.
- **`ThermalProfileTests`, 18 cas de plus.**
- **Sonde `Probes/OfficesDoorTableProbes`.**
  - Elle est inerte sans `PAIN_PROBE_OUT`.
  - Elle écrit chaque essai, chaque cas de porte et chaque poursuite du banc pour ce rapport.
  - Elle est déterministe : deux exécutions donnent des fichiers identiques, sur `bdfffd0` comme sur la branche.
  - Les résultats sont aussi identiques en rechargeant le contenu à chaque essai.
- **Rouge sur `bdfffd0`.** Les fichiers de test de la branche sont joués dans un arbre de travail à `bdfffd0` :
  **79 échecs sur 808** ([`mesures/rouge_bdfffd0.txt`](mesures/rouge_bdfffd0.txt)).
  - 34 tests LEVEL-04 échouent :
    - la disposition ;
    - les 32 unités ;
    - la circulation (les 12 tuiles de la rangée 10 sont encore praticables) ;
    - le joueur, arrêté contre le battant aux 3 portes ;
    - T5 sur les 3 rayons ;
    - 18 portes rejouées ;
    - le banc sur les 3 rayons.
  - 45 cas de la garde thermique échouent.
  - Les tests qui passent déjà sur `bdfffd0` sont attendus : les témoins, l'absence de chevauchement, la patrouille et
    les 36 cas de porte sans piège.
- **Vert sur la branche :** 808/808, avec une compilation Release sans avertissement
  ([`mesures/vert_2265fe9.txt`](mesures/vert_2265fe9.txt)).

## Mutations

Les mutations sont faites une à la fois sur la branche, puis le dépôt est restauré. Les détails sont dans
[`mesures/mutations.txt`](mesures/mutations.txt). **Les 11 sont détectées.**

| Mutation | Détectée par |
|---|---|
| Tables à y = 10,75 (24 unités) | T5 (brute), 6 portes rejouées, banc, disposition, garde |
| Table (23.5) laissée à y = 11 | T5 aux 3 rayons, 6 portes rejouées, banc, joueur à la porte (24, 13), garde |
| Table (28.5) décalée en x | disposition, 32 unités, garde |
| Table (13.5) à y = 10,4 | disposition, 32 unités, garde |
| Couple (33.5) retiré de la déclaration | garde (chargement et falsifications) |
| Table (38.5) de taille 2 × 0,9 | disposition, garde |
| Table (18.5) devenue `prop.desk` | disposition, garde |
| Table de la rangée 7 déplacée | disposition, garde |
| Table (33.5) tournée de 90° | disposition, garde |
| Détecteur : battant ouvert seulement au-delà de 100° | témoins |
| Détecteur : immobilité de 30 s au lieu de 3 s | témoins |

## Non-régression

- **Suite complète en Release :** 808 tests passent, dont IA-01, IA-02A, LEVEL-01 à 03B, SIGNAL-01B et l'instantané
  thermique.
- **Banc IA-02A :** identique octet pour octet hors `offices` (voir ci-dessus).
- **Test de fumée de la CI**, rejoué localement sous xvfb ([`mesures/fumee.txt`](mesures/fumee.txt)) :
  - 6 lancements sur 6 réussis sur `bdfffd0` comme sur la branche ;
  - `first_night`, `warehouse` et `installation` sont identiques au pixel près ;
  - `outpost` aussi, sauf un coin de 17 × 13 pixels qui varie déjà d'une exécution à l'autre du même binaire, sur
    `bdfffd0` comme sur la branche ;
  - `tunnels` diffère déjà entre deux exécutions du même binaire : il n'est pas comparable, et ce lot n'y touche pas ;
  - `offices` se reproduit au pixel près de chaque côté. Entre les deux, seule la position d'un ennemi venu de l'open
    space change en haut du cadre.

## Captures

![Battants et tables, main bdfffd0 et LEVEL-04](avant_apres_portes.png)

*Le vrai jeu, au même cadrage, à 3 s puis 6 s. Méthode :*

- *La copie de contenu est faite hors dépôt, avec `docs/review/ia-02a/scene.py`.*
- *Un voyou patrouille de (24, 15) vers (21, 12), et une brute de (28, 15) vers (25, 12). Tous deux traversent la
  porte vers le nord, puis vont vers l'ouest.*
- *Le joueur est en (21, 9). Un modificateur à dégâts nuls est ajouté à la seule copie de scène, pour que le joueur
  reste debout.*

*À gauche, sur `bdfffd0`, le voyou et la brute restent pris entre le battant et la table, à 3 s comme à 6 s. À droite,
avec les tables à y = 10,5, ils passent et atteignent le joueur.*

## Inventaire du diff

| Fichier | Nature | Lignes |
|---|---|---|
| `Content/Base/levels/offices.json` | 6 positions y : 11 → 10.5 | +6 −6 |
| `tests/TopDown.Tests/OfficesDoorTableTests.cs` | nouveau : disposition, passage, chevauchements, circulation, joueur, T5, portes, banc, témoins | +466 |
| `tests/TopDown.Tests/Probes/OfficesDoorTableProbes.cs` | nouvelle sonde inerte | +101 |
| `tests/TopDown.Tests/ThermalProfileTests.cs` | `MovedOfficesTables` (6 couples), `AllMoves`, falsifications | +52 −2 |
| `docs/review/level-04/` | ce rapport, la planche de captures, les mesures | nouveaux |

Rien d'autre ne change : moteur, IA, portes, autres niveaux, `Mods/`, instantané thermique et CI.

## Limites

- **Correction par les données.** Elle supprime le piège à ces trois portes, mais le moteur reste le même.
  - Une porte qui s'ouvrirait ailleurs à moins d'une largeur de corps d'un meuble recréerait ce piège.
  - Un correctif général (le battant qui cède, ou l'IA qui contourne) relèverait d'un lot moteur ou IA, non autorisé
    ici.
- **La brute passe avec 1 unité de marge** (29 contre 28).
  - C'est mesuré, avec 0 retenue en T5, aux portes et au banc.
  - Un ennemi plus large dans le pack d'action demanderait de revoir cet écart.
- **Les 11 essais T5 « autres »** sont des pertes de cible après l'unique alerte, identiques avant et après. Leur
  traitement relève d'IA-03/E0, non autorisé.
- **Plateformes.** Les chiffres de ce rapport sont mesurés sous Linux. Les tests n'imposent pas de comptes exacts :
  - en T5 et aux portes, ils exigent zéro retenue ;
  - aux portes et au banc, ils exigent aussi toutes les arrivées.

  Cela doit tenir sous Windows et macOS (CI).
- **Réserve documentaire d'IA-02A** (commentaire de `PropsBlockBody`) : elle ne relève pas de ce lot et n'est pas
  traitée ici.

## Vérification manuelle sur macOS

```bash
dotnet build TopDown.slnx -c Release
```

```bash
dotnet src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll --profile action --level offices
```

1. **Le joueur lui-même.**
   - Depuis le hall, entrer dans la salle de réunion est par la porte (28, 21).
   - Monter par la porte (24, 13) : le battant s'ouvre vers le nord.
   - Tourner aussitôt vers l'ouest, entre le battant et la table.
   - **Le personnage passe.** Sur `main`, il butait entre le bout du battant et la table. C'est le test
     `The_player_crosses_each_door_northward_and_turns_west_under_the_tables`.
   - Refaire la même chose à la porte (28, 13), puis à la porte (14, 13), depuis la salle ouest.
2. **Le niveau.**
   - Les six tables de la rangée la plus proche du mur sud de l'open space sont une demi-tuile plus haut.
   - Le couloir entre elles et la rangée du milieu reste large.
   - La mallette, à droite, se ramasse normalement. L'alarme déclenche la sécurité, et la sortie, en haut à gauche,
     termine le niveau.
3. **Les ennemis**, avec la scène des captures :

   ```bash
   python3 docs/review/ia-02a/scene.py . /tmp/level04-portes Content/Base/levels/offices.json 21 9 '[{"id":"t","definition":"thug","position":[24,15],"weaponId":"none","behavior":"patrol","patrol":[[24,15],[21,12]],"facingDegrees":270},{"id":"b","definition":"brute","position":[28,15],"behavior":"patrol","patrol":[[28,15],[25,12]],"facingDegrees":270}]'
   ```

   ```bash
   dotnet src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll --profile action --level offices --content /tmp/level04-portes/Content --mods /tmp/level04-portes/Mods
   ```

   - Le voyou et la brute montent par les portes (24, 13) et (28, 13), puis passent sous les tables vers l'ouest.
   - **Ils ne s'arrêtent pas contre le battant.** Sur `main`, ils y restaient.
   - Ils viennent ensuite au joueur. Rester immobile, ou s'éloigner pour les observer.
