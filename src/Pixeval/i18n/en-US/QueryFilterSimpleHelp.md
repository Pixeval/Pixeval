These examples show how to write common filter queries.

## Simple queries

| Syntax                                    | Meaning                                                                                                                                                              |
| ----------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| abc                                       | Any title that includes 'abc'                                                                                                                                        |
| #abc                                      | Any tag that includes 'abc'                                                                                                                                          |
| @author                      | Find works by a particular author.                                                                                                                   |
| -r18g                                     | Exclude r18g artworks                                                                                                                                                |
| +gif                                      | Include animated works. The available constraints are r18, r18g, gif, and ai.                                                        |
| l:100-200                 | Find works with 100 to 200 bookmarks, inclusive.                                                                                                     |
| s:MM-dd                   | Find works published on or after day dd of month MM in the current year.                                                                             |
| e:yyyy-MM-dd              | Find works published before day dd of month MM in year yyyy.                                                                                         |
| r:1.2-3/2 | Find illustrations with a width-to-height ratio between 1.2 and 3/2, inclusive. This filter has no effect on novels. |

## Combinations

| Syntax                            | Meaning                                                         |
| --------------------------------- | --------------------------------------------------------------- |
| abc #def                          | The title contains abc and a tag contains def.  |
| !#def                             | No tag contains def.                            |
| "ab c"                            | Artworks with a title containing 'ab c' which has a **space**   |
| abc$ "ab c$"                      | Artworks with **exact** match of keywords 'abc' **and** 'ab c'  |
| (or abc$ #def) | The title is exactly abc or a tag contains def. |
