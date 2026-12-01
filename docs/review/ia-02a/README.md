# IA-02A : largeur du corps dans les trajectoires autour des meubles (option O2)

## Contexte

- **Mandat :** mengpo1/pain#20.
- **Étude et arbitrages :** mengpo1/pain#15 ([rapport E0](https://github.com/mengpo1/pain/issues/15#issuecomment-7323974776), [arbitrages](https://github.com/mengpo1/pain/issues/15#issuecomment-7324076659), D1 = A et D6 = A).
- **Base :** `main` `1181a45`, vérifiée.
- **Branche :** `claude/ia-02a`.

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
| Corps qui chevauche déjà un peu un meuble | Les lignes qui ne coupent pas la boîte sont acceptées | Il peut s'en éloigner ou le longer, pas s'y enfoncer : l'approche la plus proche du trajet ne descend pas sous la distance de départ |
| Rayon 0 (repli du pathfinder) | Ligne centrale | **Inchangé** : ligne centrale, contact compris |
| Murs, portes verrouillées (3 rayons), meubles non bloquants, portes non verrouillées | | **Inchangés** |
| Lignes de vue et de tir (`Raycast`, `HasLineOfSight`) | | **Inchangées** |

**Fichiers du moteur :**

- `src/TopDown.Core/World/Physics.cs` : `PropsBlockBody`, appelé pour un rayon non nul.
- `src/TopDown.Core/Geometry/Geo.cs` : `DistanceSquaredToRect` et `SegmentRectDistanceSquared`.
  - La distance est exacte. Si le segment et le rectangle se touchent, elle vaut 0. Sinon, les deux formes convexes sont disjointes, et leurs points les plus proches comprennent une extrémité du segment ou un coin du rectangle : on prend le minimum de ces 8 distances.
  - Aucune allocation.
  - Aucune dépendance de `World` vers `Ai`.
  - Rejet rapide : un segment qui manque la boîte agrandie du rayon laisse le corps dégagé.

**Tolérance.** Le seuil de 0,5 unité du prototype n'est pas repris. Il est remplacé par deux éléments :

1. **La règle relative au départ.** Elle traite géométriquement le seul cas qui justifiait une marge : le corps qui chevauche déjà un peu un meuble, comme `ResolveStatic` en laisse dans une foule ou un coin.
2. **Une marge d'arrondi de 0,01 unité** (`ContactSlack`).
   - Les coordonnées du monde restent sous 2 048 ; un `float` y est exact à 0,00025 près.
   - Les calculs de distance n'ajoutent que quelques erreurs de cet ordre.
   - Les tests vérifient la frontière à ±0,02.
   - Avec 0,5, des trajets qui chevauchent jusqu'à 0,5 unité étaient acceptés : la mutation M1 le montre.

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

**Vérification individuelle des 340 positions**, sur la branche **et** sur la référence : [`mesures/demolayout_positions_*.txt`](mesures/).

- Toutes gardent une sortie A\* au centre.
- Un voyou du même rayon placé à chacune, à qui l'on indique la position du joueur (une tuile de sa pièce, à 2 à 4 tuiles), **quitte la tuile et atteint le joueur dans les 340 cas, sur les deux moteurs, à l'identique**.

Ce n'est donc pas une régression de comportement : seule l'assertion reposait sur une sortie fausse.

**Remplacement, sans suppression ni relâchement.** Chaque théorie sépare maintenant trois garanties :

1. **Chemin au centre :** partout, la sortie A\* existe (`HasExit(at, 0)`). C'est désormais exigé aussi pour Action, et plus seulement pour Signal.
2. **Sortie réellement praticable :** partout, une sortie en ligne droite pour le corps, maintenant exacte. Les seules exceptions sont des listes explicites et nommées :
   - `UnderTheTable` : (20,7) et (21,7), au rayon 14 seulement, pour la vérification exhaustive ;
   - `NarrowGapTiles` : 11 tuiles, pour la vérification échantillonnée.

   Avant, seule l'exception des armoires était nommée, et pour Signal seulement.
3. **Mouvement réel :** à **chaque** position d'exception, un voyou de ce rayon quitte la tuile et atteint le joueur en moins de 5 s (`AssertTheyLeaveAndCome`). Le repli sur la ligne centrale n'est pas présenté comme un passage praticable : c'est ce que fait le corps qui est mesuré.

Les mutations M7 à M9 montrent que ces listes et la vérification du mouvement sont nécessaires.

## Positions de repli au centre (étude E0 : 58 dans `demo`, 6 dans `installation` au rayon 9)

Source : sonde `CentreFallbackPlaces`, [`mesures/repli_centre_*.txt`](mesures/).

- **Référence.** La sonde retrouve les **58** positions de l'étude (22, 14 et 22) et les **6** de `installation`. Leurs sorties « corps » ne sont pas dégagées : le meilleur dégagement va de −5,35 à −0,51 unité.
- **Branche.** Ces 64 positions sont toutes en « ligne centrale seule ». S'y ajoutent **28** positions (26 dans `demo`, 2 dans `installation`), dans les mêmes tuiles d'interstice. Leur meilleure sortie chevauchait de 0,02 à 0,42 unité : l'étude les comptait comme dégagées parce qu'elle tolérait 0,5.
- **Mouvement réel.** Pour les **92** positions de la branche, l'A\* trouve un chemin ; un corps placé là quitte sa tuile et atteint une cible de sa pièce, **92/92**. Pour les 64 de la référence, 64/64.

Le repli au centre donne un chemin à l'A\*, pas un passage pour le corps. C'est la physique, en glissant le long des meubles, qui fait sortir le corps, et la sonde le mesure.

## À valider par le porteur : baisse pour le joueur caché derrière la citerne

Source : sonde `HiddenPlayer`, [`mesures/joueur_cache_*.txt`](mesures/). Ce lot ne corrige pas la cachette, conformément au mandat.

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

**Échecs inchangés.** Les 38 poursuites qui n'arrivent toujours pas sont celles de l'étude :

- `offices` : battant de porte et table, 20 cas ;
- `outpost` : cibles derrière la porte verrouillée, 15 cas ;
- `demo` : brute trop lente pour 15 s, 3 cas, au lieu de 4 sur la référence.

## CPU

Source : sonde `Cpu`, [`mesures/cpu_*.txt`](mesures/).

**Protocole.** Les mesures sont séquentielles, dans un seul processus, référence et branche alternées trois fois. Chaque série commence par 500 appels d'échauffement JIT, puis enchaîne 5 répétitions de 2 000 paires aléatoires ; la valeur retenue est la médiane.

| Niveau | `FindPath` r = 10, réf. | `FindPath` r = 10, IA-02A | `CanWalkStraight` r = 10, réf. | `CanWalkStraight` r = 10, IA-02A |
|---|---|---|---|---|
| `demo` | 54,7 à 56,7 µs | 52,0 à 54,3 µs | 0,34 µs | 0,31 à 0,38 µs |
| `installation` | 79,8 à 86,0 µs | 78,7 à 83,2 µs | 0,18 à 0,19 µs | 0,18 à 0,19 µs |
| `warehouse` (48 meubles) | 45,6 à 47,5 µs | 45,4 à 46,1 µs | 2,55 à 2,84 µs | 2,18 à 2,36 µs |

Les autres niveaux suivent la même tendance (voir les fichiers).

**Résultat.** Aucun écart mesurable au-delà du bruit d'une exécution à l'autre.

**Limites.**

- Une seule machine, un conteneur Linux à 4 cœurs, sans isolation du reste du système.
- Les paires aléatoires sont souvent tranchées par les murs avant d'atteindre le test des meubles.
- Le premier niveau mesuré garde des valeurs maximales élevées, malgré l'échauffement.
- Mesure indicative, non bloquante en CI.

## Mutations

Chaque mutation affaiblit volontairement le moteur ou un test remplacé, dans une copie jetable. On relance ensuite `BodyWidthTests` et `DemoLayoutTests`.

| Mutation | Tests en échec (sur 152) |
|---|---|
| M1. Tolérance de 0,5 au lieu de 0,01 (celle du prototype) | 39 : tangence à r − 0,02 (6), arrivée trop proche (6), coins (6), invariant T1 (21 sur 27) |
| M2. Sans la règle relative au départ (seuil r − 0,01 fixe) | 12 : corps au contact ou en léger chevauchement qui s'éloigne (6), mouvement nul (6) |
| M3. Retour à la ligne centrale (référence) | 85 : contrat (36), T1 (27), T2 (8), T3 (8), séries E0 (6), voyou assis (12) |
| M4. Distance segment/rectangle sans le coin haut gauche | 32 : coins (6), T1 (24), distance contre recherche indépendante (1), distance aux coins (1) |
| M5. Rejet rapide sans agrandir la boîte du rayon | 85, comme M3 |
| M6. Rayon 0 traité comme un corps | 5 : rayon 0 (1), `DemoLayoutTests` (4) |
| M7. Tuile (24, 18) retirée de `NarrowGapTiles` | 1 : `No_body_is_shut_in…` (Action, r10) |
| M8. Mouvement réel limité à 0,05 s au lieu de 5 s | 8 : `Around…` (2), `No_body…` (6) |
| M9. Liste `UnderTheTable` vide | 2 : `Around…` (r14, Action et Signal) |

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

Pour la référence : un arbre de travail en `1181a45`, où l'on copie `Geo.cs` (fonction pure seulement), `BodyWidthTests.cs`, `Probes/NavigationProbes.cs` et `Data/`.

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

Aucune erreur ni aucun avertissement dans les journaux. La CI ajoute ses propres fumées sous Linux et macOS.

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
- **`offices` (porte et table), stalker et portes ouvertes, cachette des décombres :** inchangés, hors périmètre.
