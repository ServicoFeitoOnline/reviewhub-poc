using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using ReviewHub.Data;
using ReviewHub.Integrations;

namespace ReviewHub.Delivery;

public sealed class Mailer(IConfiguration configuration)
{
    private const int SubmissionPort = 587;
    private const int ImplicitTlsPort = 465;

    public static bool Configured(IConfiguration config) =>
        !string.IsNullOrWhiteSpace(config["Smtp:Host"]) &&
        !string.IsNullOrWhiteSpace(config["Smtp:From"]) &&
        (string.IsNullOrEmpty(config["Smtp:Username"]) || !string.IsNullOrEmpty(config["Smtp:Password"]));

    public async Task<DeliveryState> Send(DeliveryJob job, CancellationToken token)
    {
        if (!Configured(configuration)) throw new ProviderException("Configure o servidor SMTP e o remetente.");

        using MimeMessage message = new();
        message.From.Add(MailboxAddress.Parse(configuration["Smtp:From"]!));
        message.To.Add(MailboxAddress.Parse(job.Recipient!));
        message.Subject = $"ReviewHub · Aviso ignorado no PR #{job.ReviewId}";
        message.MessageId = $"reviewhub-{job.Id}-{job.Sha}@{message.From.Mailboxes.First().Domain}";
        message.Body = new TextPart("plain") { Text = job.Body ?? throw new InvalidOperationException() };

        using SmtpClient client = new();
        int port = configuration.GetValue("Smtp:Port", SubmissionPort);
        SecureSocketOptions security = port == ImplicitTlsPort ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        await client.ConnectAsync(configuration["Smtp:Host"]!, port, security, token);
        if (!string.IsNullOrWhiteSpace(configuration["Smtp:Username"]))
            await client.AuthenticateAsync(configuration["Smtp:Username"]!, configuration["Smtp:Password"]!, token);
        await client.SendAsync(new SendRequest(message), token);
        return DeliveryState.Delivered;
    }
}
