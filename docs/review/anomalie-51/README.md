# Anomalie #51 : plantages macOS intermittents

Base : `main` @ `0555ba1`. Aucun fichier du jeu n'est modifié. Mandat de nuit du 23 décembre 2026, point 1.

## 1. Résultat

Le plantage documenté de T7 sur la CI macOS survient au début de l'effacement du tampon de la fenêtre, dans le moteur OpenGL logiciel d'Apple. Avec T7 instrumenté (`i01_combinee`, 240 images), les témoins en 1280x720 s'arrêtent 3 fois sur 14, puis 8 fois sur 20, contre 0 sur 20 en 1024x640. La cause première n'est pas établie. Le 1024x640 est accepté comme atténuation limitée à la CI macOS, pas comme résolution du problème : **#51 reste ouverte**.

## 2. Mesures

Scène `i01_combinee`, commande de l'étape T7, 240 images par lancement.

| Série | Run | Lancements | Arrêts |
|---|---|---|---|
| Témoin 1 | 51440521948 | 14 | 3 |
| Témoin 2 | 51442371623 | 20 | 8 |
| Fenêtre de 1024x640 | 51442371623 | 20 | **0** |
| Sans tremblement de l'image (`--ground-fx off`) | 51442371623 | 11 (arrêté au premier) | 1 |
| Fenêtre effacée dès le début de l'image (`mesures/piste-rejetee.patch`) | 51442371623 | 11 (arrêté au premier) | 1 |
| Témoin sous `lldb`, avec historique des allocations | 51442371623 | 7 | 0 |

Ces chiffres sont à lire avec prudence : groupes petits, séries parfois interrompues tôt, lancements séquentiels au sein d'un même job (indépendance non établie) et alternance des rapports .NET. Ils portent sur T7 et ne se transposent pas directement à E3a. Aucun arrêt sur 20 ne signifie pas que le risque est nul.

## 3. Preuves

- **Piles natives** : `traces/arrets-natifs.txt` synthétise dix piles ; deux `.ips` et deux `.dmp.crashreport.json` sont joints.
- **Point d'arrêt** : `glClear` → `gldClearDrawBuffer` → `gldSetUInt`, dans `GLRendererFloat`. L'écriture vise une adresse invalide dès le début de l'effacement (`traces/desassemblage.txt`).
- **Côté jeu** : `GameHost.Draw` appelle `GraphicsDevice.SetRenderTargets`. Dans les témoins en échec du second run, le dernier marqueur est `window`, posé avant `SetRenderTarget(null)` ; `window bound` n'apparaît pas (`traces/run2-resume.txt`). L'arrêt précède donc la capture.
- **Taille réelle** : pour 1280x720 demandé, les traces montrent une zone de 1024x649 ou 1024x646 avec un pas de 1280 pixels.

## 4. Hypothèses non établies

- **Libération prématurée du tampon** : non observée, avec 0 arrêt sur 7 sous `lldb`.
- **Effet propre du redimensionnement** : non isolé, car le format et la charge changent aussi.
- **Responsabilité exclusive d'Apple** : non démontrée.
- **Mac physique** : non testé. On ne peut pas exclure un risque sur ce matériel.

Les variantes « sans tremblement » et « effacement anticipé » ont chacune subi 1 arrêt sur 11, avec `draw` comme dernier marqueur et sans pile native. On ne peut ni confirmer la même signature ni exclure une contribution de ces facteurs.

## 5. Atténuation et suivi

Sur la CI macOS seulement, `SMOKE_SIZE` vaut `1024x640` pour `first_night`, `installation`, T7, E2 et E3a. Les assertions sont inchangées. Linux garde 1280x720 par défaut ; Windows n'a pas de smoke graphique.

La PR #62 (`be7796e`), non intégrée à #63, lit déjà `${SMOKE_SIZE:-1280x720}` dans `tools/ci/action04_e3b_smoke.sh:14`. Cet héritage est à préserver.

Le job macOS 158974622328 du run 51445837157, rapporté réussi, est informatif et hors série. Le statut global du run ne suffit pas à valider ses étapes.

Le propriétaire ne réexaminera #51 qu'après les **dix prochaines exécutions smoke macOS complètes et consécutives sans plantage**, dans la configuration retenue :

- aucun déclenchement artificiel ; les jobs annulés, ignorés ou incomplets ne comptent pas ;
- vérifier toutes les étapes et consigner SHA, run, tentative, job, taille effective, résultats de T7, `check_render.py`, E2 et E3a, et captures ;
- ne masquer aucun échec par une relance ;
- en cas de récidive, suspendre la série, préserver les preuves et demander une décision avant toute nouvelle collecte.

## 6. Représentativité

Le zoom rapporté est de x1,222 sur macOS, contre x1,527 sur Linux. Le smoke macOS ne couvre plus la grande fenêtre, son redimensionnement, ni le HUD et le cadrage à cette taille.

Les seuils en pixels peuvent provoquer de faux rejets. Un niveau non contrôlé, hors Facile, peut donner de faux succès.

## 7. Reproduire la mesure

- **`mesures/diag-51.yml`** : workflow archivé. Il exige un push sur `claude/project-thread-qog9tv` **et** une modification de `.github/workflows/diag-51.yml`. Le copier sur une autre branche ne suffit pas : il faut d'abord adapter le filtre de branche, uniquement sur autorisation. Aucune exécution automatique n'est à entreprendre.
- **`mesures/trace51.patch`** : instrumentation temporaire, à ne pas intégrer.
- **`mesures/collect.sh`** : 1280x720 par défaut. Les options supplémentaires **remplacent** celles de T7 ; il faut donc fournir l'ensemble complet pour la taille de l'incident, par exemple `--level i01_combinee --passive --mash 2 --frames 240 --size 1024x640` pour T7 en 1024x640. Le dernier `--size` prime.

Borner les lancements, les arrêts et la durée. Conserver `summary.txt`, les codes de sortie et les rapports : le statut peut être vert malgré un code 139, et la collecte ne valide pas les pixels.
