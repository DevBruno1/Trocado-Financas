namespace Trocado.Api.Email;

public static class EmailSetup
{
    public static IServiceCollection AddTrocadoEmail(this IServiceCollection services, IConfiguration configuration)
    {
        // Validada ao subir, como o JWT: sem remetente, servidor SMTP ou endereço do site,
        // os links de confirmação sairiam quebrados. Melhor a Api nem subir.
        services.AddOptions<EmailOptions>()
            .Bind(configuration.GetSection(EmailOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(o => !string.IsNullOrWhiteSpace(o.Smtp.Host), "Email:Smtp:Host não configurado.")
            .ValidateOnStart();

        services.AddSingleton<IEmailSender, SmtpEmailSender>();

        return services;
    }
}
