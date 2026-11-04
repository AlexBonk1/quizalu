using System.Reflection;
using DbUp;
using ErrorOr;
using FluentValidation.Results;
using Microsoft.AspNetCore.SignalR;
using Microsoft.OpenApi;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Domain.Services;
using Quizalu.Server.Features.Gameplay;
using Quizalu.Server.Infrastructure;
using StackExchange.Redis;
namespace Quizalu.Server.Extensions;
public static class DIextensions
{
        public static void AddDomainServices(this IServiceCollection services)
    {
        services.AddScoped<IAnswerCheckerService, AnswerCheckerService>();
        services.AddScoped<IAnswerNormalizerService, AnswerNormalizerService>();
        
                // Регистрация слайсов игровой механики для хаба
        services.AddTransient<JoinGame.Handler>();
        services.AddTransient<StartGame.Handler>();
        services.AddTransient<SubmitAnswer.Handler>();
        services.AddTransient<EndGame.Handler>();
        services.AddTransient<KickUser.Handler>();
    }
    public static void AddInfrastructureServices(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
        {
            var configuration = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379";
            return ConnectionMultiplexer.Connect(configuration);
        });

        builder.Services.AddScoped<IDbConnectionService, NpSqlService>( provider =>
        {
            var logger = provider.GetRequiredService<ILogger<NpSqlService>>();    
            var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
            return new NpSqlService(connectionString!, logger);
        }
        );
        builder.Services.AddScoped<ITokenService, TokenService>(provider =>
        {
            var logger = provider.GetRequiredService<ILogger<TokenService>>();
            return new TokenService(builder.Configuration["JWT_token:JWT_Secret"] ?? throw new InvalidOperationException("JWT secret not found."), TimeSpan.FromHours(1));
        });

        builder.Services.AddScoped<IAuthProvider, PasswordAuthProvider>();
        // builder.Services.AddScoped<IAuthProvider, GoogleAuthProvider>();
        // builder.Services.AddScoped<IAuthProvider, TelegramAuthProvider>();
    }

        public static void ApplyMigrations(this WebApplicationBuilder builder)
    {
        var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
        
        EnsureDatabase.For.PostgresqlDatabase(connectionString);

        var upgrader =
            DeployChanges.To
                .PostgresqlDatabase(connectionString)
                .WithScriptsEmbeddedInAssembly(Assembly.GetExecutingAssembly())
                .LogToConsole()
                .Build();

        var result = upgrader.PerformUpgrade();

        if (!result.Successful)
        {
            throw new InvalidOperationException($"Database migration failed: {result.Error}");
        } 
    }
    public static IEndpointRouteBuilder MapEndpoints(this WebApplication app)
    {
        var endpoints = Assembly.GetAssembly(typeof(IEndpoint)).GetTypes()
            .Where(t => typeof(IEndpoint).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract)
            .Select(Activator.CreateInstance)
            .Cast<IEndpoint>();

        foreach (var endpoint in endpoints)
        {
            endpoint.MapEndpoint(app);
        }

        return app;
    }
}


public static class SwaggerExtensions
{
    public static IServiceCollection AddSwagger(this IServiceCollection services)
    {
        services.AddSwaggerGen(c =>
        {
            c.CustomSchemaIds(type => type.FullName?.Replace("+", "."));
            c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "Bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Введите JWT токен в формате: Bearer {ваш_токен}"
            });
     c.AddSecurityRequirement(document => new OpenApiSecurityRequirement

     {

     [new OpenApiSecuritySchemeReference("Bearer", document)] = []

        });
        });
        return services;
    }
}

public static class FluentValidationExtensions
{
    public static List<Error> ToErrorOr(this ValidationResult results)
    {
        var errors = results.Errors
            .Select(failure => Error.Validation(
                code: failure.PropertyName,
                description: failure.ErrorMessage
            )).ToList();
        return errors;
    }
}
public static class ErrorOrExtensions
{

   public static IResult ToResult<T>(this ErrorOr<T> result, Func<T, IResult> onSuccess)
    {
        return result.IsError 
            ? result.Errors.ToProblemDetails() 
            : onSuccess(result.Value);
    }

    public static IResult ToResult(this ErrorOr<Success> result)
    {
        return result.IsError 
            ? result.Errors.ToProblemDetails() 
            : Results.Ok();
    }

    public static IResult ToResult(this ErrorOr<Created> result, string? uri = null)
    {
        return result.IsError 
            ? result.Errors.ToProblemDetails() 
            : Results.Created(uri, null);
    }

    public static IResult ToResult(this ErrorOr<Updated> result)
    {
        return result.IsError 
            ? result.Errors.ToProblemDetails() 
            : Results.NoContent();
    }

    public static IResult ToResult(this ErrorOr<Deleted> result)
    {
        return result.IsError 
            ? result.Errors.ToProblemDetails() 
            : Results.NoContent();
    }
    public static IResult ToProblemDetails(this List<Error> errors)
    {
        if (errors.Count == 0)
        {
            return Results.Problem();
        }

        if (errors.All(e => e.Type == ErrorType.Validation))
        {
            return ValidationProblem(errors);
        }

        var firstError = errors[0];

        var statusCode = firstError.Type switch
        {
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status500InternalServerError
        };

        return Results.Problem(
            statusCode: statusCode,
            title: firstError.Description,
            extensions: new Dictionary<string, object?>
            {
                { "errorCodes", errors.Select(e => e.Code) }
            });
    }

    private static IResult ValidationProblem(List<Error> errors)
    {
        var modelStateDictionary = new Dictionary<string, string[]>();

        foreach (var error in errors)
        {
            if (!modelStateDictionary.ContainsKey(error.Code))
            {
                modelStateDictionary[error.Code] = [error.Description];
            }
            else
            {
                modelStateDictionary[error.Code] = 
                    [.. modelStateDictionary[error.Code], error.Description];
            }
        }

        return Results.ValidationProblem(modelStateDictionary);
    }
}

public static class ErrorOrSignalRExtensions
{
    public static void ThrowIfError(this IErrorOr errorOr)
    {
        if (errorOr.IsError)
        {
            var Errors = errorOr.Errors.Select(e => e.Description).ToList();
            throw new HubException(string.Join(" ", Errors));
        }
    }

    public static T ValueOrThrowHubException<T>(this ErrorOr<T> errorOr)
    {
        if (errorOr.IsError)
        {
            var firstError = errorOr.Errors.Select(e => e.Description).ToList();
            throw new HubException(string.Join(" ", firstError));
        }

        return errorOr.Value;
    }
}
