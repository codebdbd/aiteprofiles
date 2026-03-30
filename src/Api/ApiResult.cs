using System.Collections.Generic;

namespace AiteProfiles.Api;

public static class ApiResult
{
    public static Dictionary<string, object?> OkWithFolder(string folder)
    {
        return new Dictionary<string, object?>
        {
            ["status"] = "ok",
            ["folder"] = folder,
        };
    }

    public static Dictionary<string, object?> InvalidPayload()
    {
        return new Dictionary<string, object?>
        {
            ["status"] = "invalid",
            ["message"] = "Invalid payload",
        };
    }

    public static Dictionary<string, object?> NotFound(string message)
    {
        return new Dictionary<string, object?>
        {
            ["status"] = "not_found",
            ["message"] = message,
        };
    }

    public static Dictionary<string, object?> Error(string message)
    {
        return new Dictionary<string, object?>
        {
            ["status"] = "error",
            ["message"] = message,
        };
    }
}
