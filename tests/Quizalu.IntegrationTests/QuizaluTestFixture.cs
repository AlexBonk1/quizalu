using DotNet.Testcontainers.Builders;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using StackExchange.Redis;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;
using Xunit;

namespace Quizalu.IntegrationTests.Setup;

public class QuizaluTestFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // 1. Описываем контейнер PostgreSQL
    private readonly PostgreSqlContainer _postgresContainer = new PostgreSqlBuilder()
        .WithImage("postgres:15-alpine")
        .WithDatabase("quizalu_test_db")
        .WithUsername("postgres")
        .WithPassword("test_password")
        .Build();

    // 2. Описываем контейнер Redis
    private readonly RedisContainer _redisContainer = new RedisBuilder()
        .WithImage("redis:7-alpine")
        .Build();

    public async Task InitializeAsync()
    {
        // Запускаем оба контейнера ПАРАЛЛЕЛЬНО для ускорения тестов
        await Task.WhenAll(
            _postgresContainer.StartAsync(),
            _redisContainer.StartAsync()
        );

        // Если вы не используете систему миграций (типа FluentMigrator или DbUp) 
        // на старте приложения, здесь можно выполнить SQL-скрипт создания таблиц:
        // await RunMigrationsAsync(_postgresContainer.GetConnectionString());
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            // === ПОДМЕНА POSTGRESQL (для Dapper) ===
            // Удаляем вашу текущую регистрацию NpgsqlConnection или NpgsqlDataSource
            services.RemoveAll(typeof(NpgsqlDataSource));
            services.RemoveAll(typeof(string)); // Если вы инжектили просто строку подключения

            // Регистрируем DataSource с тестовой строкой подключения
            var testDbConnectionString = _postgresContainer.GetConnectionString();
            services.AddSingleton(NpgsqlDataSource.Create(testDbConnectionString));

            // === ПОДМЕНА REDIS ===
            // Удаляем текущую регистрацию IConnectionMultiplexer
            services.RemoveAll(typeof(IConnectionMultiplexer));

            // Подключаемся к тестовому Redis
            var testRedisConnectionString = _redisContainer.GetConnectionString();
            services.AddSingleton<IConnectionMultiplexer>(
                ConnectionMultiplexer.Connect(testRedisConnectionString));
        });
    }

    public new async Task DisposeAsync()
    {
        // Останавливаем и удаляем контейнеры после всех тестов
        await Task.WhenAll(
            _postgresContainer.DisposeAsync().AsTask(),
            _redisContainer.DisposeAsync().AsTask()
        );
    }
}