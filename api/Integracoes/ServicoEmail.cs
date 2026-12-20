using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using ReviewHub.Dominio;
using ReviewHub.Servicos.Interfaces;

namespace ReviewHub.Integracoes;

public sealed class ServicoEmail(IConfiguration configuracao) : IServicoEmail
{
    private const int PortaPadrao = 587;
    private const int PortaTlsImplicito = 465;

    public bool Configurado =>
        !string.IsNullOrWhiteSpace(configuracao["Smtp:Host"]) &&
        !string.IsNullOrWhiteSpace(configuracao["Smtp:From"]) &&
        (string.IsNullOrEmpty(configuracao["Smtp:Username"]) || !string.IsNullOrEmpty(configuracao["Smtp:Password"]));

    public async Task<EstadoEntrega> EnviarAsync(Entrega entrega, CancellationToken token)
    {
        if (!Configurado) throw new IntegracaoException("Configure o servidor SMTP e o remetente.");

        using MimeMessage mensagem = new();
        mensagem.From.Add(MailboxAddress.Parse(configuracao["Smtp:From"]!));
        mensagem.To.Add(MailboxAddress.Parse(entrega.Destinatario!));
        mensagem.Subject = $"ReviewHub · Aviso ignorado no PR #{entrega.RevisaoId}";
        mensagem.MessageId = $"reviewhub-{entrega.Id}-{entrega.Sha}@{mensagem.From.Mailboxes.First().Domain}";
        mensagem.Body = new TextPart("plain") { Text = entrega.Mensagem ?? throw new InvalidOperationException() };

        using SmtpClient cliente = new();
        int porta = configuracao.GetValue("Smtp:Port", PortaPadrao);
        SecureSocketOptions seguranca = porta == PortaTlsImplicito
            ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        await cliente.ConnectAsync(configuracao["Smtp:Host"]!, porta, seguranca, token);
        if (!string.IsNullOrWhiteSpace(configuracao["Smtp:Username"]))
            await cliente.AuthenticateAsync(configuracao["Smtp:Username"]!, configuracao["Smtp:Password"]!, token);
        await cliente.SendAsync(new SendRequest(mensagem), token);
        return EstadoEntrega.Concluida;
    }
}
