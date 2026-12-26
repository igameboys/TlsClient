# TlsClient

[![NuGet](https://img.shields.io/nuget/v/TlsClient.svg)](https://www.nuget.org/packages/TlsClient)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Target Frameworks](https://img.shields.io/badge/.NET-net472%20%7C%20netstandard2.0%20%7C%20net8.0-blue.svg)](https://dotnet.microsoft.com)

**Language / 语言:** [English](#english) · [中文](#%E4%B8%AD%E6%96%87)

* * *

## English

A pure C# HTTPS client library with no dependency on `curl.exe`, local proxy programs, or native DLLs. It uses BouncyCastle for TLS handshakes and includes a minimal HTTP/2 client, providing browser-like TLS / HTTP2 fingerprints for Firefox, Chrome, Safari, and Curl.

```csharp
using TlsClient;

string body = BrowserHttpClient.Firefox.GetContent("https://www.example.com/");
HttpResponse response = BrowserHttpClient.Chrome.GetResponse("https://www.example.com/", proxy: "http://user:pass@host:port");
```

### Why TlsClient

| Option | Problem |
| --- | --- |
| Built-in `HttpClient` | Uses the OS/.NET TLS stack; TLS ClientHello and HTTP/2 SETTINGS / pseudo-header order are fixed, so sites that validate browser fingerprints may reject requests |
| `curl.exe` / local proxy programs | Requires external processes, native binaries, and extra deployment steps |
| **TlsClient** | Pure C#; selectable Firefox / Chrome / Safari / Curl TLS and HTTP/2 fingerprints, browser-style headers, redirects, cookies, and HTTP/HTTPS/SOCKS5 proxies in one library |

### Features

- **Browser profiles (`BrowserProfile`)**
  - `BrowserProfile.Firefox`: Firefox 146 TLS 1.3 fingerprint + Firefox HTTP/2 fingerprint.
  - `BrowserProfile.Chrome`: Chrome 120 TLS 1.3 fingerprint + Chrome HTTP/2 fingerprint.
  - `BrowserProfile.Safari`: Safari 16 TLS 1.3 fingerprint + Safari HTTP/2 fingerprint.
  - `BrowserProfile.Curl`: TLS 1.2 fingerprint matching `curl.exe` (Windows Schannel), using HTTP/1.1.
- **High-level client `BrowserHttpClient`**: Use `BrowserHttpClient.Firefox`, `BrowserHttpClient.Chrome`, `BrowserHttpClient.Safari`, or `BrowserHttpClient.For(profile)`. All browsers share the same API and internal executor.
- **Pure C# HTTP/2 client**: connection preface, SETTINGS, WINDOW_UPDATE, HEADERS / CONTINUATION / DATA, HPACK encoding/decoding (including Huffman).
- **Response decompression**: automatically handles `gzip`, `deflate`, and `br` (`net8.0` uses the framework `BrotliStream`; `net472` / `netstandard2.0` uses `BrotliSharpLib`).
- **Automatic redirects**: follows up to 5 redirects (301/302/303/307/308) and merges `Set-Cookie` headers from every hop.
- **Cookie merging**: the high-level client merges the incoming Cookie with every response `Set-Cookie` and exposes the result through `HttpResponse.Cookie`.
- **Proxy support**: `http://`, `https://`, `socks5://`, and `socks5h://`, with Basic and username/password authentication.
- **Browser-specific header adaptation**: automatically prepares headers according to the selected browser profile.

### Use Cases

- **Suitable for**: HTTPS page/API fetching where TLS/HTTP2 fingerprints and browser-style request headers need to match; proxy-required scraping; scenarios where cookie persistence across redirects is needed.
- **Not suitable for**: plain HTTP targets (HTTPS only); executing page JavaScript or rendering HTML; scenarios requiring a built-in connection pool; sensitive security scenarios that need strict server certificate validation (the default implementation accepts all certificates).

### Supported Frameworks and Dependencies

- `net472` (.NET Framework 4.7.2 and later)
- `netstandard2.0`
- `net8.0`

Dependencies:

- `BouncyCastleOrdered` (embedded, based on BouncyCastle 2.7.0, MIT): TLS handshake and cryptography, isolated under the `BouncyCastleOrdered` namespace so it never conflicts with the upstream `BouncyCastle.Cryptography` package. Adds exact ClientHello extension ordering for the Curl profile (JA3 `74954a0c86284d0d6e1c4efefe92b521`).
- `BrotliSharpLib` 0.3.3 (`net472` and `netstandard2.0` only): Brotli decompression.
- `net8.0` uses the framework-provided `BrotliStream`.

### Installation

```bash
dotnet add package TlsClient
```

Package Manager Console:

```powershell
Install-Package TlsClient
```

`PackageReference`:

```xml
<PackageReference Include="TlsClient" Version="1.3.3" />
```

### Quick Start

#### 1. High-level API: `BrowserHttpClient`

```csharp
using System;
using System.Collections.Generic;
using TlsClient;

string body = BrowserHttpClient.Firefox.GetContent("https://www.example.com/");
Console.WriteLine(body);
```

You can also choose another browser directly:

```csharp
string chromeBody = BrowserHttpClient.Chrome.GetContent("https://www.example.com/");
string safariBody = BrowserHttpClient.Safari.GetContent("https://www.example.com/");

var client = BrowserHttpClient.For(BrowserProfile.Chrome);
string body2 = client.GetContent("https://www.example.com/");
```

With request headers:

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

#### 2. Getting the Full Response (Status / Headers / Cookie)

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

> `GetResponse` returns `null` on network or proxy errors, and the error message is written to the console. Non-2xx responses still return an `HttpResponse`; check `IsSuccessStatusCode` to determine success.

#### 3. Async Calls

Every request API provides both synchronous and asynchronous versions:

```csharp
using TlsClient;

// High-level async API
string body = await BrowserHttpClient.Firefox.GetContentAsync("https://www.example.com/");
HttpResponse response = await BrowserHttpClient.Firefox.GetResponseAsync("https://www.example.com/");

// Chrome / Safari work exactly the same way
string chromeBody = await BrowserHttpClient.Chrome.GetContentAsync("https://www.example.com/");
string safariBody = await BrowserHttpClient.Safari.GetContentAsync("https://www.example.com/");

// Low-level async API
HttpResponse response2 = await TlsHttpClient.GetResponseAsync(
    "https://www.example.com/",
    headers: null,
    proxy: null,
    profile: BrowserProfile.Firefox);
```

> BouncyCastle's TLS handshake and I/O are synchronous blocking operations. The async methods run them on the thread pool via `Task.Run` to avoid blocking the calling thread, which is suitable for ASP.NET Core, WinForms, WPF, and other async scenarios.

#### 4. Using a Proxy

```csharp
using TlsClient;

string proxy = "http://user:pass@host:port"; // or socks5h://user:pass@host:port

string body = BrowserHttpClient.Firefox.GetContent(
    "https://www.example.com/",
    headers: null,
    proxy: proxy);
```

#### 5. Low-level API: `TlsHttpClient`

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

The low-level API defaults to `BrowserProfile.Curl`; specify `Firefox`, `Chrome`, or `Safari` to use the corresponding TLS/HTTP2 fingerprint. `TlsHttpClient.GetString(...)` throws `HttpRequestException` for non-2xx responses.

### Core API

#### `BrowserHttpClient`

| Member | Description |
| --- | --- |
| `BrowserHttpClient.Firefox` / `.Chrome` / `.Safari` | Preset browser clients (Firefox 146 / Chrome 120 / Safari 16) |
| `BrowserHttpClient.For(BrowserProfile)` | Gets the high-level client for a profile |
| `BrowserHttpClient.ErrorLogger` | Optional `Action<Exception>` for errors/non-2xx logs; defaults to `Console.WriteLine` |
| `Profile` | Current `BrowserProfile` |
| `DefaultUserAgent` | Default User-Agent for the current profile |
| `GetContent(url, headers = null)` | Sync request; returns response body (`""` on network/proxy error) |
| `GetContent(url, headers, proxy)` | Sync request via proxy; returns response body |
| `GetContentAsync(url, headers = null)` | Async request; returns `Task<string>` |
| `GetContentAsync(url, headers, proxy)` | Async request via proxy; returns `Task<string>` |
| `GetContentAsync(url, headers, proxy, cancellationToken)` | Async request with cancellation support |
| `GetResponse(url, headers = null, proxy = null)` | Sync request; returns `HttpResponse` (`null` on network/proxy error) |
| `GetResponseAsync(url, headers = null, proxy = null)` | Async request; returns `Task<HttpResponse>` |
| `GetResponseAsync(url, headers, proxy, cancellationToken)` | Async request with cancellation support |

#### `HttpResponse`

| Member | Description |
| --- | --- |
| `StatusCode` | HTTP status code |
| `ReasonPhrase` | Reason phrase (filled in by HTTP/2 client when absent) |
| `Headers` | Response headers (`IReadOnlyDictionary<string, string>`, case-insensitive; `Set-Cookie` is not comma-joined) |
| `SetCookieHeaders` | Individual raw `Set-Cookie` header values (`IReadOnlyList<string>`) |
| `Body` | Decompressed response body text (UTF-8) |
| `Cookie` | Merged cookies (incoming Cookie + response `Set-Cookie`); empty string for low-level calls |
| `IsSuccessStatusCode` | Whether status code is 200–299 |
| `TryGetHeader(name, out value)` | Tries to get a response header |

#### `TlsHttpClient`

| Member | Description |
| --- | --- |
| `DefaultProxy` | Optional default proxy for all low-level requests; `null` means direct connection |
| `TimeoutMilliseconds` | TCP connect / read / write timeout in milliseconds, default `20000` |
| `GetResponse(url, headers, proxy, profile)` | Sync request; returns `HttpResponse`; throws on network/TLS errors |
| `GetResponse(url, headers, proxy, profile, cancellationToken)` | Sync request with cancellation support |
| `GetResponseAsync(...)` | Async version of `GetResponse` (optional `CancellationToken` overload) |
| `GetString(url, headers, proxy, profile)` | Sync request; returns body; throws on non-2xx |
| `GetStringAsync(...)` | Async version of `GetString` (optional `CancellationToken` overload) |

### API Behavior

| Method | Return Type | Error / Failure Behavior |
| --- | --- | --- |
| `BrowserHttpClient.GetContent` | `string` | Returns `""` on network/proxy errors; for non-2xx returns the response body and logs the status |
| `BrowserHttpClient.GetResponse` | `HttpResponse` | Returns `null` on network/proxy errors; non-2xx still returns a response; merged cookies are in `Response.Cookie` |
| `BrowserHttpClient.GetContentAsync` / `GetResponseAsync` | `Task<string>` / `Task<HttpResponse>` | Same as above, executed on the thread pool |
| `TlsHttpClient.GetResponse` | `HttpResponse` | HTTPS only; network/TLS exceptions are thrown; non-2xx does not throw |
| `TlsHttpClient.GetString` | `string` | Throws `HttpRequestException` for non-2xx responses |

### Configuration

| Property | Default | Description |
| --- | --- | --- |
| `TlsHttpClient.DefaultProxy` | `null` | Default proxy for low-level requests; the per-request `proxy` parameter overrides it |
| `TlsHttpClient.TimeoutMilliseconds` | `20000` | TCP connect / read / write timeout in milliseconds |

Recommended to set global properties once at startup and avoid changing them while requests are running.

### Proxy Formats

| Protocol | Example | Description |
| --- | --- | --- |
| HTTP | `http://user:pass@host:port` | Connects to the proxy in plain text and uses `CONNECT` to establish a tunnel |
| HTTPS | `https://user:pass@host:port` | Performs TLS with the proxy first, then sends `CONNECT` |
| SOCKS5 | `socks5://user:pass@host:port` | Resolves the target domain locally |
| SOCKS5H | `socks5h://user:pass@host:port` | Lets the proxy resolve the target domain (remote DNS) |

### Header Handling

`BrowserHttpClient` normalizes request headers according to the selected browser profile before sending:

| Profile | Default User-Agent | Accept-Language | Accept-Encoding | sec-ch-ua |
| --- | --- | --- | --- | --- |
| Firefox | Firefox 146 Windows | `en-US,en;q=0.5` | `gzip, deflate, br` | Removed |
| Chrome | Chrome 120 Windows | `en-US,en;q=0.9` | `gzip, deflate, br` | Added automatically (`sec-ch-ua*`) |
| Safari | Safari 16 macOS | `en-US,en;q=0.9` | `gzip, deflate, br` | Removed |

Other rules:

- `Accept-Language` and `Accept-Encoding` are normalized to the current browser's defaults (missing ones are added automatically). A non-empty `User-Agent` supplied by the caller is preserved, so you can adapt to sites that validate the UA version while keeping the exact TLS/HTTP2 fingerprint; missing or blank UA falls back to the browser default.
- If `Accept` is an HTML value, it is replaced with the current browser's default; business values such as `application/json` are preserved.
- For full control over request headers, call the low-level `TlsHttpClient.GetResponse(...)` directly.

### Multithreading

The library supports concurrent calls from multiple threads:

- Each request creates its own TCP/TLS connection, HTTP/2 or HTTP/1.1 state, and cookie container; no request-level mutable state is shared.
- `BrowserHttpClient.Firefox / Chrome / Safari` are stateless singletons and can be reused across threads.
- `TlsHttpClient.DefaultProxy` and `TlsHttpClient.TimeoutMilliseconds` are global static settings. Set them once at startup and avoid frequent changes while requests are running; prefer the `proxy` parameter for per-request overrides.
- Do not modify the `headers` collection passed to a request while the request is executing; for async calls, pass a collection that will not be mutated.
- Each request opens its own connection with no connection pooling; control concurrency in high-load scenarios if needed (for example, with `SemaphoreSlim`).

### Build

```bash
dotnet build src/TlsClient/TlsClient.csproj -c Release
```

### Pack and Publish to NuGet

1. Confirm `RepositoryUrl` in `src/TlsClient/TlsClient.csproj` points to your GitHub repository.
2. Pack:

```bash
dotnet pack src/TlsClient/TlsClient.csproj -c Release -o ./artifacts
```

3. Publish to NuGet (requires a NuGet API key):

```bash
dotnet nuget push ./artifacts/TlsClient.1.3.3.nupkg \
  --api-key YOUR_NUGET_API_KEY \
  --source https://api.nuget.org/v3/index.json
```

### Project Structure

```text
TlsClient/
├─ src/TlsClient/
│  ├─ TlsHttpClient.cs               # Low-level TLS fingerprint GET client
│  ├─ BrowserHttpClient.cs           # High-level browser client (Firefox / Chrome / Safari)
│  ├─ BrowserProfile.cs              # Browser profile enum
│  ├─ HttpResponse.cs                # Response model
│  ├─ Tls/                           # Curl / Firefox / Chrome / Safari ClientHello, base class, certificate authentication
│  ├─ Http/                          # HTTP/1.1, HTTP/2, HPACK, Huffman, header merging, decompression
│  ├─ Proxy/                         # HTTP / HTTPS / SOCKS5 proxies and user-info parsing
│  └─ Internal/                      # TLS connection, browser profile definitions, Http2Profile, CookieJar, BrowserHttpExecutor, etc.
├─ README.md
├─ README.zh-CN.md
├─ LICENSE
└─ .github/workflows/build.yml
```

### Important Notes

01. **Only HTTPS is supported.** HTTP URLs throw `NotSupportedException`.
02. **Four profiles are implemented.** `BrowserProfile.Curl`, `Firefox`, `Chrome`, and `Safari`.
03. **Exact JA3 for all four profiles.** Since 1.3.0, all profiles emit exact browser/curl ClientHello extension order, including `compress_certificate(27)` for Chrome; if a specific server rejects that extension, remove entry `27` from `ChromeTlsHello.GetClientExtensions()` and `ClientHelloExtensionOrder`.
04. **Certificates are not validated by default.** `AcceptAllAuthentication` accepts all certificates for convenient scraping of public data. For sensitive scenarios, implement strict validation there.
05. **Fingerprints may change.** If a target returns 403, try switching `BrowserProfile` or updating the ClientHello constants under `Tls/`.
06. **Keep headers consistent.** When using `BrowserHttpClient`, avoid mixing headers from other browsers.
07. **No connection pool.** Each request creates a new connection; control concurrency as needed.

### FAQ

**Q: Why only support `https://`?**
A: The library focuses on TLS/HTTP2 fingerprinting and does not implement plain HTTP requests. HTTP URLs throw `NotSupportedException`.

**Q: Why does `GetResponse` return `null` instead of throwing?**
A: The high-level client is designed to be convenient for scraping: network/proxy errors return `null` (and print the message to the console). For strict exception behavior, use `TlsHttpClient.GetResponse(...)`.

**Q: Where is the merged Cookie after `GetResponse`?**
A: In `HttpResponse.Cookie`. `GetContent` returns only the body; use `GetResponse` if you need cookies, status code, or response headers. Low-level `TlsHttpClient` does not parse cookies, so its `Cookie` is empty.

**Q: Why is `GetContentAsync` implemented with `Task.Run`?**
A: BouncyCastle TLS handshake and stream I/O are synchronous blocking operations. `Task.Run` moves them to the thread pool so the calling thread is not blocked.

**Q: How do I cancel a request?**
A: Pass a `CancellationToken` to the `...Async(..., cancellationToken)` overloads of `BrowserHttpClient` or `TlsHttpClient`. Cancellation closes the underlying socket to interrupt blocking TLS reads/writes and throws `OperationCanceledException`. To capture error and non-2xx logs, set `BrowserHttpClient.ErrorLogger`.

**Q: Is it safe to call from multiple threads?**
A: Yes. Request-level state is local to each request, and preset clients are stateless. Set `DefaultProxy` / `TimeoutMilliseconds` once at startup, and do not mutate headers passed to an in-flight request.

**Q: The request returns 403, what should I try?**
A: Check that headers match the selected browser, try another `BrowserProfile`, and update the ClientHello constants under `Tls/` if the target's fingerprint rules have changed.

### Changelog

#### 1.3.3
- **Fix**: Removed ALPS extension `17513` (`application_settings`) from the Chrome 120 profile; its presence triggered Cloudflare Managed Challenge (`403` + `cf-mitigated: challenge`) on some protected sites. Chrome 120 JA3 is now `b32309a26951912be7dba376398abc3b` (extension sequence `...-43-27-21`), with Chrome HTTP/2 fingerprint unchanged.

#### 1.3.2
- **Fix**: `BrowserHttpClient` now preserves a caller-supplied non-empty `User-Agent` instead of forcing the profile default, so UA-version checks can be satisfied without changing the exact TLS/HTTP2 fingerprint; missing or blank UA still falls back to the default.

#### 1.3.1
- **Fix**: Aligned Chrome's HTTP/2 HEADERS frame with Chromium by adding the `Priority` flag and the 5-byte priority field (exclusive=1, depends_on=0, weight=256), verified against a live TLS/HTTP2 fingerprint echo.

#### 1.3.0
- **Feature**: Exact JA3 for all four profiles — Firefox 146 (`b20b44b18b853ef29ab773e921b03422`), Chrome 120 (`cd08e31494f9531f560d64c695473da9`, including `compress_certificate(27)`), Safari 16 (`773906b0efdefa24a7f2b8eb6985bf37`), and Curl (`74954a0c86284d0d6e1c4efefe92b521`); all asserted by local packet-capture tests.

#### 1.2.0
- **Feature**: Embedded a namespace-isolated BouncyCastle 2.7.0 fork (`BouncyCastleOrdered`) with a ClientHello extension-order hook; the Curl profile now emits an exact JA3 fingerprint (`74954a0c86284d0d6e1c4efefe92b521`), verified by a local packet-capture unit test.
- **Dependency**: Removed the external `BouncyCastle.Cryptography` package dependency; the embedded fork ships inside `TlsClient.nupkg` without namespace conflicts.

#### 1.1.0
- **Fix**: HTTP/2 WINDOW_UPDATE frame buffer overflow and missing PING ACK frame length; WINDOW_UPDATE now includes DATA padding; added frame-size/priority bounds checks and GOAWAY handling.
- **Fix**: HTTP proxy CONNECT preserves trailing bytes; SOCKS5 offers only username/password auth when credentials are set; RFC 6265 Cookie domain/path/secure/expiry handling; IDN/punycode host normalization; bounded DNS resolution and whole-request timeout.
- **Feature**: Optional strict server certificate validation and generic TLS handshake for HTTPS proxies; immutable `TlsClientOptions`, `TlsClientSession`, and `BrowserHttpClient.Create` for concurrency-safe instance configuration.
- **Quality**: Added xUnit test suite with CI `dotnet test`; enabled public API XML documentation checks; added `.editorconfig`.

#### 1.0.3
- **Docs**: Bilingual README merged into a single `README.md` with in-page language anchors so NuGet shows both languages without jumping to GitHub.

#### 1.0.2
- **Docs**: Expanded English and Chinese README with rationale, use cases, core API tables, configuration, FAQ, and changelog.

#### 1.0.1
- **Fix**: Language switch links in README use absolute GitHub URLs so they work on NuGet.
- **Docs**: Updated `RepositoryUrl` to the actual GitHub repository.

#### 1.0.0
- Initial release: Firefox 146 / Chrome 120 / Safari 16 / Curl profiles, `BrowserHttpClient`, `HttpResponse.Cookie`, HTTP/2, HPACK/Huffman, gzip/deflate/br decompression, redirects, cookies, HTTP/HTTPS/SOCKS5 proxies.

### License

[MIT](LICENSE)

* * *

## 中文

纯 C# 的 HTTPS 客户端库，不依赖 `curl.exe`、本地代理程序或 native DLL。内置 BouncyCastle TLS 握手与极简 HTTP/2 客户端，提供 Firefox、Chrome、Safari、Curl 风格的 TLS / HTTP2 指纹。

```csharp
using TlsClient;

string body = BrowserHttpClient.Firefox.GetContent("https://www.example.com/");
HttpResponse response = BrowserHttpClient.Chrome.GetResponse("https://www.example.com/", proxy: "http://user:pass@host:port");
```

### 为什么选择 TlsClient

| 方案 | 问题 |
| --- | --- |
| 内置 `HttpClient` | 使用系统/.NET 的 TLS 栈，TLS ClientHello 与 HTTP/2 SETTINGS / 伪头顺序固定，遇到校验浏览器指纹的站点可能被拒绝 |
| `curl.exe` / 本地代理程序 | 需要外部进程、native 二进制和额外部署步骤 |
| **TlsClient** | 纯 C#；一个库内提供可选的 Firefox / Chrome / Safari / Curl TLS 与 HTTP/2 指纹、浏览器风格请求头、重定向、Cookie 以及 HTTP/HTTPS/SOCKS5 代理 |

### 特性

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

### 适用场景

- **适用**：需要匹配 TLS/HTTP2 指纹与浏览器风格请求头的 HTTPS 页面或接口抓取；必须走代理的抓取场景；需要跨重定向保持 Cookie 的场景。
- **不适用**：明文 HTTP 地址（仅支持 HTTPS）；需要执行页面 JavaScript 或渲染 HTML；需要内置连接池；需要严格校验服务端证书的敏感业务（默认实现接受全部证书）。

### 支持框架与依赖

- `net472`（.NET Framework 4.7.2 及以上）
- `netstandard2.0`
- `net8.0`

依赖：

- 内嵌 `BouncyCastleOrdered`（基于 BouncyCastle 2.7.0，MIT，命名空间隔离）：TLS 握手与密码学实现，不与官方 `BouncyCastle.Cryptography` 包冲突；Curl 配置可精确控制 ClientHello 扩展顺序（JA3 `74954a0c86284d0d6e1c4efefe92b521`）。
- `BrotliSharpLib` 0.3.3（仅 `net472` 与 `netstandard2.0`）：Brotli 解压。
- `net8.0` 使用框架自带的 `BrotliStream`。

### 安装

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

### 快速开始

#### 1. 高层 API：`BrowserHttpClient`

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

#### 2. 获取完整响应（状态码 / 响应头 / Cookie）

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

#### 3. 异步调用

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

#### 4. 使用代理

```csharp
using TlsClient;

string proxy = "http://user:pass@host:port"; // 或 socks5h://user:pass@host:port

string body = BrowserHttpClient.Firefox.GetContent(
    "https://www.example.com/",
    headers: null,
    proxy: proxy);
```

#### 5. 底层 API：`TlsHttpClient`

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

### 核心 API

#### `BrowserHttpClient`

| 成员 | 说明 |
| --- | --- |
| `BrowserHttpClient.Firefox` / `.Chrome` / `.Safari` | 预设浏览器客户端（Firefox 146 / Chrome 120 / Safari 16） |
| `BrowserHttpClient.For(BrowserProfile)` | 按配置获取高层客户端 |
| `BrowserHttpClient.ErrorLogger` | 可选 `Action<Exception>` 错误/非 2xx 日志回调；默认输出到控制台 |
| `Profile` | 当前 `BrowserProfile` |
| `DefaultUserAgent` | 当前配置的默认 User-Agent |
| `GetContent(url, headers = null)` | 同步请求；返回响应文本（网络/代理异常返回 `""`） |
| `GetContent(url, headers, proxy)` | 同步代理请求；返回响应文本 |
| `GetContentAsync(url, headers = null)` | 异步请求；返回 `Task<string>` |
| `GetContentAsync(url, headers, proxy)` | 异步代理请求；返回 `Task<string>` |
| `GetContentAsync(url, headers, proxy, cancellationToken)` | 支持取消的异步代理请求 |
| `GetResponse(url, headers = null, proxy = null)` | 同步请求；返回 `HttpResponse`（网络/代理异常返回 `null`） |
| `GetResponseAsync(url, headers = null, proxy = null)` | 异步请求；返回 `Task<HttpResponse>` |
| `GetResponseAsync(url, headers, proxy, cancellationToken)` | 支持取消的异步请求 |

#### `HttpResponse`

| 成员 | 说明 |
| --- | --- |
| `StatusCode` | HTTP 状态码 |
| `ReasonPhrase` | 状态短语（HTTP/2 无短语时由客户端补全） |
| `Headers` | 响应头（`IReadOnlyDictionary<string, string>`，键不区分大小写；`Set-Cookie` 不做逗号拼接） |
| `SetCookieHeaders` | 逐条保留的原始 `Set-Cookie` 响应头（`IReadOnlyList<string>`） |
| `Body` | 解压后的响应体文本（UTF-8） |
| `Cookie` | 合并后的 Cookie（传入 Cookie + 响应 `Set-Cookie`）；底层调用为空字符串 |
| `IsSuccessStatusCode` | 状态码是否在 200–299 |
| `TryGetHeader(name, out value)` | 尝试获取响应头 |

#### `TlsHttpClient`

| 成员 | 说明 |
| --- | --- |
| `DefaultProxy` | 底层请求的默认代理；`null` 表示直连 |
| `TimeoutMilliseconds` | TCP 连接、读写超时时间（毫秒），默认 `20000` |
| `GetResponse(url, headers, proxy, profile)` | 同步请求；返回 `HttpResponse`；网络/TLS 异常直接抛出 |
| `GetResponse(url, headers, proxy, profile, cancellationToken)` | 支持取消的同步请求 |
| `GetResponseAsync(...)` | `GetResponse` 的异步版本（提供 `CancellationToken` 重载） |
| `GetString(url, headers, proxy, profile)` | 同步请求；返回响应文本；非 2xx 抛出异常 |
| `GetStringAsync(...)` | `GetString` 的异步版本（提供 `CancellationToken` 重载） |

### API 行为说明

| 方法 | 返回值 | 异常/失败行为 |
| --- | --- | --- |
| `BrowserHttpClient.GetContent` | `string` | 网络/代理异常返回 `""`；非 2xx 返回响应体并打印状态 |
| `BrowserHttpClient.GetResponse` | `HttpResponse` | 网络/代理异常返回 `null`；非 2xx 仍返回响应对象；合并 Cookie 在 `Response.Cookie` |
| `BrowserHttpClient.GetContentAsync` / `GetResponseAsync` | `Task<string>` / `Task<HttpResponse>` | 同上，在线程池执行 |
| `TlsHttpClient.GetResponse` | `HttpResponse` | 仅支持 https；网络/TLS 异常直接抛出；非 2xx 不抛异常 |
| `TlsHttpClient.GetString` | `string` | 非 2xx 抛出 `HttpRequestException` |

### 配置项

| 属性 | 默认值 | 说明 |
| --- | --- | --- |
| `TlsHttpClient.DefaultProxy` | `null` | 底层请求默认代理；单次请求的 `proxy` 参数可覆盖 |
| `TlsHttpClient.TimeoutMilliseconds` | `20000` | TCP 连接、读写超时时间（毫秒） |

建议在程序启动时设置一次全局属性，不要在请求并发执行期间频繁修改。

### 代理格式

| 协议 | 示例 | 说明 |
| --- | --- | --- |
| HTTP | `http://user:pass@host:port` | 明文连接代理，使用 `CONNECT` 建立隧道 |
| HTTPS | `https://user:pass@host:port` | 先与代理做 TLS，再发送 `CONNECT` |
| SOCKS5 | `socks5://user:pass@host:port` | 本地解析目标域名 |
| SOCKS5H | `socks5h://user:pass@host:port` | 由代理解析目标域名（远程 DNS） |

### 请求头处理

`BrowserHttpClient` 会在发送前按所选浏览器配置自动整理请求头：

| 配置 | 默认 User-Agent | Accept-Language | Accept-Encoding | sec-ch-ua |
| --- | --- | --- | --- | --- |
| Firefox | Firefox 146 Windows | `en-US,en;q=0.5` | `gzip, deflate, br` | 移除 |
| Chrome | Chrome 120 Windows | `en-US,en;q=0.9` | `gzip, deflate, br` | 自动补充 `sec-ch-ua*` |
| Safari | Safari 16 macOS | `en-US,en;q=0.9` | `gzip, deflate, br` | 移除 |

其他规则：

- `Accept-Language`、`Accept-Encoding` 会统一规范化为当前浏览器默认值（缺失时自动补充）；调用方显式传入的非空 `User-Agent` 会被保留，便于适配校验 UA 版本的目标站，同时保持精确的 TLS/HTTP2 指纹；未提供或为空白时回退到浏览器默认值。
- `Accept` 若为 HTML 类型则替换为当前浏览器默认值；若为 `application/json` 等业务类型则原样保留。
- 如需完全控制请求头，可直接调用底层 `TlsHttpClient.GetResponse(...)`。

### 多线程并发

库支持多线程并发调用：

- 每次请求独立创建 TCP/TLS 连接、HTTP/2 或 HTTP/1.1 状态、Cookie 容器，不共享请求级可变状态。
- `BrowserHttpClient.Firefox / Chrome / Safari` 是无状态单例，可跨线程复用。
- `TlsHttpClient.DefaultProxy`、`TlsHttpClient.TimeoutMilliseconds` 为全局静态配置，建议启动时设置一次，不要在并发请求期间频繁修改；单个请求优先通过 `proxy` 参数覆盖默认代理。
- 调用方不要在请求执行期间修改传入的 `headers` 集合；异步调用建议传入不会被修改的集合。
- 每个请求独立建连、没有连接池，高并发场景请自行控制并发数（如使用 `SemaphoreSlim`）。

### 构建

```bash
dotnet build src/TlsClient/TlsClient.csproj -c Release
```

### 打包与发布到 NuGet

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

### 目录结构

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

### 注意事项

01. **仅支持 `https://` 地址。** HTTP 地址会抛出 `NotSupportedException`。
02. **已实现四种配置。** `BrowserProfile.Curl`、`Firefox`、`Chrome`、`Safari`。
03. **四种配置均为精确 JA3。** 自 1.3.0 起，四个 profile 的 ClientHello 扩展顺序与对应浏览器/curl 完全一致（Chrome 已恢复 `compress_certificate(27)`）；若个别服务端因该扩展握手失败，可从 `ChromeTlsHello.GetClientExtensions()` 与 `ClientHelloExtensionOrder` 中移除 27。
04. **默认不校验服务端证书。** `AcceptAllAuthentication` 接受全部证书，便于公开数据抓取；敏感业务请在该类中实现严格校验。
05. **指纹规则可能变化。** 若目标站返回 403，可先尝试切换 `BrowserProfile` 或更新 `Tls/` 下的 ClientHello 常量。
06. **保持请求头一致。** 使用 `BrowserHttpClient` 时不要混用其他浏览器专属请求头。
07. **没有连接池。** 每个请求独立建连，高并发场景请自行控制并发数。

### 常见问题

**Q：为什么只支持 `https://`？**
A：本库专注于 TLS/HTTP2 指纹，不实现明文 HTTP 请求，HTTP 地址会抛出 `NotSupportedException`。

**Q：为什么 `GetResponse` 返回 `null` 而不是抛异常？**
A：高层客户端面向抓取场景，网络或代理异常时返回 `null`（并将异常信息打印到控制台）。如果需要严格异常行为，请使用底层 `TlsHttpClient.GetResponse(...)`。

**Q：`GetResponse` 合并后的 Cookie 在哪里？**
A：在 `HttpResponse.Cookie`。`GetContent` 只返回响应文本；需要 Cookie、状态码或响应头时请使用 `GetResponse`。底层 `TlsHttpClient` 不解析 Cookie，其 `Cookie` 为空字符串。

**Q：为什么 `GetContentAsync` 内部使用 `Task.Run`？**
A：BouncyCastle 的 TLS 握手与流读写是同步阻塞实现，`Task.Run` 将其放到线程池执行，避免阻塞调用线程。

**Q：如何取消请求或接管错误日志？**
A：向 `BrowserHttpClient` / `TlsHttpClient` 的 `...Async(..., cancellationToken)` 重载传入 `CancellationToken`，取消时会关闭底层 socket 中断阻塞读写并抛出 `OperationCanceledException`；设置 `BrowserHttpClient.ErrorLogger` 可接管错误与非 2xx 日志。

**Q：可以在多线程中并发调用吗？**
A：可以。请求级状态彼此独立，预设客户端无状态；请在启动时设置好 `DefaultProxy` / `TimeoutMilliseconds`，不要在请求执行期间修改传入的 headers。

**Q：请求返回 403 怎么办？**
A：确认请求头与所选浏览器一致，尝试切换 `BrowserProfile`；如果目标站指纹规则已变化，需要更新 `Tls/` 下的 ClientHello 常量。

### 更新日志

#### 1.3.3
- **修复**：从 Chrome 120 配置移除 ALPS 扩展 `17513`（`application_settings`）；该扩展在部分受 Cloudflare 保护的目标上会触发 Managed Challenge（`403` + `cf-mitigated: challenge`）。移除后 Chrome 120 JA3 为 `b32309a26951912be7dba376398abc3b`（扩展序列 `...-43-27-21`），Chrome HTTP/2 指纹保持不变。

#### 1.3.2
- **修复**：`BrowserHttpClient` 保留调用方显式传入的非空 `User-Agent`，不再强制覆盖为配置默认值；可适配校验 UA 版本的目标站而不改变精确 TLS/HTTP2 指纹。未提供或为空白时仍回退默认值。

#### 1.3.1
- **修复**：对齐 Chrome 的 HTTP/2 HEADERS 帧，补充 `Priority` 标志与 5 字节优先级字段（exclusive=1、depends_on=0、weight=256），已通过真实 TLS/HTTP2 指纹回显验证。

#### 1.3.0
- **新增**：四个配置全部实现精确 JA3 —— Firefox 146（`b20b44b18b853ef29ab773e921b03422`）、Chrome 120（`cd08e31494f9531f560d64c695473da9`，含 `compress_certificate(27)`）、Safari 16（`773906b0efdefa24a7f2b8eb6985bf37`）与 Curl（`74954a0c86284d0d6e1c4efefe92b521`），均由本地抓包单元测试断言。

#### 1.2.0
- **新增**：内嵌命名空间隔离的 BouncyCastle 2.7.0 定制分支（`BouncyCastleOrdered`），支持精确控制 ClientHello 扩展顺序；Curl 配置现可输出精确 JA3 指纹（`74954a0c86284d0d6e1c4efefe92b521`），并由本地抓包单元测试断言。
- **依赖**：移除外部 `BouncyCastle.Cryptography` 包依赖，定制分支随 `TlsClient.nupkg` 一同分发，不与官方包产生命名空间冲突。

#### 1.1.0
- **修复**：HTTP/2 WINDOW_UPDATE 帧缓冲区越界与 PING ACK 帧长度缺失；WINDOW_UPDATE 计入 DATA padding；补充帧长度/priority 边界校验与 GOAWAY 处理。
- **修复**：HTTP 代理 CONNECT 保留响应头后多余字节；SOCKS5 有凭据时仅通告用户名密码认证；按 RFC 6265 处理 Cookie 域/路径/Secure/过期；IDN/punycode 主机名规范化；DNS 解析超时与请求整体超时。
- **新增**：可选严格服务端证书校验、HTTPS 代理通用 TLS 握手；不可变 `TlsClientOptions`、`TlsClientSession` 与 `BrowserHttpClient.Create`，便于并发场景按实例隔离配置。
- **质量**：新增 xUnit 单元测试与 CI `dotnet test`；开启公共 API XML 文档检查；新增 `.editorconfig`。

#### 1.0.3
- **文档**：将中英文内容合并到单个 `README.md`，通过页内锚点切换语言，NuGet 上可直接查看中文内容而无需跳转 GitHub。

#### 1.0.2
- **文档**：完善中英文 README，补充设计动机、适用场景、核心 API 表、配置项、FAQ 与更新日志。

#### 1.0.1
- **修复**：README 语言切换链接改为 GitHub 绝对地址，修复 NuGet 页面点击无效。
- **文档**：`RepositoryUrl` 更新为实际 GitHub 仓库地址。

#### 1.0.0
- 初始发布：Firefox 146 / Chrome 120 / Safari 16 / Curl 配置、`BrowserHttpClient`、`HttpResponse.Cookie`、HTTP/2、HPACK/Huffman、gzip/deflate/br 解压、重定向、Cookie、HTTP/HTTPS/SOCKS5 代理。

### License

[MIT](LICENSE)
