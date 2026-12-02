Les macros de Pixeval vous permettent de personnaliser les chemins de téléchargement.  
Survolez le bouton d’une macro pour voir à quoi elle sert.

## Macros simples

Une macro simple s’écrit `@{xxx}`. Utilisez la forme `@{xxx:<paramètre de format>}` pour préciser le format du résultat.

Lors du téléchargement d’une œuvre, Pixeval remplace chaque macro par sa valeur. Par exemple, `@{id}` devient l’identifiant de l’œuvre.

### Restrictions d’utilisation

Certaines macros ne peuvent être utilisées qu’à des emplacements précis.

- `@{series_id}` et `@{series_title}` doivent figurer dans la branche vraie de la macro conditionnelle `@{is_series?:}`.
- `@{pic_set_index}` doit figurer dans la branche vraie de la macro conditionnelle `@{is_pic_set?:}`.
- `@{group_id}` renvoie l’identifiant du groupe de téléchargements par abonnement. Cette macro doit figurer dans la branche vraie de `@{is_group?:}`, `@{is_bookmark_group?:}`, `@{is_post_group?:}` ou `@{is_series_group?:}`.
- `@{pic_set_index}` et `@{ext}` doivent figurer dans le nom du fichier.
- `@{ext}` renvoie l’extension sans le point initial, par exemple `jpg` au lieu de `.jpg`. Écrivez `.@{ext}` pour inclure le point.

### Paramètres de format

#### Chaînes de caractères

Les macros qui renvoient du texte acceptent les paramètres `u` et `l`. Utilisez `u` pour convertir le résultat en majuscules et `l` pour le convertir en minuscules.

#### Nombres

Les macros numériques acceptent les chaînes de format numérique de .NET. Voici deux caractères courants.

- 0 représente un chiffre obligatoire. Le chiffre correspondant remplace le 0 s’il existe. Sinon, le résultat affiche 0.
- \# représente un chiffre facultatif. Le chiffre correspondant remplace le \# s’il existe. Sinon, rien ne s’affiche à cette position.

Par exemple, `@{pic_set_index:000}` affiche le numéro de l’image sur trois chiffres en ajoutant des zéros au début si nécessaire (000, 001…).

Pour en savoir plus, consultez la documentation sur les
[chaînes de format numérique personnalisées](https://learn.microsoft.com/dotnet/standard/base-types/custom-numeric-format-strings)
et les [chaînes de format numérique standard](https://learn.microsoft.com/dotnet/standard/base-types/standard-numeric-format-strings).

> [!WARNING]
> Pixeval supprime les caractères interdits dans les chemins, par exemple \ / : \* ? " < > |. Il se peut qu’une erreur de format ne se manifeste qu’au moment du téléchargement.

#### Dates

Les macros de date acceptent les chaînes de format de date et d’heure de .NET. Le format par défaut est `yyyy-M-d`. Voici quelques formats courants.

- d affiche le jour du mois (de 1 à 31).
- dd affiche le jour du mois sur deux chiffres (de 01 à 31).
- ddd affiche le nom abrégé du jour de la semaine (par exemple « lun. »).
- dddd affiche le nom complet du jour de la semaine (par exemple « lundi »).
- M affiche le mois (de 1 à 12).
- MM affiche le mois sur deux chiffres (de 01 à 12).
- yyyy affiche l’année sur au moins quatre chiffres (par exemple 2024).

Pour les heures, les minutes, les secondes et les autres formats, consultez la documentation sur les
[chaînes de format de date et d’heure personnalisées](https://learn.microsoft.com/dotnet/standard/base-types/custom-date-and-time-format-strings)
et les [chaînes de format de date et d’heure standard](https://learn.microsoft.com/dotnet/standard/base-types/standard-date-and-time-format-strings).

> [!WARNING]
> Pixeval supprime les caractères interdits dans les chemins, par exemple \ / : \* ? " < > |. Il se peut qu’une erreur de format ne se manifeste qu’au moment du téléchargement.

## Macros conditionnelles

Une macro conditionnelle choisit entre deux branches et s’écrit comme un opérateur ternaire : `@{is_xxx?<si vrai>:<si faux>}`.
Si la condition est remplie, Pixeval utilise le texte entre le point d’interrogation « ? » et les deux-points « : ». Sinon, il utilise le texte qui suit les deux-points.

Par exemple, si vous téléchargez un roman, `@{is_novel?Roman:Image}` donne `Roman`. Pour toute autre œuvre, la macro donne `Image`.

Vous pouvez aussi imbriquer des macros conditionnelles, par exemple `@{is_pic_set?...@{is_r18?R18:Tout public}...:Image unique}`.
