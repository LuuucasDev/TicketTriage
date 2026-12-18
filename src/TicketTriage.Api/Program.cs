using System.Threading.RateLimiting;
using Anthropic;
using Anthropic.Core;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.AI;
using Scalar.AspNetCore;
using TicketTriage.Core;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);
var apiKey = builder.Configuration["Anthropic:ApiKey"];
if (string.IsNullOrWhiteSpace(apiKey))
{
    builder.Services.AddSingleton<ITriager, KeywordTriager>();
}
else
{
    builder.Services.AddChatClient(_ => new AnthropicClient(new ClientOptions { ApiKey = apiKey })
            .AsIChatClient(builder.Configuration["Anthropic:Model"] ?? "claude-haiku-5-5", 1024))
        .UseLogging()
        .UseOpenTelemetry(sourceName: "TicketTriage.AI", configure: c => c.EnableSensitiveData = false);
    builder.Services.AddSingleton<ITriager, ClaudeTriager>();
}
builder.Services.AddSingleton<TriageService>();

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("ai", ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();
app.MapOpenApi();
app.MapScalarApiReference(o => o.WithTitle("TicketTriage API"));
app.MapHealthChecks("/health");
app.MapGet("/", () => Results.Redirect("/scalar")).ExcludeFromDescription();

var api = app.MapGroup("/api/v1").WithTags("Tickets");

api.MapPost("/tickets", async Task<Results<Created<TriagedTicket>, ProblemHttpResult>> (TicketInput input, TriageService service, CancellationToken ct) =>
    {
        if (string.IsNullOrWhiteSpace(input.Subject) && string.IsNullOrWhiteSpace(input.Body))
            return TypedResults.Problem("Subject or body is required.", statusCode: StatusCodes.Status400BadRequest);
        if (input.Body?.Length > 20_000)
            return TypedResults.Problem("Body exceeds 20,000 characters.", statusCode: StatusCodes.Status400BadRequest);
        var ticket = await service.TriageAsync(input with { Subject = input.Subject ?? "", Body = input.Body ?? "" }, ct);
        return TypedResults.Created($"/api/v1/tickets/{ticket.Id}", ticket);
    })
    .RequireRateLimiting("ai")
    .WithSummary("Redacts personal data, classifies, prioritises, drafts a reply and routes the ticket.");

api.MapGet("/tickets", (string? queue, TriageService service) => service.List(queue)).WithSummary("Tickets, by priority. Filter by queue.");

api.MapGet("/tickets/{id:guid}", Results<Ok<TriagedTicket>, NotFound> (Guid id, TriageService service) =>
    service.Get(id) is { } t ? TypedResults.Ok(t) : TypedResults.NotFound());

api.MapGet("/queues", (TriageService service) => service.List(null)
        .GroupBy(t => t.Queue)
        .Select(g => new { Queue = g.Key, Open = g.Count(), P1 = g.Count(t => t.Triage.Priority == "P1"), NeedsHuman = g.Count(t => t.State == TicketState.NeedsHumanReview) }))
    .WithSummary("Workload per team queue.");

app.Run();

public partial class Program;
