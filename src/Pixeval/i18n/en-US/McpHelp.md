Pixeval can expose the running desktop app as a local MCP server, allowing MCP-capable AI tools to read the current Pixeval account, search Pixiv, view works/users/comments/history, understand download macros and filter queries, and — after your explicit approval — perform actions such as bookmarking, commenting, following, and adding items to the download queue.

Pixeval runs a Streamable HTTP MCP server inside its desktop process. Pixeval acts as the server and your AI tool acts as the client. This requires no additional executable or environment variables.

## What You Can Do

Read-only capabilities generally include:

- Viewing Pixeval's current MCP status, the currently logged-in account, and capability toggles.
- Searching illustrations, manga, novels, users, rankings, bookmarks, tags, and trending tags.
- Reading works, users, novel content, comments, comment replies, download tasks, browsing history, search history, download history, Watch Later, and subscription history.
- Reading extension status, counts by extension type, and the structure of extension settings. Setting values stay private.
- Analyzing download macros, previewing download paths, analyzing filter queries, and filtering works with Pixeval's filter language.
- Using the SauceNAO API key configured in Pixeval for reverse image search.
- Returning works, novels, users, and thumbnails to the client as MCP resources. Pixeval sends binary resources such as thumbnails to the AI client up to the size limit in Settings.

Write capabilities are disabled by default. Once enabled, AI tools can ask Pixeval to perform the following operations:

- Modifying download macros.
- Adding or deleting comments.
- Adding or removing bookmarks, adding or removing works in Watch Later, and following or unfollowing users.
- Adding works to the Pixeval download queue and controlling download tasks.
- Adding, deleting, and syncing work subscriptions.

## Enabling MCP

Go to "Settings" in Pixeval and find the "MCP Settings" group:

- "Enable MCP Server": when enabled, Pixeval starts the local MCP service in the desktop app.
- "MCP Port": default is `52163`. Changing the port restarts the server. Reconnect your clients using the new address.
- “Enable MCP Write Tools” is off by default. Turn it on to allow connected AI tools to post comments, bookmark works, queue downloads, or follow users.
- “MCP Binary Resource Size Limit (MB)” sets the maximum size of thumbnails and other binary resources sent to clients. When the limit is exceeded, MCP returns a clear error instead of continuing to transfer the large file.

MCP only runs on the desktop. The Android, iOS, and browser versions do not start a server.

## Connection Address

The default connection address is:

```text
http://127.0.0.1:52163/mcp
```

If you changed the port, replace `52163` with the port you set.

Pixeval only listens on `127.0.0.1` (the local loopback address). AI tools on the same computer can connect. Devices on the local network or public internet cannot reach it directly.

> [!INFO]
> Before connecting, make sure:
>
> - Pixeval is running.
> - The MCP server is enabled in Settings.
> - The AI tool and Pixeval are running on the same computer.
> - The port is not occupied by another program.
> - Tools that need to call the Pixiv API generally require you to be logged in to Pixeval.

## Configuring AI Tools

Different AI tools have different UI names and config file locations, but as long as they support Streamable HTTP MCP or Remote MCP, the core configuration is the same URL:

```text
http://127.0.0.1:52163/mcp
```

If the tool has a GUI, generally choose "Add MCP server", set the type to `HTTP`, `Streamable HTTP`, or `Remote`, name it `Pixeval`, and fill in the URL above.

Configuration formats vary. Use a working MCP server entry in your tool as a reference. Below are several common examples.

If the tool uses a config file similar to `mcp.json` and supports HTTP MCP, you can reference the following:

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

Some tools may use the key name `mcpServers`:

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

If the tool's documentation says its TOML MCP config supports HTTP URLs, you can reference this form:

```toml
[mcp_servers.pixeval]
type = "http"
url = "http://127.0.0.1:52163/mcp"
```

A client that supports only `stdio` launches its server as a command-line program. It cannot connect directly to Pixeval's built-in HTTP server. Pixeval does not provide a separate stdio exe; in this case, you need to wait for the tool to support HTTP MCP, or use a trusted HTTP-to-stdio bridge tool.

## Client Tips

### Editors such as VS Code and Cursor

These editors usually let you add MCP servers in user settings, workspace settings, or a project configuration file. Choose the HTTP type and fill in the URL:

```text
http://127.0.0.1:52163/mcp
```

If the config file requires JSON, prefer the key names recommended by the tool's documentation; the Pixeval side does not need tokens, command-line arguments, or environment variables.

### AI tools such as Claude, ChatGPT, and Codex

If the tool supports adding a Remote MCP or HTTP MCP server and the client runs on your computer, set the name to `Pixeval` and fill in Pixeval's MCP address.

If the tool only accepts command-line stdio MCP config — for example, it only lets you fill in `command` and `args` — you cannot directly configure Pixeval's built-in MCP.

Cloud clients, such as connectors in web apps, usually cannot access `127.0.0.1` on your computer. In that case, even if you fill in Pixeval's local address, it cannot connect to the running Pixeval.

### Local scripts or debugging tools

To debug a connection, send MCP JSON-RPC requests directly to `http://127.0.0.1:52163/mcp`. Once connected, call `tools/list` to list the available tools. Then call `help`, `status`, or `capabilities` to see what Pixeval supports.

## Permissions and Security

The MCP server uses the permissions of the running Pixeval app:

- MCP uses the account currently logged in to Pixeval and its current network settings.
- MCP does not return sensitive information to clients, such as refresh tokens, cookies, proxy addresses, or extension setting values.
- Write tools are disabled by default. Enabling them lets clients change Pixiv or local Pixeval data on your behalf. Connect only clients you trust.
- Pixeval only listens on the local address and does not expose itself to the LAN or public internet.
- Binary resources such as thumbnails are returned by the Pixeval server to clients, limited by the "Binary Resource Size Limit (MB)".

## Helping AI Use Pixeval Better

After connecting successfully, you can have the AI first call:

- `status`: confirm whether Pixeval is logged in and which account is current.
- `capabilities`: check whether write tools and binary resources are enabled.
- `settings_summary`: read a sanitized overview of Pixeval's settings.
- `help`: read Pixeval's existing help documents.

If the AI needs to handle download paths, have it first call:

```text
help(topic: "download_macro")
```

If the AI needs to write filter queries, have it first call:

```text
help(topic: "work_filter")
```

If the AI needs to understand the extension system, have it first call:

```text
help(topic: "extensions")
```

## FAQ

### The AI tool cannot connect to Pixeval

Check that Pixeval is running, MCP is enabled, the port is correct, and your client supports HTTP MCP. Tools that only support stdio cannot directly connect to Pixeval.
You can also try starting Pixeval before launching the AI tool.

### I can see the tool list, but searching or reading from Pixiv fails

Make sure you are signed in and can access Pixiv from the Pixeval app. MCP reuses Pixeval's current account and network settings.

### Why do write operations fail?

Write operations are not allowed for AI tools by default. In MCP Settings, turn on “Enable MCP Write Tools”. Even when enabled, failures can still occur due to Pixiv permissions, work status, comment length, network errors, and other reasons.

### Why does reading thumbnail resources fail?

The work may no longer exist, you may be signed out, the network request may have failed, or the image may exceed the “MCP Binary Resource Size Limit (MB)”. This limit controls the size of data the Pixeval MCP server returns to the AI client.

### Why did the client disconnect after I changed the port?

When you change the port, Pixeval stops the server on the old port and restarts it on the new one. Clients already connected to the old address need to reconnect using the new `http://127.0.0.1:port/mcp` address.
