using Microsoft.Extensions.AI;
using TicketTriage.Core;

namespace TicketTriage.Tests;

public class ServiceTests
{
    [Fact]
    public async Task Claude_receives_only_redacted_text_and_result_is_routed()
    {
        var chat = new StubChatClient("""{"category":"Payments","priority":"P2","sentiment":"negative","language":"pt","summary":"PIX não chegou","suggestedReply":"Olá! Vamos verificar seu PIX.","confidence":0.92}""");
        var service = new TriageService(new ClaudeTriager(chat), TimeProvider.System);

        var ticket = await service.TriageAsync(new TicketInput("PIX não chegou", "Meu CPF é 529.982.247-25 e o PIX sumiu", "email"), TestContext.Current.CancellationToken);

        ticket.Queue.Should().Be("payments-ops");
        ticket.State.Should().Be(TicketState.AwaitingAgent);
        ticket.PiiFound.Should().Contain("CPF");
        string.Join("\n", chat.LastMessages.Select(m => m.Text)).Should().NotContain("529.982.247-25").And.Contain("[CPF]");
    }

    [Fact]
    public async Task List_orders_by_priority()
    {
        var service = new TriageService(new KeywordTriager(), TimeProvider.System);
        await service.TriageAsync(new TicketInput("Sugestão", "seria bom ter modo escuro", null), TestContext.Current.CancellationToken);
        await service.TriageAsync(new TicketInput("Conta invadida", "minha conta foi invadida", null), TestContext.Current.CancellationToken);

        service.List(null)[0].Triage.Category.Should().Be("Fraud");
    }

    private sealed class StubChatClient(string json) : IChatClient
    {
        public IReadOnlyList<ChatMessage> LastMessages { get; private set; } = [];

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            LastMessages = messages.ToList();
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, json)));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}
