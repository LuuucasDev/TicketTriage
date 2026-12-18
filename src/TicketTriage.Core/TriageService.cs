using System.Collections.Concurrent;

namespace TicketTriage.Core;

public sealed class TriageService(ITriager triager, TimeProvider clock)
{
    private readonly ConcurrentDictionary<Guid, TriagedTicket> _tickets = new();

    public async Task<TriagedTicket> TriageAsync(TicketInput input, CancellationToken ct)
    {
        var subject = PiiRedactor.Redact(input.Subject);
        var body = PiiRedactor.Redact(input.Body);
        var raw = await triager.TriageAsync(subject.Text, body.Text, ct);
        var (result, state, notes) = TriagePolicy.Apply(raw, subject.Text, body.Text);

        var ticket = new TriagedTicket(Guid.CreateVersion7(), subject.Text, body.Text, subject.Found.Union(body.Found).ToList(), result,
            Categories.Queues[result.Category], state, notes, triager.Name, clock.GetUtcNow());
        _tickets[ticket.Id] = ticket;
        return ticket;
    }

    public IReadOnlyList<TriagedTicket> List(string? queue) =>
        _tickets.Values.Where(t => queue is null || t.Queue == queue)
            .OrderBy(t => t.Triage.Priority).ThenBy(t => t.CreatedAt).ToList();

    public TriagedTicket? Get(Guid id) => _tickets.GetValueOrDefault(id);
}
