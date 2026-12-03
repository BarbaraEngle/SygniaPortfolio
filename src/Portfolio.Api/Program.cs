using System.Text.Json;
using Microsoft.FeatureManagement;
using Portfolio.Api.Correlation;
using Portfolio.Api.Features;
using Portfolio.Api.Swagger;
using Portfolio.Application.Abstractions;
using Portfolio.Application.Trades;
using Portfolio.Infrastructure;
using Portfolio.Infrastructure.Persistence;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, logging) =>
{
    logging.ReadFrom.Configuration(context.Configuration).Enrich.FromLogContext();

    if (context.HostingEnvironment.IsDevelopment())
    {
        // "-" for lines outside a request; a request's own correlation ID takes precedence.
        logging.Enrich.WithProperty("CorrelationId", "-").WriteTo.Console(
            outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} (correlation {CorrelationId}){NewLine}{Exception}");
    }
    else
    {
        logging.WriteTo.Console(new CompactJsonFormatter());
    }
});

builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<TradeIngestionService>();

builder.Services.AddFeatureManagement();
builder.Services.AddSingleton<ITradeCorrectionsFlag, TradeCorrectionsFlag>();

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower);

// Problem details written outside controllers (unhandled exceptions, unknown routes) use these options.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower);
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
    context.ProblemDetails.Extensions["correlation_id"] = CorrelationIdMiddleware.Get(context.HttpContext));

builder.Services.AddHealthChecks().AddDbContextCheck<PortfolioDbContext>("database");

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.OperationFilter<SubmitTradeBodyFilter>();
    options.OperationFilter<SnapshotParametersFilter>();
});

var app = builder.Build();

// First, so that every log line of a request, including the request summary, carries the correlation ID.
app.UseMiddleware<CorrelationIdMiddleware>();
// The request summary line is an error for a server failure, except 503: that is an expected, retryable answer
// (a busy trade, or an unhealthy database, which the health check logs as an error itself).
app.UseSerilogRequestLogging(options => options.GetLevel = (context, _, exception) =>
    context.Response.StatusCode switch
    {
        StatusCodes.Status503ServiceUnavailable when exception is null => LogEventLevel.Warning,
        >= StatusCodes.Status500InternalServerError => LogEventLevel.Error,
        _ => exception is null ? LogEventLevel.Information : LogEventLevel.Error
    });
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

var correctionsEnabled = await app.Services.GetRequiredService<ITradeCorrectionsFlag>().IsEnabledAsync();
app.Logger.LogInformation(
    "Feature flag {FeatureFlag} is {FeatureState}.", TradeCorrectionsFlag.Name, correctionsEnabled ? "on" : "off");

await app.RunAsync();

// Public so that the end-to-end test can start the application with WebApplicationFactory<Program>.
public partial class Program;
