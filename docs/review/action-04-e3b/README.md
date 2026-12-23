# ACTION-04/E3b — Résistance aux coups de poing en Extrême (issue #61)

> Toutes les valeurs sont des **valeurs d'essai**. Aucune fusion, et ni E4, ni E5, ni ACTION-05 ne sont commencés.

## 1. Mandat et base

- Mandat du porteur du 23 décembre 2026 (19:54 UTC), après la clôture d'E3a : **E3b exclusivement**, selon la spécification R3 validée (`docs/review/action-04-proposition/README.md`, § 3.11 ; cité « R3 § n »).
- Base : `main @ 0555ba1`.
- Hors périmètre : duo strict (E4), réglage (E5), classes (ACTION-05).

## 2. Ce qui change en jeu

**Seulement en Extrême, avec le pack d'essai `action04`.** En Facile, Normal et Difficile, un coup de poing fait tomber, comme avant.

| Cible, coups d'un personnage standard | Facile, Normal, Difficile | Extrême |
|---|---|---|
| Voyou, garde, rival | 1 coup | **4 coups** |
| Chien | 1 coup | 1 coup |
| Colosse | ne tombe jamais | ne tombe jamais |
| Joueur | 1 coup | 1 coup |

- Tant qu'il n'est pas tombé, l'ennemi **chancelle 0,3 s** à chaque coup : il ne peut ni agir ni frapper. Il garde son arme, tous ses points de vie, et lâche la personne qu'il exécutait.
- Après **plus de 1,5 s sans coup de poing**, ou après une chute, sa stabilité redevient entière.
- Porte, objet lancé, matraque, contre-attaque et tirs agissent comme avant, même pendant le chancellement.
- La chute est celle d'avant : même assommement, même durée, mêmes 100 points.

## 3. Conception

| Notion | Où elle vit | Lue par |
|---|---|---|
| Puissance de frappe (`impact`) | `punches.json`, 1 par défaut | la règle du coup de poing seule |
| Stabilité (`balance`) | `punches.json`, 1 par défaut ; coefficient `combat.balance` = 4 en Extrême | la règle du coup de poing seule |
| Dégâts, points de vie | arme, personnage | inchangés |
| Force, résistance de lutte | `ground.json` | inchangées |
| Assommement | causes de `ground.json` | décidé à la chute, inchangé |

- **Une seule règle** (`Actor.TakePunch`, appelée par `CombatSystem.ApplyHit`) : le coup retire sa puissance à la stabilité ; à zéro, le code de chute existant s'exécute tel quel. Une stabilité de 1 ou moins ne passe jamais par la règle.
- **Un seul point de lecture** par personnage, joueur compris : `Actor.Strike`, résolu à l'apparition dans l'ordre individu → style → difficulté.
- **Futur boxeur** : la couche style accepte `combat.impact`, `combat.balance` et `combat.stagger`. Une puissance de 2 donne **2 coups** en Extrême. Seuls les tests peuvent en brancher une : aucun fichier, menu ni option.
- **Opt-in** : sans `punches.json`, rien de cette règle ne s'exécute. Les profils livrés n'en ont pas.

### Décisions techniques mineures (réversibles)

| # | Décision | Raison |
|---|---|---|
| B-1 | réglages dans un fichier facultatif du pack, `punches.json`, comme `ground.json` | les ajouter aux définitions communes modifiait l'instantané de la garde thermique |
| B-2 | chien à 0,25 : ×4 donne 1 coup | R3 § 3.11.3, modifiable par les données |
| B-3 | `combat.balance` refusé hors d'Extrême, par le chargeur et par le modèle ; plage de 1 à 10 | R3 : le coefficient n'existe qu'en Extrême |
| B-4 | une porte renverse un ennemi qui chancelle | R3 : les portes font tomber comme avant. Le moteur les ignorait contre un personnage étourdi (contre-revue) |
| B-5 | un ennemi qui chancelle ne peut pas être exécuté debout, même si un mod permet d'achever les étourdis | le chancellement n'est pas une ouverture |
| B-6 | `recovery` doit dépasser `stagger` (erreur sinon) | sinon, un ennemi pourrait être tenu sans fin |
| B-7 | `combat.stagger` d'un style agit sur les coups qu'il **donne** | R3 ne le précise pas ; sans effet dans ce lot |
| B-8 | « 1,5 s sans coup » compte les coups de poing seulement | lecture la plus proche de R3 |

## 4. Tests

**2 021 tests verts** en local.

| R3 | Vérifié |
|---|---|
| **T1, Normal identique** | 496 parties comparées à la base intégrée, sans fichier, avec Normal et avec chaque modificateur. Les trois scènes nouvelles sont comparées à la même partie sans difficulté |
| T21, nombre de coups | stabilité 2, 3, 4 et puissance 1, 1,5, 2 ; un seul coup hors d'Extrême |
| T22, séparation | points de vie, arme, score, assommement et durée ; la force ne change pas le nombre de coups, la puissance ne change ni dégâts ni lutte |
| T23, enchaînement | 2,5 et 4,5 coups/s, contre un mur, deux attaquants, exécution interrompue, exécution à deux |
| T24, oubli | 1,45 s, 1,5 s et 1,55 s ; après chaque sorte de chute |
| T25, exceptions | porte réelle, objet lancé, matraque, contre-attaque, étourdi autrement, au sol, qui se relève, chien, colosse, joueur, modificateurs |
| T27, styles | ordre des couches, joueur compris ; neutre identique (test d'E3a) |

**Les autres niveaux aussi** : 240 parties en Facile, en Difficile et en Extrême **sans** `combat.balance` sont identiques à E3a, empreinte par empreinte (`mesures/autres_niveaux.txt`). E3b n'ajoute donc que cette règle.

Le contrôle d'E3a dans la CI (`action04_e3a_smoke.sh`) lit séparément deux mentions du journal, entre lesquelles la stabilité s'écrit désormais. Trois tests existants sont adaptés : la liste des scènes et des clés connues, et T15 d'E3a, comparé **chute par chute** comme l'annonçait R3 § 3.11.5.

## 5. Mesures (T26)

40 graines, joueur simulé à cadence régulière (±10 %), ennemi qui accourt. « Gagné » : chaque ennemi tombe une fois avant le joueur. Détail : `mesures/e3b_1_mains_nues.txt`.

**Contre un voyou.** Normal : gagné à toute cadence, 1 coup, 0,05 s.

| Coups/s | Extrême, standard | Extrême, puissance 2 (style de test) |
|---|---|---|
| 2 | 0 % | 7,5 % |
| 2,5 | **100 %, 1,27 s, 4 coups** | 100 %, 0,46 s, 2 coups |
| 3 | 100 %, 1,07 s | 100 %, 0,39 s |
| 4,5 (maximum du poing) | 100 %, 0,73 s | 100 %, 0,27 s |

- **Garde** : mêmes temps ; 17,5 % à 2/s. **Chien** : 1 coup partout.
- **Riposte après une pause** : 0,46 s après le coup pour le voyou, 0,50 s pour le garde. R3 calculait 0,465 s.

**Contre deux voyous**

| Situation | Normal | Extrême, standard | Extrême, puissance 2 |
|---|---|---|---|
| l'un après l'autre (`a04_poings_deux`) | 100 % | 0 % jusqu'à 3,5/s, **20 % à 4/s, 100 % à 4,5/s** | 100 % dès 2,5/s |
| ensemble | 0 % | 0 % | 0 % |

Le joueur simulé reste sur place : il ne recule pas, ne tourne pas autour des ennemis. C'est donc un minimum. Deux ennemis qui arrivent ensemble le battent déjà en Normal.

**Portée.** Un coup encaissé repousse l'ennemi d'environ 1,5 unité. Au contact, quatre coups restent à portée. Frappé en limite de portée, l'ennemi peut sortir du poing au troisième ou au quatrième coup : il faut avancer un peu.

## 6. Mutations

**40 mutations, 40 tuées** sur le code final (`mesures/mutations_script.py`, `mesures/mutations.txt`). Elles couvrent celles de R3 § 7 qui concernent E3b : stabilité active en Normal ou pour le joueur, coup qui retire des points de vie, chancellement qui fait tomber au coup suivant, oubli jamais appliqué, force utilisée comme puissance, style oublié pour le joueur.

M34 (valeur par défaut d'un personnage listé) avait survécu au premier passage : un test a été ajouté.

## 7. Contre-revue indépendante

Relecture par un agent distinct, à partir du diff et de R3, avec ses propres essais. **Aucun point bloquant.**

| Constat | Suite |
|---|---|
| Une porte rebondissait sur un ennemi qui chancelle | **corrigé** (B-4), test avec une vraie porte |
| Des réglages acceptés permettaient de tenir un ennemi sans fin | **corrigé** (B-6) |
| `"actors": null` ou un personnage `null` faisait échouer le chargement | corrigé : message d'erreur. `ground.json` a la même faiblesse, antérieure, non modifiée |
| `combat.balance` sans `punches.json` restait sans effet, sans le dire | corrigé : avertissement |
| Exécution debout possible avec un mod | corrigé (B-5) |
| Exécution à deux non testée | test ajouté ; le comportement était juste |
| Une stabilité individuelle au-dessus de 1 agirait à tous les niveaux | accepté : c'est la couche individuelle de R3 § 3.12.1. Le pack livré est à 1, vérifié par un test |
| Cible à genoux : test par un étourdissement simple | la contre-revue a joué la vraie contre-attaque : la cible tombe, comme prévu |

## 8. Guide de réception sur macOS

Ne pas juger ici le duo strict (E4).

### 8.1 Préparation

```zsh
cd ~/Dev/pain
git fetch origin && git checkout claude/project-thread-6jbfv3 && git pull
dotnet build src/TopDown.Desktop -c Release
GAME=src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll
CHAIN=(--mods tools/Prototypes --mod action02 --mod action03 --mod action03e1 --mod action03e2 --mod action03e3 --mod action03e4 --mod integration01 --mod action04)
jeu() { dotnet "$GAME" --profile action "${CHAIN[@]}" --modifier none "$@"; }
```

`--difficulty` et `--modifier` ne modifient pas vos réglages.

### 8.2 Essais

Clic gauche pour frapper, **Espace** pour achever un ennemi à terre, **R** pour recommencer.

| # | Commande | À vérifier |
|---|---|---|
| B1 | `jeu --level a04_poing --difficulty normal` | Laissez venir le voyou, frappez : il tombe **au premier coup**, comme avant |
| B2 | idem avec `easy`, puis `hard` | même chose |
| B3 | idem avec `extreme`, en frappant régulièrement | il chancelle à chaque coup, reste debout et tombe **au quatrième** |
| B4 | idem, **un seul coup** puis attendre | il se reprend et vous fait tomber |
| B5 | idem : trois coups, reculez hors de portée environ 2 s, puis recommencez | il faut de nouveau quatre coups |
| B6 | `jeu --level a04_poings_deux --difficulty extreme` | deux voyous : le second peut frapper pendant votre enchaînement. Reculez pour les séparer |
| B7 | `jeu --level a04_poings_temoins --difficulty extreme` | garde en haut : 4 coups ; chien en bas : 1 coup ; colosse à droite, hors de l'écran au départ : il ne tombe pas et ses coups tuent |
| B8 | `jeu --level a04_assomme --difficulty extreme` | la porte assomme toujours d'un coup, puis l'ennemi lutte comme en E3a |
| B9 | `jeu --level i01_combinee --difficulty normal` | rien n'a changé |

**Questions pour vous** : le chancellement se lit-il ? Quatre coups, est-ce le bon nombre ? Contre deux ennemis, est-ce dur mais jouable ?

### 8.3 Tests (facultatif)

Lancés seuls sur votre Mac, trois tests d'identité échouent : c'est l'anomalie #50, pas une régression. Les références doivent d'abord être recalculées sur la même machine. Le calcul se fait dans un clone temporaire, pour laisser votre dépôt intact :

```zsh
T="$(mktemp -d)" && git clone -q --branch claude/project-thread-6jbfv3 https://github.com/mengpo1/pain.git "$T/pain" && cd "$T/pain"
python3 tools/ci/action04_references.py "$T/a04.json"
PAIN_A04_REFERENCES="$T/a04.json" dotnet test tests/TopDown.Tests -c Release --filter "FullyQualifiedName~Action04"
cd ~/Dev/pain
```

## 9. Limites et anomalies

- Une cadence simulée n'est pas une main humaine : l'essai dira si 2,5 coups/s sont confortables.
- Le chancellement utilise la pose d'étourdissement, l'éclair et le son de poing existants. Aucun compteur n'est affiché. Sons non écoutés.
- Le menu des niveaux ne défile pas (antérieur) : utiliser `--level`.
- **#50** (empreintes), **#51** (segfault du rendu macOS, informatif) et **#52** (`check_render`) restent ouvertes, sans changement.

## 10. Captures (`captures/`)

| Capture | Contenu |
|---|---|
| `enchainement_extreme.png` | jeu réel, pilote automatique : Extrême, le voyou encaisse debout puis tombe au quatrième coup ; en bas à droite, Normal, déjà au sol |
| `scenes.png` | départ de `a04_poings_deux` et de `a04_poings_temoins` |

## 11. Arbitrages ouverts

Aucun n'est nécessaire avant la réception.
