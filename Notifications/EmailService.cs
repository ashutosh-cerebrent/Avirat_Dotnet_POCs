namespace AgentHub.Notifications;

public interface IEmailService
{
    Task<bool> SendEmailAsync(EmailMessageDto message);
}

public class EmailService : IEmailService
{
    public Task<bool> SendEmailAsync(EmailMessageDto message)
    {
        return Task.FromResult(true);
    }
}
