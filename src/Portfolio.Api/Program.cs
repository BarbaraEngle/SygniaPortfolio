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
builder.Services.AddSwaggerGen(options => options.OperationFilter<SubmitTradeBodyFilter>());

var app = builder.Build();

// First, so that every log line of a request, including the request summary, carries the correlation ID.
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseSerilogRequestLogging();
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
