using Quizalu.Server.Domain.Services;
using Quizalu.Server.Extensions;
using Microsoft.AspNetCore.Mvc;
using Quizalu.Server.Abstractions;
using FluentValidation;
using OpenTelemetry.Trace;
using Npgsql;
using OpenTelemetry.Metrics;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Microsoft.Extensions.Caching.Hybrid;
using System.Security.Claims;
using Quizalu.Server.Features.Gameplay;
using Quizalu.Server.Services;


var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDomainServices();
builder.AddInfrastructureServices();
builder.ApplyMigrations();

builder.Services.AddOpenApi();

builder.Services.AddSwagger();

builder.Services.AddAuthentication(cfg => {
    cfg.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    cfg.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    cfg.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer(x => {
    x.RequireHttpsMetadata = false;
    x.SaveToken = false;
    x.TokenValidationParameters = new TokenValidationParameters {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(
                builder.Configuration["JWT_token:JWT_Secret"]
                ?? throw new InvalidOperationException("JWT_token:JWT_Secret is not configured.")
            )
        ),
        ValidateIssuer = false,
        ValidateAudience = false,
        ClockSkew = TimeSpan.Zero,

        RoleClaimType = ClaimTypes.Role,
        NameClaimType = ClaimTypes.NameIdentifier,
    };
        x.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];

                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/game"))
                {
                    context.Token = accessToken;
                }

                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddOpenTelemetry()
    .WithTracing(tracing =>
    {
        tracing.AddAspNetCoreInstrumentation() // Отслеживает все входящие HTTP-запросы
               .AddNpgsql()                    // Отслеживает все SQL-запросы к PostgreSQL
               .AddRedisInstrumentation()            // Отслеживает все команды Redis
               .AddOtlpExporter();             // Отправляет данные в систему мониторинга
    })
    .WithMetrics(metrics =>
    {
        metrics.AddAspNetCoreInstrumentation() 
               .AddOtlpExporter();
    });

builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = builder.Configuration.GetConnectionString("Redis");
    options.InstanceName = "quizalu_cache:"; 
});

builder.Services.AddHybridCache(options =>
{
    options.MaximumPayloadBytes = 1024 * 1024; 
    
    options.DefaultEntryOptions = new HybridCacheEntryOptions
    {
        Expiration = TimeSpan.FromHours(1), 
        LocalCacheExpiration = TimeSpan.FromMinutes(5) 
    };
});
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();

builder.Services.AddSignalR(options =>
{
    options.EnableDetailedErrors = true;
});
builder.Services.AddHostedService<GameHintBackgroundService>();

var frontendUrl = builder.Configuration["FrontendUrl"] ?? "http://localhost:5010";

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.SetIsOriginAllowed(origin =>
                Uri.TryCreate(origin, UriKind.Absolute, out var uri) &&
                (uri.Port == 5010 || string.Equals(origin, frontendUrl, StringComparison.OrdinalIgnoreCase)))
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});


var app = builder.Build();

app.UseCors("AllowFrontend"); 
app.UseAuthentication();
app.UseAuthorization();

using(var scope = app.Services.CreateScope())
{
    var connectionService = scope.ServiceProvider.GetRequiredService<IDbConnectionService>();
}


app.MapPost("/stemming", ([FromQuery] string word, IAnswerNormalizerService normalizer) => {
        
    return normalizer.Normalize(word);
});


app.MapEndpoints();

app.MapHub<GameHub>("/hubs/game");

app.UseHttpsRedirection();


if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI();
    app.MapGet("/", async (context) => context.Response.Redirect("/swagger"));
}


app.Run();