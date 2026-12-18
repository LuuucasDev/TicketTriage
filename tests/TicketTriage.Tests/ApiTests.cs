using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TicketTriage.Tests;

public class ApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Ticket_is_redacted_triaged_and_counted_in_its_queue()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/tickets",
            new { subject = "Não reconheço uma compra", body = "Meu cartão 4111 1111 1111 1111 teve uma compra que não fiz. Email: joao@x.com", channel = "chat" },
            TestContext.Current.CancellationToken);
        var ticket = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        ticket.GetProperty("redactedBody").GetString().Should().Contain("[CARTAO]").And.Contain("[EMAIL]");
        ticket.GetProperty("queue").GetString().Should().Be("fraud-team");
        ticket.GetProperty("state").GetString().Should().Be("NeedsHumanReview");

        var queues = await _client.GetFromJsonAsync<JsonElement>("/api/v1/queues", TestContext.Current.CancellationToken);
        queues.EnumerateArray().Should().Contain(q => q.GetProperty("queue").GetString() == "fraud-team");
    }

    [Fact]
    public async Task Empty_ticket_is_rejected() =>
        (await _client.PostAsJsonAsync("/api/v1/tickets", new { subject = "", body = "" }, TestContext.Current.CancellationToken))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
}
