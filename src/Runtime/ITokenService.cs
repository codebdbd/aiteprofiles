namespace AiteProfiles.Runtime;

public interface ITokenService
{
    string LoadOrCreateApiToken(string appDataDir, string tokenFilePath, string targetName, string appName);
    string? ReadToken(string targetName);
}
