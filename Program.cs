using ExportStatistics.service;
using ExportStatistics.Data;
using Microsoft.EntityFrameworkCore;
using System.Threading.RateLimiting;
using ExportStatistics.Helpers;
using System.Security.Cryptography;
using System.Text;
var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

var prerenderApiToken =
    builder.Configuration["PRERENDER_API_TOKEN:secrets"];


builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode =
        StatusCodes.Status429TooManyRequests;

    options.AddPolicy("PublicReadApi", httpContext =>
    {
        var suppliedToken =
            httpContext.Request.Headers["X-Prerender-Token"].ToString();

        var isPrerenderRequest = false;

        if (!string.IsNullOrWhiteSpace(prerenderApiToken) &&
            !string.IsNullOrEmpty(suppliedToken))
        {
            var expectedBytes = Encoding.UTF8.GetBytes(prerenderApiToken);
            var suppliedBytes = Encoding.UTF8.GetBytes(suppliedToken);

            isPrerenderRequest =
                expectedBytes.Length == suppliedBytes.Length &&
                CryptographicOperations.FixedTimeEquals(
                    expectedBytes,
                    suppliedBytes
                );
        }

        var partitionKey = isPrerenderRequest
            ? "trusted-prerender"
            : $"public:{httpContext.Connection.RemoteIpAddress}";

        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = isPrerenderRequest ? 180 : 60,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });
});
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(builder =>
    {
        builder.AllowAnyOrigin()
               .AllowAnyMethod()
               .AllowAnyHeader();
    });
});
// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddAutoMapper(typeof(ExportProductDataMapper));
builder.Services.AddDbContext<EfDbContext>(options => options.UseNpgsql(builder.Configuration.GetConnectionString("Default"),
npgsqlOptions => npgsqlOptions.CommandTimeout(30)));
builder.Services.AddControllers();
//builder.Services.AddScoped<IExcelImportService, ExcelImportService>();
builder.Services.AddScoped<IErrorLogService, ErrorLogService>();
//builder.Services.AddScoped<ExcelDataHelper>();
var app = builder.Build();

// Configure the HTTP request pipeline.
// if (app.Environment.IsDevelopment())
// {
//     app.MapOpenApi();
// }

app.UseHttpsRedirection();
app.MigrateDb();
app.UseRouting();
app.UseCors();
app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseRateLimiter();
app.MapControllers();
// var summaries = new[]
// {
//     "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
// };

// app.MapGet("/weatherforecast", () =>
// {
//     var forecast =  Enumerable.Range(1, 5).Select(index =>
//         new WeatherForecast
//         (
//             DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
//             Random.Shared.Next(-20, 55),
//             summaries[Random.Shared.Next(summaries.Length)]
//         ))
//         .ToArray();
//     return forecast;
// })
// .WithName("GetWeatherForecast");

app.Run();

// record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
// {
//     public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
// }
