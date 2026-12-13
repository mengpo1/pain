# ACTION-03/E1 — Lutte accessible, contre-attaques et achèvements à deux (prototype expérimental)

Mandat : [mengpo1/pain#31](https://github.com/mengpo1/pain/issues/31). Branche `claude/project-thread-rw8br4`, partie de `claude/action-03-e0` figée (`ce6e7b2`, PR #29), **sans** le code d'ACTION-02/E1 (#32). PR brouillon dirigée vers `claude/action-03-e0` pour isoler le delta. **Toutes les valeurs sont des valeurs d'essai ; rien n'est à fusionner sans validation du porteur.**

## 0. En bref

- **Relèvement plus accessible.** Trois pressions distinctes au lieu de cinq (chute libre et après réveil), **une seule** après une lutte gagnée. Toujours aucun relèvement automatique, effort symétrique joueur/IA, plafond de cadence et pression maintenue d'E0 inchangés, durées d'inconscience inchangées (porte bois 2,6 s, métal 3 s, matraque 2,5 s), aucune pression ne compte pendant l'inconscience.
- **Lutte rééquilibrée.** IA standard à 2 pressions/s (E0 : 3), fatigue allégée, coefficients égaux des deux côtés : à force et cadence égales, le défenseur doit faire **3** pressions de plus que l'attaquant en latéral, **4** en maintien latéral, **5** à califourchon, **6** contre deux. Les armes et la brute pèsent moins qu'en E0, où batte, couteau et brute étaient **imbattables** : en E1 tout se repousse, à 3/s (mains nues, batte), 4/s (couteau à califourchon) ou 5/s (brute).
- **Contre-attaques.** Le défenseur qui gagne neutralise l'attaquant au contact selon sa position : **à genoux 3 s** (pose de douleur stylisée), **projeté et assommé 2 s**, ou plus rarement (10 %, latéral seulement, réglable) **jambe touchée** pour de bon (état blessé existant). Le second d'un duo est **déséquilibré 1,5 s**. Le défenseur agit **0,23 s** après sa victoire ; l'attaquant au plus tôt 3 s après. Aucune invulnérabilité, aucune boucle de renversement (délai de réengagement).
- **Exécutions à deux.** Deux attaquants au plus sur un corps, trois configurations (deux frappeurs latéraux ; un maintien et un frappeur ; double immobilisation), un tiers reste libre. Une seule jauge, efforts normalisés agrégés, **bonus collectif +25 %** (chaque pression d'un membre pèse (1 + 0,25)/2). Victime assommée : achèvement sans défense ; réveil : la lutte reprend. Jamais de mort automatique « parce qu'ils sont deux » : seules les pressions décident.
- **Joueur et IA par les mêmes règles** : mesuré au pas près (8 ms d'écart, venant du délai de réaction d'E0).
- **Comparateur E0 intégré** : préréglage `e0` (valeurs E0, sans duo ni contre-attaque), ou le pack `action03` seul. Préréglage `sans-blessure-durable` et neuf autres.
- **Jeu livré inchangé.** Rien sous `Content/` ni `Mods/`, garde thermique verte sans régénération, profils livrés identiques octet pour octet avec et sans le pack.
- **Preuves.** 1 061 tests, 0 échec (dont tous ceux d'E0 inchangés ; 120 nouveaux, 7 sondes) ; **47 mutations, 47 tuées** à la passe finale (9 survivantes à la première, toutes comblées par un test) ; CI Linux/Windows/macOS ; captures des sept scènes.
- **Arbitrages au porteur** : § 8 (égalité durable à cadence égale, seuils armes/brute, jambe, cadence contre un duo, touches, animations).

Captures : [`e1_scenes.jpg`](e1_scenes.jpg) (les sept scènes, trois instants chacune), [`e1_hud_lutte_a_deux.png`](e1_hud_lutte_a_deux.png) (jauge d'une lutte à deux), [`e1_contre_attaques.png`](e1_contre_attaques.png) (« À GENOUX » et « DÉSÉQUILIBRÉ » après la victoire du joueur).

## 1. Périmètre et garanties

| Exigence | Ce qui est fait |
|---|---|
| Nouvelle branche depuis la référence, PR brouillon isolant le delta | branche partie de `ce6e7b2`, PR vers `claude/action-03-e0` ; #25, #28, #29, #32 et IA-02B non touchés |
| Opt-in pack ACTION, profils livrés et garde thermique inchangés | tout est dans le pack `tools/Prototypes/action03e1` (posé sur `action03`) ; les nouveautés du moteur sont **désactivées par défaut** (`counters.enabled`, `duo.enabled`, `pressesAfterEscape = 0`), si bien que le pack E0 seul se comporte exactement comme à `ce6e7b2` (ses 941 tests passent sans modification) |
| Aucune mécanique écartée réintroduite, aucun QTE, pas de ralenti | pressions distinctes seulement ; pas de chronomètre qui décide ; le monde continue pendant la lutte |
| Animations de substitution remplaçables par données | rôles → clés de pose dans `ground.json` (`animations`), voir § 3.6 ; aucun asset ajouté, aucun asset tiré d'un jeu existant |
| Valeurs = valeurs d'essai | toutes dans `ground.json`, commentées, réglables par préréglage |

## 2. Relèvement et lutte à un contre un

### 2.1 Relèvement ([`e1_1`](mesures/e1_1_relevement_e1.txt))

Secondes depuis la chute jusqu'au joueur debout et agissant, pressions régulières :

| Cadence | Objet lancé E0 | E1 | Porte bois E0 | E1 |
|---|---|---|---|---|
| 2/s | 2,62 | **1,62** | 5,12 | **4,12** |
| 4/s | 1,37 | **0,87** | 4,12 | **3,62** |
| 6/s | 1,12 | **0,78** | 3,78 | **3,45** |
| 10/s | 0,82 | **0,62** | 3,42 | **3,22** |

Après une lutte gagnée (latéral, voyou à mains nues) : le joueur agit en **0,36 s à 4/s, 0,21 s à 10/s** (E0 : 1,36 et 0,61 s) ; l'attaquant ne revient qu'**après 3,00 s** (à genoux), ou jamais s'il a la jambe touchée (E0 : 0,61 s, poussé et sonné). Un attaquant qui **lâche prise** n'est pas une victoire : trois pressions restent nécessaires (test `An_attacker_that_lets_go_is_no_win_three_presses_are_needed`).

### 2.2 Avantage net par position

Avec coefficients égaux des deux côtés, la jauge part de `start` et chaque pression vaut 0,1 : l'avantage net de l'attaquant est `start / 0,1` pressions. Latéral 0,3 → **3**, maintien latéral 0,4 → **4**, califourchon 0,5 → **5**, duo 0,6 → **6**. Vérifié par tests (`The_net_advantage_is_three_four_or_five_presses_by_position`, `Against_a_pair_the_net_advantage_is_six_presses`, et la variante « à force et cadence égales »).

### 2.3 Le joueur se défend contre une IA ([`e1_2`](mesures/e1_2_joueur_defend_e1.txt))

Cadence minimale du joueur pour se dégager à 100 % (40 graines, IA irrégulière ±15 %) :

| Attaquant | E0 (IA 3/s) | E1 (IA 2/s) |
|---|---|---|
| voyou mains nues, latéral | 4/s | **3/s** |
| voyou, maintien latéral | 6/s | **3/s** |
| voyou, califourchon | 6/s | **3/s** |
| batte, latéral | 10/s (8/s : 7 %) | **3/s** |
| couteau, califourchon | **jamais** | **4/s** (3/s : indécis à 30 s) |
| brute, latéral | **jamais** | **5/s** |

Sans presser : mort en 3,85 s (latéral), 2,85 s (califourchon) contre 1,64 s en E0 — plus de temps pour réagir.

À **cadence égale** (2/s contre 2/s) : la lutte reste **indécise** au-delà de 30 s (à 120 s : 60 % achevés en 83 s en moyenne, 40 % encore indécis, [`e1_7`](mesures/e1_7_fatigue_cout_e1.txt)). En E0 la fatigue forte faisait lâcher l'IA en 9,7 s. → **arbitrage A1** (§ 8).

### 2.4 Le joueur attaque une IA ([`e1_3`](mesures/e1_3_joueur_attaque_e1.txt))

Latéral : le joueur achève à coup sûr dès 3/s (E0 : 4/s) ; à 2/s, l'IA se dégage dans 70 % des cas, après 28 s en moyenne. C'est un effet de la récupération au repos de la fatigue, qui favorise le rythme irrégulier de l'IA à cadence égale : à documenter, pas à corriger dans ce lot (arbitrage A1). À califourchon : achèvement dès 3/s.

## 3. Exécutions à deux

### 3.1 Formation

Un second attaquant **du même camp que le premier**, libre, à portée (`joinRange` 40 unités, en vue directe sans mur), sans arme à feu chargée (il tire à la place), humain comme le premier et la victime, rejoint une exécution en cours — par la touche d'exécution du joueur ou de lui-même pour l'IA. Il faut que la configuration ait des places libres (aucun mur entre le corps et la place). Un troisième ne peut pas rejoindre : il reste libre d'agir (attendre, frapper, tirer). Sans duo possible, le second attend comme en E0.

### 3.2 Configurations

| Configuration | Premier | Second | Contre-attaque quand le défenseur gagne |
|---|---|---|---|
| `lateralPair` (deux latéraux) | frappe d'un côté | frappe de l'autre | le premier à genoux (ou jambe), le second déséquilibré |
| `holdAndStrike` (maintien + frappeur) | à califourchon, maintient | frappe du côté libre | celui qui maintient est projeté, l'autre déséquilibré |
| `holdAndStrike` (premier latéral) | frappe | s'assoit et maintient | idem : le maintien (le second) est projeté |
| `doubleHold` (double immobilisation) | à genoux d'un côté | à genoux de l'autre | le premier projeté, le second déséquilibré |

Ordre de choix : la touche `V` (ou `--ground-duo`) > la configuration de la scène (`duo.preferByLevel`) > `duo.prefer` > la liste de la position du premier (`duo.configurations`). La première configuration dont les places sont libres l'emporte ; contre un mur, repli sur une autre ; dans un couloir sans place, pas de duo. Un membre qui ne maintient pas sa place (écart > `leash` 30 unités, après 0,5 s pour s'installer), frappé, renversé, tué ou sonné **quitte** le duo ; l'autre continue seul, la jauge ne saute pas. Si le premier part, le second **reprend** la victime et la lutte continue à un contre un ; si les deux partent, la victime est libre au sol (trois pressions).

### 3.3 Jauge et bonus

Une seule jauge, toutes les pressions d'un pas pesées ensemble (aucun avantage d'ordre de mise à jour). Chaque pression d'un membre vaut `pas × position × arme × (1 + bonus)/2 × force / résistance du défenseur`. Deux attaquants pressant comme un seul poussent donc **1,25 fois** plus fort qu'un seul, jamais deux fois. Le défenseur contre un duo rencontre la **moyenne** des résistances des deux, avec le coefficient `duo.defender`. Départ du duo : 0,6 ; un second qui rejoint une lutte déjà engagée déplace la jauge de l'écart des départs (0,6 − départ de la position du premier), sans dépasser 0,85.

Contrôle de la formule ([`e1_5`](mesures/e1_5_symetrie_e1.txt)) : un duo à r pressions/s chacun contre un attaquant seul à 1,25 r, même défenseur, même départ : 14,30 s contre 14,30 s à r = 2 ; 9,53 contre 8,83 à r = 3 ; 6,26 contre 6,08 à r = 4 (l'écart restant vient de la grille des pressions, deux échéanciers décalés contre un seul).

### 3.4 Mesures contre un duo ([`e1_4`](mesures/e1_4_duos_e1.txt))

Deux voyous à 2/s chacun contre le joueur :

| Joueur | Résultat (les trois configurations donnent les mêmes durées : coefficients de position égaux) |
|---|---|
| 0/s | achevé en 1,80 s (seul en E0 : 1,64 s) |
| 2/s | achevé en 8,15 s |
| 3/s | indécis à 30 s |
| 4/s | **dégagé** en 3,55 s ; contre-attaques : à genoux + déséquilibré (36/40), jambe + déséquilibré (4/40) en latéral ; projection + déséquilibré en maintien et double immobilisation |
| 6/s | dégagé en 1,61 s |
| 10/s | dégagé en 0,71 s |

Le rival (une IA d'un autre camp, 2/s) attaqué par un duo est achevé en 7,2 s en moyenne : l'IA défend par les mêmes règles, elle ne presse pas assez vite pour gagner.

### 3.5 Interruptions

Testé, avec un contrôle de cohérence de toutes les références (bourreau, partenaire, lutte, duo) à chaque pas : premier tué → le second reprend ; second renversé → le premier continue seul ; membre écarté de sa place → il quitte le duo ; les deux mis hors de combat → victime libre ; tir direct sur la victime pendant une lutte à deux → **une** mort, **un** événement de score ; règles désactivées en cours de partie → duos terminés proprement ; IA du duo à bout de forces → elle lâche, l'autre continue. Aucun verrou orphelin, aucune double mort.

### 3.6 Présentation et animations de substitution

Bandeau « à deux : … [V] », titre « À DEUX — LATÉRAUX » au-dessus de la jauge, étiquette de contre-attaque au-dessus du personnage (« À GENOUX », « PROJETÉ », « JAMBE TOUCHÉE », « DÉSÉQUILIBRÉ »). Les poses sont des **substituts** dessinés avec les sprites existants (maintien = sprite de monture tendu, à genoux = sprite tassé). Chaque rôle a des clés de pose dans `ground.json` :

```json
"animations": { "duo.holder": ["struggle.hold"], "duo.striker": ["struggle.strike"], "struggle.defender": ["struggle.defend"],
                "counter.kneel": ["pain.kneel"], "counter.projection": ["thrown.down"], "counter.second": ["stagger"] }
```

Une animation ajoutée par un pack sous la première clé (par exemple `actor.thug.pain.kneel`) remplace le substitut sans toucher au code ; sinon les clés habituelles puis le substitut s'appliquent (tests `Action03E1PoseTests`).

## 4. Contre-attaques

Choix, dans l'ordre que donne `counters.byPosition` pour la position de l'attaquant au contact : **à genoux** (si son anatomie s'agenouille : humains), **projection** (s'il peut être renversé et s'il y a de la place derrière lui : la brute n'est jamais projetée, un mur empêche la projection), **poussée** E0 en dernier recours. Avant cela, par tirage (`counters.leg.chance` 0,1, positions `["lateral"]`) : **jambe touchée**, l'état blessé existant (il tombe, lâche son arme, rampe, ne se relève jamais) ; un personnage sans blessure possible est projeté à la place.

| Contre-attaque | Effet | Retour de l'attaquant ([`e1_6`](mesures/e1_6_reprise_e1.txt)) |
|---|---|---|
| à genoux | sonné 3 s sur place, pose de douleur | agit après 3,00 s |
| projection | renversé à 320 u/s, assommé 2 s, se relève par l'effort (3 pressions), lâche son arme (règle habituelle) | 3,55 s |
| jambe | blessé pour de bon | jamais |
| second d'un duo | sonné 1,5 s, poussé à 200 u/s | 1,5 s |
| poussée (E0, `sans-contre-attaque`) | poussé, sonné 0,6 s | 0,61 s |

Dans tous les cas le défenseur agit après 0,23 s (une pression, puis debout). Après une contre-attaque, l'attaquant ne peut pas réengager avant la fin de sa neutralisation plus le délai de réengagement d'E0 : pas de boucle « je te renverse, tu me renverses ». Aucune invulnérabilité : un tiers peut frapper le défenseur pendant cette fenêtre (test `The_defender_is_back_in_control_before_any_attacker_can_act_and_without_invulnerability`).

## 5. Décisions techniques mineures (autonomie, réversibles)

1. **Pack séparé `action03e1` posé sur `action03`** : son `ground.json` est fusionné par-dessus celui d'E0 ; E0 reste jouable tel quel (pack `action03` seul), et le préréglage `e0` le reproduit dans les scènes E1.
2. **Préréglage à `null`** : dans un pack dépendant, `"nom": null` retire un préréglage hérité (les quatorze d'E0, variations des valeurs E0, n'auraient plus de sens). Une ligne dans `ContentLoader`.
3. **Fonctionnalités désactivées par défaut** dans `GroundSettings` (contre-attaques, duos, `pressesAfterEscape`) : sans le pack E1, le moteur se comporte exactement comme à `ce6e7b2`.
4. **`GroundSystem.Settle()` en fin de `GameWorld.Step`** : résout les départs de duo survenus pendant le pas (coup, tir), pour que l'état publié soit toujours cohérent.
5. **Perception de l'IA attaquant une autre IA** : `EnemyBrain` ne percevait que le joueur. Sous les règles du sol uniquement (`World.Ground` non nul), une cible non-joueur désignée par `AlertTo` est observée comme le joueur. Inerte sans pack.
6. **`struggle.preferByLevel` et `duo.preferByLevel`** : chaque scène montre sa configuration sans dépendre du hasard de l'animation choisie.
7. **Touches d'essai** `V` (configuration du duo) et `J` (renverse le personnage non ennemi le plus proche et envoie les deux ennemis les plus proches sur lui) ; option `--ground-rival <s>` qui fait agir `J` seule (captures), `--ground-duo <c>`.
8. **Scène `a03e1_ia`** : le joueur est placé derrière les voyous (hors de leur vue) et assez près pour que la caméra montre la scène.

## 6. Vérifications

| Point du mandat | Où |
|---|---|
| 3 pressions libres et après réveil ; 1 après victoire ; aucune pendant l'inconscience | `Action03E1GetUpTests`, § 2.1 |
| Pas de relèvement automatique, effort symétrique, plafond 10/s | tests E0 inchangés, `The_AI_also_gets_up_in_three_presses_at_its_rate` |
| IA 2/s, fatigue allégée, comparaison E0 | `e1_2`, `e1_3`, `e1_7`, préréglages `e0`, `fatigue-e0` |
| Avantage net 3/4/5/6 | § 2.2 |
| Taux de victoire et durées de 2 à 10 pressions/s, deux rôles | `e1_2`, `e1_3`, `e1_4` |
| Armes et brute imbattables examinés | § 2.3 |
| Avantage tactique après victoire, sans invulnérabilité ni boucle | § 4, `e1_6` |
| Deux attaquants au plus, trois configurations, tiers libre | `Action03E1PairTests`, scènes `lateral`, `maintien`, `double`, `groupe` |
| Collisions, places, repli contre un mur | `Against_a_wall_…`, `In_a_corridor_…`, scène `mur` |
| Jauge unique, efforts agrégés, +25 % | § 3.3, `Two_attackers_pressing_like_one_push_a_quarter_harder_not_twice_as_hard` |
| Victime assommée : achèvement sans défense ; réveil : lutte | `A_knocked_out_victim_…`, `A_victim_that_comes_to_under_a_pair_…`, scène `reveil` |
| Pas de mort automatique à deux | `Nobody_dies_of_two_enemies_alone_the_presses_decide` |
| Contre-attaques (genou 3 s, projection 2 s, jambe rare, second 1,5 s) | `Action03E1CounterTests` |
| IA défenseur mêmes règles | `The_player_and_the_AI_defend_by_the_same_rules_against_a_pair`, `e1_5`, scène `ia` |
| Interruptions sans verrou orphelin, double mort ou double score | § 3.5 |
| Animations remplaçables par données | § 3.6 |
| Comparateur E0, préréglages E1 dont sans blessure durable | `Action03E1PackTests` |
| Coût | 1,3 µs par pas dans la scène à quatre adversaires (budget 8 333 µs) |
| Jeu livré inchangé | `The_E1_pack_changes_no_shipped_definition`, garde thermique, tests E0 |

## 7. Tests automatisés et mutations

1 061 tests, 0 échec : les 941 de `ce6e7b2` sans modification, 113 tests E1 (`Action03E1Tests.cs`, `Action03E1PackTests.cs`, aides dans `Action03E1Support.cs`) et 7 sondes (`Probes/Action03E1Probes.cs`, inertes sans `PAIN_PROBE_OUT`).

**Mutations** (script hors du moteur : [`mesures/mutations_script.py`](mesures/mutations_script.py), qui applique chaque mutation, reconstruit, lance les tests `Action03`, restaure). 47 mutations du code E1 (formule du duo, bonus, coefficient et résistance contre un duo, places, laisse, reprise par le second, plafond de deux, anatomies, arme à feu, portée, vue, choix de configuration, contre-attaques et leurs conditions, durées, délai de réengagement, fin de pas, IA, poses, validation).

- Première passe ([`mutations_1_premiere_passe.txt`](mesures/mutations_1_premiere_passe.txt)) : 38 tuées, **9 survivantes** — coefficient du défenseur contre un duo, résistance moyenne (les deux attaquants du test étaient identiques), coup affiché par un membre qui maintient, anatomie de la victime, portée, vue, touche `V`, tirage et positions de la jambe.
- Tests ajoutés pour chacune (attaquants inégaux, coefficient de duo, coups des maintiens, victime non humaine, portée et mur, priorité de `V`, chance infime et position non listée).
- Passe finale ([`mutations_2_finale.txt`](mesures/mutations_2_finale.txt)) : **47 tuées sur 47**.

## 8. Arbitrages restant au porteur

- **A1. Égalité durable à cadence égale.** À 2/s contre 2/s, la fatigue allégée ne départage plus : la lutte peut durer plus de 30 s (E0 : l'IA lâchait en 9,7 s). Pistes : garder (il faut presser plus vite que l'adversaire), réintroduire un lâcher de l'IA à bout de forces, ou un léger avantage d'usure à l'attaquant.
- **A2. Seuils des armes et de la brute.** Couteau à califourchon à 4/s, brute à 5/s, le reste à 3/s. Assez distinct ? Trop facile ?
- **A3. Jambe touchée.** 10 % des victoires contre un attaquant latéral, définitive. Garder, baisser, ou `sans-blessure-durable` par défaut ?
- **A4. Contre un duo.** Il faut 4/s pour se dégager de deux voyous à 2/s (3/s : indécis). Bonus collectif (+25 %) et départ (0,6) à confirmer ; `duo-sans-bonus` et `duo-double` pour comparer.
- **A5. Projection.** L'attaquant projeté lâche son arme (règle habituelle d'un renversement). À garder ?
- **A6. Touches d'essai** `V` et `J`, et lisibilité des étiquettes au-dessus des personnages.
- **A7. Animations.** Les substituts suffisent-ils à l'essai ? Les clés de pose (§ 3.6) sont prêtes pour de vraies animations.

## 9. Protocole manuel macOS

Prérequis : SDK .NET 10.

```bash
git fetch origin claude/project-thread-rw8br4
```

```bash
git checkout claude/project-thread-rw8br4
```

```bash
dotnet build TopDown.slnx -c Release
```

Lancer une scène (remplacer le nom de niveau) :

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --mods tools/Prototypes --mod action03 --mod action03e1 --level a03e1_lateral
```

Touches (avec le pack seulement) : `Espace` ou clic gauche presser ; clic droit lâcher prise ; `G` règles du prototype ↔ règles de base ; `N` préréglage suivant (dont `e0`) ; `B` position préférée ; `V` configuration du duo (libre → latéraux → maintien et frappeur → double immobilisation) ; `K` chute consciente du joueur ; `L` chute assommée ; `J` IA attaquée à deux ; `R` recommencer.

1. **Relèvement.** `a03e1_lateral`, `K` loin des voyous : trois pressions pour se relever. `N` jusqu'à `e0` : cinq.
2. **Deux latéraux.** `a03e1_lateral` : laisser venir les deux voyous, `K`. Attendu : le premier achève, le second rejoint de l'autre côté, bandeau « À DEUX — LATÉRAUX ». Ne rien presser : mort en 2 s environ. Presser vite (4/s et plus) : dégagé, « À GENOUX » sur l'un, « DÉSÉQUILIBRÉ » sur l'autre, debout en une pression.
3. **Maintien et frappeur.** `a03e1_maintien` : même chose ; celui qui est à califourchon est projeté et assommé 2 s.
4. **Double immobilisation.** `a03e1_double`.
5. **Contre un mur.** `a03e1_mur` : le joueur est dans un coin ; la configuration se replie, ou le second attend.
6. **IA attaquée.** `a03e1_ia`, `J` : le rival tombe, les deux voyous l'achèvent à deux ; il lutte par les mêmes règles que le joueur.
7. **Assommé, réveil.** `a03e1_reveil`, `L` près des voyous : achèvement sans lutte. Relancer avec `--ground-preset reveil-rapide` : réveil pendant l'exécution, la lutte commence.
8. **Quatre adversaires.** `a03e1_groupe` : deux au plus sur le corps, le troisième attend, le garde tire.
9. **Préréglages.** `sans-blessure-durable`, `sans-contre-attaque`, `sans-duo`, `duo-sans-bonus`, `duo-double`, `ia-1`, `ia-3`, `fatigue-e0`, `e0`.
10. **Non-régression.** Sans le pack, rien de l'essai ne doit apparaître :

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --level warehouse
```

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile noct
```

Sans clavier : `--autopilot` ou `--passive` (presse à `--mash <n>`/s), `--ground-duo <configuration>`, `--ground-rival <secondes>`, `--ground-preset <nom>`.

À noter pendant l'essai : si trois pressions et une après victoire paraissent justes ; la cadence tenable contre un et contre deux ; la lisibilité des configurations et des contre-attaques ; si la jambe touchée est trop fréquente ; si les égalités durables gênent.

## 10. Reproduire, inventaire du diff

```bash
PAIN_PROBE_OUT=/tmp/e1 PAIN_PROBE_TAG=e1 dotnet test tests/TopDown.Tests -c Release --filter "FullyQualifiedName~Action03E1Probes"
```

```bash
dotnet test tests/TopDown.Tests -c Release --filter "FullyQualifiedName~Action03"
```

```bash
python3 tools/Prototypes/action03e1/tools/make_scenes.py
```

| Fichier | Nature |
|---|---|
| `src/TopDown.Core/Ground/GroundSettings.cs`, `GroundState.cs`, `GroundSystem.cs` | réglages E1 (désactivés par défaut), état des duos et des contre-attaques, règles |
| `src/TopDown.Core/World/Actor.cs` | partenaire d'exécution, `JoinExecution`, reprise de la victime par le second |
| `src/TopDown.Core/World/Combat.cs` | le second prend sa place sans frapper seul ; la touche d'exécution peut rejoindre ; `WoundBy` (jambe) |
| `src/TopDown.Core/World/GameWorld.cs`, `Events.cs` | `Ground.Settle()` en fin de pas ; événements `DuoFormed`, `DuoBroken`, `CounterAttack` |
| `src/TopDown.Core/Ai/EnemyBrain.cs` | rejoindre une exécution ; perception d'une cible non-joueur (règles du sol seulement) |
| `src/TopDown.Core/Presentation/ActorPose.cs` | clés de pose des rôles en tête |
| `src/TopDown.Content/ContentLoader.cs`, `ContentValidator.cs` | préréglage `null` ; validation des nouvelles valeurs |
| `src/TopDown.Desktop/…` (`GameHost`, `Program`, `PlayScreen`, `GroundHud`, `WorldRenderer`) | touches et options d'essai, affichage, poses de substitution |
| `tools/Prototypes/action03e1/` | pack d'essai : réglages, préréglages, sept scènes, rival, textes, générateur |
| `tests/TopDown.Tests/Action03E1*.cs`, `Probes/Action03E1Probes.cs` | tests et sondes |
| `docs/review/action-03-e1/` | ce rapport, mesures, captures |

Aucun fichier sous `Content/` ou `Mods/`, aucun test existant, aucun instantané de la garde thermique, aucun fichier du pack `action03`, de LEVEL-04, d'IA-02 ou d'ACTION-02 n'est modifié.
