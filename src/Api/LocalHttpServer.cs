using Microsoft.Extensions.Logging;
using AiteProfiles.Core.Configuration;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace AiteProfiles.Api;

public sealed class LocalHttpServer
{
    private const int MaxBodyBytes = 64 * 1024;
    private const int MaxConcurrentRequests = 16;

    private readonly ProfilesApiService _apiService;
    private readonly ILogger<LocalHttpServer> _logger;
    private readonly string _token;
    private readonly HashSet<string> _allowedOrigins;
    private readonly SemaphoreSlim _requestThrottle = new(MaxConcurrentRequests, MaxConcurrentRequests);
    private HttpListener? _listener;
    private Task? _serverTask;
    private CancellationTokenSource? _cts;
    private int? _port;

    public LocalHttpServer(
        ProfilesApiService apiService,
        string token,
        ILogger<LocalHttpServer> logger,
        IEnumerable<string>? allowedOrigins = null)
    {
        _apiService = apiService;
        _token = token;
        _logger = logger;
        _allowedOrigins = allowedOrigins is null
            ? new HashSet<string>(AppConfig.HttpAllowedOrigins, StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(allowedOrigins, StringComparer.OrdinalIgnoreCase);
    }

    public int? Port => _port;

    public bool Start(int port = AppConfig.HttpPort)
    {
        if (_listener is not null)
        {
            _logger.LogWarning("HTTP server is already running on port {Port}", _port);
            return false;
        }

        var listener = new HttpListener();
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");

        try
        {
            listener.Start();
        }
        catch (HttpListenerException ex)
        {
            _logger.LogError(ex, "HTTP server failed to start on port {Port}", port);
            return false;
        }

        _listener = listener;
        _port = port;
        _cts = new CancellationTokenSource();
        _serverTask = Task.Run(() => RunServerLoop(listener, _cts.Token));
        _logger.LogInformation("HTTP server started on http://127.0.0.1:{Port}", _port);
        return true;
    }

    public void Stop(TimeSpan? timeout = null)
    {
        _ = timeout;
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
                        _logger.LogDebug(continuation.Exception, "HTTP server loop finished with error while stopping.");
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
            HandleContext(context);
        }
        finally
        {
            _requestThrottle.Release();
        }
    }

    private void HandleContext(HttpListenerContext context)
    {
        try
        {
            var request = context.Request;
            var response = context.Response;

            var remoteIp = request.RemoteEndPoint?.Address.ToString();
            if (remoteIp is not ("127.0.0.1" or "::1"))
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
                HandlePost(request, response);
                return;
            }

            WriteJson(response, request, (int)HttpStatusCode.NotFound, ApiResult.Error("Not found"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled HTTP handler exception");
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
                WriteJson(response, request, (int)HttpStatusCode.OK, _apiService.GetProfilesList());
            }
            catch (Exception)
            {
                WriteJson(response, request, (int)HttpStatusCode.InternalServerError, ApiResult.Error("Internal error"));
            }

            return;
        }

        WriteJson(response, request, (int)HttpStatusCode.NotFound, ApiResult.Error("Not found"));
    }

    private void HandlePost(HttpListenerRequest request, HttpListenerResponse response)
    {
        if (!CheckToken(request))
        {
            WriteJson(response, request, (int)HttpStatusCode.Unauthorized, ApiResult.Error("Unauthorized"));
            return;
        }

        Dictionary<string, object?> payload;
        try
        {
            payload = ReadJsonBody(request);
        }
        catch (JsonException ex)
        {
            _logger.LogDebug(ex, "Invalid JSON payload");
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
            _logger.LogDebug(ex, "Failed to parse request JSON");
            WriteJson(response, request, (int)HttpStatusCode.BadRequest, ApiResult.Error("Invalid JSON payload"));
            return;
        }

        Dictionary<string, object?> result;
        try
        {
            var path = request.Url?.AbsolutePath;
            if (path == "/open_profile")
            {
                result = _apiService.OpenProfileByData(payload);
            }
            else if (path == "/compose_email")
            {
                result = _apiService.ComposeEmailByData(payload);
            }
            else
            {
                WriteJson(response, request, (int)HttpStatusCode.NotFound, ApiResult.Error("Not found"));
                return;
            }
        }
        catch (Exception)
        {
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

    private Dictionary<string, object?> ReadJsonBody(HttpListenerRequest request)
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

        var bytes = ReadExactBytes(request.InputStream, contentLength);
        var body = Encoding.UTF8.GetString(bytes);
        using var json = JsonDocument.Parse(body);
        if (json.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("Invalid payload");
        }

        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var prop in json.RootElement.EnumerateObject())
        {
            result[prop.Name] = ConvertJsonElement(prop.Value);
        }

        return result;
    }

    private static byte[] ReadExactBytes(Stream input, long contentLength)
    {
        var length = checked((int)contentLength);
        var buffer = new byte[length];
        var offset = 0;
        while (offset < length)
        {
            var read = input.Read(buffer, offset, length - offset);
            if (read <= 0)
            {
                throw new ArgumentException("Empty body");
            }

            offset += read;
        }

        return buffer;
    }

    private static object? ConvertJsonElement(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.TryGetInt64(out var i) ? i : element.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            _ => element.ToString(),
        };
    }

    private bool CheckToken(HttpListenerRequest request)
    {
        var header = request.Headers["X-Token"] ?? string.Empty;
        return string.Equals(header, _token, StringComparison.Ordinal);
    }

    private void WriteOptionsResponse(HttpListenerRequest request, HttpListenerResponse response)
    {
        response.StatusCode = (int)HttpStatusCode.NoContent;
        response.Headers["Access-Control-Allow-Origin"] = ResolveOrigin(request);
        response.Headers["Access-Control-Allow-Methods"] = "GET, POST, OPTIONS";
        response.Headers["Access-Control-Allow-Headers"] = "Content-Type, X-Token";
    }

    private void WriteJson(HttpListenerResponse response, HttpListenerRequest request, int statusCode, object payload)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(payload);
        response.StatusCode = statusCode;
        response.ContentType = "application/json; charset=utf-8";
        response.ContentLength64 = body.Length;
        response.Headers["Access-Control-Allow-Origin"] = ResolveOrigin(request);
        response.OutputStream.Write(body, 0, body.Length);
    }

    private string ResolveOrigin(HttpListenerRequest request)
    {
        var origin = request.Headers["Origin"] ?? string.Empty;
        return _allowedOrigins.Contains(origin) ? origin : "http://127.0.0.1";
    }

    private static class HttpMethods
    {
        public const string Get = "GET";
        public const string Post = "POST";
        public const string Options = "OPTIONS";
    }
}
