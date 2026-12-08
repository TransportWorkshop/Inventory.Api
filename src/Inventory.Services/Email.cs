using System.ComponentModel.DataAnnotations;

namespace Inventory.Services;

public sealed record EmailMessage(string To, string Subject, string TextBody, string HtmlBody);

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

public sealed class AccountEmailOptions
{
    public const string SectionName = "AccountEmail";

    [Required(ErrorMessage = "AccountEmail:FrontendUrl es obligatorio.")]
    [Url(ErrorMessage = "AccountEmail:FrontendUrl debe ser una URL absoluta.")]
    public string FrontendUrl { get; init; } = string.Empty;
}
