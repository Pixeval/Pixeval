This guide lists the available query syntax and gives examples of each form.

## Query syntax

| Syntax                                                                             | Meaning                                                                                      |
| ---------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------- |
| [str]                          | Title of artwork                                                                             |
| #[str]                         | Tag                                                                                          |
| @[str]            | Author                                                                                       |
| +[const]                       | Positive constraint                                                                          |
| -[const]                       | Negative constraint                                                                          |
| l:[int-range]  | Number of bookmarks                                                                          |
| r:[frac-range] | Illustration width-to-height ratio. Has no effect on novels. |
| s:[date]       | Starting publication date (inclusive)                                     |
| e:[date]       | Ending publication date (exclusive)                                       |

## Syntax of values

### [str] Strings

| Syntax  | Meaning                                                |
| ------- | ------------------------------------------------------ |
| abc     | A plain string                                         |
| "ab# c" | A string containing spaces or escaped characters       |
| abc$    | A string that exactly matches                          |
| "ab c$" | An exact match containing spaces or escaped characters |

### [num] Numbers

| Syntax | Meaning  |
| ------ | -------- |
| 12345  | A number |

### [const] Constraints

| Syntax | Meaning                                         |
| ------ | ----------------------------------------------- |
| r18    | R18 content (including R18G) |
| r18g   | R18G content                                    |
| gif    | Animated works                                  |
| ai     | AI-generated works                              |

### [int-range] Positive integer ranges and sets

| Syntax | Meaning                    |
| ------ | -------------------------- |
| 2-     | At least 2                 |
| -3     | At most 3                  |
| 2-3    | Between 2 and 3, inclusive |

### [frac-range] Positive real number ranges

| Syntax                  | Meaning                                        |
| ----------------------- | ---------------------------------------------- |
| 2-                      | At least 2                                     |
| -1.5    | At most 1.5                    |
| -1/2                    | At most 1/2                                    |
| 1/2-3                   | Between 1/2 and 3, inclusive                   |
| 0.3-1/2 | Between 0.3 and 1/2, inclusive |

### [date] Date

| Syntax                                     | Meaning                           |
| ------------------------------------------ | --------------------------------- |
| MM-dd                                      | Month and day in the current year |
| MM.dd                      | Month and day in the current year |
| yyyy-MM-dd                                 | Year, month, and day              |
| yyyy.MM.dd | Year, month, and day              |

> You can mix periods and hyphens in a date.

## Combinations

| Syntax                                                                                               | Meaning                                     |
| ---------------------------------------------------------------------------------------------------- | ------------------------------------------- |
| !\<segment>                                                                                         | Negation                                    |
| (and \<segment> \<segment> ...) | And pattern, all segments must be satisfied |
| (or \<segment> \<segment> ...)  | Or pattern, any segment can be satisfied    |

> These three syntaxes could be nested in any combination. The top level combination uses the 'and' pattern.
