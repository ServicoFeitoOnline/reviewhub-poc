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

    public bool Configurado
    {
        get
        {
            bool temServidor = !string.IsNullOrWhiteSpace(configuracao["Smtp:Host"]);
            bool temRemetente = !string.IsNullOrWhiteSpace(configuracao["Smtp:From"]);
            bool temUsuario = !string.IsNullOrEmpty(configuracao["Smtp:Username"]);
            bool temSenha = !string.IsNullOrEmpty(configuracao["Smtp:Password"]);

            return temServidor && temRemetente && (!temUsuario || temSenha);
        }
    }

    public async Task TestarConexaoAsync(CancellationToken token)
    {
        ValidarRemetente();

        using SmtpClient cliente = new();
        await ConectarAsync(cliente, token);
        await cliente.DisconnectAsync(true, token);
    }

    public async Task<EstadoEntrega> EnviarAsync(Entrega entrega, CancellationToken token)
    {
        using MimeMessage mensagem = new();
        mensagem.From.Add(ValidarRemetente());
        mensagem.To.Add(MailboxAddress.Parse(entrega.Destinatario!));
        mensagem.Subject = $"ReviewHub · Aviso ignorado no PR #{entrega.IdExterno ?? entrega.RevisaoId}";
        mensagem.MessageId = $"reviewhub-{entrega.Id}-{entrega.Sha}@{mensagem.From.Mailboxes.First().Domain}";
        mensagem.Body = new TextPart("plain") { Text = entrega.Mensagem ?? throw new InvalidOperationException() };

        using SmtpClient cliente = new();
        await ConectarAsync(cliente, token);
        await cliente.SendAsync(new SendRequest(mensagem), token);
        return EstadoEntrega.Concluida;
    }

    private MailboxAddress ValidarRemetente()
    {
        if (!Configurado)
        {
            throw new IntegracaoException("Configure o servidor SMTP e o remetente.");
        }

        return MailboxAddress.Parse(configuracao["Smtp:From"]!);
    }

    private async Task ConectarAsync(SmtpClient cliente, CancellationToken token)
    {
        int porta = configuracao.GetValue("Smtp:Port", PortaPadrao);
        SecureSocketOptions seguranca = porta == PortaTlsImplicito
            ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTls;

        await cliente.ConnectAsync(configuracao["Smtp:Host"]!, porta, seguranca, token);

        string? usuario = configuracao["Smtp:Username"];
        if (!string.IsNullOrWhiteSpace(usuario))
        {
            await cliente.AuthenticateAsync(usuario, configuracao["Smtp:Password"]!, token);
        }
    }
}
