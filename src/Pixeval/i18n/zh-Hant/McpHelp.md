Pixeval 桌面版可以在執行時提供本機 MCP 伺服器，讓支援 MCP 的 AI 工具查看目前登入的帳號、搜尋 Pixiv、檢視作品、使用者、留言與歷史紀錄，以及解析下載巨集和篩選語法。取得你的明確授權後，AI 工具還能收藏作品、留言、追蹤使用者，或將作品加入下載佇列。

Pixeval 的 MCP 使用 Streamable HTTP，直接在圖形介面的處理程序中執行。Pixeval 本身是 MCP 伺服器，AI 工具則是 MCP 用戶端。你無須另行啟動執行檔或設定環境變數。

## 可以做什麼

唯讀功能通常包括：

- 查看 Pixeval 目前的 MCP 狀態、登入的帳號以及各項功能是否啟用。
- 搜尋插畫、漫畫、小說、使用者、排行榜、收藏、標籤及熱門標籤。
- 讀取作品、使用者、小說內文、留言、留言回覆、下載工作、瀏覽紀錄、搜尋紀錄、下載紀錄、稍後再看與訂閱紀錄。
- 查看擴充功能的狀態、各類型的數量與設定項目的結構。回傳資料不包含擴充功能的設定值。
- 解析下載巨集、預覽下載路徑、解析篩選語法，或用 Pixeval 的篩選語法篩選作品。
- 使用 Pixeval 中設定的 SauceNAO API 金鑰以圖搜圖。
- 透過 MCP 資源將作品、小說、使用者與縮圖傳回用戶端。Pixeval MCP 伺服器傳送給 AI 用戶端的縮圖等二進位資源，大小受設定中的上限限制。

寫入功能預設關閉。啟用後，AI 工具可以請 Pixeval 執行下列操作：

- 修改下載巨集。
- 新增或刪除留言。
- 加入或取消收藏、將作品加入或移出稍後再看、追蹤或取消追蹤使用者。
- 將作品加入 Pixeval 下載佇列，或控制下載工作。
- 新增、刪除及同步作品訂閱。

## 啟用 MCP

開啟 Pixeval 的「設定」，找到「MCP 設定」區段：

- 「啟用 MCP 伺服器」：開啟後，Pixeval 桌面版會啟動本機 MCP 服務。
- 「MCP 連接埠」：預設為 `52163`。變更連接埠會重新啟動 MCP 服務，已連線的用戶端須使用新位址重新連線。
- 「啟用 MCP 寫入工具」：預設關閉。開啟後，已連線的 AI 工具就能要求執行留言、收藏、下載與追蹤等寫入操作。
- 「MCP 二進位資源大小上限（MB）」：限制 Pixeval MCP 伺服器傳回給用戶端的縮圖等二進位資源大小。超過上限時，MCP 會停止傳輸並傳回錯誤訊息。

只有桌面版提供 MCP 服務。Android、iOS 與瀏覽器版本皆不會啟動此服務。

## 連線位址

預設連線位址為：

```text
http://127.0.0.1:52163/mcp
```

如果你變更了連接埠，請將 `52163` 換成設定的連接埠號碼。

Pixeval 只接聽 `127.0.0.1`（本機回送位址）。同一台電腦上的 AI 工具可以連線，但區域網路或網際網路上的其他裝置無法直接存取。

> [!INFO]
> 連線前請確認下列事項：
>
> - Pixeval 正在執行。
> - 設定中已啟用 MCP 伺服器。
> - AI 工具和 Pixeval 在同一台電腦上執行。
> - 連接埠未被其他程式占用。
> - 需要呼叫 Pixiv API 的工具通常要求你先在 Pixeval 中登入。

## 設定 AI 工具

各個 AI 工具的介面和設定檔位置可能不同。只要支援 Streamable HTTP MCP 或 Remote MCP，連線時都使用相同的 URL：

```text
http://127.0.0.1:52163/mcp
```

如果工具提供圖形介面，通常可以選擇新增 MCP 伺服器，類型選擇 `HTTP`、`Streamable HTTP` 或 `Remote`，名稱可填入 `Pixeval`，URL 則填入上方的位址。

設定檔的格式因工具而異。你可以參考同一工具中已成功設定的其他 MCP 服務。以下是幾種常見寫法。

如果工具使用類似 `mcp.json` 的設定檔，且支援 HTTP MCP，可參考以下寫法：

```json
{
  "servers": {
    "pixeval": {
      "type": "http",
      "url": "http://127.0.0.1:52163/mcp"
    }
  }
}
```

有些工具使用的索引鍵為 `mcpServers`：

```json
{
  "mcpServers": {
    "pixeval": {
      "type": "http",
      "url": "http://127.0.0.1:52163/mcp"
    }
  }
}
```

如果工具文件說明其 TOML 格式的 MCP 設定支援 HTTP URL，可參考以下寫法：

```toml
[mcp_servers.pixeval]
type = "http"
url = "http://127.0.0.1:52163/mcp"
```

如果 AI 工具只支援 `stdio` MCP，也就是只能啟動命令列程式作為 MCP 伺服器，就無法直接連線至 Pixeval 內建的 HTTP MCP。Pixeval 沒有獨立的 stdio 執行檔。你可以等候工具支援 HTTP MCP，或使用你信任的 HTTP 至 stdio 橋接工具。

## 常見用戶端的設定提示

### VS Code、Cursor 等編輯器

這類工具通常可以在使用者設定、工作區設定或專案設定中新增 MCP 伺服器。請選擇 HTTP 類型，並輸入以下 URL：

```text
http://127.0.0.1:52163/mcp
```

若設定檔要求使用 JSON，請優先採用工具文件建議的索引鍵。Pixeval 不需要權杖、命令列參數或環境變數。

### Claude、ChatGPT、Codex 等 AI 工具

如果工具支援新增遠端 MCP 或 HTTP MCP 伺服器，且用戶端在你的電腦上執行，將名稱設為 `Pixeval`，URL 填入 Pixeval 的 MCP 位址即可。

如果工具只接受命令列 stdio MCP 設定，例如只提供 `command` 和 `args` 欄位，就無法直接設定 Pixeval 內建的 MCP。

如果工具在雲端執行，例如網頁版產品的雲端連接器，通常無法存取你電腦上的 `127.0.0.1`。此時即使填入本機位址，也無法連線到執行中的 Pixeval。

### 本機指令碼或偵錯工具

偵錯時可以直接將 MCP JSON-RPC 請求傳送到 `http://127.0.0.1:52163/mcp`。連線成功後，先呼叫 `tools/list` 查看可用工具，再呼叫 `help`、`status` 或 `capabilities` 瞭解 Pixeval 目前提供的功能。

## 權限與安全性

Pixeval MCP 使用目前執行中的 Pixeval 所具備的權限：

- MCP 使用 Pixeval 目前登入的帳號和網路設定。
- MCP 不會將更新權杖、Cookie、Proxy 位址、擴充功能設定值等敏感資訊傳回用戶端。
- 寫入工具預設關閉。開啟後，AI 工具可以代表你修改 Pixiv 或 Pixeval 的本機資料，請只連線至你信任的用戶端。
- Pixeval 只接聽本機位址，區域網路或網際網路上的裝置無法直接存取。
- Pixeval 伺服器傳回給用戶端的縮圖等二進位資源，大小受「MCP 二進位資源大小上限（MB）」限制。

## 讓 AI 使用 Pixeval

連線成功後，可以請 AI 先呼叫下列工具：

- `status`：確認 Pixeval 的登入狀態及目前使用的帳號。
- `capabilities`：查看寫入工具與二進位資源等功能是否已啟用。
- `settings_summary`：讀取已隱去敏感資訊的 Pixeval 設定摘要。
- `help`：讀取 Pixeval 的使用說明。

如果 AI 需要處理下載路徑，請先讓它呼叫：

```text
help(topic: "download_macro")
```

如果 AI 需要撰寫篩選查詢，請先讓它呼叫：

```text
help(topic: "work_filter")
```

如果 AI 需要瞭解擴充功能系統，請先讓它呼叫：

```text
help(topic: "extensions")
```

## 常見問題

### AI 工具無法連線至 Pixeval

請確認 Pixeval 正在執行、MCP 已啟用、連接埠正確，以及 AI 工具支援 HTTP MCP。只支援 stdio 的工具無法直接連線至 Pixeval。
你也可以先開啟 Pixeval，再啟動 AI 工具。

### 看得到工具清單，但無法搜尋或讀取 Pixiv 內容

請確認你已在 Pixeval 中登入，且 Pixeval 可以正常存取 Pixiv。MCP 會沿用 Pixeval 目前的帳號和網路設定。

### 為什麼寫入操作失敗？

AI 工具預設沒有寫入權限。請在「MCP 設定」中開啟「啟用 MCP 寫入工具」。啟用後，操作仍可能因 Pixiv 權限、作品狀態、留言長度或網路錯誤等原因而失敗。

### 為什麼無法讀取縮圖資源？

作品不存在、尚未登入 Pixeval、網路請求失敗，或圖片超過「MCP 二進位資源大小上限（MB）」，都可能導致讀取失敗。這個上限限制的是 Pixeval MCP 伺服器傳回給 AI 用戶端的資料大小。

### 為什麼變更連接埠後，用戶端就中斷連線？

變更連接埠時，Pixeval 會停止原連接埠上的 MCP 服務，並在新的連接埠上重新啟動。原先連線的用戶端須改用新的 `http://127.0.0.1:連接埠/mcp` 位址重新連線。
