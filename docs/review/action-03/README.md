# ACTION-03/E0 — Relèvement par l'effort et lutte au sol (prototype expérimental)

Mandat : [mengpo1/pain#27](https://github.com/mengpo1/pain/issues/27). Branche `claude/action-03-e0`, partie de `main` (`bdfffd0`), sans le code de #28 (ACTION-02/E0) ni de #25 (LEVEL-04). **Prototype de comparaison : toutes les valeurs sont des valeurs d'essai, rien n'est à fusionner.**

## 0. En bref

- **E0 (audit, avant code).** Dans ACTION livré, cinq causes renversent réellement : le coup de poing, la batte ou le tuyau *lancés*, une arme à feu *lancée*, la porte, et le relâchement d'une exécution interrompue. Le relèvement est entièrement automatique (durée de la cause, puis 0,1 s), un second renversement **écrase** le minuteur (plus court ou plus long), et la victime d'une exécution ne peut rien faire. Le « coup direct contondant non mortel » **n'existe pas** : batte, tuyau et poings de brute tuent en un coup. Coups de pied, balayages, explosions, plaquages, étranglements et maintiens latéraux n'existent pas non plus (« stomp » n'est qu'une animation d'exécution).
- **Prototype.** Règles au sol *opt-in*, portées par un fichier `ground.json` que seul le pack d'essai possède : état assommé ou conscient selon la cause, **aucun relèvement automatique** (cinq pressions distinctes, hypothèse d'essai), et **lutte sur une jauge unique** quand un personnage conscient est achevé — chaque pression de chaque camp la déplace, personne n'est avantagé par l'ordre de mise à jour, aucun chronomètre ne décide. Joueur et IA passent par le même code ; seule la source des pressions diffère.
- **Jouable et réglable.** Pack `tools/Prototypes/action03` : six scènes, quatorze préréglages commutables en jeu (touche N), règles de base sur les mêmes scènes (touche G), position d'exécution forcée (touche B), chutes d'essai (touches K et L).
- **NOCT, SIGNAL et ACTION livré : inchangés.** Aucun profil livré n'a de `ground.json` ; sans ce fichier le système n'est pas créé. Garde thermique verte sans régénération, définitions livrées identiques octet pour octet avec et sans le pack.
- **Preuves.** 941 tests automatisés, 0 échec (les 714 de `main`, 219 nouveaux, 8 sondes de mesure) ; 64 mutations du moteur en trois passes, **63 tuées sur 63 applicables** à la passe finale (§ 7) ; tests de fumée du jeu réel, captures des niveaux livrés identiques à celles de `main` (§ 5.8). Deux défauts trouvés par les mesures et corrigés (§ 4.1, § 4.2), trois lacunes de tests trouvées par les mutations et comblées (§ 7).
- **Ce qui reste au porteur** : les arbitrages du § 9 (classification du coup de poing, létalité des contondants, maintien latéral, touches, plafond de cadence, valeurs) et l'essai manuel macOS du § 10.

Captures : [`sol_hud.png`](sol_hud.png) (les états affichés), [`sol_scenes.png`](sol_scenes.png) (les six scènes).

## 1. Périmètre et garanties

| Exigence du mandat | Ce qui est fait |
|---|---|
| Branche dédiée depuis `main` vérifié, sans dépendance à #26 ni #25 | `claude/action-03-e0` part de `bdfffd0` ; aucun fichier de `claude/action-02-e0` ni de `claude/level-04` |
| Architecture générique, opt-in par profil | `ground.json` facultatif par pack → `GroundSettings` → `GameWorld.Ground` (nul sans fichier) |
| NOCT / SIGNAL conservent leur comportement, garde thermique sans affaiblissement | Aucun `ground.json` livré ; `ThermalProfileTests` vert, instantané **non régénéré**, aucune propriété ajoutée aux définitions hachées |
| Aucun changement silencieux de létalité | Aucune arme, aucun personnage, aucune règle livrés modifiés (test `The_pack_changes_no_shipped_definition`) ; la seule arme contondante non mortelle est une matraque d'essai propre au pack |
| Pas de ralentissement du monde ni d'invulnérabilité | Aucun : le monde continue, un tir direct tue un personnage au sol ou en lutte, les tiers agissent |
| Aucun QTE de timing, aucun bonus caché | Pressions distinctes seulement ; mêmes formules pour les deux camps, coefficients tous dans le fichier |
| Aucune fusion, LEVEL-04 et IA-02B intacts | PR brouillon, rien fusionné, aucun fichier de ces lots touché |

Ce que le prototype **ne fait pas**, volontairement : il n'ajoute ni coup de pied, ni balayage, ni plaquage, ni étranglement, ni explosion, ni nouvelle animation, ni nouvel asset ; il ne modifie aucun niveau livré ; il n'apprend pas à l'IA à ramasser ou lancer une arme.

## 2. E0 — audit avant code (`main`, `bdfffd0`)

Mesures : [`mesures/p1_base_falls_action03.txt`](mesures/p1_base_falls_action03.txt). Tests de caractérisation : classe `Action03BaseBehaviourTests`. Sondes et tests tournent sur la branche, dans un monde **sans** `ground.json` — le moteur y est celui de `main` (§ 3.1, § 5.8).

### 2.1 Ce qui renverse réellement, et ce qui tue

Profil ACTION (pack de base, aucun mod). « Renverse » = passe la cible à l'état `KnockedDown` par `Combat.ApplyHit`.

| Source | Méthode / `damageType` | Dégâts | Mortel ? | Renverse ? | Durée au sol |
|---|---|---|---|---|---|
| Coup de poing (`unarmed` : joueur et humains sans arme) | `Melee` / `unarmed` | 0 | non | **oui** | 2,2 s |
| Batte, tuyau — coup direct | `Melee` / `blunt` | 100 | **oui** (100 PV) | non (pas de drapeau `knockdown`) | — |
| Poings de la brute (`brute_fists`) | `Melee` / `blunt` | 100 | **oui** | non | — |
| Couteau, machette — coup direct | `Melee` / `sharp` | 100 | **oui** | non | — |
| Morsure du chien, griffes de la créature (au contact ou en bond) | `Melee` / `sharp` | 100 | **oui** | non | — |
| Batte, tuyau **lancés** | `Thrown` / `thrown` | 0 | non | **oui** | 2,5 s |
| Arme à feu **lancée** (pistolet, revolver, fusil à pompe, PM, fusil) | `Thrown` / `thrown` | 0 | non | **oui** | 2 s |
| Couteau, machette **lancés** | `Thrown` / `sharp` | 100 | **oui** | non | — |
| Balle (toutes les armes à feu) | `Firearm` / `bullet` | 100 | **oui** (ou blessure, voir 2.3) | non | — |
| Porte claquée sur un personnage | `Door` / `door` | 0 | non | **oui** | bois 2,6 s, métal 3 s |
| Coup non mortel sur une cible sonnée (`hitOnStunnedKnocksDown`) | celle du coup | — | — | oui, en théorie | celle de l'arme |
| Exécution interrompue (bourreau frappé, tué, sonné) | — (pas un coup) | — | — | la victime reste au sol | reste de sa chute, 0,6 s au moins |
| Coup d'exécution final | `Execution` / `execution` | 10⁶ | **oui** | — | — |

Précisions vérifiées dans le code et par la sonde P1 :

- **Durée minimale** d'un renversement : 1,2 s (`MinimumKnockdown`).
- **Immunisés** : la brute (300 PV) et la créature (400 PV) ne sont jamais renversées ; la brute est sonnée 0,35 s à la place.
- **Le coup sur cible sonnée** ne concerne en pratique personne dans ACTION livré : seuls la brute et la créature survivent à un coup et sont sonnées, et toutes deux sont immunisées.
- **Conditions de la porte** : règle `doorsKnockDown`, vitesse suffisante, cible capable d'agir, et jamais celui qui vient de pousser la porte.
- **Arme perdue** : `dropWeaponOnKnockdown` — tout renversement fait lâcher l'arme.
- **Tirs sur personnage au sol** : `bulletsHitDowned` — un tir direct tue un personnage renversé.

**Conséquence pour le mandat.** Le cas « coup direct contondant, non mortel, qui renverse » n'a aucune occurrence dans le contenu livré : les contondants tuent. Le prototype ne change pas cette létalité ; il fournit une matraque d'essai (`a03_baton`, 0 dégât, renverse 2,5 s) dans son seul pack pour que la règle « contondant direct → assommé » puisse être jouée. Les options sont exposées au § 9.

### 2.2 Idées qui n'existent pas dans le jeu

Recherchées et absentes du code comme du contenu : coup de pied, balayage, plaquage, étranglement, maintien latéral, explosion, grenade, chute d'objet. « Stomp » (piétinement) et « head bash » existent, mais uniquement comme **animations d'exécution**. Le prototype n'en introduit aucune : il classe ce qui existe.

### 2.3 Conscience, blessure, mort

- Il n'existe **aucune notion de conscience** : un personnage à terre est `KnockedDown`, point.
- **Blessure incapacitante** (`Wounded`) : un coup mortel d'une arme à `woundChance` (armes à feu 0,15 à 0,3 ; couteau, machette) peut laisser un garde ou un voyou rampant. Il ne se relève jamais et peut être achevé. État distinct, que le prototype laisse tel quel : un blessé ne se relève pas et ne lutte pas.
- **Mort** : définitive ; le coup mortel reste mortel avec ou sans les règles au sol.

### 2.4 Relèvement actuel, et réinitialisation du minuteur (reproduits)

`Actor.KnockDown(durée)` affecte `StateTimer = durée` ; `TickState` passe ensuite à `GettingUp` (0,1 s pour le joueur, le garde et le voyou d'ACTION ; 0,4 s pour le chien et dans NOCT / SIGNAL), puis à `Active`. Personne n'appuie sur rien.

| Victime | Poing | Batte lancée | Pistolet lancé | Porte bois | Porte métal |
|---|---|---|---|---|---|
| Joueur, garde, voyou : debout après | 2,31 s | 2,61 s | 2,12 s | 2,71 s | 3,11 s |
| Chien : debout après | 2,61 s | 2,91 s | 2,42 s | 3,01 s | 3,41 s |
| Brute | jamais renversée (sonnée 0,35 s) | idem | idem | idem | idem |

**Le minuteur est écrasé, pas prolongé** : un voyou assommé par une porte en bois (au sol jusqu'à t = 2,6 s), touché à t = 1 s par…

| Seconde chute à t = 1 s | Au sol jusqu'à | Effet |
|---|---|---|
| pistolet lancé (2 s) | 3,0 s | prolongé de 0,4 s |
| coup de poing (2,2 s) | 3,2 s | prolongé de 0,6 s |
| porte métal (3 s) | 4,0 s | prolongé de 1,4 s |
| chute courte de 0,5 s (le minimum de 1,2 s s'applique) | 2,2 s | **raccourci** de 0,4 s |

Autrement dit, frapper un personnage à terre peut le relever plus tôt. Le score, lui, ne compte le renversement qu'une fois par victime.

### 2.5 Exécutions existantes

| Arme du bourreau | Animations | Coups | Position (classement du prototype) |
|---|---|---|---|
| Mains nues (`unarmed`) | `headBash` ou `stomp`, tirée au sort | 3, un par appui (auto après 0,3 s) | à califourchon / latérale |
| Mains nues contre un quadrupède | `tearLegs`, `tearHead` | 3 | à califourchon |
| Batte | `smash` (par défaut) | 1 | latérale |
| Tuyau | `smash` | 2 | latérale |
| Couteau | `stab` | 1 | à califourchon |
| Machette | `behead` | 1 | latérale |
| Arme à feu chargée | `shoot` (tir à bout portant) | 2 | latérale, **non contestée** |
| Arme à feu vide | coups de crosse (`smash`) | 2 | latérale |
| Brute | `stomp` | 1 | latérale |
| Chien | `bite` | 2 | « maintien latéral » — hypothèse, voir § 9 |

Règles ACTION : exécutions activées, portée 24, les ennemis exécutent aussi, pas sur une cible seulement sonnée, pas d'annulation en bougeant. La victime ne peut **rien** faire (`BeingExecuted`). Interruptions existantes : le bourreau est frappé, renversé, sonné, blessé ou tué ; la victime est tuée par un tiers. Un seul bourreau par victime (la cible est réservée). NOCT et SIGNAL allongent les exécutions (×1,3 et ×1,6) et règlent le rythme des poings ; ils n'ont pas d'autre règle au sol.

### 2.6 Commandes, tampon d'entrée, score, animations

- **Touches par défaut** : attaque = clic gauche ; ramasser / lancer = clic droit ; interagir / exécuter = Espace. Remappage par le fichier de réglages uniquement (pas d'écran de remappage en jeu).
- **Tampon d'entrée** : 0,15 s (`combat.inputBuffer`) pour l'attaque, le ramassage et l'interaction. Le relèvement d'ACTION dure 0,1 s : **un appui fait à terre est encore dans le tampon quand le personnage est debout**. C'est la source du conflit traité au § 3.6.
- **Score** : renversement 100 points une fois par victime ; exécution 500.
- **Animations** : `knockdown`, `getup`, `crawl`, `execute.*` / `executed.*` (rejouées à chaque coup). Aucune animation de lutte.
- **IA** : exécute une cible à terre à portée, attend si un allié exécute déjà, ne ramasse ni ne lance d'arme.

## 3. Prototype

### 3.1 Architecture : opt-in, hors des définitions hachées

```
<pack>/ground.json (facultatif)  →  GroundSettings (+ préréglages → GroundCatalog)
        →  DefinitionSet.Ground  →  GameWorld.Ground : GroundSystem?   (nul sans fichier, ou si "enabled": false)
        →  Actor.Ground : GroundState?   (créé à la première chute)
```

- **Sans `ground.json`, aucune règle n'existe** : `GameWorld.Ground` est nul et chaque point d'accroche du moteur est un test de nullité. C'est le cas d'ACTION, de NOCT et de SIGNAL livrés.
- Les réglages vivent dans des classes nouvelles (`TopDown.Core/Ground/`), **hors** des définitions que hache la garde thermique : aucune propriété n'est ajoutée à `WeaponDefinition`, `ActorDefinition`, `GameRules`, etc. Les coefficients par arme et par personnage sont des tables du fichier, indexées par identifiant.
- Points d'accroche dans le moteur (tous conditionnés) : `Actor.TickState` (pas de relèvement automatique sous la règle), `Combat.ApplyHit` (classement de la cause), `Combat.TryExecute` (délai avant de réengager), `Combat.ChooseAnimation` (position préférée), `Combat.UpdateExecutions` (les coups ne tombent plus seuls sur une victime consciente), `GameWorld.Step` (mise à jour) et `GameWorld.ApplyPlayerCommands` (touche).
- Le nom des propriétés n'est pas figé : tout est dans un fichier d'essai, renommable sans toucher aux profils.

### 3.2 Cause → assommé ou conscient

La cause est cherchée du plus précis au plus général : `"méthode:damageType"`, puis `"méthode"`, puis `"default"` ; plus `"release"` pour une exécution interrompue. Chaque entrée dit : `knockedOut`, `seconds` (absent = la durée de renversement du coup), `scale`, `effort` (multiplie les pressions à fournir) et `minForceRatio` (seuil force de l'auteur / résistance de la victime).

| Cause existante | Clé | Classement d'essai | Durée d'inconscience |
|---|---|---|---|
| Porte | `door` | **assommé** | celle de la porte : 2,6 s (bois), 3 s (métal) |
| Contondant direct non mortel (matraque d'essai seulement) | `melee:blunt` | **assommé** | celle de l'arme : 2,5 s |
| Objet contondant lancé, arme à feu lancée | `thrown` | **conscient** | — |
| Coup de poing | `melee:unarmed` | **conscient** ; assommé 1,2 s si force / résistance ≥ 1,5 | 1,2 s au-dessus du seuil |
| Exécution interrompue | `release` | conscient | — |
| Toute autre cause | `default` | conscient | — |

- **Gravité et seuil** : le coup de poing est le seul cas où le mandat demandait de « distinguer gravité et seuil éventuel ». Avec les valeurs d'essai, personne qui donne des coups de poing n'atteint 1,5 ; le préréglage `poing-assomme` met le seuil à 0 pour comparer.
- **Une chute plus légère ne réveille jamais** un personnage assommé, une plus lourde prolonge l'inconscience. C'est la correction du minuteur écrasé de l'E0 (§ 2.4), limitée aux mondes qui ont les règles.
- **Retour automatique à la conscience** à la fin de la durée — seul automatisme conservé, comme le prévoit le contrat. Le relèvement, lui, ne l'est jamais.
- Mort et blessure incapacitante restent ce qu'elles sont : ni l'une ni l'autre ne se relève ni ne lutte.

### 3.3 Se relever : des pressions distinctes

- Un personnage à terre sous la règle **ne se relève jamais seul** (testé sur 60 s). Il lui faut `getUp.presses` pressions comptées (5, hypothèse d'essai), puis l'animation de relèvement habituelle (0,1 s).
- Une pression n'est comptée que si le personnage est **conscient** et, après la chute ou le réveil, passé `getUp.delay` (0,25 s). Les pressions faites assommé sont perdues, pas mises de côté.
- **Maintenir la touche ne donne rien** : seul le front d'appui compte. **La fréquence d'affichage ne change rien** : les pressions sont datées en temps de simulation (pas fixe de 1/120 s).
- **Plafond de cadence** : `presses.maxPerSecond` (10) — deux pressions comptées sont séparées d'au moins 0,1 s, pour le joueur comme pour l'IA. Voir § 4.1 pour le sort d'une pression trop rapprochée.
- Une nouvelle chute pendant l'effort le remet à zéro (`getUp.resetOnHit`, réglable).
- L'arme lâchée dans la chute reste au sol ; le renversement n'est compté au score qu'une fois par victime.

### 3.4 Lutte : une jauge, deux camps

Quand un personnage **conscient** est achevé, l'exécution devient une lutte dès que l'attaquant est en position (fin de son élan). Un seul objet `Struggle` par couple attaquant / défenseur.

- **Jauge unique de 0 à 1.** 0 : le défenseur est libre. 1 : coup final. Elle part de `positions.<position>.start`.
- **Une pression de l'attaquant** l'avance de `attackerStep × position.attacker × weaponForce[arme] × force(att) / résistance(déf) × poids de fatigue(att)`.
- **Une pression du défenseur** la recule de `defenderStep × position.defender × force(déf) / résistance(att) × poids de fatigue(déf)`.
- **Les pressions d'un même pas sont pesées ensemble**, avant que quiconque se fatigue, et appliquées en une somme : le résultat ne dépend pas de l'ordre de mise à jour. Vérifié dans les deux ordres, y compris pour la dernière pression simultanée.
- **Aucun chronomètre.** Si personne n'appuie, il ne se passe rien, indéfiniment ; aucun coup ne tombe tout seul sur une victime consciente.
- **Victoire de l'attaquant** : le coup final habituel de son arme, par les règles létales existantes (même événement, même score).
- **Victoire du défenseur** : l'attaquant est repoussé (vitesse `pushSpeed`, direction selon la position, collisions respectées), chancelle `stagger` secondes et ne peut pas réengager avant `stagger + retryDelay`. Le défenseur est **libre mais toujours à terre** : il doit encore se relever par l'effort.
- **Fatigue** (réglable, désactivable) : chaque pression de lutte coûte `fatigue.perPress` d'endurance ; une pression fatiguée pèse entre `floor` et 1 ; l'endurance revient après `restDelay` sans appuyer.
- **Égalité durable** : elle se résout par un abandon ou par la fatigue, jamais par une fin automatique. L'IA épuisée *et qui ne gagne pas* lâche prise d'elle-même (`ai.letGoBelowEndurance`) puis récupère avant de recommencer ; le joueur attaquant lâche prise avec la touche lancer (`letGo`: `throw`, `move` ou `none`).
- **Personnage assommé** : il ne lutte pas ; l'exécution suit son décompte de coups habituel. **S'il reprend conscience pendant l'exécution**, la lutte commence avec le terrain déjà perdu : la jauge part de `start + (1 − start) × coups portés / coups nécessaires`.
- **Tir à bout portant** : non contesté (`contestShots: false`). **Tir direct d'un tiers** sur la victime ou l'attaquant : tue comme d'habitude, en pleine lutte.
- **Tiers** : un seul attaquant tient la victime ; les autres peuvent toujours la frapper ou frapper l'attaquant. Attaquant frappé, renversé, blessé ou tué : la victime est libérée, consciente, à terre.

### 3.5 Positions

| Position | Exécutions existantes | Départ | Attaquant | Défenseur | Lecture |
|---|---|---|---|---|---|
| `lateral` — coups depuis le côté, sans maintien | `stomp`, `smash`, `behead`, (`shoot`) | 0,50 | ×1,2 | ×1,3 | la plus facile à repousser |
| `lateralHold` — maintien latéral | aucune ; la morsure du chien y est rangée par hypothèse | 0,55 | ×1,0 | ×1,0 | intermédiaire |
| `mounted` — à califourchon | `headBash`, `stab`, `tearLegs`, `tearHead` | 0,60 | ×1,0 | ×0,85 | la plus difficile |

Les coups de pied latéraux du mandat correspondent ici au **piétinement (`stomp`)**, seule frappe au pied qui existe. Le joueur à mains nues tire au sort `stomp` ou `headBash` comme dans le jeu livré ; la touche B (ou `--ground-prefer`) force l'une ou l'autre pour l'essai.

### 3.6 Touche, conflits et tampon d'entrée

- Nouvelle action remappable `Struggle`, par défaut **Espace et clic gauche** (les deux propositions du mandat). Elle n'a d'effet que dans un monde qui a les règles au sol.
- Pour le joueur **attaquant**, le bouton d'attaque presse aussi (c'est déjà lui qui porte les coups d'une exécution). Sur une victime assommée, la touche de lutte porte les coups comme le bouton d'attaque.
- **Conflit mesuré** : Espace est aussi « exécuter » et le clic gauche « attaquer ». Sans précaution, la pression qui achève le relèvement reste 0,15 s dans le tampon alors que le relèvement n'en dure que 0,1 : le joueur à peine debout frapperait ou exécuterait un voisin (reproduit par le test `Without_the_guard_the_buffered_press_would_finish_off_the_neighbour`).
- **Garde** : tant que le joueur est à terre ou en lutte, ses appuis n'alimentent pas les tampons d'attaque et d'interaction ; et pendant `presses.swallowAfter` (0,2 s) après l'effort, un appui sur la touche de lutte n'attaque ni n'interagit. Une touche de lutte non partagée n'est jamais avalée.

### 3.7 IA

- L'IA passe par **les mêmes fonctions** que le joueur : ses pressions sont des événements datés, soumis au même plafond, à la même fatigue, aux mêmes coefficients.
- Par personnage : `pressRate` (pressions par seconde), `reaction` (délai avant la première), `strength`, `resistance`, `endurance`. Irrégularité `ai.jitter` (± 15 %) tirée d'un générateur **propre** au système, pour ne pas décaler les tirages aléatoires du reste du jeu.
- Pas de relèvement instantané (réaction puis pressions une à une), pas de cadence illimitée (plafond commun).

### 3.8 Présentation

- Au-dessus de chaque personnage à terre : points et barre d'inconscience (assommé), pastilles d'effort (conscient), petite jauge (en lutte).
- Pour le joueur : bandeau « ASSOMMÉ » avec barre de réveil ; « [touche] SE RELEVER » avec les pastilles ; en lutte, la jauge LIBRE ↔ ACHEVÉ, la position, le verbe (REPOUSSER / ACHEVER), un éclat à chaque pression de chaque camp, et une ligne de rythme (pressions comptées par seconde, pressions perdues, endurance).
- Retours : son et secousse à chaque échange, fumée et son quand l'attaquant est repoussé, éclair au réveil, légère agitation du corps conscient à terre. Animations existantes uniquement (`knockdown`, `execute.*`, `executed.*`, rejouées à chaque pression de l'attaquant) : pas d'animation de lutte dédiée — placeholders remplaçables.
- Bandeau du haut dans le pack : règles actives ou non, préréglage, position préférée, et leurs touches.

### 3.9 Réglages et préréglages

Tout est dans [`tools/Prototypes/action03/ground.json`](../../../tools/Prototypes/action03/ground.json), commenté ligne à ligne. Un préréglage est un jeu complet : les valeurs d'essai avec ses seules différences.

| Préréglage | Ce qu'il change |
|---|---|
| *(défaut)* | 5 pressions, plafond 10/s, pression trop tôt retenue, positions du § 3.5, IA 3 pressions/s |
| `trois-pressions`, `huit-pressions` | pressions pour se relever |
| `poing-assomme` | tout coup de poing assomme 1,2 s |
| `reveil-rapide` | porte et contondant : 0,8 s d'inconscience (pour voir le réveil pendant une exécution) |
| `ia-lente`, `ia-rapide` | IA à 2 ou 5 pressions/s |
| `sans-fatigue`, `fatigue-forte` | fatigue nulle, ou doublée et appliquée aussi au relèvement |
| `plafond-6`, `sans-plafond` | plafond de cadence à 6/s, ou aucun |
| `pressions-perdues` | une pression trop rapprochée est perdue au lieu d'attendre |
| `positions-egales` | mêmes coefficients pour les trois positions |
| `lacher-en-bougeant` | le joueur attaquant lâche prise en se déplaçant |
| `sans-lutte` | relèvement par l'effort seul, exécutions comme dans le jeu livré |

Un `ground.json` incorrect est signalé au chargement (valeurs hors bornes, cause, position ou animation inconnue, propriété inconnue) et n'est jamais appliqué en silence.

## 4. Solutions techniques comparées

Les choix ci-dessous ont été faits après mesure ou après essai d'au moins une alternative. Tous restent réversibles : chaque alternative conservée est un réglage ou un préréglage.

### 4.1 Pression plus rapide que le plafond : perdue, retenue, ou pas de plafond

Le mandat demande d'expérimenter un plafond de 10 pressions par seconde. Première version : une pression arrivée moins de 0,1 s après la précédente était **perdue**. La mesure a montré un défaut : au-dessus du plafond, appuyer plus vite faisait compter **moins** de pressions (à 12/s, une pression sur deux tombait trop tôt : 6 comptées par seconde).

| Fréquence du joueur | Retenue (défaut) | Perdue (`pressions-perdues`) | Sans plafond (`sans-plafond`) |
|---|---|---|---|
| Se relever après un objet lancé, 10/s | 0,82 s | 0,82 s | 0,82 s |
| idem, 12/s | 0,77 s | **1,03 s** | 0,70 s |
| idem, 15/s | 0,78 s | 0,92 s | 0,65 s |
| Se dégager à califourchon, 10/s | 1,10 s | 1,10 s | — |
| idem, 11/s | 1,10 s | **libre 25 %, l'IA lâche prise 75 %, 8,83 s** | — |
| idem, 12/s | 1,10 s | 3,47 s | — |
| idem, 15/s | 1,10 s | 1,87 s | — |
| idem, 20/s | 1,10 s | 1,10 s | — |

- **Retenue** (`presses.early: "held"`, défaut) : la pression trop rapprochée attend et compte au premier instant autorisé ; une seule peut attendre, les suivantes sont perdues ; elle ne survit pas à un changement de situation (assommé, libéré, debout). Résultat : au-dessus du plafond, tout le monde plafonne à la même valeur, sans pénalité ni gain.
- **Perdue** : règle la plus simple à énoncer, mais non monotone — un joueur à 11 pressions par seconde s'en sort moins bien qu'à 8.
- **Sans plafond** : la fréquence brute décide ; favorise le matériel et la technique d'appui.

Tests : `A_press_too_soon_waits_or_is_lost_as_the_setting_says`, `Only_one_early_press_waits_and_it_counts_at_the_first_instant_allowed`, `A_waiting_press_does_not_survive_being_knocked_out`, `A_waiting_press_does_not_pass_from_one_situation_to_the_next`, `Holding_the_key_is_still_one_press_when_early_presses_wait`.

### 4.2 Échéancier des pressions de l'IA

Première version : la prochaine pression de l'IA était programmée à partir du pas de simulation qui portait la précédente. Chaque intervalle s'allongeait donc d'une fraction de pas, et la cadence réelle dépendait de la longueur du pas. Corrigé : la suivante est programmée à partir de l'**instant où la pression était due**. Après correction, la même lutte donne les mêmes résultats à 30, 60, 120 et 240 pas par seconde (§ 5.5). Test : `The_AI_presses_at_its_rate_whatever_the_step_length`.

### 4.3 Modèle de lutte

| Modèle envisagé | Verdict |
|---|---|
| Garder le décompte de coups de l'exécution, les pressions du défenseur le retardant | écarté : c'est un compte à rebours qui impose le résultat, ce que le contrat exclut |
| Deux barres, une par camp, la première pleine gagne | écarté : une course, pas une opposition ; l'ordre de mise à jour départage les arrivées simultanées |
| QTE de timing | exclu par le mandat |
| **Jauge unique, pressions des deux camps additionnées dans le même pas** | retenu (§ 3.4) |

### 4.4 Ordre de mise à jour

Appliquer chaque pression au moment où son auteur est mis à jour avantage celui qui passe en premier lors d'une dernière pression simultanée. Retenu : les pressions du pas sont **collectées** (un drapeau par personnage), puis toutes pesées dans le même état et appliquées en une somme. Tests : `Presses_of_the_same_step_are_weighed_together`, `A_simultaneous_last_press_gives_no_advantage_to_whoever_is_updated_first`, `Two_AI_characters_struggle_the_same_way_in_both_update_orders` ; mutation M19.

### 4.5 Fin d'une égalité durable

À fréquences et coefficients égaux, la jauge ne bouge pas : 201 pressions comptées de chaque côté en 20 s, issue toujours indécise (§ 5.4). Trois sorties ont été essayées, aucune n'est une fin automatique :

- **la fatigue seule** ne départage pas deux camps identiques (ils se fatiguent pareil) ; elle départage des camps inégaux ;
- **l'IA épuisée et qui ne gagne pas lâche prise** (`ai.letGoBelowEndurance`) — retenu : deux IA en position latérale se séparent après 9,7 s ; une IA qui gagne ne lâche jamais ;
- **le joueur attaquant lâche prise volontairement** : bouton lancer (défaut), déplacement (`lacher-en-bougeant`, après relâchement des touches pour ne pas lâcher en arrivant), ou jamais (`none`).

### 4.6 Touche partagée ou touche dédiée

Espace et clic gauche sont les propositions du mandat, et ce sont aussi « exécuter » et « attaquer ». Le conflit est réel et reproduit (§ 3.6). Deux réponses possibles : une touche dédiée (aucun conflit, une touche de plus à apprendre) ou une garde sur la touche partagée. Le prototype garde les touches proposées avec la garde, et l'action `Struggle` reste remappable sur une touche non partagée, qui n'est alors jamais avalée (`A_key_that_is_not_shared_is_never_swallowed`).

### 4.7 Où ranger les réglages

Ajouter des propriétés aux armes, aux personnages ou aux règles aurait modifié les définitions que hache la garde thermique de NOCT et SIGNAL. Retenu : un fichier facultatif par pack, des classes nouvelles, des tables par identifiant. Conséquence vérifiée : instantané de la garde thermique inchangé, définitions livrées identiques avec et sans le pack (`The_pack_changes_no_shipped_definition`).

### 4.8 Position de l'attaque

La position vient de l'**animation d'exécution** réellement jouée (table `animationPositions` du fichier), pas de l'arme : les mains nues ont une exécution latérale (`stomp`) et une à califourchon (`headBash`). Sans table, le moteur distingue déjà les deux familles (`ExecutionPose.IsAstride`).

### 4.9 Valeurs d'essai corrigées par la mesure

| Valeur | Avant | Après | Ce que montrait la mesure |
|---|---|---|---|
| `positions.mounted.defender` | 0,70 | 0,85 | à 0,70 un joueur à 6 pressions/s ne se dégageait jamais d'un voyou à mains nues |
| `actors.brute.strength`, `weaponForce.brute_fists` | 2 et 3 | 1,5 et 2,5 | une seule pression de la brute finissait la lutte |

Ce sont toujours des valeurs d'essai (§ 9).

## 5. Résultats

Mesures par huit sondes déterministes (`tests/TopDown.Tests/Probes/Action03Probes.cs`), sorties complètes dans [`mesures/`](mesures/). Pressions du joueur simulé **régulièrement espacées** ; IA du pack (voyou : 3 pressions/s ± 15 %, réaction 0,3 s) ; 40 graines par ligne ; limite 30 s. Ces chiffres comparent des réglages, ils ne sont pas un équilibrage.

### 5.1 Se relever seul — base contre prototype

Règles de base (automatique, quoi que fasse le joueur) : batte lancée 2,6 s, porte bois 2,7 s, porte métal 3,1 s. Prototype, valeurs d'essai, secondes entre la chute et la station debout ([`p2`](mesures/p2_get_up_action03.txt)) :

| Pressions par seconde | 0 | 2 | 3 | 4 | 6 | 8 | 10 | 15 |
|---|---|---|---|---|---|---|---|---|
| Objet lancé (conscient) | jamais | 2,62 | 1,78 | 1,37 | 1,12 | 0,87 | 0,82 | 0,78 |
| Porte bois (assommé 2,6 s) | jamais | 5,12 | 4,45 | 4,12 | 3,78 | 3,49 | 3,42 | 3,38 |
| Porte métal (assommé 3 s) | jamais | 5,62 | 4,78 | 4,37 | 4,12 | 3,87 | 3,82 | 3,78 |
| Matraque d'essai (assommé 2,5 s) | jamais | 5,12 | 4,45 | 3,87 | 3,62 | 3,37 | 3,32 | 3,32 |

- Conscient, un joueur à 3 pressions/s ou plus se relève **plus vite** que dans le jeu livré (2,6 s) ; à 2/s, aussi vite. Assommé, il reste à terre 0,7 à 2,5 s de plus que dans le jeu livré, selon sa cadence.
- `trois-pressions` : objet lancé 0,62 s à 8/s ; `huit-pressions` : 1,24 s à 8/s.
- IA seule (3/s) : 2,0 s après un objet lancé, 4,6 s après une porte bois ; `ia-lente` 2,7 s et 5,3 s ; `ia-rapide` 1,5 s et 4,1 s.

### 5.2 Le joueur se défend ([`p3`](mesures/p3_player_defends_action03.txt))

Attaquant : voyou à mains nues (chien pour le maintien latéral). Issue sur 40 graines et durée moyenne.

| Pressions/s du joueur | Latéral (`stomp`) | Maintien latéral (morsure) | À califourchon (`headBash`) |
|---|---|---|---|
| 0 | achevé, 1,6 s | achevé, 1,0 s | achevé, 1,6 s |
| 2 | achevé, 14,9 s | achevé, 3,3 s | achevé, 4,2 s |
| 3 | l'IA lâche prise, 9,7 s | l'IA lâche prise, 7,4 s | achevé, 14,6 s |
| 4 | **libre, 2,2 s** | **libre, 6,2 s** | l'IA lâche prise, 9,7 s |
| 5 | libre, 1,2 s | libre, 2,2 s | l'IA lâche prise, 9,7 s |
| 6 | libre, 0,8 s | libre, 1,2 s | **libre, 3,5 s** |
| 8 | libre, 0,5 s | libre, 0,6 s | libre, 1,7 s |
| 10 et plus | libre, 0,4 s | libre, 0,4 s | libre, 1,1 s |

L'ordre demandé est respecté : latéral plus facile que le maintien latéral, lui-même plus facile que le califourchon (seuil de dégagement 4, 4 et 6 pressions/s ; à fréquence égale, durées croissantes). Réserve : le maintien latéral est mesuré ici avec le chien, seul à en avoir un (force 0,8, 4 pressions/s, réaction 0,2 s) — ce n'est pas le même attaquant. La comparaison à attaquant égal est faite par le test `A_lateral_attack_is_easier_to_escape_than_a_lateral_hold_and_a_hold_than_a_mount`.

Selon l'arme de l'attaquant :

| Attaquant | Joueur à 6/s | à 8/s | à 10/s |
|---|---|---|---|
| Voyou, mains nues, latéral | libre 0,8 s | libre 0,5 s | libre 0,4 s |
| Voyou, mains nues, califourchon | libre 3,5 s | libre 1,7 s | libre 1,1 s |
| Voyou, matraque d'essai ou tuyau (force 2) | achevé 6,6 s | libre 1,0 s | libre 0,5 s |
| Voyou, batte (force 2,5) | achevé 3,2 s | achevé 92 %, libre 7 % | libre 0,7 s |
| Voyou, couteau, califourchon (force 3) | achevé 1,3 s | achevé 1,9 s | **achevé 2,6 s** |
| Brute (force 1,5, poings 2,5) | achevé 0,6 s | achevé 0,6 s | **achevé 0,9 s** |
| Chien, morsure | libre 1,2 s | libre 0,6 s | libre 0,4 s |

Avec les valeurs d'essai, **le couteau à califourchon et la brute ne se repoussent pas**, même au plafond : presser ne fait que retarder. C'est un arbitrage (§ 9), pas un défaut du modèle.

Préréglages (joueur à 6/s) : `ia-lente` libre en 0,7 s (latéral) et 2,1 s (califourchon) ; `ia-rapide` libre en 1,6 s en latéral, plus de dégagement à califourchon (l'IA finit par lâcher) ; `sans-fatigue` califourchon 2,3 s ; `fatigue-forte` califourchon : l'IA lâche prise à 5,0 s ; `positions-egales` 1,5 s partout.

### 5.3 Le joueur attaque ([`p4`](mesures/p4_player_attacks_action03.txt))

Défenseur : voyou conscient (3 pressions/s).

| Pressions/s du joueur | Mains nues, latéral | Mains nues, califourchon | Matraque / tuyau | Couteau |
|---|---|---|---|---|
| 0 | le voyou se libère, 1,3 s | se libère, 2,7 s | se libère, 1,3 s | se libère, 2,7 s |
| 2 | se libère, 4,2 s | indécis à 30 s | achevé, 2,3 s | achevé, 0,5 s |
| 3 | indécis à 30 s (90 %) | achevé, 9,6 s | achevé, 1,0 s | achevé, 0,3 s |
| 4 | achevé, 14,3 s | achevé, 2,2 s | achevé, 0,5 s | achevé, 0,3 s |
| 6 | achevé, 1,2 s | achevé, 0,8 s | achevé, 0,3 s | achevé, 0,2 s |
| 10 | achevé, 0,5 s | achevé, 0,5 s | achevé, 0,2 s | achevé, 0,1 s |

Un joueur qui n'appuie pas ne tue pas : le voyou conscient se libère seul. « Indécis » n'est pas un blocage : le joueur peut lâcher prise, ou accélérer.

### 5.4 Symétrie et ordre de mise à jour ([`p5`](mesures/p5_symmetry_action03.txt))

- Coefficients égaux, sans fatigue ni irrégularité, même fréquence des deux côtés (3, 5, 8, 10/s) : **indécis après 20 s, même nombre de pressions comptées de chaque côté** (61, 101, 161, 201), que le joueur attaque ou défende. Aucun bonus caché pour le joueur ni pour l'IA.
- Deux IA, valeurs d'essai : latéral → l'attaquant lâche prise dans 100 % des cas (9,67 s dans les deux ordres) ; califourchon → l'attaquant gagne dans 100 % des cas (12,71 s et 12,80 s). **Mêmes issues que l'attaquant soit mis à jour avant ou après le défenseur.** Le dixième de seconde d'écart à califourchon vient de l'irrégularité des pressions (± 15 %), tirée personnage après personnage : changer l'ordre donne d'autres tirages à chacun. Sans irrégularité, le test `Two_AI_characters_struggle_the_same_way_in_both_update_orders` exige l'égalité exacte de la jauge à chaque pas.

### 5.5 Indépendance de la cadence d'images ([`p6`](mesures/p6_step_rate_action03.txt))

Le jeu simule à pas fixe (120 par seconde) quelle que soit la fréquence d'affichage. La sonde rejoue la même lutte à 30, 60, 120 et 240 pas par seconde pour vérifier que rien ne compte des pas :

| Joueur | 30 pas/s | 60 | 120 | 240 |
|---|---|---|---|---|
| 4/s | l'IA lâche, 9,73 s | 9,71 s | 9,69 s | 9,69 s |
| 6/s | libre, 3,61 s | 3,52 s | 3,47 s | 3,45 s |
| 8/s | libre, 1,77 s | 1,71 s | 1,67 s | 1,66 s |
| 20/s (plafonné) | libre, 1,13 s | 1,11 s | 1,10 s | 1,08 s |

Les écarts restants (quelques centièmes) sont l'arrondi d'un instant au pas suivant.

### 5.6 Coût ([`p7`](mesures/p7_step_cost_action03.txt))

Médiane de 7 séries de 20 000 pas, scène à 7 personnages, conteneur Linux de développement (indicatif) : 0,65 µs par pas sans les règles, 0,84 µs avec les règles et tout le monde debout, 0,85 µs avec les 7 personnages à terre qui pressent sans fin. Le budget d'un pas est de 8 333 µs.

### 5.7 Les scènes, jouées par un joueur immobile ([`p8`](mesures/p8_scene_logs_action03.txt))

`a03_agresseur`, journal sur 30 s : à 0 pression/s le joueur tombe à 1,4 s, la lutte commence à 1,6 s, il meurt à 3,2 s (5 pressions de l'attaquant, 0 du défenseur). À 4/s l'IA lâche prise à 11,2 s puis revient, et le joueur finit achevé à 21,2 s. À 6/s et plus il se dégage, se relève, retombe sous un nouveau coup de poing et recommence — il ne gagne pas en restant passif, il survit.

### 5.8 Non-régression du jeu livré

Les commandes de fumée de la CI ont été exécutées sur `main` et sur la branche, et les captures finales comparées pixel à pixel :

| Niveau | Résultat |
|---|---|
| ACTION `first_night`, `warehouse`, `offices` (300 images, le jeu joue seul) | **identiques** |
| NOCT `installation` (4 200 images, mission entière) | **identique** |
| SIGNAL `outpost`, `tunnels` (300 images) | écarts de 1 à 3 niveaux sur 255 sur quelques pixels d'éclairage — **les mêmes écarts apparaissent entre deux exécutions de `main` seul** (rendu non reproductible au bit près sur ces niveaux) ; `outpost` est identique entre `main` et la seconde exécution de la branche |

Le pack lui-même : six scènes avec et sans les règles, quatorze préréglages, préréglage inconnu (avertissement listant les noms connus) — aucune erreur ni avertissement inattendu.

## 6. Vérifications demandées

| Demande du mandat | Preuve (tests de `Action03GroundTests.cs` sauf mention) |
|---|---|
| Transitions joueur et IA | `Nobody_gets_up_without_an_effort` (joueur, IA), `Five_distinct_presses_get_the_player_up_and_give_the_control_back`, `The_AI_gets_up_at_its_own_press_rate_after_its_reaction_time` |
| Causes | `A_door_knocks_out_for_its_own_duration`, `A_blunt_blow_that_does_not_kill_knocks_out_for_the_weapon_s_duration`, `A_thrown_object_floors_without_knocking_out`, `A_thrown_firearm_floors_without_knocking_out`, `A_punch_only_knocks_out_above_the_force_threshold`, `An_unknown_cause_uses_the_default_entry_and_the_most_specific_entry_wins` ; pack : `The_pack_classifies_the_existing_causes` |
| Conscience | `Presses_made_while_knocked_out_do_not_count`, `A_lighter_fall_never_wakes_a_character_that_is_knocked_out_and_a_heavier_one_extends_it`, `The_AI_does_not_press_while_knocked_out_and_reacts_after_coming_to`, `A_knocked_out_victim_does_not_struggle_and_dies_by_the_usual_count_of_blows` |
| Réveil pendant une attaque | `A_victim_that_comes_to_during_the_execution_starts_struggling_with_the_ground_already_lost` (joueur attaquant, joueur défenseur) |
| Pressions distinctes, pas de maintien | `Holding_the_key_is_one_press`, `Holding_gains_nothing_in_a_struggle_either` |
| Pressions simultanées, pas d'avantage d'ordre | `Presses_of_the_same_step_are_weighed_together`, `A_simultaneous_last_press_gives_no_advantage_to_whoever_is_updated_first`, `Two_AI_characters_struggle_the_same_way_in_both_update_orders` |
| Symétrie, aucun bonus implicite | `The_player_and_the_AI_follow_the_same_rules`, `No_side_has_a_hidden_bonus`, sonde P5 |
| Positions, latéral plus facile que califourchon | `The_position_comes_from_the_execution_and_sets_the_start`, `A_lateral_attack_is_easier_to_escape_than_a_lateral_hold_and_a_hold_than_a_mount`, `The_same_defender_escapes_a_lateral_attack_and_not_a_mount` |
| Cadence, plafond, indépendance du FPS | `The_cadence_limit_caps_what_counts`, `The_cadence_limit_holds_in_a_struggle`, `The_AI_cannot_press_faster_than_the_limit_of_everybody`, `The_effort_does_not_depend_on_the_frame_rate`, `The_AI_presses_at_its_rate_whatever_the_step_length`, sonde P6 |
| Fatigue, égalité | `Presses_tire_and_a_tired_press_weighs_less`, `Endurance_comes_back_with_rest_and_the_endurance_value_slows_fatigue`, `Equal_efforts_are_a_lasting_tie_that_no_clock_ends`, `A_tie_ends_when_one_side_stops`, `A_spent_AI_that_is_not_winning_lets_go_by_itself_and_rests_before_trying_again`, `A_spent_AI_that_is_winning_does_not_let_go` |
| Abandon volontaire | `The_attacking_player_lets_go_with_the_throw_button_and_keeps_its_weapon`, `Letting_go_by_moving_needs_the_keys_released_first`, `Letting_go_can_be_switched_off` |
| Tiers, un seul attaquant | `Only_one_attacker_holds_a_victim_and_the_others_can_still_hit_it`, `A_third_party_that_hits_the_attacker_ends_the_struggle_and_frees_the_victim`, `A_third_party_that_kills_the_attacker_frees_the_victim`, `A_victim_hit_by_a_knock_down_while_held_stays_conscious_and_keeps_struggling` |
| Arme, force, résistance | `The_weapon_weighs_on_the_attacker_s_presses`, `Strength_and_resistance_weigh_on_both_sides` |
| Désarmement, arme perdue | `An_attacker_floored_in_the_middle_of_a_struggle_loses_its_weapon_and_its_victim`, `The_weapon_lost_in_the_fall_stays_on_the_floor_after_getting_up` |
| Mort, blessure, tir direct | `A_blunt_blow_that_kills_still_kills`, `A_dead_character_stays_dead`, `A_wounded_character_never_gets_up`, `A_wounded_victim_does_not_struggle`, `A_wounded_attacker_frees_the_victim`, `A_direct_shot_kills_a_character_on_the_floor_as_before`, `A_direct_shot_on_the_victim_kills_it_in_the_middle_of_a_struggle`, `A_point_blank_shot_is_not_contested` |
| Victoire de l'attaquant par les règles létales existantes | `The_attacker_s_win_is_the_usual_final_blow` |
| Victoire du défenseur, collisions, relèvement actif ensuite | `The_defender_s_win_pushes_the_attacker_away_and_leaves_the_defender_on_the_floor`, `The_push_does_not_go_through_a_wall`, `Breaking_free_is_not_getting_up`, `A_freed_defender_does_not_wait_the_delay_of_a_fall_again`, `A_pushed_attacker_cannot_engage_again_before_the_stagger_and_the_retry_delay` |
| Score une fois par victime | `A_knock_down_scores_once_per_victim_even_when_it_gets_up_and_falls_again` |
| Animations | `Each_press_of_the_attacker_shows_as_a_blow_that_does_not_hurt`, `A_floored_character_keeps_the_usual_poses` |
| Retour au contrôle, conflits de touche, tampon d'entrée | `The_press_that_completes_the_effort_does_not_also_finish_off_a_neighbour_or_swing`, `Without_the_guard_the_buffered_press_would_finish_off_the_neighbour`, `Mashing_on_after_getting_up_does_not_attack_at_once_but_a_later_press_does`, `A_key_that_is_not_shared_is_never_swallowed` |
| Pas d'auto-relèvement en ACTION sous la règle | `Nobody_gets_up_without_an_effort` (60 s), mutation M01 |
| IA attaquante et défenseuse, de bout en bout | `The_AI_floors_the_player_holds_it_and_kills_it_if_the_player_does_nothing`, `The_player_who_presses_breaks_free_gets_up_and_fights_on`, `The_AI_that_is_floored_conscious_gets_up_by_its_own_presses_and_resists_a_slow_player` |
| Comparaison base / prototype | classe `Action03BaseBehaviourTests`, sondes P1 et P2, touche G en jeu |
| NOCT / SIGNAL / ACTION livré inchangés | `No_shipped_profile_has_floor_rules`, `The_pack_changes_no_shipped_definition`, `A_world_without_settings_has_no_floor_rules_at_all`, `Settings_that_are_switched_off_change_nothing`, `The_irregular_presses_of_the_AI_do_not_shift_the_world_s_random_draws`, `Rules_switched_off_in_play_give_the_automatic_get_up_back`, `ThermalProfileTests` (instantané non régénéré), § 5.8 |

## 7. Tests automatisés et mutations

Suite complète : **941 tests, 0 échec** (`dotnet test tests/TopDown.Tests -c Release`) : les 714 tests de `main` inchangés, 219 tests du prototype (`Action03GroundTests.cs`, `Action03PackTests.cs`) et 8 sondes de mesure, inertes sans `PAIN_PROBE_OUT`. Compilation sans avertissement.

**Rouge / vert.** Les « rouges » sont les constats de l'E0, reproduits par des tests de caractérisation dans un monde sans règles (classe `Action03BaseBehaviourTests`) : relèvement automatique quelle que soit la cause, minuteur écrasé par une seconde chute, victime d'exécution impuissante. Les mêmes situations sous les règles du prototype sont les « verts » (`Action03FloorTests`, `Action03StruggleTests`). Les classes du prototype n'existent pas sur `main` ; la capacité des tests à échouer est établie par les mutations ci-dessous. Deux défauts corrigés restent reproductibles par réglage, et sont testés dans les deux états : `Without_the_guard_the_buffered_press_would_finish_off_the_neighbour` (garde de touche retirée : l'exécution parasite part) et `A_press_too_soon_waits_or_is_lost_as_the_setting_says` (sous « perdue », 12 pressions par seconde n'en comptent que 6 ; sous « retenue », 10).

### Mutations

Les mutations sont appliquées une à une au moteur (script hors dépôt, fichier restauré après chaque essai, arbre vérifié propre à la fin), en rejouant tous les tests `Action03`. Trois passes, journaux bruts conservés : [`mutations_1_before.txt`](mesures/mutations_1_before.txt), [`mutations_2_after.txt`](mesures/mutations_2_after.txt), [`mutations_3_final.txt`](mesures/mutations_3_final.txt).

- **Première passe (50 mutations, 213 tests) : 43 tuées, 4 survivantes, 3 non compilées.** Survivantes : M27 (une IA épuisée pouvait lâcher prise même en gagnant sans qu'aucun test le voie), M44 (la fatigue pouvait s'appliquer au relèvement malgré le réglage), M46 (une victime libérée par un tiers pouvait se relever toute seule), M47 (mutant équivalent : la clause était redondante, elle a été retirée du code). Non compilées : M06, M25 et M26 remplaçaient une condition par une constante, ce que le compilateur refuse (code inatteignable, avertissement traité en erreur). **Le script les avait d'abord comptées comme tuées, à tort** : un mutant qui ne compile pas ne dit rien des tests. Les journaux des deux premières passes sont conservés tels quels, avec cette erreur (« KILLED » suivi de « BUILD FAILED »).
- **Corrections : 9 cas de test ajoutés** (`Getting_up_does_not_tire_unless_the_setting_says_so`, `A_spent_AI_that_is_winning_does_not_let_go`, `A_victim_caught_while_getting_up_and_freed_by_a_third_party_gets_up_by_effort_again`, attaquant renversé ou blessé en pleine lutte, coups parés visibles, poses conservées), plus les deux cas de la sixième scène.
- **Deuxième passe (64 mutations dont 14 nouvelles, 224 tests) : 57 tuées, 3 survivantes, 3 non compilées (les mêmes), M47 sans objet.** Survivantes, toutes parmi les nouvelles : M52 et M63 (désactiver la lutte ou les règles *en cours de partie* n'était pas testé), M64 (un défenseur qui vient de se dégager aurait pu attendre de nouveau le délai de chute).
- **Corrections : 3 tests ajoutés** (`The_struggle_switched_off_in_play_ends_the_one_in_progress_and_the_usual_blows_resume`, `Rules_switched_off_in_play_give_the_automatic_get_up_back`, `A_freed_defender_does_not_wait_the_delay_of_a_fall_again`), M06, M25 et M26 réécrites sous une forme qui compile, et script corrigé pour classer à part un mutant non compilé.
- **Passe finale (64 mutations, 227 tests) : 63 tuées sur 63 applicables**, aucune survivante, aucune non compilée ; M47 sans objet. Arbre de travail vérifié propre après chaque passe.

| N° | Mutation du moteur | 1re passe | 2e passe | Passe finale | Tests qui échouent (passe finale) |
|---|---|---|---|---|---|
| M01 | un personnage sous la règle d'effort se relève seul à la fin du minuteur | tuée | tuée | tuée | `A_door_knocks_out_for_its_own_duration`, `Holding_the_key_is_one_press` (+19) |
| M02 | les pressions comptent pendant l'inconscience | tuée | tuée | tuée | `A_waiting_press_does_not_survive_being_knocked_out`, `Presses_made_while_knocked_out_do_not_count` (+2) |
| M03 | le délai après la chute est ignoré | tuée | tuée | tuée | `The_fall_itself_can_take_a_moment_before_presses_count` |
| M04 | une touche maintenue presse à chaque pas | tuée | tuée | tuée | `Holding_the_key_is_one_press`, `Holding_the_key_is_still_one_press_when_early_presses_wait` (+1) |
| M05 | aucun plafond de cadence | tuée | tuée | tuée | `A_press_too_soon_is_lost_not_delayed`, `A_press_too_soon_waits_or_is_lost_as_the_setting_says` (+12) |
| M06 | une pression trop tôt est toujours perdue (jamais retenue) | non compilée | non compilée | tuée | `A_press_too_soon_waits_or_is_lost_as_the_setting_says`, `Only_one_early_press_waits_and_it_counts_at_the_first_instant_allowed` (+1) |
| M07 | toute pression trop tôt est retenue (aucune perdue sous « perdue ») | tuée | tuée | tuée | `A_press_too_soon_is_lost_not_delayed`, `A_press_too_soon_waits_or_is_lost_as_the_setting_says` (+1) |
| M08 | une pression retenue survit à un changement de situation | tuée | tuée | tuée | `A_waiting_press_does_not_survive_being_knocked_out` |
| M09 | l'IA programme sa pression suivante depuis le pas qui l'a portée (cadence dépendante du pas) | tuée | tuée | tuée | `The_AI_presses_at_its_rate_whatever_the_step_length` (+3) |
| M10 | l'IA ignore son temps de réaction | tuée | tuée | tuée | `The_AI_does_not_press_while_knocked_out_and_reacts_after_coming_to`, `The_AI_gets_up_at_its_own_press_rate_after_its_reaction_time` (+4) |
| M11 | l'IA n'est pas soumise au plafond de cadence | tuée | tuée | tuée | `The_AI_does_not_press_while_knocked_out_and_reacts_after_coming_to`, `The_AI_gets_up_at_its_own_press_rate_after_its_reaction_time` (+6) |
| M12 | une chute plus légère réveille un personnage assommé | tuée | tuée | tuée | `A_lighter_fall_never_wakes_a_character_that_is_knocked_out_and_a_heavier_one_extends_it` |
| M13 | une nouvelle chute ne remet jamais l'effort à zéro | tuée | tuée | tuée | `A_new_fall_loses_the_effort_made_so_far_when_the_setting_says_so`, `A_waiting_press_does_not_survive_being_knocked_out` |
| M14 | le seuil de force d'une cause est ignoré (tout coup de poing assomme) | tuée | tuée | tuée | `Settings_that_are_switched_off_change_nothing`, `A_punch_only_knocks_out_above_the_force_threshold` (+5) |
| M15 | la cause est cherchée par méthode seule (`melee:blunt` traité comme `melee`) | tuée | tuée | tuée | `A_blunt_blow_that_does_not_kill_knocks_out_for_the_weapon_s_duration`, `A_punch_only_knocks_out_above_the_force_threshold` (+6) |
| M16 | une victime blessée lutte | tuée | tuée | tuée | `A_wounded_victim_does_not_struggle` |
| M17 | un tir à bout portant est contesté | tuée | tuée | tuée | `A_point_blank_shot_is_not_contested` (+1) |
| M18 | une victime assommée lutte | tuée | tuée | tuée | `A_knocked_out_victim_does_not_struggle_and_dies_by_the_usual_count_of_blows`, `A_victim_that_comes_to_during_the_execution_starts_struggling_with_the_ground_already_lost` (+3) |
| M19 | la pression de l'attaquant est appliquée avant de lire celle du défenseur (avantage d'ordre) | tuée | tuée | tuée | `A_simultaneous_last_press_gives_no_advantage_to_whoever_is_updated_first` (+1) |
| M20 | le joueur attaquant a un bonus caché | tuée | tuée | tuée | `A_simultaneous_last_press_gives_no_advantage_to_whoever_is_updated_first`, `A_tie_ends_when_one_side_stops` (+11) |
| M21 | l'arme ne pèse pas sur les pressions de l'attaquant | tuée | tuée | tuée | `The_weapon_weighs_on_the_attacker_s_presses` (+1) |
| M22 | le coefficient de position du défenseur est ignoré | tuée | tuée | tuée | `A_lateral_attack_is_easier_to_escape_than_a_lateral_hold_and_a_hold_than_a_mount`, `A_simultaneous_last_press_gives_no_advantage_to_whoever_is_updated_first` (+11) |
| M23 | la résistance de l'attaquant est ignorée | tuée | tuée | tuée | `Strength_and_resistance_weigh_on_both_sides` (+1) |
| M24 | la fatigue ne pèse pas sur les pressions | tuée | tuée | tuée | `Getting_up_can_tire_when_the_setting_says_so`, `Presses_tire_and_a_tired_press_weighs_less` (+1) |
| M25 | l'endurance ne revient jamais | non compilée | non compilée | tuée | `Endurance_comes_back_with_rest_and_the_endurance_value_slows_fatigue` |
| M26 | une IA épuisée ne lâche jamais prise | non compilée | non compilée | tuée | `A_spent_AI_that_is_not_winning_lets_go_by_itself_and_rests_before_trying_again` |
| M27 | une IA épuisée lâche prise même quand elle gagne | **survivante** | tuée | tuée | `A_spent_AI_that_is_winning_does_not_let_go` |
| M28 | un chronomètre termine la lutte (l'attaquant gagne après 5 s) | tuée | tuée | tuée | `A_tie_ends_when_one_side_stops`, `Equal_efforts_are_a_lasting_tie_that_no_clock_ends` (+2) |
| M29 | le défenseur libéré est debout aussitôt | tuée | tuée | tuée | `A_freed_defender_does_not_wait_the_delay_of_a_fall_again`, `A_pushed_attacker_cannot_engage_again_before_the_stagger_and_the_retry_delay` (+5) |
| M30 | l'attaquant repoussé ne chancelle pas | tuée | tuée | tuée | `The_defender_s_win_pushes_the_attacker_away_and_leaves_the_defender_on_the_floor` (+1) |
| M31 | l'attaquant repoussé peut réengager aussitôt | tuée | tuée | tuée | `A_pushed_attacker_cannot_engage_again_before_the_stagger_and_the_retry_delay` |
| M32 | l'attaquant n'est pas repoussé | tuée | tuée | tuée | `The_defender_s_win_pushes_the_attacker_away_and_leaves_the_defender_on_the_floor`, `The_push_does_not_go_through_a_wall` (+1) |
| M33 | la lutte commence avant que l'attaquant soit en position | tuée | tuée | tuée | `A_wounded_victim_does_not_struggle`, `Each_press_of_the_attacker_shows_as_a_blow_that_does_not_hurt` (+3) |
| M34 | les coups portés pendant l'inconscience ne comptent pas comme terrain gagné | tuée | tuée | tuée | `A_victim_that_comes_to_during_the_execution_starts_struggling_with_the_ground_already_lost` (+1) |
| M35 | les exécutions contestées frappent encore toutes seules | tuée | tuée | tuée | `Settings_that_are_switched_off_change_nothing`, `A_conscious_victim_is_not_finished_off_without_a_struggle` (+32) |
| M36 | le délai avant de réengager n'est pas vérifié | tuée | tuée | tuée | `A_pushed_attacker_cannot_engage_again_before_the_stagger_and_the_retry_delay`, `A_spent_AI_that_is_not_winning_lets_go_by_itself_and_rests_before_trying_again` (+1) |
| M37 | gagner la lutte ne porte pas le coup final | tuée | tuée | tuée | `A_spent_AI_that_is_winning_does_not_let_go`, `A_tie_ends_when_one_side_stops` (+3) |
| M38 | la touche de lutte attaque et interagit aussi (tampons d'entrée conservés) | tuée | tuée | tuée | `Mashing_on_after_getting_up_does_not_attack_at_once_but_a_later_press_does`, `The_press_that_completes_the_effort_does_not_also_finish_off_a_neighbour_or_swing` |
| M39 | pas de fenêtre d'avalement après l'effort | tuée | tuée | tuée | `Mashing_on_after_getting_up_does_not_attack_at_once_but_a_later_press_does` |
| M40 | le bouton d'attaque presse aussi pour le défenseur | tuée | tuée | tuée | `The_attack_button_also_presses_for_the_attacking_player_and_only_for_it` |
| M41 | le joueur attaquant ne peut pas lâcher prise | tuée | tuée | tuée | `After_letting_go_the_player_can_engage_again_after_the_retry_delay`, `The_attacking_player_lets_go_with_the_throw_button_and_keeps_its_weapon` |
| M42 | se déplacer lâche prise avant même le relâchement des touches | tuée | tuée | tuée | `Letting_go_by_moving_needs_the_keys_released_first` |
| M43 | les règles existent même quand les réglages sont désactivés | tuée | tuée | tuée | `A_ground_file_switched_off_creates_no_rules` |
| M44 | se relever consomme de l'endurance même quand le réglage dit non | **survivante** | tuée | tuée | `Getting_up_does_not_tire_unless_the_setting_says_so` |
| M45 | la position préférée est ignorée | tuée | tuée | tuée | `A_preferred_position_picks_among_the_weapon_s_executions` (+1) |
| M46 | une victime libérée par un tiers se relève toute seule | **survivante** | tuée | tuée | `A_victim_caught_while_getting_up_and_freed_by_a_third_party_gets_up_by_effort_again` |
| M47 | un personnage blessé reste sous la règle d'effort | **survivante** | sans objet | sans objet | clause redondante retirée du code après la 1re passe (mutant équivalent) |
| M48 | les préréglages de `ground.json` ne sont pas fusionnés sur les réglages | tuée | tuée | tuée | `A_wrong_ground_file_is_an_error`, `Each_preset_is_the_trial_values_with_its_own_changes` |
| M49 | un `getUp.presses` incorrect n'est pas signalé | tuée | tuée | tuée | `A_wrong_ground_file_is_an_error` (+1) |
| M50 | l'irrégularité de l'IA est tirée du générateur du monde (décale les tirages du jeu) | tuée | tuée | tuée | `The_irregular_presses_of_the_AI_do_not_shift_the_world_s_random_draws` |
| M51 | une lutte continue après que l'attaquant a perdu sa prise | — | tuée | tuée | `A_direct_shot_on_the_victim_kills_it_in_the_middle_of_a_struggle`, `A_third_party_that_hits_the_attacker_ends_the_struggle_and_frees_the_victim` (+8) |
| M52 | une lutte continue quand la victime ne peut plus contester | — | **survivante** | tuée | `The_struggle_switched_off_in_play_ends_the_one_in_progress_and_the_usual_blows_resume` |
| M53 | une IA qui a lâché prise revient aussitôt (pas de repos) | — | tuée | tuée | `A_spent_AI_that_is_not_winning_lets_go_by_itself_and_rests_before_trying_again` |
| M54 | l'effort crédité après un dégagement est ignoré | — | tuée | tuée | `The_effort_credited_after_an_escape_is_a_setting` |
| M55 | la valeur d'endurance d'un personnage ne ralentit pas sa fatigue | — | tuée | tuée | `Endurance_comes_back_with_rest_and_the_endurance_value_slows_fatigue` |
| M56 | le départ de jauge de la position est ignoré | — | tuée | tuée | `Equal_efforts_are_a_lasting_tie_that_no_clock_ends`, `Presses_tire_and_a_tired_press_weighs_less` (+5) |
| M57 | le bouton d'attaque ne presse pas pour le joueur attaquant | — | tuée | tuée | `The_attack_button_also_presses_for_the_attacking_player_and_only_for_it` |
| M58 | toute attaque compte comme latérale | — | tuée | tuée | `A_lateral_attack_is_easier_to_escape_than_a_lateral_hold_and_a_hold_than_a_mount`, `A_preferred_position_picks_among_the_weapon_s_executions` (+4) |
| M59 | une victime assommée se réveille dès qu'on l'attaque | — | tuée | tuée | `A_knocked_out_victim_does_not_struggle_and_dies_by_the_usual_count_of_blows`, `A_victim_that_comes_to_during_the_execution_starts_struggling_with_the_ground_already_lost` (+3) |
| M60 | la force de l'auteur du coup ne compte pas pour le seuil d'assommement | — | tuée | tuée | `A_punch_only_knocks_out_above_the_force_threshold`, `A_punch_knocks_out_only_above_the_force_threshold` (+1) |
| M61 | une pression contestée ne se voit pas comme un coup | — | tuée | tuée | `Each_press_of_the_attacker_shows_as_a_blow_that_does_not_hurt` (+1) |
| M62 | le repos rend l'endurance au même rythme à tous | — | tuée | tuée | `Endurance_comes_back_with_rest_and_the_endurance_value_slows_fatigue` |
| M63 | les règles désactivées en cours de partie laissent les personnages à terre sous l'effort | — | **survivante** | tuée | `Rules_switched_off_in_play_give_the_automatic_get_up_back` |
| M64 | la victime libérée attend de nouveau le délai de chute avant que ses pressions comptent | — | **survivante** | tuée | `A_freed_defender_does_not_wait_the_delay_of_a_fall_again` |

## 8. Limites

- **Valeurs d'essai.** Aucun chiffre du fichier n'est un équilibrage. Les mesures utilisent des pressions régulièrement espacées, ce qu'aucune main ne fait ; elles classent des réglages, elles ne prédisent pas le ressenti. Avec des pressions régulières et le délai de 0,25 s, de petits effets de phase apparaissent (avec `trois-pressions`, se relever à 5/s prend 0,05 s de plus qu'à 4/s).
- **Pas d'essai sur un vrai Mac.** La CI compile et teste sur macOS ; le jeu n'y est lancé qu'à titre indicatif. Le ressenti (touches, cadence tenable, lisibilité) reste à juger par le porteur (§ 10).
- **Formes absentes.** Pas de coup de pied, de balayage ni de maintien latéral humain dans le jeu : le piétinement tient lieu de coups de pied latéraux, la morsure du chien de maintien latéral (hypothèse). Le contondant direct non mortel n'existe que par la matraque d'essai du pack.
- **Présentation en placeholders.** Animations d'exécution existantes rejouées à chaque pression ; pas d'animation de lutte, de repoussement ni de réveil. Sons existants réutilisés.
- **IA simple.** Elle presse à sa cadence, lâche prise épuisée, récupère et recommence. Elle ne choisit pas sa position (tirage au sort du jeu livré), ne décide pas de lâcher pour fuir un tiers, ne ramasse pas d'arme.
- **Couteau et brute.** Aux valeurs d'essai, ils ne se repoussent pas (§ 5.2).
- **Joueur passif.** Un joueur qui se dégage sans jamais riposter retombe sous le coup de poing suivant : la boucle chute / lutte / relèvement peut durer (§ 5.7). C'est fidèle aux règles, peut-être pas souhaitable.
- **Touches.** Remappage par le fichier de réglages seulement (comme pour toutes les actions du jeu). Les appuis sont lus une fois par image affichée : à très faible cadence d'images (une dizaine par seconde), deux appuis dans la même image n'en feraient qu'un.
- **Fumée du pack en CI.** Le workflow n'est pas modifié : les scènes du pack sont jouées par les tests (`Its_scenes_play_with_and_without_the_rules`) et ont été lancées à la main en mode sans écran, mais la CI ne lance pas le jeu réel sur elles.
- **Branches indépendantes.** Comme demandé, cette branche ne contient pas ACTION-02/E0. Les deux prototypes touchent les mêmes fichiers d'accueil (`ContentLoader`, `ContentDatabase`, `ContentValidator`, `DefinitionSet`, `GameWorld`, `Events`, `GameHost`, `PlayScreen`, `Program`) : les réunir demandera une résolution de conflits textuels, sans conflit de conception (deux systèmes opt-in distincts).

## 9. Arbitrages restant au porteur

| # | Question | Options exposées | État dans le prototype |
|---|---|---|---|
| 1 | Le coup de poing assomme-t-il ? | conscient ; assommé court (`poing-assomme`) ; seuil force / résistance | conscient, seuil à 1,5 que personne n'atteint |
| 2 | Contondant direct (batte, tuyau, poings de brute) | rester mortel comme livré ; devenir non mortel et assommer ; créer une arme dédiée non létale | **létalité livrée inchangée** ; matraque d'essai dans le pack seulement |
| 3 | Combien de pressions pour se relever, quel délai, remise à zéro sur nouvelle chute | 3 / 5 / 8 ; délai 0,25 s ; `resetOnHit` | 5, 0,25 s, remise à zéro |
| 4 | Plafond de cadence et sort d'une pression trop rapprochée | 10/s retenue ; 10/s perdue ; 6/s ; aucun | 10/s, retenue |
| 5 | Touches | Espace + clic gauche partagées avec garde ; touche dédiée | partagées avec garde |
| 6 | Positions et coefficients ; le piétinement vaut-il « coups de pied latéraux » ; la morsure est-elle un maintien latéral | tables `positions` et `animationPositions` ; `positions-egales` | trois positions, ordre latéral < maintien < califourchon |
| 7 | Le joueur à mains nues choisit-il sa position ? | tirage au sort (livré) ; choix du joueur | tirage au sort ; la touche B n'est qu'une aide d'essai |
| 8 | Fatigue | aucune ; essai ; forte et appliquée au relèvement | essai, lutte seulement |
| 9 | Fin d'une égalité | IA qui lâche prise épuisée ; abandon du joueur par lancer, par déplacement, ou impossible | IA lâche sous 15 % d'endurance sans gagner ; joueur : bouton lancer |
| 10 | Armes imparables | accepter (couteau, brute) ; baisser `weaponForce` ; relever les coefficients du défenseur | couteau 3, brute 1,5 × 2,5 : imparables |
| 11 | Cadence et réaction de l'IA, par type | `ia-lente` 2/s, essai 3/s, `ia-rapide` 5/s ; chien 4/s | 3/s, réaction 0,3 s |
| 12 | Réveil pendant une exécution | terrain déjà perdu proportionnel aux coups portés ; départ normal | proportionnel |
| 13 | Blessé et tir à bout portant | ne luttent pas / non contesté (mandat) ; réglages `woundedStruggle`, `contestShots` | conformes au mandat |
| 14 | Boucle du joueur passif (§ 5.7) | accepter ; délai de grâce après dégagement ; crédit d'effort après dégagement (`creditAfterEscape`) | aucun délai, crédit 0 |
| 15 | Présentation | garder les placeholders ; commander des animations de lutte | placeholders |
| 16 | Suite | activer dans ACTION (ajouter un `ground.json` au profil) ; poursuivre l'essai ; abandonner | rien d'activé hors du pack |

## 10. Protocole manuel macOS

Prérequis : SDK .NET 10, dépôt sur la branche `claude/action-03-e0`.

```bash
git fetch origin claude/action-03-e0
```

```bash
git checkout claude/action-03-e0
```

```bash
dotnet build TopDown.slnx -c Release
```

Lancer le banc d'essai :

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --mods tools/Prototypes --mod action03 --level a03_banc
```

Touches propres à l'essai (actives seulement avec le pack ; le bandeau du haut rappelle l'état) :

| Touche | Effet |
|---|---|
| `Espace` ou clic gauche | presser : se relever, repousser, achever |
| clic droit | lâcher prise (joueur attaquant) |
| `G` | règles du prototype ↔ règles de base, sur la même scène (la scène recommence) |
| `N` | préréglage suivant (la scène recommence) |
| `B` | position préférée pour les exécutions : libre → latérale → à califourchon |
| `K` | chute d'essai du joueur, comme un objet lancé (conscient) |
| `L` | chute d'essai du joueur, comme une porte (assommé) |
| `R` | recommencer |

Étapes — pour chacune, noter le ressenti et comparer avec `G` (règles de base) :

1. **Objet lancé (joueur attaquant).** `a03_banc` : ramasser la batte (clic droit), la lancer sur une cible (clic droit). Attendu : la cible tombe **consciente** (pastilles d'effort au-dessus d'elle), se relève seule par ses pressions en 2 s environ. Refaire avec le pistolet vide.
2. **Coup direct contondant.** Ramasser la matraque d'essai, frapper une cible (clic gauche). Attendu : cible **assommée** 2,5 s (barre au-dessus d'elle), puis consciente, puis elle se relève par l'effort. Vérifier que la batte et le tuyau en coup direct tuent toujours.
3. **Coup de poing.** Sans arme, frapper une cible : elle tombe consciente. Avec `N` jusqu'à `poing-assomme` : elle tombe assommée 1,2 s.
4. **Achever une cible assommée / consciente.** Matraque puis `Espace` près du corps pendant qu'il est assommé : exécution habituelle, sans lutte. Attendre son réveil et recommencer : la jauge apparaît, il faut presser plus vite que la cible.
5. **Coups de pied latéraux et califourchon (joueur attaquant).** `--level a03_duel`. `B` sur « latéral » : coup de poing, puis `Espace` → piétinement, lutte latérale. `B` sur « à califourchon » → lutte à califourchon. Comparer la difficulté ; essayer de lâcher prise (clic droit) ; ne rien presser et constater que la cible se libère.
6. **Porte.** `--level a03_porte` : courir dans la porte en bois (voyou derrière), puis dans la porte en métal (garde). Attendu : assommés 2,6 s et 3 s. Les achever pendant l'inconscience, ou attendre le réveil.
7. **Réveil pendant une exécution (joueur attaquant).** Même scène, sans arme : claquer la porte sur le voyou, compter une seconde, puis `Espace` près du corps et ne plus rien presser. Attendu : un ou deux coups tombent seuls (victime assommée, comme dans le jeu livré), puis elle se réveille (2,6 s après la porte) : la jauge apparaît **déjà très avancée** et plus rien ne tombe tout seul — presser pour finir, ou la laisser se dégager. Engagée plus tôt, l'exécution se termine avant le réveil. Avec `--ground-preset reveil-rapide` (0,8 s), le réveil vient presque toujours en cours d'exécution.
8. **Joueur défenseur, IA attaquante.** `--level a03_agresseur` : laisser venir le voyou. Attendu : coup de poing, chute consciente, il achève, la jauge apparaît. Ne rien faire : mort en 2 s environ. Recommencer en pressant : se dégager, puis se relever (cinq pressions) avant qu'il ne revienne. Essayer `B` pour imposer la position à l'IA, et les préréglages `ia-lente`, `ia-rapide`, `fatigue-forte`, `sans-fatigue`, `plafond-6`, `pressions-perdues`.
9. **Joueur assommé puis attaqué (réveil du joueur).** Même scène : `L` quand le voyou est tout proche. Attendu : bandeau « ASSOMMÉ », les pressions ne comptent pas. Avec les valeurs d'essai (2,6 s), le voyou a en général le temps d'achever : mort sans lutte, c'est la règle « un personnage inconscient ne lutte pas ». Avec `--ground-preset reveil-rapide` (0,8 s), le joueur se réveille pendant l'exécution : la jauge apparaît déjà avancée et il peut encore se dégager.
10. **Tiers et tir direct.** `--level a03_groupe` : deux voyous. (a) Se laisser tomber : un seul voyou tient le joueur, l'autre attend. (b) Faire tomber un voyou d'un coup de poing et commencer à l'achever : le second frappe le joueur — la lutte s'arrête, la victime est libérée, le joueur est à terre. (c) Prendre le pistolet, faire tomber un voyou (coup de poing ou pistolet lancé) et lui tirer dessus au sol : il meurt comme dans le jeu livré. L'achever au pistolet chargé (`Espace`) : tir à bout portant, **sans lutte**.
11. **Chien.** `--level a03_chien` : `K` quand le chien approche (son bond tue un joueur debout). Attendu : morsure sur joueur à terre = « maintien latéral ».
12. **Conflits de touche.** `a03_banc` : faire tomber une cible d'un coup de poing, se placer contre elle, `K`, puis marteler `Espace` pour se relever. Attendu : le joueur à peine debout n'exécute pas la cible dans la foulée ; un appui franchement postérieur (0,2 s) l'exécute. Refaire en martelant le clic gauche : pas de coup de poing parasite à la fin de l'effort.
13. **Non-régression.** Lancer le jeu sans le pack, dans chaque profil : rien de l'essai ne doit apparaître (pas de bandeau, touches `G`, `N`, `B`, `K`, `L` sans effet, relèvement automatique).

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --level warehouse
```

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile noct
```

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile signal
```

Lancement direct : `--ground on|off`, `--ground-preset <nom>`, `--ground-prefer lateral|mounted`. Sans clavier : `--autopilot` (le jeu joue seul et presse à `--mash <n>` par seconde, 7 par défaut) ou `--passive` (le joueur reste immobile et ne presse qu'à terre).

À noter pendant l'essai : la cadence tenable sur le clavier et le trackpad utilisés ; si cinq pressions paraissent trop ou trop peu ; si Espace et clic gauche se gênent avec exécuter / attaquer ; si la jauge se lit en combat ; si la différence latéral / califourchon se sent ; si l'IA paraît trop lente ou trop rapide ; si l'inconscience (2,5 à 3 s) paraît longue.

---

## 11. Reproduire les mesures, inventaire du diff

Mesures (les sondes ne font rien sans `PAIN_PROBE_OUT`) :

```bash
PAIN_PROBE_OUT=/tmp/a03 PAIN_PROBE_TAG=action03 dotnet test tests/TopDown.Tests -c Release --filter "FullyQualifiedName~Action03Probes"
```

Tests du prototype seuls :

```bash
dotnet test tests/TopDown.Tests -c Release --filter "FullyQualifiedName~Action03"
```

Régénérer les scènes :

```bash
python3 tools/Prototypes/action03/tools/make_scenes.py
```

### Inventaire du diff (par rapport à `main` `bdfffd0`)

| Fichier | Nature |
|---|---|
| `src/TopDown.Core/Ground/GroundSettings.cs`, `GroundState.cs`, `GroundSystem.cs` | nouveau : réglages, état par personnage, règles (causes, effort, lutte, fatigue, pressions de l'IA) |
| `src/TopDown.Core/World/Actor.cs` | `Ground` (nul par défaut), pas de relèvement automatique **seulement** sous la règle d'effort, `Rise()` |
| `src/TopDown.Core/World/Combat.cs` | quatre accroches conditionnées par `GameWorld.Ground` (cause d'un renversement, délai avant de réengager, position préférée, coups non automatiques sur une victime consciente) et deux fonctions que seules les règles appellent (coup paré, coup final) |
| `src/TopDown.Core/World/GameWorld.cs`, `Events.cs`, `PlayerCommands.cs`, `Definitions/DefinitionSet.cs` | propriété `Ground` (nulle sans réglages), mise à jour dans `Step`, événements du sol, commande `StrugglePressed` |
| `src/TopDown.Content/ContentLoader.cs`, `ContentDatabase.cs`, `ContentValidator.cs` | lecture et validation du fichier facultatif `ground.json` et de ses préréglages |
| `src/TopDown.Desktop/Input/InputBindings.cs` | action `Struggle` (Espace, clic gauche) |
| `src/TopDown.Desktop/Ui/GroundHud.cs`, `Ui/Hud.cs`, `Graphics/WorldRenderer.cs` | affichage : états, pastilles, jauge, bandeau |
| `src/TopDown.Desktop/Screens/PlayScreen.cs`, `Screens/Autopilot.cs`, `GameHost.cs`, `Program.cs` | touches et options de l'essai, sons et effets des événements, pilote automatique qui presse |
| `tools/Prototypes/action03/` | pack d'essai : réglages, préréglages, matraque d'essai, six scènes, textes, générateur |
| `tests/TopDown.Tests/Action03GroundTests.cs`, `Action03PackTests.cs`, `Action03Support.cs`, `Probes/Action03Probes.cs` | tests et sondes |
| `docs/review/action-03/` | ce rapport, mesures, images |

Aucun fichier sous `Content/` ou `Mods/`, aucun test existant, aucun instantané de la garde thermique, aucun fichier de LEVEL-04, d'IA-02 ou d'ACTION-02 n'est modifié.
