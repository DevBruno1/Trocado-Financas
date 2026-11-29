using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Trocado.Api.Data;
using Trocado.Api.Data.Identity;
using Trocado.Core;
using Trocado.Core.Responses;

namespace Trocado.Api.Auth;

public static class AuthSetup
{
    public const string AuthRateLimitPolicy = "auth";

    public static IServiceCollection AddTrocadoAuth(this IServiceCollection services, IConfiguration configuration)
    {
        // 1. Configuração do JWT, VALIDADA AO SUBIR: sem a Key (ou com Key curta), a Api nem inicia.
        //    Melhor quebrar na hora do deploy do que subir aceitando tokens fracos.
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<TokenService>();
        services.AddScoped<RefreshTokenService>(); // usa o AppDbContext, que é scoped

        // 2. Identity "core": só UserManager + tabelas de usuário. Sem cookies e sem as telas
        //    prontas do Identity (o AddIdentity completo traria cookie de login, que não usamos).
        services.AddIdentityCore<User>(options =>
            {
                // As mesmas regras do RegisterRequest (Configuration.Password*)
                options.Password.RequiredLength = Configuration.PasswordMinLength;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;

                options.User.RequireUniqueEmail = true;

                // 5 senhas erradas seguidas → conta bloqueada por 15 minutos
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Lockout.AllowedForNewUsers = true;

                // O token de "esqueci a senha" sai de um gerador PRÓPRIO, com validade menor (abaixo)
                options.Tokens.PasswordResetTokenProvider = PasswordResetTokenProvider<User>.ProviderName;
            })
            .AddEntityFrameworkStores<AppDbContext>()
            // Geradores de token do Identity: é daqui que sai o token do link de confirmação.
            // Ele é assinado com Data Protection (as chaves ficam no banco, ver ProductionSetup).
            .AddDefaultTokenProviders()
            .AddTokenProvider<PasswordResetTokenProvider<User>>(PasswordResetTokenProvider<User>.ProviderName);

        // O link de confirmação vale por 24 horas
        services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(24));

        // O de redefinir a senha, só 1 hora: quem tem o link troca a senha da conta, então
        // um link esquecido na caixa de entrada precisa parar de valer logo
        services.Configure<PasswordResetTokenProviderOptions>(options =>
        {
            options.Name = PasswordResetTokenProvider<User>.ProviderName;
            options.TokenLifespan = TimeSpan.FromHours(1);
        });

        // 3. Autenticação: "quem é você?" — lida com o header Authorization: Bearer <token>
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        // Configurado DEPOIS, lendo o JwtOptions já validado (e não a configuração crua)
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                // Mantém "sub", "email"... com os nomes do JWT. Sem isto, o .NET renomeia o "sub"
                // para um nome longo de XML (ClaimTypes.NameIdentifier) e o GetUserId não acha.
                bearer.MapInboundClaims = false;

                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Value.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Value.Audience,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true, // a assinatura: token alterado é recusado
                    IssuerSigningKey = new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(jwt.Value.Key)),
                    // Tolerância de relógio entre servidores. O padrão é 5 minutos, o que deixaria
                    // um token "expirado" funcionando por mais 5 minutos.
                    ClockSkew = TimeSpan.FromSeconds(30),
                };

                // Sem token (ou token inválido/expirado): 401 no MESMO envelope Response de sempre,
                // em vez da resposta vazia padrão.
                bearer.Events = new JwtBearerEvents
                {
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        await context.Response.WriteAsJsonAsync(new Response<object>(null,
                            StatusCodes.Status401Unauthorized, "Faça login para continuar."));
                    },
                };
            });

        // 4. Autorização: "você pode?" — na v1, basta estar logado (RequireAuthorization nos grupos)
        services.AddAuthorization();

        // 5. Rate limiting no cadastro/login: freia quem tenta adivinhar senhas em massa.
        //    O lockout protege UMA conta; o rate limiting protege contra testar MUITAS contas.
        var permitLimit = configuration.GetValue("RateLimiting:AuthPermitLimit", 10);
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
                await context.HttpContext.Response.WriteAsJsonAsync(new Response<object>(null,
                    StatusCodes.Status429TooManyRequests,
                    "Muitas tentativas. Aguarde um minuto e tente de novo."), cancellationToken);

            // Uma "cota" por IP: 10 tentativas por minuto.
            // ⚠️ Deploy: atrás de proxy, o IP é o do proxy → configurar ForwardedHeaders.
            options.AddPolicy(AuthRateLimitPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0, // estourou, recusa na hora (não fica esperando)
                }));
        });

        return services;
    }
}
