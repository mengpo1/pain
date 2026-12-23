# ACTION-04/E1 — Modèle de difficulté et identité stricte de Normal

Mandat : issue #54 (porteur, 21 décembre 2026, 13:22 UTC), après contre-revue favorable de la révision R1 de #53 (`00e3dfe`).
PR brouillon : #55, branche `claude/project-thread-e1m6u4`. **Aucune fusion. #53 intacte.**

| | SHA |
|---|---|
| Départ (base intégrée, `main`) | `fb9ce69366c49e399719b8387185b2f68619407b` |
| Premier commit E1 (code et tests) | `aaebc8d` |
| Final | dernier commit de la branche (code et rapport), donné dans le commentaire de livraison de #55 |

Seul niveau livré et utilisable : **Normal**, l'identité. Les niveaux Facile, Difficile et Extrême n'existent que dans des fixtures de tests.

---

## 1. En bref

- **Normal est identique à la base, empreinte pour empreinte et tirage pour tirage.** 496 parties scriptées de 30 s ont été rejouées : profils livrés et chaîne d'intégration, tous les niveaux, sans modificateur puis sous chacun des 5 modificateurs, partie naturelle et partie « robuste ». Les trois configurations donnent les mêmes empreintes et les mêmes nombres de tirages des **deux** générateurs (monde et sol) :
  - la base `fb9ce69` ;
  - E1 sans `difficulty.json` ;
  - E1 avec Normal, venant du pack `action04` et d'une fixture qui liste chaque clé à 1.
- **Sans fichier, rien ne s'exécute** : `DefinitionSet.Difficulty` est nul et aucun acteur ne reçoit de réglage. **Sous Normal non plus** : le niveau est neutre, aucun acteur n'est réglé, et chaque lecture du moteur reprend l'expression d'avant, bit pour bit.
- **Coefficients par instance, ennemis seulement** : un coefficient ne s'applique qu'à un acteur hostile au joueur, au moment où il apparaît. Le joueur, ses alliés et toutes les définitions partagées restent intacts, y compris l'entrée `default` du sol que le joueur partage.
- **Validation stricte**, et une entrée refusée est retirée, jamais appliquée. Sont refusés :
  - un niveau ou une clé inconnus ;
  - une clé gelée, même à 1 ;
  - une valeur non finie, hors bornes ou d'un mauvais type ;
  - une règle commune (A2) ;
  - le duo strict avant E4.

  Normal ne peut devenir non neutre ni être retiré par aucune fusion.
- **Fusion entre packs** : clé par clé, le pack chargé en dernier gagne. Un conflit est toujours signalé, avec les deux packs. Un niveau mis à `null` est retiré, puis peut être redéfini.
- **Tests** : 1 697 → 1 793 (+96), tous verts. **Mutations : 44, dont 40 tuées et 4 équivalentes, justifiées** (§ 6). Les corrections de la seconde contre-revue (R1-01 à R1-03) sont au § 8 bis.
- **Hors périmètre, rien n'est commencé** : menu, `--difficulty`, persistance (E2), activation des autres niveaux (E3), duo strict (E4), équilibrage (E5). Caméra D, e4-15, létalité, réactions, sons, rouge, contenus et niveaux sont inchangés.

---

## 2. Fichiers modifiés (`git diff --stat fb9ce69`)

| Fichier | Nature |
|---|---|
| `src/TopDown.Core/Difficulty/DifficultyLevel.cs` | **nouveau** : `DifficultyLevel`, `DifficultyCatalog`, `DifficultyKeys` (vocabulaire, bornes, clés gelées) |
| `src/TopDown.Core/Difficulty/DifficultyResolver.cs` | **nouveau** : résolution par acteur (`ActorTuning`, `TunedValue`), ordre D9 |
| `src/TopDown.Content/DifficultyLoader.cs` | **nouveau** : lecture, fusion, validation de `difficulty.json` |
| `src/TopDown.Content/ContentLoader.cs`, `ContentDatabase.cs` | branchement du chargeur ; `ContentDatabase.Difficulty` (catalogue) |
| `src/TopDown.Core/Definitions/DefinitionSet.cs` | `Difficulty` : niveau des prochains mondes (Normal quand un pack apporte le fichier, sinon nul) |
| `src/TopDown.Core/World/GameWorld.cs` | niveau capturé à la création ; réglage résolu à l'apparition de chaque acteur ; ouïe lue par le réglage |
| `src/TopDown.Core/World/Actor.cs` | `Actor.Tuning` (nul sauf ennemi réglé) |
| `src/TopDown.Core/Ai/EnemyBrain.cs` | vision, angle, détection proche, alerte partagée, perte de cible, recherche lues par `Tuned(clé, expression d'avant)` |
| `src/TopDown.Core/Ground/GroundSystem.cs` | `ValuesOf(Actor)` : valeurs réglées de l'instance, sinon `Settings.ValuesOf(id)` comme avant (11 lectures) |
| `tools/Prototypes/action04/` | **nouveau pack** : `manifest.json` (dépend d'`integration01`), `difficulty.json` (Normal seul, vide) |
| `tests/TopDown.Tests/Action04IdentityTraceTests.cs` | **nouveau** : T1 (identité, empreintes et tirages) |
| `tests/TopDown.Tests/Action04ModelTests.cs` | **nouveau** : T2, T8, T8b, T10, T11, T12, isolation, branchement |
| `tests/TopDown.Tests/Data/Action04/a04_normal_explicit/` | fixture de test : Normal avec chaque clé à 1 |
| `tests/TopDown.Tests/Snapshots/action04_identity.json` | **nouvelles** références de la base (496), écrites par le fichier de test lancé tel quel sur `fb9ce69` |
| `tools/ci/action04_references.py` | **nouveau** : recalcule ces références sur la machine de CI à partir de `fb9ce69` |
| `.github/workflows/ci.yml` | une étape par job de tests (Linux, Windows, macOS) qui appelle ce script |
| `docs/review/action-04-e1/` | ce rapport et le script de mutations |

Ne sont **pas touchés** :
- `Content/` et `Mods/` ;
- les packs `action02` à `integration01` ;
- `Snapshots/integration_traces.json` et `trace_references.py`, sans aucune référence de traces écrasée ;
- la caméra, le rendu, le son, le HUD et le menu.

---

## 3. Le format `difficulty.json`

```json
{
  "levels": {
    "normal": {},
    "hard": {
      "enemies": { "ground.pressRate": 1.25, "ai.hearingMultiplier": 1.15 },
      "rules": { "duo.escapable": true }
    }
  }
}
```

- **Niveaux** : `easy`, `normal`, `hard`, `extreme` (D2), en minuscules et sensibles à la casse. Tout autre nom est une erreur, et le niveau est ignoré. `normal` existe toujours, implicitement s'il le faut, et vaut toujours l'identité.
- **`enemies`** : coefficients appliqués aux seuls personnages hostiles au joueur. Clés et bornes (R1, § 3.5) :

| Clé | Lue par | Coefficient admis |
|---|---|---|
| `ground.pressRate` | sol, cadence de l'IA | 0,5 à 2 ; valeur effective ≤ `presses.maxPerSecond` |
| `ground.strength`, `ground.resistance` | sol | 0,5 à 2 |
| `ai.alertAlliesRadius` | alerte partagée | 0 à 2 |
| `ai.hearingMultiplier` | ouïe | 0,5 à 2 |
| `ai.visionRange` | vision, et portée admise par D | 0,5 à **1** (A5) |
| `ai.visionAngleDegrees` | vision de côté | 0,5 à 1,5 ; valeur effective ≤ 360° |
| `ground.endurance`, `ai.loseTargetTime`, `ai.searchDuration`, `ai.closeDetectionRadius` | branchés dans le moteur | **exactement 1** (R1-4 : ×1 pour la première expérimentation) |

- **Clés gelées** (D3, A3) : `ai.reactionTime`, `ai.aimErrorDegrees`, `ai.turnSpeedDegrees`, `ground.reaction`. Elles ne sont **pas configurables** : les écrire, même à 1, est une erreur. C'est la réponse à la contradiction rédactionnelle signalée par le mandat : dans la matrice, ×1 signifie « absence de modification », et non une valeur que l'on peut écrire.
- **`rules`** : seul `duo.escapable` est reconnu. `true` est accepté ; c'est la valeur neutre, déjà celle de tous les niveaux. `false` est **refusé jusqu'à E4**. Toute règle commune (`duo.*`, `getUp.*`, `fatigue.*`, `struggle.*`, `positions.*`, `presses.*`) est refusée (A2), comme toute autre clé.
- **Valeurs** : un nombre JSON fini dans sa plage. Sont refusés :
  - une chaîne, y compris `"NaN"` ou `"1.2"` ;
  - un booléen, `null` ou un tableau ;
  - `1e999` ;
  - une valeur hors bornes.

  La plage est vérifiée sur la valeur lue (double), avant toute conversion.

### 3.1 Fusion entre packs (T10)

Les packs sont lus dans l'ordre de chargement (base, puis mods ; le dernier gagne, comme pour tous les fichiers) :

1. **Complément** : un niveau est fusionné clé par clé, et les clés d'un pack ultérieur s'ajoutent à celles des packs précédents.
2. **Conflit** : une clé déjà écrite par un pack précédent avec une **autre** valeur prend celle du pack ultérieur. Un **avertissement** nomme le niveau, la clé, les deux packs et les deux valeurs. Une valeur identique n'est pas un conflit.
3. **Retrait** : `"hard": null` retire le niveau, avec un avertissement s'il avait été défini. Un pack suivant peut le redéfinir à partir de rien : rien de l'ancien ne revient.
4. **Normal** : `"normal": null` est une erreur, ignorée. Un coefficient autre que 1 dans Normal est une erreur, et la clé est retirée. Une fusion ne peut donc jamais rendre Normal non neutre. Le modèle le vérifie encore à la construction (`DifficultyLevel`, `DifficultyCatalog`), en défense en profondeur.
5. **Valeur invalide dans un pack ultérieur** : le conflit est signalé, puis la clé est refusée et **retirée**. Il n'y a jamais de repli silencieux sur la valeur du pack précédent.
6. **Niveau inconnu**, y compris `"nightmare": null` : erreur.

---

## 4. Décisions techniques (autonomie, réversibles)

| # | Décision | Justification |
|---|---|---|
| T-1 | Modèle dans `TopDown.Core/Difficulty`, chargeur dans `TopDown.Content`, à l'image de `ground.json` et `fairness.json` | conventions existantes ; aucune abstraction nouvelle hors de ce dossier |
| T-2 | Le niveau actif est une propriété de `DefinitionSet` (`Difficulty`), **capturée** par chaque monde à sa création | même schéma que `Ground` et ses préréglages ; isolation entre mondes successifs ; E2 n'aura qu'à affecter la propriété entre deux niveaux (A4) |
| T-3 | Réglage **par instance** (`Actor.Tuning`), résolu une fois à l'apparition, **nul** pour le joueur, les non-hostiles et tout niveau neutre | R1 § 3.6 : la clé `default` du sol est partagée avec le joueur, donc rien ne s'applique à une entrée de données ; un réglage nul garantit que le moteur lit exactement ce qu'il lisait |
| T-4 | Lectures du moteur : `Tuned(clé, expression d'avant)` et `ValuesOf(Actor)` ; l'expression d'avant reste textuellement la même | identité bit pour bit sans réglage ; une seule voie de lecture par paramètre |
| T-5 | Hostilité = `!IsPlayer`, joueur présent, `IsHostileTo(joueur)` (faction portée par la définition, immuable). Le joueur apparaît avant tous les autres (`LevelBuilder`) | R1 § 3.6, règle 2 |
| T-6 | Ordre D9 explicite dans `DifficultyResolver` : individuel → style (ACTION-05, `StyleCoefficient` = 1 tant qu'il n'existe pas) → difficulté → avantages joueur (aucun, D6, et jamais sur un ennemi) ; pour la vision, le facteur du modificateur vient en dernier, comme aujourd'hui (D8) | préparation de D9 sans mécanisme vide ; le style s'ajoutera à un seul endroit |
| T-7 | Un coefficient d'exactement 1 n'est **jamais** appliqué : ni multiplication, ni borne. Une clé que le niveau ne liste pas n'est pas bornée, même si le niveau en règle d'autres | exigence « aucune multiplication ni plafonnement nouveau en neutre » ; une valeur déjà admise par le moteur (une cadence de 12/s, un angle de 400°) reste telle quelle |
| T-8 | Bornes de la valeur **effective** seulement quand un coefficient s'applique : cadence ≤ `presses.maxPerSecond`, angle ≤ 360°. Aucune borne basse : **un zéro reste zéro** (une IA qui n'appuie jamais n'appuie toujours pas) | R1 § 3.5 corrigé : la borne basse proposée (0,5/s) aurait **créé** des appuis chez une IA à cadence nulle ; le mandat demande de préserver cette valeur |
| T-9 | `TunedValue(Base, Requested, Effective, Capped)` exposé par `ActorTuning.Values` | R1 § 3.5 : valeurs demandée et effective exposées aux tests. La **journalisation** d'un plafonnement est reportée à E3, puisqu'en E1 aucun niveau qui plafonne n'est joignable |
| T-10 | Les quatre leviers ×1 (endurance, perte de cible, recherche, détection proche) sont des clés connues de plage [1, 1], déjà branchées dans le moteur | les ouvrir demandera de changer une plage après arbitrage, et rien d'autre ; une clé gelée, elle, n'a pas de plage |
| T-11 | Une entrée invalide est **retirée** et signalée (erreur), le reste du fichier est gardé | même politique que les autres fichiers optionnels ; aucune valeur non validée n'atteint le moteur |
| T-12 | T1 rejoue la **même** fonction de trace sur `fb9ce69` (fichier de test copié tel quel, `PAIN_A04_WRITE`) ; la CI recalcule les références sur sa propre machine (`action04_references.py`, chemins canonisés pour macOS) ; le fichier versionné n'est jamais réécrit | anomalie #50 : les empreintes ne se comparent qu'à machine égale |
| T-13 | Comptage des tirages : position du générateur dans son flux, trouvée en comparant les 4 valeurs suivantes à celles d'un générateur neuf de même graine | sans toucher au moteur ; sur la même base, « même position + même empreinte » veut dire mêmes tirages (limite au § 7) |
| T-14 | Le pack `action04` dépend d'`integration01` et ne contient que Normal, vide | A1 ; « seul niveau livré : Normal » |

---

## 5. Tests

`dotnet test tests/TopDown.Tests -c Release` : **1 793 tests, 0 échec** (base `fb9ce69` : 1 697).

### 5.1 T1 — identité de Normal (`Action04IdentityTraceTests`)

Mêmes graines (7), mêmes commandes scriptées, mêmes scènes, même machine. Pour chaque entrée : empreinte SHA-256 tronquée de la partie, temps et issue, puis `rng monde/sol` (-1 quand le sol est absent).

| Configuration de référence (base) | Niveaux | Modificateurs | Entrées |
|---|---|---|---|
| `profile_action` (livré) | 5 | aucun + 5 | 60 |
| `profile_noct` | 7 | aucun | 14 |
| `profile_signal` | 7 | aucun | 14 |
| `chain` (action02 → integration01, e4-15 par défaut) | 34 | aucun + 5 | 408 |
| **Total** | | | **496** |

| Comparaison | Résultat (machine de la session) |
|---|---|
| (a) base `fb9ce69`, écrite par le fichier de test sur la base | 496 références |
| (b) E1 **sans** `difficulty.json` (les 4 configurations) | **496 / 496 identiques** (empreintes et tirages) |
| (c1) E1 `chain` + `action04` (Normal vide) | **408 / 408 identiques** |
| (c2) E1 `chain` + fixture Normal, chaque clé à 1 et `duo.escapable` à `true` | **408 / 408 identiques** |
| (c3) E1 `profile_action` + fixture Normal explicite | **60 / 60 identiques** |
| Script de CI rejoué localement (`action04_references.py`) | 496 références, 0 différence avec le fichier versionné |

Les tests T1 à T3 d'INTEGRATION-01 (`IntegrationTraceTests`, 220 références) passent aussi sans changement. E1 sans fichier rejoue donc également les têtes sources de l'intégration.

### 5.2 Autres tests (`Action04ModelTests`)

| Test | Ce qui est vérifié |
|---|---|
| Absence de fichier | `Difficulty` nul (catalogue et définitions) ; profils livrés et chaîne seule sans difficulté |
| Fichier vide, pack `action04` | Normal seul, neutre, sans aucun diagnostic |
| **T12** validateur | chaque clé gelée, même à 1 ; 22 valeurs hors bornes, non finies ou mal typées ; clés et règles inconnues ; règles communes ; niveaux inconnus (dont `Normal`, `HARD`, `""`, `"nightmare": null`) ; fichiers mal formés ou illisibles ; garde-fous du modèle |
| **T10** fusion | complément, conflit signalé avec les deux packs, même valeur sans conflit, retrait par `null` puis redéfinition à partir de rien, valeur invalide d'un pack ultérieur (retirée, sans repli) |
| Normal jamais non neutre | coefficient ≠ 1, retrait, duo strict : erreur, Normal reste neutre |
| **T8** joueur et non-hostiles | le joueur et un allié (faction du joueur) restent sans réglage sous un niveau qui règle tout ; leurs valeurs au sol sont exactement celles de l'entrée `default` ; `Concerns` et `Resolve` les écartent |
| Définitions partagées | sérialisation de toutes les définitions d'acteurs, des règles du sol et des modificateurs avant et après 2 s de jeu sous Difficile : identique ; `default.pressRate` et la vision du garde inchangés |
| Entrée `default` | valeur propre de l'ennemi complétée par `default`, puis coefficient : 1,5 × 1,2 ; 1 × 1,1 ; 2 × 1,5 ; réaction gelée à 0,3 |
| Isolation | deux gardes du même monde, deux réglages distincts ; mondes successifs Difficile → Normal → Facile : chacun garde son niveau et ses réglages |
| **T8b** bornes | cadence demandée 14 → effective 10 (plafonnée), angle 450 → 360 ; demandé et effectif exposés |
| Neutre sans borne | sous Normal, une cadence de 12/s et un angle de 400° restent tels quels ; sous un niveau non neutre qui ne liste pas ces clés, aussi |
| Cadence nulle | 0 × 2 = 0 en Extrême de fixture |
| Vision et modificateur | 430 × 0,85 × 0,6 (Facile de fixture et « Shadow ») ; base exposée = 430 × 0,6 ; sans difficulté, 430 × 0,6 |
| Caméra D | sur la scène combinée `i01_combinee`, `ReachOf` du tireur = min(arme, vision effective) + rayon du joueur, plus courte en Facile de fixture qu'en Normal |
| Branchement au sol | relèvement d'une IA : 0,3 + 12/2 s en neutre, 0,3 + 12/4 s avec une cadence ×2 ; Normal = sans fichier |
| Branchement ouïe, alerte | un bruit à 150 u (rayon 160) est entendu en neutre, plus en Facile (×0,8) ; un allié à 200 u est alerté en Difficile (rayon ×1,5) seulement |
| Aucun tirage | 300 pas sous Difficile et sans difficulté : mêmes positions des deux générateurs |
| **T2** gel | sur `i01_combinee`, sans modificateur et sous chacun des 5 : avec un niveau qui pousse chaque clé réglable au bout de sa plage, réaction au sol, temps de réaction, définitions et modificateur identiques à « sans difficulté » ; aucune clé gelée dans un réglage ; la vision vaut celle du modificateur × le coefficient (l'effet du modificateur est conservé, pas neutralisé) |
| **T11** opt-in | NOCT, SIGNAL et action livrés sans difficulté ; aucun `difficulty.json` dans `Content/` ni `Mods/` ; profils et instantané thermique couverts par les tests existants inchangés (verts) |

Parties de T8, T8b et T11 **non applicables en E1** : les déplacements et armes du joueur ne sont lus par aucun réglage ; la journalisation d'un plafonnement est reportée (T-9) ; le menu n'existe pas encore.

---

## 6. Mutations

Script : `docs/review/action-04-e1/mesures/mutations_script.py`. Chaque mutation est appliquée, puis la solution est recompilée et **toute** la suite exécutée, avant restauration. Résultats : `mesures/mutations.txt`.

| # | Mutation | Résultat | Premier test qui échoue |
|---|---|---|---|
| M01 | the hostility test dropped: an ally of the player is tuned | tuée | `Action04ModelTests.The_player_and_a_character_allied_to_it_are_never_tuned_and_keep_their_floor_values` |
| M02 | the player is tuned like an enemy | tuée | `Action04ModelTests.T2_frozen_values_are_those_without_difficulty_under_every_modifier_whose_effects_stay` |
| M03 | the coefficient is written into the shared 'default' floor entry | tuée | `Action04ModelTests.A_hostile_character_gets_its_values_scaled_from_its_own_entry_completed_by_default` |
| M04 | a neutral level still resolves (×1 multiplied and bounded) | tuée | `Action04ModelTests.A_hostile_character_gets_its_values_scaled_from_its_own_entry_completed_by_default` |
| M05 | a key the level does not list is still bounded | tuée | `Action04ModelTests.A_hostile_character_gets_its_values_scaled_from_its_own_entry_completed_by_default` |
| M06 | a lower bound of 0.5 (an AI that never presses starts pressing) | tuée | `Action04ModelTests.An_AI_that_never_presses_keeps_never_pressing_at_every_level` |
| M07 | no upper bound on the effective value | tuée | `Action04ModelTests.The_bound_applies_to_the_requested_value_and_both_are_exposed` |
| M08 | the modifier is lost from a tuned vision | tuée | `Action04ModelTests.T2_frozen_values_are_those_without_difficulty_under_every_modifier_whose_effects_stay` |
| M09 | the style layer is not neutral | tuée | `Action04ModelTests.A_hostile_character_gets_its_values_scaled_from_its_own_entry_completed_by_default` |
| M10 | D and CanSee read the vision of the definition, not the tuned one | tuée | `Action04ModelTests.T2_frozen_values_are_those_without_difficulty_under_every_modifier_whose_effects_stay` |
| M11 | the vision angle is not tuned | tuée | `Action04ModelTests.The_bound_applies_to_the_requested_value_and_both_are_exposed` |
| M12 | the hearing is not tuned | tuée | `Action04ModelTests.Hearing_and_shared_alert_use_the_tuned_values` |
| M13 | the shared alert is not tuned | tuée | `Action04ModelTests.Hearing_and_shared_alert_use_the_tuned_values` |
| M14 | the floor reads the definition id, not the instance | tuée | `Action04ModelTests.A_hostile_character_gets_its_values_scaled_from_its_own_entry_completed_by_default` |
| M15 | lose-target time not tuned (range [1, 1] in E1) | **survit** | — |
| M16 | the world reads the level live instead of keeping its own | tuée | `Action04ModelTests.Instances_are_tuned_one_by_one_and_successive_worlds_keep_their_own_level` |
| M17 | tunings cached per definition id across worlds | tuée | `Action04ModelTests.A_hostile_character_gets_its_values_scaled_from_its_own_entry_completed_by_default` |
| M18 | one tuning shared by the instances of a definition in a world | tuée | `Action04ModelTests.Instances_are_tuned_one_by_one_and_successive_worlds_keep_their_own_level` |
| M19 | a random draw added when a character is tuned | tuée | `Action04IdentityTraceTests.With_normal_every_run_is_the_base_one` |
| M20 | a frozen key becomes configurable | tuée | `Action04ModelTests.A_frozen_key_is_refused_even_at_one` |
| M21 | the model accepts a non-finite coefficient | tuée | `Action04ModelTests.The_model_refuses_what_the_loader_refuses` |
| M22 | the loader no longer checks finiteness (the range check remains) | **survit** | — |
| M23 | the loader no longer checks the range | tuée | `Action04ModelTests.A_value_that_is_not_a_finite_number_in_its_range_is_refused_and_dropped` |
| M24 | the loader checks the range after the conversion to float | tuée | `Action04ModelTests.A_value_that_is_not_a_finite_number_in_its_range_is_refused_and_dropped` |
| M25 | an unknown level set to null is accepted | tuée | `Action04ModelTests.An_unknown_level_is_refused` |
| M26 | Normal accepts any coefficient (loader and model) | tuée | `Action04ModelTests.No_pack_can_make_normal_non_neutral_nor_remove_it` |
| M27 | Normal can be removed by a pack without an error | tuée | `Action04ModelTests.No_pack_can_make_normal_non_neutral_nor_remove_it` |
| M28 | the strict duo is accepted before E4 | tuée | `Action04ModelTests.No_pack_can_make_normal_non_neutral_nor_remove_it` |
| M29 | a common rule is accepted silently | tuée | `Action04ModelTests.A_common_rule_or_an_unknown_rule_is_refused` |
| M30 | an unknown level is kept (loader) | tuée | `Action04ModelTests.An_unknown_level_is_refused` |
| M31 | a conflict between packs is silent | tuée | `Action04ModelTests.An_invalid_value_of_a_later_pack_drops_the_key_it_never_falls_back_silently` |
| M32 | the earlier pack wins a conflict | tuée | `Action04ModelTests.An_invalid_value_of_a_later_pack_drops_the_key_it_never_falls_back_silently` |
| M33 | a level set to null is not removed | tuée | `Action04ModelTests.A_later_pack_removes_a_level_with_null_and_may_define_it_again` |
| M34 | a level defined again keeps what the removed one had | tuée | `Action04ModelTests.A_later_pack_removes_a_level_with_null_and_may_define_it_again` |

**34 mutations, 32 tuées, 2 survivantes**, toutes deux équivalentes en E1. Aucune n'a été « tuée » par un test écrit pour elle seule.

- **M15** : la perte de cible n'est pas branchée. La plage admise de `ai.loseTargetTime` est [1, 1] en E1 (R1-4), et le modèle refuse toute autre valeur. Aucun niveau construisible ne peut donc la changer, et la mutation est équivalente tant que la plage n'est pas ouverte. Il en va de même pour la recherche, l'endurance et la détection proche, qui ne sont pas mutées pour cette raison. Leur ouverture (E3/E5) devra s'accompagner d'un test de branchement.
- **M22** : le chargeur ne vérifie plus la finitude. Un nombre JSON est toujours fini à la lecture (`1e999` n'est pas lisible). Une valeur finie qui déborde en float (`1e300`) reste hors de la plage, qui est vérifiée sur le double. La vérification de finitude est donc redondante avec celle de la plage, et elle est gardée comme défense explicite. Le modèle, lui, refuse NaN et l'infini (M21 tuée).

**Corrections de la seconde contre-revue (M35 à M44)** :

| # | Mutation | Résultat | Premier test qui échoue |
|---|---|---|---|
| M35 | R1-01 : le catalogue accepte une clé inconnue | **survit** | — |
| M36 | R1-01 : le catalogue accepte un niveau rangé sous un autre nom | tuée | `The_catalog_refuses_an_unknown_key_and_a_level_filed_under_another_name` |
| M37 | R1-01 : les niveaux du catalogue restent un dictionnaire modifiable | tuée | `The_model_cannot_be_changed_from_outside` |
| M38 | R1-01 : les plages restent un dictionnaire modifiable | tuée | idem |
| M39 | R1-01 : les clés gelées restent un ensemble modifiable | tuée | idem |
| M40 | R1-01 : les valeurs résolues sont la liste du résolveur elle-même | tuée | idem |
| M41 | R1-02 : Normal vérifié après la conversion en float | tuée | `Normal_refuses_a_value_that_only_rounds_to_one` |
| M42 | R1-03 : la comparaison ignore les entrées en trop | tuée | `The_comparison_fails_on_a_missing_an_extra_or_a_different_entry` |
| M43 | R1-03 : la comparaison ignore les entrées manquantes | tuée | idem |
| M44 | R1-03 : les comparaisons sautées en silence (l'ancienne garde) | **survit** | — |

- **M35** : équivalente. Un `DifficultyLevel` ne peut porter qu'un nom connu (son constructeur le refuse). Une clé inconnue est donc toujours aussi une incohérence entre la clé et le nom, refusée par le contrôle de M36. Les deux contrôles sont gardés : le premier donne le bon message.
- **M44** : équivalente **en E1**, par construction. `RequireE1` n'échoue que là où le modèle de difficulté manque, ce qui n'arrive jamais sur cette branche. La garantie demandée (aucune réussite silencieuse) est structurelle. L'ancien `if (!IsE1) return;` est remplacé par une **assertion** qui échoue hors d'E1. Les tests vérifient en plus le nombre exact de références comparées (496, dont 408 pour la chaîne et 60 pour le profil d'action) et l'égalité des ensembles de clés. Un test ne peut pas être protégé contre sa propre suppression, ce qui est hors de portée d'une mutation.

La mutation M19, qui ajoute un tirage aléatoire quand un ennemi est réglé, n'est tuée que par T1. Elle montre que le compteur des générateurs détecte bien un tirage de plus.

---

## 7. Anomalies, réserves et limites

- **#50 (traces entre machines)** : non masquée. T1 compare à machine égale, comme `trace_references.py` ; les références versionnées sont celles de la machine de la session, et la CI recalcule les siennes depuis `fb9ce69`. Le journal de CI affiche les écarts éventuels avec le fichier versionné, sans le réécrire. Sur les runners, le premier passage (`aaebc8d`) a montré, pour INTEGRATION-01, les mêmes 15 écarts sur 220 qu'avant (#50 inchangée) ; T1 d'E1 était vert sous Linux et Windows.
- **#51 (segfault du smoke test macOS)** et **#52 (`check_render`)** : non touchées ; le smoke test reste informatif. Premier passage : smoke tests Linux et macOS verts.
- **Correctif CI propre à E1** : au premier passage, le job de tests macOS a échoué *dans le script* `action04_references.py` : la copie de travail de la base sous `/var/folders` (lien vers `/private/var`) perdait les références transitives de MonoGame à la compilation. Le chemin est désormais canonisé (`realpath`). Ce n'était pas un échec de test.
- **Méthode de comptage des tirages** : elle mesure la *position* de chaque générateur dans son flux (nombre d'échantillons consommés), pas la suite des appels. Deux appels de même coût permutés passeraient ce compteur seul. Ils changeraient toutefois les valeurs tirées, donc l'empreinte, qui est vérifiée en même temps.
- **Finesse de l'empreinte** : positions à 0,01 u et santé à 0,1, toutes les 30 trames, plus la suite de tous les évènements. C'est le même grain qu'INTEGRATION-01. Un écart sous ce grain qui n'aurait aucune conséquence observable en 30 s ne serait pas vu.
- **Tests gardés** (corrigé en R1-03) : les tests d'identité **échouent** hors d'E1 au lieu de s'arrêter en silence. Ils comparent les clés dans les deux sens et vérifient le nombre de références. Seul `Write_the_references_when_asked` ne fait rien sans sa variable : c'est un outil d'écriture, pas une comparaison.
- **Effet indirect** : sous un niveau non neutre (pas en E1), un ennemi réglé qui lutte contre un allié ou un rival agit sur lui par sa propre force ou résistance. Les valeurs de l'allié ne sont pas modifiées ; seul son adversaire l'est.
- **Plages chiffrées** : les plages admises viennent du rapport R1 (§ 3.5), validé ; elles ne servent en E1 qu'au validateur et aux fixtures. Les ouvrir ou les changer reste un arbitrage (E3, E5).
- **A5** : la vision réglée atteint D par `ThreatFraming.ReachOf`, comme prévu (test dédié) ; inactif en E1.
- **Suppression d'une seule clé** : le format ne permet pas de retirer une clé d'un niveau défini par un pack précédent (`null` est refusé), seulement le niveau entier. C'est un choix simple, réversible.

---

## 7 bis. Interactions à arbitrer avant E3 (consignées, rien n'est changé en E1)

> **Tranché le 22 décembre 2026.** E3-1, temps de relèvement des ennemis : option A, « inchangé, coefficient limité à la lutte » (option B écartée : « varie selon la difficulté »). E3-2, conditions d'assommement : option A, « inchangées, force et résistance limitées à la lutte » (option B écartée : « varient selon la difficulté »). Traduction technique et arbitrage complémentaire E3-3 : [spécification R2](../action-04-proposition/README.md), § 3.7, 3.8 et 9.

Ces interactions sont relevées par la contre-revue de `721ea45`. Elles sont **sans effet en E1** : Normal est neutre et aucun autre niveau n'est joignable. Elles décident en revanche de ce que voudront dire A2 (règles communes inchangées) et D8 (létalité et durées intactes) quand un niveau réglera ces clés.

| Clé « ennemis » | Lue aussi par | Effet indirect sous un niveau non neutre | Arbitrage touché |
|---|---|---|---|
| `ground.pressRate` | `GroundSystem.SchedulePress` (l. 772-779), qui cadence **tous** les appuis d'une IA au sol : la lutte, mais aussi le **relèvement** (`GetUpPress`) | un ennemi à ×1,5 se relève 1,5 fois plus vite par l'effort (test `The_floor_rules_press_at_the_tuned_rate` : 0,3 + 12/2 s → 0,3 + 12/4 s pour ×2). Le nombre d'appuis requis (`getUp.presses`, règle commune) ne change pas, mais la durée réelle au sol de l'ennemi, si. Une IA plus rapide consomme aussi plus de tirages du générateur du sol (un par appui, gigue) : légitime hors Normal | **A2** : la règle commune reste intacte, mais son effet sur la durée au sol de l'ennemi change |
| `ground.strength` (de l'attaquant) et `ground.resistance` (de la victime) | `GroundSystem.OnKnockedDown` (l. 176-180) : `ratio = force de l'auteur du coup / résistance de la victime`, comparé à `causes.<cause>.minForceRatio` pour décider si une chute **assomme** | un ennemi plus fort assomme le joueur dans des cas où il ne l'aurait pas fait (coup à mains nues : `melee:unarmed` exige un rapport ≥ 1,5 dans le pack) ; un ennemi plus résistant tombe **conscient** là où il aurait été assommé. Les durées elles-mêmes (`seconds`, `scale`) ne changent pas : seule la **condition** d'assommement bascule | **D8** (durées d'assommement intactes) et **A2** ; cela concerne aussi le joueur **comme victime**, par la force de l'ennemi, sans qu'aucune valeur du joueur ne change |
| `ground.strength`, `ground.resistance` | `AttackerStep`, `DefenderStep` (lutte) | effet voulu, prévu par la matrice | — |
| `ground.endurance` (plage [1, 1] en E1) | fatigue et récupération (`Tire`, l. 807-811 ; récupération, l. 403-406 et 1068-1072) | aucun en E1 ; s'il est ouvert, il agira aussi sur la fatigue du relèvement quand `getUp.usesEndurance` est vrai | A2 |

Pour E3, la proposition est de distinguer explicitement trois choses, sans rien trancher ici :

1. **Conservation des règles communes** (A2). Les valeurs de `getUp`, `fatigue`, `struggle`, `positions` et `duo` restent identiques à tous les niveaux, et E1 le garantit déjà : ces règles sont refusées dans `rules`.
2. **Conservation des durées et des conditions d'assommement** (D8). Il faut décider si la *condition* `minForceRatio` doit, elle aussi, rester indépendante de la difficulté. Si oui, il faudra par exemple lire la force et la résistance **individuelles**, non réglées, dans `OnKnockedDown`, ce qui suppose un changement de code en E3, à arbitrer. Sinon, il faudra consigner que la difficulté change le nombre d'assommements.
3. **Effets indirects des caractéristiques individuelles**. Le relèvement plus rapide d'un ennemi plus vif est-il voulu ? Faut-il plutôt une cadence propre à la lutte, distincte de celle du relèvement ? C'est aussi un arbitrage avant E3.

## 8. Contre-revue indépendante

Relecture faite par un agent séparé, sur les objets git seulement (`fb9ce69..aaebc8d`), sans le raisonnement de l'auteur : mandat et code. **Verdict : aucun point bloquant ni majeur pour le code.** Les points relevés et leur traitement :

| Point | Gravité | Traitement |
|---|---|---|
| `"nightmare": null` accepté sans erreur | mineur | **corrigé** (erreur, test ajouté) |
| Bornes comparées après conversion en float (2,00000001 accepté) | remarque | **corrigé** : plage vérifiée sur le double lu (tests 2,0000001 et 0,4999999) |
| `DifficultyLevel.Enemies` modifiable par transtypage, `Neutral` partagé ; `Levels` tableau public | mineur | **corrigé** : `ReadOnlyDictionary`, `IReadOnlyList` |
| T1 ne prouve pas « un coefficient 1 n'est jamais appliqué » dans un niveau non neutre (sortie anticipée `IsNeutral`) | majeur pour l'interprétation | **test ajouté** : clé listée à 1 et clés non listées dans un niveau non neutre : ni entrée, ni borne ; mutations M04 et M05 tuées |
| Rapport cité mais absent du commit | mineur | **corrigé** (ce fichier) |
| Comptage des tirages = position, pas suite ; finesse de l'empreinte ; tests gardés comptés | remarques | consignées au § 7 |
| Effet indirect sur un allié ; plages anticipées ; dépendance A5 | remarques | consignées au § 7 |

---

## 8 bis. Seconde contre-revue (`721ea45`) : corrections R1-01 à R1-03

| Demande | Correction | Tests | Mutations |
|---|---|---|---|
| **R1-01** Immuabilité complète | `DifficultyCatalog.Levels` : `ReadOnlyDictionary` sur une copie ; `DifficultyKeys.Ranges` : `FrozenDictionary` ; `DifficultyKeys.Frozen` : `FrozenSet` ; `ActorTuning.Values` : `ReadOnlyCollection` sur une copie ; `Enemies` et `Levels` déjà en lecture seule. Aucun transtypage ne donne d'accès en écriture, et les collections fournies par l'appelant sont copiées | `The_model_cannot_be_changed_from_outside` (écritures par `IDictionary`, `ICollection`, `IList` : `NotSupportedException` ; types concrets modifiables absents ; copie défensive) | M37 à M40 tuées |
| R1-01 Cohérence du catalogue | le constructeur refuse une clé inconnue, une clé dont le niveau porte un autre nom (`"easy"` → niveau `hard`, `"normal"` → `hard`, `"Hard"`) et un niveau nul | `The_catalog_refuses_an_unknown_key_and_a_level_filed_under_another_name` | M36 tuée, M35 équivalente |
| **R1-02** Normal strict | l'égalité à 1 est vérifiée sur le **double** lu, avant conversion : `1.00000001`, `0.99999999`, `1.0000000000001` et `0.9999999999999` sont refusés ; `1`, `1.0`, `1e0` et `10e-1` sont acceptés | `Normal_refuses_a_value_that_only_rounds_to_one`, `Normal_accepts_one_however_it_is_written` | M41 tuée |
| **R1-03** Exhaustivité | `AssertSame` compare les ensembles de clés dans les deux sens (manquantes, en trop), puis les valeurs ; `action04_references.py` fait de même et échoue sur une clé manquante ou en trop (un écart de valeur reste l'anomalie #50, affichée) ; l'ancienne garde silencieuse devient une assertion ; nombres de références vérifiés | `The_comparison_fails_on_a_missing_an_extra_or_a_different_entry`, `The_references_cover_exactly_the_base_runs` | M42, M43 tuées ; M44 équivalente en E1 |
| Interactions pour E3 | consignées au § 7 bis, **aucun comportement modifié** | — | — |

**Contre-revue indépendante des corrections** (agent séparé, sur `721ea45..8d2a3ed`, suite rejouée dans une copie de travail à part) : **favorable, rien de bloquant ni de majeur**.
- Ce qu'il a rejoué : 1 793/1 793 tests ; les mutations M36, M38, M41, M42 et M43 sont tuées par les tests cités.
- Ce qu'il a confirmé : aucun chemin d'écriture restant ; M35 et M44 équivalentes ; aucun fichier de `Snapshots/` ni de `Ground/` touché.
- Ce qu'il a relevé : deux erreurs du rapport, corrigées. Le nombre de tests était de 1 793 (+96), et non de 1 792. Trois numéros de ligne étaient faux pour l'endurance, au § 7 bis.
- Remarques consignées :
  - Le script de CI échoue sur une clé manquante ou en trop. Il ne fait qu'afficher un écart de valeur (#50) : ce sont les tests d'E1 qui comparent strictement les valeurs aux références de la machine.
  - La logique Python n'a pas de test automatisé.
  - Un littéral plus proche de 1 que la précision d'un double est lu comme 1. C'est sans portée pratique.

Références existantes : aucune réécrite (`Snapshots/action04_identity.json` et `integration_traces.json` inchangés). Comparaison d'identité rejouée : 496 références de `fb9ce69` recalculées sur la machine de la session, **0 manquante, 0 en trop, 0 différente** ; E1 sans fichier, E1 + `action04`, E1 + fixture explicite : identiques.

Remarque : dans un niveau **autre que Normal**, une valeur que l'arrondi rend égale à 1 en float (par exemple `1.00000001`) est acceptée, puis jamais appliquée (T-7). Elle est donc neutre, sans effet sur le jeu.

## 9. CI

| Passage | SHA | Linux | Windows | macOS (tests) | Smoke Linux | Smoke macOS (informatif) |
|---|---|---|---|---|---|---|
| 1 (run 50812841868) | `aaebc8d` | vert | vert | **échec dans `action04_references.py`** (chemin `/var` et `/private/var`, voir le § 7), pas un test | vert | vert |
| final | voir la PR | consigné dans le commentaire de livraison de la PR #55 et dans le compte-rendu | | | | |

Le résultat du passage final ne peut pas figurer dans le commit qu'il teste ; il est donné dans la PR.

---

## 10. Commandes d'essai (macOS)

Aucun effet de jeu attendu : l'essai vérifie seulement que le jeu avec le pack `action04` se joue comme sans lui.

```zsh
cd ~/pain && git fetch origin && git checkout claude/project-thread-e1m6u4 && git pull
dotnet build TopDown.slnx -c Release
dotnet test tests/TopDown.Tests -c Release --filter "FullyQualifiedName~Action04"
# Base intégrée (sans difficulté), puis la même avec Normal (pack action04) : aucune différence perceptible attendue.
dotnet run --project src/TopDown.Desktop -c Release -- --profile action --mods tools/Prototypes --mod action02 --mod action03 --mod action03e1 --mod action03e2 --mod action03e3 --mod action03e4 --mod integration01 --level i01_combinee
dotnet run --project src/TopDown.Desktop -c Release -- --profile action --mods tools/Prototypes --mod action02 --mod action03 --mod action03e1 --mod action03e2 --mod action03e3 --mod action03e4 --mod integration01 --mod action04 --level i01_combinee
# Identité à machine égale, sur ce Mac (références de fb9ce69 recalculées ici) :
python3 tools/ci/action04_references.py /tmp/a04.json && PAIN_A04_REFERENCES=/tmp/a04.json dotnet test tests/TopDown.Tests -c Release --filter "FullyQualifiedName~Action04IdentityTraceTests"
```

## 11. Arbitrages ouverts

Aucun pour E1. Pour la suite, sans demande ici :
- la journalisation d'un plafonnement (T-9), à placer en E3 ;
- la possibilité de retirer une seule clé d'un niveau ;
- les plages définitives (E5).

**Arrêt après E1** : pas d'E2 ni de fusion sans mandat explicite.
