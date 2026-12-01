# IA-02A : largeur du corps dans les trajectoires autour des meubles (option O2)

## Contexte

- **Mandat :** mengpo1/pain#20.
- **Étude et arbitrages :** mengpo1/pain#15 ([rapport E0](https://github.com/mengpo1/pain/issues/15#issuecomment-7323974776), [arbitrages](https://github.com/mengpo1/pain/issues/15#issuecomment-7324076659), D1 = A et D6 = A).
- **Base :** `main` `1181a45`, vérifiée.
- **Branche :** `claude/ia-02a`.
- **Revue :** [réserves R1 et R2](https://github.com/mengpo1/pain/pull/24#issuecomment-7325171774) sur `bb09098`, traitées plus bas ([R1](#revue-r1--départ-du-centre-sur-dans-ou-tout-près-dun-meuble), [R2](#ce-que-couvre-la-vérification-des-positions-revue-r2)).

**Hors périmètre, conformément au mandat :**

- O1 ;
- portes de `offices` et stalker ;
- détours ;
- récupération dans `EnemyBrain` ;
- `Mods` et données.

Les contenus, les profils et les instantanés thermiques ne changent pas.

## Le changement

`Physics.CanWalkStraight` testait les meubles sur la **ligne centrale** seule. Une ligne passant dans un interstice plus étroit que le corps, ou longeant le bord d'un meuble, était acceptée : l'ennemi poussait alors indéfiniment contre le meuble (IA-02/E0). Désormais :

| | Avant (`1181a45`) | Après (IA-02A) |
|---|---|---|
| Meubles bloquants, rayon > 0 | La ligne centrale coupe-t-elle la boîte ? | Le corps chevaucherait-il la boîte ? |
| Contact exact (distance = rayon) | n/a | Permis, comme dans `ResolveStatic` (`CircleRectPush` : chevauchement si d² < r²) |
| Corps qui chevauche déjà un meuble, jusqu'au centre posé sur un bord ou dedans | Les lignes qui ne coupent pas la boîte sont acceptées ; un centre dans la boîte (ou sur ses bords gauche et haut) ne peut plus rien faire, même pas un mouvement nul | Il peut s'en éloigner ou le longer, jamais s'y enfoncer : la **distance signée** du centre à la boîte (négative dedans) ne descend nulle part sous sa valeur de départ. Il ne peut donc pas traverser (revue R1) |
| Rayon 0 (repli du pathfinder) | Ligne centrale | **Inchangé** : ligne centrale, contact compris |
| Murs, portes verrouillées (3 rayons), meubles non bloquants, portes non verrouillées | | **Inchangés** |
| Lignes de vue et de tir (`Raycast`, `HasLineOfSight`) | | **Inchangées** |

**Fichiers du moteur :**

- `src/TopDown.Core/World/Physics.cs` : `PropsBlockBody`, appelé pour un rayon non nul.
- `src/TopDown.Core/Geometry/Geo.cs` : `DistanceSquaredToRect`, `SegmentRectDistanceSquared` et `SignedDistanceToRect` (revue R1).
  - La distance est exacte. Si le segment et le rectangle se touchent, elle vaut 0. Sinon, les deux formes convexes sont disjointes, et leurs points les plus proches comprennent une extrémité du segment ou un coin du rectangle : on prend le minimum de ces 8 distances.
  - Aucune allocation.
  - Aucune dépendance de `World` vers `Ai`.
  - Rejet rapide : un segment qui manque la boîte agrandie du rayon laisse le corps dégagé.

**Tolérance.** Le seuil de 0,5 unité du prototype n'est pas repris. Il est remplacé par deux éléments :

1. **La règle relative au départ.** Elle traite géométriquement le seul cas qui justifiait une marge : le corps qui chevauche déjà un meuble, comme `ResolveStatic` en laisse dans une foule ou un coin. Depuis la revue R1, elle compare des distances signées, ce qui la rend valable à toute profondeur.
2. **Une marge d'arrondi de 0,01 unité** (`ContactSlack`).
   - Les coordonnées du monde restent sous 2 048 ; un `float` y est exact à 0,00025 près.
   - Les calculs de distance n'ajoutent que quelques erreurs de cet ordre.
   - Les tests vérifient la frontière à ±0,02.
   - Avec 0,5, des trajets qui chevauchent jusqu'à 0,5 unité étaient acceptés : la mutation M1 le montre.

## Revue R1 : départ du centre sur, dans ou tout près d'un meuble

**Le défaut, sur `bb09098`.** Le seuil était `limit = min(r, d) − 0,01`, avec `d` la distance **non signée** du centre de départ à la boîte. Cette distance vaut 0 sur un bord et à l'intérieur. Le seuil y devenait donc négatif, et `limit > 0` excluait ce meuble du test : tout trajet était accepté, y compris à travers le meuble. Il en allait de même pour un centre dehors à moins de 0,01 du bord.

Contre-exemples, tous rouges sur `bb09098` ([`mesures/rouge_r1_bb09098.txt`](mesures/rouge_r1_bb09098.txt)) :

- meuble de test 176..240 × 96..128 ; depuis le bord bas (208, 128) jusqu'à (208, 60), de l'autre côté : accepté ;
- même traversée depuis 0,001, 0,005 ou 0,0099 sous le bord : acceptée ;
- depuis 4 unités à l'intérieur (208, 124) jusqu'à (208, 60) : accepté ;
- sur les niveaux proposés, depuis le centre, le milieu des côtés, les coins et 1 unité à l'intérieur de chaque meuble bloquant, vers les centres de tuiles praticables à 4 tuiles au plus : de **1 016 à 11 413 trajets acceptés s'enfoncent** dans un meuble, sur 21 des 27 cas. Exemple : `warehouse`, r 9, de (14.5, 5) à (15, 1), à travers la caisse de (15, 5). Dans les 6 autres cas (`arena`, `tunnels`), `bb09098` ne refuse presque rien (0 à 83 trajets), et c'est la précondition du test qui échoue.

**La correction.** Elle reste dans le périmètre O2 : elle touche seulement `PropsBlockBody` et une fonction pure de `Geo`. `Pathfinder`, `EnemyBrain`, le rayon 0, les murs, les portes et les lignes de vue ne changent pas.

- `Geo.SignedDistanceToRect` donne la distance dehors, 0 sur un bord, et dedans l'opposé de la distance au côté le plus proche. C'est la profondeur dont `CircleRectPush` fait sortir le centre, par ce côté.
- La règle est la même qu'avant, appliquée à la distance signée : le trajet ne doit descendre nulle part sous `limit = min(r, s(départ)) − 0,01`.
  - Si `limit > 0` (départ dehors, au-delà de la marge) : rien ne change, on utilise la distance segment/rectangle.
  - Si `limit ≤ 0` (départ sur un bord, dedans, ou dehors à moins de 0,01) : le trajet ne doit pas entrer dans la boîte **réduite de −limit** de chaque côté. Cette boîte réduite contient exactement les points plus profonds que le départ, marge comprise. Si elle est vide (départ sur la ligne la plus profonde de la boîte), aucun trajet n'est refusé pour ce meuble.
- Aucune allocation, aucune dépendance nouvelle.

**Contrat, départ invalide compris.** La physique ne laisse jamais un centre dans un meuble plus d'un pas : `ResolveStatic` l'en sort au pas suivant, par le côté le plus proche. Le cas ne se présente que pendant un pas, dans une foule ou à l'apparition.

| Départ du centre | Accepté | Refusé |
|---|---|---|
| Dehors, à une distance ≥ r | Ce qui laisse le corps dégagé (le contact est permis) | Ce qui le ferait chevaucher |
| Dehors, en chevauchement (0,01 < d < r) | S'éloigner ; longer à distance constante | Se rapprocher de plus de 0,01 |
| Sur un bord, ou dehors à moins de 0,01 | S'éloigner ; longer la face | Entrer de plus de 0,01, donc toute traversée |
| Dedans, à une profondeur p | Sortir par le côté le plus proche (la poussée de `CircleRectPush`) ; sortir par un autre côté sans s'enfoncer ; garder sa profondeur | S'enfoncer au-delà de p + 0,01, donc traverser jusqu'au côté opposé |
| Sur la ligne la plus profonde (p maximal) | Toute direction, puisque aucune ne s'enfonce | Rien à ce titre |
| **Mouvement nul** (arrivée = départ), où que ce soit | Toujours : le corps ne bouge pas | Rien. Un pas de 0,5 vers l'intérieur, lui, est refusé |

Ce contrat se situe entre les deux versions précédentes :

- `1181a45` refusait tout départ dans la boîte, et aussi sur ses bords gauche et haut (`RectF.Contains`), dégagements et mouvement nul compris ;
- `bb09098` acceptait tout, traversées comprises.

**Tests ajoutés.** Pour exécuter ces tests sur les deux commits, seules la fonction pure `SignedDistanceToRect` et le fichier de tests y ont été copiés ; leur `Physics.cs` est intact.

| Test (rayons 9, 10, 11, 13, 14 et 15) | `bb09098` | `1181a45` | Final |
|---|---|---|---|
| `A_start_on_a_side_may_leave_or_slide_but_never_cross` : bord bas, bord gauche, coin | **rouge 6/6** (traversée acceptée) | **rouge 6/6** (s'éloigner refusé) | vert |
| `A_start_just_outside_within_the_rounding_slack_cannot_cross` : 0,001, 0,005 et 0,0099 dehors | **rouge 6/6** | vert (ligne centrale) | vert |
| `A_start_inside_a_prop_may_leave_it_but_never_go_deeper_nor_cross_it` : profondeurs 4 et 10, ligne la plus profonde ; poussée de `CircleRectPush`, sortie en biais, profondeur gardée, vers l'intérieur, côté opposé | **rouge 6/6** | **rouge 6/6** (sortie refusée) | vert |
| `A_null_move_from_on_or_inside_a_prop_is_not_refused` : 6 départs ; mouvement nul accepté, demi-pas vers l'intérieur refusé | **rouge 6/6** (demi-pas accepté) | **rouge 6/6** (mouvement nul refusé) | vert |
| `From_any_start_near_or_in_a_prop_a_move_is_refused_exactly_when_it_goes_deeper` : 6 000 tirages par rayon (dedans, sur un bord, sur un coin, dans la marge, autour). Accepté ⇔ la distance signée minimale ne descend pas sous le départ, d'après une recherche **indépendante** (section dorée et 64 échantillons) ; la poussée de `CircleRectPush` est toujours acceptée | **rouge 6/6** (traversée acceptée) | **rouge 6/6** (dégagement refusé) | vert |
| `A_real_enemy_started_inside_a_prop_gets_out_by_the_nearest_side_and_goes_round` : un vrai ennemi, centre à 4 unités dans le meuble, joueur de l'autre côté | **rouge 6/6**, sur la règle seule (traversée acceptée) | **rouge 6/6**, sur la règle seule (sortie refusée) | vert |
| `No_accepted_straight_move_from_on_or_inside_a_prop_goes_deeper` : chaque niveau proposé × rayons réels (27 cas), mesure indépendante | **rouge 27/27** | **rouge 27/27** (aucun trajet accepté) | vert |

Sur les deux commits, le comportement de l'ennemi parti de l'intérieur est le même que sur la branche : il sort par le haut au premier pas, ne chevauche plus le meuble ensuite, et rejoint le joueur. Seule la règle de ligne droite diffère. Ce test protège donc la sortie ; la preuve rouge porte sur la règle.

**Effet sur les séries mesurées : aucun.** Le banc T6 (1 620 poursuites en navigation et 201 en mode réel), le rejeu E0, les 92 positions de repli et le joueur caché, rejoués sur le HEAD final, donnent des fichiers **identiques octet pour octet** à ceux de `bb09098`. Aucune de ces séries ne part d'un centre sur, dans ou à moins de 0,01 d'un meuble. Les comparaisons avec `1181a45` publiées plus bas restent donc valables telles quelles.

## Tests ajoutés ou modifiés (rouge sur `1181a45`, vert sur la branche)

Pour exécuter les nouveaux tests sur la référence, la seule fonction pure `Geo.SegmentRectDistanceSquared` y a été ajoutée, sans changement de comportement. Les échecs de la référence sont listés dans [`mesures/rouge_reference.txt`](mesures/rouge_reference.txt).

| Test | Ce qu'il vérifie | `1181a45` | Branche |
|---|---|---|---|
| **Géométrie** (3 tests) | Distance segment/rectangle : contact, faces, coins, segment nul ; accord avec une recherche dorée indépendante (5 000 cas) | vert (fonction pure) | vert |
| **Contrat de `CanWalkStraight`** (rayons 9, 10, 11, 13, 14 et 15) | Tangence permise à r, refusée à r − 0,02 ; coins à r ± 0,05 ; départ au contact ou en léger chevauchement (s'éloigner ou longer oui, s'enfoncer non) ; arrivée trop proche refusée ; segment nul ; meubles non bloquants ignorés ; rayon 0 inchangé | **rouge 24/42** (les 18 cas qui ne dépendent pas du correctif passent) | vert |
| **T1, invariant** (27 cas : chaque niveau proposé × rayons réels) | Toute ligne droite acceptée entre centres de tuiles (≤ 6 tuiles) laisse le corps dégagé de tout meuble bloquant. Le dégagement est mesuré par une recherche dorée **indépendante** du calcul de production. | **rouge 27/27** (de 16 à 1 481 lignes en chevauchement par cas) | vert, 0 |
| **T2, scènes synthétiques** (interstice de 3 unités sur la ligne médiane ; bord de meuble sur la ligne médiane) | Un vrai ennemi, tourné vers le joueur immobile, sans rien de forcé, le rejoint ; puis la ligne centrale passe et le corps non | **rouge 8/8** : l'ennemi n'arrive jamais dans 5 cas (interstice r 9/10/11, bord r 10/14) ; aux rayons 13, 14 et 15 il finit par glisser, seule la règle de ligne droite est fausse | vert |
| **T3, vrais ennemis** de `demo` (canapé, bureau et chaise, chaise et table) et de `installation` (containers) | Mode réel : joueur visible et immobile, aucun `AlertTo` répété | **rouge 8/8** | vert |
| **Séries E0 rejouées** avec leurs dénominateurs exacts (`tests/TopDown.Tests/Data/ia02a_e0_blocked_moves.txt`), mode réel, 10 s | Toutes atteignent le joueur | **rouge 6/9** : `demo` 52/60, 48/60, 41/60 jamais ; `installation` 44/56, 44/62, 34/108 jamais ; `noct_demo` 6/6 passait déjà (retard seul) | vert : 0 jamais |
| `A_thug_seated_at_the_kitchen_table_no_longer_sticks_to_a_chair` (12 cas) | La limite que LEVEL-03B avait laissée à #15 : depuis la place à table, vers 6 tuiles | **rouge 12/12** (bouge de 12,5 unités puis reste contre la chaise) | vert |
| `DemoLayoutTests`, 2 théories modifiées | Voir ci-dessous | vert (sans objet) | vert |
| **Départs sur, dans ou tout près d'un meuble** (revue R1, 7 tests, 63 cas) | Voir la section R1 : dégagements acceptés, s'enfoncer et traverser refusés, mouvement nul accepté ; tirages et niveaux proposés mesurés indépendamment | **rouge 57/63** (dégagements et mouvement nul refusés) ; sur `bb09098`, **rouge 63/63** (traversées acceptées) | vert |

`offices` (1 trajet E0) est mis à part, et ce lot ne le traite pas. L'ennemi y reste pris entre un battant de porte ouvert et une table (LEVEL-04) : `never` dans les deux modes, sur la référence comme sur la branche ([`mesures/e0_replay_*.txt`](mesures/)).

## Les huit échecs de `DemoLayoutTests` (6 + 2), analysés un à un

Avec O2, `No_body_is_shut_in_at_the_sampled_places` échouait pour Action et Signal aux rayons 9, 10 et 14, et `Around_the_moved_props_every_place_a_body_fits_has_a_way_out` pour Action et Signal au rayon 14.

**Cause commune.** Leur assertion `HasExit(at, radius)` exigeait une sortie en ligne droite « avec le corps ». Or cette sortie n'était validée que par la ligne centrale contre les meubles. Toutes les positions en défaut sont dans des interstices plus étroits que le corps.

| Cas | Positions distinctes sans sortie corps | Tuiles et meubles |
|---|---|---|
| Échantillonné, Action, r9 | 14 | (2,17) armoire n° 23 ; (10,17) (11,17) chaise du bureau n° 20 ; (20,5) (21,5) table n° 9 et chaises du haut n° 12-13 ; (23,17) (24,17) armoires n° 32-33 |
| Échantillonné, Action, r10 | 9 | les mêmes, plus (24,18), mur sous les armoires |
| Échantillonné, Action, r14 | 51 | les mêmes, plus (17,17) toilettes n° 25 et (20,7) (21,7) table et chaises du bas n° 10-11 |
| Échantillonné, Signal, r9 / r10 / r14 | 33 / 33 / 12 | mêmes tuiles |
| Exhaustif, Action et Signal, r14 | 94 chacun | (20,7) (21,7), sous la table entre les deux chaises déplacées par LEVEL-03B |

**Vérification individuelle des 340 positions simulées**, sur la branche **et** sur la référence : [`mesures/demolayout_positions_*.txt`](mesures/). La portée exacte de cette vérification et ses comptes sont détaillés plus bas (revue R2).

- Toutes gardent une sortie A\* au centre.
- Un voyou à mains nues dont le rayon est fixé à celui du cas est placé à chacune. On lui donne à chaque pas la position du joueur (une tuile de sa pièce, à 2 à 4 tuiles). Il **quitte la tuile et atteint le joueur dans les 340 cas, sur les deux moteurs, à l'identique**.

Ce n'est donc pas une régression de comportement : seule l'assertion reposait sur une sortie fausse.

**Remplacement, sans suppression ni relâchement.** Chaque théorie sépare maintenant trois garanties :

1. **Chemin au centre :** partout, la sortie A\* existe (`HasExit(at, 0)`). C'est désormais exigé aussi pour Action, et plus seulement pour Signal.
2. **Sortie réellement praticable :** partout, une sortie en ligne droite pour le corps, maintenant exacte. Les seules exceptions sont des listes explicites et nommées :
   - `UnderTheTable` : (20,7) et (21,7), au rayon 14 seulement, pour la vérification exhaustive ;
   - `NarrowGapTiles` : 11 tuiles, pour la vérification échantillonnée.

   Avant, seule l'exception des armoires était nommée, et pour Signal seulement.
3. **Mouvement réel :** à chaque position d'exception **simulée** (une par demi-unité), un voyou de ce rayon quitte la tuile et atteint le joueur en moins de 5 s (`AssertTheyLeaveAndCome`). Le repli sur la ligne centrale n'est pas présenté comme un passage praticable : c'est ce que fait le corps qui est mesuré. La portée exacte de cette garantie est précisée ci-dessous.

Les mutations M7 à M9 montrent que ces listes et la vérification du mouvement sont nécessaires.

### Ce que couvre la vérification des positions (revue R2)

`AssertTheyLeaveAndCome` garantit **le déplacement aux positions effectivement simulées, dans le scénario simulé**. Elle ne garantit rien de plus.

- **Positions simulées.** Une seule par case de 0,5 × 0,5 unité (coordonnées arrondies à la demi-unité), la première trouvée (`DemoLayoutTests.SimulatedPlaces`). Sur les 649 positions sans sortie corps, les 309 autres ne sont pas simulées : chacune tombe dans la case d'une position simulée.
- **Scénario** (`DemoLayoutTests.LeaveAndCome`) :
  - un **voyou** (`thug`) à mains nues, en garde, dont le **rayon est fixé** à celui du cas (9, 10 ou 14), quelle que soit l'espèce qui a réellement ce rayon ;
  - le joueur, invulnérable, immobile sur une tuile praticable de la même pièce, à 2 à 4 tuiles, atteinte par un court chemin A\* ;
  - `AlertTo` **à chaque pas** : c'est le mode navigation. On donne au voyou la position du joueur ; il ne la perçoit pas lui-même ;
  - 5 s au plus. Il doit quitter la tuile bloquée puis arriver au contact du joueur.
- **Ce qu'elle ne couvre pas.** Ce n'est **pas** une garantie du comportement autonome de chaque espèce : perception, réaction, poursuite sans rien de forcé. Celui-ci relève d'autres tests, en **mode réel** (ennemi en garde tourné vers le joueur visible, aucun `AlertTo`) :
  - T3 et les séries E0 de `BodyWidthTests` ;
  - le banc T6 en mode réel.

**Comptes.** Ils sont produits par la sonde versionnée `DemoLayoutPositions`, qui appelle les fonctions mêmes des tests (`SampledEnds`, `HasExit`, `SimulatedPlaces`, `LeaveAndCome`) : ses positions simulées sont celles des tests. Avant la revue, ces comptes venaient d'un diagnostic non versionné ; ils sont identiques.

| Cas | Places examinées | Dans une tuile bloquée | Sans sortie corps | **Simulées** | Quittent la tuile | Atteignent le joueur |
|---|---|---|---|---|---|---|
| Exhaustif, Action, r 9 / r 10 | 30 950 / 29 006 | 3 874 / 3 206 | 0 / 0 | **0 / 0** | n/a | n/a |
| Exhaustif, Action, r 14 | 21 283 | 1 477 | 152 | **94** | 94 | 94 |
| Exhaustif, Signal, r 9 / r 10 | 26 361 / 24 663 | 2 487 / 2 231 | 0 / 0 | **0 / 0** | n/a | n/a |
| Exhaustif, Signal, r 14 | 17 955 | 1 321 | 152 | **94** | 94 | 94 |
| Échantillonné, Action, r 9 / r 10 / r 14 | 22 784 chacun | 10 659 / 10 573 / 1 365 | 38 / 38 / 89 | **14 / 9 / 51** | 14 / 9 / 51 | 14 / 9 / 51 |
| Échantillonné, Signal, r 9 / r 10 / r 14 | 22 784 chacun | 1 319 / 1 274 / 1 145 | 40 / 49 / 91 | **33 / 33 / 12** | 33 / 33 / 12 | 33 / 33 / 12 |
| **Total** | | | **649** | **340** | **340** | **340** |

- 340 = 94 + 94 + 14 + 9 + 51 + 33 + 33 + 12 : c'est le nombre de positions annoncé, et celui des 8 cas qui échouaient avant le remplacement des tests.
- Sur la référence, les mêmes 340 positions sont rejouées (le fichier [`mesures/demolayout_places.txt`](mesures/demolayout_places.txt) passé à la sonde par `PAIN_PROBE_PLACES`) : 340 quittent la tuile, 340 atteignent le joueur.
- Les tests ne fixent pas ces comptes : ils vérifient chaque position simulée. Les positions échantillonnées dépendent de la trigonométrie en virgule flottante de la plateforme. Les comptes ci-dessus sont ceux du conteneur Linux x64.

**À titre d'information, hors garantie des tests.** La sonde fait aussi partir de chaque position simulée l'espèce qui a ce rayon (chien 9, voyou 10, brute 14), en mode réel : en garde, tournée vers le joueur, rien de forcé. Elle atteint le joueur dans **340 cas sur 340**, sur la branche comme sur la référence.

**Dénominateurs des autres séries, vérifiés.**

- Séries E0 : `demo` 60/60/60, `installation` 56/62/108, `noct_demo` 6/6/6 et `offices` 1/1 (r 9 et r 10, mis à part). Ce sont les lignes du fichier de données, et le test exige ces nombres exacts.
- Banc T6 : 9 niveaux × 3 rayons × 60 paires = 1 620 poursuites en navigation, dont 201 paires « en vue » rejouées en mode réel.
- Repli au centre : 58 (22, 14, 22) et 6 sur la référence ; 92 (26, 24, 34 et 8) sur la branche.

## Positions de repli au centre (étude E0 : 58 dans `demo`, 6 dans `installation` au rayon 9)

Source : sonde `CentreFallbackPlaces`, [`mesures/repli_centre_*.txt`](mesures/). Rejouée sur le HEAD final de la revue : fichier identique.

- **Référence.** La sonde retrouve les **58** positions de l'étude (22, 14 et 22) et les **6** de `installation`. Leurs sorties « corps » ne sont pas dégagées : le meilleur dégagement va de −5,35 à −0,51 unité.
- **Branche.** Ces 64 positions sont toutes en « ligne centrale seule ». S'y ajoutent **28** positions (26 dans `demo`, 2 dans `installation`), dans les mêmes tuiles d'interstice. Leur meilleure sortie chevauchait de 0,02 à 0,42 unité : l'étude les comptait comme dégagées parce qu'elle tolérait 0,5.
- **Mouvement réel.** Pour les **92** positions de la branche, l'A\* trouve un chemin ; un corps placé là quitte sa tuile et atteint une cible de sa pièce, **92/92**. Pour les 64 de la référence, 64/64.

Le repli au centre donne un chemin à l'A\*, pas un passage pour le corps. C'est la physique, en glissant le long des meubles, qui fait sortir le corps, et la sonde le mesure.

## À valider par le porteur : baisse pour le joueur caché derrière la citerne

Source : sonde `HiddenPlayer`, [`mesures/joueur_cache_*.txt`](mesures/), fichier identique sur le HEAD final de la revue. Ce lot ne corrige pas la cachette, conformément au mandat. **La réserve reste à arbitrer par le porteur.**

| Joueur caché (`installation`, Noct) | Référence | IA-02A |
|---|---|---|
| Derrière la citerne (44.06, 31.81) : créatures qui l'atteignent | **9/24** (leaper 3/8, scavenger 3/8, watcher 3/8) | **3/24** (leaper 2/8, scavenger 1/8, watcher 0/8) |
| Derrière les décombres (17.94, 32.06) | 0/24 | 0/24 |

Sur la référence, les créatures atteignaient le joueur par une ligne droite acceptée à tort, qui les faisait pousser au plus près. Elles ne la tentent plus. La cachette devient donc plus sûre derrière la citerne.

## Banc T6 : comparaison paire par paire

Le banc de l'étude E0 est repris à l'identique (mêmes graines et mêmes paires), avec 15 s par poursuite. Sources : sondes `Bench` et `BenchCompare`, [`mesures/banc_*.tsv`](mesures/) et [`mesures/banc_comparaison.txt`](mesures/banc_comparaison.txt).

| Mode | Poursuites | Arrivées réf. → IA-02A | Perdues | Gagnées | Temps identique | Plus rapides | Plus lentes | Temps total (paires arrivées des deux côtés) |
|---|---|---|---|---|---|---|---|---|
| Navigation | 1 620 | 1 581 → 1 582 | **0** | 1 (`demo`, r14, paire 58) | 1 033 | 505 | 43 | 6 097,0 s → 5 974,2 s (−2,0 %) |
| Réel (paires en vue) | 201 | 187 → 187 | **0** | 0 | 165 | 18 | 4 | 165,1 s → 164,0 s |

**Ralentissements.**

- 39 sur 43, ainsi que les 4 du mode réel, sont de 0,05 s au plus.
- Les 4 autres :
  - `installation` r10, paire 54 : +0,44 s ;
  - `offices` r9, paire 42 : +0,32 s ;
  - `noct_demo` r11, paire 46 : +0,25 s ;
  - `offices` r9, paire 28 : +0,09 s.

**Déterminisme.** Le banc et le rejeu E0, relancés, donnent des fichiers identiques.

**HEAD final de la revue.** Banc rejoué : le fichier est identique à celui de `bb09098`, et la comparaison paire par paire ([`mesures/banc_comparaison_bb09098_final.txt`](mesures/banc_comparaison_bb09098_final.txt)) donne 1 582 et 187 durées identiques, 0 perdue, 0 gagnée. Le tableau ci-dessus vaut donc pour le HEAD final. Deux exécutions de toutes les sondes donnent des fichiers identiques.

**Échecs inchangés.** Les 38 poursuites qui n'arrivent toujours pas sont celles de l'étude :

- `offices` : battant de porte et table, 20 cas ;
- `outpost` : cibles derrière la porte verrouillée, 15 cas ;
- `demo` : brute trop lente pour 15 s, 3 cas, au lieu de 4 sur la référence.

## CPU

Source : sonde `Cpu`, [`mesures/cpu_*.txt`](mesures/).

**Protocole.** Les mesures sont séquentielles et prises seules (aucun autre calcul en cours), dans un seul processus. Référence et HEAD final de la revue alternent trois fois. Chaque série commence par 500 appels d'échauffement JIT, puis enchaîne 5 répétitions de 2 000 paires aléatoires ; on retient la médiane. Les fichiers ont été remesurés sur le HEAD final.

| Niveau | `FindPath` r = 10, réf. | `FindPath` r = 10, IA-02A | `CanWalkStraight` r = 10, réf. | `CanWalkStraight` r = 10, IA-02A |
|---|---|---|---|---|
| `demo` | 55,1 à 67,5 µs | 56,3 à 66,9 µs | 0,33 à 0,45 µs | 0,32 à 0,33 µs |
| `installation` | 80,3 à 88,0 µs | 78,8 à 103,1 µs (une série bruitée : 80 à 119) | 0,18 à 0,19 µs | 0,17 à 0,18 µs |
| `warehouse` (48 meubles) | 46,2 à 49,4 µs | 44,5 à 46,4 µs | 2,55 à 2,66 µs | 2,11 à 2,19 µs |

Les autres niveaux suivent la même tendance (voir les fichiers).

**Résultat.** Aucun écart mesurable au-delà du bruit d'une exécution à l'autre. La branche `limit ≤ 0` ajoutée en revue R1 ne s'exécute que pour un départ sur, dans ou à moins de 0,01 d'un meuble.

**Limites.**

- Une seule machine, un conteneur Linux à 4 cœurs, sans isolation du reste du système.
- Les paires aléatoires sont souvent tranchées par les murs avant d'atteindre le test des meubles.
- Le premier niveau mesuré garde des valeurs maximales élevées, malgré l'échauffement.
- Mesure indicative, non bloquante en CI.

## Mutations

Chaque mutation affaiblit volontairement le moteur ou un test remplacé, dans une copie jetable. On relance ensuite `BodyWidthTests` et `DemoLayoutTests` (215 tests) sur le HEAD final de la revue. Détail : [`mesures/mutations.txt`](mesures/mutations.txt).

| Mutation | Tests en échec (sur 215) |
|---|---|
| M1. Tolérance de 0,5 au lieu de 0,01 (celle du prototype) | 71 : tangence à r − 0,02 (6), arrivée trop proche (6), coins (6), T1 (21 sur 27), T1 depuis les meubles (20 sur 27), tirages (6), demi-pas vers l'intérieur (6) |
| M2. Sans la règle relative au départ (seuil r − 0,01 fixe) | 75 : corps au contact ou en chevauchement qui s'éloigne (6), mouvements nuls (12), tous les tests R1 (57) |
| M3. Retour à la ligne centrale (référence) | 142 : contrat, T1, T2, T3, séries E0, voyou assis, tests R1 |
| M4. Distance segment/rectangle sans le coin haut gauche | 59 : coins (6), T1 (24), T1 depuis les meubles (21), tirages (6), distance (2) |
| M5. Rejet rapide sans agrandir la boîte du rayon | 112 |
| M6. Rayon 0 traité comme un corps | 1 : rayon 0 (contact). Avec la règle signée, un corps de rayon 0 ne diffère plus de la ligne centrale qu'au contact exact ; `DemoLayoutTests` ne le voit donc plus (4 échecs sur `bb09098`), le test dédié si |
| M7. Tuile (24, 18) retirée de `NarrowGapTiles` | 1 : `No_body_is_shut_in…` (Action, r10) |
| M8. Mouvement réel limité à 0,05 s au lieu de 5 s | 8 : `Around…` (2), `No_body…` (6) |
| M9. Liste `UnderTheTable` vide | 2 : `Around…` (r14, Action et Signal) |
| M10 (R1). Départ sur, dans ou à moins de 0,01 d'un meuble jamais bloqué (`bb09098`) | 63 : les 7 tests R1 (6 × 6 + 27) |
| M11 (R1). Distance non signée au départ | 24 : départs dedans (dégagement refusé, mouvement nul, ennemi réel, tirages) |
| M12 (R1). Sans la marge d'arrondi à l'intérieur | 42 : longer une face depuis le bord refusé, entre autres |
| M13 (R1). Boîte réduite sans le test de boîte vide | 7 : départ sur la ligne la plus profonde (6), tirages (1) |
| M14 (R1). Signe de la distance inversé à l'intérieur | 24 : départs dedans |

## Sondes reproductibles

Sondes : `tests/TopDown.Tests/Probes/NavigationProbes.cs`. Elles sont inertes dans une exécution normale et s'activent avec `PAIN_PROBE_OUT`.

```bash
PAIN_PROBE_OUT=/tmp/probe PAIN_PROBE_TAG=ia02a dotnet test tests/TopDown.Tests -c Release --filter "FullyQualifiedName~NavigationProbes"
```

| Sonde | Fichier produit |
|---|---|
| `CentreFallbackPlaces` | `centre_fallback_places_<tag>.txt` |
| `E0Replay` | `e0_replay_<tag>.txt` |
| `Bench` | `bench_<tag>.txt` |
| `BenchCompare` | `bench_compare_<tag>.txt` (avec `PAIN_PROBE_BEFORE` et `PAIN_PROBE_AFTER`) |
| `Cpu` | `cpu_<tag>.txt` |
| `HiddenPlayer` | `hidden_player_<tag>.txt` |
| `DemoLayoutPositions` (revue R2) | `demolayout_positions_<tag>.txt` et `demolayout_places_<tag>.txt` ; avec `PAIN_PROBE_PLACES=<fichier de places>`, rejoue ces places au lieu de les chercher |

Pour la référence : un arbre de travail en `1181a45`, où l'on copie `Geo.cs` (fonctions pures seulement), `BodyWidthTests.cs`, `DemoLayoutTests.cs`, `Probes/NavigationProbes.cs` et `Data/`. Pour rejouer les positions de la branche sur la référence :

```bash
PAIN_PROBE_OUT=/tmp/probe PAIN_PROBE_TAG=reference PAIN_PROBE_PLACES=/tmp/probe/demolayout_places_ia02a.txt dotnet test tests/TopDown.Tests -c Release --filter "FullyQualifiedName~NavigationProbes.DemoLayoutPositions"
```

## Scènes et captures

`scene.py` crée une copie de `Content` et `Mods` où un niveau ne contient que le joueur et les acteurs donnés (déclencheurs retirés, objectif lointain). Les deux captures sont faites au bout de 3 s, référence à gauche et IA-02A à droite.

![Canapé de demo](scene_canape_demo.png)

**Canapé de `demo`.** Voyou à mains nues en (4,3), joueur immobile en (7,3).

- Référence : le voyou reste plaqué au bout du canapé.
- IA-02A : il le contourne et atteint le joueur.

![Containers de installation](scene_containers_installation.png)

**Containers de `installation` (Noct).** Leaper en (2,11), joueur en (5,11).

- Référence : le leaper reste dans l'interstice de 3,2 unités.
- IA-02A : il contourne et atteint le joueur.

## Fumées locales (conteneur Linux, hors CI)

Les 9 niveaux proposés ont été lancés en pilote automatique, 600 images chacun :

- Action : `first_night`, `warehouse`, `offices`, `arena`, `demo` ;
- Noct : `installation`, `noct_demo` ;
- Signal : `outpost`, `tunnels`.

Aucune erreur ni aucun avertissement dans les journaux, sur `bb09098` puis sur le HEAD final de la revue. La CI ajoute ses propres fumées sous Linux et macOS.

## Protocole manuel macOS

Depuis un clone, sur le commit de la PR :

```bash
dotnet build TopDown.slnx -c Release
```

```bash
dotnet test tests/TopDown.Tests -c Release --no-build
```

**Scène 1 : canapé de `demo`.** On attend que le voyou contourne le canapé et vienne, au lieu de rester contre son coin.

```bash
python3 docs/review/ia-02a/scene.py . /tmp/ia02a-sofa Content/Base/levels/demo.json 7 3 '[{"id":"t","definition":"thug","position":[4,3],"weaponId":"none","behavior":"guard","facingDegrees":0}]'
```

```bash
dotnet src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll --content /tmp/ia02a-sofa/Content --mods /tmp/ia02a-sofa/Mods --profile action --level demo
```

**Scène 2 : containers de `installation`.** On attend que le leaper contourne les containers.

```bash
python3 docs/review/ia-02a/scene.py . /tmp/ia02a-containers Mods/NoctPrototype/levels/installation.json 5 11 '[{"id":"l","definition":"leaper","position":[2,11],"behavior":"guard","facingDegrees":0}]'
```

```bash
dotnet src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll --content /tmp/ia02a-containers/Content --mods /tmp/ia02a-containers/Mods --profile noct --level installation
```

**Scène 3 : voyou assis à la table de la cuisine.** On attend qu'il se lève et vienne, sans rester contre une chaise.

```bash
python3 docs/review/ia-02a/scene.py . /tmp/ia02a-table Content/Base/levels/demo.json 16 5 '[{"id":"t","definition":"thug","position":[20.5,7.15625],"weaponId":"none","behavior":"guard","facingDegrees":200}]'
```

```bash
dotnet src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll --content /tmp/ia02a-table/Content --mods /tmp/ia02a-table/Mods --profile action --level demo
```

**Puis :**

- jouer normalement `demo` (Action et `--profile signal --level demo`), `offices` et `installation`, en observant les ennemis près des meubles ;
- se cacher derrière la citerne de `installation`, en (44, 32), et noter si les créatures vous atteignent.

## Limites

- **Scènes de mesure :** joueur immobile et invulnérable, humains sans arme (les tireurs s'arrêtent à distance). En mode réel, seules les paires en vue sont testées.
- **Sonde `CentreFallbackPlaces` :** elle échantillonne l'espace du corps tous les 4 unités, comme l'étude.
- **Positions de `DemoLayoutTests` :** la garantie des tests porte sur les positions simulées et le scénario décrits en revue R2 (voyou de rayon ajusté, `AlertTo` à chaque pas). Les comptes sont ceux de Linux x64.
- **Départs invalides (revue R1) :** la physique n'en laisse qu'un pas. Leur règle est vérifiée sur des meubles isolés (tirages) et sur les meubles des niveaux proposés (départs fixes : centre, milieux des côtés, coins, 1 unité à l'intérieur), pas sur chaque position possible.
- **`offices` (porte et table), stalker et portes ouvertes, cachette des décombres :** inchangés, hors périmètre.
