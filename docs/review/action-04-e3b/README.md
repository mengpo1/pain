# ACTION-04/E3b — Résistance aux coups de poing en Extrême (issue #61)

> Toutes les valeurs sont des **valeurs d'essai**. Aucune fusion, et ni E3c-E0, ni E4, ni E5, ni ACTION-05 ne sont commencés.
>
> **Deux livraisons.** Les § 2 à 7 décrivent la première (`5a275f2`, 23 décembre 2026) et gardent ses résultats pour comparaison. Les corrections **R1** (freinage) et **R2** (chien) du 24 décembre sont au [§ 12](#12-corrections-r1-et-r2-24-décembre-2026), qui **l'emporte** en cas d'écart. Le guide macOS du § 8 vaut pour l'ensemble.

## 1. Mandat et base

- Mandat du porteur du 23 décembre 2026 (19:54 UTC), après la clôture d'E3a : **E3b exclusivement**, selon la spécification R3 validée (`docs/review/action-04-proposition/README.md`, § 3.11 ; cité « R3 § n »).
- Base : `main @ 0555ba1`.
- Hors périmètre : duo strict (E4), réglage (E5), classes (ACTION-05).

## 2. Ce qui change en jeu (première livraison)

*Remplacé par R1 et R2 : le chien, et « comme avant » en Facile, Normal et Difficile (§ 12.1).*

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

### 8.2 Essais

Clic gauche pour frapper, **Espace** pour monter sur un ennemi à terre et l'achever, **R** pour recommencer.

**A. Le freinage (R1)**

| # | Commande | À vérifier |
|---|---|---|
| A1 | `jeu --level a04_poing --difficulty normal` | Laissez courir le voyou vers vous, frappez : il est **arrêté net**, repart un peu en arrière et tombe au premier coup |
| A2 | idem avec `extreme`, **un seul coup** puis attendre | sa course est cassée : il chancelle sur place au lieu de glisser vers vous, puis il repart et vous frappe |
| A3 | idem, en frappant régulièrement | il tombe toujours **au quatrième** coup, sans sortir de portée |
| A4 | `jeu --level a04_poings_deux --difficulty extreme` | deux voyous : le second peut frapper pendant votre enchaînement |

**B. Le chien (R2)**

| # | Commande | À vérifier |
|---|---|---|
| B1 | `jeu --level a04_chien --difficulty hard` | premier coup : le chien est freiné et chancelle ; **deuxième coup** : il tombe. Il est encore vivant |
| B2 | puis **Espace** contre lui | il meurt **dès que vous êtes en place à califourchon** : aucun appui à répéter, aucun retournement |
| B3 | **témoin humain** : même scène, allez en haut, frappez le voyou endormi puis **Espace** | la lutte est toujours là |
| B4 | B1 à B3 avec `extreme` | même chose pour le chien ; le voyou demande quatre coups |
| B5 | `jeu --level a04_chien --difficulty normal` | le chien tombe au **premier** coup ; même mort dès la prise |
| B6 | `jeu --level a04_chien_interrompu --difficulty hard` | un voyou arrive. Montez sur le chien juste avant qu'il ne vous frappe : s'il vous touche **avant** que vous soyez en place, le chien **survit** et se relèvera. Le bon moment est court, recommencez avec **R** |

**C. Ce qui ne doit pas avoir bougé**

| # | Commande | À vérifier |
|---|---|---|
| C1 | `jeu --level a04_poing --difficulty extreme` : trois coups, reculez environ 2 s, recommencez | il faut de nouveau quatre coups |
| C2 | `jeu --level a04_poings_temoins --difficulty extreme` | garde en haut : 4 coups ; chien en bas : 2 coups ; colosse à droite, hors de l'écran au départ : ni freiné ni renversé, ses coups tuent |
| C3 | `jeu --level a04_assomme --difficulty extreme` | la porte assomme toujours d'un coup, puis l'ennemi lutte comme en E3a |

**Comparer avec un arrêt complet** (facultatif) : le réglage d'essai laisse 10 % de la vitesse en Difficile et 20 % en Extrême. La première ligne essaie 0 % partout, la seconde remet le réglage livré.

```zsh
sed -i '' 's/"hard": 0.1, "extreme": 0.2/"hard": 0, "extreme": 0/' tools/Prototypes/action04/punches.json
git checkout -- tools/Prototypes/action04/punches.json
```

**Questions pour vous** : sentez-vous que le coup casse la course ? 20 % ou arrêt complet en Extrême ? Deux coups pour le chien, est-ce le bon nombre ? Sa mort immédiate se lit-elle ?

### 8.3 Tests (facultatif)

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

- Une cadence simulée n'est pas une main humaine : l'essai dira si 2,5 coups/s sont confortables.
- Le chancellement utilise la pose d'étourdissement, l'éclair et le son de poing existants. Aucun compteur n'est affiché. Sons non écoutés.
- Le menu des niveaux ne défile pas (antérieur) : utiliser `--level`.
- **#50** (empreintes), **#51** (segfault du rendu macOS, informatif) et **#52** (`check_render`) restent ouvertes, sans changement.

## 10. Captures (`captures/`)

| Capture | Contenu |
|---|---|
| `enchainement_extreme.png` | jeu réel, pilote automatique : Extrême, le voyou encaisse debout puis tombe au quatrième coup ; en bas à droite, Normal, déjà au sol |
| `scenes.png` | départ de `a04_poings_deux` et de `a04_poings_temoins` |
| `chien_r2.png` | R2, jeu réel, pilote automatique, aucun appui de lutte : le chien est mort à la prise, en Normal (haut) et en Extrême (bas) |

## 11. Arbitrages ouverts

Première livraison : aucun. Après R1 et R2 : § 12.8.

## 12. Corrections R1 et R2 (24 décembre 2026)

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
- **Mutations** : 70 jouées, **70 tuées** (`mesures/mutations.txt`). Elles reprennent les 40 de la première livraison, adaptées, et en ajoutent 30 pour R1 et R2. Au premier passage, quatre survivaient : des tests ont été ajoutés (recul réglable, niveau non listé, chien contre un mur, règles du sol coupées).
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

- Aucun conflit. Une méthode de test a été déplacée ici pour cela. **2 082 tests verts**, sans préparer de références.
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
