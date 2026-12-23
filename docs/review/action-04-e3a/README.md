# ACTION-04/E3a — Leviers de lutte et de perception, ennemi assommé qui conteste (issue #59)

> Toutes les valeurs sont des **valeurs d'essai** (A7, E3-10). Aucune fusion, et ni E3b, ni E4, ni E5, ni ACTION-05 ne sont commencés.
>
> **R1 (23 décembre 2026)** : réception du porteur à `1dbdf6d`, 13 critères sur 14 validés. La réserve sur la perception est traitée au **§ 12** : pas d'anomalie du moteur, quatre scènes de test ajoutées.

## 1. Mandat et base

- Mandat du porteur du 23 décembre 2026 : spécification R3 validée (#58 @ `6998d70`), autorisation **exclusive d'E3a** (§ 6 de R3).
- Base : `main @ d41fbe6`. La PR #58, figée, n'est pas modifiée ; ses numéros de section sont cités « R3 § n ».
- Périmètre : perception et alerte, sol **en lutte seulement**, ennemi assommé qui conteste, quatre niveaux dans le pack d'essai `action04`, architecture préparée pour les classes.
- Hors périmètre : coups de poing multiples et chancellement (E3b), duo strict (E4), réglage (E5), classes (ACTION-05).

## 2. Ce qui change en jeu

Rien ne change sans le pack `action04`. Avec lui et en Normal, rien ne change non plus.

| | Facile | **Normal** | Difficile | Extrême |
|---|---|---|---|---|
| Cadence en lutte | ×0,75 | **×1** | ×1,25 | ×1,25 |
| Force en lutte | ×0,9 | **×1** | ×1,1 | ×1,1 |
| Résistance en lutte | ×0,9 | **×1** | ×1 | ×1,1 |
| Alerte entre alliés | ×0,75 | **×1** | ×1,25 | ×1,5 |
| Ouïe | ×0,8 | **×1** | ×1,15 | ×1,3 |
| Portée de vue | ×0,85 | **×1** | ×1 | ×1 |
| Angle de vue | ×0,9 | **×1** | ×1,1 | ×1,2 |
| Ennemi assommé que l'on exécute | sûr | **sûr** | **il lutte** | **il lutte** |

Identiques aux quatre niveaux : réaction, précision, vitesse de visée, dégâts, points de vie, conditions et durées d'assommement, temps de relèvement, fatigue, et toutes les valeurs du joueur.

**Un ennemi assommé qui lutte reste assommé.** S'il gagne, le joueur subit la contre-attaque existante ; l'ennemi finit son assommement, puis se relève par l'effort existant d'un appui. Aucune reprise instantanée, aucune immunité : le joueur peut recommencer. Une balle à bout portant, un coup ordinaire ou une balle le tuent toujours sans lutte.

## 3. Conception

| Sujet | Code |
|---|---|
| Portée des coefficients (E3-1, E3-2) | `GroundSystem.ValuesOf` = valeurs en lutte ; `OwnValuesOf` = valeurs **sans** la difficulté, lues au relèvement et dans `OnKnockedDown` |
| Ennemi assommé (E3-3) | règle `execution.contestKnockedOut`, portée par chaque ennemi (`ActorTuning.ContestsKnockedOut`), lue en **un seul endroit** : la dernière condition de `GroundSystem.Contests`, que partagent le début, le maintien et les coups automatiques |
| Refus en Facile et Normal | deux verrous : le chargeur (erreur, règle ignorée) et le modèle (`DifficultyLevel`) |
| Préparation des classes (E3-7) | `CombatStyle` : couche entre l'individu et la difficulté, avec force, résistance, endurance, **lutte offensive** et **dégagement** séparés |
| Ordre des niveaux (T3a) | avertissement du chargeur si un coefficient baisse quand le niveau monte |
| Journal | au premier essai d'un niveau, une ligne par type d'ennemi : `ground.pressRate 2 -> 2.5, contests knocked out` |
| Scènes | `a04_assomme` (deux portes, un voyou derrière chacune, couteau, pistolet à 2 balles) ; `a04_perception` (portée de vue et alerte) |

**Classes.** La séparation demandée est en place pour la lutte offensive, le dégagement, la force et la résistance. Une classe jujitsu brésilien pourra donc recevoir ses coefficients de lutte sans code propre. La frappe et la stabilité s'ajouteront à la même couche en E3b, avec leur règle : les poser maintenant aurait créé des valeurs que rien ne lit. Aucun fichier, menu ni option ne donne de style en jeu : seul un test peut en brancher un.

### Décisions techniques mineures (autonomie, réversibles)

| # | Décision |
|---|---|
| S-1 | règle portée par instance d'ennemi, jamais par définition |
| S-2 | contestation systématique, sans tirage au sort |
| S-3 | aucune autre lecture de la conscience n'est modifiée |
| S-4 | la règle vaut quel que soit l'attaquant (un rival aussi) |
| S-5 | aucun nouveau signal visuel ou sonore : étoiles, barre d'assommement et jauge existent déjà |
| S-6 | Extrême est livré sans duo strict (E4) ni coups multiples (E3b) |
| S-7 | un mod qui inverse l'ordre des niveaux est averti, pas refusé |
| S-8 | le contrôle d'image de la CI accepte une vue au repos, pour Facile seulement (§ 5.3) |

## 4. Tests

- **1 928 tests verts** en local (suite complète), dont 83 dans `Action04E3Tests`.
- **T1, Normal identique** : 496 parties comparées à la base, sans fichier, avec Normal, et avec chaque modificateur. Les deux scènes nouvelles, absentes de la base, sont comparées à la même partie sans difficulté.
- Couverts : T1, T3a, T6a, T6b, T6c, T7, T8, T13 à T19, T27. Mesurés : T3b, T4, T6, T6d, T6e, T20.
- **Test remplacé, annoncé par R3 § 3.7** : `The_floor_rules_press_at_the_tuned_rate` (E1) affirmait qu'un ennemi se relève plus vite selon le niveau, l'inverse d'E3-1. T14 le remplace.
- Trois tests d'E1 et d'E2 supposaient que seul Normal était livré : ils attendent maintenant les quatre niveaux, et le nom de niveau indisponible utilisé est `nightmare` au lieu de `hard`.
- Rendu réel (T13) : `tools/ci/action04_e3a_smoke.sh` lance le vrai jeu aux quatre niveaux sur `i01_combinee` et `a04_assomme`.

## 5. Résultats comparés des quatre difficultés

40 graines par case, e4-15, coefficients du pack livré. Données complètes : `mesures/e3a_1_executions.txt`, `e3a_2_defences.txt`, `e3a_3_ordre.txt`, `e3a_4_camera.txt`. Les valeurs de R3 § 3.9.3 sont **retrouvées à l'identique** sur le code livré.

### 5.1 Exécuter un voyou assommé par une porte (2,6 s)

| Cas | Appuis/s | Facile | **Normal** | Difficile | Extrême |
|---|---|---|---|---|---|
| Latéral, mains nues | 3 | sûr, 0,67 s | **sûr, 0,67 s** | indécis à 97 % après 30 s | l'ennemi se dégage, 20,1 s |
| | 4 | sûr, 0,62 s | **sûr, 0,62 s** | achevé, 2,95 s | achevé, 4,33 s |
| | 6 | sûr, 0,62 s | **sûr, 0,62 s** | achevé, 1,02 s | achevé, 1,34 s |
| Califourchon, mains nues | 3 | sûr, 0,67 s | **sûr, 0,67 s** | achevé, 10,95 s | indécis 80 %, l'ennemi se dégage 20 % |
| | 4 | sûr, 0,62 s | **sûr, 0,62 s** | achevé, 1,65 s | achevé, 2,33 s |
| Latéral, batte | 3 | sûr, 0,17 s | **sûr, 0,17 s** | achevé, 3,34 s | achevé, 6,47 s |
| | 4 | sûr, 0,17 s | **sûr, 0,17 s** | achevé, 1,65 s | achevé, 2,27 s |
| Couteau (les deux positions) | 2 | sûr, 0,10 s | **sûr, 0,10 s** | achevé 90 %, 26,5 s | l'ennemi se dégage 70 %, 21,5 s |
| | 3 | sûr, 0,10 s | **sûr, 0,10 s** | achevé, 1,34 s | achevé, 2,60 s |
| | 4 | sûr, 0,10 s | **sûr, 0,10 s** | achevé, 1,01 s | achevé, 1,01 s |

« Sûr » : tué sans lutte ; temps depuis l'ordre. Sinon, temps depuis le début de la lutte.

- En Difficile et en Extrême, un ennemi assommé joue **exactement** la lutte d'un ennemi conscient, comme R3 le prévoyait (E3-4). Un assommement de 2,0, 2,6 ou 3,0 s ne change pas l'issue.
- L'assommement garde donc surtout son intérêt **avant** la lutte : l'ennemi est désarmé, au sol, et ne riposte pas.
- **Garde** : mêmes résultats que le voyou. **Chien** : plus facile (force et résistance 0,8). **Brute** : ne se renverse pas, donc jamais concernée.

### 5.2 Se défendre

| Adversaire | Appuis/s | Facile | **Normal** | Difficile | Extrême |
|---|---|---|---|---|---|
| Voyou, mains nues, latéral | 3 | libre, 0,67 s | **libre, 1,61 s** | libre, 2,60 s | indécis après 30 s |
| | 4 | libre, 0,26 s | **libre, 0,81 s** | libre, 1,01 s | libre, 1,01 s |
| Voyou à la batte, latéral | 3 | libre, 0,67 s | **libre, 1,63 s** | achevé, 10,9 s | achevé, 6,81 s |
| | 4 | libre, 0,26 s | **libre, 0,81 s** | libre, 1,05 s | libre 95 % |
| Voyou au couteau, califourchon | 4 | libre, 1,18 s | **libre, 1,81 s** | libre 27 %, lâche 30 %, indécis 42 % | achevé, 12,8 s |
| | 6 | libre, 0,67 s | **libre, 0,67 s** | libre, 0,78 s | libre, 1,34 s |
| Brute, latéral | 4 | libre, 0,76 s | **achevé 97 %** | achevé, 3,91 s | achevé, 3,17 s |
| | 6 | libre, 0,51 s | **libre, 0,67 s** | libre 95 % | achevé 92 % |
| Duo, mains nues | 4 | libre, 1,26 s | **libre, 1,87 s** | libre, 6,19 s | achevé 95 %, 21,0 s |
| | 6 | libre, 0,67 s | **libre, 0,94 s** | libre, 1,02 s | libre, 1,54 s |

Cadence minimale pour se dégager 9 fois sur 10 (T3b, par pas de 0,5/s) :

| Adversaire | Facile | **Normal** | Difficile | Extrême |
|---|---|---|---|---|
| Voyou, mains nues | 1,5/s | **2,5/s** | 3/s | 3,5/s |
| Voyou au couteau | 2/s | **3,5/s** | 4,5/s | 5/s |
| Brute | 3/s | **4,5/s** | 6/s | 7/s |
| Duo | 2/s | **3/s** | 4/s | 4,5/s |

L'échec possible à 4/s contre le couteau, la brute et le duo est celui que le porteur a accepté.

### 5.3 Perception et caméra D

| | Facile | **Normal** | Difficile | Extrême |
|---|---|---|---|---|
| Un garde voit le joueur jusqu'à (unités, rayon du joueur compris) | 375 | **440** | 440 | 440 |
| Ennemis en poursuite, `a04_perception` | 0 | **2** | 3 | 4 |
| Premiers tirs hors écran, tous modificateurs | 0 | **0** | 0 | 0 |
| Délai écran → premier tir, entrée soudaine : minimum / médiane | 0,23 / 0,30 s | **0,22 / 0,26 s** | 0,22 / 0,26 s | 0,22 / 0,26 s |
| Temps en vue élargie, entrées soudaines de 200 à 430 unités | 10 % | **41 %** | 41 % | 41 % |

- **Aucun tir hors écran** : 0 sur tous les parcours et entrées mesurés, à chaque niveau et avec chaque modificateur, y compris les configurations résiduelles (T6e). La sonde de vision ×1,3 (T6d), que personne n'utilise, descend à 0,19 s de préavis.
- **Effet de Facile sur D (A5)** : la caméra s'élargit nettement moins, car un tireur éloigné n'est plus une menace. Visible sur `i01_combinee` : le tireur est à 384 unités, D n'en admet que 376 en Facile. **La vue n'y est donc pas élargie en Facile, et ce tireur ne tire pas de là. C'est voulu, pas un défaut de caméra.**

**Inversions relevées (T3b).** Le nombre d'ennemis en poursuite en 8 s n'est pas croissant sur les grands niveaux : `warehouse` 9,25 / 7,73 / 11,48 / 9,93 et `offices` 5,05 / 6,15 / 6,10 / 6,35. Analyse de trois parties de `warehouse` par niveau : la **première détection à distance** arrive bien plus tôt quand le niveau monte (fusilier du hall : 5,25 s, 3,93 s, 3,9 s, 3,79 s). Ensuite les parties divergent : le joueur est bousculé ailleurs, d'autres coups de feu sont entendus, d'autres patrouilles sont croisées. Ce total mesure donc surtout le trajet. La mesure à trajet fixe (`a04_perception`) est monotone. À revoir en E5.

### 5.4 Relèvement (E3-1)

Un voyou laissé seul se relève en 1,66 s après une chute consciente et en 4,26 s après une porte, **aux quatre niveaux**, graine par graine.

## 6. Mutations

**40 mutations, 40 tuées** (`mesures/mutations_script.py`, `mesures/mutations.txt`). Elles couvrent toutes celles de R3 § 7 qui concernent E3a : relèvement et assommement qui liraient la difficulté, contestation accordée en Facile, en Normal, au joueur, à un allié, à un blessé ou contre un tir, règle lue au début mais pas au maintien, lutte qui réveille, retournement d'un assommé, style oublié pour le joueur, valeurs de la matrice.

M18 (niveau qui n'a que la règle, sans coefficient) avait survécu au premier passage : un test a été ajouté, elle est maintenant tuée.

## 7. Contre-revue indépendante

Relecture par un agent distinct, à partir du diff et de R3, sans mes conclusions. **Aucun point bloquant.**

| Constat | Suite |
|---|---|
| R3 § 3.8.3 dit que la lutte s'arrête si le joueur est « touché ». Le moteur ne l'arrête que si le coup étourdit, renverse ou tue ; une balle encaissée (modificateur « Blindé ») ne l'arrête pas | règle antérieure, identique en Normal : **non modifiée**. Test ajouté, formulation à lire ainsi |
| Avec le préréglage d'essai `fatigue-forte` (touche N), l'endurance ralentit aussi le relèvement. Un ennemi plus rapide en lutte y arrive plus fatigué et se relève un peu plus tard | limite documentée (§ 9) ; le réglage par défaut n'est pas concerné |
| Le moteur ne connaît pas de personnage neutre : toute autre faction est hostile | test ajouté, documenté |
| Inversions de T3b à analyser | fait (§ 5.3) |
| Tests manquants : tiers qui blesse sans tuer, arme vide servant de masse, déplacement et arme du joueur | ajoutés ; le comportement était déjà juste |
| Un rival qui exécute un ennemi assommé : l'écran montre la jauge, pas les étoiles | présentation existante, non modifiée (S-5) |
| Le journal des valeurs ne liste que les ennemis présents au départ | accepté, documenté |

## 8. Guide de réception sur macOS

Protocole R3 § 8 **adapté à E3a**. Ne pas juger ici la résistance aux coups de poing : en E3a, un coup de poing fait tomber un voyou à tous les niveaux (E3b). Ne pas juger non plus le duo strict : en Extrême, un duo se quitte encore en pressant assez vite (E4).

### 8.1 Préparation

```zsh
cd <dossier du dépôt pain>
git fetch origin && git checkout claude/project-thread-vcz5o2 && git pull
dotnet build src/TopDown.Desktop -c Release
GAME=src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll
CHAIN=(--mods tools/Prototypes --mod action02 --mod action03 --mod action03e1 --mod action03e2 --mod action03e3 --mod action03e4 --mod integration01 --mod action04)
jeu() { dotnet "$GAME" --profile action "${CHAIN[@]}" "$@"; }
```

### 8.2 Protéger vos réglages

Le jeu dit où il range ses réglages. On sauvegarde ce fichier avant l'essai :

```zsh
INFO="$(dotnet "$GAME" --profile action --mute --frames 1 | grep 'Settings file:')"
SETTINGS="$(print -r -- "$INFO" | sed -n 's/.*Settings file: \(.*\); log file: .*/\1/p')"
print -r -- "Réglages : $SETTINGS"
if [ -f "$SETTINGS" ]; then cp -p "$SETTINGS" "$SETTINGS.avant-e3a"; else touch "$SETTINGS.avant-e3a.absent"; fi
```

Une petite fenêtre s'ouvre et se ferme. À la fin de l'essai :

```zsh
if [ -f "$SETTINGS.avant-e3a" ]; then mv "$SETTINGS.avant-e3a" "$SETTINGS"
elif [ -f "$SETTINGS.avant-e3a.absent" ]; then rm -f "$SETTINGS" "$SETTINGS.avant-e3a.absent"; fi
```

### 8.3 Essais

Commandes en jeu : **Espace** près d'un ennemi à terre pour l'achever, puis **clic gauche ou Espace** à répétition pour lutter, **clic droit** pour lâcher prise ou ramasser une arme, **R** pour recommencer. `--difficulty` ne modifie pas vos réglages.

| # | Commande | À vérifier |
|---|---|---|
| R1 | `jeu --level a04_assomme --difficulty normal` | Foncez dans la porte : le voyou est assommé. Achevez-le à mains nues, puis recommencez avec le couteau. **Sûr, sans lutte**, comme avant |
| R2 | idem avec `--difficulty easy` | Même chose qu'en Normal |
| R3 | idem avec `--difficulty hard` | L'ennemi **lutte en restant assommé** : étoiles et barre au-dessus de lui, jauge en bas. À 4 appuis/s ou plus, vous gagnez |
| R4 | idem, sans presser | Il se dégage et vous subissez la contre-attaque. Il reste au sol jusqu'à la fin de son assommement, **puis** se relève. Vous pouvez réessayer |
| R5 | idem, avec le pistolet | Une balle à bout portant le tue sans lutte |
| R6 | idem avec `--difficulty extreme` | Proche de Difficile, un peu plus résistant |
| R7 | `jeu --level i01_combinee --difficulty normal`, puis `hard`, `extreme` | Normal : caméra, lutte, rouge et sons inchangés. Au-dessus : lutte plus dure, caméra lisible, aucun tir venu de hors de l'écran |
| R8 | `jeu --level i01_combinee --difficulty easy` | Lutte plus facile. La vue **ne s'élargit pas** tant que vous restez à votre place : normal (§ 5.3) |
| R9 | `jeu --level a03e2_duo`, aux quatre niveaux | Duo plus ou moins dur à quitter. Pas encore de duo strict |
| R10 | remplacé par les essais P1 à P4 du § 12.5 | les effets de perception se lisent un par un |
| R11 | `jeu --level a02_hall`, aux quatre niveaux | Caméra lisible, tireurs visibles avant leur premier tir |
| R12 | `jeu` | Menu : Difficulté propose Facile, Normal, Difficile, Extrême. Le choix est conservé après avoir quitté. En jeu, **R** garde la difficulté |
| R13 | `jeu --level a02_hall --modifier shadow --difficulty easy`, puis `--modifier armored --difficulty hard` | Les effets propres des modificateurs restent |

**La question principale** : en Difficile et en Extrême, l'assommement garde-t-il assez d'intérêt, et la scène se comprend-elle ?

## 9. Limites et anomalies

- Une cadence régulière simulée n'est pas une main humaine : seul l'essai dira si 4/s est confortable.
- À 3/s et à mains nues, en Difficile, une exécution latérale peut durer plus de 30 s sans vainqueur. Lâcher prise reste possible.
- `fatigue-forte` : temps de relèvement légèrement différents selon le niveau (§ 7).
- Le menu « Choisissez un niveau » ne défile pas : les scènes d'essai, en fin de liste, sont hors de l'écran. Antérieur à ce lot et hors périmètre ; utiliser `--level`.
- Sons non écoutés : aucun son n'a changé.
- **#50** (empreintes de traces) reste ouverte : l'identité est vérifiée à machine égale, avec des références recalculées en CI. Sur cette machine, 0 référence sur 496 diffère du fichier versionné.
- **#51** (segfault du rendu macOS, informatif) reste ouverte ; l'étape E3a s'ajoute à ce travail informatif.
- **#52** (`check_render`) reste ouverte. Seule une option « vue au repos » a été ajoutée ; les contrôles existants sont inchangés.

## 10. Captures (`captures/`)

| Capture | Contenu |
|---|---|
| `assomme_hard.png` | Difficile : l'ennemi lutte, étoiles et barre d'assommement visibles, jauge en bas |
| `quatre_niveaux_assomme.png` | même instant, même pilote automatique. En haut, Facile et Normal : les deux ennemis déjà achevés. En bas, Difficile et Extrême : la première lutte est en cours |
| `quatre_niveaux_perception.png` | même instant : 0, 2, 3, 4 ennemis en route |
| `quatre_niveaux_combinee.png` | caméra D, lutte et rouge. En Facile, le joueur presse 1 fois/s (2 ailleurs) pour que la lutte dure jusqu'à l'image |
| `r1_quatre_scenes.png` | R1, jeu réel en 1280 × 720. Lignes : portée, angle, bruit, alerte. Colonnes : Facile, Normal, Difficile, Extrême |
| `r1_ancienne_scene.png` | R1, `a04_perception` en jeu réel. Lignes : Facile, Normal, Difficile, Extrême. À gauche après 1 s, à droite après 8 s |
| `r1_modificateur_ombre.png` | R1, `a04_perception` avec « Ombre » enregistré : Facile, Normal, Difficile ; puis Extrême, et Extrême avec `--modifier none` |
| `menu_extreme.png` | menu avec « Difficulté : Extrême » |

Dans les images à quatre vues : Facile et Normal en haut, Difficile et Extrême en bas.

## 11. Arbitrages ouverts

Aucun n'est nécessaire avant la réception. Après l'essai, le porteur pourra dire si les valeurs d'E3-10 et l'intérêt de l'assommement en Difficile et en Extrême lui conviennent.

## 12. Révision R1 : contre-vérification de la perception

### 12.1 Conclusion

**La difficulté est bien appliquée aux ennemis dans le jeu réel. La scène de test `a04_perception` ne permettait pas de le voir.** Aucun code du jeu et aucun coefficient ne changent en R1. La portée de vue reste ×1 en Normal, Difficile et Extrême.

| Hypothèse | Verdict | Preuve |
|---|---|---|
| Anomalie d'implémentation | **non** | valeurs correctes dans le journal du jeu réel, chaque levier vérifié seul (§ 12.3) |
| Écart entre simulations et jeu réel | **non** | mêmes nombres dans les tests et sur les captures du jeu réel |
| Manque de lisibilité de la scène | **oui** | § 12.2 |
| Modificateur « Ombre » enregistré dans les réglages | **possible, à vérifier sur le Mac** | § 12.2, point 5 |

### 12.2 Ce qui rendait `a04_perception` illisible

Les nombres annoncés (0, 2, 3 et 4) se reproduisent dans le jeu réel. Mais, sur les mêmes images (`captures/r1_ancienne_scene.png`) :

1. **Le joueur meurt à chaque fois qu'il est vu.** En Normal, Difficile et Extrême, l'image finale est la même : « Vous êtes mort », avec un groupe d'ennemis autour du corps.
2. **L'objectif affiché demandait de rejoindre la sortie.** Un seul pas dans sa direction (une case) suffit pour être vu en Facile aussi. L'écart entre Facile et Normal n'est que de 60 unités, moins de deux cases.
3. **Les ennemis partaient du bord de l'écran**, et ceux qui restaient à leur poste en sortaient. Rien ne permettait donc de compter ceux qui n'étaient **pas** alertés.
4. **Deux leviers étaient mêlés** (portée et alerte), et ni l'angle ni l'ouïe n'étaient montrés.
5. **Un modificateur choisi un jour dans le menu reste enregistré et s'applique aussi avec `--level`**, sans être nommé dans le journal. Avec « Ombre » (vision ×0,6), la scène donne **0 ennemi aux quatre niveaux** (`captures/r1_modificateur_ombre.png`). C'est un comportement antérieur, non modifié ; les commandes du § 12.5 l'écartent avec `--modifier none`. Rien ne dit que ce soit arrivé pendant la réception : la commande du § 12.5 permet de le savoir.

Le point 2 et la mort du joueur sont maintenant décrits par un test (`In_the_first_perception_scene_one_step…`). La scène reste dans le pack, inchangée.

### 12.3 Contrôles dans le jeu réel

| Chemin | Résultat |
|---|---|
| `--difficulty` | le journal donne les valeurs de chaque niveau, appliquées aux ennemis de la scène |
| Choix au **menu** (clavier), puis lancement d'un niveau | Facile, Difficile et Extrême enregistrés, puis appliqués |
| **R**, recommencer | l'essai n° 2 garde le niveau et montre le même nombre d'ennemis |

Valeurs lues dans le journal pour un voyou, vision Normal 400, angle 130°, ouïe 1, alerte 120 :

| | Facile | **Normal** | Difficile | Extrême |
|---|---|---|---|---|
| Portée de vue | 340 | **400** | 400 | 400 |
| Angle de vue | 117° | **130°** | 143° | 156° |
| Ouïe | 0,8 | **1** | 1,15 | 1,3 |
| Rayon d'alerte | 90 | **120** | 150 | 180 |

### 12.4 Quatre scènes, un levier chacune

Le joueur est entouré de caisses basses : il voit tout, est vu, mais **personne ne peut l'atteindre**. Les ennemis ne balaient pas du regard. Ceux qui le repèrent viennent se ranger contre les caisses et y restent, les autres ne quittent pas leur poste. On compte aussi longtemps qu'on veut.

| Scène | Levier | Facile | **Normal** | Difficile | Extrême |
|---|---|---|---|---|---|
| `a04_portee` | portée de vue | 1 | **3** | 3 | 3 |
| `a04_angle` | angle de vue | 1 | **2** | 3 | 4 |
| `a04_bruit` | ouïe (briser la vitre) | 1 | **2** | 3 | 4 |
| `a04_alerte` | alerte entre ennemis | 2 | **3** | 4 | 5 |

**`a04_portee` donne le même résultat en Normal, Difficile et Extrême : c'est la décision A5, pas un défaut.** Au-dessus de Normal, la perception change seulement par l'angle, l'ouïe et l'alerte.

Tous les ennemis sont visibles dès le départ, même dans une fenêtre de 1280 × 720.

Chaque scène est vérifiée ainsi, à chaque niveau : le levier **seul** donne exactement les mêmes ennemis que le niveau complet, et le niveau **sans ce levier** donne exactement ceux de Normal. Mutations : 8 sur 8 tuées (`mesures/mutations_r1.py`, `mesures/mutations_r1.txt`). Suite complète : **1 938 tests verts** (10 de plus).

Dans `a04_bruit`, un ennemi qui a entendu se retourne, puis voit le joueur : c'est son comportement normal. L'ouïe décide seule de **qui** se retourne.

**À attendre en jeu ordinaire** : ces écarts restent discrets, puisqu'ils se jouent à quelques dizaines d'unités ou quelques degrés. S'ils doivent se sentir davantage, ce sera un choix de réglage (E5), à la main du porteur. R1 n'y touche pas.

### 12.5 Nouvelle réception sur macOS

Préparation : § 8.1 et § 8.2, inchangés. Chaque ligne ouvre les quatre niveaux l'un après l'autre : comptez, puis fermez la fenêtre pour passer au suivant.

```zsh
quatre() { for d in easy normal hard extreme; do print "== $d"; jeu --modifier none --level "$1" --difficulty $d; done; }
grep '"modifier"' "$SETTINGS"   # réglage enregistré : null = aucun, "shadow" = Ombre
```

| # | Commande | Geste | Ennemis contre les caisses : Facile / Normal / Difficile / Extrême |
|---|---|---|---|
| P1 | `quatre a04_portee` | ne pas bouger, souris vers la droite | 1 / 3 / 3 / 3 |
| P2 | `quatre a04_angle` | ne pas bouger | 1 / 2 / 3 / 4 |
| P3 | `quatre a04_bruit` | ne pas bouger, souris sur la vitre, à gauche, puis un clic gauche | 1 / 2 / 3 / 4 |
| P4 | `quatre a04_alerte` | ne pas bouger, souris vers la droite | 2 / 3 / 4 / 5 |
| P5 | `jeu --modifier none --level a04_alerte --difficulty extreme`, puis **R** | recommencer | toujours 5 |

Pour voir les cônes de vision (vert : calme, rouge : en poursuite), ajouter `--debug ai` à la commande `jeu`.

### 12.6 Contre-revue indépendante de R1

Relecture par un agent distinct, avec essais dans le jeu réel et douze comportements de joueur par scène et par niveau (coins, déplacements au hasard, toutes les touches, 60 s d'attente). **Aucun point bloquant** ; le joueur ne sort jamais des caisses et n'est jamais blessé.

| Constat | Suite |
|---|---|
| Un modificateur enregistré fausse les essais | `--modifier none` dans les commandes, cause possible ajoutée au § 12.2, test ajouté |
| Deux ennemis restés à leur poste étaient hors de l'écran | scènes ajustées : tous visibles |
| `a04_bruit` : en reculant, la vitre était hors de portée du poing | case resserrée, le recul n'est plus possible |
| `a04_portee` : en Difficile et Extrême, « levier seul » revient à Normal, puisque la portée y est ×1 | exact, voulu (A5) ; seul le nombre attendu y est vérifié |
