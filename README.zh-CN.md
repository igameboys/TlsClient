# TlsClient

[![NuGet](https://img.shields.io/nuget/v/TlsClient.svg)](https://www.nuget.org/packages/TlsClient)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Target Frameworks](https://img.shields.io/badge/.NET-net472%20%7C%20netstandard2.0%20%7C%20net8.0-blue.svg)](https://dotnet.microsoft.com)

[English](https://github.com/igameboys/TlsClient/blob/master/README.md#english) | 简体中文

纯 C# 的 HTTPS 客户端库，不依赖 `curl.exe`、本地代理程序或 native DLL。内置 BouncyCastle TLS 握手与极简 HTTP/2 客户端，提供 Firefox、Chrome、Safari、Curl 风格的 TLS / HTTP2 指纹。

```csharp
using TlsClient;

string body = BrowserHttpClient.Firefox.GetContent("https://www.example.com/");
HttpResponse response = BrowserHttpClient.Chrome.GetResponse("https://www.example.com/", proxy: "http://user:pass@host:port");
```

## 为什么选择 TlsClient

| 方案 | 问题 |
| --- | --- |
| 内置 `HttpClient` | 使用系统/.NET 的 TLS 栈，TLS ClientHello 与 HTTP/2 SETTINGS / 伪头顺序固定，遇到校验浏览器指纹的站点可能被拒绝 |
| `curl.exe` / 本地代理程序 | 需要外部进程、native 二进制和额外部署步骤 |
| **TlsClient** | 纯 C#；一个库内提供可选的 Firefox / Chrome / Safari / Curl TLS 与 HTTP/2 指纹、浏览器风格请求头、重定向、Cookie 以及 HTTP/HTTPS/SOCKS5 代理 |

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
- **请求头按浏览器适配**：根据所选浏览器配置自动整理请求头。

## 适用场景

- **适用**：需要匹配 TLS/HTTP2 指纹与浏览器风格请求头的 HTTPS 页面或接口抓取；必须走代理的抓取场景；需要跨重定向保持 Cookie 的场景。
- **不适用**：明文 HTTP 地址（仅支持 HTTPS）；需要执行页面 JavaScript 或渲染 HTML；需要内置连接池；需要严格校验服务端证书的敏感业务（默认实现接受全部证书）。

## 支持框架与依赖

- `net472`（.NET Framework 4.7.2 及以上）
- `netstandard2.0`
- `net8.0`

依赖：

- 内嵌 `BouncyCastleOrdered`（基于 BouncyCastle 2.7.0，MIT，命名空间隔离）：TLS 握手与密码学实现，不与官方 `BouncyCastle.Cryptography` 包冲突；Curl 配置可精确控制 ClientHello 扩展顺序（JA3 `74954a0c86284d0d6e1c4efefe92b521`）。
- `BrotliSharpLib` 0.3.3（仅 `net472` 与 `netstandard2.0`）：Brotli 解压。
- `net8.0` 使用框架自带的 `BrotliStream`。

## 安装

```bash
dotnet add package TlsClient
```

Package Manager Console：

```powershell
Install-Package TlsClient
```

`PackageReference`：

```xml
<PackageReference Include="TlsClient" Version="1.3.3" />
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

## 核心 API

### `BrowserHttpClient`

| 成员 | 说明 |
| --- | --- |
| `BrowserHttpClient.Firefox` / `.Chrome` / `.Safari` | 预设浏览器客户端（Firefox 146 / Chrome 120 / Safari 16） |
| `BrowserHttpClient.For(BrowserProfile)` | 按配置获取高层客户端 |
| `Profile` | 当前 `BrowserProfile` |
| `DefaultUserAgent` | 当前配置的默认 User-Agent |
| `GetContent(url, headers = null)` | 同步请求；返回响应文本（网络/代理异常返回 `""`） |
| `GetContent(url, headers, proxy)` | 同步代理请求；返回响应文本 |
| `GetContentAsync(url, headers = null)` | 异步请求；返回 `Task<string>` |
| `GetContentAsync(url, headers, proxy)` | 异步代理请求；返回 `Task<string>` |
| `GetResponse(url, headers = null, proxy = null)` | 同步请求；返回 `HttpResponse`（网络/代理异常返回 `null`） |
| `GetResponseAsync(url, headers = null, proxy = null)` | 异步请求；返回 `Task<HttpResponse>` |

### `HttpResponse`

| 成员 | 说明 |
| --- | --- |
| `StatusCode` | HTTP 状态码 |
| `ReasonPhrase` | 状态短语（HTTP/2 无短语时由客户端补全） |
| `Headers` | 响应头（`IReadOnlyDictionary<string, string>`，键不区分大小写） |
| `Body` | 解压后的响应体文本（UTF-8） |
| `Cookie` | 合并后的 Cookie（传入 Cookie + 响应 `Set-Cookie`）；底层调用为空字符串 |
| `IsSuccessStatusCode` | 状态码是否在 200–299 |
| `TryGetHeader(name, out value)` | 尝试获取响应头 |

### `TlsHttpClient`

| 成员 | 说明 |
| --- | --- |
| `DefaultProxy` | 底层请求的默认代理；`null` 表示直连 |
| `TimeoutMilliseconds` | TCP 读写超时时间（毫秒），默认 `20000` |
| `GetResponse(url, headers, proxy, profile)` | 同步请求；返回 `HttpResponse`；网络/TLS 异常直接抛出 |
| `GetResponseAsync(...)` | `GetResponse` 的异步版本 |
| `GetString(url, headers, proxy, profile)` | 同步请求；返回响应文本；非 2xx 抛出异常 |
| `GetStringAsync(...)` | `GetString` 的异步版本 |

## API 行为说明

| 方法 | 返回值 | 异常/失败行为 |
| --- | --- | --- |
| `BrowserHttpClient.GetContent` | `string` | 网络/代理异常返回 `""`；非 2xx 返回响应体并打印状态 |
| `BrowserHttpClient.GetResponse` | `HttpResponse` | 网络/代理异常返回 `null`；非 2xx 仍返回响应对象；合并 Cookie 在 `Response.Cookie` |
| `BrowserHttpClient.GetContentAsync` / `GetResponseAsync` | `Task<string>` / `Task<HttpResponse>` | 同上，在线程池执行 |
| `TlsHttpClient.GetResponse` | `HttpResponse` | 仅支持 https；网络/TLS 异常直接抛出；非 2xx 不抛异常 |
| `TlsHttpClient.GetString` | `string` | 非 2xx 抛出 `HttpRequestException` |

## 配置项

| 属性 | 默认值 | 说明 |
| --- | --- | --- |
| `TlsHttpClient.DefaultProxy` | `null` | 底层请求默认代理；单次请求的 `proxy` 参数可覆盖 |
| `TlsHttpClient.TimeoutMilliseconds` | `20000` | TCP 读写超时时间（毫秒） |

建议在程序启动时设置一次全局属性，不要在请求并发执行期间频繁修改。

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
dotnet nuget push ./artifacts/TlsClient.1.3.3.nupkg \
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

01. **仅支持 `https://` 地址。** HTTP 地址会抛出 `NotSupportedException`。
02. **已实现四种配置。** `BrowserProfile.Curl`、`Firefox`、`Chrome`、`Safari`。
03. **四种配置均为精确 JA3。** 自 1.3.0 起，四个 profile 的 ClientHello 扩展顺序与对应浏览器/curl 完全一致（Chrome 已恢复 `compress_certificate(27)`）；若个别服务端因该扩展握手失败，可从 `ChromeTlsHello.GetClientExtensions()` 与 `ClientHelloExtensionOrder` 中移除 27。
04. **默认不校验服务端证书。** `AcceptAllAuthentication` 接受全部证书，便于公开数据抓取；敏感业务请在该类中实现严格校验。
05. **指纹规则可能变化。** 若目标站返回 403，可先尝试切换 `BrowserProfile` 或更新 `Tls/` 下的 ClientHello 常量。
06. **保持请求头一致。** 使用 `BrowserHttpClient` 时不要混用其他浏览器专属请求头。
07. **没有连接池。** 每个请求独立建连，高并发场景请自行控制并发数。

## 常见问题

**Q：为什么只支持 `https://`？**
A：本库专注于 TLS/HTTP2 指纹，不实现明文 HTTP 请求，HTTP 地址会抛出 `NotSupportedException`。

**Q：为什么 `GetResponse` 返回 `null` 而不是抛异常？**
A：高层客户端面向抓取场景，网络或代理异常时返回 `null`（并将异常信息打印到控制台）。如果需要严格异常行为，请使用底层 `TlsHttpClient.GetResponse(...)`。

**Q：`GetResponse` 合并后的 Cookie 在哪里？**
A：在 `HttpResponse.Cookie`。`GetContent` 只返回响应文本；需要 Cookie、状态码或响应头时请使用 `GetResponse`。底层 `TlsHttpClient` 不解析 Cookie，其 `Cookie` 为空字符串。

**Q：为什么 `GetContentAsync` 内部使用 `Task.Run`？**
A：BouncyCastle 的 TLS 握手与流读写是同步阻塞实现，`Task.Run` 将其放到线程池执行，避免阻塞调用线程。

**Q：可以在多线程中并发调用吗？**
A：可以。请求级状态彼此独立，预设客户端无状态；请在启动时设置好 `DefaultProxy` / `TimeoutMilliseconds`，不要在请求执行期间修改传入的 headers。

**Q：请求返回 403 怎么办？**
A：确认请求头与所选浏览器一致，尝试切换 `BrowserProfile`；如果目标站指纹规则已变化，需要更新 `Tls/` 下的 ClientHello 常量。

## 更新日志

### 1.3.3
- **修复**：从 Chrome 120 配置移除 ALPS 扩展 `17513`（`application_settings`）；该扩展在部分受 Cloudflare 保护的目标上会触发 Managed Challenge（`403` + `cf-mitigated: challenge`）。移除后 Chrome 120 JA3 为 `b32309a26951912be7dba376398abc3b`（扩展序列 `...-43-27-21`），Chrome HTTP/2 指纹保持不变。

### 1.3.2
- **修复**：`BrowserHttpClient` 保留调用方显式传入的非空 `User-Agent`，不再强制覆盖为配置默认值；可适配校验 UA 版本的目标站而不改变精确 TLS/HTTP2 指纹。未提供或为空白时仍回退默认值。

### 1.3.1
- **修复**：对齐 Chrome 的 HTTP/2 HEADERS 帧，补充 `Priority` 标志与 5 字节优先级字段（exclusive=1、depends_on=0、weight=256），已通过真实 TLS/HTTP2 指纹回显验证。

### 1.3.0
- **新增**：四个配置全部实现精确 JA3 —— Firefox 146（`b20b44b18b853ef29ab773e921b03422`）、Chrome 120（`cd08e31494f9531f560d64c695473da9`，含 `compress_certificate(27)`）、Safari 16（`773906b0efdefa24a7f2b8eb6985bf37`）与 Curl（`74954a0c86284d0d6e1c4efefe92b521`），均由本地抓包单元测试断言。

### 1.2.0
- **新增**：内嵌命名空间隔离的 BouncyCastle 2.7.0 定制分支（`BouncyCastleOrdered`），支持精确控制 ClientHello 扩展顺序；Curl 配置现可输出精确 JA3 指纹（`74954a0c86284d0d6e1c4efefe92b521`），并由本地抓包单元测试断言。
- **依赖**：移除外部 `BouncyCastle.Cryptography` 包依赖，定制分支随 `TlsClient.nupkg` 一同分发，不与官方包产生命名空间冲突。

### 1.1.0
- **修复**：HTTP/2 WINDOW_UPDATE 帧缓冲区越界与 PING ACK 帧长度缺失；WINDOW_UPDATE 计入 DATA padding；补充帧长度/priority 边界校验与 GOAWAY 处理。
- **修复**：HTTP 代理 CONNECT 保留响应头后多余字节；SOCKS5 有凭据时仅通告用户名密码认证；按 RFC 6265 处理 Cookie 域/路径/Secure/过期；IDN/punycode 主机名规范化；DNS 解析超时与请求整体超时。
- **新增**：可选严格服务端证书校验、HTTPS 代理通用 TLS 握手；不可变 `TlsClientOptions`、`TlsClientSession` 与 `BrowserHttpClient.Create`，便于并发场景按实例隔离配置。
- **质量**：新增 xUnit 单元测试与 CI `dotnet test`；开启公共 API XML 文档检查；新增 `.editorconfig`。

### 1.0.3
- **文档**：中英文内容合并到单个 `README.md`，NuGet 页面通过页内锚点切换语言，无需跳转 GitHub。

### 1.0.2
- **文档**：完善中英文 README，补充设计动机、适用场景、核心 API 表、配置项、FAQ 与更新日志。

### 1.0.1
- **修复**：README 语言切换链接改为 GitHub 绝对地址，修复 NuGet 页面点击无效。
- **文档**：`RepositoryUrl` 更新为实际 GitHub 仓库地址。

### 1.0.0
- 初始发布：Firefox 146 / Chrome 120 / Safari 16 / Curl 配置、`BrowserHttpClient`、`HttpResponse.Cookie`、HTTP/2、HPACK/Huffman、gzip/deflate/br 解压、重定向、Cookie、HTTP/HTTPS/SOCKS5 代理。

## License

[MIT](LICENSE)
