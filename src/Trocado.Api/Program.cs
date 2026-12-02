using Microsoft.EntityFrameworkCore;
using Trocado.Api.Auth;
using Trocado.Api.Common;
using Trocado.Api.Data;
using Trocado.Api.Email;
using Trocado.Api.Endpoints;
using Trocado.Api.Handlers;
using Trocado.Api.Reports;
using Trocado.Core.Handlers;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                       ?? throw new InvalidOperationException("Connection string 'DefaultConnection' não configurada.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention());

// Só a origem do Blazor pode chamar a Api pelo navegador (detalhes em Common/CorsSetup.cs)
builder.Services.AddTrocadoCors(builder.Configuration);

// Envio de e-mail (confirmação de cadastro) por SMTP (detalhes em Email/EmailSetup.cs)
builder.Services.AddTrocadoEmail(builder.Configuration);

// Identity + JWT + rate limiting (detalhes em Auth/AuthSetup.cs)
builder.Services.AddTrocadoAuth(builder.Configuration);

// Scoped = uma instância por requisição, o mesmo tempo de vida do DbContext
builder.Services.AddScoped<IAccountHandler, AccountHandler>();
builder.Services.AddScoped<ICategoryHandler, CategoryHandler>();
builder.Services.AddScoped<ITransactionHandler, TransactionHandler>();
builder.Services.AddScoped<IGoalHandler, GoalHandler>();
builder.Services.AddScoped<IRecurrenceHandler, RecurrenceHandler>();
builder.Services.AddScoped<ISummaryHandler, SummaryHandler>();
builder.Services.AddScoped<IFeedbackHandler, FeedbackHandler>();
builder.Services.AddScoped<MonthlyReportBuilder>();

// QuestPDF: licença Community (gratuita para pessoas e empresas pequenas; confira as regras atuais)
QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

// Roda as DataAnnotations dos requests antes do endpoint; inválido → 400 sem chegar ao handler
builder.Services.AddValidation();

// Health check, proxy reverso (detalhes em Common/ProductionSetup.cs)
builder.Services.AddTrocadoProduction(builder.Configuration);

// Erro inesperado → GlobalExceptionHandler (log + 500 padronizado)
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

var app = builder.Build();

// Em produção, aplica as migrations pendentes antes de aceitar requisições
await app.ApplyMigrationsIfEnabledAsync();

// IP e esquema reais atrás do proxy + HTTPS obrigatório fora do dev
app.UseTrocadoProduction();

// Logo no começo de propósito: só "enxerga" os erros de quem vem DEPOIS dele
// (só os headers do proxy vêm antes, para até o log de erro ter o IP real)
app.UseExceptionHandler();

// CORS antes da autenticação: a "pergunta prévia" do navegador (OPTIONS) não leva token
app.UseCors(CorsSetup.BlazorPolicy);

// A ordem importa: primeiro descobrir QUEM é (autenticação), depois se PODE (autorização)
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapAccountEndpoints();      // anônimos: cadastro e login
app.MapCategoryEndpoints();     // os demais exigem token (RequireAuthorization no grupo)
app.MapTransactionEndpoints();
app.MapGoalEndpoints();
app.MapRecurrenceEndpoints();
app.MapSummaryEndpoints();
app.MapReportEndpoints();
app.MapFeedbackEndpoints();
app.MapTrocadoHealth();         // /health, sem token: usado pelo Render e pela tarefa agendada

app.Run();

// Deixa o projeto de testes subir a Api inteira (WebApplicationFactory<Program>)
public partial class Program;
