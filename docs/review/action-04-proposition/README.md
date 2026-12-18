# ACTION-04 — Proposition actualisée du système de difficulté (sur la base commune INTEGRATION-01)

Mandat : point 5 du mandat de clôture d'INTEGRATION-01/E1 (porteur, 18 décembre 2026) : reprendre l'étude de la PR #39, vérifier sa compatibilité avec la nouvelle base commune et produire une proposition actualisée. **Aucune implémentation avant validation de cette proposition par l'orchestrateur.**
Base : `main` après la fusion de #49, au SHA `fb9ce69366c49e399719b8387185b2f68619407b` (merge commit de #49 ; arbre identique à la tête validée `18bd1a2`, vérifié par un `git diff` vide). Branche documentaire `claude/action-04-proposition`.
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
- **Arbitrages restants** : 7 points précis (§ 9), tous plus étroits que D1-D10 (emplacement du fichier, relèvement et fatigue communs ou par camp, « réaction » au sol, moment du choix entre niveaux, plafonds de vision, définition d'une « prise valide », valeurs d'essai de départ).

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

- Un fichier optionnel `difficulty.json` dans un pack ACTION. Sans lui, aucune ligne du système ne s'exécute et aucune entrée de menu n'apparaît (NOCT, SIGNAL : rien ne change).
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

---

## 3. Paramètres configurables

### 3.1 Leviers à sens unique (n'agissent que sur les ennemis) [V]

| Paramètre | Fichier source | Effet | Proposé |
|---|---|---|---|
| `ground.actors.<hostile>.pressRate` | `ground.json` | cadence de l'IA en lutte | **oui, levier principal** |
| `ground.actors.<hostile>.strength` | `ground.json` | poids de ses appuis | oui |
| `ground.actors.<hostile>.resistance` | `ground.json` | divise les appuis du joueur contre lui | oui |
| `ground.actors.<hostile>.endurance` | `ground.json` | fatigue plus lente | oui, avec prudence (égalités) |
| `ai.alertAlliesRadius` | `enemies/*.json` | nombre d'ennemis alertés ensemble | oui |
| `ai.hearingMultiplier` | `enemies/*.json` | portée des bruits entendus | oui |
| `ai.loseTargetTime`, `searchDuration` | `enemies/*.json` | ténacité de la poursuite | oui |
| `ai.visionRange` | `enemies/*.json` | détection, **et portée admise par D** | baisse en Facile seulement (§ 4.1) |
| `ai.visionAngleDegrees`, `closeDetectionRadius` | `enemies/*.json` | détection de côté et de près ; non lus par D | oui |
| `ground.actors.<hostile>.reaction` | `ground.json` | délai avant le premier appui de l'IA au sol | **à arbitrer** (A3, § 9) |

### 3.2 Règles communes (agissent sur les deux camps) [V]

| Règle | Effet d'un durcissement | Proposé |
|---|---|---|
| `getUp.presses` | le joueur **et les ennemis** mettent plus longtemps à se relever : avantage partiel au joueur qui renverse | **à arbitrer** (A2) : laisser commun et à ×1, ou créer une valeur par camp |
| `fatigue.*` | le joueur **et l'IA** se fatiguent pareil ; l'IA seule lâche d'elle-même | à ×1 en première version [H] |
| `duo.collectiveBonus`, `duo.start` | concerne seulement les ennemis en pratique (le joueur n'a pas d'allié), mais reste une règle commune | possible, à ×1 hors Extrême [H] |
| `struggle.attackerStep/defenderStep` | e4-15 validé définitivement | **inchangé** |

### 3.3 Règle nouvelle

`duo.escapable` (nom provisoire) : `true` par défaut ; `false` en Extrême (D4, O2). Tant que **deux prises valides** subsistent, les appuis du défenseur ne font pas reculer la jauge. Dès qu'il n'en reste qu'une, les règles ordinaires du duel s'appliquent ; libération complète seulement sans prise valide (D5). Une « prise valide » est à définir précisément (A6, § 9) ; proposition [H] : un attaquant en état `Executing` sur la victime, à sa place (dans `duo.leash`), non renversé, non étourdi, vivant, c'est-à-dire exactement la condition « duo entier » de `SyncDuos`.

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
| Duo | échappable | échappable | échappable | **non échappable tant que deux prises valides** |
| Relèvement, fatigue (communs) | ×1 | ×1 | ×1 | ×1 (A2) |
| Modificateurs | cumulables, effets propres (D8) | idem | idem | idem |

Effets attendus à mesurer [H] : en Difficile, l'IA à 2,5/s rapproche le seuil de dégagement d'un adversaire seul de 3/s vers 4/s ; en Extrême, à 3/s, vers 4 à 5/s ; le duo strict impose de l'éviter ou de l'interrompre.

---

## 4. Interactions

### 4.1 Caméra dynamique D

- **Portée effective (R1, arbitrée)** [V] : D admet une menace jusqu'à `min(portée de l'arme, VisionRange) + rayon du joueur`. Un coefficient de vision passe donc directement dans D, comme le modificateur « Shadow » (vision 430 → 258, portée admise 440 → 268).
- **Risque en hausse de vision** [H] : à ×1,3, un garde verrait à 559 unités, et D admettrait un tireur jusqu'à 569. La vue la plus large de D fait 800 unités de haut (`maxViewHeight`), soit 400 au-dessus et au-dessous du joueur, plus en largeur sur un écran large. Des tireurs admis pourraient alors ne plus tenir à l'écran. D'où la proposition : **pas de hausse de vision en première version** ; la hausse passe par l'angle, l'ouïe et l'alerte, que D ne lit pas.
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
| T1 | Identité de Normal : traces T1 à T3 d'INTEGRATION-01 avec `normal` et sans fichier, même machine | empreintes identiques |
| T2 | Gel : valeurs effectives de réaction, précision et visée de chaque ennemi, à chaque niveau | égales aux définitions |
| T3 | Monotonie : pour chaque levier, une métrique (seuil de dégagement, distance de détection, nombre d'alertés) | Facile ≤ Normal ≤ Difficile ≤ Extrême |
| T4 | Sol : tableaux du § 1.1 refaits par niveau (40 graines, cadences 2 à 10/s, égalités) | consignés ; Normal identique à E4 |
| T5 | Duo strict (E4) : (a) Extrême, joueur 3 à 10/s contre deux voyous : 0 % de sortie ; (b) un membre neutralisé à 1 s, l'autre tient : lutte de duel ordinaire, dégagement aux seuils d'un adversaire seul ; (c) plus aucune prise : libération ; (d) autres niveaux : taux de Normal ou mieux | tous verts |
| T6 | Caméra par niveau et par modificateur (dont « Shadow ») : premiers tirs hors écran, délai écran → tir, entrées brutales | 0 % hors écran ; marge consignée par niveau |
| T6a | `ReachOf` = `min(arme, VisionRange effective) + rayon` pour chaque ennemi armé, chaque niveau | égalité |
| T6b | Aucun tir au-delà de `ReachOf` du tireur | 0 cas |
| T7 | Symétrie : joueur défend / rival défend, mêmes cadences | issues égales (écart d'un pas au plus, comme E4) |
| T8 | Joueur : aucune valeur du joueur ne change à aucun niveau (D6) | égalité |
| T9 | Persistance par profil : aller-retour, ancien fichier, niveau inconnu, profil sans difficulté | conservé ; Normal ; Normal + avertissement ; aucune entrée |
| T10 | Mods : ajout, complément, retrait de niveau ; conflit | fusion attendue ; avertissement |
| T11 | Opt-in : NOCT, SIGNAL, profils livrés, instantané thermique, `Content/` et `Mods/` | inchangés |
| T12 | Validateur : clé inconnue, paramètre gelé, borne, `duo.allowed` dans un niveau | erreur |
| T13 | Rendu réel (T7 d'INTEGRATION-01) avec chaque niveau sur la scène combinée | capture valide, HUD, aucune erreur |

Mutations à prévoir : difficulté appliquée au joueur ; coefficient oublié dans `ReachOf` ou dans `CanSee` ; paramètre gelé accepté ; Normal non neutre ; duo strict qui survit à la perte d'un membre ; libération totale au lieu du retour au duel ; persistance globale au lieu de par profil ; tirage aléatoire ajouté à la résolution.

## 8. Protocole de réception manuelle (macOS)

Pour chaque lot à effet de jeu, sur la scène combinée `i01_combinee`, puis sur `a03e2_duo` et une scène caméra (`a02_hall`) :

1. lancer chaque niveau (`--difficulty easy|normal|hard|extreme`) avec le même pack et la même scène ;
2. Normal : aucune différence perceptible avec la base (caméra, lutte, rouge, sons) ;
3. Facile, Difficile : la lutte contre un voyou se gagne plus ou moins facilement ; la caméra reste lisible ; aucun tir ne part d'un ennemi hors de l'écran ;
4. Extrême : un duo ne se quitte pas en pressant ; un tiers qui neutralise un des deux rend la lutte jouable ; le rouge reste lisible ;
5. changer de niveau entre deux niveaux de campagne ; quitter, relancer : le choix est conservé dans ce profil, pas dans un autre ;
6. combiner avec un modificateur (« Shadow », « Armored ») : effets propres conservés.

Les commandes exactes seront données dans le rapport de chaque lot.

---

## 9. Arbitrages restant au porteur (plus étroits que D1-D10)

- **A1. Emplacement du fichier.** Pack d'essai `tools/Prototypes/action04` chargé avec `integration01` (recommandé, opt-in), ou directement le pack de base ACTION une fois validé ?
- **A2. Relèvement et fatigue.** Laisser ces règles communes à ×1 à tous les niveaux (recommandé), ou créer des valeurs par camp (code nouveau) pour qu'un niveau difficile ne ralentisse pas aussi le relèvement des ennemis ?
- **A3. « Réaction » au sol.** Le délai avant le premier appui de l'IA en lutte (`ground.actors.reaction`, 0,3 s) relève-t-il du gel D3 ? Proposition : oui par prudence, ×1 partout.
- **A4. Choix entre les niveaux.** Où se fait-il : seulement au menu principal (pris en compte au niveau suivant), ou aussi sur l'écran de fin de niveau ?
- **A5. Vision en hausse.** Confirmer la vision à ×1 en Difficile et Extrême tant que T6d n'est pas mesuré, la hausse passant par l'angle, l'ouïe et l'alerte.
- **A6. Prise valide.** Confirmer la définition du § 3.3 (la condition « duo entier » actuelle).
- **A7. Valeurs de départ.** Accepter la matrice du § 3.4 comme point de départ des mesures du lot E3 (rien n'est définitif).

## 10. Vérifications faites pour cette proposition

- Base : `fb9ce69366c49e399719b8387185b2f68619407b` (merge commit de #49 ; arbre identique à la tête validée `18bd1a2`, vérifié par un `git diff` vide) ; contenu comparé à la tête validée de #49 (`18bd1a2`).
- Lectures citées aux lignes de la base. Aucune mesure nouvelle ; les mesures [M] viennent des rapports d'ACTION-03/E4 et d'INTEGRATION-01/E1.
- Le diff ne contient que ce fichier.
