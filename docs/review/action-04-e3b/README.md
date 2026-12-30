# ACTION-04/E3b — Résistance aux coups de poing en Extrême (issue #61)

> Toutes les valeurs sont des **valeurs d'essai**. Aucune fusion, et ni E3c-E0, ni E4, ni E5, ni ACTION-05 ne sont commencés.
>
> **Quatre livraisons.** La dernière, **R4** (30 décembre : en Facile et Normal, un seul appui exécute), est au [§ 14](#14-r4-exécution-en-un-appui-30-décembre-2026). **Réception** : l'équilibrage R3 est **réceptionné par le porteur le 30 décembre 2026** et préservé tel quel ; R4 est **à réceptionner**.
>
> Les § 2 à 7 décrivent la première (`5a275f2`, 23 décembre 2026) et gardent ses résultats pour comparaison. Les corrections **R1** (freinage) et **R2** (chien) du 24 décembre sont au [§ 12](#12-corrections-r1-et-r2-24-décembre-2026). Les réglages **R3** du même jour (joueur à deux coups, cadence, Difficile) sont au [§ 13](#13-réglages-r3-24-décembre-2026), **qui l'emporte sur ce qui précède**. Le guide macOS du § 8 vaut pour l'ensemble.

## 1. Mandat et base

- Mandat du porteur du 23 décembre 2026 (19:54 UTC), après la clôture d'E3a : **E3b exclusivement**, selon la spécification R3 validée (`docs/review/action-04-proposition/README.md`, § 3.11 ; cité « R3 § n »).
- Base : `main @ 0555ba1`.
- Hors périmètre : duo strict (E4), réglage (E5), classes (ACTION-05).

## 2. Ce qui change en jeu (première livraison)

*Remplacé : le chien (§ 12.1) ; le joueur, Difficile et les chancellements (§ 13.1).*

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
| B-2 | chien à 0,25 : ×4 donne 1 coup (**remplacé par R2**) | R3 § 3.11.3, modifiable par les données |
| B-3 | `combat.balance` refusé hors d'Extrême, par le chargeur et par le modèle ; plage de 1 à 10 | R3 : le coefficient n'existe qu'en Extrême |
| B-4 | une porte renverse un ennemi qui chancelle | R3 : les portes font tomber comme avant. Le moteur les ignorait contre un personnage étourdi (contre-revue) |
| B-5 | un ennemi qui chancelle ne peut pas être exécuté debout, même si un mod permet d'achever les étourdis | le chancellement n'est pas une ouverture |
| B-6 | `recovery` doit dépasser `stagger` (erreur sinon) | sinon, un ennemi pourrait être tenu sans fin |
| B-7 | `combat.stagger` d'un style agit sur les coups qu'il **donne** | R3 ne le précise pas ; sans effet dans ce lot |
| B-8 | « 1,5 s sans coup » compte les coups de poing seulement | lecture la plus proche de R3 |

## 4. Tests (première livraison)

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

## 5. Mesures (T26, première livraison)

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

## 6. Mutations (première livraison)

**40 mutations, 40 tuées** sur le code final (`mesures/mutations_e3b.txt`). Elles couvrent celles de R3 § 7 qui concernent E3b : stabilité active en Normal ou pour le joueur, coup qui retire des points de vie, chancellement qui fait tomber au coup suivant, oubli jamais appliqué, force utilisée comme puissance, style oublié pour le joueur.

M34 (valeur par défaut d'un personnage listé) avait survécu au premier passage : un test a été ajouté.

## 7. Contre-revue indépendante (première livraison)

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

### 8.2 R4 : un seul appui (à réceptionner)

**Commandes par défaut** : clic gauche pour frapper, **Espace** pour exécuter, **clic droit** (touche « ramasser / lancer », clic à deux doigts sur un trackpad) **pour abandonner**, **R** pour recommencer. Si vous avez changé vos touches, c'est toujours votre touche « ramasser / lancer ».

| # | Commande | À faire | À vérifier |
|---|---|---|---|
| R4-1 | `jeu --level a04_poing --difficulty normal` | un coup de poing, puis **un seul Espace**, relâché aussitôt ; ne touchez plus à rien | trois coups, il meurt. Ni jauge, ni lutte |
| R4-2 | idem avec `easy` | idem | idem |
| R4-3 | idem, `normal` | un coup de poing, puis n'appuyez pas | aucune exécution ; il finit par se relever |
| R4-4 | idem, `normal` | Espace, puis **clic droit aussitôt** (l'exécution à mains nues dure 0,6 s) | vous lâchez, il est vivant et se relèvera ; rien n'est lancé ni ramassé |
| R4-5 | `jeu --level a04_assomme --difficulty normal` | ouvrez la porte sur un voyou pour l'assommer, puis **un seul Espace**. Recommencez avec le couteau posé au sol (clic droit pour le prendre) | il meurt sans autre appui ; au couteau, un seul coup très rapide |
| R4-6 | `jeu --level a04_poings_deux --difficulty normal` | faites tomber un voyou et exécutez-le pendant que l'autre arrive | si l'autre vous touche avant la fin, tout s'arrête et la victime survit |
| R4-7 | `jeu --level a04_poing --difficulty normal` | **défense** : ne frappez pas, laissez-vous renverser, puis martelez Espace quand il monte sur vous | la lutte est toujours là, avec sa jauge |
| R4-8 | `jeu --level a04_poing --difficulty hard` | **témoin** : deux coups de poing, puis un seul Espace | il lutte : il faut encore marteler |

**Questions pour vous** : le clic droit pour abandonner vient-il naturellement ? À mains nues, 0,6 s laissent-elles le temps de changer d'avis ? Vous arrive-t-il d'exécuter un voisin sans le vouloir en martelant Espace ?

### 8.3 Essais de R3 (déjà réceptionnés, pour mémoire)

Clic gauche pour frapper, **Espace** pour monter sur un ennemi à terre et l'achever, **R** pour recommencer. Les étapes A et B portent sur les réglages R3 (§ 13) ; C et D vérifient ce qui ne doit pas avoir bougé.

**A. Vous encaissez un coup**

| # | Commande | À vérifier |
|---|---|---|
| A1 | `jeu --level a04_poing --difficulty normal`, sans rien faire | Le premier coup de poing vous **arrête et vous fait chanceler, vous restez debout**. L'ennemi attend un peu, puis le deuxième vous renverse |
| A2 | idem, puis **reculez** dès le premier coup reçu | vous avez le temps de sortir de portée |
| A3 | idem, puis **frappez** dès le premier coup reçu | votre coup part avant le sien |
| A4 | idem, prenez un coup, reculez **plus de 1,5 s**, reprenez un coup | vous restez encore debout : votre stabilité est revenue |
| A5 | A1 à A3 avec `easy`, `hard`, `extreme` | toujours deux coups pour vous renverser ; réaction un peu plus pressée en Difficile et Extrême |
| A6 | `jeu --level a04_poings_deux --difficulty normal`, laissez-les venir tous les deux sans rien faire | l'attente ne retient que l'ennemi qui vous a touché : le second peut vous renverser tout de suite après |

**B. Vous frappez un ennemi humain**

| # | Commande | À vérifier |
|---|---|---|
| B1 | `jeu --level a04_poing --difficulty easy`, puis `normal` | il s'arrête net et tombe au **premier** coup, sans attente |
| B2 | idem avec `hard` | il tombe au **deuxième** coup |
| B3 | idem avec `extreme`, **deux coups par seconde**, sans vous presser (un clic, « et », un clic) | il tombe au **quatrième** coup, sans riposter, en un peu plus de 1,5 s |
| B4 | B3 en restant sur place, puis en avançant un peu à chaque coup | rester sur place peut lui faire quitter votre portée : avancer règle le problème |
| B5 | B3, un seul coup puis attendre | il chancelle nettement, puis repart et vous frappe |
| B6 | `jeu --level a04_poings_deux --difficulty extreme` | deux voyous : le second peut frapper pendant votre enchaînement |

**C. Le chien (inchangé, sauf l'arrêt complet)**

| # | Commande | À vérifier |
|---|---|---|
| C1 | `jeu --level a04_chien --difficulty hard` | premier coup : le chien s'arrête et chancelle ; **deuxième** : il tombe, encore vivant |
| C2 | puis **Espace** contre lui | il meurt **dès que vous êtes en place à califourchon**, sans appui à répéter |
| C3 | **témoin humain** : même scène, en haut, renversez le voyou endormi (deux coups) puis **Espace** | la lutte est toujours là |
| C4 | `jeu --level a04_chien --difficulty normal` | le chien tombe au **premier** coup |
| C5 | `jeu --level a04_chien_interrompu --difficulty hard` | montez sur le chien juste avant que le voyou ne vous frappe : touché **avant** d'être en place, vous lâchez, **vous restez debout** et le chien survit. Le moment est court, recommencez avec **R** |

**D. Ce qui ne doit pas avoir bougé**

| # | Commande | À vérifier |
|---|---|---|
| D1 | `jeu --level a04_poing --difficulty extreme` : trois coups, reculez environ 2 s, recommencez | il faut de nouveau quatre coups |
| D2 | `jeu --level a04_poings_temoins --difficulty extreme` | garde en haut : 4 coups ; chien en bas : 2 coups ; colosse à droite, hors de l'écran au départ : ni freiné ni renversé, **ses coups vous tuent** toujours |
| D3 | `jeu --level a04_assomme --difficulty extreme` | la porte assomme toujours d'un coup, puis l'ennemi lutte comme en E3a |

**Changer un réglage** (facultatif) : tout est dans `tools/Prototypes/action04/punches.json`. Par exemple, pour comparer 0,40 s et 0,45 s de chancellement en Extrême, puis revenir au réglage livré :

```zsh
sed -i '' 's/"extreme": 0.45/"extreme": 0.4/' tools/Prototypes/action04/punches.json
git checkout -- tools/Prototypes/action04/punches.json
```

De même, `"respite": 0.6` est l'attente de l'ennemi après vous avoir touché, et `"balance": 2` de `player` votre nombre de coups.

**Questions pour vous** : deux coups par seconde en Extrême, est-ce naturel ? Après un coup reçu, avez-vous le sentiment de pouvoir répondre ? L'attente de l'ennemi paraît-elle artificielle ? Le chancellement se lit-il, le vôtre comme le sien ?

### 8.4 Tests (facultatif)

**Base actuelle** (cette branche). Lancés seuls sur votre Mac, trois tests d'identité échouent : c'est l'anomalie #50, pas une régression. Les références doivent d'abord être recalculées sur la même machine, dans un clone temporaire qui laisse votre dépôt intact :

```zsh
T="$(mktemp -d)" && git clone -q --branch claude/project-thread-6jbfv3 https://github.com/mengpo1/pain.git "$T/pain" && cd "$T/pain"
python3 tools/ci/action04_references.py "$T/a04.json"
PAIN_A04_REFERENCES="$T/a04.json" dotnet test tests/TopDown.Tests -c Release --filter "FullyQualifiedName~Action04"
cd ~/Dev/pain
```

**Base avec les références portables** (seulement quand #67 y sera fusionnée). Le script et la variable ci-dessus n'existent plus et rien n'est à préparer :

```zsh
dotnet test tests/TopDown.Tests -c Release --filter "FullyQualifiedName~Action04"
```

## 9. Limites et anomalies

- Une cadence simulée n'est pas une main humaine : l'essai dira si 2 coups/s sont confortables en Extrême.
- Le chancellement utilise la pose d'étourdissement, l'éclair et le son de poing existants. Aucun compteur n'est affiché. Sons non écoutés.
- Le menu des niveaux ne défile pas (antérieur) : utiliser `--level`.
- **#50** (empreintes), **#51** (segfault du rendu macOS, informatif) et **#52** (`check_render`) restent ouvertes, sans changement.

## 10. Captures (`captures/`)

| Capture | Contenu |
|---|---|
| `enchainement_extreme.png` | jeu réel, pilote automatique : Extrême, le voyou encaisse debout puis tombe au quatrième coup ; en bas à droite, Normal, déjà au sol |
| `scenes.png` | départ de `a04_poings_deux` et de `a04_poings_temoins` |
| `chien_r2.png` | R2, jeu réel, pilote automatique, aucun appui de lutte : le chien est mort à la prise, en Normal (haut) et en Extrême (bas) |
| `r4_normal_un_appui_difficile_lutte.png` | R4, jeu réel, même scène, pilote automatique, un seul appui sur Espace : en Normal l'exécution avance sans jauge (gauche), en Difficile la lutte est ouverte (droite) |
| `joueur_r3.png` | R3, jeu réel, Normal, une image toutes les 10 : le premier coup laisse le joueur debout, l'ennemi attend, le deuxième le renverse |

## 11. Arbitrages ouverts

Première livraison : aucun. Après R1 et R2 : § 12.8, tranchés par le mandat R3. Après R3 : § 13.8, clos par la réception du 30 décembre. Après R4 : § 14.7.

## 12. Corrections R1 et R2 (24 décembre 2026)

*État à `2a8d286`, conservé pour comparaison. Remplacé par le § 13 : vitesse conservée, joueur à un coup, voyou à un coup en Difficile, chancellement unique de 0,3 s.*

Mandat du porteur, lancé le 24 décembre à 09:54 UTC, sur la même PR brouillon. R1 et R2 sont deux commits distincts (`5a2e167` et `74682e9`), suivis des corrections de la contre-revue.

### 12.1 Ce qui est décidé, ce qui est à l'essai

| | Décision du porteur | Réglage d'essai (modifiable dans le pack) | Avant (`5a275f2`) |
|---|---|---|---|
| **R1** | un coup de poing encaissé debout interrompt l'action et **freine la course** avant le recul, **aux quatre niveaux** | vitesse conservée : 0 / 0 / 10 / 20 % ; chancellement 0,3 s ; recul inchangé | la vitesse restait entière, le recul s'y ajoutait |
| **R2, chute** | chien : 1 coup en Facile et Normal, **2 en Difficile et Extrême** | `balanceAt` | 1 coup partout |
| **R2, mise à mort** | le chien meurt **dès la prise à califourchon acquise**, aux quatre niveaux, sans lutte. Interrompue avant, il survit | `diesWhenMounted` | il luttait comme un humain |

**Normal change donc aussi**, comme l'annonçait la carte de lancement. Inchangés : quatre coups pour un humain en Extrême, plus de 1,5 s de récupération, chute du joueur en un coup, colosse. Aucune parade n'est ajoutée.

### 12.2 Où sont les réglages

```jsonc
// tools/Prototypes/action04/punches.json
"speedKept": { "easy": 0, "normal": 0, "hard": 0.1, "extreme": 0.2 },
"recoil": 0.5,                                              // recul debout ; valeur inchangée, auparavant dans le code
"dog": { "balanceAt": { "hard": 2, "extreme": 2 } }
// tools/Prototypes/action04/ground.json
"dog": { "diesWhenMounted": true }
```

Sans ces réglages, le comportement précédent est conservé à l'identique (§ 12.5).

### 12.3 R1 : mesures avant et après

Un vrai coup de poing contre un ennemi qui court, 40 graines, médianes (`mesures/r1_un_coup.txt`). Distances en unités du monde ; la portée du poing est de 27.

| Situation | Avant | **Essai** | Arrêt complet | Arrêt, recul doublé |
|---|---|---|---|---|
| Voyou, Extrême, reste debout | avance encore de 0,54 | **recule de 0,48** | recule de 1,17 | recule de 5,71 |
| Chien, Extrême, premier coup | avance encore de 5,33 | **recule de 0,88** | recule de 3,31 | recule de 14,29 |
| Voyou, Normal, tombe | recule de 0,19 | **recule de 5,71** | identique | identique |
| Voyou, Extrême : repart, puis frappe | 0,30 s, puis 0,417 s | **identique** | identique | identique |

Cadences, en Extrême (`mesures/r1_cadences.txt`, `mesures/r2_mains_nues.txt`) :

| Combats gagnés | Avant | **Essai** | Arrêt complet | Arrêt, recul doublé |
|---|---|---|---|---|
| Un voyou, 2 coups/s | 0 % | **0 %** | 0 % | 0 % |
| Un voyou, 2,5 coups/s | 100 %, 1,27 s | **identique** | identique | identique |
| Deux voyous l'un après l'autre, 4 coups/s | 20 % | **20 %** | 12,5 % | 0 % |
| Deux voyous l'un après l'autre, 4,5 coups/s | 100 % | **100 %** | 100 % | 47,5 % |
| Deux voyous ensemble | 0 % | **0 %** | non mesuré | non mesuré |

**À dire franchement.** Le freinage supprime bien l'avance résiduelle. Mais pour un humain qui reste debout, l'écart est de l'ordre d'une unité : on le verra surtout sur le chien et sur les ennemis qui tombent. Ce que l'on voit le plus chez le voyou en Extrême reste sa reprise de course après 0,3 s, que R1 devait conserver.

**Recommandation : arrêt complet (0 %) aussi en Difficile et en Extrême.** Le recul du voyou passe de 0,48 à 1,17 unité, celui du chien de 0,88 à 3,31, et la règle devient la même partout. Le seul coût mesuré est faible : 12,5 % au lieu de 20 % contre deux voyous à 4 coups/s. Doubler le recul se voit davantage, mais pénalise nettement le combat contre deux. Le pack garde les valeurs du mandat en attendant votre choix.

### 12.4 R2 : le chien

| Coups/s, Difficile et Extrême | 1,5 | 2 | 2,5 | 4,5 |
|---|---|---|---|---|
| Chien renversé avant le joueur | 32,5 % | 100 %, 0,56 s | 100 %, 0,46 s | 100 %, 0,27 s |

- **Course et bond au sol** : le premier coup le freine, le fait chanceler et interrompt un bond qu'il prépare ou qu'il vient de finir. Il doit alors attendre son délai habituel avant un nouveau bond.
- **Bond en vol** : inchangé, le premier coup le fait tomber. En vol, la vitesse est imposée à chaque pas : un simple freinage serait annulé aussitôt. Il faudrait une règle nouvelle, soumise au § 12.8. **Aucun chien du pack ne bondit** aujourd'hui ; ces cas sont testés avec un chien de test.
- **Mise à mort** : la chute seule ne tue pas ; laissé là, le chien se relève. Il meurt quand le joueur est en place, ou bloqué contre un mur au plus près. Les prises latérales et les humains gardent leur lutte.
- Deux scènes d'essai : `a04_chien` et `a04_chien_interrompu`.

### 12.5 Identité : ce qui diffère, et pourquoi

Les références ne sont **pas régénérées**. Trois comparaisons séparent les causes :

1. **Changements demandés mis de côté** : Normal reste identique à la base sur 496 parties sur 496. Facile, Difficile et Extrême restent identiques à `5a275f2` sur 258 parties.
2. **Changements demandés actifs, en Normal** : 408 parties sont jouées pas à pas, avec et sans eux. **76 diffèrent.** La première divergence est à chaque fois un changement demandé : 74 fois un coup de poing sur un ennemi, 2 fois la mort du chien monté. Aucune autre cause (`mesures/normal_premiers_ecarts.txt`, test permanent).
3. **#50** : ces comparaisons se font sur une même machine. Les écarts de #50 entre machines restent donc à part et restent ouverts.

### 12.6 Tests, mutations et contre-revue

- **2 076 tests verts** en local sur le code final.
- **Mutations** : 70 jouées, **70 tuées** (`mesures/mutations_r2.txt`). Elles reprennent les 40 de la première livraison, adaptées, et en ajoutent 30 pour R1 et R2. Au premier passage, quatre survivaient : des tests ont été ajoutés (recul réglable, niveau non listé, chien contre un mur, règles du sol coupées).
- Rendu réel : `tools/ci/action04_e3b_smoke.sh` joue aussi le chien, en Normal et en Extrême.
- **Contre-revue par un agent distinct : aucun point bloquant.**

| Constat | Suite |
|---|---|
| Un coup de poing effaçait le délai avant le bond suivant | corrigé, testé |
| Avec un modificateur qui accélère la prise, le chien mourait avant l'arrivée du joueur | corrigé, testé |
| Scène d'interruption injouable en Difficile et Extrême | corrigée, testée aux quatre niveaux |
| Un ennemi déjà étourdi par autre chose n'est pas freiné | accepté : il n'a plus de course à casser |
| La mort immédiate ne regarde que le joueur qui mène la prise | sans effet aujourd'hui : on n'exécute pas un chien à deux. À revoir si cela change |

### 12.7 Compatibilité avec #63 et #67

Intégration temporaire locale, jamais poussée : cette branche, #63 (`daed40d`) et #67 (`5dfcb2b`).

- Aucun conflit. Une méthode de test a été déplacée ici pour cela. **2 084 tests verts**, sans préparer de références.
- `action04_e3b_smoke.sh` lit `SMOKE_SIZE`, avec repli sur 1280x720 ; il passe sur cette intégration en 1024x640.
- #67 retire le script de références cité par le guide : le § 8.3 distingue les deux bases.
- Ni #63 ni #67 ne sont modifiées.

### 12.8 Limites et arbitrages proposés

**Mesuré par des tests automatiques** : nombre de coups, distances, cadences, mort à la prise, interruption, murs. **À confirmer à la main** : la sensation de course cassée, la lisibilité du chancellement et de la mort du chien, le confort du rythme. Le joueur simulé reste sur place ; les sons n'ont pas été écoutés.

| # | Question | Recommandation |
|---|---|---|
| R1-a | Vitesse conservée en Difficile et Extrême : 10 et 20 %, ou 0 % ? | **0 %**, à confirmer à l'essai |
| R1-b | Allonger le recul debout ? | **non** pour l'instant : pénalise le combat contre deux |
| R2-a | Chien frappé en plein vol : tombe au premier coup, ou règle nouvelle ? | **garder** la chute au premier coup |

### 12.9 Décisions consignées pour la suite, sans implémentation

Énoncé complet dans la spécification (`docs/review/action-04-proposition/README.md`, § 3.13) : étude **E3c-E0** sur la garde et la parade, et feinte d'**ACTION-05** réservée au boxeur et au karatéka.

## 13. Réglages R3 (24 décembre 2026)

Mandat du porteur du 24 décembre, 13:03 UTC, après son essai macOS de `2a8d286` : le chien est accepté ; deux retours, **A2** (cadence trop exigeante pour quatre coups) et **A6** (à terre au premier coup, sans pouvoir réagir). Décision complémentaire de 13:08 UTC : **l'ennemi attend 0,6 s** après un coup qui laisse le joueur debout.

### 13.1 Décisions et réglages d'essai

| Coups de poing pour faire tomber | Facile | Normal | Difficile | Extrême | Avant (R2) |
|---|---|---|---|---|---|
| **Joueur** | 2 | 2 | 2 | 2 | 1 partout |
| **Voyou, garde, rival** | 1 | 1 | **2** | 4 | 1 / 1 / 1 / 4 |
| Chien | 1 | 1 | 2 | 2 | identique |
| Colosse | jamais | jamais | jamais | jamais | identique |

| Réglage d'essai | Facile | Normal | Difficile | Extrême | Avant (R2) |
|---|---|---|---|---|---|
| Chancellement du joueur | 0,15 s | 0,20 s | 0,25 s | 0,25 s | il tombait |
| Chancellement d'un humain ennemi | il tombe | il tombe | **0,50 s** | **0,45 s** | 0,30 s |
| Chancellement du chien | il tombe | il tombe | 0,30 s | 0,30 s | identique |
| Vitesse conservée au coup reçu | 0 % | 0 % | **0 %** | **0 %** | 0 / 0 / 10 / 20 % |
| Attente de l'ennemi qui a touché le joueur debout | 0,6 s | 0,6 s | 0,6 s | 0,6 s | aucune |

- **Premier coup reçu par le joueur** : sa frappe en préparation est rompue, sa course s'arrête, il recule un peu et chancelle. Le deuxième le renverse. Après **plus de 1,5 s** sans coup, ou après une chute, il faut de nouveau deux coups.
- La stabilité du joueur est une valeur **de base**, propre à lui. Les coefficients des ennemis et `balanceAt` ne l'atteignent jamais ; une future classe pourra la modifier par la couche « style » existante.
- **L'attente** ne retient que l'ennemi qui a porté le coup. Elle retarde aussi une arme qu'il ramasserait, mais **pas une exécution** : si un autre renverse le joueur, il peut l'achever. Elle ne s'applique pas aux coups du joueur.
- Une chute immédiate (humain en Facile et Normal) n'est précédée d'aucune attente.
- Le recul reste inchangé : moitié debout, entier à la chute, une seule fois. Les frottements globaux, les cadences des armes, la portée et l'IA ne sont pas modifiés.
- Armes, portes, objets lancés, morsures, contre-attaques et packs sans `punches.json` : inchangés.

Décisions antérieures remplacées : spécification, § 3.14.

### 13.2 Où sont les réglages

```jsonc
// tools/Prototypes/action04/punches.json
"speedKept": { "easy": 0, "normal": 0, "hard": 0, "extreme": 0 },
"default": { "impact": 1, "balance": 1, "balanceAt": { "hard": 2 }, "staggerAt": { "hard": 0.5, "extreme": 0.45 } },
"player": { "balance": 2, "stagger": 0.2, "staggerAt": { "easy": 0.15, "hard": 0.25, "extreme": 0.25 }, "respite": 0.6 },
"dog": { "balanceAt": { "hard": 2, "extreme": 2 }, "stagger": 0.3 }
```

Les quatre coups d'Extrême viennent toujours de `combat.balance` (`difficulty.json`). Nouvelles clés facultatives : `stagger`, `staggerAt`, `respite`. Sans elles, le comportement précédent est conservé (§ 13.5).

**Durées réelles** : le poing n'étourdit pas par lui-même (`stunDuration` 0), donc rien n'allonge ces valeurs. Au pas de simulation près : 18, 24 et 30 pas de 1/120 s pour le joueur, 54 et 60 pour les humains. Ce sont des tests permanents.

### 13.3 A2 : quatre coups à deux par seconde

`a04_poing`, 40 mêmes graines, vrais clics réguliers à ±10 %. « Propre » : gagné sans avoir reçu un seul coup. Détail et autres cadences : `mesures/r3_a2_enchainement.txt`.

| Un voyou, **Extrême**, joueur qui suit sa cible | R2 | **R3** |
|---|---|---|
| 1,5 coup/s | 0 % | 2,5 % |
| **2 coups/s** | **0 %** | **100 %, tous propres** ; 4 clics, 4 impacts, chute à 1,57 s |
| 2,5 coups/s | 100 % propres, 1,27 s | identique |

| Un voyou, Extrême, joueur **immobile** | 1,5/s | 2/s | 2,5/s |
|---|---|---|---|
| premier clic à 28 unités | 2,5 % | 100 % propres | 100 % propres |
| premier clic dès 34 unités | 2,5 % | 100 % gagnés, 95 % propres | 100 % gagnés, **mais toujours après un coup reçu** |

Le dernier cas est une vraie limite : arrêté net puis repoussé, l'ennemi sort de la portée d'un joueur qui ne bouge pas, et un clic tombe dans le vide. Avancer un peu suffit. Avant R3, ce coup reçu aurait mis le joueur à terre.

| **Difficile** | 1,5/s | 2/s | 2,5/s |
|---|---|---|---|
| un voyou | 55 %, 50 % propres | **100 % propres, 0,56 s** | 100 % propres |
| un garde, joueur qui suit | 80 % propres | 100 % propres | 100 % propres |
| un garde, joueur immobile, clic dès 34 unités | 80 % propres | 100 %, 40 % propres | 100 %, 0 % propre |

**Autres chancellements en Extrême** (part propre) :

| Chancellement | 2/s, en suivant | 2/s, immobile dès 34 u | 2,5/s, immobile dès 34 u | 1,5/s |
|---|---|---|---|---|
| 0,35 s | 27,5 % | 27,5 % | 100 % | 0 % |
| 0,40 s | 100 % | 100 % | 32,5 % | 0 % |
| **0,45 s (livré)** | **100 %** | **95 %** | **0 %** | **2,5 %** |
| 0,50 s | 100 % | 42,5 % | 0 % | 17,5 % |
| 0,55 s | 100 % | 0 % | 0 % | 80 % |

L'ennemi riposte environ 0,16 s après la fin de son chancellement. **0,40 s suffit déjà à 2 coups/s** et pénalise moins un joueur immobile ; 0,45 s laisse plus de marge à une main irrégulière. Le pack garde la valeur du mandat.

### 13.4 A6 : pouvoir répondre après un coup

Le voyou arrive et touche un joueur qui ne fait rien. 40 graines, médianes, secondes depuis ce premier impact (`mesures/r3_a6_reaction.txt`). Avec R2, le joueur était à terre dans tous les cas.

| R3 | Facile | Normal | Difficile | Extrême |
|---|---|---|---|---|
| Debout après le premier coup | 100 % | 100 % | 100 % | 100 % |
| Commandes rendues | 0,15 s | 0,20 s | 0,25 s | 0,25 s |
| Prochain impact sur un joueur passif (il tombe) | 0,642 s | 0,642 s | 0,642 s | 0,642 s |
| **Temps pour répondre** | 0,49 s | 0,44 s | 0,39 s | 0,39 s |
| **Reculer** réussit à 100 % jusqu'à un retard de | 0,40 s ou plus | 0,35 s | 0,30 s | 0,30 s |
| **Riposter** réussit à 100 % jusqu'à un retard de | 0,40 s ou plus | 0,35 s | 0,30 s | 0,30 s |

Le « retard » compte à partir du retour des commandes. Mêmes résultats contre un garde.

**Pourquoi l'attente de 0,6 s.** Sans elle, le deuxième impact arrive 0,225 s après le premier : le joueur reste debout, mais ne peut rien faire, **quelle que soit** la durée de son chancellement. Autres attentes en Extrême : 0,4 s laisse 0,10 s de retard, 0,5 s en laisse 0,20, 0,7 s en laisse 0,40 ou plus.

**Deux adversaires** (`thug x2` dans les mesures) :

| Combats gagnés, joueur qui suit | 2/s | 2,5/s | 3,5/s | 4,5/s |
|---|---|---|---|---|
| L'un après l'autre, Difficile | 100 %, 37,5 % propres | 100 % propres | 100 % propres | 100 % propres |
| L'un après l'autre, Extrême | 0 % | 10 % | 100 %, après un coup reçu | 100 % propres |
| Ensemble, Normal | 100 % | 100 % | 100 % | 100 % |
| Ensemble, Difficile | 0 % | 0 % | 100 % | 100 % |
| Ensemble, Extrême | 0 % | 0 % | 0 % | 0 % |

« Ensemble » : les deux arrivent en même temps. Toutes ces victoires viennent **après un coup reçu** ; R2 donnait 0 % à tous les niveaux. En Extrême, seul un joueur immobile s'en sort, à 3,5 coups/s environ (85 à 90 %) : c'est un hasard de rythme, pas une méthode. **Face à deux, un joueur qui ne fait rien tombe aussitôt** : leurs deux premiers coups arrivent presque au même instant.

### 13.5 Identité : ce qui diffère, et pourquoi

Références historiques **non régénérées**. Tout est comparé sur une même machine ; #50 reste à part.

1. **Réglages R2 remis dans le moteur R3** : 360 parties sur 360 identiques à `2a8d286`, quatre niveaux, tous les niveaux de jeu de la chaîne, deux variantes (`mesures/r3_reglages_r2_traces.txt`).
2. **Tous les changements demandés mis de côté** : Normal reste identique à la base sur ses 496 parties (test existant).
3. **R3 actif contre R2**, première divergence de chaque partie, 540 par niveau :

| | Parties différentes | Joueur frappé | Ennemi frappé | Cause inconnue |
|---|---|---|---|---|
| Facile | 266 | 266 | 0 | **0** |
| Normal | 265 | 265 | 0 | **0** |
| Difficile | 299 | 224 | 75 | **0** |
| Extrême | 298 | 223 | 75 | **0** |

4. **Normal contre la base**, changements demandés actifs : 228 parties sur 408 diffèrent (R2 : 76). 187 fois le joueur frappé, 40 fois un ennemi frappé, 1 fois le chien monté ; aucune autre cause. L'effet sur Normal est donc plus large qu'avec R2, parce que le joueur y reçoit souvent un coup de poing.

Le test permanent rejoue une partie de ces 540 ; `PAIN_PROBE_OUT` les rejoue toutes. Les entrées de `Action04E3bNormalTests` utilisent maintenant les mêmes calculs portables que #67.

### 13.6 Tests, mutations et contre-revue

- **2 118 tests verts** en local sur le code final.
- **Mutations** : 87 jouées, **87 tuées** (`mesures/mutations.txt`). Les 70 de R2 sont reprises et adaptées ; 17 sont nouvelles. Au premier passage, deux survivaient : un test a été ajouté (un allié du joueur n'est pas freiné) et une mutation devenue sans effet a été réécrite (chien en Difficile). Résultats R2 conservés dans `mutations_r2.txt`.
- **Rendu réel** : `tools/ci/action04_e3b_smoke.sh` attend maintenant deux coups en Difficile. Capture `captures/joueur_r3.png`.
- **Contre-revue par un agent distinct : aucun point bloquant.**

| Constat | Suite |
|---|---|
| Un `balanceAt` donné au joueur était ignoré sans rien dire | alerte au chargement, testée |
| Une attente presque égale à 1,5 s empêcherait un ennemi seul de renverser le joueur | commentaire corrigé ; sans effet à 0,6 s |
| L'attente ne retient pas une exécution, et suit l'ennemi, pas la cible | accepté et documenté (§ 13.1) |
| Placée sous `default`, l'attente ralentirait aussi le joueur | documenté dans le code ; le pack ne le fait pas |
| Guide macOS et rapport encore à l'état R2 | mis à jour ici |

### 13.7 Compatibilité avec #63 et #67

Intégration temporaire locale, jamais poussée, avec #63 (`daed40d`) et #67 (`5dfcb2b`) : **aucun conflit, 2 125 tests verts** sans préparer de références (un test ajouté depuis ne change pas le moteur), et `action04_e3b_smoke.sh` passe en `SMOKE_SIZE=1024x640`. Ni #63 ni #67 ne sont modifiées.

### 13.8 Limites et arbitrages proposés

**Constaté automatiquement** : nombre de coups, durées, distances, réussite du recul et de la riposte. **À juger à la main** : le confort du rythme, la lisibilité des deux chancellements, le caractère naturel de l'attente. Le joueur simulé clique régulièrement et ne se trompe pas ; les sons n'ont pas été écoutés.

- À **1,5 coup/s**, Extrême reste perdu presque à coup sûr.
- **Deux ennemis au même instant** renversent aussitôt un joueur passif, à tous les niveaux ; en Extrême, frapper sans les isoler reste perdant.
- Un joueur qui frappe de très loin sans bouger peut voir l'ennemi repoussé hors de portée (§ 13.3).

| # | Question | Recommandation |
|---|---|---|
| R3-a | Chancellement en Extrême : 0,45 ou 0,40 s ? | **garder 0,45 s** ; essayer 0,40 s seulement si l'ennemi vous semble sortir trop souvent de portée |
| R3-b | Attente de 0,6 s : la garder identique aux quatre niveaux ? | **oui**, à confirmer à l'essai |

## 14. R4 : exécution en un appui (30 décembre 2026)

Mandat E3b-R4 du porteur (30 décembre, 13:16 UTC). SHA de départ : `1d56e3b`. **Statut : livré, à réceptionner.** Les réglages R3 ne changent pas.

### 14.1 La règle

| | Facile, Normal | Difficile, Extrême |
|---|---|---|
| Vous exécutez un humain à terre, **conscient ou assommé** | **un appui sur Espace suffit** | lutte de R3, inchangée |
| Vous êtes à terre et vous défendez | lutte de R3, inchangée | lutte de R3, inchangée |
| Chien, tir, ennemi blessé qui rampe, IA entre elles | inchangés | inchangés |

- Sans appui, rien ne part. À l'appui, la cible est verrouillée ; relâcher Espace ou bouger n'annule pas.
- L'animation, les sons, les coups et leurs dégâts sont ceux de l'arme. La mort n'arrive qu'au dernier coup, jamais au placement. Le joueur reste vulnérable.
- **Abandon** : la touche « ramasser / lancer » (**clic droit** par défaut), comme pour lâcher une lutte, jusqu'au dernier coup. Elle ne ramasse et ne lance rien, même pressée juste trop tard, pendant la fin d'animation. Une nouvelle exécution est possible 0,5 s après, comme en R3. Avec le préréglage `lacher-en-bougeant`, c'est un déplacement, après avoir relâché les touches déjà tenues.
- **Coup reçu** : l'exécution s'arrête, la victime reprend ses règles de sol. Rien ne reprend plus tard.
- **Fin** : une mort, une attribution. Espace est ignoré jusqu'à 0,2 s après le dernier coup, la durée déjà utilisée après une lutte ; un clic d'attaque reste pris en compte.

### 14.2 Où est le réglage

Une ligne dans `tools/Prototypes/action04/ground.json` : `"struggle": { "singlePress": ["easy", "normal"] }`. La retirer rend R3. `singlePressAnatomies` vaut `["human"]` par défaut. Sans cette ligne, donc sans le pack, le moteur se comporte comme avant. Un niveau inconnu est signalé au chargement. La règle est dans `ground.json` et non dans `difficulty.json`, où Normal doit rester neutre.

Dans le code : un seul indicateur, `Actor.ExecutesAlone`, décidé à l'appui (`GroundSystem.MayExecuteAlone`). Il coupe la contestation et l'attente d'un appui par coup, rien d'autre.

### 14.3 Temps mesurés (`mesures/r4_durees.txt`)

Secondes après l'appui, en Normal ; identiques conscient ou assommé, à califourchon ou de côté.

| Arme | **R4, un appui** : coups, puis libre | Témoin R3, assommé, un appui à chaque coup | R3, assommé, un seul appui |
|---|---|---|---|
| Mains nues | 0,20 / 0,41 / **0,62**, libre à 0,74 | identique | 0,30 / 0,61 / 0,92, libre à 1,04 |
| Couteau | **0,10**, libre à 0,21 | identique | identique |
| Tuyau | 0,10 / **0,25**, libre à 0,38 | identique | identique |
| Batte | **0,17**, libre à 0,31 | identique | identique |
| Machette | **0,14**, libre à 0,27 | identique | identique |

À mains nues, R3 attendait 0,1 s de plus par coup quand on n'appuyait pas. R4 supprime cette attente involontaire. Contre un ennemi conscient, R3 à 6 appuis/s demandait de 0,67 à 1,33 s de lutte.

### 14.4 Identité (`mesures/r4_identite.txt`)

Comparaison avec le code de `1d56e3b`, 540 parties par niveau (45 niveaux, 6 modificateurs, joueur ordinaire ou résistant) :

| | Règle désactivée | Règle active |
|---|---|---|
| Facile | 540 identiques | 88 différentes |
| Normal | 540 identiques | 97 différentes |
| Difficile, Extrême | 540 identiques chacun | **540 identiques chacun** |

La première divergence de chacune des 88 et 97 parties est une exécution en un appui du joueur. Les essais A2 (quatre coups en Extrême) et A6 (répondre après un coup) rejoués donnent des fichiers **identiques octet pour octet** à ceux de R3. Les références historiques ne sont pas modifiées.

### 14.5 Tests, mutations et contre-revue

- **2 212 tests verts** en local. Les nouveaux sont dans `Action04E3bSinglePressTests.cs`, nommés T1 à T9 comme dans le mandat ; T10 est couvert par les mesures du § 14.4. Cinq tests antérieurs qui observaient une lutte en Facile ou Normal mettent la règle de côté pour garder leur objet.
- **Mutations** : 119 jouées, **119 tuées** (`mesures/mutations.txt`), dont 32 nouvelles : attaquant et défenseur inversés, niveaux, chien, tir, blessé, abandon, deuxième appui exigé, mort au placement, enchaînement. Au premier passage complet, une survivait : le test du clic après un abandon a été renforcé. Une mutation de R2 (M61) a été réécrite pour suivre le nouveau code. Résultats R3 conservés dans `mutations_r3.txt`.
- **Rendu réel (Linux)** : `action04_e3b_smoke.sh` attend une exécution sans lutte en Facile et Normal, et la lutte en Difficile. L'état d'exécution est ajouté à la ligne de journal des captures.
- **Fusion d'essai locale avec #67** (`5dfcb2b`), jamais poussée : aucun conflit, 2 220 tests verts.
- **Contre-revue par un agent distinct : aucun point bloquant.**

| Constat | Suite |
|---|---|
| Important : un abandon pressé juste après le coup fatal lançait l'arme ou en ramassait une (comportement de R3, plus gênant ici) | **corrigé**, testé à chaque pas de la fin d'animation, avec sa mutation |
| Marteler Espace enchaîne sur un voisin environ 0,2 s après la mort | conservé : c'est un nouvel appui, plus tardif qu'en R3. Test renommé, signalé § 14.7 |
| Un test d'interruption n'utilisait pas de vrai ennemi ; un autre n'était pas au pas voisin du coup fatal | ajouté et corrigé |
| Contrôle du rendu trop faible en Facile et Normal | contrôle positif ajouté |

### 14.6 Décisions techniques mineures (réversibles)

- **Retournement** : si le joueur à terre renverse son agresseur, la lutte R3 continue, même en Normal. Il a appuyé pour se défendre, pas pour exécuter. Sans effet dans les scènes d'essai ordinaires, où le retournement est coupé.
- **Ennemi blessé qui rampe** : règle antérieure, qui finit déjà en un appui, mais sans abandon possible.
- **Arme à feu utilisée comme une masse** : suit la règle en un appui.

### 14.7 Limites et question au porteur

**Constaté automatiquement** : appuis, durées, morts, abandon, interruptions, identité. **À juger à la main** : le confort, la lisibilité, la facilité de l'abandon. Les sons n'ont pas été écoutés.

- L'abandon n'est **pas affiché à l'écran** : le mandat exclut toute nouvelle interface.
- Au couteau, l'abandon n'est possible que pendant 0,1 s.

| # | Question | Recommandation |
|---|---|---|
| R4-a | Un nouvel appui sur Espace 0,2 s après une mort exécute un voisin à portée. Allonger ce délai ? | **le garder**, sauf si vous exécutez un voisin sans le vouloir à l'essai R4-6 |
