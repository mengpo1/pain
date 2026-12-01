# SIGNAL-01B — Signal ne propose que ses propres niveaux

Ticket : mengpo1/pain#18 (autorisation de modifier `Mods/NoctInspired/game.json` dans son dernier commentaire).
Étude et recommandation : mengpo1/pain#17. Base : `main` b0f27e3. Branche : `claude/youthful-noether-typ76w`.

## Décision appliquée : option O1

- `Mods/NoctInspired/game.json` déclare `"extraLevels": []`, avec un commentaire. C'est le seul fichier de
  contenu modifié. Sans cette ligne, Signal héritait des niveaux en plus du pack action (`arena`, `demo`).
- La campagne de Signal ne change pas (`outpost`, `tunnels`). Les menus Action et Noct ne changent pas.
- `demo` et `arena` restent chargés par Signal : `--profile signal --level demo` (ou `arena`) les lance
  toujours, comme lancements techniques hybrides.
- Rien d'autre :
  - pas de nouvelle démo Signal, pas d'IA-02 ;
  - ni moteur, ni IA, ni musique, ni asset, ni niveau, ni autre fichier de mod ;
  - ni la CI ni l'instantané thermique.

![Menus « Jouer » des trois profils, avant et après](menus_avant_apres.png)

| Profil | Campagne | En plus, avant | En plus, après |
|---|---|---|---|
| `action` | `first_night`, `warehouse`, `offices` | `arena`, `demo` | `arena`, `demo` |
| `noct` | `installation` | `noct_demo` | `noct_demo` |
| `signal` | `outpost`, `tunnels` | `arena`, `demo` (hérités) | aucun |

## Niveaux proposés, niveaux chargés

- **Proposé** : listé dans le menu « Jouer », c'est-à-dire la campagne puis les niveaux en plus, s'ils existent
  et sont valides (`ContentDatabase.PlayableCampaign` et `PlayableExtraLevels`, `MenuScreen.LevelItems`).
- **Chargé** : présent dans le contenu du profil. Un mod hérite de tous les niveaux du pack de base.
- **Lancement technique** : `--level <id>` démarre tout niveau chargé et valide (`GameHost.CreateFirstScreen`).
  Un niveau hors campagne est joué seul. Dans un profil thermique, un niveau du pack action lancé ainsi est
  hybride : règles, thème et HUD du profil, mais images, chien et musique (`music.action`) du pack action.
- **Exceptions graphiques de ces lancements**, déjà connues et inchangées :
  - les plantes de `first_night`, `warehouse` et `offices` rapprochées des murs fins (LEVEL-01, LEVEL-02)
    peuvent chevaucher les murs pleins ;
  - les 15 meubles de `demo` (LEVEL-03B) touchent la face des murs pleins sans les chevaucher.

![--profile signal --level demo puis --level arena, après 300 images en pilote automatique](lancements_techniques_signal.png)

Le lancement `--profile signal --level demo` donne la même image, au pixel près, avec le contenu de `main` et avec
celui de cette branche (300 images, pilote automatique). Dans les deux cas, le pilote meurt avant la fin, comme
avant.

## Garde thermique (`ThermalProfileTests`)

Tout ce que Noct et Signal chargent est toujours comparé à l'instantané de `2285c08`
(`tests/TopDown.Tests/Snapshots/thermal_profiles.json`, non régénéré).

- **Dérogation supprimée.** La dérogation « niveau proposé » de `signal: level:demo` (`OfferedLevelDerogations`,
  LEVEL-03B) n'existe plus. Un niveau qu'un profil propose doit être identique à la référence.
- **Les 15 positions de `demo`** passent désormais, dans les deux profils, par la règle des niveaux non proposés,
  la même que pour LEVEL-01 et LEVEL-02 :
  - chaque meuble est cherché à sa place approuvée (sprite et position exacts) ;
  - il est remis à sa place d'avant le temps de la comparaison, puis restauré (try/finally) ;
  - le niveau doit alors être identique à la référence.
- **`game` de Signal.** Le seul écart admis (`DeclaredExtraLevels`) est `extraLevels` passé de
  `["arena", "demo"]` à exactement `[]`.
  - La valeur de référence est remise le temps de la comparaison, puis restaurée (try/finally).
  - Le reste de `game` doit être identique : campagne, thème, règles, caméra, ressenti, sons, musique du menu.
  - Le test principal vérifie aussi que l'empreinte du contenu est la même avant et après la comparaison.
- **`game` de Noct** est comparé tel quel.
- **LEVEL-01 et LEVEL-02** gardent leurs protections : les niveaux ajustés ne sont proposés par aucun profil
  thermique, et leurs meubles sont vérifiés à leur place.

Falsifications, chacune avec l'entrée qui doit la signaler :

| Profil | Changement | Entrées signalées |
|---|---|---|
| Signal | `demo` proposé de nouveau | `game`, `level:demo` |
| Signal | `arena` proposé de nouveau | `game` |
| Signal | `arena` et `demo` proposés de nouveau | `game`, `level:demo` |
| Signal | campagne réordonnée | `game` |
| Signal | `first_night` ajouté à la campagne | `game`, `level:first_night` |
| Signal | thème changé | `game`, `theme` |
| Signal | une règle changée | `game`, `rules` |
| Signal | musique du menu, caméra | `game` |
| Signal | meuble ajouté, taille changée, autre meuble déplacé (`pool_table`) | `level:demo` |
| Signal | meuble déplacé dans `arena`, `outpost`, `first_night` | l'entrée du niveau |
| Signal et Noct | chacun des 15 meubles de `demo` décalé de 0,05 tuile (30 cas) | `level:demo` |
| Noct | `demo` proposé | `game`, `level:demo` |
| Noct | `arena` proposé | `game` |
| Noct | `first_night` ajouté à la campagne | `game`, `level:first_night` |
| Noct | `extraLevels` vidé comme Signal | `game` |
| Noct | meuble décalé ou redimensionné dans `demo`, meuble déplacé dans `arena` | l'entrée du niveau |

## Contrôle permanent de provenance (`OfferedLevelProvenanceTests`)

**Règle.** Un niveau proposé par Noct ou Signal ne prend au pack action (`base`) ni texture, ni musique, ni
ambiance.

- La provenance est lue dans `AssetCatalog`, par `AssetEntry.PackId`, sur le contenu chargé par `ContentLoader`.
- La musique contrôlée est celle que le jeu joue : celle du niveau, sinon celle du menu du profil.
- Les niveaux chargés mais non proposés ne sont pas contrôlés.

**Parcours.** Le test part du niveau et suit les définitions qu'il nomme, puis toutes les chaînes de leur JSON
qui désignent une ressource :

- tuiles : légende, symboles de porte, tuiles en lesquelles elles se cassent ;
- portes : symboles et portes listées ;
- personnages : placés, joueur, apparus par un déclencheur ;
- animations de ces personnages : nommées, ou tout leur jeu (`animationSet`). Chaque animation tire toutes ses
  images d'une seule planche, sa texture ;
- armes :
  - au sol et en butin (inventaire du joueur, objets, conteneurs) ;
  - celle que tient chaque personnage : celle que le niveau lui donne, sinon celle de sa définition
    (comme `LevelBuilder`) ; un personnage apparu par un déclencheur tient celle de sa définition ;
  - son arme naturelle ;
- meubles, décors, toits, objets, conteneurs (image utilisée comprise), sons des déclencheurs.

**Sons partagés admis.** Ce sont les effets du pack action que les niveaux thermiques utilisaient déjà, au
nombre de 12 : `death`, `empty`, `flare`, `glass`, `groan`, `hit_blunt`, `hit_sharp`, `pickup`, `pistol`,
`revolver`, `shotgun`, `swing`.

- Un autre son du pack action fait échouer le test jusqu'à ce qu'il soit examiné et ajouté.
- Chaque son de la liste doit être utilisé par un niveau proposé.

| Profil | Niveau proposé | Sons partagés | Lesquels (`sound.`) |
|---|---|---|---|
| Signal | `outpost` | 11 | death, empty, flare, glass, groan, hit_blunt, hit_sharp, pickup, pistol, shotgun, swing |
| Signal | `tunnels` | 9 | death, empty, flare, groan, hit_sharp, pickup, revolver, shotgun, swing |
| Noct | `installation` | 8 | empty, glass, hit_blunt, hit_sharp, pickup, pistol, shotgun, swing |
| Noct | `noct_demo` | 7 | empty, glass, hit_sharp, pickup, pistol, shotgun, swing |

La sonde de l'étude trouvait 7 sons pour `installation`. Le test suit aussi le butin : le `shotgun` trouvé
dans un conteneur ajoute `sound.shotgun`, déjà dans la liste.

**Exclusions globales**, explicites dans `GlobalArtPrefixes`. Aucun niveau ne choisit ces ressources ; elles
valent pour tous les niveaux du profil.

- Textures `fx.*` : sang, chairs, éclair de tir, balles, étincelles, éclats, fumée.
- Textures `ui.*` : viseur, flèche.
- Polices : choisies par le thème du profil.
- Sons génériques de `game.json`, modificateurs : choisis au menu.

Le moteur dessine les textures `fx.*` et `ui.*` par un identifiant fixe. Le test vérifie que chaque pack
thermique remplace les 13 textures `fx.*` et `ui.*` et fournit la police de son thème (`font.mono`).

**Rouge et vert.**

- Avec le `game.json` de `main`, le test échoue pour Signal : `demo` (45 textures, `music.action`,
  `sound.dog_bark`, `sound.smg`) et `arena` (les 17 textures du chien, `music.action`, `sound.dog_bark`).
- Il passe pour Noct.
- Il passe avec O1.
- `The_action_levels_signal_no_longer_offers_would_fail_the_check` garde ces constats en permanence : il échoue
  si un de ces niveaux est proposé de nouveau.

**Chemins.** `The_check_follows_every_path_to_an_asset` donne à `outpost` une ressource du pack action par un
seul chemin, pour 27 chemins.

1. La ressource, ou une définition neuve qui l'utilise, existe sans que rien n'y mène : le niveau passe.
2. Le chemin testé, et lui seul, y mène : le niveau échoue.

`A_default_weapon_counts_only_when_the_character_holds_it` fixe la règle de l'arme tenue.

## Menus et lancements (`ProfileMenuTests`)

- Profils lus dans `Content/profiles.json` : `action` sans mod, `noct` avec `noct_prototype`, `signal` avec
  `noct_inspired`.
- Menu exact de chaque profil (campagne, niveaux en plus, aucun niveau invalide), voir le tableau plus haut.
- Signal lance toujours `demo` et `arena` en ligne de commande. Ils sont chargés, valides, hors campagne et hors
  menu. Ce sont les mêmes niveaux que dans Action : même carte, mêmes meubles, `music.action` du pack `base`.
- `outpost` et `tunnels` gardent `music.dread` et `ambience.drone`, du pack `noct_inspired`. La musique du menu
  de Signal reste `music.dread`.

## Rouge sur `main`

Suite complète avec le seul `Mods/NoctInspired/game.json` de `main` remis en place : **24 échecs**, tous
attendus, et rien d'autre.

- 15 × `The_guard_catches_any_of_the_15_demo_props_shifted`, pour Signal. `demo` étant proposé, le niveau est
  signalé en bloc et non meuble par meuble.
- `The_thermal_profiles_load_exactly_what_they_loaded_before_the_calibration` : `signal: game: extraLevels
  [arena, demo] instead of the approved []` et `signal: level:demo changed`.
- `The_thermal_profiles_offer_only_their_own_levels`.
- `The_levels_a_thermal_profile_offers_take_no_texture_music_or_ambience_from_the_action_pack`, pour Signal.
- 2 × `The_action_levels_signal_no_longer_offers_would_fail_the_check`.
- `Every_shared_action_sound_is_used_by_an_offered_thermal_level` : `sound.dog_bark` et `sound.smg` en plus.
- `Each_profile_offers_exactly_its_menu`, pour Signal.
- 2 × `Signal_still_starts_the_action_demo_and_arena_from_the_command_line` : ils sont dans le menu.

Les mêmes tests passent pour Action et Noct.

## Mutations du code de test

Chaque ligne affaiblit volontairement le code des tests, une seule fois, puis relance la classe concernée.
Le code a été restauré après chaque essai.

| Mutation | Tests en échec |
|---|---|
| G1. Ne plus restaurer `extraLevels` après la comparaison | 16 : test principal (empreinte modifiée), 15 meubles de Signal |
| G2. Admettre toute valeur de `extraLevels` | 3 : `demo`, `arena`, les deux proposés de nouveau |
| G3. Ne plus comparer le reste de `game` | 6 : règle, campagne réordonnée ou étendue, caméra, musique du menu, thème |
| G4. Rétablir une dérogation pour un niveau proposé | 5 : `demo` ou `first_night` proposés, dans Noct et dans Signal |
| P1. Ne plus suivre les jeux d'animations | 3 : chemin « jeu d'animations », constats de `demo` et `arena` |
| P2. Ignorer les personnages apparus par un déclencheur | 2 : chemin « déclencheur », arme tenue |
| P3. Ignorer les armes du butin | 3 : inventaire du joueur, objet, conteneur |
| P4. Ne plus suivre la musique du menu | 1 : chemin « musique du menu » |
| P5. Ne plus suivre les tuiles cassées | 1 : chemin « tuile cassée » |
| P6. Oublier les niveaux en plus | 2 : constats de `demo` et `arena` proposés de nouveau |
| P7. Exclure aussi les meubles (`prop.`) | 3 : exclusions globales (deux profils), constat de `demo` |
| P8. Admettre tous les sons du pack action | 4 : deux chemins « son », constats de `demo` et `arena` |
| P9. Toujours compter l'arme par défaut | 1 : arme tenue |
| P10. Ignorer l'arme donnée par le niveau | 5 : arme tenue, deux chemins « en main », sons partagés, constat de `demo` |

## Rappel des mesures de l'étude (hors CI)

Ces mesures viennent de la sonde de l'étude, exécutée hors du dépôt sur `main` b0f27e3 (rapport sur
mengpo1/pain#17). Elles ne sont pas des résultats de CI. Le test permanent retrouve les nombres de textures
de `demo` et `arena`.

- **Signal `demo`** : 48 ressources propres au pack action.
  - 45 textures : 8 sols, `wall_white`, 19 meubles et décors, 17 pour le chien.
  - `music.action`, `sound.dog_bark`, `sound.smg`.
- **Signal `arena`** : les 17 textures du chien, `music.action`, `sound.dog_bark`.
- **Niveaux natifs** (`outpost`, `tunnels`, `installation`, `noct_demo`) : aucune texture, musique ou ambiance
  du pack action, seulement des effets sonores partagés.
- **Options comparées.**
  - O1 : séparer les menus, retenue.
  - O2 et O3 : une vraie démo Signal, écartée pour ce lot.

## Inventaire des fichiers

| Fichier | Changement |
|---|---|
| `Mods/NoctInspired/game.json` | `"extraLevels": []` et son commentaire (4 lignes) |
| `tests/TopDown.Tests/ThermalProfileTests.cs` | dérogation supprimée, `DeclaredExtraLevels`, menus thermiques, restauration vérifiée, falsifications, 15 meubles un à un |
| `tests/TopDown.Tests/OfferedLevelProvenanceTests.cs` | nouveau : contrôle de provenance, sons admis, exclusions, chemins |
| `tests/TopDown.Tests/ProfileMenuTests.cs` | nouveau : profils, menus exacts, lancements techniques, musique de Signal |
| `docs/content.md` | niveaux proposés et chargés, lancements techniques, les deux contrôles |
| `docs/levels.md` | `demo` n'est plus proposé par Signal |
| `docs/modding.md` | `extraLevels: []` dans l'exemple de Signal |
| `docs/review/signal-01/` | ce rapport, deux planches de captures |

Aucun autre fichier : ni `Content/`, ni moteur, ni CI, ni instantané.

## Protocole de vérification sur macOS

Depuis un clone à jour, sur le commit de la PR :

```bash
dotnet build TopDown.slnx -c Release
```

```bash
dotnet test tests/TopDown.Tests -c Release --no-build
```

Menus, avec « Jouer » dans chaque profil :

```bash
dotnet src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll --profile signal
```

Attendu : 1. Avant-poste 7, 2. Galeries, Retour. Avec `--profile action` : les trois niveaux, Salle d'essai,
Scène de démonstration. Avec `--profile noct` : Installation K-12, Scène de démonstration.

Lancements techniques, qui démarrent le niveau seul, au rendu hybride :

```bash
dotnet src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll --profile signal --level demo
```

```bash
dotnet src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll --profile signal --level arena
```

Niveaux de Signal, avec leur musique et leur ambiance :

```bash
dotnet src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll --profile signal --level outpost
```

Rouge sur `main` : remettre le `game.json` de `main`, relancer les tests, puis restaurer.

```bash
git show b0f27e3:Mods/NoctInspired/game.json > Mods/NoctInspired/game.json
```

```bash
dotnet test tests/TopDown.Tests -c Release --no-build
```

```bash
git checkout -- Mods/NoctInspired/game.json
```
