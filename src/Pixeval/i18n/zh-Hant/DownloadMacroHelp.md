Pixeval 的巨集可以用來自訂下載路徑。  
將滑鼠指標移到巨集按鈕上，即可查看該巨集的用途。

## 一般巨集

一般巨集寫作 `@{xxx}`，也可以用 `@{xxx:<格式參數>}` 指定輸出格式。

下載作品時，Pixeval 會將巨集替換為對應的文字。例如，`@{id}` 會替換為作品 ID。

### 使用限制

部分巨集有以下使用限制：

- `@{series_id}` 和 `@{series_title}` 必須用在條件巨集 `@{is_series?:}` 的成立分支中。
- `@{pic_set_index}` 必須用在條件巨集 `@{is_pic_set?:}` 的成立分支中。
- `@{group_id}` 會輸出訂閱下載群組 ID，必須用在 `@{is_group?:}`、`@{is_bookmark_group?:}`、`@{is_post_group?:}` 或 `@{is_series_group?:}` 任一條件巨集的成立分支中。
- `@{pic_set_index}` 和 `@{ext}` 必須用在檔名中。
- `@{ext}` 輸出的副檔名不含開頭的句點，例如輸出 `jpg` 而非 `.jpg`。需要連同句點一起輸出時，請寫成 `.@{ext}`。

### 格式參數

#### 字串

字串巨集可使用 `u` 或 `l` 作為格式參數。`u` 會將輸出全部轉為大寫，`l` 則會全部轉為小寫。

#### 數值

數值巨集可使用 .NET 的數值格式字串，例如：

- 0：零預留位置。對應位置有數字時，就用該數字取代 0，否則顯示 0。
- \#：數字預留位置。如果對應位置有數字，就以該數字取代 \#，否則不顯示任何數字。

例如，`@{pic_set_index:000}` 會將圖集中的圖片編號顯示為三位數，不足三位時在前面補零（000、001……）。

其他用法請參閱
[自訂數值格式字串](https://learn.microsoft.com/dotnet/standard/base-types/custom-numeric-format-strings)
與[標準數值格式字串](https://learn.microsoft.com/dotnet/standard/base-types/standard-numeric-format-strings)。

> [!WARNING]
> 若格式化結果含有路徑不支援的字元（如 \ / : \* ? " < > |），這些字元會被自動移除。部分錯誤可能到下載時才會出現。

#### 日期

日期巨集可使用 .NET 的日期與時間格式字串，預設為 `yyyy-M-d`。常用的格式如下：

- d：一個月中的第幾天（1 到 31）
- dd：一個月中的第幾天（01 到 31）
- ddd：星期幾的簡稱（如「週一」）
- dddd：星期幾的全名（如「星期一」）
- M：月份（1 到 12）
- MM：月份（01 到 12）
- yyyy：至少四位數的年份（如 2024）

時、分、秒等其他用法請參閱
[自訂日期與時間格式字串](https://learn.microsoft.com/dotnet/standard/base-types/custom-date-and-time-format-strings)
與[標準日期與時間格式字串](https://learn.microsoft.com/dotnet/standard/base-types/standard-date-and-time-format-strings)。

> [!WARNING]
> 若格式化結果含有路徑不支援的字元（如 \ / : \* ? " < > |），這些字元會被自動移除。部分錯誤可能到下載時才會出現。

## 條件巨集

條件巨集可以依條件輸出不同內容，寫法為 `@{is_xxx?<成立分支>:<不成立分支>}`，類似三元運算子。
條件成立時會輸出問號「?」和冒號「:」之間的內容，否則會輸出冒號之後的內容。

例如，下載小說時，`@{is_novel?小說:圖片}` 會替換為 `小說`，下載其他作品時則會替換為 `圖片`。

條件巨集也可以巢狀使用，例如 `@{is_pic_set?...@{is_r18?R18:全年齡}...:單張圖片}`。
