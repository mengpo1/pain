# ACTION-02/E0 — Cadrage par zones et engagement équitable (prototype A / B / C)

Mandat : [mengpo1/pain#26](https://github.com/mengpo1/pain/issues/26). Branche `claude/action-02-e0`, partie de `main` `bdfffd0` (vérifié ; la PR #25 n'est ni fusionnée ni intégrée).
Statut : **prototype expérimental, aucune valeur définitive, aucune fusion demandée.** Arrêt pour revue indépendante et choix du porteur.

## 0. En bref

- **Constat E0 (sur `main`)** : en ACTION, un garde armé voit à 430 unités et tire 0,325 s après avoir vu, à toute distance. La vue au repos fait 640 × 360 unités en 16:9 (512 × 384 en 4:3). Sur les quatre niveaux livrés, **32,5 % (16:9) à 39,4 % (4:3) des positions d'où un garde à son poste peut tirer sur le joueur sont hors de l'écran du joueur**. La ligne de vue est géométriquement réciproque partout où l'on peut se tenir ; la détection, elle, ne l'est pas (dos tourné : le garde ne perçoit qu'à 46 unités).
- **Prototype** : trois variantes commutables en jeu (touches `1` `2` `3`).
  - **A** — référence : rien ne s'applique (identique à `main`, vérifié pas à pas).
  - **B** — cadrage seul : la hauteur de vue dépend de la pièce où se trouve le joueur (400 / 500 / 615 unités), jamais des ennemis.
  - **C** — B + portée d'engagement (un garde ne met en joue que depuis l'intérieur de la vue garantie autour du joueur, sinon il s'approche) + mise en joue annoncée (0,6 s, dont 0,12 s de visée figée, son spatialisé, trait et reflet).
- **Résultat mesuré** : positions de tir hors écran 37,8 % → 9,1 % (B) → 0 % (C, par construction) sur six niveaux ; premiers tirs partis de hors écran dans la grande salle d'essai 100 % → 27 % → 0 % ; délai entre « le tireur est visible » et son premier tir 0,00 s → 0,06 s → 0,86 s (médianes). Aucun garde n'est rendu passif par la caméra : là où il tire dans la référence, il tire aussi en C, plus tard et de plus près.
- **Rien n'est activé par défaut** : tout passe par un pack d'essai (`tools/Prototypes/action02`, fichier `fairness.json`) qu'aucun profil ne charge. NOCT, SIGNAL et ACTION livrés sont inchangés (garde thermique intacte, 714 tests d'origine verts).

Essayer (macOS, depuis la racine du dépôt) :

```bash
dotnet run --project src/TopDown.Desktop -c Release -- --profile action --mods tools/Prototypes --mod action02 --level a02_hall
```

Protocole complet : [§ 10](#10-protocole-manuel-macos-a--b--c).

![A, B, C au même instant dans la grande salle](hall_abc.jpg)

Séquence animée (pilote automatique du jeu, mêmes 6 secondes dans les trois variantes) : [`hall_abc.gif`](hall_abc.gif), [`hall_abc.mp4`](hall_abc.mp4).

*Image ci-dessus : même scène, même instant (0,5 s après le départ, joueur immobile dans la salle, garde au nord-est à 280 unités, dont 240 en hauteur). A : le joueur est déjà mort, tué par un garde qu'il ne voyait pas. B : le garde est visible, le joueur est mort quand même (0,325 s ne laissent pas le temps de réagir). C : le garde est visible et met en joue (trait clair), le tir part 0,1 s plus tard. En bas à droite, la couche de mise au point (`F8`).*

---

## 1. Périmètre et garanties

| Exigence du mandat | Réalisation |
|---|---|
| Moteur générique, opt-in ACTION | Réglages dans un fichier de pack nouveau et facultatif, `fairness.json`. Sans ce fichier, `GameWorld.Fairness` est nul et aucune ligne du prototype ne s'exécute. Aucun pack livré ne le contient (test). |
| NOCT / SIGNAL identiques par défaut | Aucune classe couverte par la garde thermique n'est modifiée ; `ThermalProfileTests` passe sans régénération. Les 714 tests de `main` passent. |
| Contenus existants non modifiés | Aucun fichier sous `Content/` n'est touché. Les trois zones explicites écrites pour `demo`, `warehouse` et `offices` vivent dans le pack d'essai. |
| Scènes de test dédiées | `a02_hall`, `a02_hall_one`, `a02_hall_crowd`, `a02_hall_empty`, `a02_corridors` (générées par `tools/Prototypes/action02/tools/make_scenes.py`). |
| Balles inchangées | Portée, trajectoire, dégâts et dégâts collatéraux non modifiés (test `Bullets_are_left_alone`). |
| Pas de radar, flèche, ralenti ni invulnérabilité | Aucun. Les indices sont un son émis à la position du garde, un trait et un reflet sur son arme. |
| LEVEL-04, IA-02B | Non touchés. Rien de la PR #25. |
| Assets remplaçables | Deux sons de synthèse (`audio/aim_ready.wav`, `audio/aim_steady.wav`, produits par `tools/make_sounds.py`), identifiants dans `fairness.json`. |

---

## 2. E0 — mesures sur `main` (`bdfffd0`)

Les sondes sont dans `tests/TopDown.Tests/Probes/Action02E0Probes.cs` ; elles ne lisent que du code présent sur `main` et y ont été exécutées avant tout changement. Sorties brutes : [`mesures/e0_*_main.txt`](mesures/). Rejouées sur la branche, elles produisent des fichiers identiques à l'octet près (la variante A ne change rien).

### 2.1 Projection réellement affichée

La caméra calcule `zoom = hauteur fenêtre / viewHeight × zoom du profil × zoom utilisateur`. En pixel art (ACTION), ce zoom est **arrondi à l'entier le plus proche** (`PixelScale = max(1, round(zoom))`) et la scène est rendue dans une cible de `fenêtre / facteur` pixels, puis agrandie d'un facteur entier. La hauteur de monde visible n'est donc pas `viewHeight` mais `hauteur fenêtre / facteur`. (`VisibleWorld`, utilisé pour le tri d'affichage, ajoute une marge et n'est pas ce que voit le joueur ; il n'est pas utilisé ici.)

ACTION, `viewHeight` 400, zoom utilisateur 1 :

| Écran | Facteur | Monde visible (unités) |
|---|---|---|
| 4:3 1024 × 768 | 2 | 512 × 384 |
| 4:3 1600 × 1200 | 3 | 533 × 400 |
| 16:9 1280 × 720 · 1920 × 1080 · 2560 × 1440 | 2 · 3 · 4 | 640 × 360 |
| 16:9 3840 × 2160 | 5 | 768 × 432 |
| 16:10 1280 × 800 · 1920 × 1200 | 2 · 3 | 640 × 400 |
| 16:10 1440 × 900 | 2 | 720 × 450 |
| 16:10 1680 × 1050 | 3 | 560 × 350 |
| MacBook 1512 × 982 | 2 | 756 × 491 |
| MacBook 1728 × 1117 | 3 | 576 × 372 |
| 21:9 2560 × 1080 · 3440 × 1440 | 3 · 4 | 853 × 360 · 860 × 360 |
| 32:9 3840 × 1080 | 3 | 1280 × 360 |

- Selon la hauteur de fenêtre (600 à 2200 px), la hauteur visible réelle varie de **300 à 500 unités pour un nominal de 400** : la quantification entière pèse autant que le réglage lui-même.
- Le ratio n'agit que sur la largeur : de 512 unités (4:3) à 1280 (32:9) pour la même hauteur.
- Le zoom utilisateur (0,6 à 1,6) multiplie le zoom avant arrondi : à 1,6 la vue tombe à 427 × 240 en 720p.
- NOCT (430) et SIGNAL (340) ne sont pas en pixel art : leur hauteur visible est exactement celle du réglage.

Ce qui déplace la vue autour du joueur (ACTION, valeurs de `game.json`) :

| Cause | Formule | Écart maximal |
|---|---|---|
| Suivi | amorti exponentiel, raideur 9 /s | vitesse / 9 : **28 unités** à 250 u/s |
| Anticipation vers le curseur | 0,22 × (curseur − joueur) | **90 unités** (70 en largeur et 40 en hauteur avec une vue de 640 × 360) |
| Regard lointain (Maj) | 0,6 × (curseur − joueur) | **300 unités** |
| Secousses | traumatisme² × 12 | 12 unités, plus un recul amorti |

### 2.2 Perception, portée des armes, portée d'engagement

Trois grandeurs distinctes existent déjà dans le code, mais la troisième n'a pas de réglage propre :

| Grandeur | Où | Valeur (garde) |
|---|---|---|
| Perception | `ai.visionRange`, `visionAngleDegrees`, ligne de vue | 430 unités, cône de 120°, ligne de vue dégagée ; dos tourné, perception à 46 unités seulement (mesuré) |
| Réaction | `ai.reactionTime`, `turnSpeedDegrees` | 0,32 s ; premier tir mesuré **0,325 s** après l'apparition, à toute distance de 120 à 440 unités |
| Portée physique des armes | `weapon.range` | fusil à pompe 420 · PM 750 · pistolet 900 · revolver 1000 (impact immédiat) · fusil 1100 |
| Portée d'engagement de l'IA | conditions de `EnemyBrain.UpdateChase` | tire dès que : réaction écoulée, orienté à ± 0,2 rad, distance ≤ portée de l'arme, ligne de tir dégagée. Se rapproche seulement au-delà de 0,35 × portée (147 à 385 unités). **Aucune notion de ce que le joueur voit.** |

Duel dans une salle vide de 40 tuiles, joueur immobile, garde de face (4 armes × 3 directions × 12 distances, [`mesures/e0_offscreen_hall_main.txt`](mesures/e0_offscreen_hall_main.txt)) : le garde voit à 0,008 s, tire à 0,325 s, le joueur meurt entre 0,36 s (120 unités) et 0,46 s (400 unités, temps de vol du projectile). Verticalement, le tireur est **hors écran dès 180 unités en 16:9** (200 en 4:3) ; horizontalement dès 320 unités en 16:9 (280 en 4:3).

### 2.3 Tirs initiés hors écran sur les niveaux livrés

Pour chaque garde armé à son poste, on compte les tuiles où le joueur peut se tenir en étant à portée de vue et en ligne de vue du garde, et celles d'entre elles où le garde est alors hors de la vue au repos ([`mesures/e0_sight_lines_main.txt`](mesures/e0_sight_lines_main.txt)).

| Niveau | Lignes de vue garde → tuile | Hors écran 16:9 | Hors écran 4:3 |
|---|---|---|---|
| first_night (2 gardes armés) | 146 | 13 | 27 |
| warehouse (4) | 438 | 188 | 205 |
| offices (5) | 726 | 257 | 297 |
| demo (3) | 343 | 79 | 123 |
| **Total** | **1653** | **537 (32,5 %)** | **652 (39,4 %)** |

### 2.4 Réciprocité de la ligne de vue

`Physics.HasLineOfSight` a été appelé dans les deux sens sur toutes les paires de tuiles praticables de cinq niveaux ([`mesures/e0_reciprocity_main.txt`](mesures/e0_reciprocity_main.txt)) : 0,7 % à 1,2 % des paires sont asymétriques. La sonde [`mesures/a02_reciprocity_causes.txt`](mesures/a02_reciprocity_causes.txt) en donne la cause : **toutes** ont une extrémité sur une tuile de porte (le battant fermé occupe une partie de la tuile). Hors tuiles de porte, l'asymétrie est nulle sur les cinq niveaux.

La géométrie est donc réciproque partout où un personnage se tient réellement. La **détection** ne l'est pas, et ne doit pas l'être : cône de 120°, attention, dos tourné. Le prototype ne touche pas à la détection.

### 2.5 Ce que l'E0 établit

1. Le désavantage est réel et massif : un tiers des lignes de tir partent de hors écran, et la réaction de 0,325 s est plus courte que le temps humain de réaction, même quand le tireur est visible.
2. Il vient de deux causes indépendantes : la **vue** (360 unités de haut pour une perception à 430) et le **délai** (aucune préparation lisible). Élargir la vue seul ne suffit pas (variante B, § 4).
3. La quantification entière du pixel art rend la hauteur visible dépendante de l'écran : toute règle d'équité fondée sur « ce que le joueur voit » doit s'appuyer sur une valeur stable de la simulation, pas sur le rendu.

---

## 3. Prototype

### 3.1 Frontière caméra / simulation

```
tuiles + zones du niveau ──► FramingMap  (hauteur de vue demandée par tuile, calculée une fois)
position du joueur ────────► FramingDirector (hauteur de vue du moment, horloge de la simulation)
                                   │
                 ┌─────────────────┴──────────────────┐
                 ▼                                    ▼
      caméra (dessine cette hauteur,        enveloppe d'engagement
      interpolée entre deux pas)            (rectangle autour du joueur,
                                             ratio de référence 4:3, marge)
                                                      │
                                                      ▼
                                            EnemyBrain.EngageFairly
```

- Le cadrage est un **état de la simulation** (`GameWorld.Fairness`), avancé dans `GameWorld.Step` à 120 Hz à partir de la seule position du joueur. Il est déterministe et identique sur toutes les machines.
- La caméra **lit** cet état pour dessiner. Rien dans la simulation ne lit la caméra : ni la souris, ni Maj, ni la résolution, ni le ratio, ni le zoom utilisateur, ni les secousses, ni le mode de rendu.
- Les gardes lisent l'enveloppe, calculée depuis la hauteur de vue du moment au **ratio de référence** (4:3, le plus étroit que l'on garantit) moins une marge.

Valeurs stables utilisées par la simulation : la hauteur demandée par la tuile du joueur, la hauteur du moment (animée), le ratio de référence, la marge. Aucune n'est mesurée à l'écran.

### 3.2 Cadrage par zones

**Carte.** À la création du monde, `FramingMap.Build` attribue une hauteur de vue à chaque tuile, dans cet ordre :

1. **règle générique** sur les tuiles libres — trois règles comparées (§ 4.3) :
   - `room` (défaut) : les pièces sont les ensembles de tuiles libres bornés par les murs, les vitres et les seuils de porte ; une pièce demande le plus petit palier qui la contient (`max(hauteur + 2 marges, (largeur + 2 marges) / ratio de référence)`) ;
   - `sight` : 48 rayons depuis chaque tuile, portes considérées fermées ; palier selon la distance libre ;
   - `none` : premier palier partout (seules les zones écrites comptent) ;
2. **zones explicites** du niveau (`zones` dans `fairness.json`, rectangles en tuiles avec leur hauteur) : elles remplacent la règle ;
3. un **seuil de porte** prend la plus large des pièces qu'il relie ;
4. **anticipation** : une tuile plus large est annoncée aux tuiles d'où l'on y marche, sur 64 unités (2 tuiles), jamais à travers un mur ;
5. les murs minces et vitres contre lesquels on se tient prennent la plus large des tuiles voisines.

Rien d'autre n'est lu : ni acteur, ni état de porte, ni objet. Le cadrage ne peut donc pas trahir une présence.

![Hauteur de vue demandée par tuile](cartes_cadrage.png)

**Mouvement.** `FramingDirector` élargit immédiatement (0,35 s) et ne resserre qu'après 1,5 s passée sur des tuiles plus étroites (retour en 0,7 s), avec une interpolation adoucie en zoom. Aller et venir sur un seuil ne fait pas « pomper » la vue (test).

Tuiles par palier avec la règle `room` et les zones du pack ([`mesures/a02_framing_maps.txt`](mesures/a02_framing_maps.txt)) : demo 416 / 300 / 324 · warehouse 184 / 228 / 1124 · offices 0 / 142 / 1178 · a02_hall 63 / 0 / 929 · a02_corridors 238 / 0 / 376.

### 3.3 Rendu pixel art : cinq façons d'obtenir un zoom non entier

Le mandat demande de ne pas prétendre à un zoom continu s'il est quantifié. Mesure ([`mesures/a02_levels_on_screen.txt`](mesures/a02_levels_on_screen.txt)) : **en rendu entier, les trois paliers 400 / 500 / 615 s'écrasent sur presque tous les écrans.**

| Écran | Facteurs entiers | Hauteurs réellement visibles | Paliers distincts |
|---|---|---|---|
| 1280 × 720 | 2 / 1 / 1 | 360 / 720 / 720 | 2 |
| 1920 × 1080 | 3 / 2 / 2 | 360 / 540 / 540 | 2 |
| 2560 × 1440 | 4 / 3 / 2 | 360 / 480 / 720 | 3 |
| 3840 × 2160 | 5 / 4 / 4 | 432 / 540 / 540 | 2 |
| MacBook 1512 × 982 | 2 / 2 / 2 | 491 / 491 / 491 | **1** |
| MacBook 1728 × 1117 | 3 / 2 / 2 | 372 / 559 / 559 | 2 |

Cinq modes sont donc implémentés et commutables en jeu (touche `4`, option `--pixel-zoom`, réglage `framing.pixelZoom`) :

| Mode | Principe | Hauteur visible | Lisibilité | Coût mesuré¹ 720p / 1080p |
|---|---|---|---|---|
| `integer` | comme aujourd'hui : facteur entier | **quantifiée** (tableau ci-dessus) ; les transitions sautent | pixels parfaits | 12,5 / 20,7 ms |
| `nearest` | scène à la taille voulue, agrandie au plus proche voisin | exacte | pixels de largeur inégale (joints de carrelage de 1 ou 2 px), scintille pendant les transitions | 13,6 / 23,2 ms |
| `sharp` (défaut du pack) | agrandissement entier (plafond du zoom) dans une cible intermédiaire, puis réduction bilinéaire | exacte | pixels nets et réguliers, bords légèrement adoucis ; transitions fluides | 19,8 / 27,7 ms |
| `bilinear` | scène à la taille voulue, agrandie en bilinéaire | exacte | flou | 13,5 / 21,7 ms |
| `screen` | monde dessiné directement à la résolution de l'écran | exacte | texels inégaux, positions sous-pixel ; perd le rendu basse résolution (rotations lissées) | 13,8 / 25,2 ms |

¹ Temps moyen d'image (mise à jour + dessin) sur 300 images, médiane de 3 exécutions, scène `a02_hall_crowd`, **rendu logiciel sous Xvfb, sans carte graphique** : seul l'ordre de grandeur relatif a un sens. Référence A en `integer` : 9,8 ms (720p) et 21,1 ms (1080p) — B dessine une plus grande portion du monde. Sortie : [`mesures/a02_frame_time.txt`](mesures/a02_frame_time.txt). À mesurer sur le Mac du porteur (§ 10, étape 7).

![Les cinq modes, 1280 × 720, hauteur 615](zoom_modes_720.jpg)

*Détail de la même zone (seuil du couloir) agrandi 5×. `integer` montre une hauteur de 720 au lieu de 615 (facteur 1).* La même planche pour un écran de MacBook 1512 × 982 : [`zoom_modes_mac.jpg`](zoom_modes_mac.jpg).

Ce que le prototype ne prétend pas : en `integer`, il n'y a pas de zoom continu, et sur un MacBook 14" les trois paliers donnent la même image. L'enveloppe d'engagement, elle, ne dépend pas du mode (§ 8, limite 3).

### 3.4 Portée d'engagement (variante C)

L'**enveloppe** est un rectangle centré sur le joueur :

```
demi-largeur = hauteur de vue du moment × ratio de référence (4:3) / 2 − marge (48)
demi-hauteur = hauteur de vue du moment / 2 − marge (48)
```

| Hauteur de vue | Enveloppe (demi-largeur × demi-hauteur) |
|---|---|
| 400 | 219 × 152 |
| 500 | 285 × 202 |
| 615 | 362 × 260 |

Un garde armé d'une arme à feu, en poursuite :

- **hors de l'enveloppe** : il ne met pas en joue ; il **s'approche** (déplacement de poursuite existant) jusqu'à y entrer. Il a détecté le joueur exactement comme dans la référence ;
- **dans l'enveloppe** : il applique la mise en joue du § 3.5.

L'enveloppe ne lit ni la souris, ni Maj, ni la résolution, ni les secousses (test `Where_the_player_looks_changes_nothing_to_what_the_guard_does`). Regarder ailleurs n'empêche donc aucun tir : c'est le joueur qui choisit de ne pas regarder. La marge de 48 unités couvre le retard de suivi (28) et les secousses (12) avec le curseur près du joueur ; elle ne couvre pas l'anticipation vers le curseur (jusqu'à 90) ni Maj (jusqu'à 300) — voir l'arbitrage 4 (§ 9).

Les balles ne sont pas concernées : portée, trajectoire, dégâts, dégâts collatéraux et tirs déjà partis restent ceux du jeu.

### 3.5 Mise en joue annoncée (variante C)

- Le **premier tir** d'un engagement exige `prepareTime` (0,6 s) de visée ininterrompue (orienté, ligne de tir dégagée, dans l'enveloppe, à portée de l'arme). Le début est signalé par l'événement `AimStarted` : son à la position du garde (spatialisé par le moteur audio existant), trait de visée et reflet sur l'arme.
- Pendant les derniers `steadyTime` (0,12 s), l'orientation est **figée** (`AimSteadied`, second son) : le tir part le long de l'angle figé. C'est ce qui rend l'esquive possible contre les armes à impact immédiat (§ 4.2).
- Les **tirs suivants** partent à la cadence de l'arme, comme dans la référence, tant que la visée tient.
- Une visée rompue plus de `aimGrace` (0,25 s) — joueur à couvert, sorti de l'enveloppe, garde à terre — repart de zéro, avec une nouvelle annonce.
- Options, toutes désactivées dans le réglage de base : préparation plus courte à bout portant (`closeRange`, `closePrepareTime`) ; riposte depuis l'extérieur de l'enveloppe d'un garde touché (`returnFireTime`) ou d'un garde dont la cible vient de tirer à l'arme à feu (`answerShotsTime`) ; enveloppe désactivée (`envelope: false`, il ne reste que la préparation).

Le temps de réaction du garde (0,32 s) et son erreur de visée (3°) sont conservés : la préparation s'y ajoute sans les remplacer (0,608 s mesurés entre l'apparition et le premier tir, contre 0,325 s).

Le corps à corps, les chiens et les créatures ne sont pas concernés : seule la branche « arme à feu » de la poursuite passe par ces règles.

### 3.6 Réglages et préréglages

Tout est dans `tools/Prototypes/action02/fairness.json` (commenté). Modifier le fichier puis `F9` en jeu recharge le contenu. La touche `5` parcourt les préréglages, qui sont des remplacements partiels du réglage de base :

| Préréglage | Ce qu'il change |
|---|---|
| `court-400-80` | préparation 0,4 s, visée figée 0,08 s |
| `long-800-160` | préparation 0,8 s, visée figée 0,16 s |
| `proche-rapide` | préparation 0,32 s à moins de 140 unités |
| `riposte-3s` | un garde touché peut répondre 3 s depuis l'extérieur de l'enveloppe |
| `riposte-au-tir` | un garde peut répondre 2 s à un joueur qui vient de tirer à l'arme à feu |
| `sans-enveloppe` | pas d'enveloppe, préparation seule |
| `sans-preparation` | enveloppe seule, tir sans préparation |
| `regle-vue` | règle générique `sight` |
| `sans-regle` | règle générique `none` (zones écrites seulement) |
| `deux-paliers` | paliers 400 et 615 |
| `zoom-entier` | rendu `integer` |

---

## 4. Résultats A / B / C

Sondes : `tests/TopDown.Tests/Probes/Action02PrototypeProbes.cs`. Sorties brutes : [`mesures/a02_*.txt`](mesures/). Pour les rejouer : § 11.

### 4.1 Duels en salle vide

Joueur immobile, un garde de face ; 4 armes × 3 directions × 5 distances = 60 duels ([`mesures/a02_duels.txt`](mesures/a02_duels.txt)).

| | A | C |
|---|---|---|
| Premier tir (dans l'enveloppe) | 0,325 s | **0,608 s** |
| Premier tir depuis 430 unités au-dessus | 0,325 s, depuis 374 unités | 1,575 s, après s'être approché à 256 unités |
| Premiers tirs partis de hors écran, 16:9 | **32 / 60** | **0 / 60** |
| Premiers tirs partis de hors écran, 4:3 | **37 / 60** | **0 / 60** |

Un joueur immobile meurt dans les deux cas (pistolet à 200 unités : 0,400 s en A, 0,683 s en C). Le prototype ne rend pas invulnérable ; il donne le temps de voir et de bouger.

### 4.2 Peut-on esquiver le premier tir ?

Garde au-dessus du joueur, 100 graines ; le joueur part en courant vers la droite (250 u/s) à différents instants ([`mesures/a02_dodge.txt`](mesures/a02_dodge.txt)). Nombre de parties sur 100 où le **premier tir** touche :

| Arme, distance | Départ du joueur | A | C (0,6 / 0,12) | C sans visée figée | C 0,4 / 0,08 | C 0,8 / 0,16 |
|---|---|---|---|---|---|---|
| Pistolet, 200 | jamais | 86 | 86 | 86 | 86 | 86 |
| | dès le début | 6 | 0 | 9 | 0 | 0 |
| | 0,05 s avant le tir | 5 | 0 | 5 | 0 | 0 |
| Revolver (impact immédiat), 200 | jamais | 97 | 97 | 97 | 97 | 97 |
| | dès le début | **88** | **0** | 77 | 10 | 0 |
| | 0,10 s avant le tir | 96 | 0 | 96 | 1 | 0 |
| | 0,05 s avant le tir | 97 | 48 | 97 | 48 | 48 |
| Pistolet, 80 | jamais | 100 | 100 | 100 | 100 | 100 |
| | dès le début | **65** | **0** | 51 | 0 | 0 |
| | 0,05 s avant le tir | 82 | 0 | 82 | 0 | 0 |

Lecture :

- À 200 unités, le temps de vol d'une balle de pistolet suffit déjà à manquer un coureur, même en A.
- Contre une arme à **impact immédiat** ou à **courte distance**, courir ne sert à rien en A (65 à 97 touchés sur 100). C'est la **visée figée** qui change le résultat (0 sur 100), pas la durée de préparation : sans elle, C fait à peine mieux que A.
- La préparation, elle, sert à **voir venir** : elle ne rend pas le tir esquivable à elle seule.
- Un joueur qui ne bouge que 0,05 s avant un tir à impact immédiat est touché une fois sur deux : la fenêtre reste exigeante.
- Sans riposte, le joueur meurt dans 98 à 100 parties sur 100, en moins de 2,5 s (médiane) : les tirs suivants partent à la cadence de l'arme.

### 4.3 Lignes de vue sur six niveaux

Même comptage qu'au § 2.3, étendu aux scènes d'essai, par variante et par règle générique ([`mesures/a02_sight_lines.txt`](mesures/a02_sight_lines.txt), 2875 lignes de vue garde → tuile).

| | Hors écran 16:9 | Hors écran 4:3 | C : le garde peut viser sans être visible | C : le garde doit d'abord s'approcher |
|---|---|---|---|---|
| A | 1087 (37,8 %) | 1250 (43,5 %) | — | — |
| B / C, règle `room` + zones | 262 (**9,1 %**) | 348 (12,1 %) | **0** | 615 (21,4 %) |
| B / C, règle `sight` + zones | 255 (8,9 %) | 317 (11,0 %) | **0** | 543 (18,9 %) |
| B / C, règle `none` + zones | 862 (30,0 %) | 1117 (38,9 %) | **0** | 1418 (49,3 %) |

- **B seul divise par quatre** les positions de tir hors écran mais ne les supprime pas : la perception à 430 unités dépasse encore la demi-hauteur de 307 unités d'une vue de 615.
- **C les supprime par construction**, quelle que soit la règle ; le prix est qu'un garde sur cinq doit marcher avant de tirer (un sur deux sans élargissement de la vue).
- Les règles `room` et `sight` donnent des résultats voisins. `room` produit une hauteur par pièce, stable et prévisible ; `sight` varie de tuile en tuile dans une même pièce et coûte 30 à 70 fois plus à calculer (3 à 5 ms une fois par niveau). `room` est retenue par défaut pour l'essai.

### 4.4 Rencontres le long d'un parcours

Le joueur suit un trajet fixe à 250 u/s **sans riposter**, 30 graines par cas ([`mesures/a02_encounters.txt`](mesures/a02_encounters.txt)). « Préavis » : temps pendant lequel le tireur a été dans la vue au repos (16:9) avec une ligne de vue avant son premier tir.

| Niveau | Variante | Premiers tirs hors écran 16:9 / 4:3 | Préavis médian | Mort médiane |
|---|---|---|---|---|
| a02_hall (3 gardes) | A | 100 % / 100 % | 0,00 s | 4,18 s |
| | B | 27 % / 27 % | 0,06 s | 4,18 s |
| | C | **0 % / 0 %** | **0,86 s** | 5,77 s |
| a02_hall_crowd (7 gardes) | A | 91 % / 91 % | 0,00 s | 2,69 s |
| | B | 17 % / 17 % | 0,06 s | 2,69 s |
| | C | **0 % / 0 %** | **0,86 s** | 4,15 s |
| a02_corridors | A | 0 % / 86 % | 0,02 s | 2,37 s |
| | B | 0 % / 0 % | 0,71 s | 2,37 s |
| | C | 0 % / 0 % | 1,18 s | 2,71 s |
| warehouse | A | 100 % / 100 % | 0,00 s | 3,07 s |
| | B | 0 % / 0 % | 0,33 s | 3,07 s |
| | C | 0 % / 0 % | 0,69 s | 3,53 s |
| demo | A · B | 0 % / 0 % | 0,33 s | 2,05 s |
| | C | 0 % / 0 % | 0,69 s | 2,44 s |
| offices | A · B | 0 % / 0 % | 0,60 s | 3,69 s |
| | C | 0 % / 0 % | 1,20 s | 5,58 s |

- B ne change **aucune** date de mort (la simulation est identique à A, seule l'image change) ; il transforme des tirs invisibles en tirs visibles mais toujours trop rapides (préavis 0,06 s dans la salle).
- C donne partout un avertissement de 0,60 s (médiane) entre l'annonce et le tir, et un préavis visible de 0,7 à 1,2 s.
- Le joueur passif meurt 30 fois sur 30 dans toutes les variantes : la létalité est conservée.

### 4.5 Stabilité de la caméra

Sur ces parcours, la vue change 0 à 1 fois par partie et passe 0 à 15 % du temps en transition. Le maintien de 1,5 s empêche le va-et-vient au passage d'une porte (test `Crossing_back_and_forth_at_a_door_does_not_make_the_view_pump`).

### 4.6 Coût CPU

[`mesures/a02_cost.txt`](mesures/a02_cost.txt), meilleur de 5 :

| Niveau | Carte `room` | Carte `sight` | Pas sans réglages | A | B | C |
|---|---|---|---|---|---|---|
| warehouse | 0,08 ms | 5,4 ms | 10,8 µs | 10,7 µs | 10,7 µs | 10,4 µs |
| offices | 0,06 ms | 4,0 ms | 5,6 µs | 5,7 µs | 5,7 µs | 5,7 µs |
| demo | 0,05 ms | 3,0 ms | 6,2 µs | 6,2 µs | 6,2 µs | 6,2 µs |

La carte est calculée une fois au lancement du niveau. Le coût par pas (un pas dure 8333 µs à 120 Hz) est inchangé à la précision de la mesure. Le coût de rendu est au § 3.3.

---

## 5. Vérifications demandées

| Question du mandat | Réponse | Preuve |
|---|---|---|
| Le cadrage dépend-il du nombre, de la position, de l'alerte ou de la présence d'ennemis ? | Non. | La carte est construite sans lire un acteur ; `The_framing_asked_by_a_room_does_not_depend_on_who_is_in_it` (salle vide, 1, 3, 7 gardes, dont hors champ et derrière un mur : cartes identiques, deux règles) ; `The_view_follows_the_player_position_and_nothing_else` (même trajet, niveaux peuplés ou vidés : même hauteur de vue à chaque pas). Mutation M08 tuée. |
| Y a-t-il une fuite d'information par le zoom ? | Pas sur les ennemis. Le cadrage annonce la **géométrie** : la vue s'élargit deux tuiles avant le seuil d'une grande pièce. | Idem. |
| Un ennemi peut-il être rendu passif par des manipulations de caméra ? | Non. | `Where_the_player_looks_changes_nothing_to_what_the_guard_does` (curseur au bord opposé de l'écran, hors écran, regard lointain : trace du garde identique pas à pas) ; mutation M07 tuée. |
| Un garde qui tirait dans la référence tire-t-il encore ? | Oui, de plus près et plus tard. | `Every_guard_that_shoots_in_the_reference_also_shoots_under_the_rules` (60 placements : 12 directions × 5 distances de 80 à 430 unités). |
| Régression de navigation ou d'autres profils ? | Non constatée. | 714 tests de `main` verts, dont navigation IA-01 / IA-02A et la garde thermique ; variantes A et B identiques pas à pas à l'absence de réglages (§ 6). |
| La simulation dépend-elle du rendu ? | Non. | § 3.1 ; les tests tournent sans fenêtre ni caméra et pilotent l'enveloppe. |
| Balles modifiées ? | Non. | `Bullets_are_left_alone`. |

---

## 6. Tests automatisés et mutations

Suite complète : **777 tests, 0 échec** (`dotnet test tests/TopDown.Tests -c Release`) : les 714 tests de `main`, 51 tests du prototype (`Action02FairnessTests`) et 12 sondes de mesure, inertes sans `PAIN_PROBE_OUT`. Compilation sans avertissement.

Ce que couvrent les 51 tests :

| Groupe | Tests |
|---|---|
| Opt-in | aucun profil livré n'a de réglages ; aucun pack livré ne contient `fairness.json` |
| Référence inchangée | A et B identiques pas à pas à l'absence de réglages (signature complète du monde à chaque pas, 1800 pas, 2 graines) sur `demo`, `warehouse`, `offices`, `first_night` et les scènes d'essai, avec un joueur qui marche jusqu'aux gardes ; même identité sur 5 duels où le garde tire, C devant y différer ; C joue différemment ; changement de variante en cours de partie |
| Cadrage | indépendant de qui est dans la pièce (2 règles) ; la vue ne suit que la position du joueur ; une hauteur par pièce et annonce au seuil ; jamais à travers un mur ; pièce longue et basse ; zone écrite ; sans règle ; élargissement immédiat et resserrement après maintien ; pas de pompage au seuil |
| Engagement | premier tir attendu et annoncé ; visée figée ; cadence de l'arme ensuite ; approche hors enveloppe, dimensions exactes de l'enveloppe ; l'enveloppe suit la vue du moment ; le regard du joueur ne change rien (3 placements) ; tout garde qui tirait tire encore (60 placements) ; visée rompue re-préparée ; riposte d'un garde touché ; riposte au tir du joueur (et pas à un coup de batte) ; bout portant ; sans enveloppe ; balles intactes |
| Pack | chargement sans diagnostic, préréglages, préréglage appliqué en jeu sans changer la variante |

**Rouge / vert.** Les constats E0 sont les « rouges » mesurés sur `main` (§ 2) : 32 premiers tirs sur 60 partis de hors écran, 537 lignes de tir sur 1653. Les mêmes sondes sur la variante C donnent 0 sur 60 et 0 sur 2875 (§ 4). Les tests du prototype n'existent pas sur `main` (les classes non plus) ; leur capacité à échouer est établie par les mutations ci-dessous.

### Mutations

Trente mutations ont été appliquées une à une au moteur (script hors dépôt, restauration du fichier après chaque essai, arbre vérifié propre à la fin), en rejouant `Action02FairnessTests`. Journaux : [`mesures/mutations_1_before.txt`](mesures/mutations_1_before.txt), [`mesures/mutations_2_after.txt`](mesures/mutations_2_after.txt).

- **Première passe (42 tests) : 24 tuées, 6 survivantes.** La plus importante : M12 — la variante B pouvait appliquer les règles d'engagement sans qu'aucun test ne le voie, parce que le joueur scripté du test d'identité n'allait jamais jusqu'aux gardes. Le test « A et B identiques à la référence » n'avait donc pas de mordant sur les niveaux.
- **Corrections : 9 cas de test ajoutés et 2 tests renforcés** (identité sur des duels où le garde tire, avec vérification que C y diffère ; marche jusqu'aux gardes et obligation de tirs ennemis dans le test d'identité des scènes ; mur infranchissable pour l'annonce ; pièce longue ; enveloppe pendant la transition ; bout portant ; préréglage appliqué depuis une autre variante).
- **Seconde passe (51 tests) : 30 tuées sur 30.**

| N° | Mutation du moteur | 1re passe (42 tests) | 2e passe (51 tests) | Tests qui échouent (2e passe) |
|---|---|---|---|---|
| M01 | l'enveloppe est ignorée (un garde vise de n'importe où) | tuée | tuée | `A_guard_may_answer_a_player_who_fires_from_outside_the_view_when_the_setting_allows_it`, `An_attacked_guard_may_answer_from_outside_the_view_when_the_setting_allows_it` (+2) |
| M02 | le premier tir n'attend pas la préparation | tuée | tuée | `A_broken_aim_is_prepared_again`, `A_preset_applied_while_playing_replaces_the_rules_and_keeps_the_variant` (+7) |
| M03 | la visée n'est jamais figée | tuée | tuée | `The_first_shot_waits_for_the_preparation_and_is_announced`, `The_steady_aim_does_not_follow_a_player_who_moves` |
| M04 | la mise en joue n'est pas annoncée | tuée | tuée | `A_broken_aim_is_prepared_again`, `A_preset_applied_while_playing_replaces_the_rules_and_keeps_the_variant` (+3) |
| M05 | chaque tir est préparé à nouveau (plus de tirs à la cadence de l'arme) | tuée | tuée | `After_the_first_shot_the_weapon_fires_at_its_own_pace` |
| M06 | une visée rompue n'est jamais oubliée | tuée | tuée | `A_broken_aim_is_prepared_again` |
| M07 | l'enveloppe est centrée là où le joueur regarde | tuée | tuée | `At_close_range_the_preparation_may_be_shorter`, `Changing_the_variant_while_playing_takes_effect_at_once` (+5) |
| M08 | la vue s'élargit quand un ennemi est proche | tuée | tuée | `The_view_follows_the_player_position_and_nothing_else` |
| M09 | la vue se resserre sans attendre le maintien | tuée | tuée | `Crossing_back_and_forth_at_a_door_does_not_make_the_view_pump`, `The_view_widens_at_once_and_narrows_only_after_the_hold` |
| M10 | l'annonce d'une pièce plus large traverse les murs | **survit** | tuée | `A_wider_space_is_never_announced_through_a_wall` |
| M11 | la variante A applique les règles d'engagement | tuée | tuée | `Changing_the_variant_while_playing_takes_effect_at_once`, `Variants_A_and_B_leave_a_duel_as_it_is` (+1) |
| M12 | la variante B applique les règles d'engagement | **survit** | tuée | `Variants_A_and_B_leave_a_duel_as_it_is`, `Variants_A_and_B_play_like_the_game_without_the_settings` |
| M13 | la vue s'élargit aussi lentement qu'elle se resserre | tuée | tuée | `The_envelope_grows_with_the_view_and_not_ahead_of_it`, `The_view_widens_at_once_and_narrows_only_after_the_hold` |
| M14 | l'enveloppe prend la vue visée par la transition, pas la vue du moment | **survit** | tuée | `The_envelope_grows_with_the_view_and_not_ahead_of_it` |
| M15 | les zones écrites pour un niveau sont ignorées | tuée | tuée | `A_zone_written_for_the_level_replaces_the_generic_rule` |
| M16 | un garde touché ne riposte jamais de l'extérieur (option ignorée) | tuée | tuée | `An_attacked_guard_may_answer_from_outside_the_view_when_the_setting_allows_it` |
| M17 | la préparation plus courte à bout portant est ignorée | **survit** | tuée | `At_close_range_the_preparation_may_be_shorter` |
| M18 | une visée interrompue hors poursuite (cible perdue, garde à terre) est conservée | tuée | tuée | `A_broken_aim_is_prepared_again` |
| M19 | l'enveloppe prend le ratio 16:9 au lieu du ratio de référence | tuée | tuée | `Outside_the_guaranteed_view_the_guard_comes_closer_instead_of_shooting`, `The_envelope_grows_with_the_view_and_not_ahead_of_it` |
| M20 | la marge de l'enveloppe est ignorée | tuée | tuée | `A_guard_may_answer_a_player_who_fires_from_outside_the_view_when_the_setting_allows_it`, `An_attacked_guard_may_answer_from_outside_the_view_when_the_setting_allows_it` (+2) |
| M21 | un seuil de porte ne borne plus une pièce | tuée | tuée | `A_room_asks_for_one_height_and_a_wider_room_is_announced_at_its_door`, `A_wider_space_is_never_announced_through_a_wall` (+3) |
| M22 | la visée est figée mais le tir suit quand même la cible | tuée | tuée | `The_steady_aim_does_not_follow_a_player_who_moves` |
| M23 | appliquer un préréglage réinitialise la variante choisie en jeu | **survit** | tuée | `A_preset_applied_while_playing_replaces_the_rules_and_keeps_the_variant` |
| M24 | un monde reçoit l'expérience même sans pack (réglages par défaut) | tuée | tuée | `Shipped_profiles_have_no_fairness_settings`, `Variants_A_and_B_play_like_the_game_without_the_settings` |
| M25 | le cadrage n'est plus avancé par la simulation | tuée | tuée | `Crossing_back_and_forth_at_a_door_does_not_make_the_view_pump`, `The_envelope_grows_with_the_view_and_not_ahead_of_it` (+1) |
| M26 | la règle `room` ignore la largeur d'une pièce | **survit** | tuée | `A_long_room_asks_for_a_wide_view_even_when_it_is_low`, `A_wider_space_is_never_announced_through_a_wall` |
| M27 | la vue se resserre aussi vite qu'elle s'élargit | tuée | tuée | `The_view_widens_at_once_and_narrows_only_after_the_hold` |
| M28 | un garde hors enveloppe reste sur place au lieu de s'approcher | tuée | tuée | `A_guard_may_answer_a_player_who_fires_from_outside_the_view_when_the_setting_allows_it`, `An_attacked_guard_may_answer_from_outside_the_view_when_the_setting_allows_it` (+2) |
| M29 | un garde ne répond jamais aux tirs d'un joueur hors enveloppe (option ignorée) | tuée | tuée | `A_guard_may_answer_a_player_who_fires_from_outside_the_view_when_the_setting_allows_it` |
| M30 | un garde répond à un coup de batte comme à un tir | tuée | tuée | `A_guard_may_answer_a_player_who_fires_from_outside_the_view_when_the_setting_allows_it` |


---

## 7. Cas documentés séparément

Le prototype ne promet aucune invulnérabilité. Ces cas restent possibles et sont voulus ou assumés :

1. **Tirs déjà en vol.** Une balle partie continue, que le joueur sorte de l'enveloppe, change de pièce ou que la variante soit commutée. Un tir dont la préparation est achevée part même si le joueur vient de sortir de l'enveloppe depuis moins de 0,25 s (tolérance de visée).
2. **Tirs suivants.** Seul le premier tir d'un engagement est annoncé. Les suivants partent à la cadence de l'arme (PM : rafale) tant que la visée tient ; l'annonce vaut pour l'engagement.
3. **Tirs indirects et collatéraux.** Plombs dispersés, balles qui manquent leur cible et poursuivent leur course, tirs d'un garde sur une autre cible : aucun n'est filtré. Une balle peut atteindre le joueur depuis l'extérieur de l'enveloppe si elle a été tirée légitimement.
4. **Visibilité impossible.** L'enveloppe garantit que le tireur est dans la vue **au repos** d'un écran au moins aussi large que 4:3, zoom utilisateur ≤ 1, rendu à zoom exact. Le tireur peut rester invisible si : le joueur regarde ailleurs (curseur éloigné, Maj) ; la fenêtre est plus étroite que 4:3 ; le zoom utilisateur dépasse 1 ; le rendu `integer` montre moins que demandé (MacBook 14" : 491 unités au lieu de 615) ; un élément de décor ou d'interface le masque.
5. **Bord de zone.** En quittant une grande pièce, la vue (et donc l'enveloppe) ne se resserre qu'après 1,5 s ; un garde qui visait depuis la grande pièce garde ce droit pendant ce délai. En entrant, l'enveloppe grandit avec la vue (0,35 s), pas d'un coup.
6. **Portes.** Un garde qui ouvre une porte à l'intérieur de l'enveloppe doit encore préparer son tir (0,6 s à partir du moment où la ligne de tir est dégagée).
7. **Apparition.** Un garde qui apparaît ou débouche dans l'enveloppe suit la même règle : détection, réaction, préparation annoncée.
8. **Menaces opposées ou multiples.** Chaque garde a sa propre préparation et sa propre annonce ; deux gardes de part et d'autre du joueur sont tous deux dans la vue au repos. Sept gardes : 0 % de premiers tirs hors écran, mort médiane 4,15 s contre 2,69 s (§ 4.4).
9. **Corps à corps, chiens, créatures, armes lancées** : inchangés.

---

## 8. Limites

1. **Mesures de rendu en rendu logiciel** (pas de carte graphique dans l'environnement de travail). Les temps d'image ne valent que par comparaison ; à refaire sur macOS (§ 10).
2. **Aucun essai humain.** Les rencontres sont mesurées avec un joueur passif qui suit un trajet : elles mesurent l'avertissement offert, pas la difficulté ressentie ni le taux de réussite d'un joueur.
3. **Garantie de visibilité bornée** (cas 4 du § 7). En particulier le mode `integer` ne tient pas la garantie sur tous les écrans, et l'anticipation de la caméra vers le curseur (jusqu'à 90 unités) peut sortir de l'écran un garde situé au bord de l'enveloppe.
4. **Bande libre sur écran large.** L'enveloppe est calibrée sur 4:3 (demi-largeur 362 à 615) alors qu'un écran 16:9 montre 547 unités de chaque côté : un joueur en 16:9 voit, et peut viser, des gardes qui n'ont pas encore le droit de le mettre en joue. Voir l'arbitrage 5.
5. **Recul devant un garde.** Le joueur court à 250 u/s, un garde à 180 u/s : en reculant en terrain dégagé, le joueur peut tenir un garde hors de l'enveloppe tant que la pièce le permet, et tirer. Les options `riposte-au-tir` et `riposte-3s` existent pour cela ; elles ne sont pas activées par défaut.
6. **Garde sans chemin.** Un garde qui voit le joueur à travers une vitre depuis l'extérieur de l'enveloppe et n'a aucun chemin pour s'approcher ne tire pas en C (il tirerait en A).
7. **« Chercher un angle ».** Hors de l'enveloppe, le garde utilise le déplacement de poursuite existant (il vient vers le joueur). Aucun comportement de contournement n'a été ajouté.
8. **Indices provisoires.** Sons de synthèse, trait et reflet dessinés par le code ; aucune animation de mise en joue. Lisibilité sur sols clairs à juger à l'écran.
9. **Zones explicites dans le pack d'essai.** Elles sont rangées par identifiant de niveau dans `fairness.json`, pas dans les fichiers de niveau : y ajouter un champ modifierait la garde thermique. L'emplacement définitif est à décider à l'intégration.
10. **Ultralarge** : valeurs calculées (§ 2.1), non essayées sur un écran réel.

---

## 9. Arbitrages restant au porteur

1. **B ou C ?** B ne change pas la simulation et supprime les trois quarts des positions de tir hors écran, mais laisse 0,06 s de préavis. C supprime le reste et donne 0,6 s, au prix d'un comportement de garde modifié (approche, préparation).
2. **Paliers de hauteur** : 400 / 500 / 615, deux paliers seulement (`deux-paliers`), ou un nominal relevé partout.
3. **Mode de rendu** : `sharp` (proposé pour l'essai), `nearest`, `bilinear`, `screen`, ou rester en `integer` en acceptant des paliers écrasés et des transitions sautées.
4. **Marge de l'enveloppe** : 48 unités couvrent le suivi et les secousses. Couvrir aussi l'anticipation vers le curseur demanderait environ 140 unités, ce qui réduit l'enveloppe à 127 × 60 pour une vue de 400 (les gardes devraient presque venir au contact). Alternatives : réduire l'anticipation de la caméra en ACTION, ou assumer que regarder ailleurs est un risque choisi (état actuel).
5. **Ratio de référence** : 4:3 (garantie pour tous, bande libre en 16:9) ou 16:9 (pas de bande libre, garantie perdue en 4:3 et 16:10). Lié : faut-il activer `riposte-au-tir` pour qu'un joueur qui ouvre le feu de loin s'expose à la riposte ?
6. **Durées** : 0,6 / 0,12 s, 0,4 / 0,08 s ou 0,8 / 0,16 s ; préparation plus courte à bout portant ou non (`proche-rapide`).
7. **Tirs suivants** : annoncés une fois par engagement (état actuel) ou ré-annoncés après une pause.
8. **Règle générique** : `room`, `sight`, ou zones écrites à la main uniquement ; et qui écrit les zones des niveaux livrés.
9. **Zoom utilisateur et fenêtres étroites** : borner le zoom utilisateur à 1 en ACTION quand la règle est active, ou accepter la perte de garantie.
10. **Indices** : conserver le trait de visée ou ne garder que le son et la posture ; commande d'assets définitifs.
11. **Suite** : si une variante est retenue, l'intégration au profil ACTION (emplacement des réglages, zones par niveau, mise à jour assumée de la garde thermique pour ACTION seulement) relève d'un nouveau mandat.

---

## 10. Protocole manuel macOS (A / B / C)

Prérequis : SDK .NET 10, dépôt sur la branche `claude/action-02-e0`.

```bash
git fetch origin claude/action-02-e0
```

```bash
git checkout claude/action-02-e0
```

```bash
dotnet build TopDown.slnx -c Release
```

Lancer la grande salle (variante C par défaut) :

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --mods tools/Prototypes --mod action02 --level a02_hall
```

Touches propres à l'essai (actives seulement avec le pack) :

| Touche | Effet |
|---|---|
| `1` `2` `3` | variante A, B, C (effet immédiat, sans relancer) |
| `4` | mode de rendu suivant (`integer` → `nearest` → `sharp` → `bilinear` → `screen`) |
| `5` | préréglage suivant (`base` puis la liste du § 3.6) |
| `0` | affiche ou masque l'étiquette en haut de l'écran (`ACTION-02  C  [base]  sharp x1.17  615`) |
| `F8` | couche de mise au point : hauteur demandée par tuile (teinte du bleu, palier le plus étroit, à l'orange, le plus large), zones écrites (cyan), vue au repos au ratio de référence (blanc), enveloppe (jaune), cercles de mise en joue (jaunes, rouges quand la visée est figée) |
| `F1` | panneau de débogage (variante, hauteur de vue, enveloppe, rappel des touches) |
| `F9` | recharge le contenu après modification de `fairness.json` |
| `R` | recommencer |

Étapes :

1. **Référence (A).** Touche `1`. Depuis l'antichambre, traverser le couloir et entrer dans la salle. Attendu : mort rapide, souvent par un garde invisible (au nord ou à l'est). Noter l'impression de « tir venu de nulle part ».
2. **Cadrage seul (B).** `R`, touche `2`. Même trajet. Attendu : la vue s'élargit en 0,35 s deux tuiles avant le bout du couloir ; les trois gardes sont visibles en entrant ; les tirs partent toujours 0,3 s après la détection. Revenir dans l'antichambre : la vue se resserre après 1,5 s. Faire des allers-retours sur le seuil : la vue ne doit pas pomper.
3. **Cadrage + engagement (C).** `R`, touche `3`. Même trajet. Attendu : un son bref à la position du garde qui met en joue, un trait clair depuis son arme, un second son 0,12 s avant le tir ; un pas de côté pendant la préparation fait manquer le premier tir. Le garde du sud, de dos, ne réagit pas tant qu'il n'a pas perçu le joueur. Activer `F8` : les gardes hors du rectangle jaune avancent sans tirer.
4. **Regarder ailleurs.** En C, maintenir Maj et pointer à l'opposé d'un garde : il doit tirer exactement comme à l'étape 3 (aucune protection par la caméra).
5. **Autres scènes.** Remplacer `a02_hall` par `a02_hall_crowd` (7 gardes), `a02_hall_one` (1 garde), `a02_hall_empty` (salle vide : la vue doit se comporter exactement comme dans les scènes peuplées), `a02_corridors` (couloirs et petites pièces), puis `demo`, `warehouse`, `offices`.
6. **Préréglages.** Touche `5` en C : comparer `court-400-80`, `long-800-160`, `sans-enveloppe`, `sans-preparation`, `riposte-au-tir` (prendre le pistolet de l'antichambre et tirer de loin), `regle-vue`, `deux-paliers`.
7. **Rendu.** Touche `4` dans la grande salle, en marchant : juger la netteté et le scintillement de chaque mode, en particulier pendant les transitions au seuil. Mesure du temps d'image (affichée dans le terminal en fin d'exécution) :

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --mods tools/Prototypes --mod action02 --level a02_hall_crowd --variant B --pixel-zoom sharp --frames 600
```

   Refaire avec `--pixel-zoom integer`, `nearest`, `bilinear`, `screen` et avec `--variant A`.
8. **Fenêtre.** Redimensionner la fenêtre (4:3, 16:10, très large) et passer en plein écran (`F11`) : en modes à zoom exact la hauteur visible ne change pas ; en `integer` elle saute.
9. **Non-régression.** Lancer le jeu sans le pack, dans chaque profil : rien de l'essai ne doit apparaître (pas d'étiquette, touches `1` à `5` sans effet, `F8` vide).

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --level warehouse
```

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile noct
```

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile signal
```

Lancement direct dans une variante, un préréglage ou un mode : `--variant A|B|C`, `--preset <nom>`, `--pixel-zoom <mode>`, `--debug framing`.

À noter pendant l'essai : la variante préférée ; la hauteur à laquelle les personnages restent lisibles sur l'écran utilisé ; le mode de rendu acceptable ; si 0,6 s paraît trop long ou trop court ; si l'approche des gardes hors enveloppe paraît naturelle ou artificielle ; si le trait de visée est nécessaire.

---

## 11. Reproduire les mesures, inventaire du diff

Mesures E0 (aussi exécutables sur `main`) et mesures du prototype :

```bash
PAIN_PROBE_OUT=/tmp/a02 PAIN_PROBE_TAG=branch dotnet test tests/TopDown.Tests -c Release --filter "FullyQualifiedName~Action02E0Probes|FullyQualifiedName~Action02PrototypeProbes"
```

Sans `PAIN_PROBE_OUT`, ces sondes ne font rien (elles passent en quelques millisecondes dans la suite normale).

Tests du prototype seuls :

```bash
dotnet test tests/TopDown.Tests -c Release --filter "FullyQualifiedName~Action02FairnessTests"
```

### Inventaire du diff (par rapport à `main` `bdfffd0`)

| Fichier | Nature |
|---|---|
| `src/TopDown.Core/Fairness/FairnessSettings.cs`, `FramingMap.cs`, `FramingDirector.cs`, `FairnessRuntime.cs` | nouveau : réglages, carte de cadrage, mouvement de la vue, état par monde |
| `src/TopDown.Core/Ai/EnemyBrain.cs` | `EngageFairly` et `BreakAim` ; la branche « arme à feu » de la poursuite y passe **seulement** si `GameWorld.Fairness` existe et que la variante est C ; l'ancien corps de `Update` est renommé `Think` sans autre changement |
| `src/TopDown.Core/World/GameWorld.cs`, `LevelBuilder.cs`, `Events.cs`, `Definitions/DefinitionSet.cs` | propriété `Fairness` (nulle par défaut), avance du cadrage dans `Step`, événements `AimStarted` / `AimSteadied` |
| `src/TopDown.Content/ContentLoader.cs`, `ContentDatabase.cs`, `ContentValidator.cs` | lecture et validation du fichier facultatif `fairness.json` |
| `src/TopDown.Desktop/Graphics/Camera2D.cs`, `PostProcessor.cs` | seconde surcharge de `SetViewport` (hauteur choisie, mode de rendu) ; chemin de rendu à zoom quelconque, emprunté seulement quand le cadrage est actif |
| `src/TopDown.Desktop/Screens/PlayScreen.cs`, `GameHost.cs`, `Program.cs`, `Ui/DebugOverlay.cs` | touches et options de l'essai, étiquette, indices de mise en joue, couche `F8`, option `--debug`, temps d'image moyen affiché avec `--frames` |
| `tools/Prototypes/action02/` | pack d'essai : réglages, zones, préréglages, scènes, sons, générateurs |
| `tests/TopDown.Tests/Action02FairnessTests.cs`, `Action02Support.cs`, `Probes/Action02E0Probes.cs`, `Probes/Action02PrototypeProbes.cs` | tests et sondes |
| `docs/review/action-02/` | ce rapport, mesures, images |

Aucun fichier sous `Content/` ou `Mods/`, aucun test existant, aucun instantané de la garde thermique n'est modifié.
