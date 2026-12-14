# ACTION-03/E3 — Dynamisme et impact du combat au sol (présentation seulement)

Mandat : [mengpo1/pain#41](https://github.com/mengpo1/pain/issues/41).

Ce lot est sur la branche `claude/action-03-e3`. Elle part de la PR #38 (ACTION-03/E2), figée à `f86e804`, et la PR brouillon vise la branche E2 `claude/project-thread-2wsw8p` pour isoler le delta. **Toutes les valeurs sont des valeurs d'essai. Rien n'est à fusionner sans validation du porteur.**

Le porteur a confirmé l'équilibrage actuel. Ce lot ne change que **ce que l'on voit et entend** : le rythme, l'impact, les animations et la violence stylisée. Il n'ajoute aucune règle.

## 0. En bref

- **Chaque dégagement devient une courte séquence animée et lisible**, qui commence au pas même où la simulation décide l'issue, et jamais avant :
  - **coup bas** : frappe sèche, contact, recul, pliure, puis genoux au sol à 0,16 s ;
  - **projection** : élan explosif, un tour complet en l'air, chute lourde à 0,24 s avec poussière et secousse ;
  - **retournement** : vrai roulé visuel de 0,15 s, chacun glissant de la place de l'autre à la sienne, le retourné tournant sur lui-même, puis plaqué au sol ;
  - **jambe** : coup, voix, effondrement, sans rien de graphique ;
  - **duo** : deux impacts distincts à 0,07 s d'écart, chacun avec sa réaction.
- **Le maintien d'accent est local (20 à 40 ms), sans gel.** La pose de contact tient quelques centièmes de seconde pendant que la simulation, les entrées, l'IA et le temps de jeu continuent. Le gel global existant (« hitstop ») est **désactivé pour ces contre-attaques** quand les accents visuels sont actifs.
- **Secousse brève, de rendu seulement** : la visée n'est pas touchée (§ 6.2).
- **La lutte a un rythme.** Chaque appui **compté** par la simulation donne une tentative de coup côté attaquant, un effort de maintien pour le teneur d'un duo, ou une opposition visible côté défenseur. L'intensité suit la cadence réelle et la progression de la jauge. Les sons d'effort sont plafonnés. Un appui perdu, répété ou hors contexte ne montre rien.
- **Stress du joueur et vibration de l'image entière** (demande du porteur du 14/12, § 4 bis). Quand le joueur est maintenu au sol, son cœur bat de plus en plus vite, des bords rouges pulsent avec chaque battement et **toute l'image tremble**, HUD compris. Chaque coup reçu ou donné fait aussi sursauter l'image. C'est le porteur qui a choisi de faire trembler l'image et non la fenêtre du système. La visée n'est pas touchée.
- **38 sons originaux** (CC0, synthétisés par un script du dépôt), distincts pour l'impact, la réaction et la chute, avec plusieurs variantes chacun. Ils passent par des identifiants logiques remplaçables. Le budget sonore n'a pas de file infinie : 6 sons au plus par 0,25 s, et 2 places réservées aux impacts.
- **Charte générique des impacts**, pilotée par les données : six classes (léger, lourd, projection, contre, retournement, finale). Elle est réutilisable pour la boxe, le MMA ou le kung-fu, sans moteur de styles : voir [`charte_impacts.md`](charte_impacts.md).
- **La partie est la même, pas à pas, en E2 et en E3.** Les mêmes entrées et les mêmes graines donnent un état de jeu identique sur 12 parties de 2 400 pas. La présentation a son propre générateur aléatoire. Le directeur ne fait que lire le monde.
- **Opt-in et réversible.** Tout passe par le pack `action03e3`. Sans lui, E2 est inchangé. La touche `Y` ou l'option `--ground-fx` (`all`, `visual`, `sound`, `off`) coupe séparément les accents visuels et sonores, sans redémarrer.
- **Preuves** :
  - **1 235 tests, 0 échec** : les 1 157 tests de `f86e804` sans modification, plus 78 nouveaux dont 5 sondes ;
  - **64 mutations sur 64 tuées** en passe finale ;
  - mesures de latence, de durée, de coût et de saturation ;
  - captures et vidéos à vitesse réelle ;
  - CI réelle sur Linux, Windows et macOS.
- **Limites** (§ 9) : les sons n'ont **pas été écoutés**, car l'environnement est muet. Le roulé et le vol sont des **transformations du sprite**, pas des animations dessinées image par image.
- **Arbitrages au porteur** : § 10.

## 1. Périmètre et garanties

| Exigence | Ce qui est fait |
|---|---|
| Nouvelle branche depuis `f86e804`, PR brouillon vers la branche E2 | `claude/action-03-e3` ; #28, #29, #32, #33 et #38 ne sont pas touchées |
| Opt-in pack ACTION, profils livrés et garde thermique inchangés | nouveau pack `tools/Prototypes/action03e3`, posé sur `action03`, `action03e1` et `action03e2` ; le profil `action` livré n'a pas de charte (test) ; rien n'est modifié sous `Content/` ou `Mods/` |
| Équilibrage intact : jauge, coefficients, poids, force, endurance, cadence, fatigue, relèvement, KO, létalité, victoire et défaite, retournement E2, modes de dégagement, entrées, score, trajectoires, perception et réaction de l'IA | aucune ligne de `TopDown.Core/Ground`, `World`, `AI` ou `Combat` n'est modifiée ; le `ground.json` E3 n'ajoute qu'un préréglage de démonstration (`e3-jambe`) ; `The_rules_are_those_of_E2_value_for_value_and_the_only_new_preset_is_the_leg_scene_s` compare les règles E2 et E3 clé par clé |
| Égalité E2/E3 pas à pas, aléa audiovisuel isolé | `E2_and_E3_play_the_same_game_step_for_step` (12 scènes et cadences), `The_same_duel_runs_step_for_step_the_same_with_or_without_the_director_whatever_its_seed`, sonde `e3_5` |
| Ni ralenti, ni immunité, ni QTE, ni bonus caché | le directeur n'écrit rien dans le monde ; le gel global est retiré et non ajouté |
| Sons de présentation seulement | joués par `PlayScreen` à partir des repères du directeur ; aucun bruit de simulation (`NoiseMade`) n'est ajouté |
| Pas de nouveau moteur de styles ni d'arts martiaux | la charte ne fait que décrire des classes d'impact ; § 8 de la charte |
| NOCT, SIGNAL, LEVEL-04, IA-02B, ACTION-02, études #39 et #40 | non touchés |
| Aucun asset de jeu existant | 38 sons synthétisés par `tools/make_sounds.py` (CC0, `assets/LICENSE.md`) ; la jambe réutilise les voix E2 du dépôt ; aucune image ajoutée |

## 2. Les séquences de dégagement

Une séquence démarre **au pas de l'événement** de la simulation (`CounterAttack`, `Reversed`) : la latence mesurée est de 0 pas dans tous les cas ([`e3_1`](mesures/e3_1_latence_durees_run.txt)). L'anticipation vaut 0. Avant la décision, on ne montre que des efforts neutres : les tentatives et oppositions du rythme. **Rien n'annonce l'issue**, ce que vérifie `Nothing_of_the_release_is_drawn_before_the_simulation_decides_it`.

Dans le tableau, les temps sont en millisecondes après l'événement, quantifiés au pas de 1/120 s.

| Dégagement | Frappeur | Cible | Sons | Accents |
|---|---|---|---|---|
| Coup bas (`counter.kneel`) | élan de 3,5 u, tenu 30 ms puis retour en 120 ms | recul de 2,5 u, torsion, pliure (échelle 0,94) | impact et voix E2 à 0 ; **genoux** à 167 | éclair et secousse à 0, petite secousse à 167 |
| Projection | élan de 4,5 u, 192 ms | vol : 1 tour, grossissement de 14 %, chute à 242, écrasement de 12 % | geste « whoosh » et impact lourd à 0, souffle coupé à 67, **chute** à 242 | poussière ×3, secousses de 4 puis 2,4 u |
| Jambe (rare blessure) | élan, 175 ms | effondrement : recul, torsion, affaissement à 125, fin à 242 | impact « jambe » à 0, voix de douleur à 67, chute à 125 | poussière, secousse |
| Retournement | roulé de 150 ms depuis la place de l'autre | roulé de 150 ms, demi-tour sur lui-même | roulé à 0, voix à 67, **plaqué** à 150 | éclair, secousse et poussière à l'atterrissage |
| Duo, deux dégagés au même pas | une seule frappe, vers le premier | chacun sa réaction (genoux + recul, ou vol + recul) | second impact à 75 (`duoStagger` de 0,07 s) | second éclair et seconde secousse à 75 |
| Finale d'exécution | élan de 2 u | — | les sons de l'arme, inchangés | secousse de 2,5 u |

- **Positions de jeu inchangées.** Les décalages, rotations et échelles ne servent qu'au dessin (`ActorFx`), et le monde ne les lit jamais. Pour le retournement, la simulation échange les places **au pas même**. Le dessin part donc de l'ancienne place de chacun et rejoint la nouvelle en 150 ms : la position affichée retarde d'au plus 150 ms sur la position de jeu (§ 9).
- **Le vol finit comme le jeu couche le corps** : le nombre de tours est entier et l'orientation finale est celle du jeu (test `A_thrown_body_spins_a_whole_turn_in_the_air`).
- **Les deux configurations de duo E2 sont conservées.** Il n'y a pas de double immobilisation (règles E2 identiques, test ci-dessus).

## 3. Le rythme de la lutte

Seuls les **appuis comptés par la simulation** au pas courant sont montrés. Le critère est `GroundState.LastPressTime` égal à l'heure du monde. Les cas :

- attaquant, coup sur le côté : **tentative de coup** (élan de 2,2 u au plus) ;
- teneur d'un duo maintien et frappeur : **effort de maintien** (1,2 u, léger gonflement) ;
- défenseur : **opposition** (1,6 u et torsion).

Chaque pulsation dure 50 ms à l'aller et 100 ms au retour.

**Intensité.** Elle vaut `(0,35 + 0,65 · min(1, cadence / 8)) · (0,85 + 0,15 · progression)`. La cadence est celle des appuis réels, lissée sur deux appuis. Mesure ([`e3_2`](mesures/e3_2_rythme_run.txt), `The_try_is_stronger_when_the_presses_come_faster`) : la portée de la troisième tentative est plus de 1,5 fois plus grande à 7/s qu'à 2/s. Entre deux appuis, les deux corps tremblent légèrement, puis se calment en 0,6 s.

**Appuis perdus.** À 30 appuis/s ou à chaque pas, la simulation en perd la plupart. Ces appuis perdus ne montrent rien : le nombre d'oppositions dessinées est égal au nombre d'appuis comptés, moins celui qui décide la lutte, puisque ce dernier montre le dégagement. Voir `e3_2` et `Each_counted_press_shows_one_try_or_one_push_back_and_a_lost_press_shows_nothing`.

**Sons de lutte** :

- frottements : au plus 1 toutes les 0,16 s par personnage ;
- grognements d'attaque ou efforts de défense : au plus 1 toutes les 0,6 s, avec une probabilité égale à l'intensité ;
- souffles : toutes les 1,4 s pour qui lutte sans grogner ;
- une même variante n'est jamais jouée deux fois de suite (tests `Scuffles_and_efforts_keep_their_spacing…`).

**Saturation.** Les efforts n'occupent jamais les 2 places réservées aux impacts (`Efforts_leave_the_reserve_to_the_impacts`). En duo à 6 appuis/s et plus, quelques sons d'effort sont **abandonnés** (jusqu'à 11 sur 46), jamais mis en file. Au plus 7 repères sont en attente, et ils appartiennent tous à une séquence en cours.

## 4. Interruptions

Une séquence s'arrête **au pas même** dans ces cas : mort, coup d'un tiers, nouveau coup, libération, changement de rôle ou d'état, retour du contrôle. Les sons à venir qui lui appartiennent sont alors abandonnés. Mesures [`e3_4`](mesures/e3_4_interruptions_run.txt) :

| Cause | Sur | Après un pas |
|---|---|---|
| tir d'un tiers | attaquant à genoux | plus rien dessiné, repères 2 → 0 |
| tir d'un tiers | corps projeté en vol | plus rien dessiné, repères 4 → 0 |
| tir d'un tiers | roulé du retournement | plus rien dessiné, repères 5 → 0 |
| mort | défenseur qui frappe | plus rien dessiné sur le mort* |
| relevé (changement d'état) | défenseur qui frappe | plus rien dessiné* |
| attaquant tué en pleine lutte | défenseur qui s'oppose | plus rien dessiné, tremblement compris |

\* Les 2 repères restants appartiennent à la cible du coup, l'attaquant à genoux, qui n'est pas interrompu. Ils jouent normalement.

Tests : `Action03E3InterruptionTests` et `A_hit_a_death_or_the_end_of_a_struggle_cut_at_the_event_before_any_update`. Ce second test vérifie que la coupure a lieu à l'événement lui-même, avant toute mise à jour. `A_struggle_gone_or_a_character_dead_stops_its_drawing_even_without_the_event` couvre le cas où l'événement manquerait.

## 4 bis. Stress du joueur et vibration de l'image (demande du porteur)

Le 14/12, le porteur a demandé d'« ajouter du stress au joueur et faire vibrer la fenêtre ». Sur la carte de décision, il a choisi que ce soit **l'image entière** qui tremble, et non la fenêtre du système. Ce choix fonctionne en plein écran et sur les trois systèmes.

**Niveau de stress.** Il est calculé par `StressMeter`, qui lit le monde après chaque pas et n'y écrit jamais, sans tirage aléatoire. Voici ce qu'il vaut selon la situation :

| Situation du joueur | Niveau visé (valeurs d'essai) |
|---|---|
| maintenu au sol, en lutte | 0,35 + 0,55 × jauge (la part de l'attaquant), + 0,15 face à un duo |
| au sol, sans lutte | 0,15 |
| sous le coup final (lutte perdue) | 1 |
| santé sous la moitié | + jusqu'à 0,3 |
| debout | 0 |

Le niveau suit cette cible en montant de 2,5 par seconde et en redescendant de 0,8 par seconde.

**Ce qu'on perçoit** :
- **Battement de cœur** au-dessus de 0,2. Il passe de 0,95 s à 0,4 s d'intervalle quand le stress monte, et une accélération prend effet tout de suite. Il y a trois sons originaux, joués à tour de rôle.
- **Bords rouges** dont l'opacité atteint 0,5 au maximum et enfle à chaque battement.
- **Tremblement de toute l'image**, HUD compris : jusqu'à 6 px à stress plein, selon le carré du niveau pour rester calme quand il est bas. On a mesuré de 1 à 4 px de décalage dans la scène de duo.
- **À-coup de l'image** à chaque coup reçu ou donné par le joueur : jusqu'à 8 px, éteint en 0,3 s environ.

**Comment c'est fait.** L'hôte dessine l'image dans une cible hors écran, puis la pose décalée. La souris, la visée et le monde ne bougent pas. Le réglage existant d'intensité des secousses (`ScreenShake`) s'applique aussi à ce tremblement. La touche `Y` coupe ces effets avec les autres accents : `image` garde les bords et le tremblement, `son` garde le battement.

**Tests et mesures.** Huit tests couvrent ce comportement (`Action03E3StressTests`) :
- montée du stress au sol ;
- accélération quand on perd ;
- part du duo ;
- retour au calme ;
- à-coup bref ;
- arrêt complet quand c'est désactivé ;
- partie identique avec ou sans le stress ;
- battements identiques d'une partie à l'autre.

Dix mutations sont dédiées au stress. La capture est [`e3_stress`](captures/e3_stress.mp4) (scène de duo, `--mash 3`), avec un [zoom](captures/e3_stress_zoom.mp4) et une [planche](captures/e3_stress_planche.jpg).

## 5. Charte des impacts

Document complet : [`charte_impacts.md`](charte_impacts.md). Données : [`impacts.json`](../../../tools/Prototypes/action03e3/impacts.json).

La charte contient :

- six classes, chacune avec ses phases (`anticipation`, `accent`, `motion`, `fall`, `settle`), ses intensités (`lunge`, `recoil`, `turn`, `lift`, `spin`, `squash`, `shake`, `flash`, `dust`), ses quatre couches de sons (`motion`, `impact`, `reaction`, `fall`), son volume et sa classe de repli ;
- les événements, qui associent une clé à une classe et une réaction, avec des sons propres si besoin ;
- le rythme ;
- le budget sonore.

Le fichier est fusionné d'un pack à l'autre, ce qui permet de remplacer un son, une classe ou un événement sans toucher au code. Le validateur signale en erreur les valeurs qui casseraient le dessin, et en avertissement les sons ou événements inconnus.

## 6. Décisions techniques mineures (autonomie, réversibles)

1. **Fichier séparé `impacts.json`**, fusionné comme `ground.json`. La présentation est ainsi séparée des règles : le jeu ne le lit pas.
2. **Secousse de rendu seulement.** `Camera2D.JoltOffset` s'applique à la matrice de dessin du décor (`SceneTransform`, `Snapped`, `SceneDestination`), mais pas à `Transform` ni à `ScreenToWorld` : la visée et le verrouillage ne bougent pas. Les lumières du post-traitement suivent `Transform` et ne tremblent donc pas (§ 9).
3. **Gel global retiré pour les contre-attaques au sol** quand les accents visuels sont actifs. `LocalAccent` reconnaît la cible d'une contre-attaque du pas courant. Avec `Y` sur `sound` ou `off`, le gel E2 revient.
4. **Remplacements E1/E2 quand la charte est active** :
   - le bruit et la secousse de chaque appui (E1) sont remplacés par le rythme ;
   - le son et la secousse de dégagement (E1) sont remplacés par les séquences ;
   - le son E1 d'une contre-attaque n'est remplacé que si la charte joue un impact pour cet événement.

   Le repère sonore E2 du coup bas (impact et voix) est **conservé**, et la charte n'ajoute ni impact ni voix pour lui.
5. **Échelle ignorée pour les corps debout** : le renderer n'applique l'échelle qu'aux corps au sol, pour ne pas déformer les sprites debout.
6. **Plafond par personnage limité aux efforts.** Les sons d'un même impact (geste, contact, voix, chute) ne sont jamais séparés.
7. **Variante tirée au moment où le son joue** : un son abandonné ne consomme pas de variante, et ce qu'on entend ne se répète jamais.
8. **Anticipation à 0** : le jeu ne connaît pas l'issue avant le pas décisif, et l'effort neutre du rythme en tient lieu.
9. **Roulé et vol par transformation du sprite** (décalage, rotation, échelle). C'est un substitut original, faute d'animation dessinée.
10. **Préréglage `e3-jambe`** (`counter.leg.chance` = 1) **pour démonstration seulement** : il n'est actif que si on le choisit (`N` ou `--ground-preset`).
11. **`execution.strike` non associé** : les coups intermédiaires d'une exécution gardent leur rendu actuel, et seule la finale reçoit un accent.
12. **Option `--record-from`** de l'exécutable : elle enregistre chaque image pour les vidéos, et n'a aucun effet sans `--screenshot`.

## 7. Mesures

| Mesure | Résultat | Source |
|---|---|---|
| Latence entre l'événement et le premier dessin | 0 pas pour les 8 séquences | `e3_1` |
| Latence entre l'événement et le son | 0 pour le contact ; voix à +67 ms ; chutes à +125, +150, +167 et +242 ms, selon la charte | `e3_1` |
| Durée des séquences | frappe de 150 à 192 ms ; vol 367 ms ; effondrement 242 ms ; roulé 150 ms ; tentatives 150 ms | `e3_1` |
| Coût par pas de simulation (Observe, Update, Drain) | moyenne 0,9 µs, 99e centile 9,6 µs, pire 70 µs | `e3_3` |
| Coût par image (`Of` pour chaque personnage) | moyenne 0,4 µs, 99e centile 1,6 µs, pire 65 µs, sur un budget de 16 667 µs à 60 i/s | `e3_3` |
| Saturation audio | au plus 6 sons par fenêtre de 0,25 s ; abandons seulement en duo à 6/s et plus ; au plus 7 repères en attente | `e3_2` |
| Interruptions | coupure au pas même, repères de la séquence abandonnés | `e3_4` |
| Même partie E2/E3 | 0 différence sur 12 × 2 400 pas (7 scènes, cadences de 0 à 30/s), avec contre-attaques et retournements | `e3_5` |

Le coût est un temps machine : il varie d'une machine et d'une exécution à l'autre. Lors d'une passe sans chauffe, une valeur isolée de 16 ms a été observée une fois (compilation à la volée ou ramasse-miettes). Elle n'apparaît pas après la chauffe.

## 8. Tests automatisés et mutations

**1 235 tests, 0 échec** :

- les 1 157 tests de `f86e804`, sans modification ;
- 73 tests E3 :
  - `Action03E3Tests.cs` : dégagements, rythme, interruptions, isolation ;
  - `Action03E3PackTests.cs` : pack, égalité E2/E3, validation ;
  - `Action03E3GuardTests.cs` : gardes ajoutées après la première passe de mutations ;
  - `Action03E3StressTests.cs` : stress du joueur ;
  - aides dans `Action03E3Support.cs` ;
- 5 sondes (`Probes/Action03E3Probes.cs`, inertes sans `PAIN_PROBE_OUT`).

**Mutations.** Le script [`mesures/mutations_script.py`](mesures/mutations_script.py) applique chaque mutation, reconstruit, lance les tests `Action03` (E0 à E3), puis restaure le code. Une mutation qui ne compile pas est signalée comme telle. Les 64 mutations touchent :

- le maintien d'accent et la durée ;
- l'élan et le décalage du duo ;
- l'évitement du doublon avec le repère E2 ;
- la voix et la chute ;
- les réactions, le tour entier et le roulé ;
- l'absence de dessin avant l'événement ;
- les appuis comptés, le teneur et l'intensité ;
- le tremblement et les espacements ;
- chaque interruption ;
- le budget, la réserve et le plafond par personnage ;
- les variantes et le tirage à l'émission ;
- les interrupteurs `Visual`, `Sound` et `Enabled` ;
- la chaîne de repli et ses cycles ;
- la validation ;
- la fusion entre packs ;
- le stress : part de la jauge et du duo, rythme du cœur, seuil, retombée, à-coup, désactivation, pulsation des bords, validation.

Résultats :

- **Première passe** ([`mutations_1_premiere_passe.txt`](mesures/mutations_1_premiere_passe.txt)) : 35 tuées, 19 survivantes. Les survivantes couvraient surtout :
  - des gardes redondantes, par exemple une interruption par événement doublée par la garde d'état à la mise à jour suivante ;
  - des détails que les tests larges ne regardaient pas : direction de l'unique élan en duo, tour entier, tremblement, espacements, réserve, interrupteur visuel du dessin, fusion entre packs.
- **Corrections** : 13 tests de garde ajoutés (`Action03E3GuardTests`), dont un par survivante. La mutation M33 était équivalente, parce que la fin de lutte coupait par deux chemins ; elle a été réécrite pour retirer toute la coupure, et elle est tuée.
- **Stress** (ajouté ensuite) : 10 mutations. Au premier essai, 3 survivaient : la part du duo, l'à-coup désactivé et les bords rouges. Deux de ces survivantes étaient équivalentes, parce que le code contenait des tests redondants, qui ont été retirés ; les mutations correspondantes ont été réécrites. Des tests ont été renforcés.
- **Passe finale** ([`mutations_2_finale.txt`](mesures/mutations_2_finale.txt)) : **64 sur 64 tuées**.

Le jeu des sons par `PlayScreen`, la secousse de caméra et le dessin du renderer n'ont pas de tests unitaires, faute de périphérique graphique et audio en CI. Ils sont vérifiés par les captures et le protocole macOS.

## 9. Limites

- **Sons non écoutés.** L'environnement est muet. Les 38 sons sont synthétiques (bruit filtré, oscillateurs, enveloppes) et vérifiés seulement par leur durée et leur forme d'onde. Le timbre, le volume relatif et la fatigue d'écoute restent **à juger à l'oreille** (arbitrage R3).
- **Pas d'animation dessinée.** Le roulé, le vol et l'effondrement sont des transformations du sprite existant : décalage, rotation, échelle. Le roulé est donc un vrai mouvement visuel, glissement et demi-tour sur 150 ms, mais pas un roulé dessiné membre par membre. Les phases de la charte sont prêtes pour de vraies planches.
- **Position affichée en retard pendant le roulé.** La simulation échange les places au pas même ; le dessin rejoint les nouvelles places en 150 ms. Pendant ce temps, un tir vise la vraie position.
- **Les lumières ne suivent pas la secousse** (§ 6.2) : l'écart est de 6 u au plus, pendant moins de 0,2 s.
- **Repères quantifiés au pas de 1/120 s** : la voix arrive à +67 ms et non +60, le second impact du duo à +75 ms et non +70.
- **Le maintien d'accent n'est montré que par le dessin**, puisque la simulation ne s'arrête pas. Le monde continue de bouger pendant ces 20 à 40 ms, comme le demande le mandat.
- **Le tremblement emporte le HUD et le réticule dessiné.** Comme demandé, c'est toute l'image qui tremble. Le pointeur système et la visée, eux, restent fixes. Les personnes sensibles au mouvement peuvent baisser `ScreenShake` ou appuyer sur `Y`.
- **Pas de gore ajouté.** La violence stylisée vient du rythme, des poses, de la secousse et des sons. Le sang et le démembrement restent ceux des armes, inchangés.

## 10. Arbitrages restant au porteur

- **R1. Intensité générale.** Les secousses vont de 1,5 à 4 u, l'élan de 2,5 à 4,5 u, le maintien de 20 à 40 ms. Faut-il plus fort, plus sec ou plus discret ? Tout se règle dans `impacts.json`.
- **R2. Gel global.** Faut-il le retirer pour les contre-attaques au sol, comme c'est fait (le monde ne s'arrête jamais), ou le garder court en plus de l'accent local ?
- **R3. Sons.** Timbre, volume et fréquence des efforts et des souffles, à écouter. Quels sons garder, et faut-il les remplacer par des enregistrements ?
- **R4. Retournement.** Le substitut de roulé (glissement et demi-tour) suffit-il, ou faut-il commander une animation dessinée ?
- **R5. Intensité du rythme.** Seuil de 8 appuis/s pour l'intensité pleine, plancher de 35 %, tremblement entre les appuis : lisible ou trop agité ?
- **R6. Coups intermédiaires d'exécution** (`execution.strike`) : faut-il leur donner un accent aussi ?
- **R8. Stress.** Faut-il plus ou moins de tremblement (6 px au maximum, à-coups de 8 px) ? Le battement de cœur est-il juste ou trop présent ? Les bords rouges sont-ils trop forts ? Le stress doit-il exister aussi en dehors du combat au sol ?
- **R7. Charte.** Les six classes et le principe d'événements nommés conviennent-ils comme base pour la boxe, le MMA et le kung-fu (§ 8 de la charte) ?

## 11. Scènes d'essai et captures

Les scènes E2 sont toutes rejouables avec E3. Une nouvelle scène est ajoutée : `a03e3_interruptions`. Deux voyous y attaquent le joueur au sol, et un rival armé d'un pistolet attend en garde au fond de la pièce. Elle sert à essayer les coupures à la main.

| Scène | Ce qu'elle montre |
|---|---|
| `a03e2_coup_bas` | coup bas : frappe, recul, genoux |
| `a03e2_coup_bas` avec `--ground-preset e3-jambe` | jambe : coup, voix, effondrement |
| `a03e2_retournement` avec `--ground-reversal off` | projection : vol et chute lourde |
| `a03e2_retournement` | retournement : roulé |
| `a03e2_retournement_ia` avec `--ground-rival 0.5` | retournement IA contre IA |
| `a03e2_duo` (avec `V` ou `--ground-duo holdAndStrike`) | duo latéral ou maintien et frappeur ; deux impacts proches |
| `a03e2_coin`, `a03e2_armes`, `a03e2_tiers` | murs, armes, tiers |
| `a03e3_interruptions` | un tireur rival au fond pendant la mêlée (coupures à essayer au clavier) |

Captures (Linux, xvfb, autopilote `--passive`, sons coupés par `--mute`) dans [`captures/`](captures/). Chaque scène est filmée sur 600 images, soit 10 s de jeu à 60 images/s. Pour chacune, on trouve :

- `e3_<scène>.mp4` : la scène complète **à vitesse réelle** (960 × 540) ;
- `e3_<scène>_zoom.mp4` : 2,5 s autour du dégagement, à vitesse réelle, recadrées et agrandies 3 fois (pixels nets) ;
- `e3_<scène>_planche.jpg` : planche d'une image sur deux, de 4 images avant le dégagement à 32 images après. Le numéro d'image est en haut à gauche, une image vaut 16,7 ms.

| Scène | Commande (en plus des packs) | Dégagement | Fichiers |
|---|---|---|---|
| Coup bas E3 | `--level a03e2_coup_bas --mash 6` | image 142 | [mp4](captures/e3_coup_bas.mp4) · [zoom](captures/e3_coup_bas_zoom.mp4) · [planche](captures/e3_coup_bas_planche.jpg) |
| Coup bas, comparateur E2 | idem, avec `--ground-fx off` | image 142 (même partie) | [mp4](captures/e3_coup_bas_e2.mp4) · [zoom](captures/e3_coup_bas_e2_zoom.mp4) · [planche](captures/e3_coup_bas_e2_planche.jpg) |
| Jambe | `--level a03e2_coup_bas --mash 6 --ground-preset e3-jambe` | image 142 | [mp4](captures/e3_jambe.mp4) · [zoom](captures/e3_jambe_zoom.mp4) · [planche](captures/e3_jambe_planche.jpg) |
| Projection | `--level a03e2_retournement --mash 6 --ground-reversal off` | image 185 | [mp4](captures/e3_projection.mp4) · [zoom](captures/e3_projection_zoom.mp4) · [planche](captures/e3_projection_planche.jpg) |
| Retournement, joueur | `--level a03e2_retournement --mash 6` | image 185 | [mp4](captures/e3_retournement.mp4) · [zoom](captures/e3_retournement_zoom.mp4) · [planche](captures/e3_retournement_planche.jpg) |
| Retournement, IA contre IA | `--level a03e2_retournement_ia --ground-rival 0.5` | image 247 | [mp4](captures/e3_ia.mp4) · [zoom](captures/e3_ia_zoom.mp4) · [planche](captures/e3_ia_planche.jpg) |
| Duo latéraux | `--level a03e2_duo --mash 6` | image 220 (second impact vers 224) | [mp4](captures/e3_duo.mp4) · [zoom](captures/e3_duo_zoom.mp4) · [planche](captures/e3_duo_planche.jpg) |
| Duo maintien et frappeur | idem, avec `--ground-duo holdAndStrike` | image 220 | [mp4](captures/e3_duo_maintien.mp4) · [zoom](captures/e3_duo_maintien_zoom.mp4) · [planche](captures/e3_duo_maintien_planche.jpg) |
| Cadence au plafond | `--level a03e2_duo --mash 30` | vers l'image 136 | [mp4](captures/e3_cadence.mp4) · [zoom](captures/e3_cadence_zoom.mp4) · [planche](captures/e3_cadence_planche.jpg) |
| Interruptions | `--level a03e3_interruptions --mash 6` | — | [mp4](captures/e3_interruptions.mp4) |
| Stress du joueur (§ 4 bis) | `--level a03e2_duo --mash 3` | lutte dès l'image 97 environ | [mp4](captures/e3_stress.mp4) · [zoom](captures/e3_stress_zoom.mp4) · [planche](captures/e3_stress_planche.jpg) |

Ce que montrent les captures, observé image par image :

- **Projection** : le corps fait un tour complet entre les images 186 et 196, puis la poussière se lève à l'atterrissage (vers l'image 199).
- **Retournement** : on voit les deux corps glisser et le retourné pivoter entre les images 185 et 194 ; c'est la même chose en IA contre IA, entre les images 247 et 255.
- **Coup bas** : l'éclair et le contact apparaissent dès l'image 142, sans gel du monde (le décor et le réticule continuent de bouger).

Limites des captures :

- **Écart E2/E3 peu visible sur les planches fixes du coup bas.** Il tient en quelques pixels à cette échelle. L'élan, le recul et la secousse se perçoivent surtout en mouvement, dans les vidéos zoomées.
- **Aucune coupure par un tir dans la scène d'interruptions.** Dans les 10 s filmées par l'autopilote, on n'en voit pas, car le rival n'a pas tiré dans la mêlée pendant la capture. Les coupures sont démontrées par les tests et la mesure `e3_4` (§ 4). La scène reste à essayer au clavier.
- **Aucune vidéo n'a de son**, car l'environnement est muet.

## 12. Protocole manuel macOS

Prérequis : SDK .NET 10.

```bash
git fetch origin claude/action-03-e3
```

```bash
git checkout claude/action-03-e3
```

```bash
dotnet build TopDown.slnx -c Release
```

Pour lancer une scène, remplacer le nom du niveau :

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --mods tools/Prototypes --mod action03 --mod action03e1 --mod action03e2 --mod action03e3 --level a03e2_coup_bas
```

Touches, avec le pack seulement. Elles sont les mêmes qu'en E2, plus `Y` :

- `Espace` ou clic gauche : presser ;
- clic droit : lâcher prise, ou demander le retournement ;
- **`Y` : accents de la charte** (`tout` → `image` → `son` → `non`), sans redémarrer ; le bandeau affiche `impacts: …` ;
- `T` : mode de retournement ;
- `V` : configuration du duo ;
- `N` : préréglage suivant (dont `e3-jambe`) ;
- `G` : règles du prototype ou règles de base ;
- `K` : chute consciente ;
- `L` : chute assommée ;
- `J` : IA attaquée ;
- `R` : recommencer.

Déroulé :

1. **Coup bas.** `a03e2_coup_bas`, puis `K`, puis presser vite. Attendu : la frappe part au moment exact où l'attaquant lâche, une pose de contact brève, le recul, puis les genoux au sol avec un son sourd. Le jeu ne se fige pas. Appuyer sur `Y` jusqu'à `non` et recommencer (`R`) pour comparer avec E2.
2. **Jambe.** Même scène avec `--ground-preset e3-jambe`, ou `N` jusqu'à ce préréglage.
3. **Projection.** `a03e2_retournement` avec `--ground-reversal off`, puis `K`, puis presser vite : le corps tourne une fois en l'air et retombe lourdement.
4. **Retournement.** `a03e2_retournement`, puis `K`, puis presser vite : le roulé et le plaquage au sol. Puis `a03e2_retournement_ia`, puis `J`.
5. **Duo.** `a03e2_duo`, puis `K`. Changer de configuration avec `V`. Presser lentement, puis vite : les tentatives et les oppositions suivent la cadence.
6. **Interruptions.** `a03e3_interruptions`, puis `K`. Si le rival tire dans la mêlée, toute séquence touchée doit s'arrêter net. À vérifier, car la capture automatique ne montre pas de tir.
7. **Stress.** `a03e2_duo`, puis `K`, puis presser lentement : le cœur accélère, les bords rougissent et l'image tremble de plus en plus quand la jauge part du côté des attaquants. Presser vite pour se libérer : tout se calme.
8. **Accents séparés.** `Y` sur `image` : plus aucun son de la charte. `Y` sur `son` : plus aucun dessin ni secousse, et le gel E2 revient.
9. **Non-régression.** Sans le pack E3, E2 est inchangé :

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --mods tools/Prototypes --mod action03 --mod action03e1 --mod action03e2 --level a03e2_coup_bas
```

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --level warehouse
```

Sans clavier : `--passive --mash 6`, `--ground-fx <all|visual|sound|off>`, `--ground-reversal <mode>`, `--ground-duo <configuration>`, `--ground-rival <secondes>`, `--ground-preset <nom>`.

À noter pendant l'essai : si chaque dégagement se lit d'un coup d'œil ; si l'impact « se sent » sans gêner la visée ; si le rythme de la lutte donne envie de presser plus vite ; et quels sons fatiguent.

## 13. Reproduire, inventaire du diff

Sondes :

```bash
PAIN_PROBE_OUT=/tmp/e3 PAIN_PROBE_TAG=run dotnet test tests/TopDown.Tests -c Release --filter "FullyQualifiedName~Action03E3Probes"
```

Tests ACTION-03 :

```bash
dotnet test tests/TopDown.Tests -c Release --filter "FullyQualifiedName~Action03"
```

Mutations :

```bash
python3 docs/review/action-03-e3/mesures/mutations_script.py
```

Sons et scène :

```bash
python3 tools/Prototypes/action03e3/tools/make_sounds.py
```

```bash
python3 tools/Prototypes/action03e3/tools/make_scenes.py
```

Captures. Pour chaque image à partir de 1, le fichier est `/tmp/cap/f_NNNN.png` :

```bash
xvfb-run -a dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --mods tools/Prototypes --mod action03 --mod action03e1 --mod action03e2 --mod action03e3 --level a03e2_coup_bas --passive --mash 6 --mute --frames 600 --record-from 1 --screenshot /tmp/cap/f.png
```

**Inventaire.**

- **Moteur, présentation seulement** :
  - `src/TopDown.Core/Presentation/Impacts/` (nouveau) : `ImpactCharter.cs`, `ImpactDirector.cs`, `StressMeter.cs`.
- **Contenu** :
  - `ContentLoader.cs` : fusion de `impacts.json` ;
  - `ContentDatabase.cs` : propriété `Impacts` ;
  - `ContentValidator.cs` : `ValidateImpacts`.
- **Desktop** :
  - `PlayScreen.cs` : directeur, sons et accents, gel local, touche `Y` ;
  - `WorldRenderer.cs` : `ImpactFx` ;
  - `Camera2D.cs` : `Jolt`, de rendu seulement ;
  - `GroundHud.cs` : bandeau ;
  - `GameHost.cs` : tremblement de l'image entière (`Tremor`) ;
  - `PostProcessor.cs` : restitue la cible de rendu active au lieu de l'écran ;
  - `GameHost.cs` et `Program.cs` : options `--ground-fx` et `--record-from`.
- **Pack** `tools/Prototypes/action03e3/` :
  - `impacts.json` ;
  - `ground.json`, qui ne contient que le préréglage `e3-jambe` ;
  - `assets.json` et 38 fichiers `.wav` ;
  - `game.json`, `locales`, la scène `a03e3_interruptions` ;
  - les scripts `make_sounds.py` et `make_scenes.py`.
- **Tests** : `Action03E3Tests.cs`, `Action03E3PackTests.cs`, `Action03E3GuardTests.cs`, `Action03E3StressTests.cs`, `Action03E3Support.cs`, `Probes/Action03E3Probes.cs`.
- **Rapport** : ce fichier, `charte_impacts.md`, `mesures/`, captures.
