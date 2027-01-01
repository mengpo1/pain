# ACTION-04 — Préparation d'E4 et des futures classes (documentation seule)

> Aucun code, pack ni test n'est modifié. **E4, E5 et ACTION-05 ne sont pas commencés.** Toutes les valeurs sont des valeurs d'essai.

- Mandat : point 4 du mandat de nuit du porteur (23 décembre 2026).
- Base de la branche : `main @ 0555ba1`. Lectures et mesures : tête d'E3b, `5a275f2` (PR #62, **non réceptionnée**, non modifiée).
- Sources : spécification R3 (`docs/review/action-04-proposition/README.md`, citée « R3 § n ») ; étude des styles ACTION-05/E0 (PR #40, citée « 05 § n »), arbitrages A1 à A14 compris.
- Repères : **[V]** lu dans le code, **[M]** mesuré ici, **[H]** proposition.

## 1. En bref

1. **En Extrême, un duo strict tue en 0,7 s environ [M].** Avec la règle d'E4, les appuis du joueur ne comptent plus : il reste 0,73 s depuis le début de la lutte (0,68 s au couteau). Le test T5(b) de R3, qui neutralise un ennemi « à 1 s », est donc irréalisable : le joueur est déjà mort.
2. **Le joueur seul n'a presque aucun moyen d'interrompre un duo [V, M].** Des quatre sources citées par R3, la porte ne touche pas un ennemi qui exécute, rien ne produit d'explosion, et les ennemis ne tirent pas à travers leurs alliés. Reste un objet déjà lancé, ou un rival. → **question Q1**.
3. **Les techniques d'ACTION-05 contourneraient E3b sans précaution [M].** Un coup de type `unarmed.kick` fait tomber en un coup en Extrême, au lieu de quatre. Un direct qui étourdit, suivi d'un coup de poing, fait tomber en deux.
4. **Une classe de lutte trop forte annule Extrême [M].** Avec dégagement et résistance ×1,25, le joueur se libère d'un voyou en Extrême plus facilement qu'un personnage standard en Normal.
5. **Quatre questions pour le porteur** (§ 6). Seule Q1 est utile avant E4, avec Q2 si une exception est voulue.

## 2. Ce que le duo strict change vraiment

### 2.1 Méthode

La règle d'E4 annule l'effet des appuis du défenseur sur la jauge. **Un joueur qui n'appuie pas pendant que le duo tient donne donc la même jauge**, sur le moteur actuel. Aucun essai d'E4 n'a été codé. Seule différence : sa fatigue, qui compte seulement après une rupture (en 0,7 s, 7 appuis au plus, soit 4 % d'effet en moins par appui).

40 graines par case, e4-15, voyous. Sonde et résultats : `mesures/`.

### 2.2 Temps laissé au joueur [M] (`p1`)

| Adversaires | Normal, joueur passif | Extrême, duo strict |
|---|---|---|
| Duo, mains nues | 1,27 s | **0,73 s** (0,67 à 0,76) |
| Duo, batte | 0,84 s | 0,73 s |
| Duo, couteau | 0,84 s | 0,68 s |
| Un seul voyou, latéral, joueur passif | 2,32 s | 1,92 s |

Même résultat dans les deux configurations de duo. La jauge part de 0,60 et quatre appuis adverses suffisent.

### 2.3 Dans la vraie scène `a03e2_duo`, Extrême [M] (`p2`)

Le joueur simulé attend debout, tombe, puis presse.

| Appuis/s | Aujourd'hui (E3b) | Avec le duo strict |
|---|---|---|
| 4 | mort 95 % | mort 100 % |
| 6, 8, 10 | **relevé 100 %** | **mort 100 %**, 0,93 s après la formation du duo |

- Quand les deux voyous arrivent ensemble, **le duo se forme dès la chute** (0,01 s) : un seul coup de poing reçu devient mortel.
- Avec le second trois cases plus loin, il arrive 0,28 s après la première prise, trop tôt pour se dégager d'abord.
- Le jeu se décide donc **avant** la chute : isoler, reculer, utiliser une porte ou un objet. C'est cohérent avec l'orientation d'Extrême, mais sévère.

### 2.4 Ce qui peut rompre un duo

| Source | Effet sur un membre du duo | En jeu |
|---|---|---|
| Balle | le tue, le duo est rompu [M] | un ennemi ne tire pas si un allié est sur la trajectoire [V] (`LineOfFireClear`) |
| Objet lancé | le renverse [M] | seulement s'il était lancé avant la chute, ou par un rival (`friendlyFire.thrown` faux) |
| Coup de poing d'un rival | en Extrême, il chancelle et lâche prise [M] | demande un personnage d'un autre camp |
| Porte | **aucun** : `DoorSystem` ignore un personnage qui exécute [V] | R3 § 4.4 la citait |
| Explosion | aucune source dans le jeu actuel [V] | R3 § 4.4 la citait |
| Fatigue de l'IA | elle lâche prise [V] | seulement après une longue lutte, si la jauge est basse |

Dans `a03e3_interruptions`, avec un tireur rival au fond de la pièce, **aucun duo n'est rompu sur 40** [M] (`p7`).

### 2.5 Après une rupture [M] (`p3`)

Un membre éliminé, la lutte redevient ordinaire là où en est la jauge :

| Rupture à | Jauge adverse | 3 appuis/s | 4/s | 6/s |
|---|---|---|---|---|
| 0 s | 0,60 | perdu 77 %, indécis 23 % | libre 100 % | libre 100 % |
| 0,4 s | 0,81 | perdu 100 % | libre 100 %, 5,9 s | libre 100 %, 1,9 s |
| 0,6 s | 0,81 | perdu 100 % | libre 100 %, 6,6 s | libre 100 %, 2,6 s |
| 0,7 s | 0,87 (27 % déjà morts) | perdu 100 % | libre 100 % | libre 100 % |
| 0,8 s et plus | — | déjà mort | déjà mort | déjà mort |

Temps comptés depuis le début de la lutte. Quand un membre part à temps, 4 appuis/s suffisent, comme contre un ennemi seul.

## 3. Protocole de tests d'E4

### 3.1 Conditions de départ

- E3b réceptionné et fusionné ; mandat explicite d'E4 ; nouvelle branche depuis ce `main` ; réponse à Q1.
- Références d'identité recalculées sur la même machine (`tools/ci/action04_references.py`), l'anomalie #50 étant ouverte.

### 3.2 Points du code à couvrir [V]

| Point | Pourquoi |
|---|---|
| La règle se lit **dans `Exchange` seulement** | R3 § 3.3.2 fait foi ; le tableau de R3 § 2.2 cite aussi `DefenderStep`, qui ne doit pas changer |
| `DifficultyResolver.Resolve` rend « rien » si un niveau n'a ni coefficient ni `ContestKnockedOut` | un niveau qui n'aurait **que** `duo.escapable: false` serait ignoré. Le pack livré masquerait l'erreur |
| `DifficultyLevel` et `DifficultyLoader` refusent aujourd'hui `false` partout | l'ouvrir pour Extrême seul ; Facile, Normal et Difficile restent refusés |
| La règle ne doit pas atteindre un duo étranger au joueur | proposition [H] : portée par les deux ennemis, comme `ContestsKnockedOut` |

**Tests existants dont l'attendu changera**, à annoncer dans le rapport d'E4 : `The_strict_duo_is_refused_before_E4_and_its_neutral_value_is_accepted` (`Action04ModelTests`) et l'assertion « E4 not started » de `Action04E3Tests`. Tout autre test qui change est une régression.

### 3.3 Tests automatiques

« Prise » : `Struggle.Assistant` non nul. Sauf mention, Extrême, 40 graines pour les taux, une graine pour les tests au pas près.

| # | R3 | Montage | Critère |
|---|---|---|---|
| D1 | T5a | duo complet, joueur de 0 à 10 appuis/s, deux configurations, sans arme, batte, couteau | 0 % de sortie ; **même issue au même pas à toutes les cadences** |
| D2 | T5g | un appui du joueur pendant le duo | jauge inchangée par lui ; endurance, compteur, heure d'appui et `StruggleExchange` comme sans la règle |
| D3 | — | appuis des trois au même pas | jauge = somme des deux poussées adverses, sans retrait |
| D4 | T5b, **corrigé** | un membre retiré à **0 / 0,4 / 0,6 s** (et non 1 s), chef puis second | lutte ordinaire ; jauge conservée ; taux du § 2.5 |
| D5 | T5e | membre touché au pas *n* ; membre écarté de plus de 30 u | ordinaire dès *n + 1* ; pour l'écart, avant l'échange du même pas |
| D6 | T5f | duo formé depuis moins de 0,5 s, second encore en approche | déjà strict |
| D7 | T5c | les deux membres retirés au même pas | libération ordinaire, cause `release` |
| D8 | — | duo rompu, puis second ou troisième ennemi qui rejoint | strict de nouveau ; décalage de jauge existant, plafonné à 0,85 |
| D9 | — | joueur qui a ramené la jauge près de 0, puis second qui rejoint | jamais de libération par la jauge pendant la prise |
| D10 | — | membre de l'IA épuisé, jauge sous son départ | il lâche comme aujourd'hui, puis lutte ordinaire |
| D11 | T5d | Facile, Normal, Difficile, duo, 10 appuis/s | sortie possible ; mêmes seuils qu'en E3a (2, 3 et 4/s) |
| D12 | — | chaque source du § 2.4, une à une | effet du tableau ; porte sans effet, **constaté et non corrigé** |
| D13 | — | coup de poing d'un rival sur le chef, puis sur le second | il chancelle, lâche ; l'autre continue seul (E3b) |
| D14 | — | duo contre un rival ; rival et joueur côte à côte | comportement choisi au § 3.2 ; jamais de règle sur un allié |
| D15 | T12 | chargeur : `false` en Facile, Normal, Difficile ; valeur non booléenne ; niveau qui n'a **que** cette règle | refus, erreur, règle active |
| D16 | T16, T18 | joueur assommé tenu par un duo ; retournement demandé | aucune lutte, comme aujourd'hui ; retournement refusé (`pair`) |
| D17 | T27 | style de test sur le joueur : dégagement ×1,5, puis résistance ×1,5 | dégagement sans effet pendant le duo ; résistance active (§ 4.2) |

### 3.4 Identité et non-régression

| # | Comparaison | Critère |
|---|---|---|
| N1 | Normal, sans fichier et avec chaque modificateur (T1) | identique à la base, 496 parties |
| N2 | Facile et Difficile | identiques à E3b |
| N3 | Extrême avec `duo.escapable: true` | identique à E3b |
| N4 | Extrême livré | **identique à E3b jusqu'au premier appui du joueur tenu par un duo** ; identique jusqu'au bout si aucun duo ne se forme |
| N5 | NOCT, SIGNAL, profils livrés, garde thermique | inchangés |
| N6 | Rouge, caméra D, sons | mêmes règles ; le rouge suit la jauge. Il monte de 1,2 par seconde : vérifier qu'il se voit en 0,7 s |

### 3.5 Mutations à prévoir

1. règle active en Difficile ou en Normal ; 2. règle lue dans `DefenderStep` ; 3. règle appliquée sans second ennemi ; 4. règle qui survit au départ du second ; 5. qui survit au départ du chef ; 6. duo exempté pendant ses 0,5 premières secondes ; 7. appui sans fatigue ; 8. appui sans `StruggleExchange` ; 9. jauge remise à zéro ou au départ à la rupture ; 10. libération totale au lieu du retour au duel ; 11. appuis ennemis annulés aussi ; 12. niveau « règle seule » ignoré ; 13. règle appliquée à un allié ; 14. effet du dégagement conservé pour un style ; 15. tirage aléatoire ajouté.

### 3.6 Rendu réel et scènes

- Nouveau `tools/ci/action04_e4_smoke.sh`, sur le modèle d'E3b : `a03e2_duo`, joueur automatique qui presse, même image en Normal (vivant) et en Extrême (mort). Une seule relance en cas d'erreur de segmentation (#51).
- **Une scène d'essai est nécessaire** : aucune scène actuelle ne montre une rupture à temps (§ 2.4). Proposition [H] : `a04_duo_rupture`, avec un rival à mains nues placé assez près pour frapper un membre en moins de 0,5 s, sans que les voyous se détournent vers lui avant (à vérifier). Le contrôle automatique vérifie que la rupture a bien lieu à chaque graine.

### 3.7 Réception sur macOS

Commandes à compléter dans le rapport d'E4, avec la fonction `jeu` du rapport d'E3b (§ 8.1).

| # | Scène et niveau | À vérifier |
|---|---|---|
| E1 | `a03e2_duo`, Normal puis Difficile | un duo se quitte encore en pressant (3/s, puis 4/s) |
| E2 | `a03e2_duo`, Extrême, se laisser prendre | presser ne libère pas ; les appuis se voient et s'entendent |
| E3 | idem | **a-t-on le temps de comprendre ce qui arrive ?** (Q1) |
| E4 | idem, sans se laisser prendre | est-il possible de séparer les deux voyous ? |
| E5 | `a04_duo_rupture`, Extrême | un membre frappé lâche ; la lutte redevient gagnable à 4 appuis/s |
| E6 | `a04_assomme` et `a04_poing`, Extrême | E3a et E3b inchangés |
| E7 | `i01_combinee`, Normal | rien n'a changé |

### 3.8 Critères d'arrêt

E4 est livrable si D1 à D17 et N1 à N6 sont verts sur les trois systèmes, si chaque mutation est tuée ou justifiée, et si les écarts dus à #50, #51 ou #52 sont cités sans être masqués. Ensuite : arrêt, essai du porteur.

## 4. Extrême et les classes d'ACTION-05

### 4.1 Vue d'ensemble

Ordre des couches [V] : individu → style → difficulté. Aucun fichier ne donne encore de style ; les mesures passent par le point d'entrée réservé aux tests.

| Règle d'Extrême | Boxe | MMA | Kung-fu | Jujitsu brésilien |
|---|---|---|---|---|
| **4 coups de poing** (E3b) | 2 coups : c'est son avantage | contournée par l'amenée au sol (**Q3**) | contournée par les coups de pied (§ 4.3) | peu concerné |
| **Ennemi assommé qui lutte** (E3a) | désavantagé au sol, comme prévu | avantage au sol | neutre | son meilleur atout |
| **Duo strict** (E4) | doit rester debout | l'amenée au sol l'expose au second ennemi | son recul aide à séparer | **son dégagement ne sert plus** (**Q2**) |
| **Lutte ×1,25 / ×1,1 / ×1,1** | neutre | compensée en partie | neutre | annulée dès ×1,25 (§ 4.4) |
| Alerte et ouïe plus larges | plus de duos | plus de duos | plus de duos | plus de duos |

La boxe n'a **aucun avantage de frappe hors d'Extrême** par ces seuls coefficients : un coup y suffit déjà. Sa différence en Normal devra venir de ses techniques.

### 4.2 Duo strict et classe de lutte [M]

- Le dégagement (`struggle.escape`) est annulé par le duo strict, pour toutes les classes.
- La **résistance** garde un effet, car elle freine les ennemis : 0,73 s devient **1,07 s à ×1,1 et ×1,25**, 1,14 s à ×1,5 et 1,54 s à ×2.
- Une classe de lutte conserve donc un petit avantage sans exception à la règle.
- Dans l'autre sens, des ennemis lutteurs ne changent presque rien au duo : 0,73 s jusqu'à ×1,25, 0,68 s à ×1,5.

### 4.3 Coutures à traiter dans le socle d'ACTION-05 [M] (`p5`)

| Cas, en Extrême | Aujourd'hui | Règle proposée [H] |
|---|---|---|
| Technique de type `unarmed.kick` ou `unarmed.takedown` (proposé par 05 § 1.5) | chute **au 1er coup** : E3b ne connaît que le type `unarmed` | la stabilité se lit sur la puissance de la technique, pas sur le nom du type. **Oublier ce point annule E3b** |
| Direct qui étourdit 0,12 s sans renverser, puis poing | chute **au 2e coup** : l'étourdissement ordinaire annule l'exemption | toute technique à mains nues qui ne renverse pas passe par le chancellement |
| Puissance unique par personnage | direct et crochet auraient le même effet | puissance = personnage × technique |
| Chancellement ×6 par un style (1,8 s), un coup toutes les 1,6 s | l'ennemi est **tenu sans fin** : le chargeur ne contrôle que les valeurs de base | contrôler « oubli > chancellement » sur la valeur finale, et plafonner les styles |
| `strength` ×1,5 pour une classe de lutte | ses poings **assomment 1,2 s, même en Normal** | donner l'avantage par `struggle.attack`, `struggle.escape` et `resistance`, **jamais par `strength`** |
| Stabilité ×2 pour le joueur | il tombe au 2e coup de poing, à tous les niveaux | permis par R3, mais c'est un avantage joueur en Normal : à décider dans ACTION-05 |

### 4.4 Classe de lutte : ne pas annuler la difficulté [M] (`p4`)

Cadence minimale pour se dégager 9 fois sur 10, en appuis par seconde :

| Adversaire | Classe | Normal | Difficile | Extrême |
|---|---|---|---|---|
| Voyou, mains nues | aucune | **2,5** | 3 | **3,5** |
| | dégagement ×1,1 | 2 | 3 | 3 |
| | dégagement ×1,25 | 1,5 | 2,5 | 2,5 |
| | dégagement et résistance ×1,25 | 1,5 | 2 | **2** |
| Voyou au couteau | aucune | **3,5** | 4,5 | **5** |
| | dégagement ×1,25 | 2,5 | 3,5 | 4 |
| | dégagement et résistance ×1,25 | 2 | 2,5 | 3 |
| Brute | aucune | **4,5** | 6 | **7** |
| | dégagement ×1,25 | 3,5 | 5 | 5,5 |
| | dégagement et résistance ×1,25 | 3 | 4 | 4,5 |

Proposition de départ [H] : dégagement et lutte offensive entre ×1,1 et ×1,25, résistance au plus ×1,1. Critère : avec sa classe, un joueur ne doit pas trouver Extrême plus facile que Normal sans classe.

### 4.5 Ennemis avec une classe

- Les couches se multiplient : un voyou lutteur à ×1,25 atteint 1,375 en Extrême, comme une brute.
- Une **amenée au sol par un ennemi**, suivie d'un duo strict, tuerait le joueur en 1 s environ sans qu'il ait agi. À éviter par une mise en route visible et longue, et par un test dédié.
- Réaction, précision et visée restent gelées ; le répertoire de techniques ne dépend pas de la difficulté (A12).

## 5. Risques de régression

| # | Risque | Gravité | Détection ou parade |
|---|---|---|---|
| R1 | Duo strict perçu comme une mort instantanée | forte | Q1, essais E2 et E3 |
| R2 | Règle active hors d'Extrême | forte | N1 à N3, D11, mutation 1 |
| R3 | Règle qui survit à une rupture | forte | D4, D5, mutations 4 et 5 |
| R4 | Rupture jamais vue par le porteur, faute de scène | moyenne | scène `a04_duo_rupture`, D12 |
| R5 | Règle ignorée dans un pack qui ne définit qu'elle | moyenne | D15, mutation 12 |
| R6 | Techniques d'ACTION-05 qui contournent les 4 coups | **forte** | § 4.3 ; rejouer T21 avec **chaque** technique |
| R7 | Ennemi tenu debout sans fin par un enchaînement | forte | test de non-infinité (05 § 5.2) **en Extrême**, contre un mur compris |
| R8 | Classe de lutte qui assomme avec ses poings | moyenne | § 4.3 ; rejouer T15 avec chaque style |
| R9 | Classe qui rend Extrême plus facile que Normal | moyenne | tableau du § 4.4 refait par classe |
| R10 | Identité rompue sans classe | forte | style absent et style neutre : identiques aux quatre niveaux, pas seulement en Normal |
| R11 | Garde thermique modifiée par un nouveau champ commun | moyenne | fichier facultatif du pack, comme `punches.json` (constat B-1 d'E3b) |
| R12 | Coups simultanés résolus en deux temps (05 § 8.3) qui changent E3b | moyenne | rejouer T21 à T26 avec `styles.json` |
| R13 | Trop de combinaisons (4 niveaux × 5 profils de classe × modificateurs) | moyenne | tests exhaustifs sur les règles ; mesures sur Normal et Extrême seulement |
| R14 | Écarts de #50, #51, #52 attribués à tort à un lot | moyenne | comparaison à machine égale ; une relance au plus |

**À rejouer à chaque lot d'ACTION-05** : T1, T15, T21 à T27, D1 à D17, et le tableau du § 4.4.

## 6. Questions pour le porteur

| # | Question | Options | Recommandation | À trancher |
|---|---|---|---|---|
| **Q1** | En Extrême, un duo strict tue en 0,7 s environ. On garde ce rythme ? | **A.** Oui, la règle telle que spécifiée. **B.** Ralentir les deux ennemis pour laisser environ 2,7 s | **A** : le joueur seul ne peut pas interrompre le duo, donc B allongerait surtout l'attente. L'enjeu est de ne pas se faire prendre. À confirmer à l'essai | **avant E4** |
| **Q2** | Une classe de lutte peut-elle sortir d'un duo strict en pressant ? | **A.** Non, aucune exception. **B.** Oui, le jujitsu brésilien seulement | **A** : la règle reste lisible, et sa résistance lui laisse déjà un peu plus de temps (§ 4.2) | avant ACTION-05 |
| **Q3** | En Extrême, l'amenée au sol du MMA passe-t-elle outre les quatre coups ? | **A.** Oui, mais elle ouvre toujours une lutte et expose au second ennemi. **B.** Non, il faut d'abord entamer la stabilité | **A** : c'est ce qui distingue une saisie d'un coup | avant le lot MMA |
| **Q4** | Quelle place pour le jujitsu brésilien ? | **A.** Une classe à part, juste après le MMA. **B.** La partie sol du MMA | **A** : il réutilise l'amenée au sol et ne demande ensuite que des coefficients et des préférences | avant le lot MMA |

Mesure pour Q1-B (`p6`) : il faudrait ramener le poids de chaque appui du duo de 0,625 à 0,20. Ce serait une valeur propre à Extrême, donc un changement de R3 § 3.2, qui garde les règles du duo communes à tous les niveaux.

## 7. Corrections à reporter dans R3

La spécification n'est pas modifiée ici. À reprendre au moment du mandat d'E4 :

1. § 7, T5(b) : « neutralisé à 1 s » → 0, 0,4 et 0,6 s.
2. § 4.4 : retirer porte et explosion des sources d'interruption ; préciser la limite des balles ennemies.
3. § 2.2 : la règle se lit dans `Exchange`, pas dans `DefenderStep`.
4. § 3.12.3 : avantage du jujitsu brésilien par `struggle.attack`, `struggle.escape` et `resistance`, sans `strength`.

## 8. Limites

- Cadences simulées régulières : ce ne sont pas des mains humaines. Le joueur simulé ne se déplace pas avant sa chute.
- Duo strict déduit par équivalence (§ 2.1), pas codé. À remesurer sur le code livré.
- E3b n'est pas réceptionné. Si ses valeurs changent, refaire les § 2.4 et 4.3.
- Classes : coefficients d'essai seulement. Ni technique, ni garde, ni enchaînement n'existent encore.

Aucune commande d'essai macOS : ce lot n'a pas de comportement à essayer. Pour refaire les mesures, suivre l'en-tête de `mesures/sonde_preparation_e4.cs.txt`.
