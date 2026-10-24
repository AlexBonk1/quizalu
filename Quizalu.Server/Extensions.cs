using System.Reflection;
using DbUp;
using Quizalu.Server.Abstractions;
using Quizalu.Server.Abstractions.Repositories;
using Quizalu.Server.Domain.Services;
using Quizalu.Server.Infrastructure;
using Quizalu.Server.Repositories;
using StackExchange.Redis;
namespace Quizalu.Server.Extensions;
public static class DIextensions
{
    public static void AddDomainServices(this IServiceCollection services)
    {
        services.AddScoped<IAnswerCheckerService, AnswerCheckerService>();
        services.AddScoped<IAnswerNormalizerService, AnswerNormalizerService>();
        
    }

    public static void AddApplication(this IServiceCollection services)
    {
    }

    public static void AddRepositories(this IServiceCollection services)
    {
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IQuestionRepository, QuestionRepository>();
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