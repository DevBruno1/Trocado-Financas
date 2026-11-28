using Microsoft.EntityFrameworkCore;
using Trocado.Api.Common;
using Trocado.Api.Data;
using Trocado.Api.Endpoints;
using Trocado.Api.Handlers;
using Trocado.Core.Handlers;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                       ?? throw new InvalidOperationException("Connection string 'DefaultConnection' não configurada.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention());

// Scoped = uma instância por requisição, o mesmo tempo de vida do DbContext
builder.Services.AddScoped<ICategoryHandler, CategoryHandler>();
builder.Services.AddScoped<ITransactionHandler, TransactionHandler>();
builder.Services.AddScoped<IGoalHandler, GoalHandler>();

// Roda as DataAnnotations dos requests antes do endpoint; inválido → 400 sem chegar ao handler
builder.Services.AddValidation();

// Erro inesperado → GlobalExceptionHandler (log + 500 padronizado)
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

var app = builder.Build();

// Primeiro middleware de propósito: só "enxerga" os erros de quem vem DEPOIS dele
app.UseExceptionHandler();

app.MapCategoryEndpoints();
app.MapTransactionEndpoints();
app.MapGoalEndpoints();

app.Run();

// Deixa o projeto de testes subir a Api inteira (WebApplicationFactory<Program>)
public partial class Program;