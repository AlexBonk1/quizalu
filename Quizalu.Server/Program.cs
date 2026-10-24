using Quizalu.Server.Domain.Services;
using Quizalu.Server.Extensions;
using Quizalu.Server.Domain.Services;
using Microsoft.AspNetCore.Mvc;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi

//domain services
builder.Services.AddDomainServices();

builder.Services.AddOpenApi();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
{
    var configuration = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379";
    return ConnectionMultiplexer.Connect(configuration);
});


// builder.Services.AddCors(options =>
// {
//     options.AddPolicy(name: FrontendCorsPolicy,
//                       policy  =>
//                       {
//                           policy.WithOrigins("http://localhost:4200", "https://localhost:4200")
//                            .AllowAnyHeader()
//                             .AllowAnyMethod()
//                                .AllowCredentials() 
//               .SetIsOriginAllowedToAllowWildcardSubdomains();
// });
// });


var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapPost("/stemming", ([FromQuery] string word, IAnswerNormalizerService normalizer) => {
        
    return normalizer.Normalize(word);
});

app.UseHttpsRedirection();

var summaries = new[]
{
    "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
};

app.MapGet("/weatherforecast", () =>
{
    var forecast =  Enumerable.Range(1, 5).Select(index =>
        new WeatherForecast
        (
            DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
            Random.Shared.Next(-20, 55),
            summaries[Random.Shared.Next(summaries.Length)]
        ))
        .ToArray();
    return forecast;
})
.WithName("GetWeatherForecast");

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.MapGet("/", async (context) => context.Response.Redirect("/swagger"));
    // 3. Подключаем красивый UI от Scalar
}


app.Run();

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}
