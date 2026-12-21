# ACTION-04 — Proposition actualisée du système de difficulté (sur la base commune INTEGRATION-01)

Mandat : point 5 du mandat de clôture d'INTEGRATION-01/E1 (porteur, 18 décembre 2026) : reprendre l'étude de la PR #39, vérifier sa compatibilité avec la nouvelle base commune et produire une proposition actualisée. **Aucune implémentation avant validation de cette proposition par l'orchestrateur.**
Base : `main` après la fusion de #49, au SHA `fb9ce69366c49e399719b8387185b2f68619407b` (merge commit de #49 ; arbre identique à la tête validée `18bd1a2`, vérifié par un `git diff` vide). Branche documentaire `claude/action-04-proposition`.
Révision **R1** (21 décembre 2026) : validation de principe du porteur, arbitrages A1 à A7 tranchés, quatre corrections demandées avant implémentation. Toutes sont reprises ici ; la **matrice de traçabilité** est au [§ 11](#11-révision-r1--matrice-de-traçabilité).
Statut : **proposition seule.** Aucune ligne du moteur, des packs, des profils, des tests ni de la garde thermique n'est modifiée.

Documents repris :

- étude ACTION-04/E0, PR #39 (`42ecb22`), dont les **décisions D1 à D10 du porteur** (15 décembre 2026, § 14 de cette étude) ;
- INTEGRATION-01/E1, PR #49 (`18bd1a2`) : caméra D à `e66f686` et combat au sol E4 avec **e4-15 par défaut définitif** ;
- rapports ACTION-02/E1, ACTION-03/E1 à E4, INTEGRATION-01/E1 (mesures citées).

Convention : **[V]** vérifié dans le code ou les données de la base (fichier et ligne au SHA de base) ; **[M]** mesure reprise d'un rapport, non refaite ; **[H]** hypothèse ou proposition. Toutes les valeurs numériques proposées sont des **valeurs d'essai**, à mesurer puis arbitrer.

---

## 0. En bref

- **L'étude #39 reste valable sur la nouvelle base**, avec quatre mises à jour (§ 1) : le combat au sol et la caméra D sont désormais dans `main` ; les pas de lutte valent 0,15 (e4-15), ce qui déplace les seuils de cadence mesurés en E1 ; le « rouge » du stress (E4) lit la jauge et la présence d'un duo ; les numéros de ligne cités par #39 ont bougé. Aucune affirmation de #39 n'est contredite.
- **Mécanismes concernés** : réglage global par niveau (Facile, Normal, Difficile, Extrême), appliqué en coefficients sur les valeurs individuelles des ennemis, plus quelques règles du sol par niveau, plus une règle nouvelle : le **duo strictement non échappable en Extrême** (D4, O2).
- **Constat nouveau important [V]** : plusieurs leviers du sol sont des **règles communes** (relèvement, fatigue, pas de lutte, bonus de duo). Les durcir rend aussi les **ennemis** plus lents à se relever ou plus vite fatigués. Seules les valeurs **par personnage** (`actors`) et les paramètres d'IA agissent sur un seul camp. La proposition s'appuie donc d'abord sur ces leviers à sens unique (§ 3).
- **Constat nouveau [H, à mesurer]** : augmenter la vision des ennemis élargit la portée admise par la caméra D (portée effective, R1). Au-delà de la hauteur maximale de D (800 unités), des tireurs admis pourraient ne plus tenir à l'écran. **Proposition : vision à ×1 en Difficile et Extrême** dans la première version, tant que T6d n'a pas été mesuré.
- **Découpage** : cinq lots courts (§ 6), dont les deux premiers sans aucun effet de jeu (Normal = identité stricte, vérifiée par les traces T1 à T3 d'INTEGRATION-01).
- **Arbitrages A1 à A7 tranchés le 21 décembre 2026** (§ 9) : pack `tools/Prototypes/action04` ; relèvement et fatigue communs et inchangés ; réaction au sol gelée ; choix au menu principal et en fin de niveau ; vision ×1 en Difficile et Extrême ; logique existante du duo ; matrice du § 3.4 comme valeurs initiales d'essai.
- **R1** : identité stricte de Normal précisée (§ 2.4), prise valide définie sur le code réel de `SyncDuos` et ordre de mise à jour (§ 3.3), matrice complétée avec bornes, valeurs demandées et effectives, isolement du joueur (§ 3.4 à 3.6), protocole de tests corrigé (§ 7).

---

## 1. Compatibilité de l'étude #39 avec la nouvelle base

| Point de #39 | Sur la base | État |
|---|---|---|
| Aucune difficulté dans le moteur ; modificateurs (menu, `settings.json`, `--modifier`) comme modèle | inchangé [V] (`Content/Base/modifiers/modifiers.json`, `UserSettings.Modifier`) | **valable** |
| Fichiers optionnels par pack avec préréglages (`fairness.json`, `ground.json`) | désormais dans `main` [V] (`tools/Prototypes/action02`, `action03` à `action03e4`) ; un pack de plus, `impacts.json` (E3, E4) | **valable**, et même modèle pour `difficulty.json` |
| Gel : réaction, précision, vitesse de visée lues dans `EnemyBrain` | mêmes lectures [V] (`EnemyBrain.cs` : `VisionRange` l. 123, `CanSee` l. 334, `UpdateChase` l. 481, tirs l. 535 et 586) | **valable** ; numéros de ligne mis à jour |
| D admet une menace à `min(arme, VisionRange) + rayon du joueur` (R1) | identique [V] (`ThreatFraming.ReachOf`, `ThreatFraming.cs:122-131`) | **valable** |
| Un ennemi, même alerté, ne tire que s'il voit sa cible | identique [V] (`UpdateChase`, l. 481 et suivantes) | **valable** |
| Validateur : `duo.defender > 0` | identique [V] (`ContentValidator.cs:84`) | **valable** : O2 demande toujours du code |
| Duo : membre perdu → celui qui reste continue seul | identique [V] (`GroundSystem.SyncDuos`, `GroundSystem.cs:646`) | **valable** : base de D5 |
| Générateur propre au sol | identique [V] (`GroundSystem.cs:28`) | **valable** |
| Seuils de cadence de dégagement mesurés en E1 (pas 0,10) | **déplacés** par e4-15 (pas 0,15) [M] : voir § 1.1 | **à jour** ci-dessous |
| Marge écran → tir de D (0,13 à 0,32 s) | mesure de référence de #32, inchangée par l'intégration [M] (INTEGRATION-01, T5 « D en lutte ») | **valable** comme référence, à remesurer par niveau |
| — | **nouveau** : « rouge » du stress (E4), qui suit la part de jauge de l'adversaire et ajoute `dangerPair` contre un duo [V] (`StressMeter.cs:146-158`) | interaction ajoutée (§ 4.4) |
| — | **nouveau** : réglage joueur `StressRed` dans `UserSettings` [V] | modèle de persistance d'un réglage de prototype |

### 1.1 Seuils de référence sur la base (e4-15, IA à 2/s) [M]

Source : `docs/review/action-03-e4/README.md`, § 3, 40 graines par ligne.

| Cas | Cadence du joueur | Résultat e4-15 |
|---|---|---|
| Se défendre, latéral, mains nues | 3/s | libre, 1,61 s |
| Se défendre, à califourchon | 3/s | libre, 2,60 s |
| Perdre contre une brute, latéral | 4/s | achevé, 12,33 s |
| Duo (2 × 2/s) | 2/s | achevé, 5,46 s |
| Duo (2 × 2/s) | 3/s | **libre 100 %, 7,56 s** (E3 : indécis 100 %) |
| Duo (2 × 2/s) | 4/s | libre, 1,87 s |
| Égalité 2/s contre 2/s, latéral | 2/s | achevé 100 %, 39 s en moyenne |
| Se libérer d'un duo passif, au plafond | 10/s | 5 appuis, 0,41 s |

Ces seuils sont la référence du niveau **Normal**.

---

## 2. Mécanismes de difficulté concernés

### 2.1 Structure retenue (D1, D2, D9)

- Un fichier optionnel `difficulty.json` dans le pack d'essai **`tools/Prototypes/action04`**, chargé explicitement avec `integration01` (A1). Son intégration dans le pack ACTION définitif fera l'objet d'un mandat ultérieur. Sans lui, aucune ligne du système ne s'exécute et aucune entrée de menu n'apparaît (NOCT, SIGNAL : rien ne change).
- Quatre niveaux : `easy` (Facile), `normal` (Normal), `hard` (Difficile), `extreme` (Extrême). **Normal est l'identité** : à modificateur et style identiques, il joue pas à pas comme la base sans le fichier.
- Résolution à la création du monde, dans l'ordre : **individuel → style (ACTION-05, neutre tant qu'il n'existe pas) → difficulté → avantages joueur (neutre, D6)**. Les définitions partagées (`DefinitionSet`) ne sont jamais réécrites : le monde reçoit des **valeurs effectives** par personnage.
- Deux formes d'entrée par niveau : `scale` (coefficient sur une valeur individuelle) et `set` (remplacement d'une règle). Clé inconnue, borne dépassée ou paramètre gelé : erreur de validation.

### 2.2 Points d'application dans le moteur [V pour l'emplacement, H pour la forme]

| Domaine | Valeur effective à produire | Lue aujourd'hui par |
|---|---|---|
| Perception | `VisionRange`, `VisionAngle`, `HearingMultiplier`, `CloseDetectionRadius` | `EnemyBrain` (propriétés), et `ThreatFraming.ReachOf` pour `VisionRange` |
| Alerte | `AlertAlliesRadius`, `LoseTargetTime`, `SearchDuration` | `EnemyBrain` |
| Sol, par personnage | `Strength`, `Resistance`, `Endurance`, `PressRate`, `Reaction` | `GroundSettings.ValuesOf(actorId)` |
| Sol, règles | `getUp`, `fatigue`, `duo`, `positions` | `GroundSettings` (un objet par monde) |
| Duo strict (nouveau) | « défense nulle tant que deux prises valides » | `GroundSystem.DefenderStep` et `Exchange` |

`VisionRange` est déjà le produit `ai.visionRange × modifier.enemyVision` : la difficulté s'y ajouterait comme troisième facteur. D en hériterait automatiquement (portée effective, R1). Les modificateurs restent cumulables avec leurs effets propres (D8).

### 2.3 Ce qui ne bouge à aucun niveau (D3, D8, décisions précédentes)

- réaction, précision, vitesse de visée des ennemis (`reactionTime`, `aimErrorDegrees`, `turnSpeedDegrees`) : **×1 partout** (D3) ;
- létalité : dégâts des armes, points de vie, achèvement mortel (D8) ;
- durées d'assommement (portes, coups, contre-attaques), double immobilisation retirée (`duo.allowed`), pas de lutte e4-15, mécaniques de contre-attaque et de retournement ;
- variante D (paramètres de `fairness.json`), préparation des tirs de la variante C (non retenue, non activée), garde thermique, profils livrés ;
- score : aucun multiplicateur (D10) ; avantages joueur : aucun (D6).

### 2.4 Identité stricte du niveau Normal (correction R1-1)

Normal doit être **identique à la base intégrée** (`main` @ `fb9ce69`), à **style, modificateur, graines et environnement identiques** :

- **même chose sans fichier** : sans `difficulty.json`, aucune ligne du système ne s'exécute ; avec le fichier et `normal`, chaque valeur effective est **égale** (et non seulement proche) à la valeur de la base, parce que tous ses coefficients valent exactement 1 et qu'un coefficient 1 n'est pas appliqué du tout (aucune multiplication flottante, donc aucun arrondi) [H, à vérifier par T1] ;
- **aucune modification des définitions partagées** : `DefinitionSet`, `GroundSettings` et les définitions d'acteurs restent intactes ; les valeurs effectives vivent dans le monde créé, par personnage ;
- **aucun tirage aléatoire supplémentaire** : la résolution ne lit aucun générateur ; ni `_world.Random` ni le générateur du sol (`GroundSystem.cs:28`) ne voient un tirage de plus ou de moins ;
- **aucune modification du comportement du joueur**, à aucun niveau (§ 3.6) ;
- **avec chaque modificateur** : Normal + modificateur X doit être identique à la base + modificateur X (pas seulement sans modificateur) ;
- **environnement** : comparaisons sur la **même machine**, comme le fait `tools/ci/trace_references.py`, puisque l'anomalie ouverte #50 (15 empreintes sur 220 qui diffèrent entre machines) n'est pas résolue. Une divergence entre machines ne prouve rien sur Normal ; elle est rapportée sans être masquée.

---

## 3. Paramètres configurables

### 3.1 Leviers à sens unique (n'agissent que sur les ennemis) [V]

| Paramètre | Fichier source | Effet | Proposé |
|---|---|---|---|
| `ground.actors.<hostile>.pressRate` | `ground.json` | cadence de l'IA en lutte | **oui, levier principal** |
| `ground.actors.<hostile>.strength` | `ground.json` | poids de ses appuis | oui |
| `ground.actors.<hostile>.resistance` | `ground.json` | divise les appuis du joueur contre lui | oui |
| `ground.actors.<hostile>.endurance` | `ground.json` | fatigue plus lente | **×1 dans la première expérimentation** (R1-4) |
| `ai.alertAlliesRadius` | `enemies/*.json` | nombre d'ennemis alertés ensemble | oui |
| `ai.hearingMultiplier` | `enemies/*.json` | portée des bruits entendus | oui |
| `ai.loseTargetTime`, `searchDuration` | `enemies/*.json` | ténacité de la poursuite | **×1 dans la première expérimentation** (R1-4) |
| `ai.visionRange` | `enemies/*.json` | détection, **et portée admise par D** | baisse en Facile seulement (§ 4.1) |
| `ai.visionAngleDegrees` | `enemies/*.json` | détection de côté ; non lu par D | oui |
| `ai.closeDetectionRadius` | `enemies/*.json` | détection de près ; non lu par D | **×1 dans la première expérimentation** (R1-4) |
| `ground.actors.<hostile>.reaction` | `ground.json` | délai avant le premier appui de l'IA au sol | **gelé** (A3 : inclus dans D3), ×1 partout |

### 3.2 Règles communes (agissent sur les deux camps) [V]

| Règle | Effet d'un durcissement | Proposé |
|---|---|---|
| `getUp.presses` | le joueur **et les ennemis** mettent plus longtemps à se relever : avantage partiel au joueur qui renverse | **commun et inchangé** à tous les niveaux (A2) |
| `fatigue.*` | le joueur **et l'IA** se fatiguent pareil ; l'IA seule lâche d'elle-même | **commun et inchangé** à tous les niveaux (A2) |
| `duo.collectiveBonus`, `duo.start` | concerne seulement les ennemis en pratique (le joueur n'a pas d'allié), mais reste une règle commune | ×1 à tous les niveaux |
| `struggle.attackerStep/defenderStep` | e4-15 validé définitivement | **inchangé** |

### 3.3 Règle nouvelle : duo strict en Extrême (correction R1-2)

`duo.escapable` (nom provisoire) : `true` à tous les niveaux sauf Extrême, `false` en Extrême (D4, O2).

#### 3.3.1 Ce que le code tient aujourd'hui pour un duo [V]

Il n'existe **qu'une** définition de la validité d'un duo : celle de `GroundSystem.SyncDuos` (`GroundSystem.cs:646-667`). Un duo (`Duo` : victime, `Leader`, `Assistant`, `FormedAt`) reste **entier** seulement si, à cet instant :

1. la victime est en état `BeingExecuted` et son `Executioner` est le `Leader` ;
2. le `Leader` et l'`Assistant` se désignent l'un l'autre comme `ExecutionPartner` ;
3. le `Leader` est en état `Executing` et son exécution n'est pas terminée (`!ExecutionFinished`) ;
4. l'`Assistant` est en état `Executing` et vise la même victime (`ExecutionTarget == victime`) ;
5. **distance de placement** : seulement quand `SyncDuos` est appelé avec `leash: true` **et** que le duo existe depuis au moins `SettleTime` = **0,5 s** (`GroundSystem.cs:652, 676`), un membre plus loin que `duo.leash` (30 u) de sa place est sorti de l'exécution (`EndExecution`), ce qui rompt la condition 3 ou 4.

**Rupture** [V] : si une condition manque, le duo est retiré de la liste. Si la victime est encore tenue, l'évènement `DuoBroken` est émis et **celui qui reste continue seul** (`GroundSystem.cs:661-666`). Si c'est le `Leader` qui est parti et que l'`Assistant` a repris la victime, `EndStruggles` fait de l'`Assistant` l'attaquant d'une lutte un contre un (`GroundSystem.cs:436-441`). `SyncPair` aligne `Struggle.Assistant` sur le duo (`GroundSystem.cs:681-693`) : **`Struggle.Assistant` non nul équivaut à « duo entier » au moment de la synchronisation**.

**Ordre dans un pas de simulation** [V] (`GameWorld.Step`, `GameWorld.cs:105-153` ; `GroundSystem.Update`, l. 320-345 ; `Settle`, l. 415-420) :

| Ordre | Étape | Effet sur le duo |
|---|---|---|
| 1 | `Ground.Update` : `Tick`, puis `SyncDuos(leash: true)` | rupture par état ou par distance (après 0,5 s) |
| 2 | `SyncStruggles` → `EndStruggles` (`SyncPair`) puis `StartStruggles` | `Struggle.Assistant` aligné ; reprise par l'assistant |
| 3 | `SchedulePress`, `GetUpPress`, puis `Exchange` de chaque lutte | appuis comptés, jauge |
| 4 | combat : coups, exécutions, projectiles, armes au sol | un membre touché quitte `Executing` |
| 5 | `Ground.Settle` : `SyncDuos(leash: false)` puis `EndStruggles` | rupture constatée **dans le même pas**, sans laisse |

#### 3.3.2 Règle proposée, sans seconde définition [H]

- La règle se lit **dans `Exchange`, et seulement là** : si `duo.escapable` vaut `false` **et** que `struggle.Assistant` n'est pas nul, l'appui accepté du défenseur **ne fait pas reculer la jauge** (sa contribution `pull` vaut 0). Aucun autre code ne décide si les deux prises sont valides : c'est `SyncDuos` (étapes 1 et 5) et `SyncPair` (étape 2), tels qu'ils sont.
- **Deux prises valides** : `Exchange` applique la règle stricte. Le défenseur ne peut pas se dégager par ses seuls appuis.
- **Une seule prise** : un membre touché à l'étape 4 du pas *n* est retiré à l'étape 5 du même pas ; la lutte est ordinaire dès l'`Exchange` du pas *n + 1* (un pas, 8,3 ms à 120 Hz). Un membre sorti par la distance l'est à l'étape 1 du pas où il dépasse, donc avant l'`Exchange` de ce même pas. La jauge n'est pas modifiée par la rupture (`SyncPair` : « a second that leaves changes nothing on the gauge ») : la lutte ordinaire reprend **là où en était la jauge**.
- **Aucune prise** : l'exécution est interrompue, la victime retombe au sol (cause `release`) ; c'est la libération ordinaire d'aujourd'hui.
- **Conséquence du délai de placement, à consigner** : pendant les 0,5 s qui suivent la formation d'un duo, la distance n'est pas vérifiée. Un duo encore en train de se placer compte donc déjà comme deux prises valides. C'est la logique existante retenue par A6 ; elle n'est pas changée.

#### 3.3.3 Appuis du défenseur sans effet : fatigue, image et son

Ce que fait le code aujourd'hui pour un appui accepté du défenseur [V] : il est compté par la limite de cadence (`Accept`, l. 785-798), coûte de l'endurance (`Tire`, l. 800 et 895), incrémente `DefenderPresses`, date `LastDefenderPress` (impulsion de la jauge dans `GroundHud`, l. 260), et émet `StruggleExchange` avec `DefenderPressed`. La charte d'impacts E3 y répond par un mouvement « Oppose » et le rythme sonore (`ImpactDirector.OnExchange`, l. 243-258). Le rouge (E4) monte avec la part de jauge de l'adversaire et `dangerPair` contre un duo.

Proposition pour la première expérimentation [H], qui n'ajoute **aucune règle de fatigue ni aucun retour nouveau** (A2, décisions E3/E4 préservées) :

| Aspect | Proposition | Raison |
|---|---|---|
| Cadence | l'appui reste accepté ou retenu comme aujourd'hui | aucune règle de cadence nouvelle |
| Fatigue | l'appui **coûte de l'endurance comme aujourd'hui** | fatigue commune inchangée (A2) ; effet : un joueur qui s'acharne arrive plus fatigué au duel si une prise cède |
| Jauge | inchangée par l'appui (seule différence) | règle O2 |
| Image et son | `StruggleExchange` émis comme aujourd'hui : mouvement « Oppose », rythme, impulsion de la jauge | retours E3 et E4 préservés ; le joueur voit qu'il lutte |
| Rouge | inchangé : la part de jauge adverse et `dangerPair` le font monter | rouge E4 préservé |

Point à observer en réception, sans le trancher ici : un retour « appui inefficace » distinct serait une **nouveauté de présentation**, donc un arbitrage séparé ; il n'est pas proposé.

### 3.4 Matrice de départ proposée (valeurs d'essai, à mesurer)

| Levier | Facile | **Normal** | Difficile | Extrême |
|---|---|---|---|---|
| Réaction, précision, visée (gel D3) | ×1 | ×1 | ×1 | ×1 |
| Létalité, assommements, e4-15, D | inchangés | inchangés | inchangés | inchangés |
| `pressRate` des ennemis au sol (2/s en Normal) | ×0,75 | ×1 | ×1,25 | ×1,5 |
| `strength` des ennemis au sol | ×0,9 | ×1 | ×1,1 | ×1,2 |
| `resistance` des ennemis au sol | ×0,9 | ×1 | ×1 | ×1,1 |
| `alertAlliesRadius` | ×0,75 | ×1 | ×1,25 | ×1,5 |
| `hearingMultiplier` | ×0,8 | ×1 | ×1,15 | ×1,3 |
| `visionRange` (lue par D) | ×0,85 | ×1 | ×1 | ×1 |
| `visionAngleDegrees` | ×0,9 | ×1 | ×1,1 | ×1,2 |
| `endurance` des ennemis au sol | ×1 | ×1 | ×1 | ×1 |
| `loseTargetTime` | ×1 | ×1 | ×1 | ×1 |
| `searchDuration` | ×1 | ×1 | ×1 | ×1 |
| `closeDetectionRadius` | ×1 | ×1 | ×1 | ×1 |
| `reaction` au sol (gel, A3) | ×1 | ×1 | ×1 | ×1 |
| Duo | échappable | échappable | échappable | **non échappable tant que deux prises valides** |
| Relèvement, fatigue (communs) | inchangés | inchangés | inchangés | inchangés (A2) |
| Modificateurs | cumulables, effets propres (D8) | idem | idem | idem |

Statut (A7) : **valeurs initiales d'expérimentation**, acceptées comme telles, **pas des réglages définitifs**.

Effets attendus à mesurer [H] : en Difficile, l'IA à 2,5/s rapproche le seuil de dégagement d'un adversaire seul de 3/s vers 4/s ; en Extrême, à 3/s, vers 4 à 5/s ; le duo strict impose de l'éviter ou de l'interrompre.

### 3.5 Bornes, valeurs demandées et valeurs effectives (correction R1-4)

Pour chaque paramètre réglable :

- **valeur demandée** = valeur individuelle × coefficient du style (neutre) × coefficient de difficulté × (pour la vision) coefficient du modificateur ;
- **valeur effective** = valeur demandée **plafonnée** dans ses bornes. Les deux sont journalisées et exposées aux tests ; un plafonnement est signalé une fois par partie dans le journal.

| Paramètre | Coefficient admis par le validateur | Borne de la valeur effective [H] |
|---|---|---|
| `pressRate` | 0,5 à 2 | au plus `presses.maxPerSecond` (10/s), déjà imposé par le moteur à toute cadence ; au moins 0,5/s |
| `strength`, `resistance` | 0,5 à 2 | > 0 |
| `alertAlliesRadius` | 0 à 2 | ≥ 0 |
| `hearingMultiplier` | 0,5 à 2 | > 0 |
| `visionRange` | 0,5 à **1** (A5 : pas de hausse) | > 0 ; D en hérite (§ 4.1) |
| `visionAngleDegrees` | 0,5 à 1,5 | au plus 360° |
| Paramètres gelés ou fixés à ×1 en R1 | **exactement 1** | — |

**Interactions avec les modificateurs** (D8) [V pour le point de lecture, H pour la forme] : le seul paramètre réglable que les modificateurs touchent aussi est `visionRange` (`enemyVision`, « Shadow » ×0,6). Les deux coefficients se **multiplient** dans la même valeur effective, et le plafond s'applique au produit. Exemple : « Shadow » en Facile, 430 × 0,6 × 0,85 = 219 unités ; portée admise par D min(900, 219) + 10 = 229. Les autres effets des modificateurs (`spread`, `damageTaken`, `executionSpeed`, `moveSpeed`, `allowFirearms`, `startingWeaponId`) ne concernent que le joueur ou les armes et ne sont **jamais** lus ni modifiés par la difficulté.

### 3.6 Le joueur ne peut pas être touché par un coefficient destiné aux ennemis (correction R1-4)

Constat [V] :

- les valeurs au sol se résolvent **par identifiant de définition** : `GroundSettings.ValuesOf(actorId)` complète la valeur propre par l'entrée **`default`** (`GroundSettings.cs:79-89`), et cette entrée `default` **s'applique aussi au joueur** (`player` n'a pas d'entrée propre dans les packs) ;
- la faction est portée par la **définition** (`Actor.Faction => Definition.Faction`, `Actor.cs:65`) ; aucun niveau ne la redéfinit par instance ;
- les paramètres d'IA (`ai`) ne sont lus que par un `EnemyBrain` ; le joueur n'en a pas.

Règles proposées [H] :

1. **jamais de coefficient sur une entrée de données** (ni `default`, ni une définition) : les coefficients s'appliquent à la **résolution, par instance d'acteur** ;
2. un coefficient « ennemis » s'applique à un acteur seulement s'il est **hostile au joueur** (`actor.IsHostileTo(world.Player)`) et **n'est pas le joueur** (`!actor.IsPlayer`) ;
3. la lecture au sol passe d'une clé de définition à une **valeur par acteur** (`ValuesOf(Actor)`), pour que deux acteurs de même définition mais de rôles différents ne partagent pas une valeur ajustée ;
4. tests : T8 (toutes les valeurs effectives du joueur égales à la base, à chaque niveau) et mutation « coefficient appliqué à l'entrée `default` ».

---

## 4. Interactions

### 4.1 Caméra dynamique D

- **Portée effective (R1, arbitrée)** [V] : D admet une menace jusqu'à `min(portée de l'arme, VisionRange) + rayon du joueur`. Un coefficient de vision passe donc directement dans D, comme le modificateur « Shadow » (vision 430 → 258, portée admise 440 → 268).
- **Risque en hausse de vision** [H] : à ×1,3, un garde verrait à 559 unités, et D admettrait un tireur jusqu'à 569. La vue la plus large de D fait 800 unités de haut (`maxViewHeight`), soit 400 au-dessus et au-dessous du joueur, plus en largeur sur un écran large. Des tireurs admis pourraient alors ne plus tenir à l'écran. D'où la proposition : **pas de hausse de vision en première version** ; la hausse passe par l'angle, l'ouïe et l'alerte, que D ne lit pas.
- **Réduction en Facile (A5)** : ×0,85 réduit la portée admise par D (garde : 440 → 376 unités ; avec « Shadow » : 268 → 229). À **mesurer** : moins de dézooms, et aucun tir hors écran (T6, T6c).
- **Marge de référence** [M] : 0,13 à 0,32 s entre l'apparition à l'écran et le tir, sur les scènes de #32. Le gel garde la réaction, mais la marge est **à remesurer à chaque niveau** (T6), parce que la portée effective, les trajectoires et le nombre de menaces changent.
- **Nombre de menaces** : plus d'alerte → plus d'ennemis en poursuite → plus de dézooms. C'est voulu ; à mesurer (premiers tirs hors écran à 0 %).

### 4.2 Préparation des tirs

- Variante C de l'E0 (préparation de visée, enveloppe d'engagement) : présente dans `main`, **non retenue, non active** (D par défaut). La difficulté ne l'active pas et ne touche à aucun de ses paramètres [H].
- En D, le tir part au rythme de la réaction gelée ; aucune préparation n'est ajoutée ou retirée par niveau.

### 4.3 Comportements de l'IA

- Aucun levier ne touche au pathfinding (IA-02B préservé) ni au choix du comportement (`guard`, `patrol`, `ambush`). D7 : pas de paramètre d'agressivité nouveau.
- L'alerte partagée et la ténacité (`loseTargetTime`, `searchDuration`) changent **combien** et **combien de temps** les ennemis poursuivent, pas **comment** ils visent.
- Déterminisme [V] : les coefficients ne changent pas le nombre de tirages du générateur du monde, tant qu'ils ne créent ni n'ôtent d'événement aléatoire. Mais un ennemi alerté plus tôt suit un autre chemin : les traces divergent légitimement hors Normal. Seul **Normal** doit reproduire les traces de référence.

### 4.4 Combat au sol E4-15

- Les seuils du § 1.1 sont la référence Normal. Les coefficients `pressRate`, `strength` et `resistance` les déplacent ; ils sont à remesurer avec les sondes E4 (`Action03E4Probes`), niveau par niveau.
- **Égalités** [M] : à cadence égale, e4-15 penche vers l'attaquant (latéral 100 % achevé en 39 s ; à califourchon 35 % achevé en 30 s). Une IA plus rapide en Difficile accentue cette pente ; à mesurer.
- **Rouge du stress** [V] : le danger suit la part de jauge adverse et ajoute `dangerPair` contre un duo. En Extrême, un duo strict pousse le danger vers son maximum jusqu'à l'interruption ; c'est cohérent, mais le joueur doit pouvoir distinguer « duo strict » de « lutte perdue » (à vérifier en réception manuelle).
- **Retournement, contre-attaques** : inchangés. Une IA plus forte gagne plus souvent ses luttes, donc subit moins de contre-attaques ; effet indirect à mesurer.
- **Duo strict** : règle, ordre et retours détaillés au § 3.3.
- **Duo strict et interruptions** (D5) : sources physiques existantes seulement (balle d'un autre ennemi avec `friendlyFire.projectiles`, explosion, porte, objet lancé par le joueur avant d'être plaqué) [H : sources à mesurer une à une en E4]. Aucune source nouvelle.

---

## 5. Risques de régression et d'équilibrage

| Risque | Nature | Parade proposée |
|---|---|---|
| Normal diffère de la base | régression | T1 : traces T1 à T3 d'INTEGRATION-01 identiques avec `normal` et sans fichier, sur la même machine (`tools/ci/trace_references.py`) |
| Un paramètre gelé est modifié par un niveau ou un mod | régression | validateur (clé gelée = erreur) et T2 |
| La difficulté s'applique au joueur | asymétrie | T8 (aucune valeur du joueur ne change) et mutation dédiée |
| Hausse de vision hors cadre D | équilibrage, lisibilité | vision ×1 en Difficile et Extrême ; T6d si un jour levé |
| Règle commune durcie qui aide aussi le joueur | équilibrage | relèvement et fatigue à ×1 (A2) |
| Égalités encore plus défavorables en Difficile | équilibrage | mesure dédiée (T4) |
| Duo strict perçu comme injuste | ressenti | réception manuelle ; interruption possible (D5) ; lisibilité du rouge |
| 15 empreintes de traces divergentes entre machines (anomalie ouverte de #49) | outillage | comparer sur la même machine, comme le fait déjà `trace_references.py` ; ne pas conclure d'une divergence entre machines |
| Segfault intermittent du smoke test macOS (anomalie ouverte) | outillage | ne pas l'attribuer à la difficulté sans reproduction ; rapporter séparément |
| Mod qui retire ou renomme un niveau sauvegardé | persistance | repli sur `normal` avec avertissement (T9) |

---

## 6. Découpage en lots

| Lot | Contenu | Effet de jeu | Tests clés |
|---|---|---|---|
| **E1 — Modèle et identité** | `difficulty.json` (chargement, fusion entre packs, validation, gel), résolution des valeurs effectives, niveau `normal` seul, pack d'essai `action04` | **aucun** | T1, T2, T10, T12 |
| **E2 — Choix et persistance** | ligne de menu (si le pack fournit le fichier), `--difficulty`, persistance **par profil**, application **entre les niveaux** (D10) | aucun en Normal | T9, T11 |
| **E3 — Leviers à sens unique** | perception, alerte, sol par personnage ; niveaux Facile, Difficile, Extrême sans duo strict ; scènes d'essai par niveau | oui (hors Normal) | T3, T4, T6, T7, T8 |
| **E4 — Duo strict en Extrême** | règle `duo.escapable`, définition de la prise valide, retour au duel, interruptions physiques | oui (Extrême) | T5, mutations ciblées |
| **E5 — Mesures et réglage** | campagne de mesures par niveau, propositions de valeurs, réception macOS du porteur | réglage | toutes |

Ordre : E1 → E2 → E3 → E4 → E5, un lot à la fois, arrêt pour essai et arbitrage après chacun. E1 et E2 ne changent rien au jeu : ils peuvent être relus sur leurs seuls tests.

---

## 7. Protocole de tests automatiques

Harnais existant : scènes déterministes, graines fixes, sondes inertes hors `PAIN_PROBE_OUT`, mutations par script, CI Linux, Windows et macOS (label `macos`), rendu réel T7 sous Xvfb (`tools/ci/check_render.py`).

| # | Test | Critère |
|---|---|---|
| T1 | Identité de Normal (§ 2.4) : traces T1 à T3 d'INTEGRATION-01 (a) sans fichier, (b) avec `normal`, (c) avec `normal` et chaque modificateur, contre la base avec le même modificateur ; mêmes graines, même machine ; compteurs de tirages des deux générateurs | empreintes et compteurs identiques ; anomalie #50 rapportée telle quelle |
| T2 | Gel : à chaque niveau et **avec chaque modificateur**, réaction, précision, vitesse de visée et réaction au sol effectives **avec la difficulté** comparées aux mêmes valeurs **sans la difficulté** (même modificateur) | écart nul ; les effets légitimes des modificateurs ne sont pas neutralisés |
| T3a | Monotonie **des coefficients** (données) : chaque coefficient varie dans le même sens de Facile à Extrême | contrôle du validateur, exact |
| T3b | Monotonie **des résultats mesurés** : seuil de dégagement, distance de détection, nombre d'alertés, par niveau, 40 graines | consignée avec dispersion ; une inversion est rapportée et analysée, pas masquée |
| T4 | Sol : tableaux du § 1.1 refaits par niveau (40 graines, cadences 2 à 10/s, égalités) | consignés ; Normal identique à E4 |
| T5 | Duo strict (E4) : (a) Extrême, joueur 3 à 10/s contre deux voyous : 0 % de sortie ; (b) un membre neutralisé à 1 s, l'autre tient : lutte de duel ordinaire, dégagement aux seuils d'un adversaire seul ; (c) plus aucune prise : libération ; (d) Facile, Normal, Difficile : le dégagement d'un duo **reste possible** au plafond de cadence (taux > 0 %), Difficile pouvant être plus dur que Normal ; (e) ordre : membre touché au pas *n* → lutte ordinaire au pas *n + 1* ; membre écarté → avant l'`Exchange` du même pas ; (f) duo formé depuis moins de 0,5 s : déjà strict ; (g) appuis inefficaces : fatigue et `StruggleExchange` comme aujourd'hui, jauge inchangée | tous verts |
| T6 | Caméra par niveau et par modificateur (dont « Shadow ») : premiers tirs hors écran, délai écran → tir, entrées brutales | 0 % hors écran ; marge consignée par niveau |
| T6a | `ReachOf` = `min(arme, VisionRange effective) + rayon` pour chaque ennemi armé, chaque niveau | égalité |
| T6b | Aucun tir au-delà de `ReachOf` du tireur, ennemis déjà alertés compris | 0 cas |
| T6c | Bascule de vision : un garde à 350 u, vision de base puis Facile, puis « Shadow », puis « Shadow » en Facile | admis ou non selon la portée effective ; aucun tir quand non admis |
| T6d | Vision augmentée (configurations résiduelles de #39) : **non utilisée en R1** (A5), mais la sonde reste pour tout essai futur ; menaces opposées lointaines | part des premiers tirs hors écran mesurée et consignée |
| T6e | Configurations résiduelles de #39 (§ 4.3) à chaque niveau : garde de dos, lignes de vue non identiques, vitre, modes `weapon` et `unlimited` | comportements consignés ; les anciennes mesures (0,13 à 0,32 s) servent de référence, **pas de garantie** |
| T7 | Symétrie **du moteur** : joueur et rival avec **caractéristiques effectives et cadences identiques** (coefficients neutralisés de part et d'autre), joueur défend / rival défend | issues égales (écart d'un pas au plus, comme E4) |
| T8 | Joueur : aucune valeur effective du joueur (sol, déplacement, armes) ne change à aucun niveau, y compris quand l'entrée `default` du sol est la sienne (§ 3.6) | égalité |
| T8b | Bornes : coefficient hors plage refusé ; produit modificateur × difficulté plafonné ; valeurs demandée et effective exposées | erreur ou plafond attendu |
| T9 | Persistance par profil : aller-retour, ancien fichier, niveau inconnu, profil sans difficulté ; choix au menu principal et en fin de niveau ; redémarrage d'un niveau (A4) | conservé ; Normal ; Normal + avertissement ; aucune entrée ; aucun changement pendant un niveau ; le redémarrage garde la difficulté active |
| T10 | Mods : ajout, complément, retrait de niveau ; conflit | fusion attendue ; avertissement |
| T11 | Opt-in : NOCT, SIGNAL, profils livrés, instantané thermique, `Content/` et `Mods/` | inchangés |
| T12 | Validateur : clé inconnue, paramètre gelé, borne, `duo.allowed` dans un niveau | erreur |
| T13 | Rendu réel (T7 d'INTEGRATION-01) avec chaque niveau sur la scène combinée | capture valide, HUD, aucune erreur |

Mutations à prévoir (complétées en R1) : coefficient appliqué à l'entrée `default` ; règle stricte lue ailleurs que dans `Exchange` ou sur une seconde définition du duo ; appui inefficace qui ne coûte plus d'endurance ou n'émet plus `StruggleExchange` ; rupture qui remet la jauge à zéro ; plafond non appliqué au produit modificateur × difficulté ; coefficient 1 appliqué par multiplication (identité flottante) ; difficulté appliquée au joueur ; coefficient oublié dans `ReachOf` ou dans `CanSee` ; paramètre gelé accepté ; Normal non neutre ; duo strict qui survit à la perte d'un membre ; libération totale au lieu du retour au duel ; persistance globale au lieu de par profil ; tirage aléatoire ajouté à la résolution.

## 8. Protocole de réception manuelle (macOS)

Pour chaque lot à effet de jeu, sur la scène combinée `i01_combinee`, puis sur `a03e2_duo` et une scène caméra (`a02_hall`) :

1. lancer chaque niveau (`--difficulty easy|normal|hard|extreme`) avec le même pack et la même scène ;
2. Normal : aucune différence perceptible avec la base (caméra, lutte, rouge, sons) ;
3. Facile, Difficile : la lutte contre un voyou se gagne plus ou moins facilement ; la caméra reste lisible ; aucun tir ne part d'un ennemi hors de l'écran ;
4. Extrême : un duo ne se quitte pas en pressant (les appuis restent visibles et audibles, la fatigue s'accumule) ; un tiers qui neutralise un des deux rend la lutte jouable ; le rouge reste lisible ;
5. changer de difficulté au menu principal et sur l'écran de fin de niveau ; vérifier qu'aucun changement n'est possible pendant un niveau ; redémarrer un niveau : la difficulté reste ; quitter, relancer : le choix est conservé dans ce profil, pas dans un autre ;
6. combiner avec un modificateur (« Shadow », « Armored ») : effets propres conservés.

Les commandes exactes seront données dans le rapport de chaque lot.

---

## 9. Arbitrages A1 à A7 (tranchés le 21 décembre 2026)

| # | Décision du porteur |
|---|---|
| A1 | Pack expérimental `tools/Prototypes/action04`, chargé explicitement avec `integration01`. Intégration au pack ACTION définitif : mandat ultérieur. |
| A2 | Relèvement et fatigue **communs**, sans modification selon la difficulté. |
| A3 | Réaction au sol **incluse dans le gel D3** : le délai avant le premier appui reste inchangé. |
| A4 | Choix au **menu principal** et sur **l'écran de fin de niveau** ; aucun changement pendant un niveau ; un redémarrage conserve la difficulté active. |
| A5 | Vision à ×1 en Difficile et Extrême ; **mesurer** l'effet de sa réduction en Facile sur la caméra D. |
| A6 | Logique **existante** de validité du duo, avec les précisions du § 3.3. |
| A7 | Matrice du § 3.4 acceptée **en entier** comme valeurs initiales d'expérimentation, non comme réglages définitifs. |

Restent ouverts, sans être demandés : un retour « appui inefficace » distinct (§ 3.3.3), à n'envisager que si la réception le réclame.

## 10. Vérifications faites pour cette proposition

- Base : `fb9ce69366c49e399719b8387185b2f68619407b` (merge commit de #49 ; arbre identique à la tête validée `18bd1a2`, vérifié par un `git diff` vide) ; contenu comparé à la tête validée de #49 (`18bd1a2`).
- Lectures citées aux lignes de la base. Aucune mesure nouvelle ; les mesures [M] viennent des rapports d'ACTION-03/E4 et d'INTEGRATION-01/E1.
- Le diff ne contient que ce fichier.
- R1 : relecture sur `fb9ce69` de `GroundSystem` (`Update`, `Settle`, `SyncDuos`, `Strayed`, `SettleTime`, `EndStruggles`, `SyncPair`, `Exchange`, `Accept`, `Tire`), `GameWorld.Step`, `GroundSettings.ValuesOf`, `Actor.Faction`, `ImpactDirector.OnExchange`, `GroundHud`, `PlayScreen` (redémarrage, niveau suivant). Aucune mesure nouvelle.

## 11. Révision R1 : matrice de traçabilité

| Demande (21/12/2026) | Où elle est traitée | Réponse |
|---|---|---|
| A1 pack `action04` avec `integration01` | § 2.1, § 9 | consigné |
| A2 relèvement et fatigue communs, inchangés | § 3.2, § 3.4, § 9 | consigné |
| A3 réaction au sol gelée | § 3.1, § 3.4, § 9, T2 | consigné, ajouté au test de gel |
| A4 choix menu principal et fin de niveau, rien pendant un niveau, redémarrage conservé | § 8 (5), § 9, T9 | consigné, testé |
| A5 vision ×1 en Difficile/Extrême, mesurer Facile sur D | § 3.5 (borne ≤ 1), § 4.1, T6c | consigné, mesure prévue |
| A6 logique existante du duo | § 3.3 | défini sur `SyncDuos`, sans seconde définition |
| A7 matrice = valeurs initiales | § 3.4 | consigné |
| R1-1 identité stricte de Normal (style, modificateurs, graines, environnement ; définitions intactes ; aucun tirage ; joueur inchangé ; sans fichier) | § 2.4, T1, T8 | précisé ; T1 étendu à chaque modificateur et aux compteurs de tirages |
| R1-2 prise valide : relations victime / leader / assistant | § 3.3.1 (1, 2, 4) | décrit sur le code |
| R1-2 états d'exécution | § 3.3.1 (1, 3, 4) | décrit |
| R1-2 rupture des prises | § 3.3.1 (rupture), § 3.3.2 | décrit ; jauge conservée |
| R1-2 `SettleTime` 0,5 s avant la distance | § 3.3.1 (5), § 3.3.2, T5(f) | décrit, conséquence consignée, testé |
| R1-2 ordre duo / lutte | § 3.3.1 (tableau), § 3.3.2, T5(e) | décrit, testé |
| R1-2 pas de seconde définition | § 3.3.2 | règle lue seulement dans `Exchange` via `struggle.Assistant` ; mutation dédiée |
| R1-2 deux prises : pas de dégagement ; une : lutte ordinaire immédiate ; aucune : libération | § 3.3.2, T5(a)(b)(c) | consigné |
| R1-2 appuis inefficaces : fatigue, image, son | § 3.3.3, T5(g) | proposé sans nouveauté |
| R1-3 T2 sans neutraliser les modificateurs | § 7, T2 | corrigé |
| R1-3 T3 coefficients / résultats | § 7, T3a, T3b | scindé |
| R1-3 T5(d) | § 7, T5(d) | « taux de Normal ou mieux » supprimé ; possible mais plus dur |
| R1-3 T7 à valeurs effectives identiques | § 7, T7 | corrigé |
| R1-3 T6d et résiduels de #39, mesures non garanties | § 7, T6c, T6d, T6e | réintroduits |
| R1-4 `endurance`, `loseTargetTime`, `searchDuration`, `closeDetectionRadius` à ×1 | § 3.1, § 3.4 | ajoutés à ×1 |
| R1-4 bornes, modificateurs, demandé / effectif | § 3.5, T8b | ajouté |
| R1-4 pas d'effet sur le joueur via une définition partagée | § 3.6, T8 | constat `default` ; règle par instance et hostilité |
| À préserver : D1-D10, D, E4-15, létalité, assommements, contre-attaques, retournements, sons, tremblements, rouge, NOCT, SIGNAL | § 2.3, § 3.3.3, T11 | inchangés |
| À préserver : anomalies ouvertes (#50, #51, #52) sans masquer leurs résultats | § 2.4, § 5, T1 | rapportées telles quelles |

