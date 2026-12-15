# ACTION-02/E1 — Dézoom selon les menaces armées en vision directe (variante D)

Mandat : [mengpo1/pain#30](https://github.com/mengpo1/pain/issues/30), suite de [#26](https://github.com/mengpo1/pain/issues/26) et de l'arbitrage du porteur du 13 décembre 2026 sur la PR [#28](https://github.com/mengpo1/pain/pull/28).
Base dépendante : **branche `claude/action-02-e0`, figée à `fbc93f8ea1c6ef6ee6854e458335179678d65692`** (PR #28, non fusionnée). Branche de travail : `claude/project-thread-3lhdjb`, partie de ce SHA. La PR E1 vise `claude/action-02-e0` pour n'afficher que le delta E1. Rien n'a été poussé sur #28 ; #25 et #29 sont intactes.
Statut : **essai expérimental, valeurs d'essai, aucune fusion demandée.** Arrêt pour revue indépendante et essai du porteur.

## 0. En bref

- **Variante D**, par défaut dans le pack d'essai : le combat est exactement celui de A (même IA, mêmes délais, mêmes armes, même létalité, vérifié pas à pas). Seul le cadrage change : la vue au repos est celle de A ; elle **s'élargit seulement pour montrer les ennemis armés que le joueur voit directement**, et revient à la vue de A quand il n'y en a plus au loin, même en grande salle.
- **Menace admissible** : acteur vivant, hostile au joueur, tenant une arme à feu chargée, dont le corps est en vue directe géométrique depuis le joueur (murs, portes fermées et mobilier opaque cachent ; vitre et mobilier bas non), dans la distance d'où il pourrait tirer. Indépendant de la caméra, de la souris et de l'orientation de l'ennemi (un garde de dos compte). Ni radar ni pictogramme.
- **Valeurs d'essai** : dézoom 0,25 s, rezoom 0,5 s, maintien 0,8 s après une perte de vue, marge 32 unités, hystérésis 24 unités, **hauteur maximale 800 unités** (mesurée, voir § 4.3 ; préréglages 650 et 950 pour comparer).
- **Résultats mesurés** (modèle de la caméra telle qu'elle est dessinée, suivi et inclinaison vers le curseur compris) :
  - premiers tirs partis de hors écran le long des parcours : **A 77 à 100 % → D 0 %** dans la grande salle, la salle à sept gardes, les couloirs et la scène des obstacles (16:9 et 4:3), et dans l'entrepôt en 16:9 ;
  - entrée brutale d'un tireur dans la ligne de vue (30 cas par écran) : **A 12 à 30 tirs sur 30 hors écran → D 0 sur 30** sur les cinq écrans étudiés, en zoom exact comme en zoom entier ; le tireur est entièrement à l'écran **0,00 à 0,10 s** après être devenu visible (0,18 s au pire en zoom entier), soit **0,13 à 0,32 s avant son tir** (le tir part toujours 0,317 s après, comme en A) ;
  - aucun dévoilement indirect : même scène avec et sans gardes cachés derrière une porte, des caisses et un mur, différence de cadrage **exactement nulle** (5 graines, 820 à 1 426 pas comparés) ;
  - coût de l'observateur : 0,4 à 6 µs par pas de simulation, moins de 0,1 % du budget d'un pas à 120 Hz.
- **Cas résiduels, non masqués** : Maj (regard au loin) reste libre et peut sortir un tireur de l'écran (20 à 30 cas sur 30 si l'on regarde à l'opposé) ; au-delà de 800 unités de hauteur, plusieurs menaces très éloignées sur des côtés opposés ne tiennent plus toutes (aucun cas sur les parcours mesurés avec 800, 3 à 9 % des premiers tirs avec 650) ; le tir reste rapide (0,317 s) : D montre le tireur, il ne donne pas le temps de l'esquiver.
- **Opt-in** : tout reste dans le pack d'essai `tools/Prototypes/action02` (`fairness.json`), qu'aucun profil ne charge. Aucun fichier sous `Content/` ou `Mods/` modifié, garde thermique intacte. A, B et C de l'E0 restent accessibles (touches `1` `2` `3`).
- **Tests** : 844 au total, 0 échec (67 nouveaux ou étendus pour E1, dont 21 pour R1). **38 mutations, 38 tuées** (30 de l'E1, 8 de R1).
- **Correction R1** (relecture de la PR, § 5.1) : une menace cachée pendant la fin d'un dézoom pouvait laisser la vue continuer vers l'ancien objectif, de 0,124 au plus en échelle (45 unités de hauteur). Défaut reproduit, puis corrigé en trois lignes. Après la correction, aucun élargissement n'est dû à une menace cachée sur les 144 instants mesurés. Aucune valeur réglée ne change, et les mesures d'entrée, de parcours et de dévoilement sont identiques à l'octet près.

Essayer (macOS, depuis la racine du dépôt) :

```bash
dotnet run --project src/TopDown.Desktop -c Release -- --profile action --mods tools/Prototypes --mod action02 --level a02_hall
```

Protocole complet : [§ 9](#9-protocole-manuel-macos).

![A et D au même instant dans la grande salle](hall_ad.jpg)

*Grande salle, pilote automatique, même instant (1,75 s), écran 1512 × 982. À gauche A : le garde du nord est coupé par le bord haut de l'écran (il tire 0,3 s plus tard). À droite D : la vue s'est élargie (étiquette `x1.39 702`) et montre le garde (sous le curseur) et la salle. Séquence animée : [`hall_ad.gif`](hall_ad.gif).*

---

## 1. Contrat du mandat et réponse

| Exigence de #30 | Réponse dans D |
|---|---|
| Dézoom seulement pour un acteur vivant hostile, arme à distance utilisable, assez éloigné, ligne de vision directe géométrique depuis le joueur, indépendante de la caméra et de l'orientation de l'ennemi | `ThreatFraming.IsArmedThreat` (vivant, hostile, arme à feu non vide) et `PlayerSees` (ligne de vue `Blocking.Vision` depuis le centre du joueur vers le centre ou un bord du corps). « Assez éloigné » : seul un tireur qui sortirait de la vue au repos, marge comprise, demande un élargissement. Aucune lecture de la caméra, de la souris ni de l'orientation (`A_far_gunman_in_sight_widens_the_view_even_with_its_back_turned`, `Where_the_player_aims_changes_nothing_to_the_view`). |
| Pas de déclenchement derrière obstacle opaque, mur, porte fermée ; vitre admissible ; tester occultation partielle, porte mobile, ouverture, verre, mobilier | Scène `a02_sight` : vitre et table montrent, porte fermée, caisses et mur cachent ; une porte ouverte montre (`Glass_and_a_table_…`, `An_open_door_shows_what_it_hid`, `A_body_half_hidden_by_a_corner_…`). Voir § 2. |
| Hors écran mais géométriquement visible : peut déclencher. Entièrement caché : jamais | Oui (c'est le cas général des tireurs lointains). `Hidden_enemies_never_change_the_view` et la sonde `e1_hidden` : différence nulle. |
| Suivre la menace la plus contraignante ; menaces opposées : ne pas cadrer une seule | L'échelle demandée est le maximum, par axe, de ce qu'exige chaque menace ; le centre reste sur le joueur, l'inclinaison vers le curseur est bornée pour garder toutes les menaces (§ 3.3). `Threats_on_opposite_sides_are_all_framed_…`, scène `a02_opposed`. |
| Rezoom progressif au rapprochement, désarmement, décès, disparition ; zoom normal sans menace lointaine, même en grande salle | Retour en 0,5 s ; une menace en vue qui meurt ou perd son arme est lâchée aussitôt (`The_view_widens_in_a_quarter_second_…`, `The_view_shrinks_as_a_threat_comes_closer`, `An_empty_gun_is_no_threat_…`). Salle vide ou menaces proches : vue de A. |
| Temporisation sur occlusion transitoire : maintient un zoom acquis, ne déclenche jamais un nouveau dézoom | 0,8 s, au plus la vue atteinte au moment de la perte, depuis la dernière position vue (`A_threat_lost_from_sight_holds_…`, `A_threat_glimpsed_for_one_step_does_not_widen_…`, `A_hidden_threat_holds_the_view_where_it_was_last_seen_…`, `A_hidden_threat_never_widens_the_view`). |
| Éviter pompage, basculements, effet des secousses et de la souris ; conserver Maj | Hystérésis 24 unités, ressort critique sans dépassement, aucune entrée de la souris ni des secousses dans le calcul ; Maj laissé libre (§ 3.3, § 6). |
| Aucune restriction d'engagement ni préparation ; IA, délais, armes, létalité comme A ; pas d'immunité, ralentissement, perception modifiée | D ne fait qu'observer : `Variants_A_B_and_D_play_like_the_game_without_the_settings` (9 niveaux × 2 graines × 1 800 pas) et `Variants_A_B_and_D_leave_a_duel_as_it_is`, identité pas à pas ; mutation « le cadrage tire un nombre aléatoire » tuée par 14 tests. |
| Valeurs 0,25 / 0,5 / 0,8 s ; nominal 400 ; maximum à mesurer | § 3.4 et § 4.3. |
| Calcul stable selon axes, ratios, décentrage ; mesurer si la caméra ne peut pas révéler avant le tir | Calcul par axe sur la vue au repos réelle de l'écran ; § 4.1 et § 7. Aucun retard de tir réintroduit. |
| A/B/C conservés, D par défaut, mode de rendu réglable, opt-in ACTION, profils et garde thermique inchangés | Touches `1` à `4`, `6` pour le rendu ; `"variant": "D"` dans le seul `fairness.json` du pack d'essai ; tests d'opt-in de l'E0 toujours verts. |

## 2. Qu'est-ce que « visible » ? (rendu, optique, tir, IA)

Le mandat demande de ne pas confondre quatre choses. Constat dans le code de la base `fbc93f8` :

1. **Le rendu actuel d'ACTION** (thème `neon`, `hideUnseenActors: false`) dessine **tout ce qui tombe dans le cadre**, murs compris : vue de dessus, sans brouillard. Un garde derrière un mur mais dans le cadre est donc dessiné. Le rendu ne fournit pas de notion d'occultation pour ACTION.
2. **La visibilité optique du moteur** existe déjà : c'est le test `Physics.HasLineOfSight(…, Blocking.Vision)`. Le thème thermique (NOCT, SIGNAL) s'en sert pour cacher les acteurs hors de vue, et les gardes s'en servent comme yeux. Ce qui le bloque : tuiles `blocksVision` (murs ; pas la vitre, ni la vitre brisée), portes dont la définition bloque la vue (bois et métal : oui) **selon leur angle du moment**, accessoires `blocksVision` (caisses de l'entrepôt ; pas les tables, chaises ni plantes par défaut).
3. **La ligne de tir** est un autre masque (`Blocking.Projectiles`) : la vitre arrête les balles jusqu'à ce qu'elle casse mais laisse voir ; une table peut arrêter les balles sans cacher.
4. **La connaissance de l'IA** (cône de vision, portée 430, état d'alerte) n'est pas réciproque : un garde de dos ne voit pas le joueur que le joueur voit.

**Choix pour D** : la visibilité optique (2), depuis le centre du joueur, vers le centre du corps de l'ennemi **ou l'un de ses deux bords** (à 0,9 rayon de part et d'autre, perpendiculairement) : un corps à moitié caché par un angle compte comme vu. C'est la règle du thermique, élargie au corps entier ; elle ignore (3) et (4). Réglage `bodySides` pour revenir au seul centre. Choix expérimental documenté pour les obstacles ambigus :

| Obstacle | Propriété réelle | D |
|---|---|---|
| Mur, pilier | `blocksVision` | cache |
| Vitre (intacte ou brisée) | ne bloque pas la vue | **montre** |
| Porte fermée (bois, métal) | `blocksVision` | cache |
| Porte entrouverte ou en mouvement | segment tournant, testé à chaque pas | montre ce qui est dans l'ouverture |
| Caisses de l'entrepôt | accessoire `blocksVision` | cache |
| Table, mobilier bas | accessoire sans `blocksVision` | **montre** (on voit par-dessus) |

## 3. Conception

### 3.1 Un observateur, pas un état de la simulation

`ThreatFraming` (nouveau, `src/TopDown.Core/Fairness/`) est mis à jour **à la fin de chaque pas** de simulation, quand la variante D est active, depuis `GameWorld.Step` → `FairnessRuntime.AfterStep`. Il lit les acteurs, leurs armes et les lignes de vue, n'écrit rien dans le monde, ne tire aucun nombre aléatoire, et rien dans la simulation ne le lit. C'est ce qui garantit l'identité A / D, vérifiée pas à pas.

Différence avec B/C : le cadrage de l'E0 était un état de la simulation (C en avait besoin pour l'enveloppe). Celui de D peut dépendre de l'écran, puisque rien n'en dépend : il reçoit de `PlayScreen` la **vue au repos réellement dessinée** (`RestHalfSize`, issue du zoom entier de A sur cette fenêtre) et calcule une **échelle** appliquée à cette vue. Un écran large n'élargit donc que ce qui ne tient pas déjà.

### 3.2 Calcul de l'échelle

Pour chaque menace vue, à la position relative `(dx, dy)` : `s = max(1, (|dx| + marge) / demi-largeur, (|dy| + marge) / demi-hauteur)`. L'échelle demandée est le maximum des `s`, plafonné à `hauteur maximale / hauteur au repos`. Puis :

- **hystérésis** : la cible suit la demande vers le haut tout de suite ; vers le bas seulement quand la demande a baissé de plus de 24 unités (en demi-hauteur), et alors jusqu'au bout. Sans menace lointaine (demande 1), retour au repos. **R1** : tant qu'une menace est cachée (maintenue), la bande peut garder la largeur atteinte mais plus l'objectif au-delà : l'objectif retenu par la bande est ramené à `max(demande, min(objectif, échelle courante))`. Une menace cachée ne fait donc jamais continuer un dézoom en cours ;
- **mouvement** : ressort critique en zoom (1 / échelle), 98 % du changement en 0,25 s à l'élargissement, 0,5 s au resserrement ; départ doux, jamais de dépassement de la cible ; si la cible change sous une vue en mouvement, la vue repart du repos vers la nouvelle cible au lieu de continuer sur son élan (correction trouvée par les mutations, § 5) ;
- **portée** : une menace compte dans la distance d'où elle pourrait tirer dans le jeu actuel, soit la portée de son arme dans la limite de sa vue (430 pour un garde). Un fusil à 470 unités ne voit pas le joueur et ne peut donc pas tirer : il ne dézoome pas. Réglages `weapon` et `unlimited` pour comparer.

### 3.3 Caméra : centre, inclinaison, Maj

La caméra reste centrée sur le joueur avec son suivi souple. L'inclinaison vers le curseur (jusqu'à 90 unités) est **bornée** tant que des menaces comptent, de façon que toutes restent dans la vue avec leur marge (`CentreBounds`). Une menace d'un seul côté peut donc tirer le centre vers elle quand la vue n'est pas encore assez large ou au plafond : la sonde montre que c'est ce qui garde un tireur à 430 unités en haut de l'écran malgré le plafond. Si les menaces ne tiennent pas, le centre se place à mi-chemin, sans en privilégier une. Le zoom lui-même ne dépend jamais de la souris. **Maj (regard au loin) n'est pas borné** : c'est un choix délibéré du joueur, conservé tel quel.

### 3.4 Rendu pixel art

À échelle 1, la caméra appelle exactement le chemin de A (zoom entier) : au repos, l'image de D est celle de A. Élargie, elle utilise le mode de rendu réglé (`sharp` par défaut, touche `6`, option `--pixel-zoom`). En mode `integer`, le facteur entier est arrondi **vers le bas** pour que la vue soit au moins aussi large que demandé : les changements se font alors par sauts (sur 1080p : × 3 → × 2 → × 1).

### 3.5 Réglages (`fairness.json`, section `threats`)

| Clé | Valeur d'essai | Rôle |
|---|---|---|
| `maxViewHeight` | 800 | hauteur visible maximale (unités) |
| `margin` | 32 | marge autour du centre d'une menace (corps, retard de la caméra) |
| `widenTime` / `narrowTime` | 0,25 / 0,5 s | durée de l'élargissement / du resserrement (98 %) |
| `holdTime` | 0,8 s | maintien après une perte de vue |
| `hysteresis` | 24 | baisse de demande nécessaire avant de resserrer |
| `reach` | `engagement` | portée prise en compte (`weapon`, `unlimited`) |
| `bodySides` | `true` | un bord du corps vu suffit |
| `keepThreatsInView` | `true` | inclinaison vers le curseur bornée (Maj libre) |

Préréglages ajoutés (touche `5`) : `d-max-650`, `d-max-950`, `d-portee-arme`, `d-sans-maintien`, `d-centre-libre`. Ceux de l'E0 restent.

## 4. Mesures

Sondes inertes dans une exécution normale : [`tests/TopDown.Tests/Probes/Action02E1Probes.cs`](../../../tests/TopDown.Tests/Probes/Action02E1Probes.cs). Fichiers bruts dans [`mesures/`](mesures/). Modèle de caméra : vue au repos de l'écran (facteur entier `round(hauteur / 400)`), échelle de D, zoom exact ou entier, suivi 9/s, inclinaison vers le curseur et ses bornes ; secousses non modélisées (12 + 14 unités au plus fort impact, couvertes en partie par la marge). « À l'écran » : tout le corps (rayon 10) dans l'image.

### 4.1 Entrée brutale dans la ligne de vue

Un garde face au joueur immobile, derrière un écran opaque qui disparaît : il entre d'un coup dans la ligne de vue (et voit le joueur). Pistolet et fusil, trois directions (haut, droite, diagonale), cinq distances (200 à 430) : 30 cas par ligne ([`mesures/e1_entry.txt`](mesures/e1_entry.txt)). Le tir part **0,317 s** après l'entrée dans tous les cas, en A comme en D.

| Écran | Zoom | Curseur | A : 1ers tirs hors écran | D : 1ers tirs hors écran | D : à l'écran après (médiane / max) | D : préavis avant le tir (médiane / min) |
|---|---|---|---|---|---|---|
| 4:3 1024×768 | exact | vers la menace | 26/30 | **0/30** | 0,058 / 0,100 s | 0,258 / 0,217 s |
| 4:3 1024×768 | exact | à l'opposé | 30/30 | **0/30** | 0,108 / 0,125 s | 0,208 / 0,192 s |
| 16:10 1440×900 | exact | vers / opposé | 17 / 26 | **0 / 0** | ≤ 0,142 s | ≥ 0,175 s |
| Mac 1512×982 | exact | vers / opposé | 12 / 24 | **0 / 0** | ≤ 0,133 s | ≥ 0,183 s |
| 16:9 1920×1080 | exact | vers / opposé | 22 / 28 | **0 / 0** | ≤ 0,125 s | ≥ 0,192 s |
| 21:9 2560×1080 | exact | vers / opposé | 18 / 23 | **0 / 0** | ≤ 0,125 s | ≥ 0,192 s |
| tous | entier | vers / opposé | 12 à 30 | **0** | ≤ 0,183 s | ≥ 0,133 s |
| tous | les deux | opposé + **Maj** | 30/30 | **19 à 30/30** | — | — |

- Garde de dos (il ne tire pas) : D le montre aussi, 0 à 0,11 s après l'entrée ; A ne le montre jamais au-delà de la vue au repos.
- Au plafond (tireur à 430 en haut, 16:9) : l'échelle s'arrête à 2,22, et c'est l'inclinaison bornée qui achève de le montrer.

### 4.2 Parcours dans les niveaux

Le joueur suit un trajet fixe à 250 u/s sans riposter, 30 graines, 16:9 1920×1080 et 4:3 1024×768 ([`mesures/e1_walks.txt`](mesures/e1_walks.txt)). Comparaison avec l'E0 (même parcours, vue au repos centrée) : [§ 4.4 du rapport E0](../action-02/README.md#44-rencontres-le-long-dun-parcours).

| Niveau | Premiers tirs hors écran, A (16:9 / 4:3) | D | E0 : B / C | Préavis médian D (16:9) | Élargissements par partie | Temps élargi | Hauteur demandée p50 / p90 / max |
|---|---|---|---|---|---|---|---|
| a02_hall (3 gardes) | 100 % / 100 % | **0 % / 0 %** | 27 % / 0 % | 0,25 s | 2,2 | 58 % | 730 / 864 / 924 |
| a02_hall_crowd (7) | 91 % / 91 % | **0 % / 0 %** | 17 % / 0 % | 0,82 s | 1,9 | 48 % | 702 / 864 / 864 |
| a02_corridors | 86 % / 86 % | **0 % / 0 %** | 0 % / 0 % | 0,25 s | 1,0 | 21 % | 451 / 513 / 531 |
| a02_sight (obstacles) | 77 % / 77 % | **0 % / 0 %** | — | 1,17 s | 1,3 | 100 % | 435 / 457 / 581 |
| a02_opposed (de dos) | aucun tir | aucun tir | — | — | 3,0 | 17 % | 766 / 768 / 875 |
| warehouse | 100 % / 0 % | **0 % / 0 %** | 0 % / 0 % | 0,38 s | 2,0 | 66 % | 426 / 448 / 448 |
| demo, offices | 0 % | 0 % | 0 % | 0,50 / 1,62 s | **0** | **0 %** | — |

- Le joueur passif meurt 30 fois sur 30 en A comme en D (même simulation) : D ne rend pas le jeu moins létal, il rend les tireurs visibles.
- `demo` et `offices` : D ne bouge jamais sur ces parcours, aucun tireur lointain n'y est en vue : la vue reste celle de A.
- Le préavis médian de D (0,25 s dans la grande salle) est inférieur à celui de C (0,86 s) : D ne retarde aucun tir. C'est la conséquence attendue de l'arbitrage (comportement de combat original).

### 4.3 Hauteur maximale

Hauteurs demandées par les menaces en vue (16:9, tous les parcours, pas où une menace lointaine compte), avant plafond : p50 626, p75 768, p90 841, p95 864, max 924. Part au-dessus de 650 : 44,7 % ; 800 : 11,9 % ; 900 : 0,5 % ; 950 : 0 %.

| Plafond | 1ers tirs hors écran, a02_hall / a02_hall_crowd | Temps au plafond (a02_hall) | Zoom au plafond sur 1080p (vue au repos 360) |
|---|---|---|---|
| 650 | 9 % / 5 % | 30 % | × 1,66 (pixel du monde ≈ 1,7 pixel écran) |
| **800** | **0 % / 0 %** | 9 % | × 1,35 |
| 950 | 0 % / 0 % | 0 % | × 1,14 |

800 est la plus petite valeur essayée sans tir hors écran sur les parcours mesurés ; elle est atteinte 4 à 9 % du temps dans les grandes salles. 950 n'apporte rien de mesurable et réduit encore la taille des personnages. La lisibilité réelle est à juger sur le Mac (§ 9, étape 6) : sur un écran de 982 pixels, 800 unités donnent un personnage d'environ 25 pixels de large.

### 4.4 Aucun dévoilement indirect

`a02_sight` avec les gardes cachés (porte, caisses, mur) contre la même scène sans eux, le joueur porté sur le même trajet : différence maximale de l'échelle **0,000000** sur 820 à 1 426 pas selon la graine, jusqu'à ce qu'un garde sorte réellement dans la ligne de vue ([`mesures/e1_hidden.txt`](mesures/e1_hidden.txt)). Même vérification dans le test `Hidden_enemies_never_change_the_view`.

### 4.5 Coût

Par pas de simulation, meilleur de 5 : D ajoute les lignes de vue de l'observateur, 0,8 → 1,1 µs dans la salle à sept gardes, 8,7 → 12,8 µs dans l'entrepôt, 5,1 → 7,2 µs dans les bureaux (mesure refaite avec R1 ; la première exécution donnait 1,2 → 1,6, 16,1 → 22,5 et 9,7 → 13,1 µs), soit moins de 0,1 % des 8 333 µs d'un pas à 120 Hz ([`mesures/e1_cost.txt`](mesures/e1_cost.txt) ; la mesure varie d'une exécution à l'autre). Rendu : en OpenGL logiciel (sans carte graphique), 15,9 ms par image en A contre 18,8 à 29,6 ms en D élargi selon le mode, parce qu'une plus grande partie du monde est dessinée dans une image plus grande ([`mesures/e1_frame_time.txt`](mesures/e1_frame_time.txt)). Indicatif seulement, à refaire sur le Mac.

### 4.6 Menaces cachées pendant le dézoom (R1)

Sonde `Hidden_during_the_widening` ([`mesures/e1_r1.txt`](mesures/e1_r1.txt)). Vue au repos 640 × 360, menaces cachées à chacun des 48 premiers pas (0 à 0,4 s) d'un dézoom de 0,25 s. Il y a trois cas :
- **une** : un tireur à 300 au-dessus ;
- **deux** : un second tireur à 300 en dessous, les deux cachés ensemble ;
- **mixte** : celui du haut est caché, et un tireur à 290 en dessous reste en vue (sa demande est dans la bande du premier).

« Permis » désigne l'échelle du dernier pas où les menaces étaient vues, ou, dans le cas mixte, ce que demande celle qui reste en vue si c'est plus.

| Cas | Code 82be61a : instants en dépassement, pire excès | Avec R1 |
|---|---|---|
| une | 27 sur 48 (caché à partir de 0,175 s), **0,124** (45 unités) | **0 sur 48**, 0 |
| deux | 27 sur 48, **0,124** (45 unités) | **0 sur 48**, 0 |
| mixte | 47 sur 48, **0,056** (20 unités) | **0 sur 48**, 0 |

Le cas mixte n'était pas signalé par la relecture. Il dépassait à presque tous les instants parce que la menace restée en vue maintenait la demande dans la bande.

Les sondes d'entrée brutale, de parcours et de dévoilement indirect (§ 4.1, 4.2 et 4.4), rejouées avec R1, donnent des fichiers identiques à l'octet près : sur ces scénarios, la correction ne change rien.

## 5. Tests automatisés et mutations

- `tests/TopDown.Tests/Action02E1ThreatFramingTests.cs` : 33 tests (53 cas) sur la définition de la menace, les obstacles, le maintien, l'hystérésis, les durées, le plafond, les ratios d'écran, les menaces multiples et opposées, l'indépendance à la visée.
- `Action02FairnessTests` étendu : identité pas à pas de D avec le jeu sans réglages sur 9 niveaux (dont les deux nouvelles scènes) et 5 duels ; les nouvelles scènes se chargent sans diagnostic.
- Total : **844 tests, 0 échec** en local (Linux, Release, compilation complète sans avertissement). Les 777 de la base restent verts.

**Mutations** (script [`mesures/mutations.py`](mesures/mutations.py), une mutation à la fois, tests `Action02`) :

- première passe ([`mutations_1_avant.txt`](mesures/mutations_1_avant.txt)) : 28 mutations, 20 tuées, 6 survivantes, 2 non compilables. Les survivantes ont montré des trous de tests (mêlée masquée par la portée, allié jamais testé, vitre et table testées sur le seul rayon central, maintien caché couvert par une seule borne) ;
- correction de code : une mutation a révélé qu'une menace aperçue un seul pas puis cachée pouvait encore élargir un peu la vue par élan du ressort (1,0077 → 1,021). Corrigé (§ 3.2) et couvert par deux tests ;
- deuxième passe ([`mutations_2_apres.txt`](mesures/mutations_2_apres.txt)) : **30 mutations, 30 tuées**, dont « le cadrage tire un nombre aléatoire » et « le cadrage pousse l'ennemi » (tuées par les tests d'identité A / D).

### 5.1 Correction R1

**Défaut.** Relevé par la relecture indépendante de la PR : l'hystérésis gardait l'objectif au-dessus de la demande quand une menace disparaissait pendant la fin d'un dézoom, et la vue poursuivait vers l'ancien objectif. Reproduit (§ 4.6), y compris dans un cas mixte non signalé.

**Correction.** Dans `ThreatFraming.Update`, quand la bande garde l'objectif alors qu'une menace est cachée, l'objectif est ramené à `max(demande, min(objectif, échelle courante))`. La vue peut garder sa largeur, ce qui préserve l'hystérésis et l'absence de respiration, mais elle ne grandit plus vers un objectif que seule une menace cachée expliquait. Aucune valeur réglée ne change, ni réactivité, ni précision, ni IA.

**Tests ajoutés** (21 cas) :
- `Threats_hidden_during_the_widening_stop_it_where_it_was_then_let_it_go` : 12 cas, une ou deux menaces cachées à 0,05 – 0,30 s, dont 0,175, 0,20 et 0,225 s. L'échelle ne dépasse jamais celle du dernier pas visible, la vue tient pendant le maintien, puis revient au repos.
- `A_threat_hidden_while_another_stays_in_sight_…` : 6 cas. La vue cadre la menace restée en vue, et rien de plus.
- `A_threat_hidden_during_the_widening_then_seen_again_…` : retour normal quand la menace réapparaît.
- `The_band_still_keeps_the_view_steady_while_a_hidden_threat_is_held` : l'hystérésis reste active pendant le maintien.

**Rouge puis vert.** Sur le code 82be61a, 14 de ces cas échouent. Avec la correction, tous passent.

**Mutations R1** ([`mutations_3_r1.txt`](mesures/mutations_3_r1.txt)) : 8 mutations ciblées (correction retirée, bride inversée, bride seulement sans menace visible, bornes retirées, hystérésis perdue pendant le maintien, bride hors bande, maintien pris sur l'objectif). Deux ont d'abord survécu et ont conduit à deux renforcements, puis **8 sur 8 ont été tuées**. Les 30 mutations de l'E1, rejouées avec la correction en place, restent toutes tuées : **38 sur 38**.

## 6. Vérifications demandées

| Vérification | Où |
|---|---|
| Temps visibilité géométrique → affichage → tir | § 4.1 (`e1_entry`) |
| Entrée brutale, arme non utilisable, cible de dos, changement d'arme | § 4.1 ; tests `An_empty_gun_…`, `A_far_enemy_without_a_firearm_…`, `…back_turned` |
| Deux, trois, sept menaces ; éloignement, rapprochement | `a02_opposed`, `a02_hall`, `a02_hall_crowd` ; tests `Threats_on_opposite_sides_…`, `Seven_threats_…`, `The_view_shrinks_…` |
| Disparition derrière un mur et réapparition | `A_threat_lost_from_sight_…`, `A_threat_seen_again_within_the_hold_…` ; garde en patrouille derrière le pilier de `a02_sight` |
| Salle vide, zone de seuil | `A_gunman_already_in_the_view_at_rest_…`, `A_gunman_pacing_at_the_edge_of_the_view_does_not_make_it_pump` |
| 4:3, 16:10, 16:9, ultralarge ; zoom entier / exact | § 4.1 ; `Every_screen_ratio_shows_the_threats_with_the_least_widening` |
| Maj | § 4.1 (ligne « opposé + Maj ») ; libre par conception |
| Indépendance de la simulation A / D | `Variants_A_B_and_D_…` ; mutations M23, M24 |
| Aucun dévoilement par un ennemi caché | § 4.4 |
| demo, warehouse, offices, scènes du pack | § 4.2 |
| Comparaison E0 A / B / C | § 4.2 (colonne E0) |

## 7. Cas résiduels de tir hors écran

1. **Maj tenu** à l'opposé d'un tireur : la vue part avec le regard ; 19 à 30 premiers tirs sur 30 hors écran selon l'écran. Laissé ainsi : Maj est un choix du joueur que le mandat demande de conserver.
2. **Menaces trop éloignées pour le plafond** sur des côtés opposés : la vue se centre entre elles et peut en laisser une dehors. Aucun cas avec 800 sur les parcours mesurés ; 3 à 9 % des premiers tirs avec 650.
3. **Secousses** : jusqu'à 26 unités au plus fort impact, au-delà de la marge de 32 seulement si une menace est déjà au bord ; non modélisé dans les sondes.
4. **Suivi de la caméra** : quand le joueur court, la caméra traîne (environ 25 unités) ; la marge en couvre l'essentiel ; l'inclinaison bornée n'agit que sur la cible de la caméra, pas sur son retard.
5. **Tir rapide** : D montre le tireur 0,13 à 0,32 s avant son tir (0,317 s après qu'il est visible), ce qui ne laisse pas le temps d'esquiver ; c'est le comportement de combat original demandé. Aucun retard de tir n'a été réintroduit.
6. **Balles déjà en vol** d'un tireur qui meurt ou disparaît : la vue se resserre, la balle continue. Les tirs indirects et les armes lancées ne déclenchent rien (pas des armes à feu).

## 8. Décisions techniques prises (mineures, réversibles) et arbitrages laissés au porteur

Décisions prises dans ce lot, toutes réglables ou isolées :

- visibilité = masque `Blocking.Vision` du moteur, centre ou bords du corps (§ 2) ;
- portée = celle d'où l'ennemi pourrait tirer (arme dans la limite de sa vue) ;
- calcul sur la vue au repos réelle de l'écran, plutôt que sur un ratio de référence ;
- inclinaison vers le curseur bornée pendant les menaces, Maj libre ;
- zoom entier arrondi vers le bas quand la vue est élargie ;
- touches : `4` choisit D, le mode de rendu passe de `4` à `6` (`5` reste le préréglage) ;
- plafond d'essai 800 (mesuré, § 4.3).

À trancher par le porteur après essai :

1. Garder D comme cadrage de référence d'ACTION, ou revenir à A.
2. Hauteur maximale : 650, 800 ou 950 (`d-max-650`, base, `d-max-950`).
3. Durées 0,25 / 0,5 / 0,8 s et ressenti du maintien (`d-sans-maintien` pour comparer).
4. Inclinaison vers le curseur bornée ou libre (`d-centre-libre`).
5. Portée prise en compte (`d-portee-arme` pour comparer).
6. Mode de rendu pendant l'élargissement (`sharp`, `integer`, …).

## 9. Protocole manuel macOS

Prérequis : SDK .NET 10.

```bash
git fetch origin claude/project-thread-3lhdjb
```

```bash
git checkout claude/project-thread-3lhdjb
```

```bash
dotnet build TopDown.slnx -c Release
```

Grande salle, variante D par défaut :

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --mods tools/Prototypes --mod action02 --level a02_hall
```

Touches de l'essai (actives seulement avec le pack) :

| Touche | Effet |
|---|---|
| `1` `2` `3` `4` | variante A, B, C, D (effet immédiat) |
| `5` | préréglage suivant (`base`, puis ceux de l'E0 et `d-…`) |
| `6` | mode de rendu suivant (`integer`, `nearest`, `sharp`, `bilinear`, `screen`) |
| `0` | étiquette en haut de l'écran (`ACTION-02  D  [base]  sharp x1.39  702` : variante, préréglage, mode, zoom, hauteur visible) |
| `F8` | menaces : vue au repos (blanc), vue demandée (jaune), trait plein vers chaque menace vue, pointillé vers une menace maintenue après perte de vue |
| `F1` | panneau : échelle, cible, demande, plafond, nombre de menaces |
| `F9` | recharge `fairness.json` |
| Maj | regard au loin (inchangé, non borné) |
| `R` | recommencer |

Étapes :

1. **A puis D dans la grande salle.** Touche `1`, traverser le couloir et entrer : mort rapide par un garde hors écran. `R`, touche `4`, même trajet : la vue s'élargit en entrant, au moment où un garde entre dans la ligne de vue, et montre les tireurs ; la mort arrive à la même vitesse. Juger si l'élargissement aide à comprendre d'où vient le tir.
2. **Ce qui cache.** `--level a02_sight` puis `F8` : au départ, seuls les gardes derrière la vitre (de dos) et derrière la table sont tracés. Le garde derrière la porte n'apparaît qu'en ouvrant la porte (aller l'ouvrir) ; ceux derrière les caisses et le mur jamais. Le garde à la mitraillette passe derrière le pilier au nord-ouest : la vue se maintient 0,8 s puis revient.

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --mods tools/Prototypes --mod action02 --level a02_sight --debug framing
```

3. **Menaces opposées.** Trois gardes de dos, à gauche, à droite et au nord : la vue les garde tous, centrée sur le joueur. Bouger le curseur : le zoom ne bouge pas ; l'inclinaison est limitée tant que les gardes sont loin. Maj à l'opposé : la vue part, c'est voulu.

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --mods tools/Prototypes --mod action02 --level a02_opposed
```

4. **Rezoom.** Dans `a02_opposed`, ramasser la batte, aller tuer un garde : la vue se resserre en 0,5 s vers ce qu'exigent les autres ; s'approcher d'un garde : elle se resserre progressivement ; plus aucune menace lointaine : vue de A.
5. **Seuil et salle vide.** `--level a02_hall_empty` : la vue ne bouge jamais. Dans `a02_hall`, aller et venir au bord de la vue d'un garde : pas de pompage. **R1** : dans `a02_sight` avec `F8`, laisser le garde à la mitraillette passer derrière le pilier pendant que la vue s'élargit. Elle doit s'arrêter à sa largeur du moment, sans la moindre poussée supplémentaire, puis revenir après 0,8 s.
6. **Hauteur maximale et lisibilité.** Touche `5` jusqu'à `d-max-650`, puis `d-max-950`, dans `a02_hall_crowd` : juger la taille des personnages au plus large et si les tireurs restent tous visibles.
7. **Rendu.** Touche `6` pendant un élargissement : juger `sharp` (défaut), `integer` (par sauts), `nearest`, `bilinear`. Temps d'image (terminal, fin d'exécution) :

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --mods tools/Prototypes --mod action02 --level a02_opposed --variant D --frames 600
```

   Refaire avec `--variant A`, puis `--pixel-zoom integer`.
8. **Fenêtre.** Redimensionner (4:3, 16:10, très large), plein écran (`F11`) : au repos, l'image de D est celle de A ; un écran large s'élargit moins.
9. **Comparateurs et non-régression.** Touches `2` et `3` : B et C de l'E0 inchangés. Puis sans le pack, rien de l'essai ne doit apparaître :

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile action --level warehouse
```

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile noct
```

```bash
dotnet run --project src/TopDown.Desktop -c Release --no-build -- --profile signal
```

Autres scènes : `a02_hall_one`, `a02_hall_crowd`, `a02_corridors`, `demo`, `warehouse`, `offices`. Lancement direct : `--variant A|B|C|D`, `--preset <nom>`, `--pixel-zoom <mode>`, `--debug framing`.

À noter pendant l'essai : D aide-t-il à voir d'où vient le tir ; le dézoom paraît-il excessif à certains moments ; durées et maintien ; hauteur maximale lisible ; inclinaison bornée gênante ou non.

![Ce qui cache une menace : A, puis D avec F8](sight_ad_f8.jpg)

*`a02_sight`, joueur au départ. À droite (D, `F8`) : seuls les gardes derrière la vitre (en haut) et derrière la table (en bas) sont tracés ; porte, caisses et mur cachent les trois autres, bien que le rendu d'ACTION les dessine.*

![Menaces opposées : A et D](opposed_ad.jpg)

*`a02_opposed` : en A, aucun des trois gardes n'est à l'écran ; en D (× 2,13), les trois sont visibles.*

## 10. Reproduire les mesures, inventaire du diff

```bash
PAIN_PROBE_OUT=/tmp/probe dotnet test tests/TopDown.Tests -c Release --filter Action02E1Probes
```

```bash
python3 docs/review/action-02-e1/mesures/mutations.py
```

Scènes : `python3 tools/Prototypes/action02/tools/make_scenes.py` (réécrit aussi les scènes de l'E0, à l'identique).

Inventaire (par rapport à `fbc93f8`) :

| Fichier | Rôle |
|---|---|
| `src/TopDown.Core/Fairness/ThreatFraming.cs` | nouveau : menaces, vue demandée, maintien, hystérésis, ressort, bornes du centre |
| `src/TopDown.Core/Fairness/FairnessSettings.cs` | variante `D`, section `threats`, `FramingActive` limité à B et C |
| `src/TopDown.Core/Fairness/FairnessRuntime.cs` | `Threats`, `AfterStep`, vue au repos par défaut |
| `src/TopDown.Core/World/GameWorld.cs` | appel `AfterStep` en fin de pas ; `RemoveProp` interne (tests) |
| `src/TopDown.Content/ContentValidator.cs` | validation de `threats` |
| `src/TopDown.Desktop/Graphics/Camera2D.cs` | `RestZoom`, `SetViewportScaled`, bornes d'inclinaison |
| `src/TopDown.Desktop/Screens/PlayScreen.cs` | vue de D, bornes, touches `4` / `6`, étiquette |
| `src/TopDown.Desktop/Ui/DebugOverlay.cs` | couche `F8` et panneau pour D |
| `src/TopDown.Desktop/GameHost.cs`, `Program.cs` | `--variant D` |
| `tools/Prototypes/action02/…` | `fairness.json` (D par défaut, `threats`, préréglages `d-…`), scènes `a02_sight` et `a02_opposed`, textes |
| `tests/TopDown.Tests/Action02E1ThreatFramingTests.cs` | nouveau |
| `tests/TopDown.Tests/Action02FairnessTests.cs` | identité étendue à D, préréglage |
| `tests/TopDown.Tests/Probes/Action02E1Probes.cs` | nouveau (sondes inertes) |
| `tests/TopDown.Tests/Probes/Action02PrototypeProbes.cs` | parcours partagés ; sonde de l'E0 limitée à A / B / C |
| `docs/review/action-02-e1/` | ce rapport, captures, mesures (dont `e1_r1.txt` et `mutations_3_r1.txt` pour R1) |

Aucun fichier sous `Content/` ni `Mods/`.
