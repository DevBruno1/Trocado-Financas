using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Trocado.Api.Auth;

// Opções PRÓPRIAS, separadas das do gerador padrão: é isso que permite um prazo diferente
// (1 hora para redefinir a senha, 24 horas para confirmar o e-mail).
public class PasswordResetTokenProviderOptions : DataProtectionTokenProviderOptions;

// O mesmo gerador do Identity (token assinado com Data Protection), só com as opções acima.
// Como o Name é outro, o token também é outro: um token de confirmação não serve para trocar a senha.
public class PasswordResetTokenProvider<TUser>(
    IDataProtectionProvider dataProtectionProvider,
    IOptions<PasswordResetTokenProviderOptions> options,
    ILogger<DataProtectorTokenProvider<TUser>> logger)
    : DataProtectorTokenProvider<TUser>(dataProtectionProvider, options, logger)
    where TUser : class
{
    public const string ProviderName = "PasswordReset";
}
