### 相容性

擴充功能需要搭配相容的 Pixeval 版本才能載入。請確認擴充功能和 Pixeval 的版本相符。

### 優先順序

你可以在擴充功能管理頁面調整排序。位置越靠上，優先順序越高。

有些操作一次只能使用一個擴充功能，例如翻譯文字。
如果介面沒有提供選擇，Pixeval 就會自動使用優先順序最高的擴充功能。

### 解除安裝

雖然擴充功能提供解除安裝選項，但受限於 [.NET 的機制](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/libraries)，
應用程式執行期間無法完全卸載 .NET 擴充功能。請先關閉 Pixeval，再到擴充功能資料夾手動刪除指定的擴充功能。
