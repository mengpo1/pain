# Sonde LEVEL-03 (reproduction de l'étude)

Ces fichiers servent **uniquement à reproduire les mesures** du rapport. Ils ne font partie ni de la
compilation ni de la suite de tests : aucun projet n'inclut ce dossier.

## Fichiers

| Fichier | Rôle |
|---|---|
| `DemoGeometry.cs` | Chargement du contenu (racine prise dans `LEVEL03_ROOT` si définie), boîtes des meubles, tuiles bloquées. |
| `DemoSweep.cs` | Balayage physique : le joueur poussé depuis chaque tuile praticable (centre et 4 décalages de 8 unités), 16 directions, 0,33 s et 0,75 s. Positions finales dans une tuile bloquée, avec leur sortie en ligne droite (corps, rayon − 0,5, centre, aucune). |
| `DemoStudy.cs` | Regroupement en poches (positions à 16 unités ou moins, ligne libre entre elles), pièce réelle, poursuites d'un ennemi réel alerté à chaque pas, test témoin. Test `Table`. |
| `DemoChecks.cs` | Chemin de la baignoire, décompte à l'identique de la méthode IA-01 (95), suivi des sorties « corps » hors des poches. |
| `DemoScenarios.cs` | Attirer un ennemi dans la poche puis partir, et le projeter vers la poche d'un coup. |
| `DemoPlay.cs` | Parties complètes avec une copie du pilote automatique du jeu (`src/TopDown.Desktop/Screens/Autopilot.cs`). Banc d'essai seulement : le joueur ne subit pas de dégâts et ne peut pas être achevé. |
| `DemoStuckScene.cs` | Voyou à la batte derrière la plante n° 22, non scripté, joueur immobile en vue. |
| `DemoVariant.cs` | Chevauchements de murs, trajets, départs, poches d'une variante de contenu. |
| `DemoTrace.cs`, `DemoDump.cs` | Traces de simulation de 60 s, géométrie et poches en JSON pour le plan. |
| `make_variant.py` | Variante A : les 15 déplacements de meubles essayés, appliqués à une **copie** de `demo.json`. |
| `draw_map.py`, `cap_content.py`, `compose.py` | Plan des poches, copies de contenu pour les captures, planches avant/après. |

## Rejouer les mesures

Depuis un clone de `mengpo1/pain`, dans un arbre de travail jetable :

```bash
git worktree add --detach ../pain-level03 37ac6ce
```

```bash
cp docs/review/level-03/sonde/*.cs ../pain-level03/tests/TopDown.Tests/
```

```bash
cd ../pain-level03 && dotnet build TopDown.slnx -c Release
```

```bash
dotnet test tests/TopDown.Tests -c Release --no-build --filter "FullyQualifiedName~DemoChecks|FullyQualifiedName~DemoStudy" --logger "console;verbosity=detailed"
```

Pour la variante A, une copie complète de `Content` et `Mods`, puis les mêmes tests avec `LEVEL03_ROOT` :

```bash
mkdir -p /tmp/varA && cp -r Content Mods /tmp/varA/ && touch /tmp/varA/TopDown.slnx
```

```bash
python3 ../pain/docs/review/level-03/sonde/make_variant.py Content/Base/levels/demo.json /tmp/varA/Content/Base/levels/demo.json
```

```bash
LEVEL03_ROOT=/tmp/varA dotnet test tests/TopDown.Tests -c Release --no-build --filter "FullyQualifiedName~DemoVariant" --logger "console;verbosity=detailed"
```

## Revoir l'ennemi bloqué dans le vrai jeu (macOS ou Linux)

Une copie du contenu où seuls le joueur (10, 13) et un voyou à la batte derrière la plante n° 22 sont
placés, l'objectif remplacé par une zone lointaine :

```bash
python3 ../pain/docs/review/level-03/sonde/cap_content.py Content /tmp/stuck/Content 10 13 '[{"id":"stuck","definition":"thug","position":[14.5625,10.4375],"weaponId":"bat","behavior":"guard","facingDegrees":135}]'
```

```bash
dotnet src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll --content /tmp/stuck/Content --profile action --level demo
```

Sans rien toucher : le voyou voit le joueur, passe en poursuite et ne bouge pas. Monter de deux tuiles,
jusqu'à ne plus avoir la plante entre vous : il sort en 0,2 s (mesuré par la sonde). Même chose avec
`--profile signal`, voyou en `[14.1875, 10.8125]`.
