using System.Collections.Generic;

namespace AiteProfiles.Domain.Chrome.Contracts;

public interface IBrowserLaunchActions : IApiBrowserActions
{
    void OpenUrlsInProfile(string folder, IReadOnlyList<string> urls);
    void OpenProfilePicker();
    void OpenGmail(string folder);
    void OpenGoogleDrive(string folder);
    void OpenGemini(string folder);
    void OpenGoogleAccountSettings(string folder);
    void OpenFolder(string path);
}
