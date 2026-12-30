# ACTION-04 — Proposition actualisée du système de difficulté (sur la base commune INTEGRATION-01)

Mandat : point 5 du mandat de clôture d'INTEGRATION-01/E1 (porteur, 18 décembre 2026) : reprendre l'étude de la PR #39, vérifier sa compatibilité avec la nouvelle base commune et produire une proposition actualisée. **Aucune implémentation avant validation de cette proposition par l'orchestrateur.**
Base : `main` après la fusion de #49, au SHA `fb9ce69366c49e399719b8387185b2f68619407b` (merge commit de #49 ; arbre identique à la tête validée `18bd1a2`, vérifié par un `git diff` vide). Branche documentaire `claude/action-04-proposition`.
Révision **R1** (21 décembre 2026) : validation de principe du porteur, arbitrages A1 à A7 tranchés, quatre corrections demandées avant implémentation. Toutes sont reprises ici ; la **matrice de traçabilité** est au [§ 11](#11-révision-r1--matrice-de-traçabilité).
Révision **R2** (22 décembre 2026) : réception d'E2, énoncés complets de T-2, T-3, T-5, E3-1 et E3-2, nouvel arbitrage **E3-3** (un ennemi assommé peut contester son exécution en Difficile et en Extrême), recensement des différences entre les quatre niveaux. Base de lecture : `main` @ `d41fbe6b061f03f8165077e9be9a4f7be496519d` (fusion de #57 ; `src/`, `tests/` et `tools/` identiques à la tête réceptionnée `7484016`). Ajouts : § 3.7 à 3.10, § 9.2 à 9.4, § 12. 
Révision **R3** (22 décembre 2026) : orientation du porteur pour Extrême, **E3-6** (plusieurs coups de poing avant la chute) et **E3-7** (préparer les classes d'ACTION-05). Ajouts : § 3.11, 3.12, 9.5, 9.6 et 13. **La révision la plus récente l'emporte.** **L'implémentation d'E3 attend la validation de R3 par le porteur.** *(Validée ensuite ; E3a est fusionné, E3b est en réception.)*
Mise à jour du **24 décembre 2026** (mandat E3b R1/R2) : freinage au coup de poing, chien, décisions pour E3c-E0 et ACTION-05. Ajout : **§ 3.13**, qui l'emporte sur le § 3.11 et sur les tableaux en cas d'écart.
Mise à jour du **24 décembre 2026, 13:03 UTC** (mandat E3b-R3) : joueur à deux coups, Difficile à deux coups, chancellements par niveau, arrêt complet, attente de l'ennemi. Ajout : **§ 3.14**, qui liste les décisions remplacées et **l'emporte sur les § 3.11 et 3.13**.
Mise à jour du **30 décembre 2026** (mandat E3b-R4) : R3 réceptionné ; en Facile et Normal, un seul appui exécute un humain à terre. Ajout : **§ 3.15**, qui l'emporte sur ce qui précède.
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
- **R3** : Extrême se distingue par des **règles** (coups de poing qui n'abattent plus d'un coup, ennemi assommé qui lutte, puis duo strict) et non par une cadence d'appui plus haute. Une valeur de **stabilité**, séparée des points de vie et de l'assommement, est comparée à la **puissance de frappe** (§ 3.11). Les futures classes agiront sur les mêmes valeurs, par la couche « style » déjà prévue (§ 3.12). Trois arbitrages tranchés par le porteur (§ 9.6) : quatre coups, chancellement de 0,3 s, coefficients de lutte adoucis.
- **R2** : en Difficile et en Extrême, un ennemi assommé lutte contre son exécution au corps à corps, sans se réveiller pour autant (§ 3.8) ; les coefficients du sol n'agissent **que dans la lutte** (§ 3.7) ; les quatre niveaux sont comparés et mesurés (§ 3.9) ; deux arbitrages complémentaires, E3-4 et E3-5, tranchés A (§ 9.4).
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
| Sol, par personnage, **en lutte seulement** (E3-1, E3-2 ; § 3.7) | `Strength`, `Resistance`, `PressRate` (`Endurance` et `Reaction` restent à ×1) | `GroundSystem.ValuesOf(Actor)` |
| Sol, contestation d'une exécution par un ennemi assommé (E3-3 ; § 3.8) | règle par niveau, portée par l'instance | `GroundSystem.Contests` |
| Sol, règles | `getUp`, `fatigue`, `duo`, `positions` | `GroundSettings` (un objet par monde) |
| Duo strict (nouveau) | « défense nulle tant que deux prises valides » | `GroundSystem.DefenderStep` et `Exchange` |

`VisionRange` est déjà le produit `ai.visionRange × modifier.enemyVision` : la difficulté s'y ajouterait comme troisième facteur. D en hériterait automatiquement (portée effective, R1). Les modificateurs restent cumulables avec leurs effets propres (D8).

### 2.3 Ce qui ne bouge à aucun niveau (D3, D8, décisions précédentes)

- réaction, précision, vitesse de visée des ennemis (`reactionTime`, `aimErrorDegrees`, `turnSpeedDegrees`) : **×1 partout** (D3) ;
- létalité : dégâts des armes, points de vie, achèvement mortel (D8) ;
- **conditions** (E3-2) et durées d'assommement (portes, coups, contre-attaques), temps de relèvement (E3-1). Un ennemi assommé le reste jusqu'au bout, même quand il conteste son exécution (E3-3, § 3.8) ;
- double immobilisation retirée (`duo.allowed`), pas de lutte e4-15, mécaniques de contre-attaque et de retournement ;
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
| `ground.actors.<hostile>.pressRate` | `ground.json` | cadence de l'IA **en lutte seulement** (E3-1) | **oui, levier principal** |
| `ground.actors.<hostile>.strength` | `ground.json` | poids de ses appuis **en lutte seulement** (E3-2) | oui |
| `ground.actors.<hostile>.resistance` | `ground.json` | divise les appuis du joueur contre lui, **en lutte seulement** (E3-2) | oui |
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
| Létalité, conditions et durées d'assommement, e4-15, D | inchangés | inchangés | inchangés | inchangés |
| **Ennemi assommé qu'on exécute au corps à corps** (E3-3) | ne conteste pas | **ne conteste pas** | **conteste** | **conteste** |
| **Coups de poing pour faire tomber un voyou ou un garde** (E3-6) | 1 | **1** | 1 | **4** (E3-8) |
| **Coups de poing pour faire tomber un chien** (§ 3.13) | 1 | **1** | 2 | 2 |
| Vitesse conservée par un ennemi frappé au poing (§ 3.13, essai) | 0 % | **0 %** | 10 % | 20 % |
| `pressRate` des ennemis, en lutte (2/s en Normal) | ×0,75 | ×1 | ×1,25 | **×1,25** (E3-10 ; ×1,5 en A7) |
| `strength` des ennemis, en lutte | ×0,9 | ×1 | ×1,1 | **×1,1** (E3-10 ; ×1,2 en A7) |
| `resistance` des ennemis, en lutte | ×0,9 | ×1 | ×1 | ×1,1 |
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

Cadence et force d'Extrême adoucies par le porteur (E3-10, § 9.6). Il ne reste, en lutte, qu'un écart de résistance avec Difficile : la différence d'Extrême vient des **règles**.

Statut (A7) : **valeurs initiales d'expérimentation**, acceptées comme telles, **pas des réglages définitifs**.

Effets : R1 prévoyait un seuil de dégagement contre un adversaire seul allant de 3/s vers 4/s en Difficile, et vers 4 à 5/s en Extrême. **R2 l'a mesuré** (§ 3.9.3) : contre un voyou à mains nues, 3/s suffit encore en Difficile ; en Extrême, avec les coefficients d'E3-10, 4/s suffit (il fallait entre 4 et 6/s avec ceux d'A7). Contre un couteau ou une brute, il faut davantage. Le duo strict (E4) impose d'éviter le duo ou de l'interrompre.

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

### 3.7 Portée exacte des coefficients du sol (E3-1, E3-2)

État actuel [V] : `GroundSystem.ValuesOf(Actor)` rend les valeurs réglées partout où il est lu. Cadence, force et résistance débordent donc de la lutte (rapport E1, § 7 bis). E3 doit fermer ces deux débordements :

| Lecture | Aujourd'hui | En E3 |
|---|---|---|
| `SchedulePress`, rôle `Attacking` ou `Defending` | cadence réglée | **cadence réglée** |
| `SchedulePress`, rôle `Floor` (relèvement) | cadence réglée | **cadence de la définition** (E3-1) |
| `AttackerStep`, `DefenderStep` (lutte) | force et résistance réglées | **force et résistance réglées** |
| `OnKnockedDown` (`minForceRatio`) | force et résistance réglées | **force et résistance de la définition**, pour l'auteur du coup comme pour la victime (E3-2) |

Conséquences :

- « valeur de la définition » veut dire **sans la couche difficulté**. Quand les classes existeront, leur couche « style » s'appliquera aussi au relèvement et à l'assommement (§ 3.12) : E3-1 et E3-2 portent sur la difficulté, pas sur les classes ;
- un voyou laissé seul se relève à tous les niveaux comme en Normal : 1,66 s après une chute consciente, 4,26 s après une porte en bois [M, § 3.9.3] ;
- aucun coup n'assomme plus, ni moins, selon le niveau. Le cas limite existe : une brute en Extrême aurait eu, avec la matrice d'A7, une force de 1,25 × 1,2 = 1,5, soit exactement le seuil (1,375 depuis E3-10) de `melee:unarmed`. Ses poings tuent dans les packs actuels, donc rien ne se verrait, mais un mod pourrait l'atteindre ;
- le test d'E1 `The_floor_rules_press_at_the_tuned_rate` affirme l'inverse d'E3-1 (relèvement accéléré). Il sera **remplacé** en E3 par le test T14, et ce remplacement sera signalé dans le rapport. C'est le seul test existant dont l'attendu change à notre connaissance.

### 3.8 Exécution d'un ennemi assommé (E3-3)

#### 3.8.1 Ce que fait le code aujourd'hui [V]

- `GroundSystem.Contests` refuse la lutte à une victime inconsciente (`StateOf(victim).Conscious`). Les coups d'exécution tombent alors seuls ou à l'appui, et le dernier tue. Contre un voyou assommé : 0,1 s au couteau, 0,6 s au plus tôt à mains nues (mise en place 0,2 s puis trois coups).
- `Contests` est lu à trois endroits, qui doivent donner la même réponse : démarrage de la lutte (`StartStruggles`), maintien (`EndStruggles`) et suspension des coups automatiques (`Combat.UpdateExecutions`).
- Le compte à rebours d'assommement (`KnockedOutLeft`) continue pendant l'exécution (`Tick`). Un ennemi qui revient à lui avant le dernier coup lutte **déjà** en Normal : c'est conservé.
- Les autres refus passent avant la conscience : tir à bout portant (`contestShots: false`), victime blessée (`woundedStruggle: false`), lutte coupée par les réglages.

#### 3.8.2 Règle

> En Difficile et en Extrême, un ennemi hostile au joueur conteste une exécution au corps à corps **même assommé**. La contestation ne met pas fin à l'assommement.

- Réglage par niveau dans `rules` de `difficulty.json`, nom provisoire `execution.contestKnockedOut`, faux par défaut. Le chargeur le **refuse** pour Normal (identité) et pour Facile (E3-3).
- La règle est résolue par **instance**, comme les coefficients (§ 3.6) : jamais pour le joueur, un allié ou un neutre. Le joueur assommé ne conteste toujours pas, à aucun niveau.
- Elle change **une seule condition**, la dernière de `Contests`. Aucune nouvelle lutte, aucun nouvel état, aucune durée.
- Une fois la lutte ouverte, elle suit les règles existantes, avec les coefficients du niveau : c'est ce qui distingue Difficile d'Extrême.

#### 3.8.3 Conséquences, point par point

| Sujet | Comportement en Difficile et en Extrême |
|---|---|
| **Conscience** | L'ennemi reste assommé pendant la lutte ; le compte à rebours continue au même rythme. S'il arrive à zéro en pleine lutte, l'ennemi revient à lui, la jauge ne bouge pas et la lutte continue sans nouveau délai de réaction. |
| **Hors exécution** | Rien ne change : assommé, il ne bouge pas, ne frappe pas et ne presse pas pour se relever. |
| **Début de la lutte** | À la fin de la mise en place de l'attaquant, comme contre une victime consciente. Le premier appui de l'ennemi vient après sa réaction au sol, gelée (0,3 s ; chien 0,2 s). Attendre un premier coup est impossible : couteau, machette et batte tuent au premier. |
| **Systématique** | La contestation a toujours lieu, sans tirage au sort. Le joueur peut l'anticiper et les parties restent reproductibles. |
| **Jauge de départ** | Celle de la position (0,3 en latéral, 0,5 à califourchon), la même que pour un ennemi conscient (**E3-4**, A). |
| **L'ennemi perd** | Coup final et mort par les règles existantes : même létalité, même score (500). |
| **L'ennemi gagne** | Le joueur subit la contre-attaque existante : à genoux 3 s en latéral ; projeté et assommé 2 s à califourchon, ou à genoux 3 s s'il n'y a pas la place de le projeter. L'ennemi reste au sol. |
| **Relèvement après sa victoire** | Pas de relèvement instantané. Il finit son assommement (**E3-5**, A), puis fait l'effort existant d'un appui. Il est debout environ 0,65 s après la fin de son assommement (0,25 s de délai, 0,3 s de réaction, 0,1 s pour se lever), contre 0,4 s pour un vainqueur conscient. |
| **Retournement** | Refusé tant qu'il est assommé : le motif `unconscious` de `ReversalBlock` existe déjà et la contre-attaque ordinaire s'applique. Sans ce refus, il se relèverait d'un coup. S'il est revenu à lui, la règle ordinaire vaut. Le retournement reste coupé par défaut hors scènes d'essai. |
| **Nouvelle tentative** | Permise dès que le joueur a récupéré (durée de la contre-attaque + 0,5 s, délai existant). L'ennemi conteste de nouveau avec une jauge neuve. Aucune immunité, aucun compteur. |
| **Blessures** | Un ennemi blessé qui rampe ne conteste toujours pas. Les coups parés ne font aucun dégât. La blessure à la jambe (10 % en latéral) ne touche pas le joueur, dont la définition ne prévoit pas de blessure. |
| **Armes du joueur** | Le poids de l'arme s'applique (couteau 1,35, batte 1,25). Un **tir à bout portant** avec une arme chargée n'est pas contesté ; une arme à feu vide sert de masse et l'est. |
| **Arme de l'ennemi** | Il l'a lâchée en tombant (règle existante). Il lutte et se relève sans arme, puis peut en ramasser une par son comportement ordinaire. |
| **Le joueur lâche prise** | Lutte finie, l'ennemi garde le reste de son assommement et devra faire l'effort complet (3 appuis). |
| **Joueur touché, tué ou assommé** | Lutte interrompue, l'ennemi retombe au sol et garde le reste de son assommement. |
| **Ennemi touché par un tiers** | Dégâts et mort ordinaires ; la lutte s'arrête s'il meurt. |
| **Endurance** | Chaque appui fatigue comme aujourd'hui. L'ennemi assommé ne presse pas avant la lutte, donc il l'aborde reposé, sauf lutte récente. |
| **Bruit pour les autres ennemis** | Les coups parés n'émettent aucun bruit dans la simulation ; seul le coup final en émet. L'exécution n'est pas plus bruyante, mais elle dure plus longtemps, donc le joueur reste exposé. |
| **Animations et sons** | Poses, mouvements et sons de lutte existants. Le HUD montre déjà la jauge du joueur, et au-dessus de l'ennemi les étoiles et la barre d'assommement : le joueur voit donc un ennemi assommé qui se débat. Aucun asset nouveau. À juger à l'essai. |
| **Caméra D, rouge** | Non touchés. Le rouge ne monte pas quand le joueur attaque. |
| **Exécution par un rival** | La règle tient à la victime : un ennemi assommé conteste aussi si un personnage d'un autre camp l'exécute. |

#### 3.8.4 Ce que l'assommement garde d'utile

- L'ennemi reste immobile et désarmé : après une porte en bois, il est au sol 4,26 s, contre 1,66 s après une chute consciente [M].
- **Les coups ordinaires et les balles atteignent un corps au sol** [V] (`ResolveMelee`, `bulletsHitDowned: true`). Une batte, un couteau ou un tir le tue donc sans exécution ni lutte, à tous les niveaux. C'est la règle actuelle ; E3-3 ne concerne que l'exécution et ne la change pas. En pratique, la lutte s'impose surtout au joueur **à mains nues**, dont les poings ne tuent pas.
- Même s'il gagne, il reste au sol jusqu'à la fin de son assommement (E3-5).

### 3.9 Différences de gameplay entre les quatre niveaux

#### 3.9.1 Ce que le joueur constate

| Situation | Facile | **Normal** | Difficile | Extrême |
|---|---|---|---|---|
| Être repéré | de moins loin, sous un angle plus étroit | référence | même distance, angle plus large | même distance, angle encore plus large |
| Faire du bruit | entendu de moins loin | référence | de plus loin | d'encore plus loin |
| Un ennemi donne l'alerte | moins d'alliés prévenus | référence | plus d'alliés | encore plus |
| Une fois repéré : réaction, précision, visée | identiques | référence | identiques | identiques |
| Dégâts, points de vie, armes | identiques | référence | identiques | identiques |
| Faire tomber un voyou à coups de poing | un coup | **un coup** | **deux coups** (§ 3.14) | **quatre coups** (E3-6) |
| Être renversé à coups de poing | deux coups | **deux coups** | deux coups | deux coups (§ 3.14) |
| Faire tomber un chien à coups de poing | un coup | **un coup** | deux coups | deux coups (§ 3.13) |
| Achever un chien à terre | mort dès la prise | **mort dès la prise** | mort dès la prise | mort dès la prise (§ 3.13) |
| Exécuter un ennemi **conscient** | un appui (§ 3.15) | **un appui** (§ 3.15) | lutte plus dure | proche de Difficile, l'ennemi résiste un peu mieux |
| Exécuter un ennemi **assommé** | un appui, sûr | **un appui, sûr** | **il lutte** | **il lutte**, un peu plus résistant |
| Se dégager d'un ennemi seul | plus facile | référence | plus dur | proche de Difficile |
| Se dégager d'un duo | plus facile | possible dès 3/s | dès 4/s | dès 6/s en E3 ; **impossible en pressant seul** à partir d'E4 |
| Temps de relèvement, assommements, fatigue | identiques | référence | identiques | identiques |
| Avantage donné au joueur | aucun | aucun | aucun | aucun |

#### 3.9.2 Valeurs effectives par ennemi (matrice du § 3.4)

Ordre : Facile / **Normal** / Difficile / Extrême. Calcul sur les définitions livrées et le pack du sol.

| Valeur | Voyou | Garde | Chien | Brute |
|---|---|---|---|---|
| Vision (unités) | 340 / **400** / 400 / 400 | 365,5 / **430** / 430 / 430 | 306 / **360** / 360 / 360 | 323 / **380** / 380 / 380 |
| Angle de vue (°) | 117 / **130** / 143 / 156 | 108 / **120** / 132 / 144 | 144 / **160** / 176 / 192 | 108 / **120** / 132 / 144 |
| Ouïe (multiplicateur) | 0,8 / **1** / 1,15 / 1,3 | 0,8 / **1** / 1,15 / 1,3 | 1,28 / **1,6** / 1,84 / 2,08 | 0,8 / **1** / 1,15 / 1,3 |
| Rayon d'alerte (unités) | 90 / **120** / 150 / 180 | 120 / **160** / 200 / 240 | 0 partout | 0 partout |
| Cadence en lutte (appuis/s) | 1,5 / **2** / 2,5 / 2,5 | 1,5 / **2** / 2,5 / 2,5 | 2,25 / **3** / 3,75 / 3,75 | 1,5 / **2** / 2,5 / 2,5 |
| Force en lutte | 0,9 / **1** / 1,1 / 1,1 | 0,9 / **1** / 1,1 / 1,1 | 0,72 / **0,8** / 0,88 / 0,88 | 1,125 / **1,25** / 1,375 / 1,375 |
| Résistance en lutte | 0,9 / **1** / 1 / 1,1 | 0,9 / **1** / 1 / 1,1 | 0,72 / **0,8** / 0,8 / 0,88 | 1,125 / **1,25** / 1,25 / 1,375 |

Le chien et la brute n'alertent personne aujourd'hui ; un coefficient ne change rien à zéro. La brute ne peut pas être renversée, donc E3-3 ne la concerne pas. La créature ne peut pas être exécutée.

#### 3.9.3 Mesures au sol sur le moteur actuel [M]

Méthode : moteur de `7484016` **sans modification**, coefficients de la matrice appliqués par le modèle d'E1, e4-15, 40 graines par ligne, arrêt à 30 s. Résultats complets : `mesures/spec_e3_niveaux_7484016.txt` (matrice d'A7) et `mesures/spec_e3_niveaux_extreme_1.25_1.1_1.1.txt` (**Extrême retenu en E3-10**, colonne ci-dessous) ; sonde : `mesures/sonde_spec_e3.cs.txt`.

La victime mesurée est **consciente**. Avec la jauge de départ inchangée (E3-4, A), un ennemi assommé jouera la même lutte ; la règle E3-3 elle-même n'est pas codée et reste à mesurer en E3.

**Le joueur exécute un voyou** (temps moyen jusqu'à l'issue) :

| Cas | Cadence du joueur | Facile | **Normal** | Difficile | Extrême |
|---|---|---|---|---|---|
| Latéral, mains nues | 3/s | achevé, 1,92 s | **achevé, 3,51 s** | indécis à 97 % après 30 s | l'ennemi se dégage, 20,12 s |
| idem | 4/s | achevé, 1,26 s | **achevé, 1,81 s** | achevé, 2,95 s | achevé, 4,33 s |
| idem | 6/s | achevé, 0,84 s | **achevé, 0,97 s** | achevé, 1,02 s | achevé, 1,34 s |
| Califourchon, mains nues | 3/s | achevé, 1,24 s | **achevé, 2,60 s** | achevé, 10,95 s | indécis 80 %, l'ennemi se dégage 20 % |
| idem | 4/s | achevé, 0,76 s | **achevé, 1,33 s** | achevé, 1,65 s | achevé, 2,33 s |
| Califourchon, couteau | 3/s | achevé, 0,67 s | **achevé, 1,01 s** | achevé, 1,34 s | achevé, 2,60 s |
| idem | 4/s | achevé, 0,51 s | **achevé, 0,76 s** | achevé, 1,01 s | achevé, 1,01 s |

**Le joueur se défend** :

| Cas | Cadence du joueur | Facile | **Normal** | Difficile | Extrême |
|---|---|---|---|---|---|
| Voyou à mains nues, latéral | 3/s | libre, 0,67 s | **libre, 1,61 s** | libre, 2,60 s | indécis après 30 s |
| idem | 4/s | libre, 0,26 s | **libre, 0,81 s** | libre, 1,01 s | libre, 1,01 s |
| idem | 6/s | libre, 0,17 s | **libre, 0,51 s** | libre, 0,51 s | libre, 0,51 s |
| Voyou au couteau, à califourchon | 4/s | libre, 1,18 s | **libre, 1,81 s** | libre 27 %, indécis 42 %, l'ennemi lâche 30 % | achevé, 12,83 s |
| idem | 6/s | libre, 0,67 s | **libre, 0,67 s** | libre, 0,78 s | libre, 1,34 s |
| Brute, latéral | 4/s | libre, 0,76 s | **achevé 97 %, 12,33 s** | achevé, 3,91 s | achevé, 3,17 s |
| idem | 6/s | libre, 0,51 s | **libre, 0,67 s** | libre 95 %, 1,61 s | achevé 92 %, 8,66 s |
| Duo à mains nues | 3/s | libre, 1,97 s | **libre, 7,56 s** | achevé, 6,46 s | achevé, 4,32 s |
| idem (Extrême sans duo strict) | 4/s | libre, 1,26 s | **libre, 1,87 s** | libre, 6,19 s | achevé 95 %, 20,99 s |
| idem (Extrême sans duo strict) | 6/s | libre, 0,67 s | **libre, 0,94 s** | libre, 1,02 s | libre, 1,54 s |

Lecture :

- **Normal** reproduit les seuils de référence du § 1.1 : 1,61 s, 2,60 s, 7,56 s et 1,87 s.
- **Difficile** reste gagnable à 4/s contre un voyou à mains nues ou un duo, mais plus à coup sûr contre un couteau. La brute bat déjà le joueur à 4/s en Normal. À 3/s et à mains nues, une exécution latérale peut durer plus de 30 s sans vainqueur : le joueur peut lâcher prise. Le porteur a déjà accepté les égalités longues en E4 ; ici, elles touchent aussi l'ennemi assommé.
- **Extrême** (coefficients d'E3-10) : 4/s suffit contre un voyou à mains nues, comme en Difficile. Couteau, duo et brute battent le joueur à 4/s ; 6/s suffit contre les deux premiers, pas contre la brute. La matrice d'A7, plus dure, demandait entre 4 et 6/s contre un simple voyou : c'est ce qui a motivé E3-10.
- Un joueur rapide (8/s et plus) sent peu l'écart entre les niveaux.

### 3.10 Décisions techniques prévues pour E3 (réversibles)

| # | Décision | Raison |
|---|---|---|
| S-1 | La règle d'E3-3 est portée par l'instance de l'ennemi, avec ses valeurs réglées | même isolement du joueur qu'en R1-4 |
| S-2 | Contestation systématique, sans tirage | prévisible, aucune valeur nouvelle, déterminisme |
| S-3 | Règle lue dans `Contests` seulement | démarrage, maintien et coups automatiques ne peuvent pas se contredire |
| S-4 | Valable quel que soit l'attaquant | la règle décrit la victime |
| S-5 | Aucun signal visuel ou sonore nouveau | éléments existants suffisants a priori ; à juger en réception |
| S-6 | Extrême est livré en E3 **sans** duo strict, avec une mention dans le rapport et le guide | découpage déjà validé (§ 6) |

### 3.11 Résistance aux coups de poing en Extrême (E3-6)

*Remplacé en partie par le § 3.14 : le joueur à un coup, Difficile à un coup, le chancellement unique de 0,3 s.*

#### 3.11.1 Ce que fait le code aujourd'hui [V]

- Le poing (`unarmed`) fait **0 dégât** et porte un drapeau `knockdown` : le premier coup qui touche fait tomber tout personnage qui n'est pas `knockdownImmune`. Une touche toutes les 0,22 s au plus vite.
- Un personnage **étourdi** tombe au coup suivant, quel qu'il soit (`hitOnStunnedKnocksDown`). Étourdir au premier coup de poing suffirait donc à faire tomber au deuxième : la nouvelle règle doit en tenir compte.
- L'ennemi réplique vite. Au contact, un voyou frappe dès la moitié de sa réaction (0,125 s), et **son** poing fait tomber le joueur en un coup, à tous les niveaux.
- La brute est immunisée contre les chutes et les poings : rien ne change pour elle.

#### 3.11.2 Quatre notions séparées

| Notion | Question | Où elle vit | Effet d'E3-6 |
|---|---|---|---|
| **Puissance de frappe** (`impact`) | combien un coup déséquilibre-t-il ? | l'attaquant et son coup | **nouvelle valeur**, 1 pour un personnage standard |
| **Stabilité** (`balance`) | combien faut-il encaisser avant de tomber ? | la cible | **nouvelle valeur**, 1 pour un personnage standard ; coefficient d'Extrême |
| **Dégâts** | combien de points de vie ? | l'arme, `health` | **aucun** : 0 pour un poing, 100 points de vie comme avant |
| **Assommement** | la chute rend-elle inconscient ? | causes du sol (`minForceRatio`, durées) | **aucun** : décidé au moment de la chute, comme aujourd'hui |

`impact` est distinct de la **force** (`strength`), qui sert à la lutte et à la condition d'assommement. Un boxeur peut ainsi frapper fort sans lutter mieux.

#### 3.11.3 Règle

> Chaque coup de poing retire sa puissance à la stabilité de la cible debout. La cible tombe quand la stabilité est épuisée. Sinon, elle encaisse.

- **Nombre de coups** = stabilité / puissance, arrondi au-dessus. Avec la stabilité de 4 retenue en Extrême (E3-8) : personnage standard (puissance 1) **4 coups**, futur boxeur (puissance 2) **2 coups**. Un seul réglage par personnage et par niveau.
- **Niveaux** : la stabilité vaut 1 partout, multipliée par un coefficient `combat.balance`, qui n'existe qu'en Extrême. En Facile, Normal et Difficile, le coefficient est absent : **le code actuel s'exécute tel quel**, un coup suffit.
- **Qui** : les ennemis humains hostiles au joueur, donc voyou, garde et rival. Le chien reste à un coup (valeur d'essai modifiable ; **remplacé par le § 3.13** : deux coups en Difficile et Extrême), la brute reste immunisée. **Le joueur garde sa règle actuelle à tous les niveaux** : un coup le fait tomber (**remplacé par le § 3.14** : deux coups). Lui donner de la stabilité serait un avantage joueur (D6) ; ce sera possible par une classe.
- **Quels coups** : ceux de type `unarmed`. Portes, objets lancés, armes, tirs, contre-attaques et projections font tomber ou tuent comme aujourd'hui.
- **Oubli** : après 1,5 s sans coup reçu, la stabilité redevient entière. Elle l'est aussi quand le personnage se relève.
- **Cible à genoux ou étourdie par autre chose** : un coup de poing la fait tomber, comme aujourd'hui. Seul le chancellement causé par un poing est exempté de `hitOnStunnedKnocksDown`.
- **Cible en train d'exécuter quelqu'un** : le coup interrompt l'exécution, même s'il ne fait pas tomber (E3-9).

#### 3.11.4 Réaction à un coup encaissé

Retenu (E3-9, A) : la cible **chancelle 0,3 s**. Elle ne peut ni agir ni frapper, sans tomber ni lâcher son arme. C'est la durée que le moteur donne déjà par défaut à un personnage immunisé qui reçoit un coup de chute.

| Situation, voyou à mains nues | Calcul [C] | Résultat |
|---|---|---|
| Le joueur enchaîne sans traîner | un coup toutes les 0,22 s, chancellement de 0,3 s | le voyou tombe au quatrième coup, environ 0,71 s après le premier appui (contre 0,04 s en Normal ; 0,26 s pour un futur boxeur) |
| Le joueur est plus lent | riposte possible 0,3 + 0,125 + 0,04 = 0,465 s après un coup | environ **2,2 coups par seconde** suffisent : pas besoin de presser vite |
| Le joueur s'interrompt plus longtemps | au-delà de 0,465 s | le voyou riposte et le fait tomber |
| Deux ennemis | le second n'est pas tenu | il frappe pendant l'enchaînement : il faut les isoler, passer par une porte ou lancer un objet |

L'enchaînement est **borné** : la cible finit par tomber, donc elle ne peut pas être tenue sans fin. Sans chancellement (option B), un voyou réplique avant le deuxième coup et le combat à mains nues de face devient perdant.

Ces temps sont calculés, pas mesurés. Le recul du coup encaissé (environ 4 unités pour une portée de 27) devrait laisser la cible à portée ; à vérifier en E3.

#### 3.11.5 Conséquences sur le reste

| Sujet | Effet |
|---|---|
| **E3-2 et D8** | **Compatibles, pas d'arbitrage nécessaire.** E3-2 fixe les conditions d'**assommement**, E3-6 change la condition de **chute**, et seulement pour les poings, en Extrême. À chaque chute, assommement et durée se décident comme en Normal. Dégâts et points de vie ne bougent pas. Le test T15 compare donc **chute par chute**, et non le nombre de coups. |
| Après la chute | Un voyou frappé par un joueur standard tombe **conscient** (rapport de force 1, seuil 1,5) : l'exécution à mains nues passe par la lutte. |
| Alerte, bruit | Chaque coup alerte l'ennemi et fait son bruit actuel. Plus de coups, donc plus de risques d'être entendu. |
| Score | Les 100 points de chute sont donnés à la chute, une fois par ennemi, comme aujourd'hui. |
| Animations et sons | Son de poing et éclair existants à chaque coup, pose d'étourdissement existante. Aucun asset nouveau, aucune barre à l'écran. À juger à l'essai. |
| Hasard | Aucun tirage : même coup, même résultat. |

### 3.12 Préparer les classes (E3-7)

Rien de ce qui suit n'ajoute de classe, de menu ou de technique en E3. ACTION-05 garde son périmètre et ses arbitrages (A1 à A14 de cette étude, PR #40).

#### 3.12.1 Principe : une seule valeur, plusieurs couches

L'ordre des couches est déjà arbitré (D9) : **individuel, puis style, puis difficulté**. La couche style existe dans `DifficultyResolver`, neutre. E3 la prépare ainsi :

- toute valeur de combat se lit par **un seul point d'accès par personnage**, joueur compris ; aucune règle ne demande « est-ce un boxeur ? » ;
- la couche **style** pourra s'appliquer au joueur et aux ennemis ; la couche **difficulté** reste réservée aux ennemis hostiles ;
- chaque lecture dit quelles couches elle accepte. Relèvement et assommement : individuel et style, **sans** difficulté (E3-1, E3-2). Lutte et stabilité : les trois ;
- **une seule règle par mécanisme** : deux coups d'un boxeur et quatre coups d'un personnage standard viennent de la même division, pas de deux codes ;
- sans style, ou avec un style neutre, tout reste identique au pas près (exigence A2 d'ACTION-05).

#### 3.12.2 Ce qu'une classe pourra changer

| Domaine | Valeurs ou points d'entrée | Préparé en E3 | Reste à ACTION-05 |
|---|---|---|---|
| **Frappe** | `impact`, `balance`, chancellement | oui | techniques, enchaînements, portée, cadence, garde |
| **Lutte** (attaquer) | `struggle.attack`, `resistance`, `endurance` | oui, séparée du dégagement | valeurs par classe |
| **Dégagement** (se défendre) | `struggle.escape` | oui | valeurs par classe |
| **Prises** | position et jauge de départ, choix de la configuration | non, points d'entrée recensés (`StartStruggles`, `Plan`) | amenée au sol G1 (A7), désarmement (A6) |
| **Contre-attaques** | ordre de préférence par position | non, point d'entrée recensé (`ChooseCounter`, `ReversalBlock`) | préférences par style (A10) |

**Séparer attaque et dégagement.** Aujourd'hui la force sert aux deux : une classe qui se dégage bien exécuterait aussi mieux. E3 lirait deux valeurs, égales à la force tant que rien ne les distingue : aucun effet dans ce lot, mais une différence possible ensuite.

#### 3.12.3 Esquisses de différenciation [H]

Exemples pour vérifier que l'architecture suffit, **pas des réglages proposés**. Deux lignes viennent du porteur : le boxeur a l'avantage à la frappe (E3-6), le **jujitsu brésilien** sur les **coefficients de lutte** (précision du 22 décembre 2026, § 9.5). Les autres sont des hypothèses.

| | Frappe | Lutte | Dégagement | Prises et contre-attaques |
|---|---|---|---|---|
| Standard | 4 coups en Extrême | référence | référence | existantes |
| Boxeur | **2 coups** | référence | référence | cherche à rester debout |
| MMA | 4 coups | plus fort, moins que le jujitsu brésilien | plus fort, moins que le jujitsu brésilien | amenée au sol, préfère le retournement |
| Kung-fu | 4 coups, portée plus longue (techniques) | référence | référence | repousse, tient à distance |
| **Jujitsu brésilien** | 4 coups | **le plus fort** (porteur) | **le plus fort** (lecture proposée : la lutte vaut dans les deux sens) | cherche le sol ; à préciser dans ACTION-05 |

L'avantage du jujitsu brésilien passe par les valeurs de lutte existantes (force, résistance et, si besoin, endurance), multipliées par la couche style : aucune règle nouvelle. Pour le joueur, la cadence reste celle de ses appuis ; son avantage tient à l'effet de chaque appui, ce qui respecte l'orientation d'Extrême. Le point d'accès unique d'E3 suffit donc à l'accueillir, dès lors que ces valeurs se lisent aussi pour le joueur (T27).

**À trancher dans ACTION-05, sans bloquer E3** : le jujitsu brésilien ne figure pas dans l'ordre retenu (boxe, MMA, kung-fu). Il faudra décider si c'est une classe de plus et son rang, ou la forme que prend la partie sol du MMA.

Le duo strict d'E4 mérite attention : « impossible à quitter en pressant » s'applique-t-il à toutes les classes ? D4 dit oui aujourd'hui. Une exception par classe demanderait un arbitrage, à poser avec ACTION-05 et non maintenant.

#### 3.12.4 Extrême sans course à l'appui

Mesuré en R2 : avec la matrice d'A7, un voyou en Extrême se battait surtout à la cadence. Il fallait entre 4 et 6 appuis par seconde pour l'emporter, contre 3 en Normal. C'est ce que l'orientation demande d'éviter. Deux variantes d'Extrême mesurées sur le moteur inchangé, 40 graines, mains nues :

| Cas, à 4 appuis/s | Difficile | Extrême d'A7 (×1,5 / ×1,2 / ×1,1) | Variante ×1,25 / ×1,2 / ×1,1 | **Variante ×1,25 / ×1,1 / ×1,1** |
|---|---|---|---|---|
| Exécuter un voyou, latéral | achevé, 2,95 s | l'ennemi se dégage | achevé, 6,68 s | **achevé, 4,33 s** |
| Exécuter un voyou, à califourchon | achevé, 1,65 s | dégagé 55 %, indécis 45 % | achevé, 3,38 s | **achevé, 2,33 s** |
| Se dégager d'un voyou, latéral | libre, 1,01 s | libre 47 %, indécis 52 % | libre, 1,03 s | **libre, 1,01 s** |
| Se dégager d'un duo (sans la règle stricte) | libre, 6,19 s | achevé, 3,70 s | achevé, 10,52 s | **achevé 95 %, 20,99 s** |

Ordre des coefficients : cadence, force, résistance. La dernière variante garde un ennemi plus tenace qu'en Difficile, mais 4 appuis par seconde suffisent contre un ennemi seul à mains nues. Le duo, le couteau et la brute restent des menaces à éviter ou à interrompre. **Elle est retenue (E3-10).** Fichiers : `mesures/spec_e3_niveaux_extreme_1.25_*.txt`.

### 3.13 Décisions du porteur du 24 décembre 2026

#### 3.13.1 Livrées dans E3b (R1 et R2)

- **Décidé.** Un coup de poing encaissé debout interrompt l'action et freine la course de l'ennemi avant le recul, aux quatre niveaux. Le chien tombe en un coup en Facile et Normal, en deux en Difficile et Extrême. Il meurt dès que la prise à califourchon est acquise, sans lutte, aux quatre niveaux ; interrompue avant, il survit. Les prises latérales et les humains gardent leur lutte.
- **À l'essai.** Vitesse conservée de 0, 0, 10 et 20 % ; chancellement de 0,3 s ; recul actuel. *(Remplacés par le § 3.14, sauf le recul.)*
- **Conséquence.** Normal n'est plus strictement identique à la base **sur ces deux points**. Tout le reste l'est toujours, et chaque écart est rattaché à l'un d'eux.
- Mesures, recommandation et guide : `docs/review/action-04-e3b/README.md`, § 8 et 12.

#### 3.13.2 E3c-E0 : étude de la garde et de la parade (non commencée)

- À étudier : garde frontale, mobilité réduite pendant la garde, rupture de garde, parade synchronisée, contre-attaque **volontaire**.
- L'IA peut échouer, par mauvaise orientation ou mauvaise synchronisation. Pour le joueur, tout repose sur le placement et le moment.
- Probabilités, durées et commandes resteront expérimentales.

#### 3.13.3 ACTION-05 : feinte (non commencée)

- Réservée au **boxeur** et au **karatéka**, par une aptitude de leur profil.
- Joueur : à toutes les difficultés. IA : **en Extrême uniquement**.
- Boxeur : amorce courte de coup de poing. Karatéka : amorce d'une frappe ou d'un mouvement du corps, à plus grande distance.
- Une feinte ne fait **aucun dégât** et ne traverse pas automatiquement une garde maintenue.

### 3.14 Mandat E3b-R3 (porteur, 24 décembre 2026)

**Décisions antérieures explicitement remplacées :**

| Avant | Où | **Maintenant** |
|---|---|---|
| Un coup de poing fait tomber **le joueur**, à tous les niveaux ; lui donner de la stabilité serait un avantage joueur (D6) réservé aux classes | § 3.11.1, 3.11.3 | **Deux coups, aux quatre niveaux.** Stabilité de base 2, modifiable plus tard par une classe, jamais par les coefficients des ennemis. Exception à D6, décidée par le porteur |
| Un humain ennemi tombe en **un coup en Difficile** ; la stabilité n'existe qu'en Extrême | § 3.9.1, 3.11.3 | **Deux coups en Difficile.** Facile et Normal : un ; Extrême : quatre |
| Chancellement **unique de 0,3 s** (E3-9) | § 3.11.4, 3.13.1, 9.6 | À l'essai : humains 0,50 s en Difficile et 0,45 s en Extrême ; joueur 0,15 / 0,20 / 0,25 / 0,25 s ; chien 0,3 s, inchangé |
| Vitesse conservée de 0, 0, 10 et 20 %, ennemis seulement | § 3.13.1 | **Arrêt complet partout**, joueur compris. Recul inchangé |
| L'ennemi peut refrapper dès que son arme le permet | § 3.11.1 | Après un coup de poing qui laisse le joueur debout, **cet** ennemi attend **0,6 s** avant de refrapper (décision de 13:08 UTC) |

**Inchangé** : puissance de frappe, dégâts, assommement et force de lutte restent quatre notions séparées de la stabilité ; récupération après plus de 1,5 s ou après une chute ; règles du chien (§ 3.13.1) ; colosse ; armes, portes, objets lancés ; cadences, portée et IA.

**Conséquence.** Normal diffère de la base aussi quand **le joueur** reçoit un coup de poing. Mesures, limites et guide : `docs/review/action-04-e3b/README.md`, § 8 et 13.

E3c-E0, E4, E5 et ACTION-05 ne sont pas commencés ; aucune garde, parade, feinte ou classe n'est ajoutée.

### 3.15 Mandat E3b-R4 (porteur, 30 décembre 2026)

L'équilibrage du § 3.14 est **réceptionné** et préservé. R4 est livré, **à réceptionner**.

| Avant | Où | **Maintenant** |
|---|---|---|
| Exécuter un humain **conscient** ouvre une lutte, à tous les niveaux | § 3.9.1 | **Facile et Normal : un seul appui sur Espace** mène l'exécution à son terme, sauf abandon ou interruption. Difficile et Extrême : lutte inchangée |
| Exécuter un humain **assommé** à mains nues demande un appui par coup (ou une attente) en Facile et Normal | § 3.8 | un seul appui, à la cadence de l'arme |

**Inchangé** : la défense du joueur à terre aux quatre niveaux ; E3-3 (l'assommé lutte en Difficile et Extrême) ; le chien ; tirs, blessés, IA entre elles ; tous les réglages du § 3.14. L'abandon utilise la commande existante de lâcher prise. Conséquence : Normal diffère aussi de la base quand le joueur exécute un humain. Mesures, limites et guide : `docs/review/action-04-e3b/README.md`, § 8 et 14.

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

- Les seuils du § 1.1 sont la référence Normal. Les coefficients `pressRate`, `strength` et `resistance` les déplacent ; ils sont mesurés une première fois au § 3.9.3 et seront à remesurer en E3 sur le code livré.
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
| La règle d'E3-3 atteint Facile, Normal ou le joueur | régression | refus au chargement, règle par instance ; T1, T15, T16 |
| L'ennemi assommé se réveille ou se relève en gagnant | régression d'E3-3 | T17, T18 ; mutations dédiées |
| Exécuter un ennemi assommé devient inutile en Extrême à mains nues | équilibrage | mesuré au § 3.9.3 ; arbitrage E3-4 ; coups ordinaires et tirs toujours mortels au sol |
| Un ennemi tenu sans fin par des coups de poing | équilibrage | la stabilité s'épuise, donc il tombe ; test T23, contre un mur compris |
| Combat de face à mains nues perdu d'avance en Extrême | équilibrage | chancellement (E3-9) ; mesure T26 |
| Une future classe oblige à réécrire E3 | architecture | un seul point d'accès, essai avec un style de test (T27) |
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
| **E3a — Leviers à sens unique et ennemi assommé** | perception, alerte, sol par personnage **en lutte seulement** (E3-1, E3-2, § 3.7) ; contestation par un ennemi assommé (E3-3, § 3.8) ; niveaux Facile, Difficile, Extrême sans duo strict ; scènes d'essai par niveau, dont une avec un ennemi assommé | oui (hors Normal) | T1, T3, T4, T6, T7, T8, T14 à T20, T27 |
| **E3b — Coups de poing en Extrême** | puissance de frappe, stabilité et chancellement (E3-6, § 3.11) ; scènes d'essai à mains nues contre un et deux ennemis | oui (Extrême seul) | T1, T21 à T27 |
| **E4 — Duo strict en Extrême** | règle `duo.escapable`, définition de la prise valide, retour au duel, interruptions physiques | oui (Extrême) | T5, mutations ciblées |
| **E5 — Mesures et réglage** | campagne de mesures par niveau, propositions de valeurs, réception macOS du porteur | réglage | toutes |

E3 est **coupé en deux** en R3 : E3a touche le sol et la perception, E3b touche le coup lui-même. Chacun a son essai macOS, et un problème reste facile à attribuer. Le point d'accès unique du § 3.12 est posé en E3a.

Ordre : E1 → E2 → E3a → E3b → E4 → E5, un lot à la fois, arrêt pour essai et arbitrage après chacun. E1 et E2 ne changent rien au jeu : ils peuvent être relus sur leurs seuls tests.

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
| T14 | E3-1 : temps de relèvement d'un ennemi (chute consciente, porte, après une lutte gagnée) à chaque niveau | égal à Normal, aux tirages près ; cadence réglée en lutte |
| T15 | E3-2, chute par chute : pour chaque cause de chute, à chaque niveau, ennemi auteur ou victime, dont le cas limite de 1,5 | mêmes assommements et mêmes durées qu'en Normal |
| T16 | E3-3, qui conteste : ennemi assommé en Facile et Normal (non), Difficile et Extrême (oui) ; joueur, allié et neutre assommés (jamais) ; ennemi blessé, tir à bout portant (jamais) | tableau du § 3.8.3 |
| T17 | E3-3, conscience : assommement jamais raccourci ni prolongé par la lutte ; réveil en pleine lutte sans saut de jauge ni nouveau délai ; aucune action ni aucun appui hors lutte | durées exactes à un pas près |
| T18 | E3-3, victoire de l'ennemi : contre-attaque existante, retournement refusé tant qu'il est assommé, relèvement seulement après l'assommement et un appui, nouvelle tentative possible | durées exactes ; jauge de départ de la position (E3-4) |
| T19 | E3-3, interruptions : le joueur lâche, est touché, est tué ; un tiers touche ou tue l'ennemi ; un rival exécute | tableau du § 3.8.3 |
| T20 | E3-3, mesures : 40 graines, cadences 2 à 10/s, par arme et position, assommement de 2 à 3 s | taux et temps consignés, comparés au § 3.9.3 |
| T21 | E3-6, nombre de coups : Extrême, puissance 1, 1,5 et 2, stabilité 2, 3 et 4 ; Facile, Normal, Difficile | stabilité / puissance arrondi au-dessus ; un seul coup hors Extrême (deux en Difficile et pour le joueur depuis le § 3.14) |
| T22 | E3-6, séparation : points de vie intacts ; à chaque chute, même assommement et même durée qu'en Normal ; changer la force ne change pas le nombre de coups | égalité |
| T23 | E3-6, enchaînement : cadence maximale, contre un mur, deux attaquants | chute au nombre de coups prévu, aucune boucle |
| T24 | E3-6, oubli : pause juste sous et juste au-dessus de 1,5 s ; après un relèvement | reprise, puis remise à zéro |
| T25 | E3-6, exceptions : porte, objet lancé, matraque, cible à genoux, chien, brute, joueur frappé | comme en Normal |
| T26 | E3-6, mesures : joueur contre un voyou, un garde, deux voyous, de 2 à 4,5 coups/s, 40 graines | taux de victoire et temps consignés |
| T27 | E3-7 : styles de test (« frappe » : puissance 2 ; « lutte » : force et résistance plus hautes) sur le joueur puis sur un ennemi ; style neutre | seule la valeur visée change ; neutre identique au pas près |

Mutations ajoutées en R3 : stabilité active en Normal ou pour le joueur ; coup encaissé qui retire des points de vie ; chancellement qui fait tomber au coup suivant ; oubli jamais appliqué ; force utilisée comme puissance de frappe ; couche difficulté lue au relèvement ; couche style oubliée pour le joueur.

Mutations ajoutées en R2 : cadence réglée appliquée au relèvement ; force ou résistance réglée lue dans `OnKnockedDown` ; contestation accordée en Facile, en Normal ou au joueur ; contestation d'un tir ou par un blessé ; lutte qui remet l'assommement à zéro ; victoire qui réveille l'ennemi ; retournement permis à un ennemi assommé ; règle appliquée au démarrage mais pas au maintien.

Mutations à prévoir (complétées en R1) : coefficient appliqué à l'entrée `default` ; règle stricte lue ailleurs que dans `Exchange` ou sur une seconde définition du duo ; appui inefficace qui ne coûte plus d'endurance ou n'émet plus `StruggleExchange` ; rupture qui remet la jauge à zéro ; plafond non appliqué au produit modificateur × difficulté ; coefficient 1 appliqué par multiplication (identité flottante) ; difficulté appliquée au joueur ; coefficient oublié dans `ReachOf` ou dans `CanSee` ; paramètre gelé accepté ; Normal non neutre ; duo strict qui survit à la perte d'un membre ; libération totale au lieu du retour au duel ; persistance globale au lieu de par profil ; tirage aléatoire ajouté à la résolution.

## 8. Protocole de réception manuelle (macOS)

Pour chaque lot à effet de jeu, sur la scène combinée `i01_combinee`, puis sur `a03e2_duo` et une scène caméra (`a02_hall`) :

1. lancer chaque niveau (`--difficulty easy|normal|hard|extreme`) avec le même pack et la même scène ;
2. Normal : aucune différence perceptible avec la base (caméra, lutte, rouge, sons) ;
3. Facile, Difficile : la lutte contre un voyou se gagne plus ou moins facilement ; la caméra reste lisible ; aucun tir ne part d'un ennemi hors de l'écran ;
4. Extrême : un duo ne se quitte pas en pressant (les appuis restent visibles et audibles, la fatigue s'accumule) ; un tiers qui neutralise un des deux rend la lutte jouable ; le rouge reste lisible ;
5. ennemi assommé (E3-3), à mains nues puis au couteau : porte sur un voyou, puis exécution à chaque niveau. Facile et Normal : exécution sûre. Difficile et Extrême : il lutte, reste assommé s'il gagne, puis se relève après son assommement. Vérifier que la scène se comprend (étoiles, barre et jauge) et que l'assommement garde son intérêt ;
   Coups de poing (E3-6), Extrême, contre un puis deux voyous : compter les coups, vérifier que le chancellement se lit et qu'une pause laisse l'ennemi riposter. Normal : un seul coup, comme avant ;
6. changer de difficulté au menu principal et sur l'écran de fin de niveau ; vérifier qu'aucun changement n'est possible pendant un niveau ; redémarrer un niveau : la difficulté reste ; quitter, relancer : le choix est conservé dans ce profil, pas dans un autre ;
7. combiner avec un modificateur (« Shadow », « Armored ») : effets propres conservés.

Les commandes exactes seront données dans le rapport de chaque lot.

---

## 9. Arbitrages

### 9.1 A1 à A7 (tranchés le 21 décembre 2026)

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

### 9.2 Réception d'E2 et préparation d'E3 (tranchés le 22 décembre 2026)

Énoncés complets du formulaire de réception, présenté au porteur dans ChatGPT. Les neuf essais de réception d'E2 au SHA `7484016` sont validés.

| Arbitrage | Option A | Option B | Décision |
|---|---|---|---|
| **T-2** — Préférence indisponible | Conserver la préférence | La remplacer par Normal | **A** |
| **T-3** — Choix manuel après `--difficulty` | Le choix manuel devient prioritaire | La ligne de commande reste prioritaire | **A** |
| **T-5** — Touches sur l'écran de victoire | Flèches gauche/droite | Autres commandes | **A** |
| **E3-1** — Temps de relèvement des ennemis | Inchangé, coefficient limité à la lutte | Varie selon la difficulté | **A** |
| **E3-2** — Conditions d'assommement | Inchangées, force et résistance limitées à la lutte | Varient selon la difficulté | **A** |

T-2, T-3 et T-5 confirment le code d'E2 : rien à changer. E3-1 et E3-2 demandent le changement du § 3.7.

### 9.3 E3-3 — Exécution d'un adversaire assommé (tranché le 22 décembre 2026)

Option retenue par le porteur : **« Lutter même assommé »**.

- **Facile et Normal** : comportement actuel conservé. Un ennemi assommé ne conteste pas son exécution.
- **Difficile** : un ennemi assommé peut contester une tentative d'exécution au corps à corps et lutter pour se dégager.
- **Extrême** : même possibilité, avec les caractéristiques de lutte propres à cette difficulté.
- L'assommement doit rester utile. Un ennemi assommé ne reprend pas spontanément ses actions normales avant la fin de son assommement.
- La tentative d'exécution peut déclencher une réaction défensive lui permettant d'engager une lutte. S'il la gagne, les mécanismes existants de dégagement, de contre-attaque et de relèvement sont privilégiés.
- Ni relèvement instantané, ni nouvelle immunité.
- L'exception porte sur la possibilité de contester une exécution. Elle ne modifie ni les conditions générales d'assommement, ni leurs durées, ni la létalité, ni les règles d'éligibilité des exécutions.

E3-3 remplace, pour ce seul point, la ligne « assommements inchangés à tous les niveaux » de R1 (D8). Le reste de D8 tient. Traduction dans le moteur : § 3.8.

### 9.4 E3-4 et E3-5 (tranchés le 22 décembre 2026)

**Décision du porteur : A pour les deux.** Conservés tels quels en R3.

| # | Question | Option A (**retenue**) | Option B (écartée) |
|---|---|---|---|
| **E3-4** | Avec quelle jauge commence la lutte d'un ennemi assommé ? | **La même que pour un ennemi conscient** (0,3 en latéral, 0,5 à califourchon). Aucune valeur nouvelle ; l'intérêt de l'assommement tient au temps passé au sol et aux coups ordinaires, toujours mortels. | **Une avance pour l'attaquant**, par exemple +0,15 (valeur d'essai). |
| **E3-5** | L'ennemi assommé gagne la lutte : que devient le reste de son assommement ? | **Il continue.** L'ennemi reste au sol jusqu'au bout, puis se relève par un appui. Lecture stricte de « durées inchangées ». | **Il s'arrête.** L'ennemi est debout environ 0,4 s après sa victoire, comme un vainqueur conscient. |

Mesure pour E3-4, à mains nues en latéral : avec +0,15, Difficile à 4/s passe de 2,95 s à 2,27 s, et à 3/s de 97 % d'indécis à 92 % d'achevés (17,67 s en moyenne). Extrême à 4/s restait perdu ou indécis (matrice d'A7, avant E3-10). L'avance aide donc surtout en Difficile. A n'ajoute aucun réglage ; revenir à B demanderait un nouvel arbitrage.

### 9.5 E3-6 et E3-7 — Orientation d'Extrême (porteur, 22 décembre 2026)

Principe : toute la finesse du jeu s'exprime en Extrême, où les classes deviennent particulièrement utiles et différenciées. Extrême ne se résume ni à des coefficients plus élevés, ni à la nécessité d'appuyer plus vite.

- **E3-6, résistance aux coups de poing** : en Extrême, un ennemi ordinaire reçoit plusieurs coups de poing avant de tomber. Le nombre exact reste à déterminer. Puissance de frappe, résistance à la chute, dégâts et assommement sont distingués, sans augmenter artificiellement les points de vie. Un boxeur pourra faire tomber en deux coups un ennemi qui en demande davantage à un personnage standard. Paramètres configurables, valeurs expérimentales. Traduction : § 3.11.
- **E3-7, utilité des classes** : les mécaniques de difficulté préparent leur interaction avec les classes et styles d'ACTION-05 : frappe, lutte, dégagement, prises, contre-attaques. Les classes ne sont pas implémentées dans E3 ; l'architecture permet leur différenciation sans dupliquer les mécanismes. Traduction : § 3.12.
- **Précision du porteur (même jour)** : « Les coefficients de lutte seront à l'avantage de la classe qui fait du jujitsu brésilien ». Traduction : § 3.12.3. Aucune classe dans E3.
- Normal reste strictement identique au gameplay réceptionné. E3-4 et E3-5 sont conservés.

### 9.6 E3-8, E3-9 et E3-10 (tranchés le 22 décembre 2026)

**Décisions du porteur : E3-8 = B, E3-9 = A, E3-10 = A.** Les valeurs restent des valeurs d'essai.

| # | Question | Option A | Option B |
|---|---|---|---|
| **E3-8** | Combien de coups de poing font tomber un voyou ou un garde en Extrême ? | 3, et 2 pour un futur boxeur (puissance 1,5) | **Retenue : 4**, et 2 pour un futur boxeur (puissance 2) : l'écart entre classes est plus fort, mais le combat à mains nues plus risqué |
| **E3-9** | Que fait l'ennemi qui encaisse un coup sans tomber ? | **Retenue : il chancelle 0,3 s** (durée remplacée, § 3.14) : un enchaînement régulier le tient jusqu'à la chute, une pause le laisse riposter | Il est seulement repoussé : il peut riposter entre deux coups |
| **E3-10** | Quels coefficients de lutte en Extrême ? | **Retenue : adoucis** : cadence ×1,25, force ×1,1, résistance ×1,1. La difficulté vient des règles | Ceux d'A7 : ×1,5, ×1,2, ×1,1. Il faut presser nettement plus vite qu'en Normal |

E3-10 remplace, pour la cadence et la force en Extrême, les valeurs initiales acceptées en A7. **Aucun arbitrage ne reste ouvert avant E3 ; il manque la validation de la spécification.**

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
| A4 choix menu principal et fin de niveau, rien pendant un niveau, redémarrage conservé | § 8 (6), § 9, T9 | consigné, testé |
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

## 12. Révision R2 : matrice de traçabilité

| Demande (22/12/2026) | Où elle est traitée | Réponse |
|---|---|---|
| § 1 Consigner les énoncés complets de T-2, T-3, T-5, E3-1, E3-2 | § 9.2 ; renvois dans les rapports E1 (§ 7 bis) et E2 (§ 10) | consigné |
| E3-1, E3-2 : coefficients limités à la lutte | § 3.7, T14, T15 | lectures à changer identifiées |
| § 2 E3-3, énoncé | § 9.3 | consigné |
| E3-3 : états de conscience | § 3.8.3, T17 | l'assommement continue pendant et après la lutte |
| E3-3 : animations | § 3.8.3 | éléments existants, aucun asset |
| E3-3 : blessures | § 3.8.3, T16 | un blessé ne conteste pas |
| E3-3 : armes | § 3.8.3, T16 | tir à bout portant non contesté, poids des armes existant |
| E3-3 : interruptions | § 3.8.3, T19 | décrites une à une |
| E3-3 : contre-attaques | § 3.8.3, T18 | existantes ; retournement refusé tant qu'il est assommé |
| E3-3 : ni relèvement instantané, ni immunité | § 3.8.3, T18 | respecté (E3-5, A) |
| E3-3 : assommement utile | § 3.8.4, E3-4 | décrit |
| § 3 Différences entre les quatre niveaux | § 3.9 | recensées, chiffrées et mesurées |
| § 3 Nouveaux arbitrages | § 9.4 | E3-4 = A, E3-5 = A |
| § 3 Normal identique au gameplay réceptionné | § 2.4, § 3.8.2, T1 | règle refusée pour Normal, aucun code de jeu modifié par R2 |
| § 3 Ne pas commencer E4 ni E5 | § 6 | non commencés |
| § 4 Attendre la validation avant l'implémentation | en-tête | R2 ne contient que de la documentation et des mesures |

Vérifications de R2 : relecture à `d41fbe6` de `GroundSystem` (`Contests`, `StartStruggles`, `EndStruggles`, `Tick`, `SchedulePress`, `OnKnockedDown`, `BreakFree`, `Release`, `LetGo`, `ReversalBlock`), `Combat` (`UpdateExecutions`, `ContestedBlow`, `ResolveMelee`, `ApplyHit`), `Actor`, `EnemyBrain`, `GroundHud`, `ImpactDirector`, `StressMeter`, `DifficultyResolver` et des données livrées. Les conséquences d'E3-3 sont **déduites du code** : la règle n'a pas été implémentée, même à titre d'essai.

## 13. Révision R3 : matrice de traçabilité

| Demande (22/12/2026, orientation Extrême) | Où elle est traitée | Réponse |
|---|---|---|
| Extrême n'est pas une affaire de coefficients ou de vitesse d'appui | § 3.12.4, E3-10 | contradiction mesurée, coefficients adoucis |
| E3-6 : plusieurs coups avant la chute, nombre à déterminer | § 3.11.3, E3-8 | 4, tranché |
| E3-6 : puissance, chute, dégâts, assommement distingués | § 3.11.2, T22 | quatre notions, deux valeurs nouvelles |
| E3-6 : pas de points de vie artificiels | § 3.11.2, T22 | inchangés |
| E3-6 : boxeur en deux coups | § 3.11.3, T21, T27 | même règle, puissance 2 |
| E3-6 : paramètres configurables, valeurs expérimentales | § 3.11.3, 3.11.4 | stabilité, puissance, chancellement, oubli |
| Compatibilité avec E3-2 et D8 | § 3.11.5 | compatibles : chute et assommement sont deux conditions |
| E3-7 : préparer frappe, lutte, dégagement, prises, contre-attaques | § 3.12.2 | préparé ou point d'entrée recensé |
| Coefficients de lutte à l'avantage du jujitsu brésilien | § 3.12.3, T27 | par la couche style ; place de la classe à trancher dans ACTION-05 |
| E3-7 : pas de classes dans E3, pas de duplication | § 3.12.1, T27 | un point d'accès, style de test seulement |
| Normal strictement identique | § 3.11.3, T1, T21 | code actuel exécuté tel quel hors Extrême |
| E3-4 et E3-5 conservés | § 9.4 | inchangés |
| Proposition avant implémentation | en-tête, § 9.6 | aucun code de jeu modifié |

Vérifications de R3 : lecture à `d41fbe6` de `Combat.ApplyHit`, `TryMelee` et `ResolveMelee`, `Actor.Stun`, `EnemyBrain`, `DifficultyResolver`, `GroundSystem.OnKnockedDown` et des armes naturelles livrées ; étude ACTION-05/E0 à la tête de la PR #40. E3-6 n'est pas codé : ses temps sont calculés.
