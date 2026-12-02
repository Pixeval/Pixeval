Ce guide présente toutes les formes de requêtes et illustre leur syntaxe par des exemples.

## Syntaxe des requêtes

| Syntaxe                                                                            | Signification                                                                                                                         |
| ---------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------- |
| [str]                          | Titre                                                                                                                                 |
| #[str]                         | Tag                                                                                                                                   |
| @[str]            | Auteur                                                                                                                                |
| +[const]                       | Critère d’inclusion                                                                                                                   |
| -[const]                       | Critère d’exclusion                                                                                                                   |
| l:[int-range]  | Filtrer les œuvres par nombre d’ajouts aux favoris                                                                                    |
| r:[frac-range] | Filtrer les illustrations selon leur rapport largeur/hauteur. Ce filtre ne s’applique pas aux romans. |
| s:[date]       | Date de publication à partir de laquelle inclure les œuvres                                                                           |
| e:[date]       | Date avant laquelle une œuvre doit avoir été publiée                                                                                  |

## Syntaxe des valeurs

### [str] Chaîne de caractères

| Syntaxe | Signification                                                                            |
| ------- | ---------------------------------------------------------------------------------------- |
| abc     | Chaîne de caractères simple                                                              |
| "ab# c" | Chaîne contenant des espaces ou des caractères d’échappement                             |
| abc$    | Chaîne à faire correspondre exactement                                                   |
| "ab c$" | Chaîne à faire correspondre exactement, avec des espaces ou des caractères d’échappement |

### [num] Nombre

| Syntaxe | Signification |
| ------- | ------------- |
| 12345   | Nombre entier |

### [const] Critère

| Syntaxe | Signification                                   |
| ------- | ----------------------------------------------- |
| r18     | Contenu R18 (y compris R18G) |
| r18g    | Contenu R18G                                    |
| gif     | Image animée                                    |
| ai      | Contenu généré par IA                           |

### [int-range] Intervalle d’entiers positifs

| Syntaxe | Signification             |
| ------- | ------------------------- |
| 2-      | Supérieur ou égal à 2     |
| -3      | Inférieur ou égal à 3     |
| 2-3     | De 2 à 3, bornes incluses |

### [frac-range] Intervalle de nombres réels positifs

| Syntaxe                 | Signification                 |
| ----------------------- | ----------------------------- |
| 2-                      | Supérieur ou égal à 2         |
| -1.5    | Inférieur ou égal à 1,5       |
| -1/2                    | Inférieur ou égal à 1/2       |
| 1/2-3                   | De 1/2 à 3, bornes incluses   |
| 0.3-1/2 | De 0,3 à 1/2, bornes incluses |

### [date] Date

| Syntaxe                                    | Signification                          |
| ------------------------------------------ | -------------------------------------- |
| MM-dd                                      | Jour dd du mois MM de l’année en cours |
| MM.dd                      | Jour dd du mois MM de l’année en cours |
| yyyy-MM-dd                                 | Jour dd du mois MM de l’année yyyy     |
| yyyy.MM.dd | Jour dd du mois MM de l’année yyyy     |

> Vous pouvez combiner les séparateurs « . » et « - » dans une même date.

## Combinaisons de critères

| Syntaxe                                                                                              | Signification                          |
| ---------------------------------------------------------------------------------------------------- | -------------------------------------- |
| !\<segment>                                                                                         | Négation du critère                    |
| (and \<segment> \<segment> ...) | Tous les critères doivent être remplis |
| (or \<segment> \<segment> ...)  | Au moins un critère doit être rempli   |

> Vous pouvez imbriquer ces trois formes. Au niveau le plus externe, les critères sont combinés par défaut avec and.
