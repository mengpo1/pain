# ACTION-03/E4 — Lutte plus courte et stress visuel progressif

Mandat : [mengpo1/pain#43](https://github.com/mengpo1/pain/issues/43). Base : PR #42 figée, `633a6cff40f6abaf0100bc205808714da01eecda` (ACTION-03/E3). Branche : `claude/action-03-e4`. Pack opt-in : `tools/Prototypes/action03e4`, chargé par-dessus `action03`, `action03e1`, `action03e2` et `action03e3`.

Toutes les valeurs numériques sont des valeurs d'essai. Les temps des mesures sont des secondes de simulation (pas de 1/120 s) ; le § 5 dit comment elles se traduisent en temps réel.

## 0. En bref

- **Lutte** : seuls les deux pas changent, à l'identique pour l'attaque et la défense. Trois préréglages comparables en jeu avec `N` ou `--ground-preset` : `e3` (0,10 / 0,10, le comparateur), `e4-125` (0,125 / 0,125) et `e4-15` (0,15 / 0,15). **Valeur par défaut du pack : `e4-125`** (recommandation, § 4). Le porteur tranche.
- Effet mesuré de `e4-125` par rapport à E3, mêmes graines : les luttes disputées durent **20 à 40 % de moins** ; il faut **1 à 2 appuis acceptés de moins** contre un adversaire passif ; aucun cas ne devient plus rapide que 0,21 s (3 appuis au plafond de 10/s).
- **Rouge** : un « danger » nouveau suit la part de jauge de l'adversaire et le duo, jamais le temps passé au sol. Il assombrit les bords rouges, les fait avancer vers le centre et, à forte pression, pose un voile rouge sombre. Il retombe progressivement dès que le joueur reprend l'avantage ou se libère. Le cœur, le tremblement et la pulsation validés en E3 sont inchangés, valeur pour valeur.
- Le rouge se coupe avec `Y` (mode `son` ou `non`) et se règle dans le menu Réglages (« Rouge du stress (au sol) », de 0 à 100 %), ou avec `--stress-red`.
- Réserve #42 « pause » corrigée en une ligne : l'image ne reste plus décalée pendant la pause (mesuré, § 6). Les deux autres réserves sont mesurées et laissées à l'arbitrage (§ 6).
- 1 280 tests verts (37 nouveaux, plus 8 sondes inertes) ; 27 mutations sur 27 tuées.

## 1. Périmètre et garanties

Inchangé par rapport à E3, et vérifié par test (`Action03E4Tests`) :

- départs de jauge 0,30 / 0,40 / 0,50 / 0,60, coefficients de position, force et résistance, armes, fatigue, bonus de duo ;
- modes et effets des contre-attaques, plafond de 10 appuis/s, cadences de l'IA (2/s standard) ;
- temps de réaction et de visée, KO, relevé, létalité ;
- définitions d'acteurs et d'armes, scènes, règles globales (`Action03E4Tests.The_E4_pack_changes_no_definition…`).

Les préréglages des lots précédents (`e1`, `sans-retournement`, `e3-jambe`…) gardent tout, sauf qu'ils prennent les pas par défaut du pack E4 (un préréglage est un calque complet des règles). C'est testé (`The_earlier_presets_keep_everything_but_take_the_default_steps`).

Identités testées :

- avec le préréglage `e3`, le pack E4 joue les scènes E2 **pas pour pas** comme E3 (`With_the_E3_preset_the_game_is_E3_s_step_for_step`, 4 scènes) ;
- l'état du jeu et ses événements sont identiques avec ou sans l'effet rouge (`The_game_is_the_same_with_or_without_the_red`, 3 scènes) ;
- sans ses nouvelles valeurs, le stress E4 donne exactement les valeurs d'E3 : niveau, battements, tremblement et bords (`Without_its_red_the_E4_meter_is_E3_s…`, `Near_the_final_blow_the_E3_stress_is_untouched…`).

Rien n'est ajouté hors du combat au sol : le danger est nul si le joueur n'est pas défenseur d'une lutte ou sous le coup final.

## 2. Lutte plus courte : ce qui change

| Préréglage | `attackerStep` | `defenderStep` | Effort net théorique continu |
|---|---|---|---|
| `e3` | 0,10 | 0,10 | référence |
| `e4-125` (défaut) | 0,125 | 0,125 | −20 % |
| `e4-15` | 0,15 | 0,15 | −33 % |

Les appuis sont entiers : l'écart réel dépend de l'arrondi. Par exemple, en latéral (départ 0,30, coefficient défenseur 1,0), il faut 4 appuis en E3 (0,30 − 3 × 0,10 laisse un reste flottant), 3 avec `e4-125` et 3 aussi avec `e4-15`. Les deux variantes donnent donc souvent le même résultat en latéral et se séparent à califourchon et en duo.

## 3. Mesures

Sondes : `tests/TopDown.Tests/Probes/Action03E4Probes.cs`, inertes sans `PAIN_PROBE_OUT`. Résultats bruts dans `mesures/` : 40 graines par ligne, les mêmes pour les trois variantes, IA du pack (2/s, irrégularité 15 %). « Appuis » désigne les appuis **acceptés** par les règles.

### 3.1 Contre un adversaire actif (IA à 2/s), temps moyen jusqu'au résultat

| Cas | Cadence joueur | E3 | e4-125 | e4-15 |
|---|---|---|---|---|
| Le joueur se défend, latéral, mains nues | 3/s | 2,60 s ± 0,18 | 1,61 s ± 0,15 | 1,61 s ± 0,15 |
| idem | 4/s | 1,33 s | 0,81 s | 0,81 s |
| Le joueur se défend, à califourchon | 3/s | 4,51 s ± 0,26 | 3,51 s ± 0,21 | 2,60 s ± 0,18 |
| idem | 4/s | 2,32 s | 1,81 s | 1,33 s |
| Le joueur perd contre un couteau à califourchon | 2/s | 7,35 s | 5,94 s | 4,95 s |
| Le joueur perd contre une batte en latéral | 2/s | 13,72 s | 11,14 s | 9,19 s |
| Le joueur perd contre une brute en latéral | 4/s | 15,78 s | 13,90 s | 12,33 s |
| Le joueur achève, latéral, IA active | 3/s | 6,57 s | 5,46 s | 3,51 s |
| idem | 4/s | 3,27 s | 2,32 s | 1,81 s |
| Le joueur achève à califourchon au couteau | 2/s | 5,87 s | 4,31 s | 3,10 s |
| Le joueur achève avec une batte en latéral | 2/s | 14,28 s | 9,98 s | 7,57 s |
| Duo (2 × 2/s) contre le joueur, il perd | 2/s | 8,15 s | 6,47 s | 5,46 s |
| Duo contre le joueur | 3/s | **indécis 100 %** (30 s) | libre 72 %, 16,9 s, indécis 27 % | libre 100 %, 7,56 s |
| idem | 4/s | 3,55 s | 2,83 s | 1,87 s |
| Après un retournement, le joueur achève | 3/s | 6,99 s | 4,92 s | 3,45 s |

Les taux d'issue ne changent pas dans ces cas (100 % du même côté), sauf pour le duo à 3/s et les égalités (§ 3.3). Le détail par cadence (2, 3, 4, 6, 8, 10/s), avec la dispersion, le minimum et le maximum, est dans `mesures/e4_1` à `e4_4`.

### 3.2 Contre un adversaire passif : appuis acceptés et temps au plafond (10/s)

| Cas | E3 | e4-125 | e4-15 |
|---|---|---|---|
| Se libérer, latéral | 4 appuis, 0,31 s | 3, 0,21 s | 3, 0,21 s |
| Se libérer, à califourchon | 6, 0,51 s | 5, 0,41 s | 4, 0,31 s |
| Se libérer d'un duo | 7, 0,61 s | 5, 0,41 s | 5, 0,41 s |
| Achever, latéral, mains nues | 8, 0,71 s | 6, 0,51 s | 5, 0,41 s |
| Achever à califourchon au couteau | 4, 0,31 s | 3, 0,21 s | 3, 0,21 s |
| Un voyou au plafond achève le joueur passif au couteau | 4, 0,61 s | 3, 0,51 s | 3, 0,51 s |
| Un duo (2/s chacun) achève le joueur passif | 7, 1,73 s | 6, 1,37 s | 5, 1,19 s |

Rien ne devient quasi instantané : le plus court reste 3 appuis acceptés, soit 0,21 s au plafond. E3 était déjà à 4 appuis et 0,31 s. Le couteau à califourchon (force 3) était déjà le cas le plus court en E3. La blessure ne change rien : un blessé ne lutte pas (`woundedStruggle: false`, inchangé).

### 3.3 Égalités et symétrie

- **Cadence égale (2/s contre 2/s, latéral, jusqu'à 120 s)** : E3 achève 60 %, indécis 40 %, 83 s en moyenne ; `e4-125` achève 92 %, 49 s ; `e4-15` achève 100 %, 39 s. Une égalité dure toujours de 40 à 80 s. La vitesse **ne règle pas** une égalité durable : c'est l'avance de départ et la fatigue qui la tranchent, et les pas plus grands les y amènent plus vite.
- À califourchon, à cadence égale (30 s) : E3 0 % achevé, `e4-125` 2 %, `e4-15` 35 %. `e4-15` fait donc pencher les égalités vers l'attaquant.
- **Duo à 3/s** : en E3, impossible de se libérer en 30 s ; avec `e4-125`, 72 % des cas se libèrent ; avec `e4-15`, tous. Raison : moins d'appuis, donc moins de fatigue accumulée. Le dégagement d'un duo reste possible dans les trois variantes ; le seuil de cadence pour y arriver descend.
- **Symétrie joueur / IA** (IA régulière, `mesures/e4_6`) : à cadence égale, le joueur et une IA défenseure obtiennent la même issue, avec un écart d'un pas de simulation (8 ms). Cet écart était le même en E3, dans les trois variantes.

### 3.4 Le rouge à plusieurs valeurs de jauge (E3 contre E4, `mesures/e4_7`)

Valeurs une fois la jauge stabilisée : bords hors pulsation / bords au battement, part du centre gagnée par les bords, voile.

| Jauge (un attaquant) | E3 bords | E4 bords | E4 avancée | E4 voile |
|---|---|---|---|---|
| 0,05 à 0,30 (le joueur gagne) | 0,11 à 0,15 | **identiques** | 0 | 0 |
| 0,45 | 0,18 | 0,20 | 0,02 | 0 |
| 0,60 | 0,20 | 0,27 | 0,08 | 0 |
| 0,75 | 0,23 / 0,34 | 0,35 / 0,46 | 0,15 | 0,01 |
| 0,90 | 0,25 | 0,42 | 0,21 | 0,15 |
| 0,98 | 0,27 / 0,44 | 0,46 / 0,63 | 0,24 | 0,20 |

Contre un duo, le danger arrive plus tôt (`dangerPair` × jauge) et atteint son maximum dès 0,90. Retombée après une reprise de la jauge de 0,95 à 0,10 : le voile disparaît en 0,75 s, le danger en 1,6 s, sans saut.

## 4. Recommandation : `e4-125` par défaut

1. Le raccourcissement est net et symétrique : −20 à −40 % sur les luttes disputées, 1 à 2 appuis de moins. C'est la demande du porteur (« moins d'appuis pour achever ou se dégager »).
2. L'équilibre validé bouge peu : les issues sont les mêmes dans tous les cas de § 3.1 hors égalités. Les égalités à califourchon restent à 2 % (contre 35 % avec `e4-15`).
3. Le seuil contre un duo baisse moins : 72 % de dégagement à 3/s contre 100 %.
4. `e4-15` reste à une touche (`N`) si l'essai donne envie d'aller plus loin. C'est alors un vrai rééquilibrage (égalités et duo), à arbitrer comme tel.

## 5. Temps réel et temps de simulation

- Pendant une lutte, aucun gel n'est appliqué aux appuis. En E3 avec les accents visuels (`Y` sur `tout` ou `image`), les contre-attaques n'ont plus de gel global (arbitrage R2). Une lutte dure donc en temps réel exactement son temps de simulation, tant que le jeu tourne au-dessus de 10 images/s. En dessous, le pas de jeu est plafonné à 0,1 s par image (`MaxFrameTime`) et le jeu ralentit au lieu de sauter.
- Hors de l'intervalle mesuré, un coup qui touche le joueur peut ajouter un gel d'au plus 0,1 s (`maxHitstop` du jeu livré, inchangé), de même que la contre-attaque quand les accents visuels sont coupés (`Y` sur `son` ou `non`, comportement E2).
- Les identités du § 1 sont vraies en pas imposés (tests). Un humain au clavier ne reproduit jamais deux fois la même séquence : seule la comparaison par graines et cadences fixes est exacte.

## 6. Réserves de la relecture #42

1. **Pause : image figée décalée.** Confirmée en lecture : `Update` rendait la main avant de remettre `Host.Tremor` à zéro. **Corrigée** (une ligne, `PlayScreen.Update`). Décision mineure D6, réversible. Mesure (`captures/e4_pause_planche.jpg`, option `--pause-at 2.4`) : décalage de l'image par rapport à une image calme de −3 à +2 px avant la pause, **0 px pendant les 59 images de pause**, puis le tremblement reprend à la reprise. Le rouge reste affiché, figé, sous le menu de pause, qui reste lisible.
2. **`Y`** : pas de résidu. `Y` ne quitte pas `Update` (`HandleGroundKeys` retourne `false`) et le tremblement est recalculé à l'image suivante ; en mode `son` ou `non`, il vaut 0. `G` et `N` redémarrent la tentative, ce qui remet `Tremor` à zéro (`Restart`).
3. **Budget sonore global** (`mesures/e4_8`) : charte, cœur et indices E2 comptés ensemble, sur 12 s de quatre scènes E2. Le pic dans une fenêtre de 0,25 s atteint **7 sons** (le plafond de la charte est 6, mais le cœur et les indices E2 sont hors plafond) ; somme des volumes au plus 5,76, avant les réglages du joueur. E4 ne change pas ce budget, sauf par des luttes plus courtes, donc souvent moins de sons. **Rien n'est modifié** : arbitrage A4.

## 7. Le rouge : réglages (`impacts.json`, section `stress`)

| Clé | Valeur d'essai | Rôle |
|---|---|---|
| `dangerFrom` | 0,40 | part de jauge sous laquelle il n'y a aucun rouge E4 (le joueur gagne ou tient) |
| `dangerPair` | 0,20 | ajout × jauge contre un duo |
| `dangerExecuted` | 1 | sous le coup final |
| `dangerRise`, `dangerFall` | 1,2 / s, 0,6 / s | vitesses de montée et de retombée : pas de saut |
| `deepen` | 0,20 | opacité ajoutée aux bords au danger maximal, sans pulsation propre |
| `spread` | 0,25 | part du centre clair gagnée par les bords au danger maximal (plafond validé : 0,7) |
| `veil` | 0,20 | voile rouge sombre `#2a0000` au danger maximal (plafond validé : 0,6) |
| `veilFrom` | 0,50 | danger à partir duquel le voile apparaît, avec une entrée douce |

Par défaut (sans le pack E4), `deepen`, `spread` et `veil` valent 0 : l'image est celle d'E3. Le validateur refuse les valeurs qui masqueraient la scène ou feraient sauter le rouge.

## 8. Décisions techniques mineures (autonomie, réversibles)

- **D1** Le danger est une grandeur séparée du niveau de stress E3 : le cœur, le tremblement et les pulsations validés ne bougent pas.
- **D2** `dangerFrom` vaut 0,40. Une lutte latérale qui démarre (0,30) n'ajoute pas de rouge ; à califourchon (0,50), peu ; contre un duo (0,60), un tiers environ.
- **D3** L'avancée vers le centre consiste à dessiner la vignette dans un rectangle réduit et à remplir les bandes autour avec sa couleur extérieure (bord opaque, donc sans couture). Pas de nouvelle texture ni de shader.
- **D4** Plafonds dans le validateur : voile ≤ 0,6, avancée ≤ 0,7.
- **D5** Nouveau réglage joueur « Rouge du stress (au sol) » (0 à 100 %), affiché seulement si un pack dessine ce rouge. Le jeu livré n'a pas cette ligne. L'option `--stress-red` le remplace pour une exécution.
- **D6** Correctif de la pause (§ 6), plus l'option de capture `--pause-at <s>` (pause automatique d'une seconde).
- **D7** Après la mort, le rouge s'efface à la vitesse `dangerFall` (environ 1,7 s), sans coupure brutale.
- **D8** Valeurs baissées après la première capture (`deepen` 0,35 → 0,20, `spread` 0,45 → 0,25, `veil` 0,30 → 0,20) : la barre de jauge rose perdait son contraste sur le rouge.
- **D9** Les pas par défaut du pack sont `e4-125` ; les préréglages antérieurs en héritent (§ 1).

## 9. Tests et mutations

- `tests/TopDown.Tests/Action03E4Tests.cs` : 37 tests. Ils couvrent le pack, les variantes, les identités, le danger (suivi de la jauge, pas de rouge en gagnant, part du duo, montée et retombée sans saut, plafonds, absence de pulsation, joueur libre, mort ou attaquant, coup final, réglage joueur) et le validateur.
- Suite complète : **1 280 tests verts** (dont 8 sondes inertes).
- Mutations : `mesures/mutations_script.py`, journal `mesures/mutations_finale.txt`. **27 sur 27 tuées.** Elles portent sur les données (pas asymétriques, préréglage E3 faux, plafond ou départ modifiés, valeur E3 modifiée), le danger (seuil, duo, coup final, saut à la montée, saut à la retombée, pas de retombée, remise à zéro, fuite vers le tremblement, mesure avec le stress coupé, danger lu pour l'attaquant), l'image (pulsation, réglage joueur, plafonds, seuil du voile) et le validateur. Au premier passage, quatre mutations survivaient sans être des défauts. Trois portaient sur des contrôles redondants (joueur mort, stress coupé dans l'avancée et le voile) : ces contrôles ont été retirés, comme en E3 (M61/M63). La quatrième (danger qui modifierait le seuil du cœur) était équivalente, car le niveau dépasse toujours le seuil quand le danger existe : elle a été remplacée. Un test a aussi été ajouté pour la fuite du danger vers le tremblement.

## 10. Limites

- Sons non écoutés (inchangés depuis E3).
- Contraste de la barre de jauge rose sur le rouge à forte pression : lisible sur les captures, à confirmer à l'écran du porteur.
- Plein écran : vérifié seulement à 1920 × 1080 avec `--size` (`captures/e4_1920x1080.jpg`), pas la bascule réelle sous macOS.
- `Y`, reprise, relevé et nouveau combat sont vérifiés par lecture du code et par les tests (remise à zéro, `Visual`) ; seules la pause et la mort sont filmées.
- Le budget sonore peut dépasser de 1 le plafond de la charte (§ 6.3), comme en E3.

## 11. Arbitrages restant au porteur

- **A1** Variante par défaut : `e4-125` (recommandée), `e4-15` (plus court, mais fait pencher les égalités et le duo) ou retour à `e3`.
- **A2** Les égalités à cadence égale restent longues (39 à 83 s selon la variante). La vitesse ne les règle pas ; d'autres leviers (fatigue, départ) seraient un autre lot.
- **A3** Intensité du rouge (`deepen`, `spread`, `veil`) et maintien ou non du voile.
- **A4** Budget sonore : faire entrer le cœur et les indices E2 dans le plafond de la charte, ou laisser tel quel.
- **A5** Garder le correctif de pause (recommandé) et le réglage « Rouge du stress » dans le menu.

## 12. Captures (`captures/`)

- `e4_duo_perd_e3_e4.mp4` et `e4_duo_perd_planche.jpg` : `a03e2_duo`, le joueur presse à 1/s et perd. E3 à gauche, E4 à droite : le rouge monte avec la jauge, puis la mort, puis le rouge s'efface.
- `e4_duo_lutte_e3_e4.mp4` et `e4_duo_lutte_planche.jpg` : même scène à 3/s, jauge disputée autour de la moitié. E4 n'ajoute presque rien : pas de rouge maximal quand la lutte n'est pas perdue.
- `e4_reglages_y_pause.jpg` : même instant, E3, E4 à 100 %, `--stress-red 0.5`, `--stress-red 0`, `--ground-fx off` (équivalent de `Y` sur `non`), pause.
- `e4_pause_planche.jpg` : avant, pendant et après une pause automatique.
- `e4_1920x1080.jpg` : grande résolution ; les bandes et le voile suivent la taille.

Commande type (Linux, sans écran) :

```bash
xvfb-run -a dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --mods tools/Prototypes --mod action03 --mod action03e1 --mod action03e2 --mod action03e3 --mod action03e4 --level a03e2_duo --passive --mash 1 --mute --frames 540 --record-from 1 --screenshot /tmp/cap/f.png
```

## 13. Protocole manuel macOS

Prérequis : SDK .NET 10.

```bash
git fetch origin claude/action-03-e4
```

```bash
git checkout claude/action-03-e4
```

```bash
dotnet build TopDown.slnx -c Release
```

Lancer une scène (remplacer le niveau au besoin) :

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --mods tools/Prototypes --mod action03 --mod action03e1 --mod action03e2 --mod action03e3 --mod action03e4 --level a03e2_duo
```

Touches : celles d'E3 (`Y`, `T`, `V`, `G`, `K`, `L`, `J`, `R`). `N` fait défiler les préréglages, dont `e3`, `e4-125` et `e4-15` ; le bandeau affiche le préréglage en cours.

1. **Durée.** `a03e2_coup_bas`, `K`, presser à un rythme habituel. Puis `N` jusqu'à `e3` et refaire : comparer le nombre d'appuis et la durée. Refaire avec `e4-15`.
2. **Duo.** `a03e2_duo`, `K`, presser lentement puis vite, dans les trois préréglages : se dégager doit rester possible, plus vite qu'en E3.
3. **Rouge.** `a03e2_duo`, `K`, presser lentement : à mesure que la jauge part vers « achevé », les bords foncent, avancent vers le centre, puis un voile sombre arrive. Presser vite : tout reflue en une à deux secondes, sans saut. Gagner tôt : pas de rouge supplémentaire.
4. **Lisibilité.** Pendant le rouge maximal : personnages, barre de jauge, réticule, score et sortie doivent rester lisibles.
5. **Pause et `Y`.** `Échap` pendant le rouge : l'image ne doit plus trembler ni rester décalée ; reprendre. `Y` sur `son` puis `non` : plus de rouge ni de tremblement ; `Y` sur `tout` : tout revient.
6. **Réglage.** Menu, Réglages, « Rouge du stress (au sol) » : 50 % puis 0 %. À 0 %, on retrouve exactement le rouge d'E3.
7. **Mort, relevé, nouveau combat, plein écran.** Se laisser achever : le rouge s'efface. `R`, puis gagner et se relever, puis un second combat. Basculer en plein écran depuis le menu.
8. **Comparateur E3 inchangé** :

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --mods tools/Prototypes --mod action03 --mod action03e1 --mod action03e2 --mod action03e3 --level a03e2_duo
```

## 14. Reproduire, inventaire du diff

```bash
dotnet test tests/TopDown.Tests -c Release --filter Action03E4
```

```bash
PAIN_PROBE_OUT=/tmp/probe4 PAIN_PROBE_TAG=e4 dotnet test tests/TopDown.Tests -c Release --filter Action03E4Probes
```

```bash
python3 docs/review/action-03-e4/mesures/mutations_script.py
```

Fichiers :

- pack `tools/Prototypes/action03e4` (manifest, `ground.json`, `impacts.json`, locales) ;
- `StressSettings` (`ImpactCharter.cs`), `StressMeter.cs`, `ContentValidator.cs` ;
- `PlayScreen.cs` (dessin du rouge, correctif de pause, `--pause-at`), `GameHost.cs`, `Program.cs`, `UserSettings.cs`, `MenuScreen.cs` ;
- tests `Action03E4Tests.cs` et `Probes/Action03E4Probes.cs` ;
- ce rapport, `mesures/` et `captures/`.

Profils livrés ACTION, NOCT et SIGNAL, `Content/`, `Mods/`, garde thermique, caméra D et études #39/#40 : non touchés.
