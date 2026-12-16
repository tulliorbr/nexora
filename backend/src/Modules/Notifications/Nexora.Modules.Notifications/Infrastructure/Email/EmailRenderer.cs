using System.Globalization;
using System.Net;
using Nexora.Modules.Notifications.Contracts;

namespace Nexora.Modules.Notifications.Infrastructure.Email;

/// <summary>pt-BR templates (plain text + minimal accessible HTML). User-provided values are HTML-encoded.</summary>
internal static class EmailRenderer
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly TimeZoneInfo BrasiliaTime = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public static EmailMessage Render(EmailTemplate email, string publicBaseUrl)
    {
        ArgumentNullException.ThrowIfNull(email);
        var baseUrl = publicBaseUrl.TrimEnd('/');
        return email switch
        {
            VerifyEmailEmail e => Build(e, "verify-email", "Confirme seu e-mail no Nexora",
                ["Recebemos seu cadastro no Nexora. Para ativar sua conta, confirme seu e-mail pelo link abaixo (válido por 24 horas)."],
                ("Confirmar e-mail", $"{baseUrl}/verify-email#token={e.Token}"),
                "Se você não criou uma conta, ignore esta mensagem."),
            SignupAttemptEmail e => Build(e, "signup-attempt", "Tentativa de cadastro com seu e-mail",
                ["Alguém tentou criar uma conta no Nexora com este e-mail, mas você já possui uma conta.",
                 $"Se foi você, entre em {baseUrl}/login. Se esqueceu a senha, recupere-a em {baseUrl}/forgot-password."],
                null,
                "Se não foi você, nenhuma ação é necessária: sua conta não foi alterada."),
            PasswordResetEmail e => Build(e, "password-reset", "Redefinição de senha do Nexora",
                ["Recebemos um pedido para redefinir sua senha. Use o link abaixo (válido por 30 minutos)."],
                ("Redefinir senha", $"{baseUrl}/reset-password#token={e.Token}"),
                "Se você não pediu a redefinição, ignore esta mensagem: sua senha continua a mesma."),
            PasswordChangedEmail e => Build(e, "password-changed", "Sua senha do Nexora foi alterada",
                ["A senha da sua conta foi alterada e as outras sessões foram encerradas."],
                null,
                $"Se não foi você, redefina sua senha imediatamente em {baseUrl}/forgot-password."),
            AccountLockedEmail e => Build(e, "account-locked", "Sua conta do Nexora foi bloqueada temporariamente",
                [$"Detectamos várias tentativas de login sem sucesso. Por segurança, o acesso ficará bloqueado até {FormatTime(e.LockedUntil)} (horário de Brasília)."],
                ("Redefinir senha agora", $"{baseUrl}/forgot-password"),
                "Se não foi você, recomendamos redefinir a senha. A redefinição também desbloqueia a conta."),
            _ => throw new ArgumentOutOfRangeException(nameof(email), email.GetType().Name, "Unknown e-mail template."),
        };
    }

    private static string FormatTime(DateTimeOffset value) =>
        TimeZoneInfo.ConvertTime(value, BrasiliaTime).ToString("dd/MM/yyyy 'às' HH:mm", PtBr);

    private static EmailMessage Build(
        EmailTemplate email, string template, string subject, string[] paragraphs, (string Label, string Url)? action, string footer)
    {
        var greeting = $"Olá, {email.DisplayName}!";
        var text = new List<string> { greeting, string.Empty };
        foreach (var p in paragraphs)
        {
            text.Add(p);
            text.Add(string.Empty);
        }

        if (action is { } a)
        {
            text.Add($"{a.Label}: {a.Url}");
            text.Add(string.Empty);
        }

        text.Add(footer);
        text.Add(string.Empty);
        text.Add("— Equipe Nexora");

        var html = new System.Text.StringBuilder();
        html.Append("<!doctype html><html lang=\"pt-BR\"><head><meta charset=\"utf-8\"><title>")
            .Append(WebUtility.HtmlEncode(subject))
            .Append("</title></head><body style=\"font-family:system-ui,sans-serif;color:#1f2937;line-height:1.5\">")
            .Append("<p>").Append(WebUtility.HtmlEncode(greeting)).Append("</p>");
        foreach (var p in paragraphs)
        {
            html.Append("<p>").Append(WebUtility.HtmlEncode(p)).Append("</p>");
        }

        if (action is { } b)
        {
            html.Append("<p><a href=\"").Append(WebUtility.HtmlEncode(b.Url))
                .Append("\" style=\"display:inline-block;padding:10px 16px;background:#3730a3;color:#fff;border-radius:6px;text-decoration:none\">")
                .Append(WebUtility.HtmlEncode(b.Label)).Append("</a></p>")
                .Append("<p style=\"font-size:13px;color:#4b5563\">Se o botão não funcionar, copie e cole este endereço no navegador: ")
                .Append(WebUtility.HtmlEncode(b.Url)).Append("</p>");
        }

        html.Append("<p style=\"font-size:13px;color:#4b5563\">").Append(WebUtility.HtmlEncode(footer)).Append("</p>")
            .Append("<p>— Equipe Nexora</p></body></html>");

        return new EmailMessage(email.To, subject, string.Join('\n', text), html.ToString(), template);
    }
}
