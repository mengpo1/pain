# Charte générique des impacts (ACTION-03/E3)

Cette charte décrit comment un coup **décidé par la simulation** devient une courte séquence dessinée et sonore.
Elle est faite pour servir à nouveau quand d'autres styles de combat arriveront (boxe, MMA, kung-fu) : on ajoutera alors
des événements et des sons, sans toucher au moteur de présentation.

Ce qu'elle n'est pas :

- elle ne contient **aucun moteur de styles** ;
- elle ne définit **aucun art martial** ;
- elle ne contient **aucune règle de jeu**.

Le jeu ne lit jamais ce fichier : avec les mêmes entrées, on obtient la même partie avec ou sans la charte.

- Données : [`tools/Prototypes/action03e3/impacts.json`](../../../tools/Prototypes/action03e3/impacts.json). Ce fichier est fusionné d'un pack à l'autre comme `ground.json`.
- Code :
  - [`ImpactCharter.cs`](../../../src/TopDown.Core/Presentation/Impacts/ImpactCharter.cs) : le schéma et ses valeurs par défaut ;
  - [`ImpactDirector.cs`](../../../src/TopDown.Core/Presentation/Impacts/ImpactDirector.cs) : la lecture des événements et les courbes ;
  - `ContentValidator.ValidateImpacts` : les contrôles au chargement.
- Valeurs : toutes sont des **valeurs d'essai**.

## 1. Principes

1. **Rien n'est montré avant la décision.** Une séquence commence au pas où la simulation émet l'événement, par exemple `CounterAttack` ou `Reversed`. L'anticipation par défaut vaut 0. Avant la décision, on ne montre qu'un effort neutre : les tentatives et les oppositions du rythme. Ces efforts ne disent rien de l'issue.
2. **Le maintien d'accent reste local.** On garde la pose de contact pendant 20 à 40 ms (`accent`). Pendant ce temps, la simulation, les entrées, l'IA et le temps de jeu continuent : il n'y a ni ralenti ni gel.
3. **Ce n'est que du dessin.** Une séquence décale, tourne ou écrase le sprite. Elle ne modifie jamais la position de jeu. La secousse est elle aussi du rendu seul, et la visée n'est pas touchée.
4. **Une séquence s'interrompt aussitôt** dans ces cas :
   - le personnage meurt ;
   - il est touché par quelqu'un d'autre ;
   - il est pris dans un nouveau coup ;
   - son état change (libéré, relevé, rôles échangés) ;
   - sa lutte se termine.

   Les sons encore à venir qui appartiennent à la séquence sont alors abandonnés.
5. **Les sons sont des identifiants logiques** (`sound.<pack>.<nom>`), déclarés dans `assets.json`. Chaque fichier peut être remplacé seul. Chaque couche propose plusieurs variantes, et une variante n'est jamais rejouée deux fois de suite. Le tirage se fait au moment où le son joue, avec un générateur propre à la présentation.
6. **Aucune file infinie.** Le budget sonore (`audio`) abandonne les sons en trop au lieu de les mettre en attente.
7. **Pas de gore gratuit.** La charte n'ajoute ni sang ni démembrement. Ceux de l'arme restent inchangés.

## 2. Les six classes

Une **classe** décrit le « poids » d'un impact. Ses champs sont présentés en trois groupes : les temps, les tailles et les sons. Toutes les valeurs sont optionnelles.

### 2.1 Temps

Ils sont exprimés en secondes après l'événement.

| champ | rôle |
|---|---|
| `anticipation` | 0, ou de 0,05 à 0,1 seulement si l'événement réel le permet (non utilisé en E3) |
| `accent` | durée du maintien de la pose au contact |
| `motion` | durée du retour après l'accent |
| `fall` | moment où le corps touche le sol ; 0 s'il n'y a pas de chute |
| `settle` | durée de l'écrasement à l'atterrissage |

### 2.2 Tailles

Elles sont exprimées en unités du monde. Un personnage mesure environ 20 unités.

| champ | rôle |
|---|---|
| `lunge` | élan du frappeur |
| `recoil` | recul de la cible |
| `turn` | torsion de la cible, en radians |
| `lift` | grossissement pendant le vol, qui donne l'illusion de la hauteur |
| `spin` | tours dans le vol, arrondis à l'entier ; demi-tours pour le roulé |
| `squash` | écrasement à l'atterrissage, entre 0 et 1 |
| `shake` | secousse de la vue, en unités, seulement si le joueur est en cause |
| `flash` | éclair de touche, entre 0 et 1 |
| `dust` | nombre de bouffées de poussière |

### 2.3 Sons

| champ | rôle |
|---|---|
| `sounds.motion` | son du geste (souffle, roulé) |
| `sounds.impact` | son du contact |
| `sounds.reaction` | voix de la cible, `audio.voiceDelay` après le contact |
| `sounds.fall` | son de la chute, à `fall` |
| `volume` | volume de la classe |
| `fallback` | classe de repli : une couche de sons vide emprunte la sienne, et ainsi de suite en chaîne, les cycles étant coupés |

### 2.4 Valeurs d'essai des classes

| classe | accent | motion | fall | élan / recul | secousse | sons propres | repli |
|---|---|---|---|---|---|---|---|
| `light` (léger) | 0,02 | 0,10 | — | 2,5 / 1,5 | 1,5 | impact sec ×3 | — |
| `heavy` (lourd) | 0,035 | 0,14 | 0,12 | 3,5 / 3 | 3 | impact lourd ×3, souffle coupé ×3, chute ×3 | light |
| `projection` | 0,04 | 0,15 | 0,24 | 4,5 / 3, 1 tour | 4 | geste ×2 | heavy |
| `counter` (contre) | 0,03 | 0,12 | 0,16 | 3,5 / 2,5 | 2,5 | genoux ×2 | heavy |
| `reversal` (retournement) | 0,03 | 0,15 | 0,15 | roulé, ½ tour | 3 | roulé ×2, chute ×3 | heavy |
| `finisher` (finale) | 0,04 | 0,14 | — | 2 / 0 | 2,5 | aucun (les sons de l'arme) | — |

## 3. Les événements

Un **événement** associe une clé à une classe, une réaction et, au besoin, ses propres sons.

Les réactions possibles sont :

- `recoil` : recul ;
- `kneel` : coup et pliure, la pose à genoux étant celle d'E2 ;
- `fly` : vol ;
- `collapse` : effondrement ;
- `roll` : roulé ;
- `none` : pas de réaction.

| clé | émise par la simulation quand… | classe / réaction E3 |
|---|---|---|
| `counter.kneel` | le coup bas met l'attaquant à genoux | counter / kneel (le repère E2 garde l'impact et la voix) |
| `counter.projection` | l'attaquant est projeté | projection / fly |
| `counter.leg` | rare blessure à la jambe | heavy / collapse, sons propres (impact « jambe », voix de douleur E2) |
| `counter.second` | le second d'un duo est repoussé | light / recoil, décalé de `duoStagger` (0,07 s) |
| `counter.push` | une poussée | light / recoil |
| `counter.reversal` | un retournement à califourchon | reversal / roll |
| `execution.final` | coup final d'une exécution au sol | finisher / none |
| `execution.strike` | coup intermédiaire d'une exécution | non associé en E3 (réservé) |

Une clé inconnue déclenche un avertissement au chargement. Une classe ou une réaction inconnue déclenche une erreur.

## 4. Rythme de lutte (`rhythm`)

Seuls les appuis **comptés par la simulation** au pas courant sont montrés. Le critère est `LastPressTime` égal à l'heure du monde. Chaque appui compté donne une animation :

- côté attaquant, une tentative (`jab`), ou un effort de maintien (`hold`) si c'est le teneur d'un duo ;
- côté défenseur, une opposition (`oppose`, avec une torsion `twist`).

Chaque pulsation dure `rise` + `settle`, soit 0,05 + 0,10 s.

L'intensité de l'animation se calcule ainsi :

`(floor + (1 − floor) · min(1, cadence / rateFull)) · (0,85 + 0,15 · progression)`

- La cadence est celle des appuis réels, lissée sur deux appuis.
- `tremble` fait trembler les deux corps tant que la lutte vit.

Les sons de lutte sont limités :

- frottements (`scuffle`) : au plus un toutes les `scuffleInterval` ;
- efforts (`attack` pour l'attaquant, `defend` pour le défenseur) : au plus un toutes les `effortInterval`, avec une probabilité égale à l'intensité ;
- souffles (`breath`) : toutes les `breathInterval`, pour qui lutte sans grogner.

Un appui perdu, répété dans le même pas ou hors contexte ne montre rien.

## 5. Budget sonore (`audio`)

| champ | valeur d'essai | rôle |
|---|---|---|
| `window` | 0,25 s | fenêtre glissante |
| `maxPerWindow` | 6 | plafond total dans la fenêtre |
| `maxPerActor` | 3 | plafond par personnage, appliqué aux efforts, souffles et frottements seulement |
| `reserve` | 2 | places réservées aux impacts : les efforts s'arrêtent à 6 − 2 |
| `voiceDelay` | 0,06 s | écart entre le contact et la voix |

Les sons d'un impact (geste, contact, voix, chute) ont la priorité 0. Le plafond par personnage ne les sépare jamais.

## 5 bis. Stress du joueur (`stress`)

Cette section a été ajoutée à la demande du porteur, le 14/12. Elle ne concerne que la présentation et reste désactivée tant qu'un pack ne la remplit pas.

**Niveau visé**, de 0 à 1 :

- `pinned` + `gauge` × jauge, + `pair` face à un duo, quand le joueur est maintenu au sol ;
- `down` au sol sans lutte ;
- `executed` sous le coup final ;
- + jusqu'à `hurt` en dessous de la moitié de la santé.

Le niveau suit cette cible à la vitesse `rise` en montée et `fall` en descente.

| champ | rôle |
|---|---|
| `threshold`, `slowBeat`, `fastBeat` | seuil du battement de cœur, puis intervalle lent et rapide |
| `heartbeat`, `volume` | sons du battement (joués à tour de rôle), volume |
| `vignette`, `vignetteColor` | bords colorés et leur opacité au maximum, qui enflent à chaque battement |
| `tremor` | tremblement de l'image entière à stress plein, en pixels d'écran |
| `kick`, `kickDecay` | à-coup d'un coup reçu ou donné, en pixels, et sa décroissance par seconde |

Pour un futur style de combat (boxe, MMA), les mêmes champs peuvent servir à d'autres situations, par exemple être acculé dans les cordes. Il suffira d'ajouter une source de « niveau visé », ce qui demandera un mandat.

## 6. Replis et dégradation

- **Événement sans classe**, ou charte absente (profil `action` livré) : la présentation d'E2 reste telle quelle.
- **Couche de sons vide** : on emprunte celle de la classe de repli. Si toute la chaîne est vide, aucun son n'est joué.
- **Son E2 existant** (`ground.json` → `feedback`) : la charte n'ajoute ni impact ni voix pour cet événement. Elle ajoute le geste, la chute et les accents.
- **`enabled: false`**, ou touche `Y` sur `off` : tout se tait et chaque personnage est dessiné à sa place de jeu.
- **Animation dessinée impossible** : le roulé et le vol sont des transformations du sprite (décalage, rotation, échelle). C'est un substitut original, pas une animation image par image.

## 7. Remplacement futur

- **Un son** : remplacer le fichier `.wav` de l'identifiant dans `assets.json`, ou redéclarer l'identifiant dans un pack chargé après. Le nom logique ne change pas.
- **Une classe ou un événement** : un pack ultérieur peut fournir un `impacts.json` partiel. Les objets sont fusionnés et les tableaux remplacés.
- **Des animations dessinées** : le renderer reçoit déjà `ActorFx` (décalage, torsion, échelle) par personnage. Une future planche d'animation pourra lire les mêmes phases (accent, motion, fall, settle) au lieu de les simuler par transformation.

## 8. Correspondance prévue pour les futurs styles

Ceci est indicatif. Aucun de ces styles n'est implémenté ; les décisions relèvent du porteur (étude #40).

| style | coups légers | coups lourds | projections / amenées | contres | finales |
|---|---|---|---|---|---|
| boxe | `light` (jab, crochet court) | `heavy` (direct, uppercut) | — | `counter` (contre en esquive) | `finisher` (KO) |
| MMA | `light` | `heavy` (coups de pied, coudes) | `projection` (amenée au sol) | `counter`, `reversal` (renversement au sol) | `finisher` |
| kung-fu | `light` (enchaînements rapides) | `heavy` (frappe appuyée) | `projection` (balayage, projection) | `counter` (blocage-frappe) | `finisher` |

Pour un nouveau style, il suffit d'ajouter des clés d'événements, par exemple `boxing.jab` → `light` / `recoil`, avec des sons propres si besoin. Le moteur reste le même. Il faudra seulement que la simulation émette ces événements : ce travail relève d'un futur mandat.
