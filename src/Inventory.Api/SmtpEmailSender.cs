using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using Inventory.Services;
using Microsoft.Extensions.Options;

namespace Inventory.Api;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string From { get; init; } = string.Empty;
    public string? PickupDirectory { get; init; }
    public string? Host { get; init; }
    public int Port { get; init; } = 587;
    public bool EnableSsl { get; init; } = true;
    public string? UserName { get; init; }
    public string? Password { get; init; }
}

public sealed class SmtpEmailSender(IOptions<EmailOptions> options, IWebHostEnvironment environment) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        using var mail = new MailMessage(settings.From, message.To) { Subject = message.Subject, Body = message.TextBody };
        mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(message.HtmlBody, null, MediaTypeNames.Text.Html));
        using var client = new SmtpClient();
        if (!string.IsNullOrWhiteSpace(settings.PickupDirectory))
        {
            var directory = Path.GetFullPath(settings.PickupDirectory, environment.ContentRootPath);
            Directory.CreateDirectory(directory);
            client.DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory;
            client.PickupDirectoryLocation = directory;
        }
        else
        {
            client.Host = settings.Host!;
            client.Port = settings.Port;
            client.EnableSsl = settings.EnableSsl;
            if (!string.IsNullOrEmpty(settings.UserName)) client.Credentials = new NetworkCredential(settings.UserName, settings.Password);
        }
        await client.SendMailAsync(mail, cancellationToken);
    }
}

public static class EmailSetup
{
    public static IServiceCollection AddInventoryEmail(this IServiceCollection services)
    {
        services.AddOptions<EmailOptions>()
            .BindConfiguration(EmailOptions.SectionName)
            .Validate(options => MailAddress.TryCreate(options.From, out _), "Email:From debe ser una dirección de correo válida.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.PickupDirectory) || !string.IsNullOrWhiteSpace(options.Host),
                "Configure Email:Host (servidor SMTP) o Email:PickupDirectory (carpeta local para desarrollo).")
            .ValidateOnStart();
        services.AddOptions<AccountEmailOptions>().BindConfiguration(AccountEmailOptions.SectionName).ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        return services;
    }
}
