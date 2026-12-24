# Anomalie #50, correctif : des simulations identiques sur toutes les machines

Lot ouvert par le porteur le 24/12/2026 (« Oui, avant E4 »), depuis `main` @ `0555ba1`. L'étude de la cause est dans la PR #66 (`docs/review/anomalie-50/README.md`).

## 1. Ce qui change

- **Jeu.** Neuf calculs de la simulation (angle, sinus, cosinus, arc sinus, exponentielle) passent par la fonction en double précision, arrondie ensuite. Ils utilisaient la fonction simple du système, dont le dernier bit change d'une machine à l'autre. Fichiers : `Geo.cs`, `EnemyBrain.cs`, `Combat.cs`, `Door.cs`, `ThreatFraming.cs`.
- **Références.** Trois nouveaux fichiers, valables sur toutes les machines, sont ajoutés **à côté** des anciens, qui restent intacts.
- **CI.** Les deux étapes qui recalculaient les références sur chaque machine disparaissent, ainsi que leurs deux scripts et leurs variables `PAIN_TRACE_REFERENCES` et `PAIN_A04_REFERENCES`. Toutes les machines lisent les mêmes fichiers.

Aucune règle, aucun réglage, aucun profil ne change. Aucune assertion n'est assouplie : elles deviennent plus strictes, puisque la même valeur est exigée partout.

## 2. Effet en jeu

| Machine | Empreintes changées par rapport à `main`, sur 496 |
|---|---|
| Windows, Linux récent (Ubuntu 26.04) | 0 |
| macOS | 5 : `armored/a03_groupe` (2), `gunner/arena/sturdy`, `swift/i01_combinee` (2) |
| Linux ancien (Ubuntu 24.04) | 24 |

Sur Mac, ces combats scriptés tournent autrement parce qu'un agresseur choisit l'autre côté du corps. Les deux côtés existaient déjà.

## 3. D'où viennent les nouvelles références

`tools/ci/portable_references.py` les écrit à partir des **têtes historiques** (`bdfffd0`, `e66f686`, `8460f8b`, `fb9ce69`), auxquelles il applique uniquement ce changement de fonctions. Elles ne sont jamais écrites depuis le code actuel : la preuve « le jeu joue comme sa base » est conservée. `--check` les compare sans rien écrire.

| Fichier | Contenu | Écart avec l'ancien fichier | Écart avec les valeurs des runners Linux et Windows d'avant |
|---|---|---|---|
| `portable_integration_traces.json` | 220 empreintes | 15 (celles de #50) | 0 |
| `portable_action04_identity.json` | 496 empreintes | 24 (celles de #50) | 0 |
| `portable_action04_exact.json` | les 496 parties au bit près | nouveau | sans objet |

## 4. Tests

- **Au bit près** (`Every_run_is_the_same_to_the_bit_on_every_machine`) : position, orientation, vitesse et vie de chaque personnage, à chaque pas des 496 parties.
- **Interdiction** (`PortableSimulationTests`) : la simulation n'appelle aucune fonction simple dépendante du système. `Presentation` est exclu, car il ne sert qu'au dessin.
- Suite complète dans le conteneur, sans variable ni préparation : **1 946 / 1 946** (1 938 avant, 8 cas ajoutés).

Mutations, 6 sur 6 tuées ([`mesures/mutations.txt`](mesures/mutations.txt)) :

| Mutation | Tuée par |
|---|---|
| M1 : ancienne fonction d'angle | bit près, empreintes, interdiction |
| M2, M3 : ancien sinus, ancien cosinus | bit près, interdiction |
| M4, M5 : ancien arc sinus, ancienne exponentielle | interdiction seule |
| M6 : dernier bit de l'angle décalé d'une unité | bit près et empreintes |

M4 et M5 montrent que les parties scriptées ne sont pas sensibles à ces deux fonctions. Leur protection repose sur le test d'interdiction.

## 5. Limites

- La norme ne garantit pas que les fonctions en double soient identiques partout. Aucun désaccord mesuré sur 5 millions de tirages par fonction et sur quatre machines. Si un système futur en produisait un, le test au bit près le signalerait.
- Le choix du côté d'un corps, quand l'agresseur est dans l'axe, dépend toujours d'un nombre presque nul. Il est maintenant le même partout, mais n'a pas de règle. Rien n'est changé (option B de l'étude, non retenue).
- L'affichage garde les fonctions simples : tremblement et recul peuvent différer d'un dernier bit entre machines, sans effet sur la partie.

## 6. Décisions techniques mineures

- **D1** Les scripts de recalcul par machine sont retirés, car plus rien ne les lit. Les anciens rapports les citent encore ; l'historique git les garde.
- **D2** Les commandes scriptées des tests utilisent aussi les fonctions portables. Sinon les parties recevraient des entrées différentes selon la machine.
- **D3** `ThreatFraming` (caméra D) est inclus, bien qu'il n'agisse pas sur les combats : ses tests comparent des nombres.

## 7. Essai sur macOS

Avant ce lot, trois tests d'identité échouaient sur le Mac du porteur. Ils doivent maintenant passer sans préparation :

```sh
cd ~/Dev/pain
git fetch origin
git switch claude/anomalie-50-correctif
git pull
dotnet test tests/TopDown.Tests -c Release
```

Attendu : 1 946 réussis, 0 échec. Contrôle en jeu facultatif, sur une scène concernée :

```sh
dotnet run --project src/TopDown.Desktop -c Release -- --profile action --mods tools/Prototypes --mod action02 --mod action03 --mod action03e1 --mod action03e2 --mod action03e3 --mod action03e4 --mod integration01 --modifier none --level i01_combinee
```
