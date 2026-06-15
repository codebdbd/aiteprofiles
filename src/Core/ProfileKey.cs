namespace AiteProfiles.Core;

public static class ProfileKey
{
    public static string Build(string folder, string path) => $"{folder}::{path}";
}
