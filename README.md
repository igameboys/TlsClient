# TlsClient

[![NuGet](https://img.shields.io/nuget/v/TlsClient.svg)](https://www.nuget.org/packages/TlsClient)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Target Frameworks](https://img.shields.io/badge/.NET-net472%20%7C%20netstandard2.0%20%7C%20net8.0-blue.svg)](https://dotnet.microsoft.com)

English | [简体中文](https://github.com/igameboys/TlsClient/blob/master/README.zh-CN.md)

A pure C# HTTPS client library with no dependency on `curl.exe`, local proxy programs, or native DLLs. It uses BouncyCastle for TLS handshakes and includes a minimal HTTP/2 client, providing browser-like TLS / HTTP2 fingerprints for Firefox, Chrome, Safari, and Curl.

```csharp
using TlsClient;

string body = BrowserHttpClient.Firefox.GetContent("https://www.example.com/");
HttpResponse response = BrowserHttpClient.Chrome.GetResponse("https://www.example.com/", proxy: "http://user:pass@host:port");
```

## Why TlsClient

| Option | Problem |
| --- | --- |
| Built-in `HttpClient` | Uses the OS/.NET TLS stack; TLS ClientHello and HTTP/2 SETTINGS / pseudo-header order are fixed, so sites that validate browser fingerprints may reject requests |
| `curl.exe` / local proxy programs | Requires external processes, native binaries, and extra deployment steps |
| **TlsClient** | Pure C#; selectable Firefox / Chrome / Safari / Curl TLS and HTTP/2 fingerprints, browser-style headers, redirects, cookies, and HTTP/HTTPS/SOCKS5 proxies in one library |

## Features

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

## Use Cases

- **Suitable for**: HTTPS page/API fetching where TLS/HTTP2 fingerprints and browser-style request headers need to match; proxy-required scraping; scenarios where cookie persistence across redirects is needed.
- **Not suitable for**: plain HTTP targets (HTTPS only); executing page JavaScript or rendering HTML; scenarios requiring a built-in connection pool; sensitive security scenarios that need strict server certificate validation (the default implementation accepts all certificates).

## Supported Frameworks and Dependencies

- `net472` (.NET Framework 4.7.2 and later)
- `netstandard2.0`
- `net8.0`

Dependencies:

- `BouncyCastle.Cryptography` 2.7.0: TLS handshake and cryptography.
- `BrotliSharpLib` 0.3.3 (`net472` and `netstandard2.0` only): Brotli decompression.
- `net8.0` uses the framework-provided `BrotliStream`.

## Installation

```bash
dotnet add package TlsClient
```

Package Manager Console:

```powershell
Install-Package TlsClient
```

`PackageReference`:

```xml
<PackageReference Include="TlsClient" Version="1.0.2" />
```

## Quick Start

### 1. High-level API: `BrowserHttpClient`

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

### 2. Getting the Full Response (Status / Headers / Cookie)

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

### 3. Async Calls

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

### 4. Using a Proxy

```csharp
using TlsClient;

string proxy = "http://user:pass@host:port"; // or socks5h://user:pass@host:port

string body = BrowserHttpClient.Firefox.GetContent(
    "https://www.example.com/",
    headers: null,
    proxy: proxy);
```

### 5. Low-level API: `TlsHttpClient`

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

## Core API

### `BrowserHttpClient`

| Member | Description |
| --- | --- |
| `BrowserHttpClient.Firefox` / `.Chrome` / `.Safari` | Preset browser clients (Firefox 146 / Chrome 120 / Safari 16) |
| `BrowserHttpClient.For(BrowserProfile)` | Gets the high-level client for a profile |
| `Profile` | Current `BrowserProfile` |
| `DefaultUserAgent` | Default User-Agent for the current profile |
| `GetContent(url, headers = null)` | Sync request; returns response body (`""` on network/proxy error) |
| `GetContent(url, headers, proxy)` | Sync request via proxy; returns response body |
| `GetContentAsync(url, headers = null)` | Async request; returns `Task<string>` |
| `GetContentAsync(url, headers, proxy)` | Async request via proxy; returns `Task<string>` |
| `GetResponse(url, headers = null, proxy = null)` | Sync request; returns `HttpResponse` (`null` on network/proxy error) |
| `GetResponseAsync(url, headers = null, proxy = null)` | Async request; returns `Task<HttpResponse>` |

### `HttpResponse`

| Member | Description |
| --- | --- |
| `StatusCode` | HTTP status code |
| `ReasonPhrase` | Reason phrase (filled in by HTTP/2 client when absent) |
| `Headers` | Response headers (`IReadOnlyDictionary<string, string>`, case-insensitive) |
| `Body` | Decompressed response body text (UTF-8) |
| `Cookie` | Merged cookies (incoming Cookie + response `Set-Cookie`); empty string for low-level calls |
| `IsSuccessStatusCode` | Whether status code is 200–299 |
| `TryGetHeader(name, out value)` | Tries to get a response header |

### `TlsHttpClient`

| Member | Description |
| --- | --- |
| `DefaultProxy` | Optional default proxy for all low-level requests; `null` means direct connection |
| `TimeoutMilliseconds` | TCP read/write timeout in milliseconds, default `20000` |
| `GetResponse(url, headers, proxy, profile)` | Sync request; returns `HttpResponse`; throws on network/TLS errors |
| `GetResponseAsync(...)` | Async version of `GetResponse` |
| `GetString(url, headers, proxy, profile)` | Sync request; returns body; throws on non-2xx |
| `GetStringAsync(...)` | Async version of `GetString` |

## API Behavior

| Method | Return Type | Error / Failure Behavior |
| --- | --- | --- |
| `BrowserHttpClient.GetContent` | `string` | Returns `""` on network/proxy errors; for non-2xx returns the response body and logs the status |
| `BrowserHttpClient.GetResponse` | `HttpResponse` | Returns `null` on network/proxy errors; non-2xx still returns a response; merged cookies are in `Response.Cookie` |
| `BrowserHttpClient.GetContentAsync` / `GetResponseAsync` | `Task<string>` / `Task<HttpResponse>` | Same as above, executed on the thread pool |
| `TlsHttpClient.GetResponse` | `HttpResponse` | HTTPS only; network/TLS exceptions are thrown; non-2xx does not throw |
| `TlsHttpClient.GetString` | `string` | Throws `HttpRequestException` for non-2xx responses |

## Configuration

| Property | Default | Description |
| --- | --- | --- |
| `TlsHttpClient.DefaultProxy` | `null` | Default proxy for low-level requests; the per-request `proxy` parameter overrides it |
| `TlsHttpClient.TimeoutMilliseconds` | `20000` | TCP read/write timeout in milliseconds |

Recommended to set global properties once at startup and avoid changing them while requests are running.

## Proxy Formats

| Protocol | Example | Description |
| --- | --- | --- |
| HTTP | `http://user:pass@host:port` | Connects to the proxy in plain text and uses `CONNECT` to establish a tunnel |
| HTTPS | `https://user:pass@host:port` | Performs TLS with the proxy first, then sends `CONNECT` |
| SOCKS5 | `socks5://user:pass@host:port` | Resolves the target domain locally |
| SOCKS5H | `socks5h://user:pass@host:port` | Lets the proxy resolve the target domain (remote DNS) |

## Header Handling

`BrowserHttpClient` normalizes request headers according to the selected browser profile before sending:

| Profile | Default User-Agent | Accept-Language | Accept-Encoding | sec-ch-ua |
| --- | --- | --- | --- | --- |
| Firefox | Firefox 146 Windows | `en-US,en;q=0.5` | `gzip, deflate, br` | Removed |
| Chrome | Chrome 120 Windows | `en-US,en;q=0.9` | `gzip, deflate, br` | Added automatically (`sec-ch-ua*`) |
| Safari | Safari 16 macOS | `en-US,en;q=0.9` | `gzip, deflate, br` | Removed |

Other rules:

- If `User-Agent` is not provided, the profile's default UA is added automatically.
- If `Accept-Encoding` is not provided, `gzip, deflate, br` is added automatically.
- If `Accept` is an HTML value, it is replaced with the current browser's default; business values such as `application/json` are preserved.
- For full control over request headers, call the low-level `TlsHttpClient.GetResponse(...)` directly.

## Multithreading

The library supports concurrent calls from multiple threads:

- Each request creates its own TCP/TLS connection, HTTP/2 or HTTP/1.1 state, and cookie container; no request-level mutable state is shared.
- `BrowserHttpClient.Firefox / Chrome / Safari` are stateless singletons and can be reused across threads.
- `TlsHttpClient.DefaultProxy` and `TlsHttpClient.TimeoutMilliseconds` are global static settings. Set them once at startup and avoid frequent changes while requests are running; prefer the `proxy` parameter for per-request overrides.
- Do not modify the `headers` collection passed to a request while the request is executing; for async calls, pass a collection that will not be mutated.
- Each request opens its own connection with no connection pooling; control concurrency in high-load scenarios if needed (for example, with `SemaphoreSlim`).

## Build

```bash
dotnet build src/TlsClient/TlsClient.csproj -c Release
```

## Pack and Publish to NuGet

1. Confirm `RepositoryUrl` in `src/TlsClient/TlsClient.csproj` points to your GitHub repository.
2. Pack:

```bash
dotnet pack src/TlsClient/TlsClient.csproj -c Release -o ./artifacts
```

3. Publish to NuGet (requires a NuGet API key):

```bash
dotnet nuget push ./artifacts/TlsClient.1.0.2.nupkg \
  --api-key YOUR_NUGET_API_KEY \
  --source https://api.nuget.org/v3/index.json
```

4. Publish to GitHub:

```bash
git init
git add .
git commit -m "feat: initial TlsClient library"
git branch -M main
git remote add origin https://github.com/igameboys/TlsClient.git
git push -u origin main
```

The GitHub Actions workflow is at `.github/workflows/build.yml`. It builds on every push / PR and produces a NuGet package artifact when a tag is pushed.

## Project Structure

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

## Important Notes

01. **Only HTTPS is supported.** HTTP URLs throw `NotSupportedException`.
02. **Four profiles are implemented.** `BrowserProfile.Curl`, `Firefox`, `Chrome`, and `Safari`.
03. **Chrome fingerprint omits `compress_certificate`.** This is for compatibility with BouncyCastle 2.7; the rest of the TLS/HTTP2 fingerprint matches Chrome 120.
04. **Certificates are not validated by default.** `AcceptAllAuthentication` accepts all certificates for convenient scraping of public data. For sensitive scenarios, implement strict validation there.
05. **Fingerprints may change.** If a target returns 403, try switching `BrowserProfile` or updating the ClientHello constants under `Tls/`.
06. **Keep headers consistent.** When using `BrowserHttpClient`, avoid mixing headers from other browsers.
07. **No connection pool.** Each request creates a new connection; control concurrency as needed.

## FAQ

**Q: Why only support `https://`?**
A: The library focuses on TLS/HTTP2 fingerprinting and does not implement plain HTTP requests. HTTP URLs throw `NotSupportedException`.

**Q: Why does `GetResponse` return `null` instead of throwing?**
A: The high-level client is designed to be convenient for scraping: network/proxy errors return `null` (and print the message to the console). For strict exception behavior, use `TlsHttpClient.GetResponse(...)`.

**Q: Where is the merged Cookie after `GetResponse`?**
A: In `HttpResponse.Cookie`. `GetContent` returns only the body; use `GetResponse` if you need cookies, status code, or response headers. Low-level `TlsHttpClient` does not parse cookies, so its `Cookie` is empty.

**Q: Why is `GetContentAsync` implemented with `Task.Run`?**
A: BouncyCastle TLS handshake and stream I/O are synchronous blocking operations. `Task.Run` moves them to the thread pool so the calling thread is not blocked.

**Q: Is it safe to call from multiple threads?**
A: Yes. Request-level state is local to each request, and preset clients are stateless. Set `DefaultProxy` / `TimeoutMilliseconds` once at startup, and do not mutate headers passed to an in-flight request.

**Q: The request returns 403, what should I try?**
A: Check that headers match the selected browser, try another `BrowserProfile`, and update the ClientHello constants under `Tls/` if the target's fingerprint rules have changed.

## Changelog

### 1.0.2
- **Docs**: Expanded English and Chinese README with rationale, use cases, core API tables, configuration, FAQ, and changelog.

### 1.0.1
- **Fix**: Language switch links in README use absolute GitHub URLs so they work on NuGet.
- **Docs**: Updated `RepositoryUrl` to the actual GitHub repository.

### 1.0.0
- Initial release: Firefox 146 / Chrome 120 / Safari 16 / Curl profiles, `BrowserHttpClient`, `HttpResponse.Cookie`, HTTP/2, HPACK/Huffman, gzip/deflate/br decompression, redirects, cookies, HTTP/HTTPS/SOCKS5 proxies.

## License

[MIT](LICENSE)
