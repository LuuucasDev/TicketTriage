namespace TicketTriage.Core;

/// <summary>
/// Business rules applied AFTER the model: they can only make handling more careful, never less.
/// </summary>
public static class TriagePolicy
{
    public const double MinConfidence = 0.6;
    private static readonly string[] FraudSignals = ["golpe", "fraude", "não reconheço", "nao reconheco", "clonado", "invadida", "hacked", "scam", "fraud"];
    private static readonly string[] OutageSignals = ["fora do ar", "nenhum cliente", "todos os clientes", "parou tudo", "is down", "outage"];

    public static (TriageResult Result, TicketState State, IReadOnlyList<string> Notes) Apply(TriageResult r, string subject, string body)
    {
        var notes = new List<string>();
        var text = $"{subject} {body}".ToLowerInvariant();
        var category = Categories.All.Contains(r.Category) ? r.Category : "Other";
        var priority = r.Priority is "P1" or "P2" or "P3" or "P4" ? r.Priority : "P3";
        if (category != r.Category) notes.Add($"Unknown category '{r.Category}' mapped to Other.");

        if (FraudSignals.Any(text.Contains) && category != "Fraud")
        {
            notes.Add("Fraud keywords found: escalated to the fraud team.");
            category = "Fraud";
        }
        if (category == "Fraud" && priority is "P3" or "P4")
        {
            notes.Add("Fraud tickets are at least P2.");
            priority = "P2";
        }
        if (OutageSignals.Any(text.Contains) && priority != "P1")
        {
            notes.Add("Possible outage affecting many customers: raised to P1.");
            priority = "P1";
        }

        // The draft reply must never echo personal data back.
        var reply = PiiRedactor.Redact(r.SuggestedReply);
        if (reply.Found.Count > 0) notes.Add("Personal data removed from the suggested reply.");

        var needsHuman = r.Confidence < MinConfidence || category == "Fraud" || priority == "P1";
        if (r.Confidence < MinConfidence) notes.Add($"Low confidence ({r.Confidence:0.00}).");

        var result = r with { Category = category, Priority = priority, SuggestedReply = reply.Text, Confidence = Math.Clamp(r.Confidence, 0, 1) };
        return (result, needsHuman ? TicketState.NeedsHumanReview : TicketState.AwaitingAgent, notes);
    }
}
