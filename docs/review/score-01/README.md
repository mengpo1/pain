# SCORE-01 — Points de renversement et résumé de fin de combo

Ticket : mengpo1/pain#7. Base : `main` c2bfaa5. Profil concerné : action. Les profils `noct` et `signal` ont
le score désactivé.

## En bref

- **Implémenté (sans ambiguïté) :**
  - **Points de renversement**, configurables (`score.points.knockdown`).
    - Seulement pour un renversement causé par le joueur, sur un ennemi vivant, **une fois par victime**.
    - Ils ne comptent pas comme une élimination et ne touchent pas au combo.
    - Ils s'affichent avec les points flottants existants.
  - **Résumé de fin de combo.**
    - Quand un combo d'au moins deux éliminations prend fin, « COMBO x2 : 1500 pts » remplace un instant
      le compteur du HUD.
    - La durée du combo est inchangée (`comboWindow`, 3 s dans le pack action).
    - Textes en français et en anglais.
  - **Scène de vérification** `score_check`, dans un mod de développement. Elle donne 100 points par
    renversement, **pour cette session seulement**.
- **Suspendu pour arbitrage.** Le **montant** d'un renversement dans le pack action, qui reste à 0 : la
  clé est absente, donc rien ne change en jeu. Son **effet sur le combo** et quatre autres règles sont
  listés plus bas.
- **Inchangé :**
  - combat, renversement physique, achèvements, dégâts, armes, portes, animations ;
  - comptage et points des éliminations et des combos ;
  - profils thermiques : score désactivé, données identiques, instantané thermique respecté.

## Analyse

### Chemin des événements

1. **Coup non mortel.** `Combat.ApplyHit` : si le coup renverse (`hit.Knockdown`, ou coup sur un étourdi),
   la cible tombe et `ActorKnockedDown(Target, Source, Method)` est émis.
2. **Coup mortel :**
   - soit `TryWound` : la cible blessée rampe (`ActorWounded`) ;
   - soit `Kill`, qui émet `ActorKilled`, puis `GameWorld.OnActorKilled`. Si la source est le joueur :
     `ScoreTracker.OnKill` ajoute une élimination, met à jour le combo et ajoute les points × combo, puis
     `PointsScored` est émis.
3. **Mort par hémorragie.** Un blessé qui se vide de son sang meurt avec le coup qui l'a blessé : le
   blesseur est crédité.
4. **Combo.** `ScoreTracker` : une élimination dans la fenêtre fait +1, sinon le combo repart à 1. La
   fenêtre est relancée à `comboWindow`. À l'expiration, le combo revient à 0, sans rien signaler jusqu'ici.
5. **HUD.**
   - Le total s'affiche en haut à droite, et « COMBO xN » avec sa barre à partir de 2.
   - `ShowPoints` affiche « +N » au-dessus de la victime pendant 1,1 s.

### Risques de double comptage et d'abus

| # | Risque | Constat | Règle appliquée |
|---|---|---|---|
| 1 | Points à volonté en frappant la même victime | Les coups atteignent les corps au sol : chaque coup qui renverse réémet `ActorKnockedDown`. Une victime relevée peut retomber. | Une seule fois par victime, pour tout le niveau |
| 2 | Renversement → achèvement → mort | Deux faits distincts. Le kill est compté comme avant : une élimination, points d'achèvement × combo. | Le renversement rapporte ses points une fois, le kill les siens. Le kill n'est pas compté deux fois. |
| 3 | Renversement causé par un ennemi, ou sans source | Coups entre ennemis, ennemi qui renverse le joueur, coup sans auteur | Aucun point |
| 4 | Porte | La source est le dernier à l'avoir poussée (`door.LastPusher`) | Points si c'est le joueur, comme les kills par porte |
| 5 | Blessé par balle (`ActorWounded`) | Le coup était mortel, la victime rampe | Pas de points de renversement (arbitrage A3). Le kill vient à l'achèvement ou à l'hémorragie. |
| 6 | Score désactivé | — | Ni points, ni événement, ni résumé |
| 7 | Fin de niveau pendant un combo | La simulation continue : le combo expire sur l'écran de résultats | Le HUD n'affiche le résumé que pendant la partie |

### Notes vidéo : observé et inconnu

- **Observé.** Dans `docs/analyse-video-hm.md` :
  - « +N PTS » apparaît **aussi sur les renversements** (ligne « Points à l'impact ») ;
  - « 2X COMBO +700 » s'affiche environ **2 s après le dernier kill** (ligne « Combo »).
- **Inconnu :**
  - le montant d'un renversement ;
  - la nature du « +700 » : bonus ajouté au score, ou somme de la série ;
  - la fenêtre de combo du jeu de référence.

  **Aucune valeur n'est tirée de la vidéo.**

## Implémentation

- **`ScoreTracker`.**
  - Clé `knockdown` et méthode `OnKnockdown(victim)`. Elle rend 0 si le score est désactivé, si la clé est
    absente ou nulle, ou si la victime a déjà rapporté des points. Sinon, elle ajoute au total, sans
    toucher aux éliminations, au combo ni à sa fenêtre.
  - Les points des éliminations de la série en cours sont cumulés pour le résumé.
  - `Update` rend `ComboEnded` à l'expiration d'un combo d'au moins 2 éliminations.
- **`GameWorld`.**
  - `OnActorKnockedDown` : si la source est le joueur et la victime un ennemi vivant, `PointsScored(…, Knockdown: true)` est émis.
  - Chaque pas émet `ComboEnded` s'il y a lieu.
- **`Combat.ApplyHit`.** Une ligne après `ActorKnockedDown`, pour prévenir le score. Les règles de combat
  sont inchangées.
- **Événements.** `PointsScored` reçoit un champ `Knockdown` (faux par défaut). Nouvel événement
  `ComboEnded(Count, Points)`.
- **HUD.**
  - Le résumé prend la place du compteur de combo : 1,6 s, fondu de 0,3 s, couleur d'accent du thème.
  - Il disparaît à la première nouvelle élimination, à la fin de la partie ou au redémarrage.
  - Texte `hud.comboEnd` : « COMBO x{count} : {points} pts » en français, « COMBO x{count}: {points} pts »
    en anglais. Pas de nouveaux graphismes.
- **Contenu.** Aucun `game.json` n'est modifié, seuls deux textes de HUD sont ajoutés. La documentation du
  contenu (`docs/content.md`) décrit la clé et le résumé.
- **Scène.** `tools/CalibrationScenes/score_check` : deux voyous endormis et à mains nues, à 160 unités
  l'un de l'autre, hors du rayon d'alerte de 120. Objectif : rejoindre la sortie à droite, pour que la
  partie reste ouverte pendant le résumé.

![Scène score_check : +500 (achèvement), +100 (renversement), compteur puis résumé du combo](score_check.png)

*En haut : « +500 » à l'achèvement du premier voyou, puis « +100 » au renversement du second. En bas :
« COMBO x2 », puis « COMBO x2 : 1500 pts » quand le combo prend fin, puis le fondu. Captures du jeu sous
Linux, pilote automatique. Les captures du HUD viennent d'une copie élargie de la scène, hors dépôt, pour
que le pilote n'atteigne pas la sortie avant la fin du combo.*

## Arbitrages proposés (non tranchés)

| # | Question | Proposition (choix de jeu à valider) | Autres options |
|---|---|---|---|
| A1 | Montant d'un renversement dans le pack action | **100 points**, un quart d'une élimination en mêlée (400). Ce n'est pas une valeur du jeu de référence, qui n'est pas connue. Aujourd'hui : 0. | 0 (statu quo), 200, autre |
| A2 | Effet sur le combo | **Aucun** (implémenté) : pas multiplié, ne lance ni ne prolonge le combo, absent du résumé | Multiplié par le combo en cours ; prolonge la fenêtre |
| A3 | Blessé par balle (`ActorWounded`) | **Pas de points de renversement** | Compter comme un renversement |
| A4 | Bonus de fin de combo | **Aucun** : le résumé reprend les points déjà comptés | Un bonus, comme peut-être le « +700 » de la vidéo, de nature inconnue |
| A5 | Délai du résumé | **À la fin du combo** (`comboWindow` = 3 s, inchangé) | Ramener `comboWindow` à environ 2 s : cela change la mécanique des combos, hors périmètre |
| A6 | Limite anti-abus | **Une fois par victime pour tout le niveau** | Une fois par chute (une victime relevée peut rapporter à nouveau : exploitable) |

**Activer A1** revient à ajouter `"knockdown": 100` dans `score.points` de `Content/Base/game.json`. Deux
tests devront alors être mis à jour en connaissance de cause :
- **`ThermalProfileTests`.** Les profils thermiques héritent de la clé : sans effet, puisque leur score est
  désactivé, mais l'empreinte « rules » de l'instantané change.
- **`ScoreFeedbackTests.Each_profile_keeps_its_score_rules`.** Il constate aujourd'hui que le pack action
  ne donne rien.

## Tests

- **`ScoreFeedbackTests`, 16 tests :**
  - renversement par le joueur : points là où la victime tombe, sans élimination ni combo ;
  - même victime renversée de nouveau, au sol puis relevée : aucun point de plus ;
  - renversement puis achèvement : les deux comptent, et le kill comme avant (500, combo 1) ;
  - kill direct comme avant, sans renversement ;
  - renversements causés par un ennemi, sans source, ou subis par le joueur : aucun point ;
  - porte poussée par le joueur : points ;
  - règles sans clé `knockdown` : aucun point ;
  - les points de renversement ne touchent ni le combo, ni sa fenêtre, ni le décompte des éliminations ;
  - combo de deux éliminations : un seul résumé, à la fin de la fenêtre de combo (à un pas près), avec les
    points de la série ;
  - élimination isolée : pas de résumé ;
  - expiration puis nouvelle série : deux résumés distincts ;
  - score désactivé : ni points, ni résumé ;
  - les trois profils gardent leurs règles (thermiques : score désactivé, aucun profil n'a de points de
    renversement) ;
  - scène `score_check` jouée par script : +100, +500, +100, +1000, puis « COMBO x2 : 1500 pts ». Total
    1700, et le second voyou reste endormi jusqu'à son tour.
- **Avant.** Sur `main`, ni les points de renversement ni le résumé n'existaient : aucun événement. Ces
  tests utilisent la nouvelle API et ne compilent pas sur `main`.
- **Non-régression.**
  - Suite complète en Release : 374 tests passent, sans avertissement de compilation. Elle comprend les
    tests de score existants (combo, points, score désactivé) et l'instantané thermique.
  - Test de fumée de la CI rejoué localement : les 6 lancements réussissent.
    - Captures du profil action identiques au pixel près à celles de la tête précédente.
    - Mission Noct : même résultat (« EXTRACTION RÉUSSIE », 5 éliminations, 01:09).

## Limites

- **Le résumé n'arrive pas au même moment que dans la vidéo.** Il vient à la fin de la fenêtre de combo, 3 s
  après la dernière élimination, contre environ 2 s dans la vidéo (A5).
- **Le résumé n'est pas testé automatiquement à l'écran.** Les tests vérifient les événements. L'affichage
  est vérifié sur captures et reste à valider sur macOS.
- **Un renversement qui n'est pas causé par le joueur ne « consomme » pas la victime.** Si un ennemi en
  renverse un autre, le joueur peut encore gagner des points en renversant cette victime plus tard.

## Vérification manuelle sur macOS

```bash
dotnet build TopDown.slnx -c Release
```

```bash
dotnet src/TopDown.Desktop/bin/Release/net10.0/TopDown.dll --profile action --mods tools/CalibrationScenes --mod score_check --level score_check
```

1. Marcher vers le premier voyou, endormi à droite, et le frapper (clic gauche). **« +100 »** apparaît
   au-dessus de lui.
2. Le frapper encore au sol : **aucun nouveau point**.
3. L'achever avec Espace. Les coups suivent seuls, et un clic gauche les accélère : **« +500 »**.
4. Marcher jusqu'au second voyou, le frapper : **« +100 »**. L'achever : **« +1000 »**. Le HUD affiche
   « COMBO x2 » et sa barre.
5. Ne plus rien faire. Environ **3 s** après la dernière élimination, **« COMBO x2 : 1500 pts »** remplace
   le compteur, puis s'efface. Total : **1700 pts**.
6. Rejoindre la sortie à droite pour terminer.

Ensuite, **quitter et relancer sans `--mods`** pour jouer normalement : `--mods` remplace le dossier des mods
pour toute la session. En jeu normal, un renversement ne rapporte rien tant que A1 n'est pas tranché. Le
résumé de fin de combo, lui, est actif dans tout le profil action.
