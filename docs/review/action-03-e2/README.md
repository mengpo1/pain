# ACTION-03/E2 — Lisibilité des duos, retour sonore du coup bas, retournement à califourchon (prototype expérimental)

Mandat : [mengpo1/pain#35](https://github.com/mengpo1/pain/issues/35). Branche `claude/project-thread-2wsw8p`, partie de la branche E1 `claude/project-thread-rw8br4` figée à `541b066` (PR #33), **sans** le code d'ACTION-02/E1 (#32). PR brouillon dirigée vers la branche E1 pour isoler le delta. **Toutes les valeurs sont des valeurs d'essai ; rien n'est à fusionner sans validation du porteur.**

## 0. En bref

- **Double immobilisation retirée.** Le pack E2 ne permet plus que deux configurations à deux : deux latéraux, ou maintien et frappeur. Une nouvelle liste `duo.allowed` est appliquée partout : ordre de la position, `duo.prefer`, `duo.preferByLevel`, touche `V` et `--ground-duo`. Une configuration absente de la liste est sautée et la suivante est essayée ; sans place libre, le second attend. Les états génériques restent (le moteur sait toujours former une double immobilisation si des données l'autorisent) : le préréglage `e1` la rétablit pour comparer.
- **Coup bas audible et lisible.** À l'instant de la contre-attaque, une seule fois : un impact sourd et une voix de douleur étranglée, chacun tiré parmi trois variantes, jamais deux fois la même d'affilée, au plus un toutes les 0,6 s. Le relèvement a son propre son (deux variantes). La pose à genoux montre les deux mains serrées à l'entrejambe ; pendant les 0,6 dernières secondes, le personnage se redresse. La durée reste de 3 s. Les huit sons sont **originaux**, synthétisés par un script du dépôt (CC0). Ils passent par des identifiants logiques et une table remplaçable dans `ground.json`. C'est un retour **audio seulement** : aucun bruit de simulation n'est ajouté, l'IA n'entend rien de plus qu'en E1 (mesuré et testé).
- **Retournement à califourchon, opt-in.** Dans un duel, le défenseur qui gagne contre un attaquant assis sur lui le retourne et prend sa place : les rôles et les ancrages s'inversent, puis une nouvelle lutte commence au départ habituel à califourchon. Il n'y a **jamais de mort automatique** : le nouveau défenseur résiste par les mêmes règles. C'est désactivé par défaut et actif seulement dans les cinq scènes de retournement, avec la touche `T` ou `--ground-reversal`. Il y a deux modes : **contextuel** (dès que c'est possible) et **sur demande** (le joueur arme le retournement avec la touche de lancer pendant qu'il est maintenu au sol ; l'IA le demande selon `aiChance`).
- **Replis.** Dans tous ces cas, la contre-attaque E1 s'applique, et la raison est publiée dans un événement : duo, position autre qu'à califourchon, anatomie non listée ou attaquant qu'on ne peut pas renverser, blessure, inconscience, arme sans coup à califourchon, tiers hostile debout à moins de 48 unités, pas de place pour rouler (24 unités sur un côté au moins), chaîne trop longue.
- **Fin des bascules.** Au troisième retournement entre les deux mêmes personnages en moins de 10 s, la victoire suivante donne la projection E1. Ce réglage est réversible (`maxChain`, `chainWindow`), sans immunité ni ralenti. Mesure : dans le pire cas scripté (chacun ne presse qu'en défense), il y a 72 retournements en 60 s sans limite, contre 2 puis une projection à 2,5 s avec la limite.
- **Mêmes règles pour le joueur et l'IA.** À phase égale, l'écart mesuré est d'au plus un pas de simulation (8 ms).
- **Valeurs validées en E1 inchangées.** Durées, cadences, relèvement, létalité, lutte, variante D et temps de réaction : un test compare les réglages E1 et E2, clé par clé. Rien n'est modifié sous `Content/` ou `Mods/`, la garde thermique n'est pas régénérée, et les profils livrés sont identiques.
- **Preuves.** 1 157 tests, 0 échec : les 1 061 tests de `541b066` sans modification, et 96 nouveaux, dont 6 sondes. Mutations : 44 au total ; à la première passe, 37 tuées, 7 survivantes et 1 mutation compilée à tort (§ 8) ; à la passe finale, **44 sur 44** tuées. CI réelle sur Linux, Windows et macOS. Captures dans ce dossier.
- **Arbitrages au porteur** : § 10. Les principaux portent sur le mode par défaut du retournement, sa létalité après coup, l'interface de demande et le timbre des sons.

## 1. Périmètre et garanties

| Exigence | Ce qui est fait |
|---|---|
| Nouvelle branche depuis `541b066`, PR brouillon vers la branche E1 | `claude/project-thread-2wsw8p`, PR vers `claude/project-thread-rw8br4` ; #28, #29, #32 et #33 ne sont pas touchées |
| Opt-in pack ACTION, profils livrés et garde thermique inchangés | tout est dans le pack `tools/Prototypes/action03e2`, posé sur `action03` et `action03e1` ; les nouveautés du moteur sont **neutres par défaut** (`duo.allowed` = toutes les configurations, `counters.reversal.mode` = `off`, `counters.kneel.recoverSeconds` = 0, `feedback` vide), si bien que les packs E0 et E1 se comportent exactement comme à `541b066` (leurs tests passent sans modification) |
| Valeurs E1 validées intactes | `The_E2_pack_changes_no_value_validated_in_E1` compare les réglages E1 et E2 sans les clés E2 : identiques |
| Pas de niveaux de difficulté globaux ni d'arts martiaux | rien de tel dans ce lot |
| Aucune mécanique écartée réintroduite, pas de QTE, pas de ralenti, pas d'immunité | le retournement reste décidé par la jauge de pressions ; le monde continue ; un tiers peut frapper le nouvel attaquant pendant sa mise en place (test) |
| Aucun asset de jeu existant | huit sons synthétisés par `tools/make_sounds.py` (oscillateurs, bruit, filtres résonants, graines fixes), licence CC0 dans `assets/LICENSE.md` ; aucun autre asset ajouté |
| NOCT, SIGNAL, LEVEL-04, IA-02B | non touchés (aucun fichier de ces lots modifié) |

## 2. Double immobilisation retirée

### 2.1 Ce qui change

`DuoSettings.Allowed` (`duo.allowed`) liste les configurations utilisables. `GroundSystem.Plan` saute toute configuration qui n'y est pas, quelle que soit sa provenance. Le pack E2 donne `["lateralPair", "holdAndStrike"]` et des listes par position sans `doubleHold`. La touche `V` ne fait plus défiler que les configurations permises : libre, latéraux, maintien et frappeur, puis libre.

Mesures ([`e2_1`](mesures/e2_1_duos_e2.txt)), deux voyous sur le joueur :

| Premier attaquant, préférence | E1 (préréglage `e1`) | E2 |
|---|---|---|
| latéral, aucune | lateralPair | lateralPair |
| à califourchon, aucune | holdAndStrike | holdAndStrike |
| latéral, `doubleHold` demandé | doubleHold | **lateralPair** |
| à califourchon, `doubleHold` demandé | doubleHold | **holdAndStrike** |

Repli selon la place : contre un mur, le maintien et frappeur s'applique ; dans un couloir sans place, le second attend, comme en E1. Les tests `Action03E2PairTests` le vérifient. La lutte et les contre-attaques d'un duo restent celles d'E1, au pas près (`The_pair_struggles_and_counters_as_in_E1`).

### 2.2 Anciennes données et compatibilité

- **Pack E1 seul** (`--mod action03 --mod action03e1`) : inchangé. `allowed` vaut par défaut toutes les configurations, et la scène `a03e1_double` forme toujours une double immobilisation.
- **Pack E2 chargé** : les données E1 qui nomment la double immobilisation restent chargeables sans avertissement, mais deviennent inertes. Cela concerne `duo.preferByLevel.a03e1_double`, les listes E1 (remplacées) et `--ground-duo doubleHold`. La scène `a03e1_double` forme alors deux latéraux (test `The_E1_double_hold_scene_falls_back_under_E2`).
- **Code** : la configuration `doubleHold`, ses places à genoux, son rôle « holder » et sa position `lateralHold` sont conservés. Les autres configurations s'en servent (la position `lateralHold` reste celle des animations `bite`), et le comparateur `e1` en a besoin.

## 3. Coup bas : retour sonore, pose et récupération

### 3.1 Déroulé ([`e2_2`](mesures/e2_2_coup_bas_e2.txt))

Le joueur se dégage d'un voyou latéral à 6 pressions/s :

| Instant | Simulation (événement) | Présentation |
|---|---|---|
| 1,008 s | `CounterAttack(kneel)`, une seule fois | impact sourd et voix de douleur (une variante de chaque), étiquette « À GENOUX », pose à genoux, mains à l'entrejambe, balancement |
| +2,40 s | aucun événement (phase de présentation) | il se redresse, les mains s'écartent, le balancement cesse |
| +3,000 s | `CounterRecovered(kneel)`, une seule fois | souffle et petit grognement de relèvement |

La durée à genoux reste de 3 s : la phase de récupération (`counters.kneel.recoverSeconds`, 0,6 s) ne modifie que l'affichage.

### 3.2 Variantes et répétition

`CuePicker` (moteur, présentation) choisit une variante par couche (impact, voix, relèvement). Il ne rejoue jamais la même deux fois de suite, n'émet plus rien si la même indication a sonné il y a moins de `minInterval` (0,6 s), et utilise sa propre graine, sans toucher aux tirages du monde. Il est remis à zéro à chaque nouvelle tentative. Sur 300 tirages, chaque variante sort entre 25 % et 50 % des fois. Trois coups bas en moins de 0,5 s ne font entendre qu'une indication (`e2_2`, tests `A_cue_does_not_pile_up…`).

### 3.3 Identifiants logiques et table remplaçable

```json
"feedback": {
  "counter.kneel": {
    "impact": ["sound.a03e2.lowblow_1", "sound.a03e2.lowblow_2", "sound.a03e2.lowblow_3"],
    "voice": ["sound.a03e2.pain_1", "sound.a03e2.pain_2", "sound.a03e2.pain_3"],
    "recover": ["sound.a03e2.recover_1", "sound.a03e2.recover_2"],
    "minInterval": 0.6, "volume": 1
  }
}
```

Les identifiants renvoient aux fichiers du pack (`assets.json`). Pour remplacer un son, il suffit de mettre un autre fichier sous le même identifiant, ou de changer la table, sans toucher au code. Les clés valides sont une par contre-attaque (`counter.kneel`, `counter.projection`…). Une indication sans aucun son, comme dans les préréglages `e1` et `coup-bas-son-e1`, rend le son E1. Le validateur signale une clé inconnue, un identifiant vide et un son introuvable.

### 3.4 Distinction entre retour audio et bruit de simulation

Les sons sont joués par `PlayScreen` à partir d'événements de la simulation. Ils n'appellent jamais `EmitNoise`, et seul `NoiseMade` alerte l'IA. Le test `The_feedback_adds_no_noise_and_changes_nothing_in_the_simulation` joue le même duel en E1 et en E2 : même suite d'événements (bruits compris), mêmes positions, mêmes états. Mesure `e2_2` : 0 bruit entendu par l'IA en 12 s, en E1 comme en E2.

### 3.5 Provenance et crédibilité des sons

Les sons sont synthétisés de toutes pièces par [`tools/make_sounds.py`](../../../tools/Prototypes/action03e2/tools/make_sounds.py) (bibliothèque standard Python seulement, graines fixes, régénérables à l'octet près) :

- **impact** : sinusoïde grave descendante, souffle de bruit étouffé et froissement de tissu ;
- **voix** : train d'impulsions glottiques à hauteur variable passé dans des formants de voyelles (« ouf » bref, « hnnngh » nasal et étranglé, « aagh » grave qui se brise), avec du souffle et de la rugosité ;
- **relèvement** : expiration filtrée et court grognement.

Spectrogrammes : [`e2_sons_spectrogrammes.png`](e2_sons_spectrogrammes.png). **Limite déclarée** : les sons n'ont pas pu être écoutés dans l'environnement de travail. Ils sont vérifiés par leur forme (durée, enveloppe, formants visibles sur les spectrogrammes), pas à l'oreille. Ce sont des substituts crédibles mais synthétiques ; une voix enregistrée originale pourra les remplacer par simple échange de fichiers.

## 4. Retournement à califourchon

### 4.1 Règle

Le retournement s'applique quand le défenseur d'un duel gagne (jauge à 0) contre un attaquant dont la position figure dans `reversal.positions` (à califourchon), et qu'il le veut :

- en mode **contextuel**, toujours ;
- en mode **sur demande**, s'il l'a demandé.

Dans ce cas :

1. L'attaquant tombe au sol, **conscient**, à l'endroit où le corps du défenseur reposait, dans la même orientation. Il lâche son arme selon la règle habituelle d'une chute.
2. Le défenseur se relève dans le même mouvement, sans le temps de relèvement habituel, et s'assoit sur lui. Il exécute avec l'arme qu'il tient, par les règles normales de cette arme, l'animation à califourchon de cette arme.
3. Une fois en place, la lutte reprend : même jauge, même règle, rôles inversés, départ à califourchon (0,5, soit 5 pressions d'avance), ou `reversal.start` si cette valeur est réglée.

Aucune pression ne passe d'un rôle à l'autre : les deux rôles changent, une pression en attente est abandonnée, et la nouvelle lutte ne compte que les pressions faites après son début (test `No_press_carries_over…`). La touche de lâcher prise est ignorée pendant 0,4 s après le retournement (`letGoGuard`), parce que c'était la touche de demande du défenseur.

Il n'y a pas de mort automatique : sans pression, la jauge ne bouge pas et aucun coup ne porte (test `Nobody_dies_of_a_reversal…`). Le nouvel attaquant achève seulement s'il gagne la nouvelle lutte, et le nouveau défenseur peut se dégager ou retourner à son tour.

### 4.2 Conditions et replis ([`e2_6`](mesures/e2_6_replis_e2.txt))

Chaque condition non remplie donne la contre-attaque E1, et un événement `ReversalDeclined` en indique la raison.

| Condition | Raison | Repli |
|---|---|---|
| duel seulement (pas de duo) | `pair` | contre-attaques E1 du duo (le duo n'est jamais retourné : pas de retournement simultané) |
| attaquant à califourchon | `position` | coup bas, projection… selon la position (E1) |
| les deux d'une anatomie listée (humain), attaquant renversable | `anatomy` | contre-attaque E1 |
| ni l'un ni l'autre blessé | `wound` | contre-attaque E1 |
| défenseur conscient | `unconscious` | contre-attaque E1 |
| arme du défenseur avec un coup à califourchon | `weapon` | contre-attaque E1 |
| aucun hostile du défenseur, debout et libre, à moins de 48 u | `thirdParty` | projection E1 |
| place à califourchon libre et 24 u pour rouler d'un côté au moins | `room` | projection E1 |
| chaîne non dépassée | `chain` | projection E1 |

Un personnage au sol ou un allié du défenseur n'est pas un tiers (tests). Les murs livrés sont plus minces qu'une case : dans un couloir d'une case de haut, il reste assez de place pour rouler ; avec `room` à 40 u, il n'y en a plus (`e2_6`).

### 4.3 Terminaison des bascules ([`e2_4`](mesures/e2_4_boucles_e2.txt))

Les bascules naturelles sont rares. Le plus rapide gagne dans les deux rôles. À cadence égale entre deux IA (2, 3 ou 4/s), le premier défenseur ne gagne jamais (indécision connue d'E1, arbitrage A1 d'E1). Avec 2,5/s contre 2/s, on compte 1,1 retournement en moyenne et 2 au plus. Au-delà (3/s ou 4/s contre 2/s), il y a un seul retournement, puis l'achèvement. Le pire cas est celui où chacun ne presse vite qu'en défense : il y a alors 72 retournements en 60 s sans limite.

Le mécanisme est le suivant : au troisième retournement entre les deux mêmes en moins de `chainWindow` (10 s) l'un de l'autre, la victoire donne la projection E1 (2 retournements, puis projection à 2,5 s dans le même pire cas). La projection sépare les deux sans immunité ni ralenti. Le mécanisme est réversible : `maxChain` 0 le supprime (préréglage `retournement-sans-limite`), et la chaîne repart de 1 après la fenêtre (test).

### 4.4 Joueur et IA ([`e2_5`](mesures/e2_5_symetrie_e2.txt))

La même fonction décide pour tout le monde (`ReversalBlock`, `TryReverse`). Le même duel, défendu à la même cadence par le joueur ou par une IA, donne un retournement à 2,458 s contre 2,450 s (4/s), à 1,375 s contre 1,367 s (6/s) et à 0,808 s contre 0,808 s (10/s). L'écart d'un pas vient de l'ordonnancement des pressions de l'IA, comme en E1. L'IA retourne le joueur par les mêmes règles (test `The_player_and_the_AI_reverse_by_the_same_rules_and_timings`, scène `a03e2_retournement_ia`).

### 4.5 Comparaison avec la projection E1 ([`e2_3`](mesures/e2_3_retournement_joueur_e2.txt))

Joueur au sol, voyou à mains nues à califourchon (IA à 2/s), 40 graines. Le joueur presse à cadence régulière tout du long :

| Cadence | E1 : projection | E2 : retournement |
|---|---|---|
| 2/s | indécis à 30 s | indécis à 30 s |
| 3/s | dégagé, fin à 5,1 s en moyenne ; le voyou se relève (3,55 s plus tard) | 40/40 retournés, **voyou achevé 40/40** en 12,4 s |
| 4/s | 2,6 s | 40/40, achevé en 5,3 s |
| 6/s | 1,6 s | 40/40, achevé en 3,2 s |
| 10/s | 0,8 s | 40/40, achevé en 1,7 s |

À lire : un joueur qui continue de presser après un retournement achève presque toujours l'agresseur. La projection E1 le laissait en vie et revenir 3,55 s plus tard. Le retournement transforme donc une défense réussie en une attaque gagnée d'avance quand le joueur est plus rapide. Ce n'est pas une mort automatique, puisque le joueur peut lâcher prise, mais c'est un changement de létalité perçue → **arbitrage R1**.

### 4.6 Choix explicite et choix contextuel

| | Contextuel | Sur demande |
|---|---|---|
| Joueur | rien à faire : retournement dès que possible | touche de lancer (clic droit) pendant qu'il est maintenu : « retourner : OUI / non », bascule ; la pression n'a aucun autre effet (pas de lancer ni de ramassage) |
| IA | dès que possible | tirage `aiChance` (1 par défaut, 0,5 dans `retournement-explicite`) au début de la lutte |
| Avantage | lisible et immédiat, sans nouvelle touche | choix tactique réel (projection pour fuir, retournement pour achever) |
| Risque | plus de choix : la défense réussie mène toujours à la lutte suivante | une touche de plus à apprendre ; le clic droit est aussi la touche de lâcher prise en attaque (protégé par `letGoGuard`) |

L'interface définitive n'est pas fixée : la scène de retournement est en mode contextuel, et `T` passe des réglages à `off`, à `contextual`, à `explicit`, puis revient aux réglages.

## 5. Scènes d'essai

| Scène | Ce qu'elle montre |
|---|---|
| `a03e2_duo` | deux voyous : latéraux ou maintien et frappeur (`V`), plus de double immobilisation |
| `a03e2_coup_bas` | `K`, puis presser vite : à genoux, mains à l'entrejambe, sons, relèvement ; deux voyous endormis plus loin |
| `a03e2_retournement` | `K`, puis presser vite : le joueur retourne le voyou assis sur lui, puis lutte à son tour (contextuel) |
| `a03e2_retournement_ia` | `J` : le rival rapide (4/s) est mis au sol, le voyou s'assoit, le rival le retourne et l'achève |
| `a03e2_coin` | le joueur dans un coin : retournement ou repli selon la place |
| `a03e2_armes` | couteau à califourchon (retourné, le couteau tombe), batte de côté (pas de retournement : coup bas) |
| `a03e2_tiers` | un voyou endormi tout près : pas de retournement, projection |

Captures (Linux, xvfb, autopilote `--passive --mash 6`, rival déclenché par `--ground-rival 0.5`) : [`e2_scenes.jpg`](e2_scenes.jpg), extraits recadrés à l'échelle 1 de six moments (duo latéral, coup bas dans le duo, coup bas seul, joueur sous l'attaquant, retournement par le joueur, retournement IA contre IA). Gros plan de la pose à genoux, mains à l'entrejambe : [`e2_coup_bas_pose.png`](e2_coup_bas_pose.png). Le bandeau du haut de chaque scène affiche le mode de retournement (`retournement: contextuel [T]`).

![Scènes E2](e2_scenes.jpg)

## 6. Décisions techniques mineures (autonomie, réversibles)

1. **Pack séparé `action03e2` posé sur `action03e1`** : son `ground.json` est fusionné par-dessus ; E1 reste jouable seul, et le préréglage `e1` le reproduit dans les scènes E2.
2. **Neutralité par défaut** de toutes les nouveautés du moteur, pour que les packs E0 et E1 restent identiques.
3. **`duo.allowed`** plutôt qu'une suppression de code : le comparateur E1 et les états génériques restent.
4. **Contre-attaque `reversal`** rangée dans `counters`, puisqu'il s'agit d'une variante de contre-attaque, avec une raison publique pour chaque repli (`ReversalDeclined`).
5. **Événement `CounterRecovered`** émis une fois à la fin de toute contre-attaque à durée finie (sauf le retournement) : il sert au son de relèvement, et il est utilisable par d'autres présentations.
6. **`CuePicker` dans `TopDown.Core.Presentation`** : la logique de variantes est testable sans audio.
7. **Touche `T` et `--ground-reversal`** pour le mode de retournement ; **clic droit** pour la demande (libre quand on est maintenu au sol).
8. **Le perdant tombe conscient** (chute forcée à 0 s d'inconscience, quelle que soit la cause « melee »), pour qu'il puisse résister.
9. **Relèvement direct du gagnant** (`Actor.RollOver`) : il passe du sol à l'action sans le temps de relèvement, car le roulé et la mise en place sont un seul mouvement.
10. **Place pour rouler** (`reversal.room`, 24 u d'un côté au moins) comme définition de « placement impossible », et rival rapide (`a03e2_rival`, 4/s) pour la scène IA, réglé dans `ground.json` du pack uniquement.

## 7. Vérifications

| Point du mandat | Où |
|---|---|
| Double immobilisation retirée partout (sélection, touches, préréglages E2) | `Action03E2PairTests`, `The_double_hold_is_not_playable_in_E2…`, § 2 |
| Deux latéraux et maintien/frappeur conservés, repli selon la place | `Against_a_wall…`, `In_a_corridor…`, `e2_1` |
| États génériques conservés, E1 non altéré, anciennes données | `The_E1_comparator_still_forms_a_double_hold`, `The_E1_double_hold_scene_falls_back_under_E2`, § 2.2 |
| Son du coup bas une seule fois à l'événement, relèvement | `The_low_blow_is_announced_once…`, `A_second_low_blow…`, `e2_2` |
| Pose à genoux lisible, mains à l'entrejambe, récupération | `WorldRenderer.DrawKneeling`, `The_last_moments_on_its_knees…`, captures |
| Variantes, pas de répétition intrusive | `The_variants_never_repeat…`, `A_cue_does_not_pile_up…` |
| Identifiants logiques, table remplaçable, provenance | § 3.3, § 3.5, `The_low_blow_cue_names_original_sounds_of_the_pack` |
| Audio ≠ bruit de simulation, non-régression de la perception IA | `The_feedback_adds_no_noise…`, `e2_2` |
| Retournement : inversion des rôles et des ancrages, pas de mort automatique, résistance | `Action03E2ReversalTests` (inversion, ancrages, résistance, achèvement) |
| Comparaison avec la projection E1 ; choix explicite ou contextuel | § 4.5, § 4.6, `e2_3` |
| Commandes de base préservées, pas de conflit d'entrée | `In_explicit_mode_the_player_asks…`, `Just_after_a_reversal_the_let_go_key…` |
| Opt-in, pas de retournement par défaut | `Off_by_default…`, `The_double_hold_is_not_playable_in_E2_and_the_reversal_is_opt_in` |
| Replis (placement, tiers, arme, anatomie, blessure, inconscience) | § 4.2, tests de repli, `e2_6` |
| Boucles mesurées, terminaison réversible sans immunité ni ralenti | § 4.3, `A_third_reversal_in_a_row…`, `A_reversal_gives_no_invulnerability…`, `e2_4` |
| Règles symétriques joueur/IA | § 4.4, `e2_5` |
| Pas de retournement simultané en duo | `A_pair_is_never_reversed…` |
| Interruptions | `A_third_party_killing_the_new_victim…`, `A_reversal_gives_no_invulnerability…`, `A_request_does_not_outlive…` |
| Déterminisme | `The_reversal_is_deterministic` |
| Jeu livré inchangé, valeurs E1 intactes | `The_E2_pack_changes_no_shipped_definition`, `The_E2_pack_changes_no_value_validated_in_E1`, tests E0 et E1 inchangés |

## 8. Tests automatisés et mutations

**1 157 tests, 0 échec** :

- les 1 061 tests de `541b066`, sans modification ;
- 90 tests E2 (`Action03E2Tests.cs`, `Action03E2PackTests.cs`, aides dans `Action03E2Support.cs`) ;
- 6 sondes (`Probes/Action03E2Probes.cs`, inertes sans `PAIN_PROBE_OUT`).

**Mutations.** Le script [`mesures/mutations_script.py`](mesures/mutations_script.py), placé hors du moteur, applique chaque mutation, reconstruit, lance les tests `Action03` puis restaure le code. Les 44 mutations couvrent :

- la liste des configurations permises et sa valeur par défaut ;
- l'annonce de fin et sa remise à zéro ;
- la fenêtre de récupération et la clé de pose ;
- les variantes, le délai minimal entre deux indications et la remise à zéro ;
- les modes de retournement et leurs sources ;
- la demande du joueur et le tirage de l'IA ;
- chaque condition de repli ;
- la chaîne et sa fenêtre ;
- l'échange des ancrages, la garde de lâcher prise, le départ de la nouvelle lutte, le relèvement direct et la chute consciente ;
- la validation.

Résultats :

- **Première passe** ([`mutations_1_premiere_passe.txt`](mesures/mutations_1_premiere_passe.txt)) : 45 mutations essayées, dont 7 survivantes et 1 qui ne compilait pas. Cette dernière, « pas de place nécessaire », laissait une fonction locale inutilisée, ce qui est une erreur de compilation dans ce dépôt ; le script d'E1, repris tel quel, prenait ce cas pour une survivante. La détection est corrigée et la mutation réécrite. Les 7 survivantes sont : annonce de fin non réarmée, fenêtre de récupération doublée, brute retournable, personnages au sol comptés comme tiers, alliés comptés comme tiers, chute du perdant par la cause par défaut, et report des pressions.
- **Corrections.** Un test a été ajouté pour chacune : second coup bas sur le même attaquant, fenêtre vérifiée à 2,3 s, contre-attaque de la brute identique à E1, tiers au sol, allié proche, cause « melee » assommante. La duplication du calcul de la fenêtre a été supprimée (`PoseKeys` utilise `Recovering`). La mutation « report des pressions » était **équivalente** : la ligne était redondante avec l'abandon des pressions à chaque changement de rôle (`SchedulePress`), elle a donc été retirée du code et de la liste, d'où 44 mutations.
- **Passe finale** ([`mutations_2_finale.txt`](mesures/mutations_2_finale.txt)) : **44 sur 44 tuées**. Deux motifs avaient été rendus caducs par le nettoyage du code : M08 (clé de pose de récupération) ne trouvait plus son texte après la factorisation par `Recovering`, et M42 (`if (false)`) produisait du code inaccessible, refusé à la compilation. Les deux motifs ont été réécrits et rejoués seuls ; ils sont tués (fin du journal).

La présentation (sons joués par `PlayScreen`, dessin de la pose, bandeau) n'est pas couverte par des tests unitaires, faute de périphérique graphique et audio en CI. Elle est vérifiée par les captures et le protocole macOS.

## 9. Limites

- **Sons non écoutés** (§ 3.5). Les sons sont synthétiques et crédibles sur le papier. Le timbre et le volume sont à juger à l'oreille (arbitrage R4).
- **Animations de substitution.** La pose à genoux et le roulé sont dessinés avec les sprites existants, les mains étant deux petits blocs de couleur. Il n'y a pas d'animation de roulé : le perdant est replacé au sol et le gagnant glisse à califourchon en environ 0,1 s. Les clés de pose `counter.kneel.recover` et suivantes sont prêtes pour de vraies animations.
- **Les murs livrés sont plus minces qu'une case**, donc le repli faute de place est rare dans les scènes : un couloir d'une case laisse 24 u. Il se déclenche avec `room` plus grand, ou contre des murs pleins (tests).
- **Mode sur demande et autopilote.** L'autopilote des captures ne demande pas le retournement : ce mode se vérifie au clavier.
- **Indécision à cadence égale** (A1 d'E1) : elle reste, et c'est elle qui rend les bascules naturelles rares.

## 10. Arbitrages restant au porteur

- **R1. Létalité après un retournement.** Un joueur plus rapide achève presque toujours l'agresseur retourné (§ 4.5), alors que la projection E1 le laissait vivant. Pistes : garder ; donner au retourné un départ plus favorable (`reversal.start` à 0,3 ou 0,4) ; ou ne pas permettre l'achèvement juste après.
- **R2. Mode par défaut du retournement.** Il est désactivé, sauf dans les scènes. Faut-il le rendre contextuel partout, sur demande partout, ou garder la projection ?
- **R3. Interface de demande.** Clic droit en bascule (actuel), maintien d'une touche, direction, ou demande seulement au moment de gagner ? Et l'IA : `aiChance` 1, 0,5, ou dépendant de la situation ?
- **R4. Sons du coup bas.** Timbre, volume (`volume` 1), délai minimal (0,6 s), et faut-il une voix différente par type de personnage (table par personnage) ?
- **R5. Limite de chaîne.** Deux retournements dans une fenêtre de 10 s (puis projection) : suffisant, trop strict ?
- **R6. Tiers et place.** Un hostile debout à moins de 48 u empêche le retournement ; 24 u sont nécessaires pour rouler. Ces seuils sont-ils bons ? Faut-il les étendre à d'autres positions (latéral maintenu) ?
- **R7. Pose et récupération.** 0,6 s de redressement sur les 3 s : est-ce lisible ? Les mains à l'entrejambe se voient-elles assez en vue de dessus ?

## 11. Protocole manuel macOS

Prérequis : SDK .NET 10.

```bash
git fetch origin claude/project-thread-2wsw8p
```

```bash
git checkout claude/project-thread-2wsw8p
```

```bash
dotnet build TopDown.slnx -c Release
```

Pour lancer une scène, remplacer le nom du niveau :

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --mods tools/Prototypes --mod action03 --mod action03e1 --mod action03e2 --level a03e2_retournement
```

Touches, avec le pack seulement :

- `Espace` ou clic gauche : presser ;
- clic droit : lâcher prise en attaque, ou demander le retournement quand le joueur est maintenu au sol (mode sur demande) ;
- `T` : mode de retournement (réglages de la scène, `off`, `contextual`, `explicit`) ;
- `V` : configuration du duo (libre, latéraux, maintien et frappeur) ;
- `N` : préréglage suivant ;
- `G` : règles du prototype ou règles de base ;
- `K` : chute consciente ;
- `L` : chute assommée ;
- `J` : IA attaquée ;
- `R` : recommencer.

1. **Duo.** `a03e2_duo`, puis `K` : le second rejoint en latéral. Faire défiler `V` : la double immobilisation n'apparaît plus. Comparer avec `N` jusqu'à `e1`.
2. **Coup bas.** `a03e2_coup_bas`, puis `K`, puis presser vite (4/s ou plus). Attendu : un impact sourd et une voix, une seule fois ; « À GENOUX » ; mains à l'entrejambe ; il se redresse vers 2,4 s ; souffle de relèvement à 3 s. Recommencer plusieurs fois pour entendre les variantes. Comparer avec `--ground-preset coup-bas-son-e1`.
3. **Retournement joueur.** `a03e2_retournement`, puis `K`, puis presser vite : le joueur passe dessus, et le bandeau montre « FINIR ». Cesser de presser : rien ne se passe, pas de mort. Presser : achèvement. Ou laisser le voyou presser : il se dégage, ou retourne à son tour.
4. **Sur demande.** Même scène avec `--ground-reversal explicit` (ou `T`). Sans clic droit : projection. Clic droit (« retourner : OUI ») puis presser vite : retournement.
5. **IA contre IA.** `a03e2_retournement_ia`, puis `J`.
6. **Coin, armes, tiers.** `a03e2_coin`, `a03e2_armes` (couteau à califourchon, batte de côté), `a03e2_tiers`.
7. **Bascules.** `--ground-preset retournement-sans-limite` et `--ground-preset retournement-explicite`.
8. **Non-régression.** Ni E2 ni E1 ne doivent apparaître sans les packs :

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --level warehouse
```

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile noct
```

E1 seul, pour comparer :

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --mods tools/Prototypes --mod action03 --mod action03e1 --level a03e1_double
```

Sans clavier : `--passive --mash 6` (le joueur presse au sol), `--ground-reversal <mode>`, `--ground-rival <secondes>`, `--ground-preset <nom>`.

À noter pendant l'essai : la lisibilité des deux configurations restantes ; si le coup bas « se sent » (son, pose) sans devenir pénible ; si le retournement est compréhensible et désirable ; contextuel ou sur demande ; et ce qui doit arriver après un retournement (R1).

## 12. Reproduire, inventaire du diff

```bash
PAIN_PROBE_OUT=/tmp/e2 PAIN_PROBE_TAG=e2 dotnet test tests/TopDown.Tests -c Release --filter "FullyQualifiedName~Action03E2Probes"
```

```bash
dotnet test tests/TopDown.Tests -c Release --filter "FullyQualifiedName~Action03"
```

```bash
python3 tools/Prototypes/action03e2/tools/make_sounds.py
```

```bash
python3 tools/Prototypes/action03e2/tools/make_scenes.py
```

| Fichier | Nature |
|---|---|
| `src/TopDown.Core/Ground/GroundSettings.cs` | `duo.allowed`, `counters.reversal`, `counters.kneel.recoverSeconds`, `feedback` (neutres par défaut) |
| `src/TopDown.Core/Ground/GroundState.cs`, `GroundSystem.cs` | filtre des configurations, fin de contre-attaque, retournement (conditions, chaîne, inversion), demande du joueur et de l'IA, garde de lâcher prise, clé de pose de récupération |
| `src/TopDown.Core/World/Actor.cs`, `Combat.cs`, `Events.cs` | `RollOver`, `BeginReversal`, `AstrideAnimations` ; événements `CounterRecovered`, `Reversed`, `ReversalDeclined` |
| `src/TopDown.Core/Presentation/CuePicker.cs` | choix des variantes sonores |
| `src/TopDown.Content/ContentValidator.cs` | validation des nouvelles valeurs et des sons |
| `src/TopDown.Desktop/…` (`PlayScreen`, `GroundHud`, `WorldRenderer`, `GameHost`, `Program`) | sons, pose à genoux avec mains et redressement, bandeau et demande, touche `T`, `--ground-reversal`, `V` filtrée |
| `tools/Prototypes/action03e2/` | pack d'essai : réglages, préréglages, sept scènes, rival rapide, textes, sons, générateurs |
| `tests/TopDown.Tests/Action03E2*.cs`, `Probes/Action03E2Probes.cs` | tests et sondes |
| `docs/review/action-03-e2/` | ce rapport, mesures, captures, spectrogrammes |

Aucun fichier n'est modifié sous `Content/` ou `Mods/`, ni aucun test existant, instantané de la garde thermique, fichier des packs `action03` et `action03e1`, ou fichier de LEVEL-04, d'IA-02 ou d'ACTION-02.
