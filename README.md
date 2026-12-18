<div align="center">

# 🎫 TicketTriage

**AI support triage for a payments company. It strips personal data, classifies the ticket, sets priority, drafts a reply and routes it to the right team, with business rules that can only make handling safer.**

[![CI](https://github.com/LuuucasDev/TicketTriage/actions/workflows/ci.yml/badge.svg)](https://github.com/LuuucasDev/TicketTriage/actions/workflows/ci.yml)
![.NET](https://img.shields.io/badge/.NET-10_LTS-512BD4?logo=dotnet)
![Claude](https://img.shields.io/badge/AI-Claude_(Anthropic)-D97757)
![LGPD](https://img.shields.io/badge/PII-redacted_before_LLM-2E7D32)
![License](https://img.shields.io/badge/license-MIT-blue)

</div>

---

## Pipeline

```mermaid
flowchart LR
    T([Ticket: e-mail · chat · form]) --> R[PII redaction<br/>CPF · CNPJ · e-mail · phone · card Luhn]
    R --> C[Claude<br/>category · priority · sentiment<br/>summary · draft reply]
    C --> P[TriagePolicy<br/>guardrails]
    P -->|confident, routine| Q[Team queue<br/>payments-ops · finance · identity · ...]
    P -->|fraud · P1 · low confidence| H[👤 Needs human review]
```

### Why the guardrails matter

The model is good at reading intent, but some decisions should not depend on it alone. `TriagePolicy` runs **after** the model and can only **escalate**, never downgrade:

| Rule | Effect |
|---|---|
| Fraud words ("golpe", "não reconheço", "clonado", "invadida"…) | Category forced to **Fraud** and routed to `fraud-team` |
| Fraud ticket marked P3/P4 | Raised to **P2** |
| Outage words ("fora do ar", "todos os clientes"…) | Raised to **P1** |
| Fraud, P1 or confidence < 0.6 | **NeedsHumanReview**: no auto-reply |
| Unknown category from the model | Mapped to **Other** and noted |
| Personal data in the draft reply | Removed before saving |

Every rule that fires is listed in `policyNotes`, so agents see *why* a ticket was escalated.

### Privacy (LGPD/GDPR)

Subject and body are redacted **before** the LLM call. CPF, CNPJ, e-mails, Brazilian phone numbers and card numbers are replaced with `[CPF]`, `[CNPJ]`, `[EMAIL]`, `[TELEFONE]` and `[CARTAO]`. Card detection uses the **Luhn checksum**, so order numbers aren't mistaken for cards. A test asserts that the raw CPF never appears in the prompt.

## Example

```http
POST /api/v1/tickets
{ "subject": "Não reconheço uma compra", "body": "Meu cartão 4111 1111 1111 1111 teve uma compra que não fiz. Email: joao@x.com" }
```

```jsonc
// response with Claude enabled (summary and reply abbreviated)
{
  "redactedBody": "Meu cartão [CARTAO] teve uma compra que não fiz. Email: [EMAIL]",
  "piiFound": ["EMAIL", "CARTAO"],
  "triage": { "category": "Fraud", "priority": "P2", "sentiment": "negative", "summary": "…", "suggestedReply": "…", "confidence": 0.93 },
  "queue": "fraud-team",
  "state": "NeedsHumanReview",
  "policyNotes": [],
  "triagedBy": "claude"
}
```

## 📏 Evaluation

`dotnet run --project src/TicketTriage.Evals` classifies 18 labeled tickets ([`evals/tickets.json`](evals/tickets.json)) and reports accuracy. CI runs it as a **quality gate**: category accuracy ≥ 75% and **fraud recall must be 100%**. With the `ANTHROPIC_API_KEY` secret it evaluates Claude; otherwise it evaluates the keyword baseline.

Keyword baseline (offline):

| Metric | Result |
|---|---|
| Category accuracy | 83% |
| Priority accuracy | 61% |
| Fraud recall | 100% |

The baseline's misses are typical of keyword matching. "Seria ótimo poder agendar cobranças recorrentes" is a **feature request**, not Billing. "Sistema fora do ar" mentions no payment word. Fixing those cases is exactly the job of the model, and the eval measures whether it does.

## 🚀 Run it

```bash
git clone https://github.com/LuuucasDev/TicketTriage.git && cd TicketTriage
ANTHROPIC_API_KEY=sk-ant-... docker compose up --build    # without the key, the keyword baseline is used
```

API reference (Scalar): **http://localhost:8080**

| Method | Route | Description |
|---|---|---|
| `POST` | `/api/v1/tickets` | Redact → triage → policy → route |
| `GET` | `/api/v1/tickets?queue=` | Tickets ordered by priority |
| `GET` | `/api/v1/tickets/{id}` | Single ticket |
| `GET` | `/api/v1/queues` | Workload per team: open, P1, needs human |

## 🧪 Tests

`dotnet test`: 10 tests.

- **PII redaction:** every type, plus Luhn false positives.
- **Policy rules:** fraud override, outage escalation, low confidence, unknown category, PII in the reply.
- **What Claude receives:** with a stubbed `IChatClient`, the test asserts the prompt has `[CPF]` and never the real number.
- **Ordering and the HTTP API:** queue ordering and end-to-end calls.

## 🛠️ Tech stack

**.NET 10 (LTS)** · ASP.NET Core Minimal APIs · **Anthropic C# SDK** + **Microsoft.Extensions.AI** (structured output) · source-generated Regex · OpenAPI + Scalar · xUnit v3 · Docker · GitHub Actions (tests + eval gate)

## 🗺️ Roadmap

- [ ] Ingest from e-mail (IMAP) and Zendesk/Freshdesk webhooks
- [ ] Retrieve similar resolved tickets to ground the suggested reply (RAG)
- [ ] Agent feedback loop ("was the category right?") feeding the eval set
- [ ] Persistent storage (PostgreSQL) and SLA timers per priority

## 📄 License

MIT. See [LICENSE](LICENSE).

---

<div align="center">
Built by <a href="https://github.com/LuuucasDev">Lucas Alves</a> · Back-end engineer (C#/.NET, Python)
</div>
