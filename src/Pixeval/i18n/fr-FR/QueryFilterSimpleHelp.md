Ces exemples illustrent les requêtes les plus courantes.

## Requêtes simples

| Syntaxe                                       | Signification                                                                                                                                                        |
| --------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| abc                                           | Œuvres dont le titre contient abc                                                                                                                                    |
| #abc                                          | Œuvres dont un tag contient abc                                                                                                                                      |
| @nom_auteur | Œuvres d’un auteur donné                                                                                                                                             |
| -r18g                                         | Exclure les œuvres R18G                                                                                                                                              |
| +gif                                          | Afficher uniquement les images animées (critères disponibles : r18, r18g, gif et ai)                                              |
| l:100-200                     | Œuvres ajoutées aux favoris entre 100 et 200 fois, bornes incluses                                                                                                   |
| s:MM-dd                       | Œuvres publiées à partir du jour dd du mois MM de l’année en cours, cette date comprise                                                                              |
| e:yyyy-MM-dd                  | Œuvres publiées avant le jour dd du mois MM de l’année yyyy                                                                                                          |
| r:1.2-3/2     | Illustrations dont le rapport largeur/hauteur est compris entre 1,2 et 3/2, bornes incluses. Ce filtre ne s’applique pas aux romans. |

## Requêtes combinées

| Syntaxe                           | Signification                                               |
| --------------------------------- | ----------------------------------------------------------- |
| abc #def                          | Le titre contient abc et au moins un tag contient def       |
| !#def                             | Aucun tag ne contient def                                   |
| "ab c"                            | Le titre contient l’expression ab c, espace compris         |
| abc$ "ab c$"                      | Correspondance exacte pour les expressions abc et ab c      |
| (or abc$ #def) | Le titre est exactement abc ou au moins un tag contient def |
