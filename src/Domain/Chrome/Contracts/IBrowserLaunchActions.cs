namespace AiteProfiles.Domain.Chrome.Contracts;

public interface IBrowserLaunchActions : IApiBrowserActions
{
    void OpenProfilePicker();
    void OpenGmail(string folder);
    void OpenGoogleDrive(string folder);
    void OpenGemini(string folder);
    void OpenGoogleAccountSettings(string folder);
    void OpenFolder(string path);
}
