# TlsClient

[![NuGet](https://img.shields.io/nuget/v/TlsClient.svg)](https://www.nuget.org/packages/TlsClient)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Target Frameworks](https://img.shields.io/badge/.NET-net472%20%7C%20netstandard2.0%20%7C%20net8.0-blue.svg)](https://dotnet.microsoft.com)

[English](https://github.com/igameboys/TlsClient/blob/master/README.md) | 简体中文

纯 C# 的 HTTPS 客户端库，不依赖 `curl.exe`、本地代理程序或 native DLL。内置 BouncyCastle TLS 握手与极简 HTTP/2 客户端，提供 Firefox、Chrome、Safari、Curl 风格的 TLS / HTTP2 指纹，适合需要保持浏览器指纹一致性的 HTTPS 抓取场景。

## 特性

- **浏览器指纹配置（`BrowserProfile`）**
  - `BrowserProfile.Firefox`：Firefox 146 TLS 1.3 指纹 + Firefox HTTP/2 指纹。
  - `BrowserProfile.Chrome`：Chrome 120 TLS 1.3 指纹 + Chrome HTTP/2 指纹。
  - `BrowserProfile.Safari`：Safari 16 TLS 1.3 指纹 + Safari HTTP/2 指纹。
  - `BrowserProfile.Curl`：对齐 `curl.exe`（Windows Schannel）的 TLS 1.2 指纹，使用 HTTP/1.1。
- **高层客户端 `BrowserHttpClient`**：使用 `BrowserHttpClient.Firefox`、`BrowserHttpClient.Chrome`、`BrowserHttpClient.Safari` 或 `BrowserHttpClient.For(profile)`，所有浏览器共用同一套 API 与内部执行器。
- **纯 C# HTTP/2 客户端**：连接前言、SETTINGS、WINDOW_UPDATE、HEADERS / CONTINUATION / DATA、HPACK 编解码（含 Huffman）。
- **响应解压**：自动处理 `gzip`、`deflate`、`br`（`net8.0` 使用框架 `BrotliStream`，`net472` / `netstandard2.0` 使用 `BrotliSharpLib`）。
- **自动重定向**：最多跟随 5 次 301/302/303/307/308，并合并每一跳的 `Set-Cookie`。
- **Cookie 合并**：高层客户端会把“传入 Cookie + 各次响应 Set-Cookie”合并后写入 `HttpResponse.Cookie`。
- **代理支持**：`http://`、`https://`、`socks5://`、`socks5h://`，支持 Basic 与用户名密码认证。
- **请求头按浏览器适配**：根据所选浏览器配置自动整理请求头，详见“请求头处理”章节。

## 支持框架

- `net472`（.NET Framework 4.7.2 及以上）
- `netstandard2.0`
- `net8.0`

## 安装

```bash
dotnet add package TlsClient
```

## 快速开始

### 1. 高层 API：`BrowserHttpClient`

```csharp
using System;
using System.Collections.Generic;
using TlsClient;

string body = BrowserHttpClient.Firefox.GetContent("https://www.example.com/");
Console.WriteLine(body);
```

也可以直接选择其他浏览器：

```csharp
string chromeBody = BrowserHttpClient.Chrome.GetContent("https://www.example.com/");
string safariBody = BrowserHttpClient.Safari.GetContent("https://www.example.com/");

var client = BrowserHttpClient.For(BrowserProfile.Chrome);
string body2 = client.GetContent("https://www.example.com/");
```

带请求头：

```csharp
using System.Collections.Generic;
using TlsClient;

var headers = new Dictionary<string, string>
{
    ["accept-encoding"] = "gzip, deflate, br",
    ["accept-language"] = "en-US,en;q=0.9",
    ["cookie"] = "sessionid=xxx",
    ["referer"] = "https://www.example.com/"
};

string body = BrowserHttpClient.Firefox.GetContent(
    "https://www.example.com/api/data",
    headers);
```

### 2. 获取完整响应（状态码 / 响应头 / Cookie）

```csharp
using System;
using TlsClient;

HttpResponse response = BrowserHttpClient.Firefox.GetResponse("https://www.example.com/");

if (response != null && response.IsSuccessStatusCode)
{
    Console.WriteLine(response.StatusCode);
    Console.WriteLine(response.Body);
    Console.WriteLine(response.Cookie);

    string setCookie;
    if (response.TryGetHeader("Set-Cookie", out setCookie))
        Console.WriteLine(setCookie);
}
```

> 网络或代理异常时 `GetResponse` 返回 `null`；异常信息会打印到控制台。非 2xx 仍返回 `HttpResponse`，可通过 `IsSuccessStatusCode` 判断。

### 3. 异步调用

所有请求接口均提供同步与异步两个版本：

```csharp
using TlsClient;

// 高层异步 API
string body = await BrowserHttpClient.Firefox.GetContentAsync("https://www.example.com/");
HttpResponse response = await BrowserHttpClient.Firefox.GetResponseAsync("https://www.example.com/");

// Chrome / Safari 用法完全一致
string chromeBody = await BrowserHttpClient.Chrome.GetContentAsync("https://www.example.com/");
string safariBody = await BrowserHttpClient.Safari.GetContentAsync("https://www.example.com/");

// 底层异步 API
HttpResponse response2 = await TlsHttpClient.GetResponseAsync(
    "https://www.example.com/",
    headers: null,
    proxy: null,
    profile: BrowserProfile.Firefox);
```

> BouncyCastle 的 TLS 握手与读写本身是同步阻塞实现，异步方法内部通过 `Task.Run` 在线程池执行，避免阻塞调用方线程，适合 ASP.NET Core / WinForms / WPF 等异步场景。

### 4. 使用代理

```csharp
using TlsClient;

string proxy = "http://user:pass@host:port"; // 或 socks5h://user:pass@host:port

string body = BrowserHttpClient.Firefox.GetContent(
    "https://www.example.com/",
    headers: null,
    proxy: proxy);
```

### 5. 底层 API：`TlsHttpClient`

```csharp
using System;
using System.Collections.Generic;
using TlsClient;

var headers = new List<KeyValuePair<string, string>>
{
    new KeyValuePair<string, string>("user-agent", BrowserHttpClient.Firefox.DefaultUserAgent),
    new KeyValuePair<string, string>("accept-encoding", "gzip, deflate, br")
};

HttpResponse response = TlsHttpClient.GetResponse(
    "https://www.example.com/",
    headers,
    proxy: null,
    profile: BrowserProfile.Firefox);

Console.WriteLine(response.StatusCode);
Console.WriteLine(response.Body);
```

底层 API 默认 `profile` 为 `BrowserProfile.Curl`，可指定 `Firefox`、`Chrome`、`Safari` 使用对应 TLS/HTTP2 指纹。`TlsHttpClient.GetString(...)` 在非 2xx 时会抛出 `HttpRequestException`。

## API 行为说明

| 方法 | 返回值 | 异常/失败行为 |
| --- | --- | --- |
| `BrowserHttpClient.GetContent` | `string` | 网络/代理异常返回 `""`；非 2xx 返回响应体并打印状态 |
| `BrowserHttpClient.GetResponse` | `HttpResponse` | 网络/代理异常返回 `null`；非 2xx 仍返回响应对象；合并 Cookie 在 `Response.Cookie` |
| `BrowserHttpClient.GetContentAsync` / `GetResponseAsync` | `Task<string>` / `Task<HttpResponse>` | 同上，在线程池执行 |
| `TlsHttpClient.GetResponse` | `HttpResponse` | 仅支持 https；网络/TLS 异常直接抛出；非 2xx 不抛异常 |
| `TlsHttpClient.GetString` | `string` | 非 2xx 抛出 `HttpRequestException` |

## 代理格式

| 协议 | 示例 | 说明 |
| --- | --- | --- |
| HTTP | `http://user:pass@host:port` | 明文连接代理，使用 `CONNECT` 建立隧道 |
| HTTPS | `https://user:pass@host:port` | 先与代理做 TLS，再发送 `CONNECT` |
| SOCKS5 | `socks5://user:pass@host:port` | 本地解析目标域名 |
| SOCKS5H | `socks5h://user:pass@host:port` | 由代理解析目标域名（远程 DNS） |

## 请求头处理

`BrowserHttpClient` 会在发送前按所选浏览器配置自动整理请求头：

| 配置 | 默认 User-Agent | Accept-Language | Accept-Encoding | sec-ch-ua |
| --- | --- | --- | --- | --- |
| Firefox | Firefox 146 Windows | `en-US,en;q=0.5` | `gzip, deflate, br` | 移除 |
| Chrome | Chrome 120 Windows | `en-US,en;q=0.9` | `gzip, deflate, br` | 自动补充 `sec-ch-ua*` |
| Safari | Safari 16 macOS | `en-US,en;q=0.9` | `gzip, deflate, br` | 移除 |

其他规则：

- 未传入 `User-Agent` 时自动补充默认 UA。
- 未传入 `Accept-Encoding` 时自动补充 `gzip, deflate, br`。
- `Accept` 若为 HTML 类型则替换为当前浏览器默认值；若为 `application/json` 等业务类型则原样保留。
- 如需完全控制请求头，可直接调用底层 `TlsHttpClient.GetResponse(...)`。

## 多线程并发

库支持多线程并发调用：

- 每次请求独立创建 TCP/TLS 连接、HTTP/2 或 HTTP/1.1 状态、Cookie 容器，不共享请求级可变状态。
- `BrowserHttpClient.Firefox / Chrome / Safari` 是无状态单例，可跨线程复用。
- `TlsHttpClient.DefaultProxy`、`TlsHttpClient.TimeoutMilliseconds` 为全局静态配置，建议启动时设置一次，不要在并发请求期间频繁修改；单个请求优先通过 `proxy` 参数覆盖默认代理。
- 调用方不要在请求执行期间修改传入的 `headers` 集合；异步调用建议传入不会被修改的集合。
- 每个请求独立建连、没有连接池，高并发场景请自行控制并发数（如使用 `SemaphoreSlim`）。

## 构建

```bash
dotnet build src/TlsClient/TlsClient.csproj -c Release
```

## 打包与发布到 NuGet

1. 确认 `src/TlsClient/TlsClient.csproj` 中的 `RepositoryUrl` 已指向你的 GitHub 仓库地址。
2. 打包：

```bash
dotnet pack src/TlsClient/TlsClient.csproj -c Release -o ./artifacts
```

3. 发布到 NuGet（需要 NuGet API Key）：

```bash
dotnet nuget push ./artifacts/TlsClient.1.0.1.nupkg \
  --api-key YOUR_NUGET_API_KEY \
  --source https://api.nuget.org/v3/index.json
```

4. 发布到 GitHub：

```bash
git init
git add .
git commit -m "feat: initial TlsClient library"
git branch -M main
git remote add origin https://github.com/igameboys/TlsClient.git
git push -u origin main
```

GitHub Actions 工作流位于 `.github/workflows/build.yml`，会在 push / PR 时自动构建，并在打 tag 时生成 NuGet 包产物。

## 目录结构

```text
TlsClient/
├─ src/TlsClient/
│  ├─ TlsHttpClient.cs               # 底层 TLS 指纹 GET 客户端
│  ├─ BrowserHttpClient.cs           # 高层浏览器客户端（Firefox / Chrome / Safari）
│  ├─ BrowserProfile.cs              # 浏览器配置枚举
│  ├─ HttpResponse.cs                # 响应模型
│  ├─ Tls/                           # Curl / Firefox / Chrome / Safari ClientHello、公共基类、证书回调
│  ├─ Http/                          # HTTP/1.1、HTTP/2、HPACK、Huffman、响应头合并、解压
│  ├─ Proxy/                         # HTTP / HTTPS / SOCKS5 代理与用户信息解析
│  └─ Internal/                      # TLS 连接、浏览器配置定义、Http2Profile、CookieJar、BrowserHttpExecutor 等
├─ README.md
├─ README.zh-CN.md
├─ LICENSE
└─ .github/workflows/build.yml
```

## 注意事项

- 只支持 `https://` 地址，HTTP 地址会抛出 `NotSupportedException`。
- 当前实现 `BrowserProfile.Curl`、`Firefox`、`Chrome`、`Safari` 四种配置。
- Chrome 指纹为兼容 BouncyCastle 2.7 未发送 `compress_certificate` 扩展；其余 TLS/HTTP2 指纹与 Chrome 120 对齐。
- 当前证书校验采用接受全部证书的方式（便于公开行情、比分等数据抓取），如用于敏感业务请自行在 `AcceptAllAuthentication` 中实现严格校验。
- 站点指纹规则可能随时变化；若目标站返回 403，可先尝试切换 `BrowserProfile` 或更新 `Tls/` 下的 ClientHello 常量。
- 使用 `BrowserHttpClient` 时请保持请求头与所选浏览器指纹一致，不建议混用其他浏览器专属头。

## License

[MIT](LICENSE)
