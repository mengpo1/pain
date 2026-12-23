# Anomalie #51 : plantages macOS intermittents

Base : `main` @ `0555ba1`. Aucun fichier du jeu n'est modifié. Mandat de nuit du 23 décembre 2026, point 1.

## 1. Résultat

Le jeu s'arrête dans le **moteur OpenGL logiciel d'Apple** (`GLRendererFloat`), utilisé par le runner GitHub parce qu'il n'a pas de carte graphique. Au moment d'effacer la fenêtre, ce moteur écrit dans une zone de mémoire qui n'existe plus.

L'arrêt survient quand le jeu demande une fenêtre de 1280x720 sur l'écran du runner, trop petit pour elle. macOS la réduit alors à 1024x649 ou 1024x646. Avec une fenêtre de 1024x640, qui tient dans l'écran, aucun arrêt n'a été observé.

La correction proposée ne touche que la CI : lancer les essais macOS en 1024x640.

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

Si la taille de la fenêtre était sans effet, obtenir 0 arrêt sur 20 face à 8 sur 20 aurait une probabilité d'environ 0,2 % (test exact de Fisher, unilatéral).

## 3. Ce qui est prouvé

- **Le lieu de l'arrêt.** Les dix rapports natifs (`traces/arrets-natifs.txt`) ont la même pile : `glClear`, puis `gldClearDrawBuffer`, `gldSetUInt` et l'écriture fautive. Côté jeu, l'appel est `GraphicsDevice.SetRenderTargets`, depuis `GameHost.Draw` (`traces/*.crashreport.json`).
- **L'image visée est la fenêtre.** Dans le second run, la dernière étape écrite par le témoin est toujours « window », juste avant `SetRenderTarget(null)`.
- **Ce n'est pas un débordement.** L'écriture échoue sur la première ligne, au tout début de la zone. C'est l'adresse de départ qui n'est plus valable (`traces/desassemblage.txt`, `gldSetUInt` : `x0` égal à `x19`).
- **La fenêtre a été réduite.** Le moteur efface 1024x649 ou 1024x646 pixels, dans une image dont chaque ligne en compte encore 1280.
- **L'arrêt ne dépend ni de la capture finale, ni d'une image précise.** Il est survenu entre les images 153 et 237.
- **Le tremblement et le moment du premier effacement ne sont pas la cause.** Un arrêt a eu lieu sans l'un comme sans l'autre.

## 4. Ce qui est supposé

- **Une image de fenêtre libérée puis réutilisée par le moteur d'Apple.** C'est l'explication la plus simple d'une adresse de départ devenue invalide. L'historique des allocations devait le confirmer, mais aucun arrêt ne s'est produit sous `lldb`.
- **Pourquoi cette scène seulement.** `first_night` et `installation` ont la même fenêtre réduite et n'ont jamais planté. `i01_combinee` recrée ses images de travail à presque chaque image pendant l'élargissement de la vue (images 1 à 30). Cela peut pousser macOS à rendre plus vite la mémoire libérée. Non vérifié.
- **Pas de risque attendu sur un Mac réel.** Avec une carte graphique, macOS utilise un autre moteur que `GLRendererFloat`, donc cette pile n'y est pas attendue. Aucun essai n'a été fait sur un Mac réel dans ce lot.

Limite : les deux arrêts des séries « sans tremblement » et « effacée dès le début » n'ont pas laissé de rapport natif. Leur trace s'arrête à « draw », avant la composition de l'image, ce qui est compatible avec le même effacement mais ne le démontre pas.

## 5. Correction proposée

- `ci.yml`, job « Game smoke test (macOS) » : `SMOKE_SIZE: 1024x640`, utilisé par toutes les étapes.
- `action04_e2_smoke.sh` et `action04_e3a_smoke.sh` lisent cette variable. Sans elle, ils gardent 1280x720 : Linux ne change pas.
- Aucune assertion n'est assouplie et aucune relance automatique n'est ajoutée.

La PR #62 ajoute `action04_e3b_smoke.sh` et modifie `ci.yml`. Elle n'est pas touchée ici : après sa fusion, son script devra lire `SMOKE_SIZE` de la même façon.

**Critères de validation**

1. Le job macOS passe avec toutes ses vérifications, `check_render.py` compris.
2. Aucun `Segmentation fault: 11` sur les dix prochains jobs macOS. Au taux du témoin (11 arrêts sur 34), un job de cinq lancements échouerait environ 6 fois sur 7.
3. Si un arrêt réapparaît, relancer `mesures/collect.sh` avant toute autre correction.

**Non retenu** : borner la fenêtre du jeu à la taille de l'écran. Cela changerait le jeu livré pour un défaut observé seulement sans carte graphique.

## 6. Constat annexe

L'écart de zoom entre macOS (x1,222) et Linux (x1,527) sur cette scène vient aussi de la fenêtre réduite : la vue plus petite doit s'élargir davantage. En 1024x640, le zoom reste x1,222.

## 7. Refaire les mesures

`mesures/diag-51.yml` est le workflow de la comparaison. Il n'est plus actif : le copier dans `.github/workflows/` sur une branche d'essai. `mesures/trace51.patch` ajoute au jeu la trace des étapes, pour ce seul usage.
