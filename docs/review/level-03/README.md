# LEVEL-03B — Les 15 meubles de `demo`, dans Action et dans Signal

Ticket : mengpo1/pain#14. Étude et arbitrages : mengpo1/pain#13 ([étude](etude.md)). Base : `main` 37ac6ce.
Branche : `claude/youthful-noether-typ76w`.

Unités : une tuile mesure 32 unités. Un corps a un diamètre de 20 unités (joueur, voyou, garde), 18 (chien)
ou 28 (brute).

## Décisions appliquées

- **D1 = A.** Les 15 déplacements de l'étude, dans `Content/Base/levels/demo.json` seulement. Pas de changement
  du pathfinder.
- **D2 = S1.** La correction vaut aussi pour le `demo` que Signal propose.
  - C'est un changement voulu du contenu de Signal.
  - Les mods ne sont pas touchés ; ils ne reçoivent aucune copie des meubles.
  - Noct charge `demo` sans le proposer : il hérite des positions, et ses menus ne changent pas.
- **D3.** La règle « contre la face du mur plein » est appliquée telle quelle. La baignoire et la benne ont une
  revue visuelle renforcée (voir plus bas). Pour la baignoire, la revue relève un défaut visuel : une alternative
  mesurée est **proposée, mais pas appliquée**.
- **D4.** Rien n'est changé dans le moteur. Les limites du pathfinder restent à mengpo1/pain#15.

## En bref

- **Diff strict.** 15 positions, soit 48 lignes de `demo.json` et rien d'autre dans les données. Le moteur,
  l'IA, la physique, le combat, les mods, la CI et l'instantané thermique ne changent pas.
- **Ennemis réels**, sans chemin ni alerte forcés :
  - voyou assis à la table de la cuisine : atteint le joueur depuis **0 case sur 48** sur `main`, **51 sur 57**
    avec la correction ;
  - voyou dans la niche entre le plan de travail et la cuisinière : **29 sur 54 → 61 sur 61** ;
  - voyou contre les chaises, qui glissait dans la niche : **jamais → 1,4 s**.
- **Poches.** Plus aucune autour des 15 meubles :
  - **mesure exhaustive :** chaque point d'une grille d'une unité où tient un corps, rayons 9, 10 et 14,
    Action et Signal ;
  - **mesure échantillonnée :** sur tout le niveau, aucun corps enfermé ; dans Signal, aucune poche bloquante,
    les classeurs n° 32-33 restant le cas non bloquant déjà présent sur `main`.
- **Porte de la salle de bains.** Sur `main`, la baignoire débordait dans la tuile devant la porte (21, 14), et
  l'A* faisait le tour par trois pièces (39,9 tuiles). Elle prend maintenant la porte (4,8 tuiles), comme les
  six autres. C'est un changement de comportement des ennemis, voulu par la géométrie corrigée.
- **Baignoire, défaut visuel relevé.** Poussée depuis les bureaux, la porte s'ouvre contre la baignoire et son
  battant la chevauche de 3 unités, sans effet sur le jeu. L'alternative B5 (contre le mur ouest) l'évite :
  elle est mesurée, **à arbitrer**.
- **Profils thermiques.**
  - Dérogation nominative `signal: level:demo`, bornée aux 15 couples avant/après.
  - Tout le reste est comparé à la référence `2285c08`, non régénérée.
  - 10 cas de falsification sont détectés par les nouveaux tests.
- **Suite complète : 454 tests passent**, contre 395 sur `main`.
  - Test de fumée local : 8 lancements réussis, dont `demo` en Action et en Signal.
  - `first_night`, `warehouse` et `offices` sont identiques au pixel près à `main`.

## Fichiers modifiés

| Fichier | Changement |
|---|---|
| `Content/Base/levels/demo.json` | positions des meubles n° 4, 6, 7, 8, 10, 11, 15, 16, 17, 18, 21, 22, 24, 34, 36 |
| `tests/TopDown.Tests/ThermalProfileTests.cs` | dérogation nominative pour Signal, règle « non proposé » appliquée à `demo` pour Noct, tests de garde |
| `tests/TopDown.Tests/DemoLayoutTests.cs` | nouveau : 48 cas |
| `docs/levels.md` | la règle de placement pour un niveau aussi chargé avec des murs pleins |
| `docs/review/level-03/` | ce rapport, l'[étude](etude.md), sa [sonde](sonde/README.md), non compilée, et les images |

Ne changent pas : `Mods/`, `tests/TopDown.Tests/Snapshots/thermal_profiles.json`, `src/`,
`.github/workflows/`, les autres niveaux.

## Positions

| N° | Meuble | Avant | Après | Écart au mur, fin / plein |
|---|---|---|---|---|
| 4 | plante, salon | (13.2, 1.8) | (14.1, 0.9) | 12 / 0, haut et droite |
| 6 | plan de travail | (18.6, 1.5) | (18.5, 0.9) | 12 / 0, haut ; ne touche plus la colonne 20 |
| 7 | cuisinière | (21.6, 1.5) | (21.6, 0.9) | 12 / 0 |
| 8 | réfrigérateur | (24.3, 1.6) | (25.1, 0.9) | 12 / 0, haut et droite |
| 10 | chaise | (19.6, 7.4) | (19.6, 7.25) | rangée 7 seulement ; 11,2 de la table |
| 11 | chaise | (21.4, 7.4) | (21.4, 7.25) | idem |
| 15 | comptoir du bar | (35, 1.5) | (35, 0.9) | 12 / 0 |
| 16 | borne d'arcade | (37.8, 6.4) | (38.1, 6.4) | 12 / 0 |
| 17 | borne d'arcade | (37.8, 7.6) | (38.1, 7.6) | 12 / 0 |
| 18 | plante, bar | (27.8, 8.4) | (26.9, 9.1) | 12 / 0, gauche et bas |
| 21 | plante, hall | (1.8, 11.8) | (0.9, 10.9) | 12 / 0 |
| 22 | plante, hall | (13.2, 11.8) | (14.1, 10.9) | 12 / 0 |
| 24 | baignoire | (19.4, 12.6) | (20, 12.5) | 12 / 0, droite ; rangées 12 et 13 seulement |
| 34 | plante, bureaux | (37.8, 16.6) | (38.1, 17.1) | 12 / 0, droite et bas |
| 36 | benne | (36.6, 19.6) | (37.55, 18.95) | 12 / 0, haut et droite |

## Garde-fou thermique

- **Ce qui est comparé.** `ThermalProfileTests` compare tout ce que `noct` et `signal` chargent à la référence
  `2285c08`, qui n'est pas régénérée.
- **Seules quatre entrées passent par des déplacements déclarés**, dans chaque profil : `level:demo`,
  `level:first_night`, `level:offices` et `level:warehouse`. Le test vérifie cette liste exacte ; toute autre
  entrée est comparée telle quelle.
- **Signal propose `demo`.**
  - Il a une **dérogation nominative** (`OfferedLevelDerogations = [("signal", "demo")]`), limitée aux 15 couples
    avant/après (`MovedDemoProps`).
  - Chaque meuble est retrouvé par son sprite **et** sa position approuvée, puis remis à sa place d'avant.
    Tout le niveau doit alors être identique à la référence.
- **Noct ne propose pas `demo`.** Il passe par la règle déjà admise des niveaux non proposés, avec les mêmes
  15 couples. Si Noct le proposait, la comparaison redeviendrait exacte et échouerait.
- **Invariant de LEVEL-01 et LEVEL-02 inchangé.**
  `The_thermal_profiles_do_not_offer_the_adjusted_action_levels` porte toujours sur `first_night`,
  `warehouse` et `offices`.
- **Nouveaux tests.**
  - `Only_the_demo_that_signal_offers_has_an_offered_level_derogation` : la dérogation, les 15 couples, et les
    menus inchangés de Signal (`outpost`, `tunnels` ; `arena`, `demo`) et de Noct (`installation` ;
    `noct_demo`).
  - `The_guard_catches_any_other_change`, 10 falsifications toutes détectées :
    - dans Signal : un meuble déplacé qui dérive de 0,05 tuile, un meuble ajouté, une taille changée (la
      baignoire), un autre meuble de `demo` déplacé (le billard), un meuble d'`arena`, d'`outpost` ou de
      `first_night` déplacé ;
    - dans Noct : une dérive, une taille, et `demo` devenu proposé.

## Tests permanents (`DemoLayoutTests`, 48 cas)

| Test | Ce qui est vérifié | Portée | Sur `main` 37ac6ce | Branche |
|---|---|---|---|---|
| `The_props_are_those_decided_for_every_profile` | les 38 meubles (sprite, position, taille, rotation), Action, Signal, Noct | exacte | échoue | passe |
| `The_moved_props_touch_the_full_wall_faces_and_no_prop_overlaps_a_wall` | aucun chevauchement de mur ; écart 12 (Action) et 0 (Signal) ; chaises en rangée 7, à 11,2 de la table | exacte | échoue | passe |
| `Around_the_moved_props_every_place_a_body_fits_has_a_way_out` | rayons 9, 10, 14, Action et Signal | **exhaustive**, grille d'une unité à 24 unités des 15 boîtes | échoue (6 cas) | passe |
| `No_body_is_shut_in_at_the_sampled_places` | poussées depuis chaque tuile, 16 directions, 0,33 s et 0,75 s ; aucun chevauchement près des meubles déplacés | **échantillon**, tout le niveau | échoue (6 cas) | passe |
| `A_thug_seated_at_the_kitchen_table_gets_up_and_comes` | voyou réel, batte, comportement `guard`, joueur en vue | 4 cases × 2 profils | ne bouge pas (0,0 unité) | moins de 2 s |
| `A_thug_in_the_niche_between_the_counter_and_the_stove_comes` | idem | 4 cases × 2 profils | ne bouge pas | moins de 2 s |
| `A_thug_beside_the_table_chairs_walks_round_to_the_far_corner` | idem, cas « c » de l'étude | 2 positions × 2 profils | glisse dans la niche | 1,4 s |
| `No_body_fits_behind_the_hall_plant_anymore` | 96 poussées vers l'angle de la scène filmée dans l'étude | échantillon | échoue | passe |
| `The_bathroom_is_crossed_inside_it_and_its_door_still_works` | chemins internes à la salle de bains, porte franchie dans les deux sens | exhaustive (toutes les paires) | échoue | passe |
| `Every_door_is_crossed_by_a_short_path` | les 7 portes, de deux tuiles avant à deux tuiles après | exacte | (21, 14) : 39,9 tuiles | 4,8 tuiles partout |
| `The_dumpster_leaves_the_street_open` | toutes les tuiles de la rue atteintes ; le joueur va dans l'angle sous la benne | exhaustive | échoue (angle fermé) | passe |
| `Routes_spawns_and_the_objective_are_unchanged` | 23 trajets, départs dégagés, 8 ennemis, 2 armes, 7 portes, objectif `eliminateAll` ; Action, Signal, Noct | exacte | passe | passe |

- **Le voyou réel** est un `LevelActor` ordinaire, sans alerte ni chemin imposés. Le joueur est immobile, ne
  subit pas de dégâts et ne peut pas être achevé : la mesure porte sur le trajet. Le voyou part d'une position
  libre de tout meuble et de tout mur, **sur `main` comme sur la branche**.
- **La scène filmée dans l'étude** (voyou derrière la plante n° 22, en (482, 350)) ne peut pas être rejouée telle
  quelle : la plante occupe désormais cet endroit, et un voyou posé là chevaucherait la plante et deux murs. Le
  test vérifie donc qu'aucun corps ne peut plus s'y glisser.

## Mesures complémentaires (sonde hors suite, `main` contre branche)

- **Depuis la niche de la table**, vers les 57 cases de la cuisine :
  - 51 cases atteintes, en 1,52 s au plus ;
  - restent 6 cases, (16, 5), (16, 6), (17, 6), (24, 6), (25, 5) et (25, 6) : le test en ligne droite voit à
    travers l'écart de 11,2 unités entre la table et une chaise, trop étroit pour le corps, et le voyou s'appuie
    contre la chaise.
  - C'est la limite des meubles testés par la seule ligne centrale (mengpo1/pain#15). Elle existait sur `main` :
    même blocage, 14,3 unités parcourues. Aucun déplacement supplémentaire n'a été fait.
  - Option mesurable plus tard : des chaises collées à la table (écart 0).
- **Chevauchements de corps** dans le balayage, près des meubles déplacés, rayons 9 / 10 / 14 :
  - Action : `main` 8 / 2 / 0 → **0 / 0 / 0** ;
  - Signal : 6 / 77 / 6 → **0 / 1 / 4**, les restants dans l'embrasure de la porte (21, 14).
  - Ailleurs : Action 4 / 0 / 4, inchangé ; Signal 8 / 24 / 27 → 8 / 24 / 25. Ce sont des coincements de la
    physique entre un bureau et sa chaise ou dans les portes, sans lien avec ce lot.
- **Battants de porte** : les 7 portes × 38 meubles, sur ±90°. Seule la paire porte (21, 14) et baignoire passe
  sous 4 unités : +0,2 sur `main`, −3,0 sur la branche (voir la baignoire).
- **Jeu réel** : test de fumée de la CI rejoué localement (6 lancements), plus `--level demo` et
  `--profile signal --level demo` avec le pilote automatique, 1 800 images : tous réussis, sans erreur.
  `first_night`, `warehouse` et `offices` sont identiques au pixel près à `main`.
- **Indicateurs non retenus** (ticket, point 6) :
  - le taux de victoire du pilote automatique, car la brute résiste aux coups contondants ;
  - l'identité des traces de 60 s, car les trajectoires changent dès qu'un meuble bouge.

## Captures avant/après (vrai jeu)

*Méthode : comme pour LEVEL-01 et LEVEL-02. Copie du contenu hors dépôt dont seuls le départ du joueur et les
ennemis changent, mod `calibration_measure`, image 700, 1280 × 720. `main` : binaire et contenu de 37ac6ce.
Branche : binaire et contenu de la branche. Même cadrage pour les quatre vues de chaque planche.*

![Cuisine : Action et Signal, main puis branche](avant_apres_K.png)

![Hall : Action et Signal, main puis branche](avant_apres_L.png)

![Salle de bains : Action et Signal, main puis branche](avant_apres_S.png)

![Bar : Action et Signal, main puis branche](avant_apres_B.png)

![Bureaux et rue : Action et Signal, main puis branche](avant_apres_O.png)

### Baignoire n° 24 (D3, revue renforcée)

![Baignoire, Action, pleine résolution : main puis branche](baignoire_action.png)

![Baignoire, Signal, pleine résolution : main puis branche](baignoire_signal.png)

- **Lisibilité.** Elle reste verticale, côté est de la pièce, et touche maintenant le mur au lieu de flotter à
  19,2 unités (Signal) ou 31,2 (Action).
- **Accès.** La porte des bureaux se franchit dans les deux sens, avec les mêmes temps qu'avant, au centième
  près (0,51 à 0,97 s selon le trajet). Le couloir derrière la baignoire, où l'A* faisait faire trois pièces
  de détour, n'existe plus.
- **Orientation et rôle.** Inchangés : elle occupe le côté est, le reste de la pièce est libre. La tuile
  devant la porte (20, 14) est désormais praticable.
- **Défaut relevé : le battant de porte.**
  - La porte (21, 14) a sa charnière en (688, 448). Poussée depuis les bureaux, elle s'ouvre à 90° le long du
    bas de la baignoire.
  - Son battant (6 unités d'épaisseur) chevauche le coin de la baignoire de **3 unités** sur 16. Sur `main`,
    il passait à 0,2 unité.
  - Aucun effet sur le jeu : les portes ne heurtent pas les meubles. Le défaut est purement visuel et ne se
    voit que porte ouverte vers la salle de bains.

  ![La porte poussée depuis les bureaux s'ouvre contre la baignoire (branche)](baignoire_porte_ouverte.png)

- **Alternatives mesurées, non appliquées.**
  - **B2**, baignoire remontée de 4 unités en (20, 12.375) : le battant passe à 1 unité, mais la baignoire
    déborde dans la rangée 11 et crée une **nouvelle poche** au-dessus d'elle en Action. **Écartée.**
  - **B5**, baignoire contre le mur ouest en (16, 12.5), écart 12 / 0 :
    - tous les tests de disposition passent, sauf celui des positions décidées, ce qui est normal ;
    - aucune poche aux rayons 9, 10 et 14 ;
    - aucun battant à moins de 4 unités d'un meuble.
    - En contrepartie, la baignoire change de côté (4 tuiles), ce qui modifie davantage la composition de la
      pièce.

  ![Baignoire : position D3 puis alternative B5, Action et Signal](baignoire_alternative_B5.png)

- **À arbitrer.** Je recommande de **garder la position D3** : défaut visuel de 3 unités, seulement porte
  ouverte, contre une baignoire qui change de mur. B5 est prête si le défaut vous gêne sur Mac.

### Benne n° 36 (D3, revue renforcée)

![Benne, Action, pleine résolution : main puis branche](benne_action.png)

![Benne, Signal, pleine résolution : main puis branche](benne_signal.png)

- **Lisibilité et rôle.** Elle est rangée dans l'angle nord-est de la rue, contre le mur des bureaux et le mur
  d'enceinte, au lieu d'être posée à 20,8 unités (Signal) ou 32,8 (Action) du mur.
- **Pas de porte ni de vitre à proximité** : la porte de la rue est en (7, 18), les vitres en colonnes 26 à 33.
  Elle ne bloque ni les tirs ni la vue.
- **Accès.** L'angle sous elle s'ouvre : (36, 19), (36, 20), (37, 20) et (38, 20) deviennent praticables. Toute
  la rue reste atteignable, et le chien patrouille plus à l'ouest (colonnes 16 à 26).
- **Aucun défaut relevé.**

## Limites et suivis

- **mengpo1/pain#15 (IA-02, différé).**
  - Les meubles ne sont testés qu'avec la ligne centrale : il reste 6 cases depuis la niche de la table, et
    l'écart de 16 unités sous les chaises du haut, qui n'a pas changé.
  - Les sorties de l'A\* se limitent aux 8 voisines. Ce lot supprime les poches de `demo`, pas la limite.
- **Exhaustivité.**
  - La grille d'une unité est exhaustive autour des 15 meubles.
  - Le balayage du niveau entier est un échantillon : 16 directions depuis chaque tuile.
  - « 0 poche bloquante » vaut pour ces mesures.
- **Esthétique.** La géométrie ne valide pas le design : la validation finale se fait sur Mac (protocole
  ci-dessous).

## Vérification manuelle sur Mac

```bash
dotnet build TopDown.slnx -c Release
```

```bash
dotnet test tests/TopDown.Tests -c Release --no-build
```

```bash
dotnet src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll --profile action --level demo
```

```bash
dotnet src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll --profile signal --level demo
```

Dans chaque profil :

1. **Cuisine.** Le plan de travail, la cuisinière et le réfrigérateur touchent le mur du haut (et le mur de
   droite pour le réfrigérateur), sans le chevaucher dans Signal. Les deux chaises du bas sont un peu plus
   près de la table.
2. **Salon, bar, hall, bureaux.**
   - Les quatre plantes d'angle et les deux bornes d'arcade sont contre leurs murs, et le comptoir du bar
     contre le mur du haut.
   - Pousser le personnage derrière chacun de ces meubles : **impossible**.
3. **Salle de bains.**
   - La baignoire touche le mur est.
   - Entrer dans les bureaux par la porte (21, 14), puis revenir en poussant la porte depuis les bureaux : elle
     s'ouvre contre la baignoire. Juger le chevauchement de 3 unités (alternative B5 décrite plus haut).
4. **Rue.** La benne est dans l'angle nord-est. On passe librement dessous.
5. **Partie complète.** Éliminer tout le monde : aucun ennemi ne doit rester figé derrière un meuble alors qu'il
   vous voit.
6. **Le reste ne change pas.**
   - `--profile signal` : campagne `outpost` puis `tunnels`.
   - `--profile noct` : `installation`.
   - Action : `first_night`, `warehouse`, `offices`.
