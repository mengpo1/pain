# ACTION-04/E0 — Étude du système de difficulté

Mandat : [mengpo1/pain#36](https://github.com/mengpo1/pain/issues/36) (étude de nuit, sans activation ni arbitrage définitif).
Branche documentaire : `claude/project-thread-b20h7k`, partie de `main` au SHA de référence **`bdfffd0593d6b52e19259ca2750d394ad36bf53e`**. Ce SHA a été vérifié : c'est bien la tête de `main` au moment de l'étude (fusion de la PR #24, IA-02A). **Aucune divergence.**
Révision R1 (14 décembre 2026, après relecture et arbitrage du porteur sur la PR #39) : correction de la dépendance de la variante D à la vision ennemie (§ 0, § 3, § 4, § 6, § 7, § 9, § 13). Voir [§ 13](#13-révision-r1--portée-effective-et-variante-d).
**Arbitrages D1 à D10 rendus par le porteur le 15 décembre 2026** : consignés au [§ 14](#14-décisions-du-porteur-du-15-décembre-2026), qui prime sur les recommandations et options des sections précédentes. Aucune modification du moteur.
Statut : **rapport seul.** Aucune ligne du moteur, des profils, des packs, des tests ni de la difficulté actuelle n'est modifiée. Aucune fusion demandée.

Références examinées, sans les modifier :

| Référence | Branche | SHA lu | Rôle pour l'étude |
|---|---|---|---|
| `main` | `main` | `bdfffd0` | moteur livré, profils ACTION, NOCT, SIGNAL |
| ACTION-02/E1 + R1 (PR #32) | `claude/project-thread-3lhdjb` | `e66f686` | variante D (dézoom selon les menaces armées), validée |
| ACTION-03/E1 (PR #33) | `claude/project-thread-rw8br4` | `541b066` | lutte accessible, contre-attaques, duos |
| ACTION-03/E2 (PR #38, mandat #35) | `claude/project-thread-2wsw8p` | `f86e804` | double immobilisation retirée, coup bas sonore, retournement |

Convention de lecture, demandée par le mandat :

- **[V]** observation vérifiée dans le code ou les données au SHA indiqué (fichier et ligne donnés) ;
- **[M]** mesure reprise d'un rapport précédent (fichier de mesures cité), non refaite ici ;
- **[H]** hypothèse, estimation ou proposition, non vérifiée par une mesure.

---

## 0. En bref

- **Il n'existe pas de difficulté dans le moteur aujourd'hui [V].** Mais trois mécanismes proches existent déjà et donnent le modèle à suivre :
  1. les **modificateurs** (`Content/Base/modifiers/modifiers.json`), un choix du joueur dans le menu, **sauvegardé** dans `settings.json`, passé à `GameWorld`, qui agit surtout sur le joueur (vitesse, dégâts reçus, dispersion, vitesse d'exécution) et sur la vision ennemie ;
  2. les fichiers **optionnels par pack** `fairness.json` (ACTION-02) et `ground.json` (ACTION-03), fusionnés entre packs, avec des **préréglages nommés** (`presets`) : sans le fichier, aucune ligne du système ne s'exécute ;
  3. les **valeurs par personnage** : `ai` des ennemis (réaction, visée, vitesse de rotation, vision, ouïe) et `actors` de `ground.json` (force, résistance, endurance, cadence et réaction de l'IA au sol).
- **Recommandation [H]** : un fichier optionnel `difficulty.json`, dans le seul pack ACTION, qui décrit des **niveaux de difficulté** comme des jeux de **coefficients appliqués au moment de la résolution** des valeurs (jamais en réécrivant les définitions), en quatre couches séparées : *caractéristiques individuelles* → *coefficients de style* (ACTION-05, #37) → *réglage global de difficulté* → *avantages propres au joueur, explicitement arbitrés*. Le niveau **« Référence »** est l'identité exacte : il doit jouer pas à pas comme le jeu sans le fichier.
- **Gel demandé par le porteur respecté** : réaction, précision et vitesse de visée des ennemis restent **×1 à tous les niveaux** de la matrice proposée (§ 6). La difficulté ne peut donc, pour l'instant, jouer que sur les autres leviers : lutte au sol, relèvement, fatigue, duo, vision/ouïe, alerte, avantages joueur.
- **Exemple du porteur au niveau maximal** (« se dégager d'un adversaire, pas de deux, sauf interruption extérieure ») : **pas faisable en données seules** aujourd'hui [V]. Le validateur refuse `duo.defender ≤ 0` (`ContentValidator.cs:84` sur E2), et une valeur très faible rend le duo seulement *pratiquement* inéchappable. Trois façons de l'obtenir sont décrites (§ 5.8) ; le choix reste au porteur.
- **Dépendance caméra** (corrigée en R1) : la variante D retient un ennemi vivant, hostile, avec une arme à feu chargée, en vue directe depuis le joueur, **à une distance au plus égale à sa portée effective** : `min(portée de l'arme, VisionRange)` plus le rayon du joueur (`ThreatFraming.ReachOf`) [V]. **La portée de vision ennemie entre donc directement dans l'admissibilité d'une menace** : tout coefficient de difficulté ou de modificateur sur la vision change ce que D cadre (exemple : « Shadow », vision du garde 430 → 258, portée admise 268 au lieu de 440) [V par calcul]. Le porteur a arbitré que D suive cette portée effective (§ 4). La marge mesurée sur #32 (le tireur à l'écran 0,13 à 0,32 s avant son tir [M]) est une **mesure de référence** sur les scènes et la configuration de #32, **pas une garantie** : le gel de la réaction ne suffit pas à la conserver quand la portée effective, les trajectoires ou le nombre de menaces changent. Elle doit être remesurée à chaque niveau et avec chaque modificateur pertinent (T6, T6d). Une réaction plus courte qu'environ 0,2 s la réduirait en plus directement [H d'après M] : un argument pour garder le gel.
- **Coût d'intégration estimé [H]** : quatre lots courts (modèle de données et résolution sans effet ; menu et persistance ; leviers du combat au sol ; duo non échappable si arbitré). Détail au § 8.
- **Arbitrages au porteur** : 10 points, § 10 (architecture, niveaux, défaut, duo au maximum, avantages joueur, levée future du gel, relation aux modificateurs et aux styles, score, changement en cours de partie).

---

## 1. Ce que le moteur supporte vraiment

### 1.1 Paramètres de difficulté existants, par couche

| Couche | Où | Ce qu'elle porte | Statut |
|---|---|---|---|
| Caractéristiques individuelles des ennemis | `Content/Base/enemies/*.json`, bloc `ai` ; classe `AiDefinition` (`src/TopDown.Core/Definitions/ActorDefinition.cs:177-219`) | `reactionTime`, `aimErrorDegrees`, `turnSpeedDegrees`, `visionRange`, `visionAngleDegrees`, `closeDetectionRadius`, `hearingMultiplier`, `preferredRangeFactor`, `loseTargetTime`, `searchDuration`, `suspicionDelay`, `alertAlliesRadius`, `leap` | [V] livré |
| Caractéristiques physiques | mêmes fichiers, `ActorDefinition` | `health`, `speed`, `runSpeed`, `hitStunDuration`, `getUpDuration`, `knockdownImmune`… | [V] livré |
| Armes | `Content/Base/weapons/*.json` | `damage` (100 partout : un coup tue), `fireRate`, `spreadDegrees`, `range`, `knockdownDuration` | [V] livré |
| Modificateur de partie | `Content/Base/modifiers/modifiers.json` ; `ModifierDefinition` (`src/TopDown.Core/Definitions/TileDefinition.cs:96-115`) | `moveSpeed`, `damageTaken`, `spread` (joueur), `enemyVision` (ennemis), `executionSpeed` (joueur), `allowFirearms`, `startingWeaponId` | [V] livré, choisi au menu, sauvegardé |
| Lutte au sol, par personnage | `ground.json`, bloc `actors` ; `ActorGroundSettings` (`GroundSettings.cs` sur #33/#38) | `strength`, `resistance`, `endurance`, `pressRate` (IA), `reaction` (IA au sol) | [V] prototype opt-in |
| Lutte au sol, règles | `ground.json` : `getUp`, `struggle`, `positions`, `weaponForce`, `fatigue`, `ai`, `counters`, `duo` | voir § 5 | [V] prototype opt-in |
| Cadrage et engagement | `fairness.json` (ACTION-02) | variante D (validée) ; C : `engagement.prepareTime`… (non retenue) | [V] prototype opt-in |

### 1.2 Où les valeurs « gelées » sont lues [V]

Pour savoir où un futur coefficient s'appliquerait, voici les lectures exactes dans `src/TopDown.Core/Ai/EnemyBrain.cs` au SHA `bdfffd0` :

| Valeur | Lignes | Usage |
|---|---|---|
| `ReactionTime` | 183, 324 (×0,6 à la réapparition), 341, 499 (×0,5 pour frapper au corps à corps) | délai avant la première attaque |
| `AimErrorDegrees` | 568-569 | erreur tirée uniformément à chaque tir |
| `TurnSpeedDegrees` | 641 | vitesse de rotation, donc vitesse de visée |
| `VisionRange` | 105 | déjà multipliée par le modificateur (`× _world.Modifier.EnemyVision`) |

Valeurs livrées [V] : garde `reactionTime` 0,32, `aimErrorDegrees` 3, `turnSpeedDegrees` 420 ; voyou 0,25 et 520. Ce sont les références validées par le porteur. Mesure associée [M] : un tireur entrant dans la ligne de vue tire **0,317 s** après être devenu visible (`docs/review/action-02-e1/README.md`, § 0, sur #32).

### 1.3 Ce qui est déjà asymétrique joueur / IA [V]

Aujourd'hui, les seuls avantages propres au joueur passent par le modificateur choisi :

- `Combat.cs:81` : `spread` multiplie la dispersion **du joueur seulement** ;
- `Combat.cs:290` : `damageTaken` multiplie les dégâts **reçus par le joueur seulement** ;
- `Combat.cs:443` : `allowFirearms` interdit les armes à feu **au joueur seulement** ;
- `Combat.cs:791` : `executionSpeed` accélère les exécutions **du joueur seulement** ;
- `player.json` : `hitStunDuration` 0 (les ennemis : 0,15 par défaut) : le joueur n'est jamais étourdi par un coup.

Le combat au sol, lui, est **symétrique par construction** (`GroundSettings.cs`, commentaire de classe : « The player and the AI follow the same rules: only where the presses come from differs »), mesuré [M] : même durée à l'identique quand le joueur ou le rival défend (`docs/review/action-03-e1/mesures/e1_5_symetrie_e1.txt` : 18,675 s contre 18,675 s). Seule différence de décision : une IA à bout de forces qui ne gagne pas lâche d'elle-même (`GroundSystem.cs:852-866` sur #38), le joueur décide seul.

### 1.4 Sélection, persistance, ligne de commande [V]

- Le modificateur se choisit dans le menu (`MenuScreen.cs:72`, `CycleModifier` l. 152), se sauvegarde dans `UserSettings.Modifier` (`UserSettings.cs:11`), se force par `--modifier <id>` (`Program.cs:37`), et `GameHost.cs:105` le passe au `PlayScreen`, puis à `GameWorld.Create` (`PlayScreen.cs:86`). Il est conservé d'un niveau au suivant (`PlayScreen.cs:218`).
- `UserSettings.Load` ignore les clés inconnues (`UnmappedMemberHandling.Skip`) : **ajouter un champ `Difficulty` ne casse pas les anciens fichiers de réglages**, et un ancien moteur lirait un nouveau fichier sans erreur.
- Les préréglages de `ground.json` et `fairness.json` ne sont pas dans le menu : ligne de commande (`--ground-preset`, `--preset`) et touches d'essai (`N`, `5`). **Ils ne sont pas sauvegardés.**

### 1.5 Fusion entre packs et compatibilité des mods [V]

- Définitions : un `id` existant est **complété** propriété par propriété (`docs/modding.md`, l. 42-49 ; `DefinitionStore.cs:43`). Un mod peut donc déjà changer la réaction d'un ennemi.
- `ground.json` : fusionné pack après pack (`ContentLoader.cs`, `BuildGround`, sur #38) ; chaque préréglage est une liste de changements appliquée sur le tout ; un pack ultérieur retire un préréglage d'un autre en le mettant à `null`.
- Conflit entre deux mods sans dépendance : le dernier chargé gagne, avec un avertissement.

### 1.6 Déterminisme [V]

- Monde : un seul générateur, `_world.Random`, semé par `seed: _attempt * 7919` (`PlayScreen.cs:86`). L'IA y tire ses pauses, ses regards et l'erreur de visée (`EnemyBrain.cs:404-414, 569, 648-649`).
- Combat au sol : **son propre générateur**, `new Random(seed * 31 + 0x5A17)` (`GroundSystem.cs:20, 28` sur #38). Un levier du sol ne décale donc pas les tirages de l'IA debout, et inversement.
- Conséquence : un coefficient qui ne fait que **multiplier** une valeur ne change pas le nombre de tirages ; un levier qui **ajoute ou retire un tirage** (une probabilité, une irrégularité nouvelle) décale toute la suite. La règle « Référence = identité pas à pas » (§ 7, T1) le détecte.

### 1.7 Ce qui manque [V par absence]

- aucun objet « difficulté » ni fichier `difficulty.json` ; aucun champ de réglage ;
- aucun paramètre d'**agressivité** : le comportement (`guard`, `patrol`, `ambush`…), la distance préférée, le rayon d'alerte des alliés, le bond et l'adhésion automatique à un duo (`GroundSystem.cs:517` : tout voisin à moins de `joinRange` rejoint, sans probabilité) en tiennent lieu ;
- aucun moyen de rendre un duo **strictement** inéchappable (validateur, § 5.8) ;
- aucune distinction « ennemis / joueur » dans `ground.json` en dehors des valeurs par `id` de personnage (le joueur a l'`id` `player` : on peut déjà lui donner des valeurs propres, ce qui serait un avantage joueur à arbitrer).

---

## 2. Architecture data-driven proposée

### 2.1 Trois options

| Option | Principe | Pour | Contre |
|---|---|---|---|
| **A. Étendre les modificateurs** | ajouter des champs de difficulté à `ModifierDefinition` | chaîne menu → sauvegarde → monde déjà en place | un seul modificateur à la fois : on ne pourrait plus combiner « Gunner » et « Difficile » ; mélange de règles de partie et de difficulté |
| **B. Fichier `difficulty.json` par pack (recommandée)** | niveaux nommés, chacun un jeu de coefficients par couche ; résolution à la lecture | même schéma que `ground.json` et `fairness.json` (optionnel, fusionné, sans le fichier rien ne s'exécute) ; combinable avec un modificateur ; mods compatibles | code nouveau : une couche de résolution et ses points d'application |
| **C. Un mod par difficulté** | chaque difficulté est un pack qui réécrit les définitions | aucun code moteur | multiplie les profils, touche à leur identité (protégée depuis SIGNAL-01B), non combinable, non sauvegardée comme réglage ; utile seulement pour un prototype jetable |

### 2.2 Séparation des couches (option B)

Valeur effective d'un paramètre `p` d'un personnage `x`, dans l'ordre :

```
p(x) = borne( base(x, p) × style(x, p) × difficulté(rôle(x), p) ) puis avantage_joueur(p) si x est le joueur
```

1. **Caractéristiques individuelles** : les définitions actuelles (`enemies/*.json`, `ground.json/actors`). Inchangées.
2. **Coefficients de style** : réservés à ACTION-05 (#37, styles de combat rapproché). Un style multiplie des valeurs individuelles d'un personnage qui l'adopte. Il ne connaît pas la difficulté.
3. **Réglage global de difficulté** : un niveau choisi pour la partie. Il s'adresse à des **rôles** (`hostiles du joueur`, `alliés`, ou un `id` précis) et jamais au joueur directement.
4. **Avantages propres au joueur** : bloc séparé, vide par défaut, dont **chaque entrée doit être arbitrée** et listée. C'est là qu'irait, par exemple, une dispersion réduite du joueur, ou un `pressRate` plafond différent.

Pourquoi des **coefficients** plutôt que des valeurs absolues [H] : un mod qui ajoute un ennemi reçoit automatiquement la difficulté choisie ; un mod qui change la réaction d'un ennemi garde son rapport aux autres niveaux. Les valeurs absolues restent possibles pour les règles qui ne sont pas proportionnelles (un booléen, un nombre de pressions), sous forme de **remplacement** explicite (`"set"`), distinct du coefficient (`"scale"`).

### 2.3 Forme de données illustrative [H]

Uniquement pour fixer les idées ; **aucun chiffre n'est une proposition de réglage** :

```jsonc
// tools/… ou Content/Base/difficulty.json : optionnel, fusionné entre packs comme ground.json
{
  "default": "reference",
  "levels": {
    "reference": { "nameKey": "difficulty.reference" },          // identité : aucune ligne ne change
    "hard": {
      "nameKey": "difficulty.hard",
      "hostiles": {
        "ai":     { "scale": { "reactionTime": 1, "aimErrorDegrees": 1, "turnSpeedDegrees": 1 } }, // gel
        "ground": { "scale": { "pressRate": 1.25, "strength": 1.1 } }
      },
      "rules": {
        "ground": { "set": { "getUp.presses": 4 } }
      }
    }
  },
  "playerAdvantages": {}                                           // vide tant que rien n'est arbitré
}
```

Points de conception [H] :

- **Résolution unique** au chargement du monde (`GameWorld.Create`), produisant des valeurs effectives par personnage ; aucune lecture de la difficulté dans la boucle chaude. Coût par pas : nul.
- **Pas d'écriture dans les définitions partagées** : les `DefinitionSet` restent identiques quelle que soit la difficulté, pour que l'éditeur, les tests et les autres profils ne voient jamais de valeurs modifiées.
- **Bornes** déclarées par paramètre (ex. réaction ≥ 0,2 s tant que la variante D est la caméra, § 4) et vérifiées par le validateur de contenu.
- **Clés inconnues** = erreur de validation (comme `ground.json`), pour qu'une faute de frappe ne donne pas une difficulté silencieusement neutre.

### 2.4 Sélection et persistance [H]

- Menu principal : une ligne « Difficulté » à côté de « Modificateur », visible **seulement si le profil chargé fournit un `difficulty.json`** (NOCT et SIGNAL n'en ont pas : rien n'apparaît).
- Sauvegarde : `UserSettings.Difficulty` (une chaîne). Variante à arbitrer : un dictionnaire par profil (`{"action": "hard"}`), pour qu'un choix fait dans ACTION ne suive pas dans un autre profil qui aurait un jour ses niveaux.
- Ligne de commande : `--difficulty <id>`, prioritaire sur le réglage sauvegardé, comme `--modifier`.
- Identifiant inconnu (mod retiré) : retour au niveau `default` du pack, avec un avertissement dans le journal.
- Changement en cours de partie : à arbitrer (§ 10, D10). Recommandation [H] : seulement entre deux niveaux, pour garder une tentative cohérente et rejouable.

### 2.5 Compatibilité des mods [H, sur la base de § 1.5 V]

- Un mod peut **ajouter** un niveau, **compléter** un niveau existant (fusion), ou en **retirer** un (`null`), comme les préréglages de `ground.json`.
- Un mod qui ajoute un ennemi n'a rien à faire : il est dans le rôle `hostiles`.
- Un mod qui veut des valeurs propres à un personnage précis à un niveau donné : entrée par `id` dans le niveau.
- Ancien mod sans `difficulty.json` : inchangé, la difficulté du pack de base s'applique par-dessus ses valeurs.
- Profils livrés : aucun ne change ; le fichier vit dans le pack ACTION seulement, en opt-in, tant que le porteur ne décide pas de le livrer.

### 2.6 Symétrie de la simulation [H]

- Règle par défaut : la difficulté **ne touche jamais au joueur** ; elle change les ennemis et les règles communes. Une règle commune (par ex. `getUp.presses`) s'applique **aussi** aux ennemis qui se relèvent : c'est la symétrie actuelle du sol, à préserver.
- Quand une règle commune avantage un camp par effet de bord (le joueur presse plus vite que l'IA), c'est voulu et mesuré, pas un avantage caché.
- Toute asymétrie volontaire passe par `playerAdvantages`, chaque entrée nommée, avec un test qui la prouve et un test qui prouve que l'IA ne l'a pas.

---

## 3. Comparaison des leviers

Légende de la colonne « moteur » : **existe** (une valeur suffit), **partiel** (existe mais pas sous la forme voulue), **à créer**.

| Levier | Moteur | Paramètres concernés | Effet sur la difficulté | Risques et dépendances | Statut porteur |
|---|---|---|---|---|---|
| Réaction | existe [V] | `ai.reactionTime` (+ ×0,6 et ×0,5 internes) | très fort : temps pour agir avant le tir | casse la garantie de la variante D sous ~0,2 s [H] ; 0,317 s mesuré [M] | **gelé** |
| Précision | existe [V] | `ai.aimErrorDegrees`, `spreadDegrees` des armes | fort à distance | tirage aléatoire à chaque tir, nombre de tirages inchangé | **gelé** |
| Vitesse de visée | existe [V] | `ai.turnSpeedDegrees` | fort contre un joueur qui contourne | interagit avec la réaction (un ennemi lent à tourner tire plus tard) | **gelé** |
| Agressivité | à créer [V par absence] | aujourd'hui indirecte : `behavior`, `preferredRangeFactor`, `alertAlliesRadius`, `loseTargetTime`, `searchDuration`, bond | moyen à fort, mais diffus | aucun paramètre unique ; risque de toucher IA-02B (trajectoires) si on modifie les déplacements | libre, à arbitrer |
| Vision / ouïe | existe [V] | `visionRange` (déjà × `enemyVision`), `visionAngleDegrees`, `hearingMultiplier`, `closeDetectionRadius` | moyen : moment de la détection | **dépendance caméra directe** : la portée admise par D est `min(arme, VisionRange) + rayon du joueur` (§ 4) [V] ; `visionAngleDegrees`, `hearingMultiplier` et `closeDetectionRadius` n'y entrent pas [V] | libre ; D suit la portée effective (arbitré) |
| Cadence / effort de lutte | existe [V] | `actors.pressRate`, `strength`, `resistance`, `positions.*`, `weaponForce` | fort au sol ; mesures disponibles [M] | égalité durable à cadence égale (arbitrage A1 de E1) | libre, à arbitrer |
| Relèvement | existe [V] | `getUp.presses`, `getUp.delay`, `pressesAfterEscape`, `actors.reaction` ; base : `getUpDuration` | moyen : temps hors combat | `getUp` est une règle **commune** (ennemis aussi) ; ne pas toucher aux durées d'assommement | libre ; assommement **préservé** |
| Fatigue | existe [V] | `fatigue.perPress`, `floor`, `recovery`, `restDelay`, `ai.letGoBelowEndurance` | moyen, surtout en lutte longue | modifie qui lâche ; IA seule à lâcher d'elle-même | libre |
| Duo non échappable | partiel [V] | `duo.defender` (> 0 imposé), `duo.start`, `collectiveBonus`, `joinCap` | très fort, binaire | voir § 5.8 ; interruption extérieure à définir ; la perte d'un participant rend le duel ordinaire (§ 5.8) | **proposition à arbitrer** |
| Nombre d'ennemis | hors moteur | données des niveaux | très fort | conception de niveaux, hors champ (LEVEL-04 préservé) | hors étude |
| Létalité | existe [V] | `damage` 100, `health` 100, `damageTaken` | absolu | **préserver** : un coup tue | **préservé** |
| Avantages joueur | partiel [V] | modificateurs ; `actors.player` dans `ground.json` | selon l'entrée | asymétrie à déclarer | à arbitrer un par un |

Observation [M] utile pour hiérarchiser les leviers du sol : le seuil de cadence du joueur pour se dégager varie nettement avec les paramètres déjà existants (E1, `e1_2_joueur_defend_e1.txt`, 40 graines par ligne) : 3/s contre un voyou à mains nues, 4/s contre un couteau à califourchon, 5/s contre la brute, 4/s contre un duo de voyous à 2/s (3/s : indécis). Ces seuils sont les « crans » naturels d'une difficulté au sol, sans nouveau code.

---

## 4. Dépendance à la caméra (variante D)

Corrigé en R1 : la première version disait que D « ne lit aucun paramètre d'IA », ce qui est faux pour la portée de vision.

### 4.1 Ce que D lit [V]

Sur #32 (`e66f686`), `src/TopDown.Core/Fairness/ThreatFraming.cs` :

- l. 182 : un acteur est une menace si `IsArmedThreat(actor)` (vivant, hostile au joueur, arme à feu non vide) **et** `distance ≤ ReachOf(actor)`, puis s'il est vu (`PlayerSees` : ligne de vue optique depuis le centre du joueur vers le centre ou un bord du corps ennemi) ;
- l. 116-126, `ReachOf(actor)` :

  ```csharp
  float weapon = actor.Weapon?.Definition.Range ?? 0f;
  float reach = _settings.Reach switch
  {
      ThreatReach.Weapon => weapon,
      ThreatReach.Engagement => actor.Brain is { } brain ? MathF.Min(weapon, brain.VisionRange) : weapon,
      _ => float.PositiveInfinity,
  };
  return reach + (_world.Player?.Radius ?? 0f);
  ```

  Le mode par défaut est `engagement` (`fairness.json` du pack d'essai, `"reach": "engagement"`). Les préréglages `d-portee-arme` (`weapon`) et le mode `unlimited` ne lisent pas la vision.
- `brain.VisionRange` est une propriété lue à chaque appel : `_ai.VisionRange * _world.Modifier.EnemyVision` (`EnemyBrain.cs:123` sur #32 ; l. 105 sur `main`). Un coefficient de modificateur ou de difficulté appliqué à cette valeur passe donc **directement** dans D.
- D ne lit ni l'angle de vision ennemi, ni l'orientation de l'ennemi, ni l'ouïe, ni la réaction, ni la précision [V].

Deux grandeurs distinctes se cumulent dans `ReachOf` :

| Terme | Ce que c'est | Source |
|---|---|---|
| portée de l'arme | distance maximale de tir de l'arme tenue (pistolet 900, revolver 1 000, fusil à pompe 420) | `weapons/firearms.json` |
| portée de vision | distance à laquelle l'ennemi peut voir le joueur (garde 430) × `enemyVision` | `enemies/*.json`, modificateur |
| rayon du joueur | 10 unités, ajouté **une fois** après le minimum : ce n'est pas une portée, c'est la marge qui fait compter le joueur dès que le bord de son corps est atteint | `characters/player.json` |

### 4.2 Portée de détection et capacité réelle de tir [V]

L'arbitrage demande de ne pas confondre les deux. Vérification dans `EnemyBrain.cs` sur #32 :

- **Voir** : `CanSee` (l. 334-344) exige `distance ≤ VisionRange + rayon de la cible`, l'angle de vision (sauf à moins de `closeDetectionRadius`) et une ligne de vue optique.
- **Tirer** : en poursuite, `UpdateChase` (l. 463-481) **s'arrête si l'ennemi ne voit pas sa cible** (`if (!CanSeeTarget) … return;`) ; il ne tire (l. 516) que si de plus `distance ≤ weapon.Range` et la ligne de tir est dégagée.
- **Ennemis déjà alertés** : l'alerte (vue, bruit, allié) les met en poursuite, mais **ne lève pas la condition de vue** : un garde alerté ne tire pas au-delà de `VisionRange + rayon du joueur`. Il court vers la dernière position connue, puis cherche après `loseTargetTime`. Aucun cas de tir au-delà de la portée de détection n'existe dans ce code.
- Donc, pour un ennemi armé : **distance de tir réelle ≤ min(weapon.Range, VisionRange + rayon)** ≤ `ReachOf`. La règle de D couvre toujours la capacité réelle de tir, avec au plus 10 unités de marge quand l'arme est le facteur limitant.

Exemple « Shadow » (`enemyVision` 0,6) [V par calcul, non mesuré en jeu] : un garde au pistolet voit à 430 × 0,6 = 258 unités. D l'admet jusqu'à min(900, 258) + 10 = 268 unités, au lieu de min(900, 430) + 10 = 440 sans modificateur. Il ne peut tirer qu'à 268 unités au plus. D reste donc cohérente avec ce qu'il peut faire, et cadre **moins loin**.

### 4.3 Cas résiduels à consigner [V sur le code, H sur la fréquence]

| Cas | Effet sur D | Gravité |
|---|---|---|
| D ignore l'angle de vision et l'orientation : un garde de dos à 400 u est admis, même s'il ne peut pas voir le joueur | dézoom « de précaution » | prudent, voulu (#30) |
| Lignes de vue non identiques : D teste depuis le joueur vers le centre **ou un bord** du corps ennemi ; l'ennemi teste de son centre vers le centre du joueur | D peut admettre un tireur qui ne voit pas encore le joueur | prudent |
| Vitre : visible pour les deux ; l'ennemi tire à travers en la cassant (`LineOfFireClear`, l. 680-692) | cohérent | aucun |
| Mode `unlimited` ou `weapon` (préréglages) | ignore la vision : dézoome plus loin que la capacité de tir | voulu pour comparer |
| Coefficient de difficulté sur la vision changé **en cours de niveau** | `VisionRange` relue à chaque pas : D suit aussitôt | à tester si le changement en partie est retenu (D10) |
| Vision très augmentée (au-delà de la hauteur maximale de 800 u) | des menaces lointaines opposées peuvent ne plus tenir toutes à l'écran | **à mesurer** si un niveau dépasse la vision actuelle |
| Variante C (`returnFireTime`, `answerShotsTime`) | non retenue ; ne lève pas non plus la condition de vue | sans objet |
| Ennemi sans cerveau (`Brain` nul) | `ReachOf` = portée de l'arme | sans objet en ACTION |

### 4.4 Ce que la garantie de D suppose [M]

Sur les scènes de #32 et dans sa configuration (vision de référence, sans modificateur), le tireur est entièrement à l'écran 0,00 à 0,10 s après être devenu visible (0,18 s au pire en zoom entier), et tire 0,317 s après. Marge : 0,13 à 0,32 s (rapport #32, § 0). **C'est une mesure de référence, pas un résultat valable pour les futurs niveaux de difficulté.**

### 4.5 Conséquences pour la difficulté

- **Arbitré par le porteur (14 décembre 2026)** : D suit la **portée effective** de l'ennemi (vision modifiée comprise), en gardant la vision directe géométrique depuis le joueur, l'arme utilisable et les autres critères de D. Aucune modification du moteur n'est demandée maintenant : c'est déjà le comportement du code de #32.
- Un coefficient de difficulté sur la vision doit donc s'appliquer **à un seul endroit**, la valeur effective `VisionRange`, et jamais à une copie que D ne lirait pas [H].
- Le gel de la réaction **ne prouve pas** que la marge de 0,13 à 0,32 s reste la même à chaque niveau : la portée effective (vision modifiée), les trajectoires des ennemis et le nombre de menaces changent le moment où un tireur devient visible et la largeur de vue nécessaire. La marge doit être **remesurée** par niveau et par modificateur pertinent (T6), y compris les cas résiduels du § 4.3 et la vision augmentée (T6d). Si le gel est levé un jour, il faudra en plus une **borne basse de réaction** (≈ 0,2 s, à mesurer) [H].
- `alertAlliesRadius` ne change que le **nombre** d'ennemis en poursuite, pas leur portée.
- La variante C n'est pas retenue ; ce n'est pas un levier de difficulté à réintroduire sans arbitrage.

---

## 5. Dépendance au combat au sol

### 5.1 Où brancher la difficulté [V]

Les valeurs du sol se résolvent déjà par personnage : `GroundSettings.ValuesOf(actorId)` complète les valeurs d'un `id` par celles de `default` puis par des neutres (`GroundSettings.cs`, sur #33/#38). Un coefficient de difficulté s'y appliquerait en un seul endroit [H], sans toucher à `GroundSystem`.

### 5.2 Leviers communs et leviers par camp

- **Communs** (s'appliquent au joueur comme aux ennemis) : `getUp.*`, `struggle.attackerStep/defenderStep`, `positions.*`, `fatigue.*`, `duo.*`, `counters.*`. Les modifier par difficulté garde la symétrie.
- **Par personnage** : `actors.<id>.*`. Un niveau qui ne touche que les `hostiles` change la difficulté sans asymétrie de règles ; ce n'est pas un avantage joueur (le joueur garde ses valeurs).

### 5.3 À préserver [V]

- durées d'assommement : `causes` (porte 2,6 s mesurée [M]), `counters.kneel.seconds` 3, `counters.projection.seconds` 2 ;
- la double immobilisation **reste retirée** (`duo.allowed` sans `doubleHold`, E2) : un niveau de difficulté ne doit pas pouvoir la réautoriser sans arbitrage. Proposition [H] : le validateur de `difficulty.json` refuse toute clé `duo.allowed`.
- létalité : achèvement = mort, comme aujourd'hui.

### 5.4 Cadence et effort

`actors.hostiles.pressRate` et `strength` sont les leviers les plus lisibles ; leurs effets sont déjà mesurés [M] (§ 3). Plafond commun `presses.maxPerSecond` 10 : à ne pas changer par difficulté (c'est une limite d'accessibilité).

### 5.5 Relèvement

`getUp.presses` (3 en E1) et `pressesAfterEscape` (1) : mesures de temps de relèvement disponibles [M] (`e1_1_relevement_e1.txt` : objet lancé, 1,12 s à 3/s en E1 contre 1,78 s en E0).

### 5.6 Fatigue

E1 a allégé la fatigue (`perPress` 0,015, `floor` 0,6) ; conséquence mesurée [M] : à 2/s contre 2/s la lutte peut durer plus de 30 s (arbitrage A1 de E1, ouvert). La fatigue est le levier naturel pour départager une égalité selon la difficulté.

### 5.7 Contre-attaques et retournement

Ce sont des **mécaniques**, pas des valeurs de difficulté. Proposition [H] : la difficulté ne les active ni ne les désactive (leurs modes restent ceux des arbitrages R1-R7 de E2). Seules leurs durées pourraient varier, mais ce sont des durées d'assommement à préserver.

### 5.8 Duo non échappable au niveau maximal (proposition du porteur, à arbitrer)

**Aujourd'hui [M]** : un joueur à 4/s se dégage de deux voyous à 2/s ; à 5/s en 2,2 s ; à 8/s en 1,0 s (`e1_5_symetrie_e1.txt`).

**Contraintes [V]** :

- `duo.defender` doit être > 0 (`ContentValidator.cs:84` sur #38) ;
- `DefenderStep` multiplie ce coefficient par le pas, la force et le poids de la pression (`GroundSystem.cs:126-137`) : une valeur très petite rend la sortie très lente, jamais impossible ;
- une IA à bout de forces lâche seulement si la jauge n'est pas meilleure qu'au départ (`GroundSystem.cs:852-866`) : contre un défenseur sans effet, la jauge monte, donc le duo ne lâche pas.

**Options [H]** :

| Option | Mise en œuvre | Pour | Contre |
|---|---|---|---|
| O1. Coefficient très bas | `duo.defender` petit dans le niveau maximal, aucune ligne de code | réversible, mesurable (taux de sortie à 10/s sur 40 graines) | « pratiquement » et pas « strictement » ; un joueur très rapide sur une longue durée pourrait sortir |
| O2. Drapeau explicite | `duo.escapable: false` : le défenseur ne fait plus reculer la jauge face à un duo ; validateur adapté | sémantique exacte de la proposition ; un test le prouve | petit changement moteur et validateur ; l'IA défendant contre un duo de joueurs n'existe pas, donc symétrique par principe |
| O3. Duo = achèvement direct | départ de jauge à 1 quand le second rejoint | simple | supprime la lutte, contraire aux mécaniques validées ; non recommandé |

**« Sauf interruption extérieure »** — ce que le moteur sait déjà faire [V] : une exécution prend fin dès que l'exécuteur quitte l'état d'exécution ou que la victime n'est plus tenue (`Combat.UpdateExecutions`, `Combat.cs:819-831` ; `Actor.EndExecution`, `Actor.cs:336-343`), la victime retombant alors au sol (`ReleaseFromExecution`, `Actor.cs:358`) ; quels coups font quitter cet état à l'exécuteur reste à mesurer par source [H], et un membre du duo qui s'éloigne de plus de `duo.leash` (30) le quitte (`GroundSettings.cs`, `DuoSettings.Leash`).

**Perte d'un seul participant [V]** : aujourd'hui, un duo ne reste entier que tant que les deux membres sont sur le corps ; un membre touché, renversé, tué, étourdi ou écarté le quitte, et **celui qui reste continue seul** (`GroundSystem.SyncDuos`, `GroundSystem.cs:642-666` sur #38, évènement `DuoBroken`). Proposition, **si l'option « duo non échappable » est retenue** (D4 et D5 ouverts) [H] : le caractère non échappable ne vaut que tant que le duo est entier ; la perte d'un participant **rétablit les règles ordinaires du duel** si l'autre maintient effectivement sa prise (le défenseur peut de nouveau se dégager en luttant) ; la **libération complète** n'a lieu que s'il ne reste plus aucune prise valide. Sources possibles d'interruption pour un joueur seul [H, à mesurer] : balle d'un autre ennemi (`friendlyFire.projectiles: true` dans `game.json`), explosion, porte poussée par un tiers. À arbitrer : ces sources suffisent-elles, ou faut-il une interruption propre (un allié, un objet de décor) ?

---

## 6. Matrice de réglages proposée

**Aucun chiffre de cette matrice n'est définitif** ; les chiffres précédemment discutés (E0, E1, E2) ne sont pas repris comme valeurs. Les cases indiquent un **sens** et un **levier**, avec la mesure qui permettrait de régler. « ×1 gelé » : inchangé à ce niveau par consigne du porteur.

| Levier | Découverte | **Référence** | Difficile | Maximal |
|---|---|---|---|---|
| Réaction, précision, visée des ennemis | ×1 gelé | ×1 | ×1 gelé | ×1 gelé |
| Létalité (un coup tue) | inchangée | inchangée | inchangée | inchangée |
| Durées d'assommement | inchangées | inchangées | inchangées | inchangées |
| Vision / ouïe des ennemis (D suit la vision effective, § 4) | plus courtes | ×1 | plus longues (T6d) | plus longues (T6d) |
| Rayon d'alerte des alliés | plus petit | ×1 | plus grand | plus grand |
| Cadence de lutte des ennemis | plus lente | E1 | plus rapide | plus rapide |
| Force / résistance au sol des ennemis | plus faibles | ×1 | plus fortes | plus fortes |
| Pressions pour se relever (règle commune) | moins | 3 | plus | plus |
| Fatigue | plus forte pour l'IA (elle lâche) | E1 | plus faible | plus faible |
| Duo | se dégage facilement | E1 (4/s contre 2×2/s) | plus dur | **non échappable sauf interruption** (O1 ou O2, à arbitrer) |
| Avantages joueur | à arbitrer (ex. dispersion réduite) | aucun | aucun | aucun |
| Variante D | inchangée | inchangée | inchangée | inchangée |

Règles de la matrice [H] :

- **Référence = le jeu actuel**, à l'identique, et niveau par défaut ;
- chaque levier est **monotone** d'un niveau au suivant (jamais plus facile en « Difficile » qu'en « Référence ») ;
- chaque case qui change doit pouvoir être reliée à une mesure du § 7.

---

## 7. Cas de tests mesurables

Les tests reprennent le harnais existant (scènes déterministes, graines fixes, sondes de mesure, mutations par script). Chacun est formulé pour être automatisable :

| # | Test | Mesure | Critère |
|---|---|---|---|
| T1 | Identité de la Référence | 9 niveaux × 2 graines × 1 800 pas, avec et sans `difficulty.json`, comme `Variants_A_B_and_D_play_like_the_game_without_the_settings` (#32) | états identiques pas à pas, tirages du générateur identiques |
| T2 | Gel | valeurs effectives de `reactionTime`, `aimErrorDegrees`, `turnSpeedDegrees` de chaque ennemi à chaque niveau | égales aux définitions |
| T3 | Monotonie | pour chaque levier, une métrique (taux de sortie, temps de relèvement, distance de détection) à chaque niveau | ordre strict ou large selon la matrice |
| T4 | Duo au maximal | joueur de 3 à 10/s contre deux voyous, 40 graines, 30 s | 0 % de sortie au maximal ; au moins le taux de la Référence aux autres niveaux |
| T5 | Interruption extérieure (seulement si D4/D5 retiennent l'option) | même scène au niveau maximal : (a) un tiers neutralise **un** membre du duo à t = 1 s, l'autre garde sa prise ; (b) les **deux** perdent leur prise | (a) le duo est rompu (`DuoBroken`) et la lutte reprend aux règles ordinaires du duel : le joueur peut se dégager aux cadences mesurées pour un adversaire seul ; (b) libération complète (cause `release`) |
| T6 | Caméra, à chaque niveau (et avec chaque modificateur, dont « Shadow ») | mesures de #32 : premiers tirs hors écran, délai écran → tir, entrées brutales dans la ligne de vue | 0 % hors écran ; marge ≥ 0,1 s (valeur d'essai) |
| T6a | Portée admise = capacité de tir | pour chaque ennemi armé et chaque niveau : `ReachOf` comparé à `min(arme, VisionRange effective) + rayon` | égalité exacte |
| T6b | Aucun tir hors portée admise | journal de chaque tir ennemi sur les parcours de #32 : distance au tir comparée à `ReachOf` du tireur à cet instant | 0 tir au-delà, ennemis déjà alertés compris |
| T6c | Bascule de vision | scène : un garde à 350 u, vision de référence (430) puis « Shadow » (258) | admis puis non admis ; il ne tire pas dans le second cas |
| T6d | Vision augmentée | niveau dont la vision dépasse 430 : menaces opposées lointaines | part des premiers tirs hors écran mesurée et consignée |
| T7 | Symétrie | joueur défend / rival défend, mêmes cadences, à chaque niveau | durées égales sauf avantage joueur déclaré |
| T8 | Avantages joueur | pour chaque entrée de `playerAdvantages` : effet sur le joueur, aucun effet sur l'IA | les deux tests verts |
| T9 | Persistance | aller-retour `settings.json` ; ancien fichier sans clé ; identifiant inconnu | niveau conservé ; défaut ; défaut + avertissement |
| T10 | Mods | mod qui ajoute un niveau, en complète un, en retire un ; deux mods en conflit | fusion attendue ; avertissement de conflit |
| T11 | Opt-in et profils | NOCT, SIGNAL : aucune ligne de menu, aucune valeur changée ; profils livrés intacts ; garde thermique | tests d'opt-in existants verts |
| T12 | Validateur | clé inconnue, borne dépassée, `duo.allowed` dans un niveau | erreur de contenu |

Mutations pertinentes à prévoir [H] : appliquer la difficulté au joueur ; oublier un point de lecture (ex. la réaction ×0,6) ; inverser un coefficient ; ne pas borner ; persister sans la clé de profil ; laisser `doubleHold` réapparaître ; tirer un nombre aléatoire pendant la résolution.

---

## 8. Coût d'intégration estimé [H]

| Lot | Contenu | Risque | Taille estimée |
|---|---|---|---|
| E1 | modèle `difficulty.json`, chargement, fusion, validation, résolution des valeurs effectives ; niveau Référence seul ; T1, T2, T10, T12 | faible : aucun effet de jeu | petit (de l'ordre de `fairness.json` sans son système) |
| E2 | menu, sauvegarde, `--difficulty`, T9, T11 | faible | petit |
| E3 | branchement des leviers libres (vision, alerte, sol, relèvement, fatigue) ; T3, T6, T7 ; scènes d'essai | moyen : réglage | moyen, surtout en mesures |
| E4 | duo non échappable (O1 ou O2) et interruption extérieure, si arbitré ; T4, T5 | moyen | petit en code, moyen en mesures |

Le combat au sol étant encore sur des branches non fusionnées (#29, #33, #38), **E3 et E4 dépendent de son devenir** ; E1 et E2 peuvent partir de `main`.

---

## 9. Alternatives et cas limites

- **Difficulté adaptative** (le jeu s'ajuste aux échecs) : non étudiée en profondeur ; contraire à la rejouabilité déterministe d'une tentative et au score. À mentionner seulement.
- **Difficulté par niveau de campagne** plutôt que par partie : possible avec la même structure (un niveau peut forcer un plancher) ; à arbitrer.
- **Score** : un multiplicateur de score par difficulté est courant ; aujourd'hui le score ne dépend que des actions (`rules.score`). À arbitrer.
- **Vision et caméra** : un niveau qui change la vision change aussi le cadrage de D (§ 4). Les deux coefficients se multiplient (modificateur × difficulté) dans la même valeur `VisionRange` [H sur la forme, V sur le point de lecture].
- **Modificateur et difficulté cumulés** : le modificateur « Armored » multiplie les dégâts reçus par le joueur par 0,5 (`Combat.cs:290`) [V]. Avec des armes à 100 de dégâts et 100 points de vie, le joueur survit donc à un premier coup qui le tuerait sans lui [V par calcul, non mesuré en jeu] : c'est déjà un avantage joueur qui change la létalité de référence. À clarifier dans l'arbitrage D8.
- **Rejouer une tentative** : la graine dépend de la tentative, pas de la difficulté ; deux joueurs à deux difficultés voient les mêmes tirages de patrouille tant qu'aucun levier n'ajoute de tirage.
- **IA-02B** (trajectoires) : aucun levier proposé ne touche au pathfinding ; « agressivité » par déplacement est à éviter tant qu'IA-02B est ouvert.
- **LEVEL-04, NOCT, SIGNAL** : non concernés ; la difficulté vit dans le pack ACTION.
- **Ennemis sans arme à feu** : réaction utilisée ×0,5 pour frapper au corps à corps (`EnemyBrain.cs:499`) ; gelée aussi.
- **Chien, brute** : valeurs propres au sol déjà différentes ; un coefficient par rôle les garde distinctes.

---

## 10. Arbitrages restant au porteur

> **Tranchés le 15 décembre 2026** : voir le [§ 14](#14-décisions-du-porteur-du-15-décembre-2026). La liste ci-dessous est conservée telle qu'elle a été soumise.

- **D1. Architecture.** Fichier `difficulty.json` (B, recommandé), extension des modificateurs (A), ou un mod par difficulté (C) ?
- **D2. Niveaux.** Combien (3 ou 4), noms, et lequel est par défaut (recommandé : Référence = le jeu actuel) ?
- **D3. Gel.** Le gel de la réaction, de la précision et de la vitesse de visée est-il pour toute la première version, ou seulement le temps des essais ? Si levé : borne basse liée à la variante D.
- **D4. Duo au maximal.** Retenir l'idée ? Si oui : O1 (pratiquement, données seules), O2 (strictement, petit changement moteur) ou autre ?
- **D5. Interruption extérieure.** Quelles sources comptent (tir d'un autre ennemi, explosion, porte, objet) ? Faut-il en créer une ? Proposition consignée (§ 5.8, T5) : la perte d'un participant rétablit le duel ordinaire si l'autre tient encore ; libération complète seulement sans aucune prise valide.
- **D6. Avantages joueur.** Autoriser un bloc `playerAdvantages` ? Lesquels, à quels niveaux ? (Exemples existants : dispersion, dégâts reçus, vitesse d'exécution.)
- **D7. Agressivité.** Créer un vrai paramètre (probabilité de rejoindre un duo, distance de poursuite…) ou s'en tenir aux leviers existants ?
- **D8. Modificateurs.** Cumulables avec la difficulté ? Les modificateurs qui changent la létalité (« Armored ») restent-ils permis ?
- **D9. Styles (#37).** Confirmer l'ordre « individuel → style → difficulté → avantage joueur ».
- **D10. Choix en partie.** Difficulté modifiable en cours de campagne, entre niveaux seulement, ou fixée au début ? Persistance globale ou par profil ? Multiplicateur de score ?

---

## 11. Vérifications faites pour ce rapport

- SHA de référence `bdfffd0` vérifié contre `origin/main` (identiques) ; branche partie de ce SHA.
- Lecture des définitions, du code et des rapports cités, aux SHA du tableau d'en-tête. Les numéros de ligne renvoient à ces SHA.
- Aucune mesure nouvelle n'a été faite : les mesures [M] sont reprises des rapports de #32 et #33/#38.
- Le diff de cette PR ne contient que ce fichier : aucun test n'est ajouté ni modifié. La CI est lancée sur Linux, Windows et macOS (étiquette `macos`) pour confirmer que la base reste verte.
- R1 : lecture de `ThreatFraming.ReachOf` et de `EnemyBrain` (`CanSee`, `UpdateChase`, tir, `LineOfFireClear`) sur #32 à `e66f686`. Aucune mesure nouvelle ; l'exemple « Shadow » est un calcul.

## 12. Commandes d'essai macOS

Rien à essayer en jeu : l'étude n'ajoute aucun comportement. Pour relire le rapport et vérifier que la branche ne change que la documentation :

```bash
git fetch origin claude/project-thread-b20h7k
```

```bash
git diff --stat bdfffd0593d6b52e19259ca2750d394ad36bf53e origin/claude/project-thread-b20h7k
```

```bash
open docs/review/action-04-e0/README.md
```

Pour revoir, sur les branches existantes, les leviers cités (exemple : duo contre le joueur, E2) :

```bash
git checkout claude/project-thread-2wsw8p && dotnet build TopDown.slnx -c Release
```

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --mods tools/Prototypes --mod action03 --mod action03e1 --mod action03e2 --level a03e1_groupe
```

## 13. Révision R1 : portée effective et variante D

Origine : relecture de la PR #39 (commentaire du 14 décembre 2026), puis arbitrage du porteur : D suit la portée effective de l'ennemi ; correction documentaire autorisée sur cette branche, sans règle nouvelle ni code.

| Passage | Avant | Après |
|---|---|---|
| § 0, dépendance caméra | « D lit seulement… pas les paramètres d'IA » | D admet une menace à `min(arme, VisionRange) + rayon du joueur` ; la vision ennemie entre dans D ; exemple « Shadow » |
| § 3, ligne vision / ouïe | « aucune dépendance caméra » | dépendance directe par `VisionRange` ; angle, ouïe et détection rapprochée n'y entrent pas |
| § 4 | « Elle ne lit aucun paramètre d'IA » | réécrit : `ReachOf` expliqué, trois grandeurs distinguées, vue et tir comparés (ennemis alertés compris), cas résiduels, arbitrage consigné |
| § 6, ligne vision | sens seul | renvoi au § 4 et au test T6d |
| § 7 | T6 seul | T6 par niveau et par modificateur, plus T6a à T6d |
| § 9 | — | point « vision et caméra » |
| § 11 | — | vérifications de R1 |

### R1, deuxième passe (réserves de la contre-revue, levées par l'orchestrateur)

| Passage | Changement |
|---|---|
| § 0, § 4.4, § 4.5 | la marge de 0,13 à 0,32 s est qualifiée de mesure de référence sur les scènes de #32, non garantie par le gel ; remesure par niveau et modificateur (T6, T6d) |
| § 3 (ligne duo), § 5.8, T5, D5 | perte d'un participant : retour au duel ordinaire si l'autre tient encore sa prise (déjà le comportement de `SyncDuos`), libération complète seulement sans prise valide ; présenté comme conditionnel à D4/D5 |

Inchangés : la variante D, la réaction, la précision et la vitesse de visée des ennemis, le gel, les autres arbitrages (D1 à D10, non couverts par cet arbitrage).

## 14. Décisions du porteur du 15 décembre 2026

Source : commentaire du porteur sur la PR #39 (15 décembre 2026). Ces décisions priment sur les options et recommandations des sections précédentes. **Elles sont consignées, pas mises en œuvre** : aucune modification du moteur, des profils, des données ni des tests. Les valeurs numériques finales restent à mesurer et à arbitrer plus tard.

| # | Décision |
|---|---|
| D1 | **Option B** : un fichier `difficulty.json` optionnel, par pack, dans le pack ACTION. |
| D2 | **Quatre niveaux : Facile, Normal, Difficile, Extrême.** **Normal** est l'identité du gameplay de référence intégré, à modificateur et style identiques (il remplace le niveau appelé « Référence » dans ce rapport ; T1 s'applique à Normal). |
| D3 | **Gel** de la réaction, de la précision et de la vitesse de visée des ennemis **pour toute la première version**. |
| D4 | **Option O2** : en Extrême, impossibilité **stricte** de se dégager tant que **deux prises valides** subsistent. La lutte contre un adversaire seul est conservée. |
| D5 | Interruptions par les **effets physiques existants**, sans source nouvelle. Si un membre du duo est neutralisé et que l'autre maintient sa prise : **retour au duel** ; libération complète seulement s'il ne reste **aucune prise valide** (§ 5.8, T5). |
| D6 | **Aucun avantage propre au joueur** au départ : le bloc `playerAdvantages` reste vide. |
| D7 | **Leviers existants d'abord**, avant tout paramètre d'agressivité supplémentaire. |
| D8 | **Modificateurs cumulables** avec la difficulté ; chacun garde ses effets propres, sans être confondu avec ceux de la difficulté. **Normal sans modificateur reste la référence.** La difficulté ne retouche **pas la létalité**. |
| D9 | Ordre des couches : **individuel → style → difficulté → avantages joueur** (dernière couche neutre au départ). |
| D10 | Choix de la difficulté **entre les niveaux** de campagne ; **persistance par profil** ; **aucun multiplicateur de score** au départ. |

Caméra : la variante D suit la **portée effective** ; la marge de référence (0,13 à 0,32 s) est à **remesurer à chaque niveau de difficulté**, comme en R1 (§ 4, T6, T6d).

Suite : les lots E1 à E4 (§ 8) feront l'objet de **mandats distincts**, après l'intégration d'ACTION. Cette PR reste un brouillon documentaire, sans fusion.

