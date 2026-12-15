# INTEGRATION-01/E0 — Préparer l'intégration ACTION (étude de nuit, rapport seul)

Mandat : issue #45. Base : `main` @ `bdfffd0`. Ce lot ne contient que de la documentation : ce rapport, des mesures brutes (`mesures/`), le texte des sondes jetables (`mesures/sondes/*.txt`, non compilées) et deux captures. Aucun code, aucun test, aucun contenu, aucun pack n'est modifié. Aucune PR existante n'est touchée. Rien n'est fusionné.

Légende utilisée dans tout le rapport :

- **[V] vérifié** : constaté par lecture du code ou par un état du dépôt (diff, compilation, suite de tests) ;
- **[M] mesuré** : produit par une sonde reproductible dont la sortie est dans `mesures/` ;
- **[H] hypothèse** : raisonnement non mesuré, ou mesure dont la portée réelle dépend d'un essai humain ou de macOS réel.

## 0. En bref

1. **Les deux chaînes s'assemblent.** Fusion d'essai locale caméra (`e66f686`) + sol (`8460f8b`) : 9 fichiers en conflit textuel, 19 blocs, tous « deux ajouts côte à côte ». Une fois résolus, tout compile et **1 410 tests passent**, exactement la somme des apports (714 de `main` + 130 de la caméra + 566 du sol). Avec LEVEL-04 en plus : **1 504**, soit 94 de plus, sans conflit. [V]
2. **Sans pack, rien ne bouge.** Une trace déterministe de 30 s par niveau donne la même empreinte sur `main`, sur chaque tête et sur les deux assemblages, pour les trois profils livrés (ACTION, NOCT, SIGNAL : 19 niveaux). Chaque pack seul donne aussi dans l'assemblage la même trace que sur sa propre tête (12 niveaux caméra, 26 niveaux sol). La garde thermique (`ThermalProfileTests`, instantané inchangé) passe. [M]
3. **Trois conflits sémantiques, dont un bloquant, apparaissent seulement quand les deux packs sont chargés ensemble.** Ils ne sont pas dans les blocs de conflit de git : ils viennent de lignes fusionnées sans conflit.
   - **S1, bloquant.** Si on résout `PostProcessor` sans toucher au chemin « zoom quelconque » de la caméra, l'**écran devient entièrement noir** dès que D élargit la vue (zoom non entier, mode `sharp` par défaut) pendant que l'image entière tremble sous le stress. C'est mesuré sur capture : 3 images sur 3 noires, contre 3 normales avec la résolution correcte. [M]
   - **S2.** En zoom continu, l'à-coup E3 (`Jolt`) est **annulé** : le dessin retombe exactement sur la visée. Au maximum, il laisse une **bande non dessinée de 5 à 7,5 px** au bord de l'écran. La correction tient en une ligne de `Camera2D.SceneOrigin`, mesurée. [M]
   - **S3.** Les deux bandeaux de test, « ACTION-02 … » et « SOL : prototype … », sont **écrits l'un sur l'autre** en haut de l'écran. [M] (capture)
4. **D et le sol cohabitent comme prévu.** La vue D reste élargie pendant une chute ou une lutte (constante sur toute la lutte mesurée). Un tireur mis au sol lâche son arme et cesse d'être une menace, mais seulement parce que `dropWeaponOnKnockdown` vaut `true` dans le jeu livré. Les touches, la visée et l'audio ne se gênent pas. [M]/[V]
5. **Ordre proposé :** LEVEL-04 (indépendant), puis la chaîne caméra, puis la chaîne sol, en **un seul lot d'intégration** qui applique les résolutions S1 et S2 (obligatoires) et S3. § 5.
6. **Réserves E4, analyse seule :**
   - **Égalités.** Ce n'est ni le pas ni le départ qui décide d'une égalité durable. Ce sont la **récupération de fatigue** et la règle d'**abandon propre à l'IA**. Le « le joueur perd les égalités » des mesures E4 vient de la régularité parfaite du joueur simulé. Joueur aussi irrégulier que l'IA : c'est l'IA qui lâche, dans 77 à 82 % des cas. [M] La portée pour un humain reste à confirmer sur macOS. [H]
   - **Son.** Trois plafonds indépendants donnent un maximum théorique de 8 sons par 0,25 s (7 mesurés en E4). Options au § 8.2. [V]
   - **Souris.** Aucune commande parasite trouvée : pas de double comptage, aucun coup donné au sol ni pendant la lutte. Deux comportements voulus sont à arbitrer : le clic après la fenêtre d'avalement de 0,2 s frappe, et le clic droit lâche la victime. [M]
7. **Arbitrages du porteur :** 12 points, § 9. Aucun n'empêche de préparer le lot d'intégration, sauf I1 (ordre et forme de la fusion).

## 1. Périmètre, références et méthode

Références figées, en lecture seule (têtes vérifiées par l'API GitHub le 2026-12-14 à 21:40 UTC) [V] :

| Chaîne | PR (tête) | Base |
|---|---|---|
| LEVEL-04 | #25 `57ec3e0` | `main` |
| Caméra | #28 `fbc93f8` → #32 `e66f686` (variante D) | `main` |
| Sol | #29 `ce6e7b2` → #33 `541b066` → #38 `f86e804` → #42 `633a6cf` → #44 `8460f8b` | `main` |
| Études | #39 `ed29f00`, #40 `7762213` (rapports seuls) | `main` |

Les trois chaînes partent toutes de `bdfffd0` (`git merge-base`). #34 (PR de `main` vers une ancienne branche, non brouillon) n'est ni lue ni modifiée.

Méthode :

- Assemblages dans des *worktrees* jetables sous `/tmp`, jamais poussés : `git merge` de la tête sol sur la tête caméra (`8be47fb`, local), puis de LEVEL-04 par-dessus. Le sens inverse donne les mêmes blocs de conflit, car git les détermine de façon symétrique. [V]
- Sondes xUnit jetables copiées dans ces *worktrees* et jamais versionnées dans `tests/`. Leur texte est en annexe (`mesures/sondes/`) pour qu'on puisse les reproduire.
- Captures sous Xvfb (Linux, 1280 × 720) d'une scène jetable `integ_tir` dans un pack temporaire hors dépôt : la salle de `a03e1_lateral` élargie à 30 tuiles, un voyou au contact et un garde dormant au pistolet à 11 tuiles du joueur. Le joueur est passif (`--passive --mash 2`).

## 2. Inventaire et matrice des dépendances

Chemins modifiés depuis `bdfffd0` [V] :

| | Caméra (`e66f686`) | Sol (`8460f8b`) | LEVEL-04 (`57ec3e0`) |
|---|---|---|---|
| Total | 79 | 256 | 18 |
| `src/` | 19 | 30 | 0 |
| `tests/` | 6 | 20 | 3 |
| `tools/Prototypes/` | 17 (pack `action02`) | 106 (packs `action03` à `action03e4`) | 0 |
| `docs/` | 37 | 100 | 14 |
| `Content/`, `Mods/`, instantané thermique | 0 | 0 | `Content/Base/levels/offices.json` (arbitré par LEVEL-04) |

Les 12 chemins communs aux deux chaînes, tous dans `src/`, et ce qu'ils deviennent à l'assemblage :

| Fichier | Caméra y ajoute | Sol y ajoute | Fusion git | Interaction sémantique |
|---|---|---|---|---|
| `Content/ContentDatabase.cs` | `Fairness` | `Ground`, `Impacts` | conflit, 1 bloc | aucune |
| `Content/ContentLoader.cs` | lecture de `fairness.json`, `BuildFairness` | lecture de `ground.json` et `impacts.json`, `BuildGround` | conflit, 7 blocs | aucune (fichiers distincts, fusion par pack identique) |
| `Content/ContentValidator.cs` | `ValidateFairness` | `ValidateGround`, `ValidateFeedback`, `ValidateImpacts` | conflit, 1 bloc | aucune |
| `Core/Definitions/DefinitionSet.cs` | `Fairness { get; init; }` | `Ground { get; set; }` | conflit, 1 bloc | aucune |
| `Core/World/GameWorld.cs` | `Fairness?.Update` avant les cerveaux, `AfterStep` en fin de pas | `Ground?.Update` après les cerveaux, `Settle`, entrées au sol | conflit, 1 bloc | ordre fixé, traces identiques (§ 4, S8) |
| `Core/World/Events.cs` | `AimStarted`, `AimSteadied` | 13 événements au sol | auto | aucune |
| `Core/Ai/EnemyBrain.cs` | préparation du tir (variante C seulement) | `Perceive` d'un rival, `CouldJoin` (duo) | auto | branches disjointes (S7) |
| `Desktop/GameHost.cs` | options et choix du cadrage | options du sol, `Tremor`, image hors écran, `--record-from` | conflit, 4 blocs | `Tremor` et zoom continu : **S1** |
| `Desktop/Graphics/Camera2D.cs` | zoom continu, `SceneOrigin`, `SetViewportScaled` | `JoltOffset` dans `Snapped` et `SceneDestination` | auto | **S2** |
| `Desktop/Graphics/PostProcessor.cs` | `DrawSceneAtAnyZoom` (cible `null`) | cible de sortie `_output` | conflit, 1 bloc | **S1** |
| `Desktop/Program.cs` | `--debug`, `--variant`, `--preset`, `--pixel-zoom` | `--ground*`, `--pause-at`, `--stress-red`, `--mash`, `--passive`, `--record-from` | conflit, 2 blocs | aucune (pas d'option commune) |
| `Desktop/Screens/PlayScreen.cs` | touches de cadrage, vue D, bandeau | touches du sol, HUD au sol, stress, gel | conflit, 1 bloc (le reste est fusionné) | bandeaux : **S3** ; gel et interpolation de D : S12 |

Aucun chemin commun avec LEVEL-04. Aucun identifiant d'asset commun aux packs. Les clés de traduction sont aplaties et disjointes (`level.a02_*` contre `level.a03*`). [V] (script de comparaison)

## 3. Conflits textuels et résolution proposée

Les 19 blocs sont tous de la forme « chaque côté ajoute sa propriété ou son option au même endroit ». Résolution proposée, et appliquée dans l'assemblage jetable [V] :

| Fichier | Résolution |
|---|---|
| `ContentDatabase`, `ContentValidator`, `DefinitionSet`, `GameWorld`, `Program` (2), `PlayScreen` | garder les deux côtés, caméra d'abord |
| `GameHost` bloc 1 | sol d'abord : ses propriétés restent dans `LaunchOptions`. Le côté caméra referme `LaunchOptions` puis ouvre `FairnessChoices`. L'ordre « caméra d'abord » mettrait les options du sol dans `FairnessChoices` : ça compile, mais c'est faux. |
| `GameHost` blocs 2 à 4 | garder les deux côtés (`Fairness` et `Ground`, `ApplyFairnessOptions()` et les choix du sol, `_timer.Restart()` et l'enregistrement image par image) |
| `ContentLoader` | à la main : les deux lectures dans la même boucle sur les packs, puis `BuildFairness` et `BuildGround`, puis les deux propriétés de la base de contenu. Les blocs 5 à 7 coupent deux fonctions en morceaux entrelacés : un « garder les deux » mécanique ne compile pas. |
| `PostProcessor` | à la main : garder le `if (camera.ContinuousPixels)` de la caméra, avec `_device.SetRenderTarget(_output)` à la place de `null` dans la branche `else` **et dans `DrawSceneAtAnyZoom`**, hors du bloc (S1) |

Après cette résolution, l'assemblage compile sans avertissement (`TreatWarningsAsErrors`) et passe 1 410 tests. [V] Le détail est dans `mesures/tests_et_conflits.txt`.

## 4. Conflits sémantiques et interactions

### S1. Tremblement de l'image entière × zoom continu : écran noir — bloquant [M]

Sous stress, `GameHost` dessine l'image dans une cible hors écran (`_frameTarget`) puis la recopie décalée. `PostProcessor` (sol) mémorise la cible liée au début de la scène et y revient (`_output`). `DrawSceneAtAnyZoom` (caméra) revient en dur sur l'écran (`SetRenderTarget(null)`). Cette ligne est hors du bloc de conflit et git la garde telle quelle.

Mesure dans la scène `integ_tir`, D élargie en `sharp` et lutte en cours, captures aux images 90, 180 et 300 (`captures/planche_tremblement_zoom_continu.jpg`) :

| Résolution | Luminance moyenne des 3 images | Maximum |
|---|---|---|
| `_output` aux deux endroits (proposée) | 52,1 / 52,1 / 52,2 | 255 |
| `null` gardé dans `DrawSceneAtAnyZoom` (résolution naïve) | 0,0 / 0,0 / 0,0 | 0 |

L'image est entièrement noire, HUD compris. Le zoom entier (`integer`) n'est pas touché, car il passe par la branche `else`. Le mode `sharp` est la valeur par défaut de `fairness.json`, et D l'utilise dès que la vue s'élargit. Sur macOS (Metal/OpenGL), le symptôme exact peut différer. [H] Le chemin de code est le même.

### S2. À-coup E3 × zoom continu : à-coup annulé et bande vide [M]

E3 décale le dessin de l'à-coup (`JoltOffset`) dans `Snapped`, donc dans le centre de l'image hors écran. `SceneOrigin`, ajouté par la caméra pour le zoom continu, calcule son décalage sans `JoltOffset` et compense donc exactement l'à-coup. Sonde `camprobe` (`mesures/camera_acoup_zoom_continu.txt`), à-coup au maximum (5,98 unités) :

| Mode | Écran du point témoin | Visée | Image posée |
|---|---|---|---|
| `integer`, vue au repos | 667,0 (décalé) | 679,4 | couvre l'écran |
| `sharp` × 1,25, actuel | 671,5 (= la visée : à-coup invisible) | 671,5 | x ∈ [7,5 ; 1 290,7] : **7,5 px non dessinés à gauche** |
| `sharp` × 1,844, actuel | 661,4 (= la visée) | 661,4 | x ∈ [5,2 ; 1 288,3] |
| `sharp` × 1,25, corrigé | 661,9 (décalé de 9,6 px = 5,98 × 1,6) | 671,5 | x ∈ [−2,1 ; 1 281,1] : couvre |

Correction proposée pour le lot d'intégration, d'une ligne : `fraction = Position + ShakeOffset + JoltOffset - Snapped` dans `Camera2D.SceneOrigin`. La visée reste intacte avec ou sans correction : `WorldToScreen` ne dépend pas de `JoltOffset`, ce qui conserve la garantie E3. [M]

### S3. Bandeaux de test superposés [M]

Les deux packs écrivent leur bandeau d'état centré sur la première ligne de l'écran. Chargés ensemble, les deux textes se chevauchent et aucun n'est lisible (`captures/chevauchement_bandeaux.png`, 1280 × 720). Il faut décaler l'un des deux, par exemple le bandeau ACTION-02 d'une ligne quand un pack sol est chargé (décision mineure au lot d'intégration), ou ne plus afficher qu'un bandeau commun (I5).

### S4. Liste des scènes : le dernier pack chargé l'emporte [M]

`game.json` est fusionné clé par clé et un tableau remplace le précédent. Avec `action02` et les packs sol chargés ensemble, `extraLevels` ne contient que la liste du sol (23 scènes) : les 7 scènes `a02_*` restent jouables par `--level` mais disparaissent du menu. Choix au § 9 (I4).

### S5. D pendant une chute ou une lutte [M]

`mesures/combinaison_d_sol.txt`, les deux packs chargés, variante D, vue au repos 640 × 360 :

- Joueur au sol, conscient, un tireur visible à 300 u : l'échelle reste à 1,844 pendant les 2 s au sol (minimum = maximum).
- Lutte de 2,08 s au contact, un tireur dormant visible à environ 370 u : l'échelle reste à 1,250 pendant toute la lutte.

C'est la règle D validée : une menace armée vue directement élargit la vue, quoi que fasse le joueur. Il reste une question de ressenti, non tranchée ici : faut-il garder la vue élargie pendant une lutte qui se joue au contact ? (I6) [H]

### S6. Un tireur mis au sol [M]/[V]

Avec les règles livrées (`dropWeaponOnKnockdown: true`, `Content/Base/game.json`, hérité par NOCT et SIGNAL), un tireur mis au sol lâche son pistolet et n'est plus une menace : la vue revient à 1,000. Si cette règle était à `false`, le tireur au sol, conscient ou non, resterait une menace armée (`IsArmedThreat` = vrai) et pourrait élargir la vue. `ThreatFraming` ne regarde pas l'état « au sol ». Aucun profil livré n'est concerné aujourd'hui. C'est une dépendance à documenter (I7), pas un défaut.

### S7. `EnemyBrain` [V]/[H]

La fusion est automatique. La préparation du tir (`EngageFairly`) ne s'exécute qu'en variante C (`EngagementActive` = C). Les ajouts du sol concernent la perception d'un rival et la jonction d'un duo, sur d'autres branches du code. En D, la variante validée, aucune ligne caméra ne change le comportement des ennemis. La combinaison C + sol n'a pas été jouée. C n'est pas la variante retenue. [H] Le risque est faible.

### S8. Ordre des mises à jour du monde [V]/[M]

Ordre d'un pas dans l'assemblage : entrées (le sol peut avaler l'appui), `Fairness?.Update`, bruits, cerveaux, `Ground?.Update`, combats, `Ground?.Settle`, déclencheurs, `Fairness?.AfterStep`. Les traces d'un pack seul sont identiques avant et après l'assemblage (§ 7), donc chaque système voit le même état qu'avant. [M]

### S9. Entrées [V]

Touches de la caméra : `1` à `6`, `0`, `F8`. Touches du sol : `G N V T Y J B K L`, plus l'action `Struggle` (`Space`, clic gauche). Il n'y a aucune touche commune, et aucune ne recoupe les actions livrées (déplacement `ZQSD`/`WASD`, `R`, `H`, `E`, `P`, `Échap`). Les touches de test du sol n'agissent que si un pack sol est chargé (`Session.Content.Ground`).

### S10. Visée [V]/[M]

Le tremblement de l'image entière (E3) ne touche pas la visée. L'à-coup non plus, avec ou sans S2 (§ S2). Le zoom de D passe par `ScreenToWorld`, qui suit `Zoom`. La sonde `camprobe` le vérifie pour les deux modes. Le joueur garde donc sa visée pendant un élargissement et une lutte simultanés.

### S11. Audio [V]

En D, le pack caméra ne joue aucun son : ses indices de visée n'existent qu'en C. Le budget sonore du sol (§ 8.2) ne change donc pas avec D.

### S12. Gel et interpolation de D [V]

D interpole son échelle avec la fraction de pas restante (`_accumulator / Step`). Le gel du sol arrête cet accumulateur : la vue D reste figée pendant le gel (au plus 0,1 s, `maxHitstop` livré). C'est négligeable et cohérent avec le reste de l'image.

## 5. Ordre d'intégration proposé

1. **LEVEL-04 (#25)** à part, à tout moment. Il n'a aucun chemin commun avec les deux chaînes et ses 94 tests passent dans l'assemblage. La garde thermique l'intègre déjà (`MovedOfficesTables`).
2. **Chaîne caméra** ensuite : `e66f686`, avec D validée et l'essai macOS validé. C'est le plus petit diff (19 fichiers source), il fixe la forme des 12 fichiers communs.
3. **Chaîne sol** ensuite : `8460f8b`, ou la tête retenue après les arbitrages E4 A1 à A5. Ce lot applique la résolution du § 3 et les corrections S1 (obligatoire), S2 (obligatoire pour garder l'à-coup en zoom continu) et S3.

L'ordre inverse donne les mêmes conflits textuels, mais il ferait passer en premier la chaîne encore en essai. La forme à donner aux fusions relève de l'orchestrateur (I1) : les PR sont empilées sur des branches `claude/…`. Proposition : **une branche d'intégration depuis `main` qui fusionne les deux têtes** (historique conservé), en une PR qui ne contient que les résolutions, plutôt qu'une fusion PR par PR de #28 → #32 puis #29 → … → #44.

## 6. Packs en option, migration et configurations

- Les deux chaînes vivent entièrement dans `tools/Prototypes/` et ne s'activent qu'avec `--mods tools/Prototypes --mod …`. Rien n'arrive dans `Content/` ni dans `Mods/`. Le jeu livré et ses profils ne chargent aucun de ces packs. [V]
- Configurations par défaut à l'assemblage : D (`fairness.json`, `variant: "D"`) et le préréglage sol `e4-125` (défaut du pack E4, arbitrage A1 ouvert). L'assemblage ne change aucune valeur.
- Ordre de chargement recommandé pour l'essai combiné : `--mod action02 --mod action03 --mod action03e1 --mod action03e2 --mod action03e3 --mod action03e4`. Chargés ensemble : 0 diagnostic d'erreur, 33 niveaux. [M]
- Migration, à décider (I8) : garder les cinq packs sol empilés tels quels (ce qui est validé) ou les consolider en un seul pack. La consolidation est un autre lot : chaque préréglage remplacé par `null` (E1 sur E0) devrait alors disparaître explicitement.

## 7. Non-régression

Mesures de cette étude [M] (`mesures/traces_identite.tsv`, `mesures/tests_et_conflits.txt`) :

| Contrôle | Résultat |
|---|---|
| Suites par tête : `main` 714, caméra 844, sol 1 280, LEVEL-04 808 | toutes vertes |
| Assemblage caméra + sol | 1 410 = 714 + 130 + 566, vert |
| Assemblage caméra + sol + LEVEL-04 | 1 504 (= 1 410 + 94), vert, `ThermalProfileTests` compris |
| Identité sans pack, profils ACTION (5 niveaux), NOCT (7), SIGNAL (7) | même empreinte sur les 6 arbres |
| Pack caméra seul (12 niveaux) | assemblages = `e66f686` |
| Pack sol seul (26 niveaux) | assemblages = `8460f8b` |
| Les deux packs ensemble (33 niveaux) | identiques avec et sans LEVEL-04 |

Limite de la trace : le joueur suit un script fixe et meurt vite dans plusieurs niveaux (1 à 30 s). Elle ne passe pas devant les tables déplacées d'`offices`, ce qui explique l'empreinte identique avec LEVEL-04. Elle complète les suites, elle ne les remplace pas.

Tests à ajouter dans le lot d'intégration, proposés et non écrits ici :

| # | Test | Garde contre |
|---|---|---|
| T1 | Empreinte de trace par niveau et par profil livré, comparée à une référence versionnée | une régression sans pack |
| T2 | Même trace, pack caméra seul, contre la référence `e66f686` | une fuite du sol dans D |
| T3 | Même trace, packs sol seuls, contre la référence `8460f8b` | une fuite de la caméra dans le sol |
| T4 | Chargement des deux packs : 0 erreur ; liste des scènes selon I4 | S4 |
| T5 | D pendant une lutte (échelle constante) ; tireur au sol non menaçant avec `dropWeaponOnKnockdown` livré | S5, S6 |
| T6 | `SceneOrigin` suit `JoltOffset` en zoom continu. Ces calculs sont dans `TopDown.Desktop`, que les tests ne référencent pas : il faut soit un petit projet de test, soit sortir le calcul dans une fonction pure. | S2 |
| T7 | Capture Xvfb d'une scène D élargie + stress, image non noire (job Linux) ; à défaut, assertion de code « aucun `SetRenderTarget(null)` dans `PostProcessor` » | S1 |
| T8 | Rectangles des bandeaux disjoints | S3 |
| T9 | Instantané thermique inchangé (existe déjà) | la garde thermique |

Mutations à viser : remettre `null` dans `DrawSceneAtAnyZoom` (T7), retirer `JoltOffset` de `SceneOrigin` (T6), inverser l'ordre des options dans `LaunchOptions` et `FairnessChoices` (compilation et `Program`), retirer `Fairness?.AfterStep` ou `Ground?.Settle` (T2, T3), fusionner `extraLevels` par remplacement (T4).

## 8. Réserves E4 : analyse seule, au SHA `8460f8b`

### 8.1 Égalités durables [M]

Pour mesurer, la sonde E4 d'origine est copiée et étendue (`mesures/sondes/IntegTieProbes_ajout.cs.txt`, sortie `mesures/egalites_e4.txt`). Le joueur se défend en latéral, puis à califourchon, à 2/s contre l'IA à 2/s, sur 120 s, avec 40 graines. Les facteurs changent les réglages **dans la sonde seulement**. Aucune valeur de pack n'est touchée. La ligne F0 reproduit exactement les chiffres publiés en E4 (83,17 s et 60 % en E3, 48,82 s et 92 % en `e4-125`), ce qui valide la sonde.

Latéral, `e4-125` (les autres combinaisons vont dans le même sens) :

| Facteur | Libre | Achevé | L'IA lâche | Indécis | Durée moyenne | Endurance finale joueur / IA |
|---|---|---|---|---|---|---|
| F0 pack livré (joueur parfaitement régulier, IA irrégulière de 15 %) | 0 % | 92 % | 0 % | 7 % | 48,8 s | 0,00 / 0,18 |
| F1 IA régulière | 0 % | 0 % | 100 % | 0 % | 28,8 s | 0,14 / 0,14 |
| F2 joueur aussi irrégulier que l'IA | 5 % | 0 % | 77 % | 17 % | 58,1 s | 0,11 / 0,10 |
| F3 sans fatigue | 20 % | 0 % | 0 % | 80 % | 110,5 s | 1 / 1 |
| F4 sans récupération | 0 % | 0 % | 100 % | 0 % | 28,4 s | 0,14 / 0,15 |
| F6 l'IA ne lâche jamais | identique à F0 | | | | | |
| F8 = F2 + F6 | 15 % | 0 % | 0 % | 85 % | 109 s | 0,03 / 0,02 |

Ce qui en ressort :

1. **Sans fatigue, une égalité ne finit pas** (F3 : 80 à 97 % d'indécis à 120 s). Le pas, la vitesse et le départ ne la tranchent pas. Ce qui la tranche, c'est l'usure de l'un des deux.
2. **L'issue « le joueur perd » de F0 est un effet de la sonde.** Le délai de repos `restDelay` vaut 0,5 s, exactement l'intervalle à 2/s. Le joueur simulé appuie toutes les 0,5 s pile et ne récupère donc jamais. L'IA, irrégulière, a la moitié de ses intervalles au-dessus de 0,5 s et récupère : elle finit entre 0,03 et 0,32 d'endurance contre 0,00 à 0,02 pour le joueur, et ses appuis pèsent plus. Avec un joueur aussi irrégulier que l'IA (F2), la fatigue est symétrique, et c'est **la règle d'abandon, propre à l'IA** (`letGoBelowEndurance` 0,15, quand la jauge n'est pas au-delà du départ), qui tranche : l'IA lâche dans 77 à 82 % des cas, après environ 58 s.
3. **La configuration est sur le fil.** À 2/s, le moindre écart de cadence active ou coupe la récupération. Une même égalité peut donc basculer d'un côté ou de l'autre selon la régularité du joueur humain, qui n'est pas connue. [H] À vérifier sur macOS réel : **bloqué** jusqu'à un essai du porteur, protocole au § 12.
4. **Leviers possibles, non choisis** (I9) : délai de repos décalé de la cadence de l'IA ; abandon symétrique, que le joueur pourrait déclencher par le lâcher existant ; plancher de fatigue ; avance de départ. Le mandat exclut toute règle de durée maximale, aucune n'est proposée. Le comportement validé, « une lutte à cadence égale est longue et se décide à l'usure », est conservé dans toutes ces variantes.

L'asymétrie joueur / IA à cadence et régularité égales reste celle d'E4 : un pas de simulation (8 ms) (`e4_6`, partie b, inchangée).

### 8.2 Plafond sonore global [V]

Les sons du combat au sol passent par trois portes indépendantes :

| Source | Limite | Maximum par fenêtre de 0,25 s |
|---|---|---|
| Charte des impacts (`ImpactDirector.Emit`) | 6 par fenêtre, dont 2 réservés aux impacts de priorité 0 ; 3 par personnage pour les sons de rythme (priorité 1) | 6 |
| Cœur (`PlayScreen`) | un battement toutes les 0,4 s au plus vite | 1 |
| Indices E2 (`ground.json`, `feedback`) | un indice toutes les 0,6 s | 1 |

Maximum théorique : 8 sons. Mesuré en E4 : 7 (`e4_8`). Hors de ces portes, il y a les sons du jeu livré (armes, coups, douleur, pas). Ils ne sont limités que par `AudioPlayer` (un même son au plus toutes les 0,03 s) et par la limite d'instances de MonoGame, qui coupe sans erreur (`InstancePlayLimitException` ignorée). Le pack caméra n'ajoute rien en D (S11).

Les priorités actuelles se lisent ainsi : les impacts (priorité 0) passent avant le rythme (priorité 1) ; le cœur et les indices ne sont jamais coupés par la charte et ne la font jamais couper. Options à arbitrer (A4 d'E4, repris en I10), sans modification ici :

- **A** : laisser tel quel (validé à l'essai E3, dépassement de 1 au pire mesuré) ;
- **B** : compter le cœur et les indices dans la fenêtre de 6, avec l'ordre « impact > cœur > indice > rythme » : le maximum devient 6 ;
- **C** : garder trois portes mais baisser le volume du rythme quand le cœur bat.

L'écoute réelle reste à faire : les sons n'ont jamais été écoutés depuis E3. **Bloqué** sur macOS réel.

### 8.3 Commandes parasites à la souris [M]/[V]

Le clic gauche porte deux actions : `Attack` et `Struggle`. La sonde `IntegMouseProbes` (`mesures/souris_e4.txt`) simule un vrai clic : les deux appuis sur le même pas, puis le bouton tenu 3 pas, à 4, 8 et 12 clics/s.

| Cas | Résultat |
|---|---|
| Le joueur se défend | appuis comptés ≤ clics (aucun double comptage ; au-delà de 10/s, le plafond met l'appui en attente) ; **0 coup** pendant la lutte et dans les 0,2 s qui suivent sa fin |
| Relevé par l'effort | chaque clic est un appui de relevé (voulu) ; 0 coup au sol ; premier coup 0,217 à 0,250 s après le relevé, c'est-à-dire au premier clic après la fenêtre d'avalement de 0,2 s (`swallowAfter`) |
| Le joueur achève | appuis comptés ≤ clics ; 0 coup hors de l'exécution |
| Clic droit pendant qu'il achève | lâche la victime (`AttackerLetGo`) : c'est le lâcher voulu (`letGo: "throw"`, E0) |

Lu dans le code [V] : `Pressed` et `LeftClicked` ne réagissent qu'au front, à l'enfoncement. Le clic qui ferme le menu de pause ne devient donc pas un appui à l'image suivante, car le bouton est encore enfoncé, pas « pressé ». Il n'y a aucune commande parasite au sens d'une action non voulue par les règles. Deux comportements voulus sont à confirmer (I11) : un joueur qui martèle le clic gauche pour se relever frappe dès 0,2 s après le relevé, et un clic droit réflexe lâche la victime.

## 9. Arbitrages ouverts (porteur, ou orchestrateur pour I1)

| # | Question | Recommandation de l'étude |
|---|---|---|
| I1 | Forme de l'intégration : une branche d'intégration qui fusionne les deux têtes, ou des fusions PR par PR | une branche d'intégration, ordre du § 5 |
| I2 | Intégrer la chaîne sol avant ou après les arbitrages E4 (A1 à A5) | après A1 au moins (préréglage par défaut) |
| I3 | Corrections S1 et S2 dans le lot d'intégration | oui : S1 est obligatoire, S2 garde l'à-coup validé en E3 |
| I4 | Liste des scènes quand les deux packs sont chargés : union des listes, pack combiné, ou liste du dernier pack | union, dans un petit `game.json` d'un pack combiné |
| I5 | Bandeaux de test : décaler l'un des deux ou n'en garder qu'un | décaler (minimal, réversible) |
| I6 | D pendant une lutte au contact : garder la vue élargie (règle D actuelle) ou la figer | garder, D est validée ; à revoir seulement si l'essai combiné gêne |
| I7 | Lier « tireur au sol » et menace : documenter la dépendance à `dropWeaponOnKnockdown` ou faire ignorer les personnages au sol par D | documenter |
| I8 | Packs sol : garder les cinq empilés ou consolider | garder pour l'intégration ; consolider dans un lot séparé |
| I9 | Égalités durables : un levier, ou les laisser telles quelles | essai humain d'abord (§ 12) : la mesure dépend de la régularité |
| I10 | Plafond sonore (option A, B ou C) | décider après l'écoute réelle |
| I11 | Frappe 0,2 s après le relevé ; clic droit qui lâche | à confirmer à l'essai |
| I12 | E4 A1 à A5 (préréglage, égalités, rouge, budget, pause), toujours ouverts | inchangés, voir #44 |

## 10. Conditions de réception du futur lot d'intégration

- Base `main`, têtes intégrées exactement à `e66f686` et `8460f8b` (ou les têtes arbitrées), `57ec3e0` à part.
- Résolution du § 3, S1 et S2 appliqués, S3 selon I5 ; aucune autre modification de règle ou de valeur.
- Suite complète verte sur Linux, Windows et macOS, avec au moins 1 504 tests en plus des T1 à T8.
- Empreintes T1 à T3 égales à leurs références ; instantané thermique inchangé.
- Captures : D élargie et stress (pas d'image noire), à-coup visible en `sharp`, bandeaux lisibles.
- Essai macOS du porteur sur la scène combinée.

## 11. Décisions techniques mineures (autonomie, réversibles)

- **D1** Assemblages, sondes et scène de capture uniquement en local sous `/tmp`, jamais poussés. Seuls leur texte et leurs sorties sont en annexe.
- **D2** Sondes annexées en `.cs.txt` sous `mesures/sondes/`, hors de `tests/` et non compilées. Le mandat interdit toute modification persistante des tests, mais les mesures doivent rester reproductibles.
- **D3** Trace d'identité : 30 s à 1/60 s, graine 7, script de commandes fixe (déplacement en ellipse, visée tournante, attaque toutes les 0,4 s, interaction, ramassage, rechargement, appui au sol toutes les 0,2 s par réflexion si le champ existe). L'empreinte porte sur les noms d'événements de chaque pas et sur la position, la vie, l'état et l'arme de chaque personnage toutes les 0,5 s.
- **D4** Sonde des égalités : irrégularité du joueur prise identique à celle de l'IA (15 %, uniforme), seule hypothèse de « joueur humain » ajoutée.
- **D5** Clic simulé : les deux appuis sur le même pas, bouton tenu 3 pas (25 ms).

## 12. Commandes d'essai macOS

Lire le rapport :

```sh
git fetch origin claude/project-thread-nj5x81
git switch --detach FETCH_HEAD
open docs/review/integration-01-e0/README.md
```

Reproduire les égalités et la souris sur le SHA E4, sans rien modifier dans le dépôt (un *worktree* jetable) :

```sh
REPORT="$(pwd)"   # le clone, à la tête de cette PR (bloc précédent)
git fetch origin claude/action-03-e4          # tête E4 8460f8b, absente d'un clone frais
git worktree add /tmp/pain-e4 8460f8b && cd /tmp/pain-e4
cp tests/TopDown.Tests/Probes/Action03E4Probes.cs tests/TopDown.Tests/Probes/IntegTieProbes.cs
# appliquer à IntegTieProbes.cs les changements décrits en tête de "$REPORT/docs/review/integration-01-e0/mesures/sondes/IntegTieProbes_ajout.cs.txt"
cp "$REPORT/docs/review/integration-01-e0/mesures/sondes/IntegMouseProbes.cs.txt" tests/TopDown.Tests/Probes/IntegMouseProbes.cs
INTEG_MOUSE_OUT=/tmp/souris.txt dotnet test tests/TopDown.Tests -c Release --filter "FullyQualifiedName~IntegMouseProbes"
INTEG_TIE_OUT=/tmp/ties PAIN_PROBE_TAG=e4 dotnet test tests/TopDown.Tests -c Release --filter "FullyQualifiedName~IntegTieProbes.Integ_ties"
cd - && git worktree remove --force /tmp/pain-e4
```

Essai humain des égalités, au SHA E4, comme pour #44. Préréglage `e4-125` ; dans la scène, laisser un voyou vous mettre au sol puis appuyer sur `Espace` à environ 2 par seconde, sans chercher à gagner. Noter qui finit par l'emporter et au bout de combien de temps, sur 3 essais :

```sh
git fetch origin claude/action-03-e4
git switch --detach 8460f8b
dotnet run --project src/TopDown.Desktop -c Release -- --profile action --mods tools/Prototypes --mod action03 --mod action03e1 --mod action03e2 --mod action03e3 --mod action03e4 --level a03e1_lateral
```

Avec la même commande, écouter le son pendant une lutte à deux sur `a03e2_duo` (plafond sonore, § 8.2).

Pour le lot d'intégration seulement, sur la branche qu'il publiera : charger les deux packs avec la commande ci-dessous, dans une scène où un tireur reste visible assez loin pour élargir la vue (le lot devra en fournir une, voir T7 ; aucune scène existante ne le garantit). Le bandeau ACTION-02 doit alors indiquer `sharp` et un zoom inférieur à 2 (touche `6` pour changer de mode).

```sh
dotnet run --project src/TopDown.Desktop -c Release -- --profile action --mods tools/Prototypes --mod action02 --mod action03 --mod action03e1 --mod action03e2 --mod action03e3 --mod action03e4 --level "$SCENE"   # SCENE : scène combinée fournie par le lot d'intégration
```

Puis se faire mettre au sol avec `K`, le tireur en vue. Il faut vérifier trois choses : aucune image noire (S1), un à-coup visible à chaque coup (S2), deux bandeaux lisibles (S3).

## 13. Limites

- Pas de macOS réel : captures Linux sous Xvfb (rendu OpenGL logiciel), pas d'écoute.
- La trace d'identité couvre les niveaux tant que le joueur scripté survit (1 à 30 s), pas les parcours complets.
- La combinaison variante C + sol n'est pas jouée (S7).
- L'irrégularité d'un joueur humain est supposée (D4), pas mesurée.
- Aucun assemblage n'est publié : les vérifications combinées sur macOS attendent le lot d'intégration.

## 14. Réception et arbitrages (15/12/2026)

Réception documentaire de l'orchestrateur (commentaire du 15/12 sur #46) : avis favorable, avec les réserves ci-dessous. Les 1 410 / 1 504 tests sont des résultats d'assemblages locaux ; la CI de cette PR (diff documentaire) exécute la suite de `main` (714 tests sur les trois plateformes).

Arbitrages validés par le porteur, consignés tels quels :

| # | Décision |
|---|---|
| I1 | Intégration commune depuis `main` : caméra puis sol, par commits de fusion qui conservent l'ascendance, puis corrections d'intégration explicites ; une seule PR brouillon vers `main`. Pas de fusion PR par PR, pas de rebase, de force-push ni de squash. LEVEL-04 indépendant, éventuellement intégré à `main` avant, sur réception et autorisation distinctes. |
| I2 | Intégrer après la réception fonctionnelle d'E4. |
| I3 | Corriger S1 (écran noir) et S2 (à-coup perdu, bande vide), avec tests et les réserves R1 ci-dessous. |
| I4 | Union des scènes dans un petit pack combiné, sans écraser celles des packs existants. |
| I5 | Décaler les bandeaux de diagnostic (S3). |
| I6 | Conserver le comportement de D pendant la lutte. |
| I7 | Documenter le comportement du tireur au sol et sa dépendance à `dropWeaponOnKnockdown` ; ne pas changer D. |
| I8 | Garder les packs sol empilés ; consolidation éventuelle dans un lot distinct. |
| I9 | Conserver provisoirement les égalités ; attendre l'essai humain d'E4. |
| I10 | Option A : garder les trois portes audio ; réévaluer seulement si l'écoute est défavorable. |
| I11 | Garder clic gauche / `Espace` pour lutter, clic droit pour lâcher (ou demander le retournement en mode explicite) ; pas de remappage. Le clic gauche après le relevé reste à confirmer en essai réel. |
| I12 | E4 : A1 et A3 soumis à l'essai macOS ; A2 provisoire ; A4 conservé ; A5 validé. |

Cette stratégie ne vaut pas réception anticipée d'E4. L'assemblage de production attend la réception E4 et un mandat d'intégration ; les SHA de référence restent `e66f686` et `8460f8b`, ou les têtes arbitrées ensuite. Aucune règle ne change, aucune PR source ni `main` n'est fusionnée.

Réserves de réception, exigences du futur mandat :

- **R1** T7 doit exercer réellement le rendu en zoom non entier avec tremblement et cible hors écran, vérifier une image non noire avec son contenu et son HUD, et comporter un témoin négatif ; une assertion textuelle seule ne suffit pas. T6 doit couvrir les deux axes, le sens de l'à-coup, les modes non entiers, plusieurs résolutions et rapports d'aspect, et l'absence d'effet sur la visée.
- **R2** Les traces T1 à T3 sont partielles : à compléter par des scénarios ciblés, notamment `offices` avant / après LEVEL-04 (changement attendu). Distinguer non-régression et changements voulus ; une empreinte de simulation n'est pas une identité de rendu.
- **R3** E4 : F0 et F2 établissent une sensibilité à la régularité des appuis et à la récupération dans les sondes, pas une prédiction de l'issue avec un humain (le § 8.1 doit se lire ainsi). Le maximum de 8 sons porte sur les sources du prototype sol, pas sur tous les sons du moteur.
- **R4** § 12 : récupération explicite des têtes avant `switch` ou *worktree* sur un clone frais, chemins en variables shell citées. Appliqué dans cette version du § 12.
- **R5** Les défauts propres à l'assemblage sont quatre et non trois : S4 (scènes caméra absentes du menu) s'ajoute à S1–S3 ; traité selon I4.

