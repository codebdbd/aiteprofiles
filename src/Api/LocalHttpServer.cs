using Microsoft.Extensions.Logging;
using AiteProfiles.Core.Configuration;
using AiteProfiles.Runtime;
using System;
using System.Collections.Generic;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AiteProfiles.Api;

public sealed class LocalHttpServer(
    ProfilesApiService apiService,
    ITokenService tokenService,
    ILogger<LocalHttpServer> logger) : IDisposable
{
    private const int MaxBodyBytes = 64 * 1024;
    private const int MaxConcurrentRequests = 16;

    private readonly SemaphoreSlim _requestThrottle = new(MaxConcurrentRequests, MaxConcurrentRequests);
    private HttpListener? _listener;
    private Task? _serverTask;
    private CancellationTokenSource? _cts;
    private int? _port;
    private string? _cachedToken;
    private DateTimeOffset _tokenCachedAt = DateTimeOffset.MinValue;
    private static readonly TimeSpan TokenCacheTtl = TimeSpan.FromMinutes(5);

    public int? Port => _port;

    private string GetToken()
    {
        if (_cachedToken is not null && (DateTimeOffset.UtcNow - _tokenCachedAt) < TokenCacheTtl)
        {
            return _cachedToken;
        }

        _cachedToken = tokenService.LoadOrCreateApiToken(
            appDataDir: AppConfig.AppDataDir,
            tokenFilePath: AppConfig.TokenFile,
            targetName: AppConfig.TokenCredName,
            appName: AppConfig.AppName);
        _tokenCachedAt = DateTimeOffset.UtcNow;
        return _cachedToken;
    }

    private static HashSet<string> GetAllowedOrigins() =>
        new(AppConfig.HttpAllowedOrigins, StringComparer.OrdinalIgnoreCase);

    public bool Start(int? port = null)
    {
        if (_listener is not null)
        {
            logger.LogWarning("HTTP server is already running on port {Port}", _port);
            return false;
        }

        var actualPort = port ?? AppConfig.HttpPort;
        var listener = new HttpListener();
        listener.Prefixes.Add($"http://127.0.0.1:{actualPort}/");

        try
        {
            listener.Start();
        }
        catch (HttpListenerException ex)
        {
            logger.LogError(ex, "HTTP server failed to start on port {Port}", actualPort);
            return false;
        }

        _listener = listener;
        _port = actualPort;
        _cts = new CancellationTokenSource();
        _serverTask = Task.Run(() => RunServerLoop(listener, _cts.Token));
        logger.LogInformation("HTTP server started on http://127.0.0.1:{Port}", _port);
        return true;
    }

    public void Stop()
    {
        var listener = _listener;
        var task = _serverTask;
        var cts = _cts;

        _listener = null;
        _serverTask = null;
        _cts = null;
        _port = null;

        if (listener is null)
        {
            return;
        }

        try
        {
            cts?.Cancel();
            listener.Stop();
            listener.Close();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Listener stop failed: {ex.GetType().Name}");
        }

        if (task is not null)
        {
            _ = task.ContinueWith(
                continuation =>
                {
                    if (continuation.IsFaulted)
                {
                    logger.LogDebug(continuation.Exception, "HTTP server loop finished with error while stopping.");
                }
                },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }
    }

    private async Task RunServerLoop(HttpListener listener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested && listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await listener.GetContextAsync().ConfigureAwait(false);
            }
            catch (HttpListenerException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }

            _ = ProcessContextAsync(context, cancellationToken);
        }
    }

    private async Task ProcessContextAsync(HttpListenerContext context, CancellationToken cancellationToken)
    {
        try
        {
            await _requestThrottle.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                context.Response.StatusCode = (int)HttpStatusCode.ServiceUnavailable;
                context.Response.OutputStream.Close();
            }
            catch
            {
                // ignore during shutdown
            }

            return;
        }

        try
        {
            await HandleContextAsync(context).ConfigureAwait(false);
        }
        finally
        {
            _requestThrottle.Release();
        }
    }

    private async Task HandleContextAsync(HttpListenerContext context)
    {
        try
        {
            var request = context.Request;
            var response = context.Response;

            var remoteIp = request.RemoteEndPoint?.Address.ToString();
            if (remoteIp is null || remoteIp is not ("127.0.0.1" or "::1"))
            {
                WriteJson(response, request, (int)HttpStatusCode.Forbidden, ApiResult.Error("Forbidden"));
                return;
            }

            if (HttpMethods.Options.Equals(request.HttpMethod, StringComparison.OrdinalIgnoreCase))
            {
                WriteOptionsResponse(request, response);
                return;
            }

            if (HttpMethods.Get.Equals(request.HttpMethod, StringComparison.OrdinalIgnoreCase))
            {
                HandleGet(request, response);
                return;
            }

            if (HttpMethods.Post.Equals(request.HttpMethod, StringComparison.OrdinalIgnoreCase))
            {
                await HandlePost(request, response).ConfigureAwait(false);
                return;
            }

            WriteJson(response, request, (int)HttpStatusCode.NotFound, ApiResult.Error("Not found"));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled HTTP handler exception");
            try
            {
                WriteJson(context.Response, context.Request, (int)HttpStatusCode.InternalServerError, ApiResult.Error("Internal error"));
            }
            catch (Exception writeEx)
            {
                System.Diagnostics.Debug.WriteLine($"Response write failed: {writeEx.GetType().Name}");
            }
        }
        finally
        {
            try
            {
                context.Response.OutputStream.Close();
            }
            catch (Exception closeEx)
            {
                System.Diagnostics.Debug.WriteLine($"Stream close failed: {closeEx.GetType().Name}");
            }
        }
    }

    private void HandleGet(HttpListenerRequest request, HttpListenerResponse response)
    {
        if (request.Url?.AbsolutePath == "/health")
        {
            if (!CheckToken(request))
            {
                WriteJson(response, request, (int)HttpStatusCode.Unauthorized, ApiResult.Error("Unauthorized"));
                return;
            }
            WriteJson(response, request, (int)HttpStatusCode.OK, new Dictionary<string, object?> { ["status"] = "ok" });
            return;
        }

        if (request.Url?.AbsolutePath == "/profiles")
        {
            if (!CheckToken(request))
            {
                WriteJson(response, request, (int)HttpStatusCode.Unauthorized, ApiResult.Error("Unauthorized"));
                return;
            }

            try
            {
                WriteJson(response, request, (int)HttpStatusCode.OK, apiService.GetProfilesList());
            }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "Failed to get profiles list");
                WriteJson(response, request, (int)HttpStatusCode.InternalServerError, ApiResult.Error("Internal error"));
            }

            return;
        }

        WriteJson(response, request, (int)HttpStatusCode.NotFound, ApiResult.Error("Not found"));
    }

    private async Task HandlePost(HttpListenerRequest request, HttpListenerResponse response)
    {
        if (!CheckToken(request))
        {
            WriteJson(response, request, (int)HttpStatusCode.Unauthorized, ApiResult.Error("Unauthorized"));
            return;
        }

        Dictionary<string, object?> payload;
        try
        {
            payload = await ReadJsonBodyAsync(request).ConfigureAwait(false);
        }
        catch (JsonException ex)
        {
            logger.LogDebug(ex, "Invalid JSON payload");
            WriteJson(response, request, (int)HttpStatusCode.BadRequest, ApiResult.Error("Invalid JSON payload"));
            return;
        }
        catch (ArgumentException ex)
        {
            if (string.Equals(ex.Message, "Invalid payload", StringComparison.Ordinal))
            {
                WriteJson(response, request, (int)HttpStatusCode.BadRequest, ApiResult.InvalidPayload());
            }
            else
            {
                WriteJson(response, request, (int)HttpStatusCode.BadRequest, ApiResult.Error("Internal error"));
            }
            return;
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Failed to parse request JSON");
            WriteJson(response, request, (int)HttpStatusCode.BadRequest, ApiResult.Error("Invalid JSON payload"));
            return;
        }

        Dictionary<string, object?> result;
        try
        {
            var path = request.Url?.AbsolutePath;
            if (path == "/open_profile")
            {
                result = apiService.OpenProfileByData(payload);
            }
            else if (path == "/compose_email")
            {
                result = apiService.ComposeEmailByData(payload);
            }
            else
            {
                WriteJson(response, request, (int)HttpStatusCode.NotFound, ApiResult.Error("Not found"));
                return;
            }
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Failed to process POST request");
            WriteJson(response, request, (int)HttpStatusCode.InternalServerError, ApiResult.Error("Internal error"));
            return;
        }

        var status = result.TryGetValue("status", out var rawStatus) ? rawStatus?.ToString() : null;
        var code = status switch
        {
            "ok" => (int)HttpStatusCode.OK,
            "not_found" => (int)HttpStatusCode.NotFound,
            "invalid" => (int)HttpStatusCode.BadRequest,
            _ => (int)HttpStatusCode.InternalServerError,
        };

        WriteJson(response, request, code, result);
    }

    private static async Task<Dictionary<string, object?>> ReadJsonBodyAsync(HttpListenerRequest request)
    {
        if (!long.TryParse(request.Headers["Content-Length"] ?? "0", out var contentLength))
        {
            throw new ArgumentException("Invalid Content-Length");
        }

        if (contentLength <= 0)
        {
            throw new ArgumentException("Empty body");
        }

        if (contentLength > MaxBodyBytes)
        {
            throw new ArgumentException($"Request body too large (max {MaxBodyBytes} bytes)");
        }

        var result = await JsonSerializer.DeserializeAsync<Dictionary<string, object?>>(request.InputStream).ConfigureAwait(false);
        return result ?? throw new ArgumentException("Invalid payload");
    }

    private bool CheckToken(HttpListenerRequest request)
    {
        var header = request.Headers["X-Token"] ?? string.Empty;
        var token = GetToken();
        
        var headerBytes = Encoding.UTF8.GetBytes(header);
        var tokenBytes = Encoding.UTF8.GetBytes(token);
        
        if (headerBytes.Length != tokenBytes.Length)
        {
            return false;
        }
        
        return CryptographicOperations.FixedTimeEquals(headerBytes, tokenBytes);
    }

    private static void WriteOptionsResponse(HttpListenerRequest request, HttpListenerResponse response)
    {
        response.StatusCode = (int)HttpStatusCode.NoContent;
        response.Headers["Access-Control-Allow-Origin"] = ResolveOrigin(request);
        response.Headers["Access-Control-Allow-Methods"] = "GET, POST, OPTIONS";
        response.Headers["Access-Control-Allow-Headers"] = "Content-Type, X-Token";
    }

    private static void WriteJson(HttpListenerResponse response, HttpListenerRequest request, int statusCode, object payload)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(payload);
        response.StatusCode = statusCode;
        response.ContentType = "application/json; charset=utf-8";
        response.ContentLength64 = body.Length;
        response.Headers["Access-Control-Allow-Origin"] = ResolveOrigin(request);
        response.Headers["X-Content-Type-Options"] = "nosniff";
        response.Headers["X-Frame-Options"] = "DENY";
        response.OutputStream.Write(body, 0, body.Length);
    }

    private static string ResolveOrigin(HttpListenerRequest request)
    {
        var origin = request.Headers["Origin"] ?? string.Empty;
        return GetAllowedOrigins().Contains(origin) ? origin : "http://127.0.0.1";
    }

    private static class HttpMethods
    {
        public const string Get = "GET";
        public const string Post = "POST";
        public const string Options = "OPTIONS";
    }

    public void Dispose()
    {
        Stop();
        _requestThrottle.Dispose();
        _cts?.Dispose();
    }
}
