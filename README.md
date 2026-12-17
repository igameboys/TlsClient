# TlsClient

[![NuGet](https://img.shields.io/nuget/v/TlsClient.svg)](https://www.nuget.org/packages/TlsClient)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Target Frameworks](https://img.shields.io/badge/.NET-net472%20%7C%20netstandard2.0%20%7C%20net8.0-blue.svg)](https://dotnet.microsoft.com)

English | [简体中文](https://github.com/igameboys/TlsClient/blob/master/README.zh-CN.md)

A pure C# HTTPS client library with no dependency on `curl.exe`, local proxy programs, or native DLLs. It uses BouncyCastle for TLS handshakes and includes a minimal HTTP/2 client, providing browser-like TLS / HTTP2 fingerprints for Firefox, Chrome, Safari, and Curl. It is suitable for HTTPS scraping scenarios that need consistent browser fingerprints.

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
- **Browser-specific header adaptation**: automatically prepares headers according to the selected browser profile. See the “Header Handling” section for details.

## Supported Frameworks

- `net472` (.NET Framework 4.7.2 and later)
- `netstandard2.0`
- `net8.0`

## Installation

```bash
dotnet add package TlsClient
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

## API Behavior

| Method | Return Type | Error / Failure Behavior |
| --- | --- | --- |
| `BrowserHttpClient.GetContent` | `string` | Returns `""` on network/proxy errors; for non-2xx returns the response body and logs the status |
| `BrowserHttpClient.GetResponse` | `HttpResponse` | Returns `null` on network/proxy errors; non-2xx still returns a response; merged cookies are in `Response.Cookie` |
| `BrowserHttpClient.GetContentAsync` / `GetResponseAsync` | `Task<string>` / `Task<HttpResponse>` | Same as above, executed on the thread pool |
| `TlsHttpClient.GetResponse` | `HttpResponse` | HTTPS only; network/TLS exceptions are thrown; non-2xx does not throw |
| `TlsHttpClient.GetString` | `string` | Throws `HttpRequestException` for non-2xx responses |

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
dotnet nuget push ./artifacts/TlsClient.1.0.1.nupkg \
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

## Notes

- Only `https://` URLs are supported; HTTP URLs throw `NotSupportedException`.
- Four profiles are implemented: `BrowserProfile.Curl`, `Firefox`, `Chrome`, and `Safari`.
- The Chrome fingerprint omits the `compress_certificate` extension for compatibility with BouncyCastle 2.7; the rest of the TLS/HTTP2 fingerprint matches Chrome 120.
- Certificate validation accepts all certificates (convenient for scraping public odds/scores data). For sensitive scenarios, implement strict validation in `AcceptAllAuthentication`.
- Site fingerprint rules may change at any time. If a target returns 403, try switching `BrowserProfile` or updating the ClientHello constants under `Tls/`.
- Keep request headers consistent with the selected browser fingerprint when using `BrowserHttpClient`; avoid mixing headers from different browsers.

## License

[MIT](LICENSE)
