using TicketTriage.Core;

namespace TicketTriage.Tests;

public class RedactionAndPolicyTests
{
    [Fact]
    public void Personal_data_is_redacted_before_leaving_the_service()
    {
        var r = PiiRedactor.Redact("Sou Ana, CPF 529.982.247-25, CNPJ 11.222.333/0001-81, email ana@mail.com, cel (11) 98765-4321, cartão 4111 1111 1111 1111.");

        r.Text.Should().NotContain("529.982").And.NotContain("ana@mail.com").And.NotContain("98765").And.NotContain("4111 1111");
        r.Found.Should().BeEquivalentTo("CPF", "CNPJ", "EMAIL", "TELEFONE", "CARTAO");
    }

    [Fact]
    public void Card_like_numbers_failing_luhn_are_not_redacted_as_cards()
    {
        PiiRedactor.Luhn("4111111111111111").Should().BeTrue();
        PiiRedactor.Luhn("4111111111111112").Should().BeFalse();
        PiiRedactor.Redact("pedido 1234 5678 9012 3456").Found.Should().NotContain("CARTAO");
    }

    private static TriageResult Model(string category = "Payments", string priority = "P3", double confidence = 0.9, string reply = "Olá!") =>
        new(category, priority, "neutral", "pt", "resumo", reply, confidence);

    [Fact]
    public void Fraud_keywords_override_the_model_and_require_a_human()
    {
        var (r, state, notes) = TriagePolicy.Apply(Model("Payments", "P4"), "Caí num golpe", "fizeram um pix");

        r.Category.Should().Be("Fraud");
        r.Priority.Should().Be("P2");
        state.Should().Be(TicketState.NeedsHumanReview);
        notes.Should().HaveCount(2);
    }

    [Fact]
    public void Outage_signals_raise_priority_to_p1()
    {
        var (r, state, _) = TriagePolicy.Apply(Model(priority: "P3"), "Urgente", "O checkout está fora do ar para todos os clientes");

        r.Priority.Should().Be("P1");
        state.Should().Be(TicketState.NeedsHumanReview);
    }

    [Fact]
    public void Low_confidence_unknown_category_and_pii_in_reply_are_handled()
    {
        var (r, state, notes) = TriagePolicy.Apply(Model("Banana", confidence: 0.3, reply: "Enviamos para ana@mail.com"), "x", "y");

        r.Category.Should().Be("Other");
        r.SuggestedReply.Should().NotContain("ana@mail.com");
        state.Should().Be(TicketState.NeedsHumanReview);
        notes.Should().Contain(n => n.Contains("Low confidence"));
    }

    [Fact]
    public void Confident_routine_ticket_goes_straight_to_the_team_queue()
    {
        var (r, state, notes) = TriagePolicy.Apply(Model("Billing", "P3"), "Cobrança duplicada", "fui cobrado duas vezes");

        state.Should().Be(TicketState.AwaitingAgent);
        notes.Should().BeEmpty();
        Categories.Queues[r.Category].Should().Be("finance");
    }
}
