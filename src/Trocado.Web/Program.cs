using System.Globalization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor.Services;
using Trocado.Core.Handlers;
using Trocado.Web;
using Trocado.Web.Auth;
using Trocado.Web.Handlers;
using Trocado.Web.Theme;

// O app é brasileiro: datas ("novembro de 2026") e dinheiro ("R$ 1.250,00") em pt-BR,
// qualquer que seja o idioma do navegador de quem usa.
var ptBr = new CultureInfo("pt-BR");
CultureInfo.DefaultThreadCurrentCulture = ptBr;
CultureInfo.DefaultThreadCurrentUICulture = ptBr;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Endereço da Api: wwwroot/appsettings.json (no deploy, o do servidor)
var apiBaseUrl = builder.Configuration["ApiBaseUrl"]
                 ?? throw new InvalidOperationException("ApiBaseUrl não configurada em wwwroot/appsettings.json.");

builder.Services.AddMudServices();

// ---------- Tema claro/escuro (escolha do usuário vence a do sistema) ----------
builder.Services.AddSingleton<IThemeStorage, LocalStorageThemeStorage>();
builder.Services.AddSingleton<ThemeState>();

// ---------- Autenticação ----------
builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState(); // entrega "quem está logado" para todos os componentes
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ITokenStorage, LocalStorageTokenStorage>();
// Singleton: guarda a renovação em andamento, para todas as chamadas esperarem a mesma
builder.Services.AddSingleton<TokenRefresher>();
// HttpClient só para renovar e sair, SEM o AuthHeaderHandler (ver TokenRefresher)
builder.Services.AddHttpClient(TokenRefresher.ClientName, client => client.BaseAddress = new Uri(apiBaseUrl));
// Singleton, e a MESMA instância nos dois nomes (ver comentário no JwtAuthenticationStateProvider)
builder.Services.AddSingleton<JwtAuthenticationStateProvider>();
builder.Services.AddSingleton<AuthenticationStateProvider>(sp => sp.GetRequiredService<JwtAuthenticationStateProvider>());

// ---------- HttpClient da Api, com o token em toda chamada ----------
builder.Services.AddTransient<AuthHeaderHandler>();
builder.Services.AddHttpClient<ApiClient>(client => client.BaseAddress = new Uri(apiBaseUrl))
    .AddHttpMessageHandler<AuthHeaderHandler>();

// ---------- Handlers: as mesmas interfaces do Core, implementadas com HTTP ----------
builder.Services.AddScoped<IAccountHandler, AccountHandler>();
builder.Services.AddScoped<ICategoryHandler, CategoryHandler>();
builder.Services.AddScoped<ITransactionHandler, TransactionHandler>();
builder.Services.AddScoped<IGoalHandler, GoalHandler>();
builder.Services.AddScoped<IRecurrenceHandler, RecurrenceHandler>();
builder.Services.AddScoped<ISummaryHandler, SummaryHandler>();
builder.Services.AddScoped<IFeedbackHandler, FeedbackHandler>();
builder.Services.AddScoped<ReportClient>();

await builder.Build().RunAsync();
