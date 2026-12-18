// Classification eval: runs the labeled tickets through the configured triager (Claude if
// Anthropic__ApiKey is set, keyword baseline otherwise) + policy, and reports accuracy.
using System.Text.Json;
using Anthropic;
using Anthropic.Core;
using Microsoft.Extensions.AI;
using TicketTriage.Core;

var root = args.Length > 0 ? args[0] : FindRoot();
var key = Environment.GetEnvironmentVariable("Anthropic__ApiKey");
ITriager triager = string.IsNullOrWhiteSpace(key)
    ? new KeywordTriager()
    : new ClaudeTriager(new AnthropicClient(new ClientOptions { ApiKey = key }).AsIChatClient("claude-haiku-5-5", 1024));
var service = new TriageService(triager, TimeProvider.System);

var cases = JsonSerializer.Deserialize<List<Case>>(File.ReadAllText(Path.Combine(root, "evals", "tickets.json")), JsonSerializerOptions.Web)!;
var rows = new List<(Case C, TriagedTicket T)>();
foreach (var c in cases) rows.Add((c, await service.TriageAsync(new TicketInput(c.Subject, c.Body, null), CancellationToken.None)));

double Acc(Func<(Case C, TriagedTicket T), bool> ok) => rows.Count(ok) / (double)rows.Count;
var category = Acc(r => r.T.Triage.Category == r.C.Category);
var priority = Acc(r => r.T.Triage.Priority == r.C.Priority);
var fraudRecall = rows.Where(r => r.C.Category == "Fraud").Average(r => r.T.Triage.Category == "Fraud" ? 1.0 : 0);

Console.WriteLine($"# TicketTriage evals — {triager.Name}\n");
Console.WriteLine("| Ticket | Expected | Got | |");
Console.WriteLine("|---|---|---|---|");
foreach (var (c, t) in rows)
    Console.WriteLine($"| {c.Subject} | {c.Category} {c.Priority} | {t.Triage.Category} {t.Triage.Priority} | {(t.Triage.Category == c.Category ? "✅" : "❌")} |");
Console.WriteLine($"\n**Category accuracy** {category:P0} · **Priority accuracy** {priority:P0} · **Fraud recall** {fraudRecall:P0}");

var pass = category >= 0.75 && fraudRecall >= 1.0;
Console.WriteLine(pass ? "\nQuality gate: PASSED" : "\nQuality gate: FAILED (category ≥ 75%, fraud recall = 100%)");
return pass ? 0 : 1;

static string FindRoot()
{
    var d = new DirectoryInfo(AppContext.BaseDirectory);
    while (d is not null && !Directory.Exists(Path.Combine(d.FullName, "evals"))) d = d.Parent;
    return d?.FullName ?? throw new DirectoryNotFoundException("evals folder not found");
}

internal sealed record Case(string Subject, string Body, string Category, string Priority);
