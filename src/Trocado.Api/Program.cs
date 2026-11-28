using Microsoft.EntityFrameworkCore;
using Trocado.Api.Data;
using Trocado.Api.Handlers;
using Trocado.Core.Handlers;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' não configurada.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention());

// Scoped = uma instância por requisição, o mesmo tempo de vida do DbContext
builder.Services.AddScoped<ICategoryHandler, CategoryHandler>();

var app = builder.Build();

app.MapGet("/", () => "Hello World!");

app.Run();
