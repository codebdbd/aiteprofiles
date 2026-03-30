namespace AiteProfiles.Services;

public sealed class MessageService : IMessageService
{
    public string GetWelcomeMessage()
    {
        return "Application initialized.";
    }
}

