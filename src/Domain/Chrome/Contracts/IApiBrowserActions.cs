namespace AiteProfiles.Domain.Chrome.Contracts;

public interface IApiBrowserActions
{
    void OpenProfileInChrome(string folder);
    void OpenProfileInIncognito(string folder);
    void OpenGmailCompose(string folder);
}
