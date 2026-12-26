# #52 — Fiabiliser le contrôle de rendu (`tools/ci/check_render.py`)

Étude et proposition, depuis `main` @ `0555ba1`. Seuls deux scripts de CI changent : ni le moteur, ni le contenu, ni les tests, ni `ci.yml`, ni la PR #62. Rien n'est fusionné.

## 1. Résultat

Le contrôle actuel accepte des images qui ne montrent pas ce qu'il annonce. Constaté sur 46 images du vrai jeu (`mesures/images_reelles.txt`) :

| Limite | Preuve |
|---|---|
| **L1.** « D élargie » n'est pas vérifié : seul un zoom non entier l'est. | Avec `--variant B` ou `C`, le cadrage par zones donne x1,171 et une échelle de menace de 1,000 : D n'y est pour rien, et le contrôle passe (`captures/d_et_variante_b.png`, D à gauche, B à droite). |
| **L2.** Le niveau n'est pas vérifié. | En mode « vue au repos » (Facile), 13 autres scènes de lutte sont acceptées à la place de `i01_combinee`. |
| **L3.** « Vue au repos » ne regarde que l'échelle de menace. | Les variantes B et C, vue pourtant élargie, passent aussi dans ce mode. |
| **L4.** La jauge de lutte est reconnue à sa seule couleur. | `a02_sight` et `a02_hall`, sans lutte, donnent 7 204 et 7 780 pixels « de jauge » (carrelage rose) pour un seuil de 400 ; la vraie jauge en donne 7 913. |
| **L5.** Le témoin négatif ne couvre que 3 contrôles sur 9. | On peut supprimer un à un les six autres (lutte, `sharp`, repos, plancher, bandeaux, jauge) sans que `--self-test` le voie (`mesures/mutations.txt`). |
| **L6.** Une option mal écrite est ignorée. | `--self-tets` sautait le témoin et rendait un succès. |

L'issue #52 demandait L1 et L2. Les autres sont apparues pendant l'étude. Aucun résultat passé n'est remis en cause : dans les journaux de CI relus (runs 51425915522 et 51435292935), les images contrôlées sont bien celles de `i01_combinee`, à l'échelle 1,310 sous Linux et 1,637 sous macOS (1,000 en Facile, comme prévu).

## 2. Correction proposée

Dans `check_render.py`, bibliothèque standard seulement :

1. le niveau doit être `i01_combinee`, dans les deux modes (L2 ; ferme aussi L4, cette scène n'ayant pas de carrelage rose) ;
2. l'échelle de menace doit être strictement supérieure à 1 quand la vue doit être élargie (L1) ;
3. au repos, l'échelle doit valoir 1 et le zoom être entier, en mode `integer` (L3) ;
4. un témoin négatif par contrôle, qui ne casse qu'une chose et doit être rejeté pour cette seule raison ; l'image noire, qui échoue à tout, est l'exception (L5) ;
5. une option inconnue arrête le script avec le code 2 (L6).

Dans `action04_e3a_smoke.sh`, un mot : le niveau Facile joue aussi le témoin négatif, sans quoi le mode « repos » n'en aurait pas.

Les seuils de l'image (luminance, plancher, bandeaux, jauge) ne changent pas. Le témoin complet prend environ 2,0 s au lieu de 1,4 s.

## 3. Critères de validation

| | Critère | État |
|---|---|---|
| V1 | Les images nominales restent acceptées : Normal, Difficile, Extrême et Facile (au repos). | Oui en local ; CI : voir la PR |
| V2 | Les variantes B et C sont rejetées dans les deux modes. | Oui, 4 faux succès → 0 |
| V3 | Toute autre scène est rejetée dans les deux modes. | Oui, 13 faux succès → 0 |
| V4 | Chaque contrôle a un témoin : le supprimer fait échouer `--self-test`. | Oui, 12/12 (avant : 3/9) |
| V5 | Chaque témoin, sauf l'image noire, est rejeté pour une seule raison, celle attendue. | Oui, vérifié par le script à chaque exécution |
| V6 | Les seuils, le moteur, le contenu et `ci.yml` sont inchangés. | Oui, voir le diff |
| V7 | La CI Linux est verte ; sous macOS, le contrôle passe sur chaque image produite. | Voir la PR |

Le job de rendu macOS peut rester rouge à cause de #51 (arrêt du jeu avant l'image). V7 se lit donc sur les lignes `OK: real frame` du journal, pas sur la couleur du job.

## 4. Limites conservées

- **Variante A en Facile.** Si D était entièrement désactivée, la vue resterait au repos et le contrôle « repos » passerait. Le journal n'indique pas la variante : le vérifier demanderait de modifier le moteur. Les trois autres niveaux, où D doit élargir la vue, détectent ce cas.
- **Jauge.** Elle reste reconnue par sa couleur. C'est suffisant dans `i01_combinee`, à revoir si le script sert un jour à une autre scène.
- **Comparaison à une image de référence : non retenue.** L'image est identique au bit près entre trois lancements locaux, mais les comptes de pixels diffèrent déjà un peu entre cette machine et le runner Linux (2 734 et 2 732 pixels de bandeau), et la fenêtre macOS fait 1024 × 649. Il faudrait une référence par machine, à refaire à chaque changement visuel.
- **#50 et #51** ne sont pas traitées ici.

## 5. Arbitrage

**A1.** Accepter le lot entier, ou seulement L1 et L2 comme écrit dans l'issue ? Recommandation : le lot entier, car il ne touche que des scripts de CI et ses ajouts viennent de faux succès constatés.

## 6. Reproduire

Linux avec Xvfb, depuis la racine. Sous macOS, retirer la partie `xvfb-run … "-screen 0 1280x720x24"`.

```bash
dotnet build src/TopDown.Desktop -c Release
packs=(--mods tools/Prototypes)
for m in action02 action03 action03e1 action03e2 action03e3 action03e4 integration01 action04; do packs+=(--mod $m); done
image() { n=$1; shift; xvfb-run -a -s "-screen 0 1280x720x24" dotnet src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll --profile action "${packs[@]}" --level i01_combinee --passive --mute --frames 240 --size 1280x720 --screenshot /tmp/$n.png "$@" > /tmp/$n.log 2>&1; }
image normal --difficulty normal --mash 2
image facile --difficulty easy --mash 1
image b --difficulty normal --mash 2 --variant B
python3 tools/ci/check_render.py /tmp/normal.png /tmp/normal.log --self-test                  # accepté
python3 tools/ci/check_render.py /tmp/facile.png /tmp/facile.log --view-at-rest --self-test   # accepté
python3 tools/ci/check_render.py /tmp/b.png /tmp/b.log                                        # rejeté : D n'élargit pas la vue
python3 docs/review/integration-01-52/mesures/mutations_check_render.py tools/ci/check_render.py /tmp/normal.png /tmp/normal.log /tmp/facile.png /tmp/facile.log
```
