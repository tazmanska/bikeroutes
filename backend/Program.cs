using BikeRoutes.Api.Data;
using BikeRoutes.Api.Models;
using BikeRoutes.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<GenerationOptions>(
    builder.Configuration.GetSection(GenerationOptions.SectionName));

builder.Services.AddControllers();
builder.Services.AddSingleton<RouteRepository>();
builder.Services.AddSingleton<SettingsStore>();
builder.Services.AddSingleton<GpxExporter>();
builder.Services.AddScoped<RouteGenerator>();
builder.Services.AddHttpClient<GraphHopperClient>();
builder.Services.AddHttpClient<WeatherClient>();

var app = builder.Build();

// Utwórz bazę SQLite (tabele Routes i Settings), jeśli jeszcze nie istnieją.
app.Services.GetRequiredService<RouteRepository>().EnsureCreated();
app.Services.GetRequiredService<SettingsStore>().EnsureCreated();

// Serwowanie zbudowanego frontendu (React SPA) z katalogu wwwroot.
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapControllers();

// Fallback dla routingu po stronie klienta (SPA) — pomijając /api.
app.MapFallbackToFile("index.html");

app.Run();
