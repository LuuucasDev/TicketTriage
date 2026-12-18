using System.ComponentModel;
using System.Text.Json.Serialization;

namespace TicketTriage.Core;

public sealed record TicketInput(string Subject, string Body, string? Channel);

public static class Categories
{
    public static readonly string[] All = ["Payments", "Billing", "AccountAccess", "Bug", "FeatureRequest", "Fraud", "Other"];

    public static readonly IReadOnlyDictionary<string, string> Queues = new Dictionary<string, string>
    {
        ["Payments"] = "payments-ops", ["Billing"] = "finance", ["AccountAccess"] = "identity", ["Bug"] = "engineering",
        ["FeatureRequest"] = "product", ["Fraud"] = "fraud-team", ["Other"] = "general",
    };
}

[Description("Triagem de um chamado de suporte de uma empresa de pagamentos.")]
public sealed record TriageResult(
    [property: Description("Uma de: Payments, Billing, AccountAccess, Bug, FeatureRequest, Fraud, Other.")] string Category,
    [property: Description("P1 (muitos clientes ou dinheiro bloqueado agora), P2 (cliente impedido de operar), P3 (problema com contorno), P4 (dúvida/sugestão).")] string Priority,
    [property: Description("negative, neutral ou positive.")] string Sentiment,
    [property: Description("Idioma do chamado (pt, en, es...).")] string Language,
    [property: Description("Resumo de uma frase para o agente.")] string Summary,
    [property: Description("Rascunho de resposta ao cliente, empático e objetivo, no idioma do cliente, sem prometer prazos ou valores não informados.")] string SuggestedReply,
    [property: Description("Confiança na classificação, de 0 a 1.")] double Confidence);

[JsonConverter(typeof(JsonStringEnumConverter<TicketState>))]
public enum TicketState
{
    AwaitingAgent,
    NeedsHumanReview,
}

public sealed record TriagedTicket(
    Guid Id, string Subject, string RedactedBody, IReadOnlyList<string> PiiFound, TriageResult Triage,
    string Queue, TicketState State, IReadOnlyList<string> PolicyNotes, string TriagedBy, DateTimeOffset CreatedAt);

public interface ITriager
{
    string Name { get; }
    Task<TriageResult> TriageAsync(string subject, string redactedBody, CancellationToken ct);
}
