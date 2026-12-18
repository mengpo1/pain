# INTEGRATION-01/E1 — branche commune caméra D + combat au sol (mandat #48)

Lot d'intégration. Base `main` @ `bdfffd0`. Chaîne caméra fusionnée à `e66f686` (#28, #32), puis chaîne sol à `8460f8b` (#29, #33, #38, #42, #44), avec leur historique. Les corrections viennent ensuite, chacune dans son commit. Une seule PR brouillon vers `main`, **aucune fusion**. Les branches sources ne sont pas modifiées. LEVEL-04 (#25, `57ec3e0`) n'est pas intégré : sa compatibilité est vérifiée (§ 9).

> **État au 18/12/2026 : lot réceptionné et clos.** Réception manuelle macOS du porteur validée sur les 11 critères au SHA `de81b014e19714b8b6f47d1401143eded1c37ab0`. Arbitrages A-I1, A-I2 et A-I3 clos, e4-15 confirmé comme réglage par défaut définitif. Depuis ce SHA, seule la documentation a changé ; aucune fusion n'est autorisée sans mandat explicite de l'orchestrateur (§ 14 et § 15).

Le cadre vient de l'étude #45 (PR #46, rapport `docs/review/integration-01-e0/`, § 3 à 7, § 10 et § 14) et des arbitrages I1 à I12 du porteur. S'y ajoute la réception E4 du 15/12 : **e4-15** devient le réglage définitif.

## 0. En bref

- **Assemblage** : 2 commits de fusion (`--no-ff`, sans rebase ni squash). La fusion sol a donné 9 fichiers et 19 blocs en conflit, tous des ajouts côte à côte, résolus comme prévu au § 3 de l'étude (§ 2 ci-dessous). Après assemblage : 1 410 tests verts, le minimum demandé.
- **Corrections** : un commit par sujet.
  - S1 : écran noir en zoom non entier sous tremblement.
  - S2 : à-coup absent en rendu continu, et bande vide.
  - S3 : bandeaux de diagnostic superposés.
  - S4 : les scènes caméra disparaissaient du menu. Corrigé par le petit pack `integration01` : union dédupliquée des scènes et scène combinée `i01_combinee`.
  - e4-15 devient le réglage par défaut du pack sol. e3 et e4-125 restent disponibles comme comparateurs.
- **Résiduels R1 de #32** :
  - (b) défaut démontré avec le préréglage `d-sans-maintien`, corrigé. D par défaut est inchangé, à l'échelle près, sur toutes les scènes caméra.
  - (a) mesuré : pendant le maintien, la vue se ré-élargit de +0,5 au plus, sans jamais dépasser sa largeur au moment de la perte. Laissé à l'arbitrage du porteur (§ 7).
- **Tests** : **1 697 verts** (1 410 hérités + 287), dont :
  - T1 à T3 : traces de simulation contre des références versionnées ;
  - T4 et T5 : pack combiné ;
  - T6 : 126 cas pour l'à-coup, plus 125 pour la secousse propre de la caméra ;
  - T7 : rendu réel sous Xvfb en CI, avec témoin négatif ;
  - T8 ;
  - les cas nommés du mandat.
- **Mutations** : 22 mutations ciblées, chacune contre toute la suite (ou contre un rendu réel pour S1). 20 sont tuées. Les 2 survivantes sont expliquées au § 8 : l'une est équivalente, l'autre touche un comportement de D antérieur à l'intégration, soumis à l'arbitrage.
- **LEVEL-04** : une fusion d'essai jetable de `57ec3e0` passe sans conflit et donne 1 791 tests verts.
- **CI** : verte sur Linux, Windows et macOS (label `macos`) depuis `1700c38`. Sur les machines GitHub, 15 empreintes de traces sol diffèrent de celles du conteneur de travail, de la même façon sur les trois OS. Les têtes sources y donnent exactement ces mêmes 15 empreintes. La CI compare donc l'intégration à ses têtes **sur la même machine** (§ 4).

## 1. Références

| Rôle | Branche / PR | SHA |
|---|---|---|
| base | `main` | `bdfffd0593d6b52e19259ca2750d394ad36bf53e` |
| tête caméra (D, R1) | `claude/project-thread-3lhdjb`, PR #32 | `e66f6860eecd91c3732ec3388356d811ec73dbc0` |
| tête sol (E4) | `claude/action-03-e4`, PR #44 | `8460f8bf74685178034dfee0f57dde7e08a58aef` |
| LEVEL-04, à part | PR #25 | `57ec3e0` |
| intégration | `claude/integration-01-e1`, cette PR | voir la PR |

Commits de la branche, dans l'ordre :

| Commit | Contenu |
|---|---|
| `0eb7dba` | fusion caméra `e66f686` (aucun conflit) |
| `0d848b2` | fusion sol `8460f8b` (19 blocs résolus, § 2) |
| `e06dd96` | e4-15 par défaut du pack sol ; T1 à T3 (traces) |
| `b0982e7` | S1 |
| `becf7bd` | S2 ; T6 |
| `5f7abc7` | S3 ; choix du préréglage testable ; T8 |
| `8058080` | S4, pack `integration01` ; T4, T5 |
| `632a80c` | T7 en CI (rendu réel, témoin négatif) |
| `aa3a4ee` | cas nommés (roulé, rouge et calme, clic au relevé) |
| `fad7219` | résiduel R1 (b) ; borne de (a) |
| `543593f` | tests ajoutés après les mutations ; T1 reconnaît LEVEL-04 |
| `0589f25` | ce rapport, mesures, captures |
| `1700c38` | T1 à T3 comparés à machine égale en CI |
| (dernier) | rapport mis à jour |

## 2. Conflits textuels résolus (fusion sol)

Chaque bloc ajoute du code des deux côtés : on garde les deux.

| Fichier | Blocs | Résolution |
|---|---|---|
| `ContentDatabase.cs` | 1 | caméra puis sol (`Fairness`, puis `Ground` et `Impacts`) |
| `ContentValidator.cs` | 1 | caméra puis sol |
| `DefinitionSet.cs` | 1 | caméra puis sol |
| `GameWorld.cs` | 1 | caméra puis sol (`Fairness` construit, puis `Ground`) |
| `PlayScreen.cs` | 1 | caméra puis sol |
| `Program.cs` | 2 | options caméra puis options sol |
| `GameHost.cs` | 4 | bloc 1 « sol d'abord » (état du choix sol), puis caméra puis sol |
| `ContentLoader.cs` | 7 | à la main : `BuildGround` inséré après `BuildFairness`, `fairnessCatalog` déclaré avant `groundCatalog`. La résolution mécanique ne compilait pas. |
| `PostProcessor.cs` | 1 | on garde le `if / else` de la caméra (zoom continu). La branche `else` reçoit la cible mémorisée de l'E3 : c'est S1, isolé dans `b0982e7`. |

Hors blocs, aucun fichier n'est retouché par la fusion. L'ordre de mise à jour de `GameWorld.Step` est celui des deux têtes : le sol s'installe (`Ground?.Settle`) avant que D regarde (`Fairness?.AfterStep`). Deux mutations le vérifient (§ 8).

## 3. Corrections S1 à S4

- **S1 — écran noir.** Quand l'image entière tremble, l'hôte dessine dans une cible hors écran (`_frameTarget`). Le zoom non entier de D (`DrawSceneAtAnyZoom`) revenait ensuite à l'écran (`SetRenderTarget(null)`), puis l'hôte recouvrait la scène avec la cible vide. Correction : revenir à `_output`, la cible liée au début de la scène.
  - Preuve : rendu réel (T7). Sans la correction, l'image est entièrement noire (luminance moyenne 0,0) ; avec elle, luminance 47,1 (§ 5).
- **S2 — à-coup en rendu continu.** `SceneOrigin` ignorait `JoltOffset`, alors que `Snapped` l'inclut. L'à-coup était donc annulé et laissait une bande de 5 à 7,5 px non dessinée. Correction d'un terme, comme dans `SceneDestination`.
- **S3 — bandeaux.** Les positions passent par `Ui/DiagnosticBanners` :
  - bandeau SOL à 8 × l'échelle ;
  - bandeau ACTION-02 dessous (28 × l'échelle) quand un pack sol dessine le sien, sinon à sa place d'origine (6 × l'échelle) ;
  - chaque pack seul garde donc son affichage d'avant.
- **S4 — menu des scènes.** `extraLevels` est une liste que le dernier pack chargé remplace : le sol cachait les scènes caméra. Le pack `tools/Prototypes/integration01` ne contient aucune règle et aucun réglage. Chargé en dernier, il donne :
  - la liste caméra telle quelle ;
  - puis les scènes sol absentes de cette liste, dans leur ordre ;
  - puis `i01_combinee`.
  - Chaque pack chargé seul garde sa liste (T4).
- **Préréglage par défaut.** Dans `action03e4/ground.json`, le réglage de base passe à 0,15/0,15 ; les préréglages `e3`, `e4-125` et `e4-15` restent tous les trois. `GroundChoice.Resolve` porte la règle déjà en vigueur :
  - pas de choix : le réglage de base du pack ;
  - préréglage connu : ce préréglage ;
  - préréglage inconnu : avertissement, puis le réglage de base ;
  - G coupé : les règles de base du jeu.
  - La touche N passe par chaque préréglage puis revient au défaut. Un choix explicite, en option de lancement ou par N, survit aux relances et à G (tests `Integration01ChoiceTests`).

## 4. Non-régression par traces (T1 à T3) et LEVEL-04

`IntegrationTraceTests` joue 30 s scriptées par niveau (graine 7, commandes fixes, lutte pressée par réflexion), en version naturelle et en version « robuste » (joueur à 100 000 PV). Chaque partie est réduite à une empreinte. Les références (`tests/TopDown.Tests/Snapshots/integration_traces.json`) ont été écrites **par le même fichier exécuté sur les têtes sources** :

- profils livrés `action`, `noct` et `signal` contre `bdfffd0` (les deux têtes donnent les mêmes empreintes) ;
- pack caméra seul contre `e66f686` ;
- packs sol seuls, sous chacun des préréglages e3, e4-125 et e4-15, contre `8460f8b` sous le même préréglage.

Tout est identique. Par ailleurs, sans préréglage, le pack sol joue exactement `8460f8b` sous e4-15, et non plus son défaut e4-125 (test rouge avant le changement, vert après).

S'y ajoutent deux scénarios ciblés sur `offices` : la porte de la rangée 14 et le passage sous les tables de la rangée 13. LEVEL-04 déplace ces tables : l'entrée `_level04` de l'instantané consigne le changement attendu (`57ec3e0` : arrivée en 14,00 / 11,81 au lieu de 12,31). **Portabilité des empreintes.** Sur les runners GitHub (Linux x64, Windows x64, macOS ARM64), 15 des 220 empreintes diffèrent de celles du conteneur de travail, toutes sur des scènes sol de 30 s. Les trois runners donnent les mêmes valeurs. Les têtes sources, recalculées sur ces mêmes runners, donnent **exactement** ces mêmes valeurs : l'intégration reste donc identique à ses têtes, et l'écart vient de la machine, pas du code.

La cause n'est pas identifiée. Ont été écartés, chacun en reproduisant la course en local :

- la version du SDK (10.0.116 source-built, 10.0.116 et 10.0.405 de Microsoft) ;
- le runtime (10.0.16 des deux côtés) ;
- les jeux d'instructions (AVX-512, AVX2, FMA, intrinsèques coupées) ;
- la culture et la compilation par paliers ;
- l'ordre et le parallélisme des tests, y compris les traces jouées en dernier sans parallélisme ;
- le chemin et la fraîcheur du clone.

Pour cette raison, la CI recalcule les références sur sa propre machine à partir des trois têtes (`tools/ci/trace_references.py`), puis la suite les lit (`PAIN_TRACE_REFERENCES`) au lieu du fichier versionné. Le journal liste les entrées qui diffèrent du fichier versionné. Hors CI, c'est le fichier versionné qui fait référence.

Ces empreintes couvrent la **simulation** seulement. Le rendu est couvert par T6 et T7, le temps réel par l'essai macOS.

## 5. Rendu réel (T7), D en lutte (T5) et cas nommés

**Scène combinée `i01_combinee`.** Salle de 30 × 11. Le joueur est en (5,5) sans arme, un voyou en garde au contact en (7,5), un tireur au pistolet **immobile** (`dormant`) en (17,5). Le voyou plaque le joueur ; le tireur reste visible et élargit la vue.

**T7 en CI (job « Game smoke test (Linux) »).** Le jeu rend 240 images de la scène sous Xvfb. Au moment de la capture, il journalise ce qu'il montre (`Screenshot state` : tremblement et passage hors écran, zoom et mode, échelle D, lutte, stress, pause). `tools/ci/check_render.py` (bibliothèque standard seulement) vérifie alors :

- le journal : image dessinée hors écran, lutte en cours, `sharp`, zoom non entier (x1,527) ;
- l'image : non noire (luminance 47,1, 44 % de pixels éclairés), plancher présent (38 %), bandeaux (2 734 px de texte clair) et jauge (7 913 px).

Le témoin négatif (`--self-test`) casse la même image réelle de quatre façons et vérifie que chacune est rejetée pour la bonne raison : image noire, HUD effacé, journal sans tremblement, zoom entier.

En local, la mutation qui annule S1 donne une image réelle entièrement noire, rejetée sur les quatre critères (`captures/t7_temoin_S1_annule_noir.png`). Le job macOS, informatif, fait la même vérification.

**T5 (`Integration01PackTests`).** Dans la scène combinée, l'échelle D reste constante, à 10⁻³ près, pendant toute la lutte : I6, D gardée en lutte. Un tireur mis au sol cesse d'élargir la vue **seulement parce que** les règles livrées lui font lâcher son arme (`dropWeaponOnKnockdown` = vrai). Avec la valeur fausse, il reste une menace. I7 est donc documenté et testé dans les deux sens.

**Cas nommés.**

| Cas | Couche | Résultat |
|---|---|---|
| pause pendant la lutte (`--pause-at 3`) | rendu réel | aucun tremblement ni passage hors écran, zoom D gardé (x1,527), lutte figée (`captures/pause_pendant_lutte.png`) |
| touche Y (`--ground-fx sound`, puis `off`) | rendu réel | plus de tremblement ni de cible hors écran ; D et lutte inchangés |
| rouge du stress | rendu réel et test | danger 0 → 0,06 → 0,13 → 0,16 → 0,29 à 4, 10, 15, 20 et 30 s de lutte à 2 appuis/s (`captures/rouge_30s_lutte.png`) ; en test, le rouge commence en 20 s |
| retour au calme | test | le voyou abattu par le tireur, le joueur se relève : stress et rouge reviennent à 0, plus de tremblement, D garde le tireur en vue |
| tir pendant le roulé | test | la balle du tireur sur l'un des deux corps en plein roulé coupe le dessin de ce corps au pas suivant ; la vue D ne bouge pas |
| clic gauche au relevé (4, 8, 12/s) | test | aucun coup porté au sol ; le relevé a lieu ; D inchangée |

Toutes les mesures de rendu réel sont dans `mesures/rendu_reel_etats.txt`.

## 6. T6, T8 et le reste

- **T6** (`Integration01CameraTests`, 126 + 125 cas). Couvre les 5 modes de zoom, les échelles 1 à 2,2, cinq résolutions (16:9, 4:3, 21:9, 1366 × 768) et six sens d'à-coup. L'image se déplace de −à-coup × échelle, couvre l'écran en mode non entier, et la visée (`ScreenToWorld`) ne bouge pas. Sans S2 : 60 échecs. La secousse propre de la caméra (tirs, coups : `ShakeOffset`) continue de déplacer l'image avec le monde, en zoom continu comme ailleurs (ajouté après la mutation M04).
- **T8** (`Integration01ChoiceTests`). Bandeaux disjoints aux échelles 1, 1,5, 2 et 3 ; chaque pack seul garde ses positions 8 et 6.
- **T9.** L'instantané thermique et ses tests sont inchangés et verts. `Content/` et `Mods/` sont identiques à `main`. Les profils livrés jouent comme sur `main` (T1).

## 7. Résiduels R1 de #32 (mesures `mesures/r1_residuels_*.txt`, sonde `mesures/sondes/`)

**(b) `d-sans-maintien`, deux menaces, l'une perdue pendant la transition.** Configuration : un tireur à 300 au-dessus (demande 1,844), un autre à 290 en dessous (1,789, dans la bande d'hystérésis du premier). Le premier est caché pendant l'élargissement.

- Sans maintien, il est oublié au pas même. La bande gardait pourtant le but à 1,844 : la vue continuait de s'élargir jusqu'à 1,844 et **y restait indéfiniment**, plus large que ce que demande la seule menace visible (+0,056).
- C'est le défaut R1 lui-même (« une menace cachée n'explique aucun élargissement »), que le correctif R1 ne couvrait qu'avec un maintien.
- Correction (`ThreatFraming`) : le pas où une menace est lâchée **parce qu'elle sort de vue**, le but est plafonné comme pendant un maintien.
- Effets mesurés :
  - D par défaut : la suite des échelles de toutes les scènes caméra sur 30 s est identique, au bit près, avant et après la correction (empreintes `29B144B1A99887BC` et `4DB039AAAA4AD1F1`, inchangées) ;
  - `d-sans-maintien` : la vue s'arrête à 1,789.
- Une menace lâchée **en vue** (morte, désarmée) n'est pas concernée : D par défaut garde là son comportement d'avant, voir A-I3 au § 10 et M21 au § 8.

**(a) Menace maintenue : le joueur s'approche puis s'éloigne pendant le maintien.**

- À 400 u/s (150 vers elle, puis 250 en arrière), la vue se resserre jusqu'à 1,215, puis **se ré-élargit de +0,506** pendant que la menace est toujours cachée.
- Elle ne dépasse jamais la largeur qu'elle avait à la perte (1,844), et un test vérifie cette borne.
- À 200 u/s, le retour arrive après la fin du maintien : pas de ré-élargissement.
- Ce comportement respecte la règle écrite (« au plus aussi large qu'alors »), mais pas une lecture stricte de « une menace cachée n'élargit jamais ».
- Le trancher modifierait la politique de maintien de D, déjà validée à l'essai : **arbitrage A-I1 ouvert** (§ 10). Rien n'est changé.

## 8. Mutations (`mesures/mutations_script.py`, résultat `mesures/mutations.txt`)

22 mutations. Pour chacune : reconstruction, puis **toute** la suite de tests, ou, pour S1, une image réelle sous Xvfb vérifiée par `check_render.py`.

| # | Mutation | Couche | Résultat |
|---|---|---|---|
| M01 | S1 annulé : le zoom continu revient à l'écran | rendu réel | **tuée** (image noire, 4 critères) |
| M02 | S2 annulé : `SceneOrigin` sans l'à-coup | tests | **tuée** (60 cas T6) |
| M03 | S2 de signe inverse | tests | **tuée** |
| M04 | la secousse oubliée au lieu de l'à-coup | tests | survivante au 1er passage, **tuée** au 2e (test ajouté) |
| M05 à M08 | union : scène caméra perdue, doublon, ordre inversé, deux scènes permutées | tests | **tuées** (T4) |
| M09 | tireur de la scène combinée désarmé | tests | **tuée** (T5) |
| M10, M11 | défaut sol resté e4-125, ou asymétrique | tests | **tuées** |
| M12 à M15 | choix explicite écrasé, préréglage inconnu gardé, G ignoré, N sans retour au défaut | tests | **tuées** |
| M16, M17 | S3 annulé, écart trop faible | tests | **tuées** (T8) |
| M18 | ordre : D regarde avant que les paires du sol se règlent | tests | **survivante, équivalente** |
| M19 | ordre : D regarde avant que le pas déplace quiconque | tests | survivante au 1er passage, **tuée** au 2e (test ajouté) |
| M20 | R1 (b) annulé | tests | **tuée** (2e passage, forme qui compile) |
| M21 | R1 (b) étendu aux menaces lâchées en vue | tests | **survivante** (A-I3) |
| M22 | règles livrées : l'arme reste en main au sol | tests | **tuée** (T5) |

- **M18 est équivalente.** `GroundSystem.Settle` ne fait que tenir à jour la comptabilité des paires et des luttes (fins, relais). Il ne touche ni aux positions, ni aux armes, ni à la vie, ni à l'hostilité, ni à la vue, c'est-à-dire à rien de ce que D lit.
- **M21 change un comportement de D par défaut** (A-I3) qu'aucun test ne fige. Nous préférons le laisser à l'arbitrage plutôt que de figer un comportement discutable.

## 9. LEVEL-04 (#25)

Non intégré. Une fusion d'essai jetable de `57ec3e0` sur cette branche (au commit `543593f`) passe **sans conflit**, et la suite entière y est verte : **1 791 tests**, soit 1 697 + les 94 de LEVEL-04. Le seul effet attendu sur les traces est le scénario `offices_under_table_13` (entrée `_level04` de l'instantané). Le test T1 l'accepte quand LEVEL-04 est présent : il le reconnaît à ses propres tests dans l'assemblage. Ailleurs, l'empreinte de `main` reste exigée.

## 10. Arbitrages (clos le 18/12/2026, § 14)

Rédaction d'origine, conservée pour la traçabilité. Les décisions sont au § 14.

- **A-I1 (porteur)** — R1 (a) : pendant le maintien d'une menace cachée, la vue suit la distance du joueur jusqu'à sa largeur au moment de la perte. Deux options :
  - **garder** (recommandé) : rien ne change ;
  - **cliquet** : pendant un maintien, la vue ne peut que se resserrer. La correction est petite, mais elle change la politique de maintien de D.
- **A-I3 (porteur)** — même motif que R1 (b), mais pour une menace **tuée ou désarmée en vue**. Ce comportement existe déjà sur `e66f686` ; l'intégration n'y touche pas.
  - Mesure (`mesures/d_menace_tuee_en_vue.txt`) : deux tireurs, l'un tué pendant l'élargissement, l'autre dans la bande. La vue continue jusqu'à 1,844 et y reste, au lieu de 1,789 (+0,056), avec D par défaut comme sans maintien.
  - Deux options :
    - **garder** (recommandé à ce stade, la politique D ayant été validée) ;
    - **étendre** la correction de (b) aux menaces lâchées en vue : une ligne, mutation M21, mais D par défaut change dans ce cas.
- **A-I2 (porteur)** — essai macOS de la scène combinée : D élargie pendant la lutte, tremblement, rouge, bandeaux, e4-15 par défaut.

Aucune autre valeur ni règle n'a changé. Les égalités restent telles quelles (I9) : ni délai, ni fatigue, ni nouvelle asymétrie.

## 11. Décisions techniques mineures (autonomie, réversibles)

- **D1** Les tests référencent `TopDown.Desktop` (T6, T8, choix du préréglage). Aucun code de jeu n'est déplacé pour les rendre testables.
- **D2** `GroundChoice.Resolve` et `NextPreset` reprennent la logique déjà présente dans `GameHost` et `PlayScreen`, sans changer de comportement.
- **D3** `Screen.CaptureNote` et une ligne de journal à la capture d'écran (outil de test). Rien n'est affiché, rien ne change en jeu.
- **D4** Le tireur de la scène combinée est `dormant`, pour une capture stable (il ne tire pas). Les tests qui ont besoin d'un tir l'appliquent explicitement.
- **D5** Les références de traces ont été générées sur des *worktrees* jetables des têtes sources (`/tmp`), avec le fichier de test copié tel quel. Rien n'est poussé ailleurs.
- **D6** La sonde des résiduels R1 n'est pas versionnée comme test ; son texte et ses sorties sont en annexe.

## 12. Commandes d'essai macOS

Le bloc ci-dessous est écrit pour `sh`/`bash`. Dans zsh, le terminal par défaut de macOS, `$PACKS` n'est pas découpé en options : utiliser la variante zsh qui suit.

```sh
REPO=~/pain            # clone local du dépôt
git -C "$REPO" fetch origin claude/integration-01-e1
git -C "$REPO" switch --detach FETCH_HEAD
cd "$REPO" && dotnet build src/TopDown.Desktop -c Release
GAME=src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll
PACKS="--mods tools/Prototypes --mod action02 --mod action03 --mod action03e1 --mod action03e2 --mod action03e3 --mod action03e4 --mod integration01"

# 1. Scène combinée : laisser le voyou vous plaquer, presser Espace ou clic gauche ; le tireur au fond garde la vue élargie
dotnet "$GAME" --profile action $PACKS --level i01_combinee

# 2. Comparateurs du sol (le défaut est e4-15 ; N les fait défiler en jeu)
dotnet "$GAME" --profile action $PACKS --level i01_combinee --ground-preset e4-125
dotnet "$GAME" --profile action $PACKS --level i01_combinee --ground-preset e3

# 3. Menu complet (scènes caméra et sol), puis une scène caméra
dotnet "$GAME" --profile action $PACKS
dotnet "$GAME" --profile action $PACKS --level a02_hall_one

# 4. Résiduel R1 (b) : préréglage sans maintien
dotnet "$GAME" --profile action $PACKS --level a02_opposed --preset d-sans-maintien
```

Variante zsh (celle qui a servi à la réception du 18/12) :

```zsh
cd ~/pain && git fetch origin claude/integration-01-e1 && git switch --detach FETCH_HEAD
dotnet build src/TopDown.Desktop -c Release
jeu() { dotnet src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll --profile action --mods tools/Prototypes --mod action02 --mod action03 --mod action03e1 --mod action03e2 --mod action03e3 --mod action03e4 --mod integration01 "$@"; }
jeu --level i01_combinee
jeu --level i01_combinee --ground-preset e4-125
jeu --level a02_hall_one
jeu --level a03e3_interruptions
jeu --level a03e2_tiers
jeu
```

À vérifier :

- le bandeau ACTION-02 sous le bandeau SOL, qui indique `sharp` et un zoom inférieur à 2 dans la scène combinée ;
- l'image tremble sans écran noir ;
- le rouge monte au fil d'une longue lutte ;
- Échap met en pause sans décalage d'image ;
- Y coupe les accents ;
- la touche 6 change le mode de zoom ;
- le clic droit lâche ou retourne.

## 13. Limites

- Le rendu réel est vérifié sous Xvfb (Mesa, Linux). Le job macOS refait la même vérification à titre informatif ; seul l'essai du porteur vaut pour macOS.
- Le contrôle d'image mesure la présence du contenu et du HUD par couleurs, pas leur exactitude au pixel près.
- Les traces sont des empreintes de simulation sur 30 s scriptées : elles ne garantissent pas l'identité du rendu, ni des parties plus longues. Elles ne sont pas portables d'une machine à l'autre sur 15 scènes sol, pour une cause non identifiée (§ 4). La comparaison se fait donc à machine égale.
- Les sons ne sont pas écoutés. Le budget sonore n'a pas changé (option A).
- Pause et Y sont mesurés sur des images réelles à des instants fixes, sans test automatique en CI.
- R1 (a) et A-I3 sont tranchés : les comportements sont conservés (§ 14). Les anomalies encore ouvertes sont listées au § 15.

## 14. Réception et clôture (18/12/2026)

**Contre-revue de l'orchestrateur** (15/12, commentaire 7744006516 sur #49), au SHA `de81b01`. Avis favorable avec réserves, prêt pour la réception macOS, aucune fusion à ce stade. L'orchestrateur a vérifié :

- l'ascendance ;
- les 5 jobs du run 49582885605 ;
- T7 réel sous Linux et macOS ;
- par sondage, les corrections S1 à S4, e4-15 et R1 (b).

**Réception manuelle du porteur** (18/12, commentaire 7854702448 sur #49), au SHA `de81b014e19714b8b6f47d1401143eded1c37ab0` : **11/11 critères validés, aucune remarque.**

| Critère | Résultat |
|---|---|
| Caméra dynamique D | Validé |
| Tremblement pendant le dézoom | Validé |
| Rouge progressif | Validé |
| Absence d'écran noir | Validé |
| À-coups et impacts | Validé |
| Durée des luttes e4-15 | Validé |
| Lisibilité et visée | Validé |
| Commandes à la souris | Validé |
| Pause et reprise | Validé |
| Sons et battements de cœur | Validé |
| Menu des scènes | Validé |

**Arbitrages clos** (mandat de clôture du porteur, 18/12) :

| Arbitrage | Décision | Effet sur le moteur |
|---|---|---|
| A-I1 — R1 (a), maintien d'une menace cachée | **Conserver** : la vue peut se ré-élargir dans la limite de sa largeur au moment de la perte de vue ; pas de cliquet | aucun |
| A-I2 — essai macOS de la scène combinée | **Validé** (11/11) | aucun |
| A-I3 — menace tuée ou désarmée en vue pendant l'élargissement | **Conserver** le comportement préexistant (+0,056, soit 3,1 % de la demande 1,789) ; pas d'extension de la correction R1 (b) | aucun |
| e4-15 | **Réglage par défaut définitif** du pack sol ; e3 et e4-125 restent des comparateurs | aucun (déjà en place) |

Ces arbitrages ne sont pas des demandes de modification du moteur. Aucune autre modification du gameplay n'est demandée.

## 15. État de clôture

**Code exécutable identique à celui réceptionné.** Depuis `de81b01`, seuls des fichiers sous `docs/review/integration-01-e1/` ont changé. Le SHA final et la vérification (`git diff --stat de81b01 HEAD`) sont donnés dans le rapport de clôture sur #49. Rien ne change dans `src/`, `tests/`, `tools/`, `.github/`, `Content/` ou `Mods/`.

**Garde-fous conservés.** Rien n'est abaissé :

- T1 à T3 contre les références versionnées, et à machine égale en CI ;
- T4 à T8, cas nommés ;
- le contrôle d'image réel et ses témoins négatifs ;
- l'instantané thermique.

**Mutations survivantes, tracées** (§ 8, `mesures/mutations.txt`) :

- **M18** (D regarde avant que les paires du sol se règlent) : équivalente **pour les données que lit D**. `GroundSystem.Settle` ne touche ni aux positions, ni aux armes, ni à la vie, ni à l'hostilité, ni à la vue. Ce n'est pas une preuve d'équivalence pour tout le moteur. À réexaminer si `Settle` se met un jour à modifier l'une de ces données.
- **M21** (correction R1 (b) étendue aux menaces lâchées en vue) : correspond exactement à l'arbitrage A-I3, conservé. Elle reste survivante par décision ; aucun test ne fige ce comportement.

**Anomalie ouverte : reproductibilité des empreintes de traces entre environnements.**

- 15 des 220 empreintes diffèrent entre le conteneur de travail et les runners GitHub. Elles concernent toutes des scènes sol de 30 s, sous les préréglages e3, e4-125 et e4-15.
- Les trois runners (Linux x64, Windows x64, macOS ARM64) donnent les mêmes valeurs, et les têtes sources y donnent exactement les mêmes empreintes que l'intégration. La liste complète, avec les deux valeurs, est dans `mesures/anomalie_reproductibilite_traces.txt`.
- La cause n'est pas identifiée. Les pistes écartées sont au § 4. On ne peut conclure ni à un déterminisme portable, ni à une cause matérielle.
- Mesures prises :
  - les références versionnées sont conservées, jamais réécrites ;
  - la CI recalcule les références des trois têtes sur sa propre machine et journalise les écarts ;
  - la garde reste différentielle, intégration contre têtes, à environnement égal.
- Les empreintes sont partielles (30 s scriptées, simulation seule) : elles ne démontrent pas une identité complète.

**Procédure locale de vérification des traces.** Si `IntegrationTraceTests` échoue sur une machine, voici comment distinguer une régression d'un écart d'environnement, sans toucher au fichier versionné :

```sh
# depuis la racine du dépôt, sur la branche à vérifier (git, dotnet et python3 requis, accès à origin)
python3 tools/ci/trace_references.py "${TMPDIR:-/tmp}/pain_traces_machine.json"
#   -> construit les trois têtes sources (bdfffd0, e66f686, 8460f8b) dans des worktrees temporaires,
#      écrit leurs empreintes pour CETTE machine et liste celles qui diffèrent du fichier versionné
PAIN_TRACE_REFERENCES="${TMPDIR:-/tmp}/pain_traces_machine.json" \
  dotnet test tests/TopDown.Tests -c Release --filter "FullyQualifiedName~IntegrationTraceTests"
```

- **Les tests passent ainsi** : la branche est identique à ses têtes sur cette machine. L'échec venait de l'environnement ; ajoutez les entrées listées par le script à l'anomalie ci-dessus.
- **Les tests échouent encore** : c'est une régression réelle de la branche.

Dans les deux cas, ne jamais copier le fichier produit par-dessus `tests/TopDown.Tests/Snapshots/integration_traces.json`. Seule une nouvelle génération sur les têtes sources, mandatée, peut le remplacer.

**Autres réserves non bloquantes de la contre-revue**, notées sans modification du code (clôture sans changement fonctionnel) :

- `tools/ci/check_render.py` pourrait vérifier explicitement, dans le journal, le niveau `i01_combinee` et une échelle de menace supérieure à 1, en plus de `sharp` et d'un zoom non entier. Le journal réel de la CI montre bien le cas exercé (`threat scale 1.310`).
- Les témoins négatifs de la CI sont synthétiques, obtenus en dégradant une image réelle. La mutation S1 réelle n'a été exécutée qu'en local (§ 5 et § 8).
- L'assemblage avec LEVEL-04 (1 791 tests) n'a pas été reproduit par l'orchestrateur.

**Préparation à la fusion.**

- **Conditions techniques réunies** : CI verte sur les 3 OS, PR sans conflit avec `main` (`bdfffd0`, inchangé), ascendance des deux chaînes conservée, réception du porteur acquise.
- **La PR reste en brouillon.** La fusion attend un mandat explicite de l'orchestrateur.
- LEVEL-04 (#25) reste indépendant ; sa fusion après #49 doit produire le changement attendu `_level04`, déjà reconnu par T1.
- Les branches sources (#32, #44 et leurs chaînes) ne sont pas modifiées.

