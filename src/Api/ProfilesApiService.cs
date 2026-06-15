using AiteProfiles.Domain.Chrome.Contracts;
using AiteProfiles.Domain.Profiles;
using System;
using System.Collections.Generic;

namespace AiteProfiles.Api;

public sealed class ProfilesApiService
{
    private readonly ProfilesStore _store;
    private readonly IApiBrowserActions _chrome;

    public ProfilesApiService(ProfilesStore store, IApiBrowserActions chrome)
    {
        _store = store;
        _chrome = chrome;
    }

    public IReadOnlyList<Dictionary<string, object?>> GetProfilesList()
    {
        return _store.ProfilesForApi();
    }

    public Dictionary<string, object?> OpenProfileByData(object? data)
    {
        var payload = ValidatePayload(data);
        if (payload is null)
        {
            return ApiResult.InvalidPayload();
        }

        var target = ResolveFolder(payload);
        var incognito = ParseIncognito(payload.TryGetValue("incognito", out var rawIncognito) ? rawIncognito : null);
        if (string.IsNullOrWhiteSpace(target))
        {
            return ApiResult.NotFound("Profile not found");
        }

        try
        {
            if (incognito)
            {
                _chrome.OpenProfileInIncognito(target);
            }
            else
            {
                _chrome.OpenProfileInChrome(target);
            }

            return ApiResult.OkWithFolder(target);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"OpenProfile failed: {ex.Message}");
            return ApiResult.Error("Internal error");
        }
    }

    public Dictionary<string, object?> ComposeEmailByData(object? data)
    {
        var payload = ValidatePayload(data);
        if (payload is null)
        {
            return ApiResult.InvalidPayload();
        }

        var target = ResolveFolder(payload);
        if (string.IsNullOrWhiteSpace(target))
        {
            return ApiResult.NotFound("Profile not found");
        }

        try
        {
            _chrome.OpenGmailCompose(target);
            return ApiResult.OkWithFolder(target);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"ComposeEmail failed: {ex.Message}");
            return ApiResult.Error("Internal error");
        }
    }

    private string? ResolveFolder(IReadOnlyDictionary<string, object?> data)
    {
        var folder = ToStringValue(data.TryGetValue("folder", out var rawFolder) ? rawFolder : null).Trim();
        var name = ToStringValue(data.TryGetValue("name", out var rawName) ? rawName : null).Trim();
        var email = ToStringValue(data.TryGetValue("email", out var rawEmail) ? rawEmail : null).Trim();

        var profile = _store.FindProfile(folder, name, email);
        return profile?.Folder;
    }

    private static IReadOnlyDictionary<string, object?>? ValidatePayload(object? data)
    {
        return data as IReadOnlyDictionary<string, object?>;
    }

    private static bool ParseIncognito(object? value)
    {
        if (value is bool boolean)
        {
            return boolean;
        }

        if (value is string text)
        {
            var normalized = text.Trim().ToLowerInvariant();
            return normalized is "1" or "true" or "yes" or "on";
        }

        return false;
    }

    private static string ToStringValue(object? value)
    {
        return value?.ToString() ?? string.Empty;
    }
}
