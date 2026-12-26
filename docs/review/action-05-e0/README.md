# ACTION-05/E0 — Étude des styles de combat rapproché

Mandat : [mengpo1/pain#37](https://github.com/mengpo1/pain/issues/37) (étude de nuit, aucun nouveau gameplay autorisé).
Branche documentaire : `claude/project-thread-8mj46x`, partie de `main` au SHA de référence **`bdfffd0593d6b52e19259ca2750d394ad36bf53e`**. Ce SHA a été vérifié : c'est bien la tête de `main` au moment de l'étude (fusion de la PR #24, IA-02A). **Aucune divergence.**
Statut : **rapport seul.** Aucune ligne du moteur, des profils, des packs, des tests, des assets ni de la garde thermique n'est modifiée. Aucune fusion demandée.

Références examinées, sans les modifier :

| Référence | Branche | SHA lu | Rôle pour l'étude |
|---|---|---|---|
| `main` | `main` | `bdfffd0` | moteur livré : attaque, armes, exécutions, IA, animations, sons |
| ACTION-03/E1 (PR #33) | `claude/project-thread-rw8br4` | `541b066` | lutte au sol, contre-attaques (à genoux, projection, jambe, second, poussée), duos |
| ACTION-03/E2 (PR #38, mandat #35) | `claude/project-thread-2wsw8p` | `f86e804` | double immobilisation retirée, coup bas sonore, retournement à califourchon, `CuePicker` |
| ACTION-04/E0 (PR #39, mandat #36) | `claude/project-thread-b20h7k` | `89536d3` | étude de difficulté : modèle en quatre couches dont la couche 2 est « le style » |

Convention de lecture, reprise de l'étude #39 :

- **[V]** observation vérifiée dans le code ou les données au SHA indiqué (fichier et ligne donnés, `main` sauf mention) ;
- **[M]** mesure reprise d'un rapport précédent, non refaite ici ;
- **[C]** valeur calculée ici à partir de données [V] (formule donnée) ;
- **[H]** hypothèse, estimation ou proposition, non vérifiée par une mesure.

Avertissement de cadrage : les styles décrits ici sont des **choix de jeu inspirés** de la boxe, du MMA et du kung-fu. Ils ne prétendent pas reproduire l'efficacité réelle de ces disciplines, ni leur technique. Aucun nom, mouvement signature, personnage, animation ou son d'un jeu existant n'est repris ou proposé.

---

## 0. En bref

- **Le moteur n'a aujourd'hui qu'un seul coup par arme [V].** Une arme de mêlée est un **arc** (portée, angle) résolu **une fois** après `hitDelay`, avec une cadence (`fireRate`), un effet (`knockdown`, `stunDuration`, `knockback`) et des sons. Il n'existe ni enchaînement, ni garde, ni esquive, ni prise debout, ni notion de style. Les poings livrés renversent sans tuer (`damage` 0, `knockdown` vrai) ; toutes les autres armes de mêlée tuent en un coup (`damage` 100).
- **Mais plusieurs briques réutilisables existent déjà [V]** : tampon d'entrée de 0,15 s, alternance d'animation « un coup sur deux » (`attack.{famille}.alt`), poses choisies par **clés avec repli**, temps d'animation calé sur l'impact, achèvements multi-coups pilotés par pressions, renversement → **système au sol** (E0/E1/E2) avec causes configurables (`melee:unarmed`…), contre-attaques, retournement, sons par **identifiants logiques** et tirage sans répétition (`CuePicker`, E2), simulation à pas fixe de 1/120 s.
- **Architecture recommandée [H]** : un fichier optionnel **`styles.json` dans le seul pack ACTION**, sur le modèle de `ground.json` et `fairness.json` (sans le fichier, aucune ligne du système ne s'exécute). Trois notions : la **technique** (un coup ou une prise, décrit en phases mise en route / actif / récupération, avec une zone, un effet, des fenêtres d'enchaînement et des identifiants de pose et de son), l'**enchaînement** (court, borné, avec une fenêtre de riposte garantie à la fin), et le **style** (un jeu de techniques, de règles d'enchaînement, de coefficients et de préférences d'IA). Le joueur et l'IA produisent les **mêmes intentions** ; seule leur source diffère, comme au sol.
- **Rien de tout cela n'exige de nouvel état d'acteur pour un premier prototype [H]** : l'état `Attacking` porterait la technique en cours et sa phase. Les prises réutiliseraient les états et positions du sol (projection E1, califourchon E2) plutôt que d'en créer.
- **Cohérence avec l'étude de difficulté (#39)** : accord sur l'ordre « individuel → style → difficulté → avantage joueur » et sur le gel ×1 de la réaction, de la précision et de la visée. **Une nuance à arbitrer (A12)** : un style n'est pas seulement un jeu de coefficients ; il apporte aussi un **répertoire de techniques**, qui n'est pas multipliable. Je propose que seule la partie « coefficients » d'un style entre dans la couche 2, et que la difficulté ne puisse pas retirer de techniques sans arbitrage.
- **Points qui touchent des mécaniques écartées** (aucun n'est tranché ici) : une **parade** à fenêtre de temps ressemble à un QTE de timing ; une **esquive** avec invulnérabilité serait une immunité ; un ralenti à l'impact serait un ralenti. Le rapport propose pour chacun une variante qui les évite (esquive par seul déplacement, garde tenue sans fenêtre) et laisse le reste à l'arbitrage du porteur.
- **Interface** : trois familles comparées (contextuelle à un bouton, commandes dédiées, hybride bouton + modificateur), sans décision (§ 9). Les conflits avec ramassage/lancer (clic droit), achèvement (Espace) et lutte (Espace/clic gauche) sont recensés.
- **Découpage proposé [H]** : six lots, du socle sans effet (identité pas à pas avec les poings actuels) à la boxe, la garde, les prises MMA, l'IA, puis le kung-fu en comparaison (§ 12).
- **Arbitrages au porteur** : 14 points, § 14.

---

## 1. Ce que le moteur sait faire aujourd'hui

### 1.1 L'attaque de mêlée, de l'entrée au coup [V]

| Étape | Où | Ce qui se passe |
|---|---|---|
| Entrée | `PlayScreen.cs:186` ; `PlayerCommands.cs` | un appui sur `Attack` (clic gauche, `InputBindings.cs:75`) met `AttackPressed` pour un pas de simulation |
| Tampon | `GameWorld.cs:146-148`, `game.json` `combat.inputBuffer` = 0,15 | un appui trop tôt est gardé 0,15 s ; un seul appui en attente par action (attaque, ramassage, interaction) |
| Démarrage | `Combat.cs:56` `TryAttack`, `:201` `TryMelee` ; `Actor.cs:188-199` | refusé si l'acteur ne peut pas agir ou si `AttackCooldown` > 0 ; sinon état `Attacking`, durée `max(attackDuration, hitDelay)`, `AttackCooldown = 1/fireRate`, événement `MeleeSwing`, bruit `noiseRadius` |
| Pendant le coup | `Actor.cs:183` (`CanAct` vrai en `Attacking`) ; `GameWorld.cs:175` | l'attaquant **peut se déplacer et tourner** jusqu'à l'impact : la direction du coup est celle du regard **au moment de l'impact** |
| Impact | `Combat.cs:211-221` (`UpdateMeleeAttacks`), `:226-256` (`ResolveMelee`) | une seule résolution, à `hitDelay` : arc `arcDegrees` (tolérance = rayon de la cible), portée `range + rayon cible`, pas de mur entre les centres ; cibles **debout d'abord**, puis au sol, la plus proche d'abord ; au plus `maxTargets` ; sans cible, casse une tuile destructible devant |
| Effet | `Combat.cs:285-329` (`ApplyHit`) | dégâts × multiplicateur par type ; renversement si `knockdown`, ou si la cible était **étourdie** (`hitOnStunnedKnocksDown`) ; durée minimale 1,2 s ; recul ; **l'arme tombe** au renversement (`dropWeaponOnKnockdown`) ; sinon étourdissement `max(stunDuration, hitStunDuration)` |
| Libre à nouveau | `Actor.cs:297` (`IsFreeToAct`) | dès l'impact résolu, l'acteur peut ramasser, lancer ou commencer un achèvement, même si l'animation continue |

Ce que cela implique pour des styles :

- **Un seul impact par attaque.** Un enchaînement poing-poing-pied est aujourd'hui trois attaques séparées par `1/fireRate`, toutes identiques. L'alternance visuelle existe (`ActorPose.cs:63` : une attaque sur deux essaie `attack.{famille}.alt`), mais elle ne change ni la zone ni l'effet.
- **La zone est un arc, pas une boîte.** C'est adapté à la vue de dessus et peu coûteux. Un coup de pied latéral, un balayage circulaire ou un direct étroit peuvent tous s'exprimer par un arc (angle et portée) ; une boîte orientée n'est pas indispensable pour un premier prototype [H].
- **Pas de phase « active » prolongée.** La zone est testée à un seul instant. Un balayage qui « traverse » plusieurs secondes de rotation n'existe pas ; ce n'est pas nécessaire pour les styles visés [H].
- **L'ordre de mise à jour départage les coups simultanés.** `UpdateMeleeAttacks` parcourt les acteurs dans l'ordre de leur création (`GameWorld.cs:115`, `Combat.cs:213`), et le joueur est créé avant les ennemis (`LevelBuilder.cs:120` puis `:137`). Si deux coups ont leur impact au même pas, le premier résolu étourdit ou renverse l'autre, ce qui **annule** son coup (`Actor.cs:216-228`, `CancelActions`) : le joueur gagne donc l'échange [V par lecture, non mesuré]. Avec des enchaînements rapides, ces égalités deviennent plus fréquentes : c'est un avantage d'ordre de mise à jour, que l'exigence d'E0 interdit au sol (§ 8.3).

### 1.2 Cadences actuelles [V, C]

Valeurs livrées (`Content/Base/weapons/natural.json`, `melee.json`). Temps libre = `1/fireRate − max(attackDuration, hitDelay)` [C].

| Arme | Portée | Arc | `hitDelay` | `attackDuration` | Délai entre coups (1/`fireRate`) | Temps libre | Effet |
|---|---|---|---|---|---|---|---|
| `unarmed` (joueur) | 17 | 100° | 0,04 | 0,15 | 0,222 | 0,072 | 0 dégât, renverse 2,2 s, recul 260 |
| `brute_fists` | 20 | 100° | 0,22 | 0,45 | 0,769 | 0,319 | tue (100), recul 260 |
| `bat` | 36 | 120° | 0,06 | 0,22 | 0,313 | 0,093 | tue |
| `pipe` | 34 | 110° | 0,05 | 0,20 | 0,294 | 0,094 | tue |
| `knife` | 16 | 80° | 0,04 | 0,16 | 0,222 | 0,062 | tue |
| `machete` | 38 | 130° | 0,07 | 0,24 | 0,357 | 0,117 | tue, 2 cibles |

Repères : rayon d'un personnage 10 ; vitesse du joueur 250/s, des ennemis 85 à 195/s ; un voyou armé d'une batte frappe à 36 contre 17 pour les poings. Au corps à corps, l'IA frappe dès que `reactionTime × 0,5` est écoulé, de face (tolérance 0,45 rad) et à portée (`EnemyBrain.cs:492-499`) : **0,125 s** pour un voyou (0,25 × 0,5), 0,16 s pour un garde. Ces temps sont **gelés** (consigne du porteur, étude #39).

### 1.3 Animations et sons [V]

- La simulation choisit **l'état**, le rendu choisit **l'animation** par une liste de clés de la plus précise à la plus générale (`docs/animation.md`, `ActorPose.cs`). Une animation **n'applique jamais un dégât** (test `AnimationTests.Asking_for_poses_never_changes_the_game`).
- Le temps d'une attaque est **compté depuis l'impact** : l'image marquée `"impact"` s'affiche quand la simulation applique le coup, quelle que soit l'arme.
- Familles existantes : `unarmed`, `club`, `blade`, `pistol`, `long`, `heavy`. Le joueur a déjà un sprite `kick` (`player.json`, `sprites.kick`).
- Sons d'arme : `sounds.attack`, `sounds.hit` par identifiant (`sound.swing`, `sound.punch`…). E2 ajoute `CuePicker` (`Presentation/CuePicker.cs` sur #38) : une variante par couche, jamais deux fois la même d'affilée, intervalle minimal, **générateur séparé** qui ne décale pas les tirages du monde.

**Conséquence [H]** : des techniques nommées peuvent recevoir chacune une clé de pose (`attack.boxing.jab`, repli `attack.unarmed.alt`, `attack.unarmed`, `attack`) et un identifiant de son, **sans aucun asset nouveau** au départ : tout retombe sur les poses et sons existants.

### 1.4 Port d'arme, ramassage, lancer, achèvement [V]

- Sans arme, le personnage utilise son arme naturelle (`Combat.cs:50`, `unarmedWeaponId`). Un style « mains nues » doit donc s'appliquer **quand l'arme courante est l'arme naturelle** ; ramasser une arme le suspend (§ 7.4).
- Clic droit : ramasser, échanger (`pickupWhileArmed: swap`) ou lancer (`Combat.cs:416-433`). Espace : achèvement ou interaction (`Combat.cs:704-740`). Ces deux touches sont déjà prises.
- Achèvement : possible sur un ennemi au sol, se relevant ou blessé, pas sur un étourdi (`allowOnStunned: false`, `Combat.cs:780-786`). Pendant un achèvement, le clic gauche porte les coups (`GameWorld.cs:157-166`). Les poings ont 3 coups, `headBash`/`stomp`.

### 1.5 Système au sol E0/E1/E2 [V sur #33/#38]

- Le renversement par un coup appelle `GroundSystem.OnKnockedDown` (#38, `GroundSystem.cs:154`), qui classe la chute par **cause** (`CauseKey`, l. 199 : `melee:unarmed`, puis `melee`, puis `default`, à partir de la méthode et du **type de dégât**). Les poings assomment 1,2 s si le rapport de force le permet (`action03/ground.json`, `causes.melee:unarmed`).
- **Conséquence directe [H]** : un style qui donne à ses techniques des **types de dégât** distincts (`unarmed.kick`, `unarmed.takedown`…) obtient, sans code, des causes de chute distinctes au sol : assommé ou conscient, durée, seuil de force.
- Contre-attaques E1 : `kneel` (à genoux 3 s), `projection` (projeté et assommé 2 s), `leg` (jambe touchée, 10 %, latéral), `second`, `push` ; E2 : coup bas sonore, **retournement** à califourchon opt-in, limite de chaîne (`maxChain`, `chainWindow`). Positions : `lateral`, `lateralHold`, `mounted`.
- Ces états couvrent déjà une bonne part de ce qu'un « MMA » de jeu demande au sol : amenée au sol (≈ projection), position montée (≈ califourchon), frappes au sol (≈ achèvement à coups par pressions), renversement (≈ retournement). Ce qui manque est **debout** : saisir, contrôler (corps à corps rapproché), puis amener au sol.

### 1.6 Déterminisme [V]

- Pas fixe de **1/120 s** (`PlayScreen.cs:23`). Toutes les durées sont en secondes et sont donc arrondies à 8,3 ms.
- Un générateur pour le monde (`_world.Random`, semé par la tentative), un **générateur séparé** pour le sol (#38, `GroundSystem.cs:20, 28`) et un pour les sons (`CuePicker`).
- Le tampon d'entrée et les appuis « pressés » sont consommés par pas, jamais par image (`PlayScreen.cs:143-150`) : une cadence ne dépend pas des FPS.

### 1.7 Ce qui manque [V par absence]

| Besoin d'un style | Présent ? | Remarque |
|---|---|---|
| Plusieurs techniques par arme | non | une arme = un coup |
| Enchaînement à fenêtres | non | seulement la cadence `fireRate` |
| Annulation (coup interrompu par un autre) | non | le coup va au bout ; un coup reçu **étourdit** ou renverse, ce qui l'annule de fait |
| Garde, blocage | non | aucun état, aucune réduction selon l'angle |
| Esquive | non | seule la course (`Run`, endurance) existe |
| Prise debout, corps à corps rapproché | non | les prises n'existent qu'au sol (E0-E2) |
| Projection volontaire | partielle | la projection E1 existe comme **contre-attaque** au sol, pas comme technique debout |
| Coups non létaux gradués | partielle | `damage` 0 + renversement, `stunDuration`, causes au sol ; pas de « santé de garde » ni d'accumulation |
| Style par personnage | non | rien dans `ActorDefinition` |
| IA qui choisit une technique | non | l'IA appuie sur « attaquer » quand elle est à portée et de face |

---

## 2. Ce que les disciplines apportent au jeu

Lecture **ludique**, pas technique. Chaque colonne dit ce qu'un style pourrait apporter de distinct à un combat vu de dessus, où un coup de mêlée armé tue et où une balle tue.

| | Boxe (prototype prioritaire) | MMA (prototype prioritaire) | Kung-fu (comparaison) |
|---|---|---|---|
| Fantasme de jeu | vitesse des poings, déplacement, garde haute, enchaînements courts | « tout terrain » : frappe, saisie, amenée au sol, contrôle au sol | variété, coups de pied longs, balayages, mouvements circulaires |
| Techniques candidates | direct (rapide, court), crochet (arc large), uppercut (lent, étourdit), esquive rotative du buste | coup de pied bas, coup de genou, saisie, amenée au sol (double jambe), frappes au sol | coup de pied sauté ou tournant (longue portée), balayage (renverse), paume (repousse), blocage-riposte |
| Ce qui le distingue en jeu | la **cadence** et les **riposte courtes** ; jamais de pied ni de saisie | la **transition debout → sol**, réutilise E1/E2 | la **portée** et le **contrôle de zone** (arc large, recul) |
| Ce que le moteur a déjà | les poings, le tampon, l'alternance de pose | tout le sol E0-E2, la projection E1, le califourchon E2 | les arcs larges, le recul, le renversement |
| Ce qui manque | techniques multiples, enchaînement, garde | saisie debout, amenée au sol volontaire | techniques longues à mise en route visible, balayage, blocage |
| Risque principal | combos infinis par étourdissement (§ 5) | conflit avec achèvement et lutte (§ 7) ; trop fort contre un seul ennemi | lisibilité (beaucoup d'animations distinctes) ; coût en assets |
| Coût relatif estimé [H] | **faible** | **moyen** (beaucoup de réutilisation) | **élevé** (beaucoup de poses) |

Recommandation d'ordre [H] : **boxe d'abord** (le plus proche de l'existant, valide le socle technique/enchaînement), **MMA ensuite** (valide la passerelle vers le sol), **kung-fu en dernier** comme preuve que le modèle généralise, sans viser l'exhaustivité.

---

## 3. Architecture data-driven proposée

### 3.1 Trois options

| Option | Principe | Pour | Contre |
|---|---|---|---|
| **A. Étendre `WeaponDefinition`** | une arme porte une liste de techniques | réutilise l'existant (arme naturelle = style) | mélange arme et style ; un style ne pourrait pas s'appliquer à plusieurs personnages avec des armes naturelles différentes ; touche une définition partagée par NOCT et SIGNAL |
| **B. Fichier `styles.json` par pack (recommandée)** | styles et techniques décrits à part ; un personnage **adopte** un style ; sans fichier, rien ne change | même schéma que `ground.json` et `fairness.json` (optionnel, fusionné entre packs, préréglages) ; opt-in ACTION seul ; combinable avec la difficulté #39 | code nouveau : résolution des techniques, lecteur d'intentions |
| **C. Un mod par style** | chaque style réécrit `unarmed` | aucun code moteur | une seule technique par style ; aucune combinaison ; touche les profils |

Recommandation **B** [H], pour les mêmes raisons qu'à l'étude #39 : opt-in strict, profils livrés et garde thermique intacts par construction, mods compatibles.

### 3.2 Les trois notions

1. **Technique** (`move`) : une action élémentaire, coup ou prise.
   - **Phases** en secondes : `startup` (mise en route, visible), `active` (instant d'impact, ou court intervalle), `recovery` (récupération). C'est le `hitDelay`/`attackDuration` actuel, nommé et découpé.
   - **Zone** : arc (`range`, `arcDegrees`), avec un décalage optionnel vers l'avant (`step` : la technique avance l'attaquant pendant la mise en route).
   - **Effet sur la cible** (§ 6) : `lethality`, `damageType` (donc la cause au sol), `stun`, `knockdown`, `knockback`, `guardDamage`.
   - **Fenêtre d'enchaînement** : à partir de quel instant de la récupération la technique suivante peut partir (`cancelFrom`), et lesquelles.
   - **Présentation** : `pose` (clé d'animation), `sounds` (identifiants logiques), `telegraph` (marque visuelle facultative).
   - **Restrictions** : `requires` (debout, cible de face, cible étourdie…), `against` par anatomie (comme `ExecutionVariant`).
2. **Enchaînement** (`chain`) : une suite **courte** de techniques, de longueur bornée (§ 5), terminée par une récupération qui **garantit** une fenêtre de riposte à l'adversaire.
3. **Style** (`style`) : un **répertoire** (techniques et enchaînements permis), des **règles** (longueur maximale, dégressivité, garde), des **coefficients** sur les techniques (la couche 2 de #39) et des **préférences d'IA** (§ 10).

Un personnage adopte un style par un champ `style` dans `styles.json` (bloc `actors`, par `id`, comme `ground.json`) : **pas de modification de `ActorDefinition` ni des fichiers `enemies/*.json` livrés** [H]. Le style s'applique quand l'arme courante est l'arme naturelle (§ 7.4).

### 3.3 Intentions : une même entrée pour le joueur et l'IA

Comme au sol (« only where the presses come from differs »), le style ne lit pas des touches mais des **intentions** :

| Intention | Sens | Joueur (selon l'interface, § 9) | IA |
|---|---|---|---|
| `strike` | technique principale | clic gauche | choix de l'IA (§ 10) |
| `alt` | technique secondaire (pied, coup lourd) | modificateur ou touche dédiée | idem |
| `grab` | saisie | contextuelle ou touche dédiée | idem |
| `guard` | garde tenue | touche dédiée tenue | idem |
| `evade` | esquive | touche dédiée ou course + direction | idem |
| direction | avant / arrière / côté par rapport au regard | déplacement relatif au regard | direction voulue |

Le moteur traduit **intention + contexte** (enchaînement en cours, distance, état de la cible) en **technique** par une table du style, la même pour les deux. C'est ce qui permet de tester la symétrie au pas près, comme en E1/E2.

### 3.4 État d'acteur et machine à états

Proposition minimale [H] :

- **Pas de nouvel `ActorState` pour les coups** : `Attacking` porte la technique en cours (`CurrentMove`), sa phase et l'indice dans l'enchaînement. `CurrentAttack` (l'arme) reste renseigné pour ne pas casser le rendu et les sons existants.
- **Garde** : un drapeau ou un sous-état de `Active` (le personnage peut bouger, plus lentement), pas un état d'incapacité.
- **Saisie debout** : c'est la seule vraie nouveauté d'état. Deux pistes, à arbitrer (A7) :
  - **G1** (recommandée pour un premier essai) : pas d'état debout durable ; la saisie est une technique à zone courte dont l'effet est **directement** une amenée au sol (renversement conscient, cause `melee:takedown`) qui donne au saisissant la position `mounted` ou `lateral` du système au sol. Aucun état nouveau, tout le reste est E1/E2.
  - **G2** : un état debout « corps à corps » (clinch) avec sa propre jauge, d'où partent genoux, projection ou séparation. Plus riche, mais c'est une **nouvelle lutte**, avec tous les cas de E1 à refaire (tiers, armes, murs, duo).

### 3.5 Forme de données illustrative [H]

Uniquement pour fixer les idées ; **aucun chiffre n'est une proposition de réglage**, et les valeurs du premier lot seraient celles des poings actuels.

```jsonc
// tools/Prototypes/action05/styles.json (pack ACTION seulement, optionnel)
{
  "enabled": true,
  "moves": {
    "box.jab":   { "startup": 0.04, "active": 0, "recovery": 0.11, "range": 17, "arcDegrees": 60,
                   "effect": { "lethality": "none", "damageType": "unarmed", "stun": 0.12, "knockback": 120 },
                   "cancelFrom": 0.05, "pose": "attack.boxing.jab", "sounds": { "attack": "sfx.swing.light", "hit": "sfx.punch.light" } },
    "box.hook":  { "startup": 0.09, "recovery": 0.18, "range": 18, "arcDegrees": 120,
                   "effect": { "lethality": "knockdown", "damageType": "unarmed", "knockdown": 2.2, "knockback": 260 },
                   "pose": "attack.boxing.hook", "sounds": { "hit": "sfx.punch.heavy" } },
    "mma.takedown": { "startup": 0.20, "recovery": 0.30, "range": 14, "arcDegrees": 50, "requires": ["targetStanding", "targetFacing"],
                   "effect": { "lethality": "knockdown", "damageType": "unarmed.takedown", "ground": { "position": "mounted" } },
                   "pose": "grab.mma.takedown" }
  },
  "styles": {
    "boxing": {
      "map": { "strike": ["box.jab", "box.jab", "box.hook"], "alt": "box.hook" },
      "chain": { "maxLength": 3, "stunDecay": 0.5, "finalRecovery": 0.25 },
      "guard": { "mode": "held", "frontArcDegrees": 120, "moveScale": 0.6 },
      "coefficients": { "recovery": 1.0, "range": 1.0 },
      "ai": { "prefer": { "strike": 3, "alt": 1 }, "chainChance": 0.5 }
    }
  },
  "actors": { "player": { "style": null }, "thug_unarmed": { "style": "boxing" } },
  "presets": { "sans-style": [ { "path": "enabled", "set": false } ] }
}
```

Points de conception [H] :

- les **identifiants** (`box.jab`, `attack.boxing.jab`, `sfx.punch.light`) sont logiques ; un pack ultérieur remplace la pose ou le son sans toucher au style ;
- les techniques sont **fusionnées entre packs par id**, comme les définitions (`DefinitionStore.cs:43`) ;
- le validateur refuse un enchaînement sans fin (`maxLength` absent ou ≤ 0), une fenêtre d'enchaînement plus longue que la récupération, une technique `lethal` hors des règles du § 6, un style qui nomme une technique inconnue.

---

## 4. Transitions et priorité des entrées

### 4.1 Ordre de priorité proposé [H]

Quand plusieurs intentions sont en attente au même pas, l'ordre ci-dessous s'applique, **identique pour le joueur et l'IA** :

1. **Lutte au sol** (appuis d'effort, si le personnage est au sol ou dans une lutte) : inchangé, E0-E2.
2. **Achèvement / interaction** (Espace) : inchangé ; il prime sur un coup, comme aujourd'hui (`GameWorld.cs:177-182` remet le tampon d'attaque à zéro).
3. **Esquive** (si arbitrée) : elle peut annuler la **récupération** d'une technique, jamais sa mise en route.
4. **Garde** : se lève pendant la récupération ; ne s'interrompt pas un coup en mise en route.
5. **Saisie**, puis **technique secondaire**, puis **technique principale**.
6. **Ramassage / lancer** (clic droit) : seulement si libre (`IsFreeToAct`), comme aujourd'hui ; ramasser une arme **met fin** à l'enchaînement.

### 4.2 Tampon

- Garder **le tampon actuel** (0,15 s, `combat.inputBuffer`) et **une seule** intention de style en attente : la dernière remplace la précédente. Pas de file de plusieurs coups (sinon on « programme » un combo, ce qui rend l'interruption illisible).
- Un appui reçu **avant** `cancelFrom` est gardé jusqu'à l'ouverture de la fenêtre s'il reste dans les 0,15 s ; sinon il est perdu. Cela rend la cadence indépendante des FPS (pas fixe) et du rythme exact du joueur.

### 4.3 Transitions

| De | Vers | Condition |
|---|---|---|
| libre | technique | intention + cooldown du style écoulé |
| technique (récupération, après `cancelFrom`) | technique suivante de l'enchaînement | intention en tampon + longueur < `maxLength` |
| technique (récupération) | garde, esquive | si arbitrées |
| technique (n'importe quelle phase) | étourdi, renversé | **coup reçu** : un coup reçu interrompt toujours (règle actuelle) |
| saisie réussie | lutte au sol (position donnée) | G1 ; les règles E1/E2 s'appliquent ensuite |
| dernière technique | libre | après `finalRecovery` : fenêtre de riposte garantie |

---

## 5. Combos courts, riposte, interruption

### 5.1 Le risque, chiffré [C]

Aujourd'hui, un coup qui étourdit puis un coup sur l'étourdi **renverse** (`hitOnStunnedKnocksDown`, `Combat.cs:312`). Un style « jab qui étourdit 0,12 s » avec un délai de 0,11 s entre jabs garderait la cible étourdie indéfiniment : 0,11 < 0,12. Plus généralement, une boucle est infinie dès que :

```
délai entre deux impacts  <  durée d'étourdissement infligée  (et la cible reste à portée)
```

### 5.2 Gardes-fous proposés [H], cumulables

| Garde-fou | Principe | Avantage | Inconvénient |
|---|---|---|---|
| **Longueur maximale** (`maxLength`, 3 par défaut) | après la dernière technique, `finalRecovery` obligatoire | simple, lisible, testable | arbitraire |
| **Dégressivité de l'étourdissement** (`stunDecay`) | chaque coup d'un même enchaînement sur la même cible étourdit × `stunDecay` | la boucle se ferme d'elle-même | moins lisible pour le joueur |
| **Recul croissant** | le dernier coup repousse plus loin que la portée suivante | naturel en vue de dessus | dépend des murs (contre un mur, le recul ne sert plus) |
| **Plafond d'étourdissement** | une cible ne peut pas rester étourdie plus de *x* s sur *y* s | robuste, couvre aussi les duos et l'IA | nouvelle règle globale, touche toutes les armes si mal bornée |
| **Fenêtre de riposte garantie** | `finalRecovery` > temps de réaction de la cible + mise en route de sa technique la plus rapide | assure qu'on peut toujours répondre | dépend de la réaction de l'IA, **gelée** (§ 8.2) |

Recommandation [H] : **longueur maximale + dégressivité** dans le socle, et un **test de non-infinité** obligatoire pour tout style : simulation scriptée d'un attaquant qui presse à la cadence maximale, la cible doit redevenir libre en moins de *n* s, contre un mur compris. C'est l'équivalent de la mesure « 72 retournements en 60 s sans limite » d'E2.

### 5.3 Riposte et interruption

- **Un coup reçu interrompt toujours** une technique en cours (règle actuelle conservée). Donc la riposte existe déjà : frapper l'attaquant pendant sa mise en route ou sa récupération.
- **Les techniques lentes sont punissables** : une mise en route longue (crochet, coup de pied tournant) laisse à l'adversaire le temps de frapper d'abord. C'est la mécanique de lecture la plus simple, sans fenêtre de timing imposée.
- **Pas d'« armure » pendant un coup** (coup qui ne s'interrompt pas) sans arbitrage : ce serait une forme d'immunité. La brute actuelle est déjà `knockdownImmune` ; c'est une propriété du personnage, pas d'une technique.

---

## 6. Létalité : règles explicites

Situation actuelle [V] : poings du joueur **non létaux** (renversent) ; armes de mêlée, brute, morsure, griffes **létales en un coup** ; les achèvements tuent. La létalité n'est jamais implicite : elle vient de `damage` et des multiplicateurs.

Règle proposée [H] : chaque technique déclare `lethality` parmi quatre valeurs, et **aucune technique d'un style à mains nues ne tue debout** sans arbitrage :

| `lethality` | Effet | Exemple |
|---|---|---|
| `none` | étourdit, repousse, entame la garde | direct, paume |
| `knockdown` | renverse conscient ; la cause au sol décide de l'assommement | crochet, balayage, amenée au sol |
| `knockout` | renverse assommé (via la cause, ex. `melee:unarmed.heavy`) | uppercut sur cible étourdie |
| `lethal` | tue | **réservé** : achèvement au sol (existant) ; sinon arbitrage A5 |

Conséquences :

- la mort par style passe **par l'achèvement existant** (au sol, appuis, contre-attaques possibles) : aucune règle létale nouvelle, aucune « exécution debout » ;
- la classification réutilise les **causes au sol** (§ 1.5), donc la gravité est réglable dans `ground.json` sans toucher au style ;
- un style ne change **jamais** la létalité d'une arme ramassée (couteau, batte…) : avec une arme en main, le style est suspendu (§ 7.4).

---

## 7. Conflits et réutilisation d'E1/E2

### 7.1 Ramassage et lancer

Clic droit ramasse ou lance. Si une interface dédiée utilise le clic droit pour la garde ou la saisie, **le ramassage doit déménager** (A9). En contextuel, la saisie ne peut pas partager le clic droit avec le lancer sans ambiguïté quand on tient une arme (on lance) ou qu'une arme est au sol à côté de la cible (on ramasse ?).

### 7.2 Achèvement

Espace achève un ennemi au sol. Une **amenée au sol** (G1) met la cible au sol : le joueur pourrait alors appuyer sur Espace et entrer dans la lutte d'achèvement normale. Proposition [H] : l'amenée au sol **enchaîne directement** sur la lutte d'achèvement dans la position donnée (`mounted`), avec la jauge à son départ habituel, au lieu d'une chute suivie d'un achèvement séparé. C'est exactement ce que fait le retournement E2 (« une nouvelle lutte commence au départ habituel à califourchon »), donc réutilisable.

### 7.3 Lutte au sol

- Les contre-attaques E1 (à genoux, projection, jambe) et E2 (retournement) **ne changent pas** : un style ne les remplace pas.
- Un style pourrait **colorer** les contre-attaques par des préférences (`counters.byStyle`), par exemple un MMA qui préfère le retournement. Ce serait une donnée, pas une règle nouvelle (A10).
- La **double immobilisation reste retirée** : aucun style ne doit la réintroduire.

### 7.4 Port d'arme

- Style actif **seulement** quand l'arme courante est l'arme naturelle. Ramasser une arme suspend le style ; la lâcher (renversement, lancer) le rétablit.
- Option à arbitrer (A8) : un style « kung-fu » pourrait avoir des techniques **avec** certaines armes (bâton). Je recommande de l'écarter du premier essai.

### 7.5 Score

Le mot « combo » désigne déjà le **combo de score** (`score.comboWindow` 3 s, SCORE-01). Pour éviter la confusion, ce rapport parle d'**enchaînement** pour le combat. Proposition [H] : un enchaînement ne crée **pas** de points nouveaux dans le premier essai (renversement 100, achèvement 500 inchangés).

---

## 8. Équilibre, réaction gelée, déterminisme

### 8.1 Face aux armes à feu

Un tir tue ; un pistolet porte bien plus loin que 17 [V]. Un style à mains nues ne doit pas changer cela. Leviers possibles, **à arbitrer** (A6), du plus sûr au plus risqué :

1. **Aucun** : le style n'aide qu'au contact ; l'approche reste affaire de portes, d'objets lancés et de couverture (identité actuelle du jeu).
2. **Désarmement au contact** : une saisie ou un coup sur le bras fait tomber l'arme (l'arme tombe déjà au renversement, `dropWeaponOnKnockdown`). Peu de code, cohérent.
3. **Fermeture de distance** : une technique qui avance (`step`) ou une esquive de déplacement. Sans invulnérabilité, elle ne protège pas d'une balle.
4. **Bouclier humain** : saisir un ennemi et s'en couvrir. **Nouvelle mécanique**, hors du mandat, signalée seulement.

La **variante D** (validée) dézoome sur les tireurs armés en vue directe ; un style ne la touche pas [H]. Point de vigilance : une saisie debout (G2) qui immobiliserait le joueur près d'un tireur doit rester interruptible par un tir, comme la lutte au sol (règle E0 : « tir direct non contesté par mini-jeu de lutte »).

### 8.2 Temps de réaction gelés

Consigne : réaction, précision et visée des ennemis ne changent pas. Conséquences [H] :

- un style **ne modifie pas** `reactionTime`, `aimErrorDegrees`, `turnSpeedDegrees` ; la couche 2 de #39 doit exclure ces trois clés ;
- un style d'IA peut changer **ce que** l'IA fait quand sa réaction est écoulée (quelle technique), pas **quand** ;
- la **fenêtre de riposte garantie** (§ 5.2) doit se calculer avec la réaction actuelle : contre un voyou (0,125 s avant de frapper au contact), une récupération finale de l'ordre de 0,25 s laisse la marge ; contre le joueur, c'est son propre temps de réaction humain [H].

### 8.3 Déterminisme

- Toutes les phases en secondes, ramenées au pas de 1/120 s ; tests au pas près.
- **Générateur séparé** pour les choix de style de l'IA (comme le sol et les sons) : un style ajouté ne décale pas les tirages de l'IA debout. Règle de #39 respectée : sans `styles.json`, ou avec le préréglage `sans-style`, la partie doit être **identique pas à pas** à celle d'aujourd'hui.
- Coups simultanés : aujourd'hui le premier acteur de la liste gagne (§ 1.1). Proposition [H] pour le socle : résoudre les impacts d'un même pas en **deux temps** (collecter toutes les touches, puis les appliquer), pour que deux techniques simultanées se touchent toutes les deux, sans avantage d'ordre (même exigence qu'au sol en E0). Comme cela change aussi les poings actuels, ce n'est activé **qu'avec** `styles.json` ; sinon l'identité pas à pas serait rompue. Décision technique réversible, à mesurer dans le lot E1.

---

## 9. Interface : contextuelle, dédiée ou hybride (sans décision)

| | **I1. Contextuelle** (un bouton) | **I2. Commandes dédiées** | **I3. Hybride** (bouton + modificateur/direction) |
|---|---|---|---|
| Principe | clic gauche ; le contexte choisit (distance, état de la cible, place dans l'enchaînement) | une touche par intention : frapper, pied, saisir, garde, esquive | clic gauche + direction (vers la cible, en reculant) ou + touche tenue |
| Apprentissage | immédiat | plus long | moyen |
| Contrôle du joueur | faible : le jeu décide | total | bon |
| Conflits | aucun nouveau | **clic droit** (ramassage/lancer), **Espace** (achèvement, lutte), **Maj** (course, regard lointain) déjà pris | la direction est aussi le déplacement : risque d'actions involontaires |
| Manette | simple | demande des boutons libres | correct |
| Lisibilité | risque « pourquoi a-t-il fait ça ? » | claire | claire si le modificateur est visible |
| Compatible avec l'IA par intentions | oui | oui | oui |

Variante utile quelle que soit l'option : afficher la **technique choisie** par une pose distincte et un son distinct, pour que le contextuel reste compréhensible. Le choix est à faire par le porteur après essai (A9). Une scène d'essai devrait permettre de **basculer** entre I1 et I3 par une touche, comme le préréglage du sol.

---

## 10. IA : sélection d'un style et d'une technique

- **Attribution** : par `id` dans `styles.json` (`actors`), ou par préréglage. Aucun ennemi livré n'en reçoit hors du pack (A3).
- **Choix de la technique** : une table d'**utilité** par style, lue quand la réaction est écoulée (§ 8.2) : distance, cible debout/étourdie/au sol, place dans l'enchaînement, garde adverse levée ou non. Tirage pondéré sur le **générateur séparé**.
- **Garde et esquive de l'IA** : si elles existent, l'IA les déclenche **sur un signal visible** (mise en route de l'adversaire), jamais sur l'intention cachée du joueur. Délai minimal = sa réaction actuelle, non réduite.
- **Pas de lecture d'entrée** : l'IA ne voit que l'état du monde, comme le joueur.
- **Cohérence avec les duos E1/E2** : un deuxième ennemi stylé peut rejoindre une lutte selon les règles de duo existantes ; aucun « duo de frappe debout » nouveau dans le premier essai.

---

## 11. Lisibilité en vue de dessus

- Hauteur de vue 400 unités (`game.json`, `camera.viewHeight`), personnage de rayon 10, portée des poings 17 : **un coup fait moins d'un dixième de l'écran**. La différence entre deux techniques doit donc passer par :
  - la **forme du mouvement** (bras tendu, arc large, jambe qui balaie : silhouettes très exagérées) ;
  - la **mise en route visible** des techniques lourdes (pose de préparation, comme le `leap.crouch` du bond, qui « prévient le joueur ») ;
  - un **son par technique** (léger, lourd, saisie), tiré par `CuePicker` ;
  - un **recul** et un effet d'impact proportionnés (les tables `hitstop`/`shake`/`punch` existent déjà pour les achèvements).
- Pas de ralenti à l'impact (mécanique écartée). Le `hitstop` actuel des achèvements est de 45 à 100 ms ; l'étendre aux coups de style serait un **arrêt visuel**, à distinguer d'un ralenti de la simulation (A13).
- Marque de garde : un arc frontal discret ; marque d'étourdissement : celle d'aujourd'hui.

---

## 12. Découpage en futurs lots

Chaque lot : branche indépendante, PR brouillon, rapport séparé, opt-in pack ACTION, profils livrés et garde thermique inchangés, CI Linux/Windows/macOS, captures, commandes d'essai macOS, arrêt pour essai du porteur.

| Lot | Contenu | Tests et mesures clés | Dépend de |
|---|---|---|---|
| **E1 — Socle sans effet** | modèle `styles.json`, chargement, fusion, validateur ; résolution par techniques ; intentions joueur/IA ; un style « référence » qui **reproduit exactement** les poings actuels | **identité pas à pas** avec et sans le pack sur toutes les scènes ACTION ; validateur (combos sans fin refusés) ; mutations sur phases, fenêtres, priorité | arbitrages A1, A2 |
| **E2 — Boxe** | 3-4 techniques, enchaînement ≤ 3, dégressivité, fenêtre de riposte ; poses et sons de substitution par identifiants | test de non-infinité (cadence max, contre un mur) ; temps de neutralisation d'un voyou ; symétrie joueur/IA au pas près | E1, A4, A9 |
| **E3 — Garde et esquive** | garde tenue (arc frontal), esquive par déplacement **sans invulnérabilité** | angle de garde ; garde entamée ; esquive contre un coup lent et contre une balle (doit toucher) | E2, A11 |
| **E4 — MMA : saisie et amenée au sol** | saisie G1 → lutte d'achèvement en position `mounted`/`lateral` ; désarmement si arbitré | passerelle vers E1/E2 : tiers, armes, murs, retournement, limite de chaîne ; aucun doublon de mort ou de score | E2, #33/#38 fusionnées ou rebasées, A7, A6 |
| **E5 — IA stylée** | tables d'utilité, générateur séparé, préréglages par ennemi | réaction inchangée (mesure 0,317 s de #32 reproduite) ; variante D intacte ; déterminisme | E2-E4 |
| **E6 — Kung-fu (comparaison)** | 2-3 techniques longues (pied tournant, balayage, paume), sans armes | lisibilité (captures), coût en poses ; comparaison avec boxe/MMA | E2, E5 |

Scènes d'essai proposées : un contre un à mains nues (joueur stylé contre voyou à mains nues), un contre deux, contre un mur, contre un tireur à distance, avec une arme au sol à portée (conflit de ramassage), sur un ennemi au sol (conflit d'achèvement), duel IA contre IA (symétrie).

Dépendance de branche : E4 a besoin du code du sol, aujourd'hui sur des PR non fusionnées (#29 → #33 → #38). Tant qu'elles ne sont pas fusionnées, E4 devrait partir de la tête de #38, comme E2 sol est parti de #33 (décision de méthode pour le porteur ou l'orchestrateur, A14).

---

## 13. Cohérence avec l'étude de difficulté (#39)

| Point de #39 | Position de cette étude |
|---|---|
| Couches « individuel → style → difficulté → avantage joueur » | **accord** |
| « Un style multiplie des valeurs individuelles » | **accord partiel** : la partie **coefficients** d'un style (phases, portée, étourdissement, garde) est bien multiplicative ; le **répertoire** de techniques ne l'est pas. Proposition : la difficulté peut seulement **multiplier** (`scale`) des valeurs de technique ; retirer ou ajouter des techniques serait un `set` explicite, à arbitrer (A12) |
| Réaction, précision, visée ×1 | **accord** : exclues des coefficients de style |
| « Référence » = identité pas à pas | **accord** : même règle pour `sans-style` (§ 8.3) |
| Générateurs séparés | **accord** : un générateur dédié aux choix de style |

---

## 14. Arbitrages au porteur

- **A1. Architecture.** `styles.json` par pack (recommandé), extension des armes, ou mod par style ?
- **A2. Périmètre du socle.** Accepter un premier lot **sans effet visible** (identité exacte avec les poings actuels) avant toute boxe ?
- **A3. Qui a un style.** Le joueur seul, certains ennemis seulement (nouveaux ennemis à mains nues du pack), ou les deux ? Le joueur choisit-il son style (menu, sauvegarde) ou le niveau l'impose-t-il ?
- **A4. Enchaînements.** Longueur maximale (3 ?), dégressivité, plafond d'étourdissement : lesquels retenir ?
- **A5. Létalité.** Confirmer qu'aucune technique à mains nues ne tue debout et que la mort passe par l'achèvement existant.
- **A6. Armes à feu.** Aucun levier, désarmement au contact, fermeture de distance ? (Le bouclier humain est hors mandat.)
- **A7. Saisie debout.** G1 (amenée au sol directe vers les positions E1/E2) ou G2 (clinch debout avec sa propre lutte) ?
- **A8. Styles armés.** Écarter les techniques avec armes du premier essai ?
- **A9. Interface.** Contextuelle, dédiée, hybride ; et où déménager le ramassage/lancer si le clic droit est repris ?
- **A10. Contre-attaques au sol par style.** Laisser E1/E2 identiques pour tous, ou des préférences par style ?
- **A11. Garde, parade, esquive.** Garde tenue sans fenêtre (proposée) ; **parade à fenêtre de temps** (proche d'un QTE de timing, donc écartée sauf validation) ; esquive avec ou **sans** invulnérabilité (sans proposée, l'invulnérabilité étant une immunité) ?
- **A12. Difficulté et répertoire.** La difficulté peut-elle retirer des techniques à l'IA, ou seulement en multiplier les valeurs ?
- **A13. Retour d'impact.** Étendre le `hitstop` des achèvements aux coups de style (arrêt visuel bref), ou rien ?
- **A14. Base de branche du lot MMA.** Partir de la tête de #38 tant que le sol n'est pas fusionné, ou attendre la fusion ?

---

## 15. Vérifications faites pour ce rapport

- SHA de référence `bdfffd0` vérifié contre `origin/main` (identiques) ; branche partie de ce SHA.
- SHA des PR lus via l'API GitHub au moment de l'étude : #33 `541b066`, #38 `f86e804`, #39 `89536d3`.
- Lecture du code et des données cités, aux SHA du tableau d'en-tête ; les numéros de ligne renvoient à ces SHA. Les valeurs [C] du § 1.2 sont calculées à partir des fichiers d'armes livrés.
- Aucun test ajouté ni modifié, aucun fichier hors de `docs/review/action-05-e0/` touché. La CI est lancée sur la PR pour confirmer que le dépôt reste vert sur les trois systèmes.
- Aucun asset, aucun nom de jeu existant ; noct non utilisé.

### Commandes d'essai macOS

Ce lot n'a pas de comportement à essayer. Pour relire le rapport et vérifier que le jeu livré est intact :

```bash
git fetch origin claude/project-thread-8mj46x
git checkout claude/project-thread-8mj46x
git diff --stat bdfffd0593d6b52e19259ca2750d394ad36bf53e   # un seul fichier : docs/review/action-05-e0/README.md
open docs/review/action-05-e0/README.md
dotnet test tests/TopDown.Tests -c Release                    # mêmes résultats que main
dotnet run --project src/TopDown.Desktop -c Release -- --profile action   # jeu livré, inchangé
```

---

## 16. Décisions du porteur (15/12/2026)

Consignées d'après le [commentaire de la PR #40](https://github.com/mengpo1/pain/pull/40#issuecomment-7727946257). Les valeurs numériques restent à mesurer. **Aucun développement avant un mandat distinct, après intégration.** Pas de fusion.

| Arbitrage | Décision |
|---|---|
| A1 Architecture | `styles.json` optionnel par pack |
| A2 Socle | socle neutre, identique au gameplay actuel, avant la boxe |
| A3 Qui a un style | joueur et IA ; le joueur choisit au menu (persistance à cadrer dans le lot) ; ennemis par données |
| A4 Enchaînements | 3 coups au départ ; dégressivité de l'étourdissement et plafond anti-boucle à tester ; valeurs à arbitrer |
| A5 Létalité | techniques humaines à mains nues non létales debout ; mort par l'achèvement existant ; **les exceptions existantes sont préservées** (brute, armes naturelles létales) |
| A6 Armes à feu | expérimenter le désarmement au contact, ni généralisé ni garanti ; étudier avant de choisir |
| A7 Saisie | G1 : amenée au sol directe vers les positions existantes ; clinch debout reporté |
| A8 Styles armés | reportés |
| A9 Interface | hybride ; commandes actuelles conservées (clic droit : ramasser/lancer hors lutte, lâcher/demander le retournement en lutte ; clic gauche/Espace : lutte) |
| A10 Contre-attaques | préférences selon le style, sans réécrire les règles du sol |
| A11 Garde, esquive, parade | garde tenue sans fenêtre ; esquive sans invulnérabilité ; parade à fenêtre temporisée reportée |
| A12 Difficulté | sur les coefficients, pas sur le répertoire |
| A13 Retour d'impact | charte des impacts E3 : accent visuel et local, sans nouveau gel global |
| A14 Base du lot MMA | attendre l'intégration ACTION du combat au sol |

Ordre retenu : socle, boxe, MMA, kung-fu, avec les lots intermédiaires de garde/esquive et d'IA prévus au § 12.
