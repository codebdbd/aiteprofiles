using AiteProfiles.Domain.Chrome.Contracts;
using AiteProfiles.Domain.Profiles;
using AiteProfiles.Runtime;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace AiteProfiles.Api;

public static class ApiTransportValidationHooks
{
    public static async Task ValidateTransportContractAsync()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"aiteprofiles-api-transport-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        const int testPort = 39282;
        const string token = "test-token";
        LocalHttpServer? server = null;

        try
        {
            var store = new ProfilesStore(new FakeScanner(), NullLogger<ProfilesStore>.Instance, tempDir);
            store.Refresh(includeStats: true);

            var service = new ProfilesApiService(store, new FakeBrowserActions());
            var tokenService = new FakeTokenService(token);
            server = new LocalHttpServer(service, tokenService, NullLogger<LocalHttpServer>.Instance);

            if (!server.Start(testPort))
            {
                throw new InvalidOperationException("Transport start failed.");
            }

            using var client = new HttpClient();
            var healthRequest = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{testPort}/health");
            healthRequest.Headers.Add("X-Token", token);
            var health = await client.SendAsync(healthRequest).ConfigureAwait(false);
            EnsureStatusCode(health.StatusCode, HttpStatusCode.OK, "/health");

            var unauthorized = await client.GetAsync($"http://127.0.0.1:{testPort}/profiles").ConfigureAwait(false);
            EnsureStatusCode(unauthorized.StatusCode, HttpStatusCode.Unauthorized, "/profiles unauthorized");

            var authorizedRequest = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{testPort}/profiles");
            authorizedRequest.Headers.Add("X-Token", token);
            var authorized = await client.SendAsync(authorizedRequest).ConfigureAwait(false);
            EnsureStatusCode(authorized.StatusCode, HttpStatusCode.OK, "/profiles authorized");

            var invalidPayload = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{testPort}/open_profile");
            invalidPayload.Headers.Add("X-Token", token);
            invalidPayload.Content = new StringContent("\"not-an-object\"", Encoding.UTF8, "application/json");
            var invalidResponse = await client.SendAsync(invalidPayload).ConfigureAwait(false);
            EnsureStatusCode(invalidResponse.StatusCode, HttpStatusCode.BadRequest, "/open_profile invalid payload");
        }
        finally
        {
            server?.Stop();
            try
            {
                Directory.Delete(tempDir, recursive: true);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Cleanup failed: {ex.GetType().Name}");
            }
        }
    }

    private static void EnsureStatusCode(HttpStatusCode actual, HttpStatusCode expected, string operation)
    {
        if (actual != expected)
        {
            throw new InvalidOperationException($"Unexpected status for {operation}. Expected {(int)expected}, got {(int)actual}.");
        }
    }

    private sealed class FakeTokenService(string token) : ITokenService
    {
        public string LoadOrCreateApiToken(string appDataDir, string tokenFilePath, string targetName, string appName) => token;
        public string? ReadToken(string targetName) => token;
    }

    private sealed class FakeScanner : IProfileScanner
    {
        public IReadOnlyList<Domain.Chrome.ProfileScanRow> ScanProfiles(
            IReadOnlyDictionary<string, Domain.Chrome.CacheProfileEntry>? cache = null,
            bool includeStats = true,
            System.Threading.CancellationToken cancellationToken = default)
        {
            _ = cache;
            _ = includeStats;
            _ = cancellationToken;
            return
            [
                new Domain.Chrome.ProfileScanRow
                {
                    Folder = "Default",
                    Name = "Default",
                    Email = "default@example.com",
                    LastTs = 1700000000,
                    Path = @"C:\\Chrome\\User Data\\Default",
                }
            ];
        }
    }

    private sealed class FakeBrowserActions : IApiBrowserActions
    {
        public void OpenProfileInChrome(string folder) => _ = folder;
        public void OpenProfileInIncognito(string folder) => _ = folder;
        public void OpenGmailCompose(string folder) => _ = folder;
    }
}
