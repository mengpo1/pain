# ACTION-04/E2 — Choix et persistance de la difficulté (issue #56, PR #57)

Statut : **réceptionné le 22 décembre 2026 à `7484016`, fusionné dans `main` (`d41fbe6`).** Ni E3, ni E4, ni E5 commencés.

## 1. Mandat et base

Mandat du porteur du 21/12/2026, 16:40 UTC : clôture d'ACTION-04/E1 et autorisation d'ACTION-04/E2 seul.

| Étape | Résultat |
|---|---|
| #53 (spécification R1), tête vérifiée `00e3dfe`, CI verte 3 OS | fusionnée par merge commit → `79c4a9e` |
| #55 (E1), tête vérifiée `cc155b2a0f2968ec5aa5814d0846f97b29f9c52f` (SHA validé), CI verte 3 OS | fusionnée par merge commit → **`75095a8`** |
| Nouvelle base commune `main` @ `75095a8` | arbre = E1 + document de #53 (fichiers disjoints) ; CI verte Linux, Windows **et macOS** (run 50851137800, déclenché à la main avec macOS) |

Aucun squash, aucune réécriture, aucune branche supprimée. Branche du lot : `claude/project-thread-8zu6t0` depuis `75095a8`.

## 2. Ce qui change

| Exigence du mandat | Réalisation |
|---|---|
| Choix au **menu principal** | ligne « Difficulté : … » sous « Modificateur » ; Entrée ou ←/→ (A/Q/D compris, comme les autres lignes) |
| Choix sur l'**écran de fin de niveau** | ligne « Difficulté du niveau suivant : … » (ou « de la prochaine partie » après le dernier niveau) ; **flèches ← → seulement** |
| Jamais pendant un niveau | rien dans le menu pause ni en jeu ; la ligne de fin n'existe que sur l'écran de victoire |
| **Persistance par profil** | `settings.json` → `"difficulty": { "<profil>": "<niveau>" }` ; clé = identifiant du profil de contenu (`action`, `noct`, `signal`) |
| **`--difficulty <niveau>`** prioritaire pour la session, sans écraser | le niveau demandé s'applique à la session (y compris après F9 ou un changement de profil) ; le fichier n'est jamais écrit par la ligne de commande |
| **Normal par défaut** | aucun choix sauvegardé → Normal |
| Application **au niveau suivant** | chaque niveau capture la difficulté active à son lancement |
| **Redémarrage** conservé | les redémarrages (R, menu pause) recréent le monde avec la difficulté capturée, même si le joueur a changé le choix sur l'écran de fin entre-temps |
| **Retour à Normal avec avertissement** | niveau sauvegardé (ou demandé) absent du catalogue → Normal, avertissement dans le journal **et** en rouge sous le menu principal ; la valeur sauvegardée est conservée |
| **Aucun réglage sans catalogue** | profils livrés (Action, NOCT, SIGNAL) et chaîne sans `action04` : aucune ligne, rien lu, rien écrit ; aucun monde ne reçoit de difficulté (comme avant) |

Seul **Normal** est livré (`tools/Prototypes/action04/difficulty.json` inchangé). Sur la chaîne d'intégration + `action04`, la ligne affiche « Normal » et ne change pas (un seul niveau : ni son, ni sauvegarde).

### Fichiers

| Fichier | Rôle |
|---|---|
| `src/TopDown.Desktop/DifficultySelection.cs` (nouveau) | résolution (ligne de commande → préférence du profil → Normal ; repli Normal + avertissement), choix du joueur (`Cycle`), création d'un monde à une difficulté donnée (`CreateWorld`), libellés |
| `src/TopDown.Desktop/UserSettings.cs` | `Difficulty` (profil → niveau) ; clé `difficulty` écrite seulement si un choix existe |
| `src/TopDown.Desktop/GameHost.cs`, `Program.cs` | `--difficulty`, chargement à chaque session (démarrage, F9, changement de profil), journal |
| `src/TopDown.Desktop/Screens/MenuScreen.cs` | ligne du menu principal, aide (avertissement, ligne de commande) |
| `src/TopDown.Desktop/Screens/PlayScreen.cs` | capture au lancement du niveau, redémarrages, ligne et touches de l'écran de victoire |
| `tools/Prototypes/action04/locales/{fr,en}.json`, `manifest.json` | textes du pack (aucun texte ajouté à `Content/`) |
| `tests/TopDown.Tests/Action04ChoiceTests.cs` (nouveau) | tests E2 |
| `tests/TopDown.Tests/Action04IdentityTraceTests.cs` | `Trace` accepte une fabrique de monde (paramètre optionnel, comportement par défaut inchangé) |
| `tests/TopDown.Tests/Data/Action04/a04_choice_neutral/` (nouveau) | **fixture neutre** : `easy`, `normal`, `hard`, `extreme`, tous sans coefficient, plus les textes ; tests et essai manuel seulement |
| `tools/ci/action04_e2_smoke.sh`, `.github/workflows/ci.yml` | vérification dans le vrai jeu (Linux) |

`Content/`, `Mods/`, le cœur (`src/TopDown.Core`), le chargeur (`src/TopDown.Content`), les profils livrés et la garde thermique sont **inchangés**.

## 3. Décisions techniques mineures (autonomie, réversibles)

| # | Décision | Raison |
|---|---|---|
| T-1 | Clé de persistance = identifiant du profil de contenu, même avec des `--mod` en plus | « profil » au sens de `profiles.json` et du menu « Jeu » ; les packs d'essai se chargent sur le profil `action` |
| T-2 | Un niveau indisponible ne **réécrit pas** la préférence | le niveau revient de lui-même si le pack qui l'apporte est rechargé ; le joueur efface l'avertissement en choisissant un niveau |
| T-3 | Un choix fait **dans le jeu** remplace `--difficulty` pour le reste de la session et est sauvegardé | c'est un geste explicite du joueur ; la ligne de commande seule n'écrit jamais |
| T-4 | `--difficulty` inconnu ou absent du catalogue → Normal + avertissement (pas d'arrêt du programme) ; sans catalogue → ignoré avec avertissement ; casse et espaces ignorés | même règle que pour une préférence indisponible ; cohérent avec `--variant`, `--preset` |
| T-5 | Écran de fin : **flèches ← → fixes**, pas les lettres A/Q/D | les lettres servent au déplacement juste avant la victoire ; risque de changement involontaire. Les flèches déplacent aussi le joueur après la victoire (comme avant) ; l'image où le choix change n'est pas simulée |
| T-6 | Écran de fin = écran de **victoire** seulement (pas l'écran de mort) | l'écran de mort sert à recommencer le même niveau, dont la difficulté est conservée |
| T-7 | `CreateWorld` donne la difficulté au monde puis **rend aux définitions partagées** la valeur du chargeur | le monde garde la sienne (E1) ; aucune valeur choisie ne reste dans l'état partagé |
| T-8 | La ligne est affichée même avec un seul niveau (Normal) | « ligne de menu si le pack fournit le fichier » (proposition § 6) ; elle ne fait rien tant qu'il n'y a qu'un niveau |
| T-9 | Ordre de parcours : Facile, Normal, Difficile, Extrême, en boucle, niveaux absents sautés | ordre de `DifficultyKeys.Levels` (E1) |

## 4. Tests

`Action04ChoiceTests` (37 cas) :

- **Opt-in (T11)** : profils livrés `action`, `noct`, `signal` sans catalogue → pas de réglage, rien lu ni écrit ; préférence d'un autre profil intacte ; `--difficulty` ignoré avec avertissement ; chaîne sans `action04` → pas de réglage ; chaîne + `action04` → Normal seul, rien à choisir ni à sauvegarder.
- **Défaut et persistance (T9)** : Normal par défaut ; anciens fichiers (sans clé, `null`, `{}`, valeur vide) → Normal ; aller-retour par fichier ; indépendance par profil ; parcours dans l'ordre et en boucle ; niveaux absents sautés ; clé `difficulty` absente du fichier tant qu'aucun choix n'est fait.
- **Repli** : niveau sauvegardé retiré par un mod ou nom inconnu → Normal + avertissement, préférence conservée, niveau retrouvé quand il revient ; un choix efface l'avertissement.
- **`--difficulty`** : prioritaire sans écraser (même après une autre sauvegarde et un rechargement) ; casse et espaces ; niveau indisponible → Normal + avertissement ; un choix en jeu le remplace et est sauvegardé ; valeur vide = absente.
- **Niveau suivant, redémarrage (A4)** : séquence du jeu (capture au lancement, changement sur l'écran de fin, redémarrage, niveau suivant) ; tous les ennemis d'un monde reçoivent le niveau de création, jamais le joueur ; les définitions partagées restent telles que chargées.
- **Identité** : sans catalogue, monde identique (trace) à `GameWorld.Create` ; Normal atteint par le choix (et par un `--difficulty hard` replié sur Normal) donne **la même trace que la chaîne sans `difficulty.json`** sur `i01_combinee` et `first_night` ; les niveaux neutres de la fixture jouent exactement comme Normal.
- **Textes** : toutes les clés présentes en français et en anglais dans `action04` ; repli en anglais si un pack n'a pas les textes.

Suite complète : **1 830 tests, tous verts** en local (Linux). Les tests d'identité E1 (`Action04IdentityTraceTests`, références recalculées en CI) restent verts.

**Vérification dans le vrai jeu** (`tools/ci/action04_e2_smoke.sh`, CI Linux) : préférence `easy` lue ; `--difficulty hard` appliqué et fichier inchangé ; `--level first_night --difficulty hard` : journal `Level 'first_night', attempt 1: difficulty hard.` ; `--difficulty nightmare` → Normal + avertissement, fichier inchangé ; profil livré : aucune difficulté, fichier inchangé ; NOCT + `--difficulty` : ignoré avec avertissement ; sans fichier : Normal par défaut.

## 5. Mutations

Script : `mesures/mutations_script.py` (chaque mutation : reconstruction et **suite complète**). Journal : `mesures/mutations.txt`.

| # | Mutation | Résultat |
|---|---|---|
| M01 | choix sauvegardé pour tous les profils à la fois (global) | tuée |
| M02 | choix du jeu non sauvegardé | tuée |
| M03 | `"difficulty": null` d'un ancien fichier non réparé | tuée |
| M04 | choix vide écrit quand même dans le fichier | tuée |
| M05 | défaut = premier niveau du catalogue, pas Normal | tuée |
| M06 | `--difficulty` écrase la préférence | tuée |
| M07 | `--difficulty` ignoré (la préférence gagne) | tuée |
| M08 | un choix en jeu laisse `--difficulty` en vigueur | tuée |
| M09 | nom de `--difficulty` lu tel quel (casse, espaces) | tuée |
| M10 | repli silencieux (sans avertissement) | tuée |
| M11 | repli sur le premier niveau, pas sur Normal | tuée |
| M12 | le repli efface la préférence | tuée |
| M13 | l'avertissement reste après un choix | tuée |
| M14 | réglage proposé sans catalogue | tuée |
| M15 | profil sans catalogue : préférence effacée | tuée |
| M16 | profil sans catalogue : Normal imposé quand même | tuée |
| M17 | un seul niveau : « choisi » et sauvegardé quand même | tuée |
| M18 | le choix avance toujours (←/→ ignorés) | tuée |
| M19 | monde créé avec la difficulté des définitions, pas celle capturée | tuée |
| M20 | le choix reste dans les définitions partagées après la création | tuée |
| M21 | redémarrage avec le choix fait entre-temps (`PlayScreen` le relit) | **survivante attendue** |
| M22 | R1-01 : le menu rejoue ses sons génériques sur la ligne Difficulté | **survivante attendue** |
| M23 | R1-02 : l'avertissement revient sous la liste (place des aides des lignes) | **survivante attendue** |

**23 mutations, 20 tuées, 3 survivantes attendues (M21 à M23)** : elles portent sur `PlayScreen` et `MenuScreen`, qui ne s'instancient pas sans carte graphique (M22 et M23 : corrections R1, vérifiées aux étapes 2 et 8 du guide). M01 à M21 ont été exécutées sur `7e32b8f` ; depuis, `DifficultySelection`, `UserSettings` et les tests sont inchangés (vérifié : les 21 ancres sont intactes). Le contrat est couvert par `A_restart_keeps…` (séquence équivalente), par le journal `Level '…', attempt n: difficulty …` et par les étapes 5 à 7 du guide.

## 6. Captures (`captures/`, 1280×720, français)

| Capture | Ce qu'elle montre |
|---|---|
| `menu_action_livre.png` | profil Action livré : **aucune** ligne Difficulté |
| `menu_action04_normal.png` | chaîne d'intégration + `action04` : « Difficulté : Normal » |
| `menu_fixture_difficulty_hard.png` | fixture neutre + `--difficulty hard` : « Difficulté : Difficile » (préférence `easy` intacte dans le fichier) |
| `menu_action04_repli_normal.png` | préférence `easy` indisponible avec `action04` : Normal, avertissement en rouge sur sa propre ligne, sous le sous-titre (R1-02) |

L'écran de victoire n'a pas pu être capturé automatiquement (le pilote automatique ne termine pas de niveau) : il est vérifié au guide macOS (§ 8.4, étapes 5 à 7).

## 7. Contre-revue indépendante

Relecture par un agent distinct, sur le diff seul. **Aucun bloquant** ; les 8 points du contrat jugés tenus. Suites données :

| Constat | Suite |
|---|---|
| Flèches de l'écran de fin : aussi liées au déplacement | gardées (T-5), commentaire corrigé, image du changement non simulée, documenté |
| Son joué même quand rien ne change (Normal seul) | corrigé : son seulement si le choix change |
| `"difficulty": {}` écrit dans `settings.json` des profils livrés | corrigé : clé écrite seulement si un choix existe ; test ajouté ; le smoke vérifie aussi le profil livré |
| Le test du redémarrage rejoue la séquence sans `PlayScreen` | accepté : `PlayScreen` exige une carte graphique ; mutation M21 survivante attendue, vérification au guide (étapes 5–7) |
| `CreateWorld` laissait le choix dans les définitions partagées | corrigé (T-7) ; test ajouté |
| Tests d'identité faibles (avant/après sur le même contenu) | corrigé : comparaison avec la chaîne **sans** `difficulty.json` |
| État partagé entre tests | disparu avec T-7 |
| Essai manuel avec la fixture : un choix « Difficile » sauvé sous `action` provoque ensuite l'avertissement avec `action04` | voulu (T-2) ; le guide utilise un dossier de réglages temporaire |
| `--difficulty` suit les changements de profil (avertissement répété sur les profils sans catalogue) | voulu (« pour la session »), documenté |

## 7 bis. Révision R1 (contre-revue du porteur sur `fe7cc26`)

Contre-revue favorable avec deux réserves mineures et des compléments au guide. Le périmètre reste E2.

| Point | Correction |
|---|---|
| **R1-01** : sur la ligne Difficulté avec Normal seul, `CycleDifficulty` ne changeait rien, mais `MenuScreen.Update` jouait encore ses sons génériques (sélection, déplacement) | la ligne joue elle-même ses sons, **seulement si le choix change** (`MenuItem.OwnSounds`) ; le menu ne joue rien d'autre pour elle. Rien n'est sauvegardé sans changement (inchangé). La ligne reste visible |
| **R1-02** : l'avertissement « indisponible » s'affichait à la place de l'aide d'une ligne, donc il disparaissait ou se superposait quand une ligne (Modificateur) avait sa propre description | l'avertissement a **sa propre ligne**, entre le sous-titre et la liste (30 % de la hauteur, 18 points), affichée **quelle que soit la ligne sélectionnée** ; les aides des lignes restent sous la liste ; l'aide de la ligne Difficulté ne répète plus l'avertissement |
| Guide : zsh, variables non découpées | listes de packs en tableaux zsh/bash (`"${CHAIN[@]}"`), commandes testées sous zsh 5 |
| Guide : `--profile action` | ajouté à chaque essai concerné |
| Guide : isolation des réglages sous macOS | le jeu **écrit au lancement le chemin réel** des réglages et du journal (`Settings file: …; log file: …`) ; le guide le lit et **sauvegarde puis rétablit** le fichier. Cette procédure ne dépend pas de `XDG_CONFIG_HOME` et peut être relancée sans risque (testée avec et sans fichier préexistant) |
| Guide : journal | § 8.3 : où le lire, quand (il est réécrit à chaque lancement), lignes à rechercher pour le redémarrage et le niveau suivant |
| Vérification macOS | le smoke E2 tourne **aussi sur macOS** en CI et y est vert. Il lit le chemin annoncé par le jeu, dit si `XDG_CONFIG_HOME` est respecté, et sauvegarde puis rétablit un fichier trouvé ailleurs. Constat : sur macOS, `XDG_CONFIG_HOME` **n'est pas respecté** (réglages dans `~/Library/Application Support/TopDown`) |

Non-régression : 1 830 tests verts ; smoke E2 vert (cas « respecté » et « non respecté » essayés sur Linux). Mutations M22 et M23 ajoutées (§ 5).

## 8. Guide de réception sur macOS (révisé en R1)

Les commandes fonctionnent telles quelles dans **zsh** (Terminal par défaut de macOS) et dans bash. Les listes de packs sont des **tableaux** (`CHAIN=(…)`, utilisés sous la forme `"${CHAIN[@]}"`) : aucune variable n'est découpée implicitement. Chaque essai force **`--profile action`** (sauf l'essai NOCT).

### 8.1 Préparation

```zsh
cd <dossier du dépôt pain>
git fetch origin && git checkout claude/project-thread-8zu6t0 && git pull
dotnet build src/TopDown.Desktop -c Release
GAME=src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll
CHAIN=(--mods tools/Prototypes --mod action02 --mod action03 --mod action03e1 --mod action03e2 --mod action03e3 --mod action03e4 --mod integration01 --mod action04)
FIX=(--mods tests/TopDown.Tests/Data/Action04 --mod a04_choice_neutral)
```

### 8.2 Protéger vos réglages (procédure sûre, sans hypothèse sur `XDG_CONFIG_HOME`)

`AppPaths` place les réglages dans `Environment.SpecialFolder.ApplicationData`/TopDown. Le jeu **affiche désormais au lancement** le fichier qu'il utilise réellement (`Settings file: …; log file: …`). On le lit, on sauvegarde le fichier, on le remet à la fin :

```zsh
INFO="$(dotnet "$GAME" --profile action --mute --frames 1 | grep 'Settings file:')"
SETTINGS="$(print -r -- "$INFO" | sed -n 's/.*Settings file: \(.*\); log file: .*/\1/p')"
LOG="$(print -r -- "$INFO" | sed -n 's/.*; log file: \(.*\)\.$/\1/p')"
print -r -- "Réglages : $SETTINGS" ; print -r -- "Journal : $LOG"
if [ -f "$SETTINGS" ]; then cp -p "$SETTINGS" "$SETTINGS.avant-e2"; else touch "$SETTINGS.avant-e2.absent"; fi
```

(Une petite fenêtre s'ouvre et se ferme : c'est la lecture du chemin.) Dans bash, remplacer `print -r --` par `printf '%s\n'`.

Ce procédé ne dépend pas de `XDG_CONFIG_HOME`. La CI macOS (étape « Difficulty choice and persistence ») indique dans son journal si macOS respecte ou non cette variable. Résultat (run 50889182579, `b6c52e0`) : **non**. Sur macOS, le jeu utilise `~/Library/Application Support/TopDown/settings.json` même avec `XDG_CONFIG_HOME` défini (`Settings isolation: XDG_CONFIG_HOME is NOT honoured…`). La version du guide livrée en `fe7cc26`, qui s'appuyait sur cette variable, aurait donc modifié vos vrais réglages : la sauvegarde ci-dessus est **indispensable**.

Pour repartir d'un état vierge entre deux essais : `rm -f "$SETTINGS"`.

**Fin de l'essai** (remet vos réglages exactement comme avant) :

```zsh
if [ -f "$SETTINGS.avant-e2" ]; then mv "$SETTINGS.avant-e2" "$SETTINGS"
elif [ -f "$SETTINGS.avant-e2.absent" ]; then rm -f "$SETTINGS" "$SETTINGS.avant-e2.absent"
else print -r -- "Rien à restaurer (déjà fait, ou sauvegarde non faite)."; fi
```

Ce bloc ne fait rien s'il est relancé : il ne peut pas effacer vos réglages par erreur.

### 8.3 Lire le journal

Le jeu écrit chaque ligne **dans le Terminal** et dans `$LOG`. `$LOG` est **réécrit à chaque lancement** : le consulter après avoir quitté le jeu et avant de le relancer.

```zsh
grep -E "Difficulty of profile|attempt|not available|ignored" "$LOG"
```

Lignes utiles : `Difficulty of profile 'action': hard (saved|command line|default|fallback|choice)` au chargement ou après un choix ; `Level '<niveau>', attempt <n>: difficulty <niveau>` à **chaque lancement ou redémarrage** d'un niveau.

### 8.4 Essais

| # | Commande / geste | Attendu |
|---|---|---|
| 1 | `rm -f "$SETTINGS"` puis `dotnet "$GAME" --profile action` | profil Action livré : **pas** de ligne Difficulté ; en changeant « Jeu » vers NOCT puis SIGNAL : pas de ligne non plus |
| 2 | `dotnet "$GAME" --profile action "${CHAIN[@]}"` | « Difficulté : Normal » ; Entrée ou ←/→ sur la ligne : **aucun son**, rien ne change ; après avoir quitté, `grep difficulty "$SETTINGS"` ne renvoie rien |
| 3 | `dotnet "$GAME" --profile action "${FIX[@]}"` | « Difficulté : Normal » ; ←/→ : Facile, Normal, Difficile, Extrême (son à chaque changement) ; choisir **Difficile**, quitter, relancer la même commande : Difficile est conservé |
| 4 | `dotnet "$GAME" --profile action "${FIX[@]}" --difficulty extreme` | « Extrême » ; sur la ligne, l'aide « Fixée par --difficulty… » ; quitter ; `grep difficulty "$SETTINGS"` montre toujours `hard` ; relancer sans l'option : **Difficile** |
| 5 | `dotnet "$GAME" --profile action "${FIX[@]}"`, Jouer → niveau 1, le terminer | écran de victoire : « < Difficulté du niveau suivant : Difficile > » et « Flèches gauche / droite : changer » |
| 6 | sur l'écran de victoire : → (Extrême), puis **R** | le niveau recommence ; dans le Terminal : `Level '…', attempt 2: difficulty hard` (la difficulté de départ est conservée) |
| 7 | terminer à nouveau, Entrée (niveau suivant) ; ouvrir la pause (Échap) | Terminal : `Level '…', attempt 1: difficulty extreme` ; pause : Reprendre / Recommencer / Quitter seulement, aucune difficulté |
| 8 | quitter ; `dotnet "$GAME" --profile action "${CHAIN[@]}"` | « Difficulté : Normal » et, **sous le sous-titre**, en rouge : « Difficulté « extreme » indisponible : Normal » ; l'avertissement reste lisible en sélectionnant chaque ligne, y compris « Modificateur » avec un modificateur dont la description s'affiche sous la liste |
| 9 | `dotnet "$GAME" --profile action "${CHAIN[@]}" --difficulty hard` | Normal et avertissement « « hard » indisponible » (Difficile n'est pas livré) |
| 10 | `dotnet "$GAME" --profile noct --difficulty hard` | aucune ligne ; Terminal : « --difficulty hard is ignored » |
| 11 | `dotnet "$GAME" --profile action "${CHAIN[@]}" --level i01_combinee` | caméra D et combat au sol E4-15 inchangés (Normal = identité) |
| 12 | fin de l'essai (§ 8.2) | vos réglages sont rétablis |

## 9. Limites et anomalies

- Seul Normal est livré ; aucun effet de difficulté n'est visible en jeu (attendu).
- L'écran de victoire et la conservation au redémarrage ne sont pas testables automatiquement (fenêtre graphique) : couverts par la séquence équivalente dans les tests, le journal et le guide.
- Anomalies **maintenues**, ni masquées ni corrigées : #50 (empreintes de traces), #51 (segfault du smoke macOS, informatif), #52 (`check_render`).

## 10. Arbitrages du porteur

> **Réception validée le 22 décembre 2026** au SHA `7484016` (neuf essais), #57 fusionnée (`d41fbe6`). Décisions, avec l'énoncé complet des options :
>
> | Arbitrage | Option A | Option B | Décision |
> |---|---|---|---|
> | T-2 — Préférence indisponible | Conserver la préférence | La remplacer par Normal | **A** |
> | T-3 — Choix manuel après `--difficulty` | Le choix manuel devient prioritaire | La ligne de commande reste prioritaire | **A** |
> | T-5 — Touches sur l'écran de victoire | Flèches gauche/droite | Autres commandes | **A** |
>
> Ces trois choix confirment le comportement livré. E3-1, E3-2 et E3-3 : [spécification R2](../action-04-proposition/README.md), § 9.

Points tels qu'ils étaient ouverts à la livraison :

- T-5 : touches de l'écran de fin (flèches fixes) — à confirmer à l'essai.
- T-2 / T-3 : comportement de la préférence (conservée en cas d'indisponibilité ; un choix en jeu remplace `--difficulty`).
- Avant E3 (hors périmètre) : interactions relèvement / conditions d'assommement (rapport E1, § 7 bis).
