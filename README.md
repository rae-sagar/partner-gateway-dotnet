# Partner Integration Gateway

A payment gateway in ASP.NET Core. Shops call one API, and the gateway talks to several payment partners, each with its own format. It prevents duplicate charges, and switches to another partner only when that is safe.

The payment partners are fake and no real money moves.

## Why I built it

To build a gateway template with necessary validations.

## How it works

```mermaid
flowchart LR
    Shop -->|"POST /payments"| API["Gateway API"]
    API --> Redis[("Redis")]
    API --> Router["Payment router"]
    Router --> R1["Circuit breaker + retries"] --> Rest["REST partner (JSON)"]
    Router --> R2["Circuit breaker + retries"] --> Soap["SOAP partner (XML)"]
    Rest -.->|"signed webhook"| API
```

In the demo, you play the partner by sending the signed webhook yourself.

| Project | Responsibility |
|---|---|
| `Gateway.Core` | Payment rules, statuses and the decision to switch partner. No network code. |
| `Gateway.Infrastructure` | REST and SOAP adapters, Polly policies, Redis stores, webhook signatures. |
| `Gateway.Api` | HTTP endpoints and configuration. |
| `partners/` | Two small fake partners. |

## Run it

You need Docker.

```bash
docker compose up -d --build
```

Send a payment (Bash or Git Bash):

```bash
curl -X POST http://localhost:5100/payments \
  -H "Idempotency-Key: order-1001" \
  -H "Content-Type: application/json" \
  -d '{"amount":1050,"currency":"USD"}'
```

Or in PowerShell:

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5100/payments -Headers @{ "Idempotency-Key" = "order-1001" } -ContentType "application/json" -Body '{"amount":1050,"currency":"USD"}'
```

Amounts are in the smallest unit, so `1050` is $10.50.

### Things to try

Use a new `Idempotency-Key` each time, except for the first one.

| Try this | What happens |
|---|---|
| Send the same key again | Same payment id, and no second charge |
| Amount `5000` | The partner declines it: `Failed` |
| Amount `7000` | The REST partner crashes, so the result is unknown: `Pending` |
| `docker compose stop rest-partner`, then pay | `Paid`, by the SOAP partner |

## Design decisions

**Switch partner only when nothing was sent.** After a timeout, the first partner may already have charged the customer. Switching could charge them twice, so the payment stays `Pending` instead.

| Result | Retry | Switch partner | Payment status |
|---|---|---|---|
| Approved | No | No | Paid |
| Declined | No | No | Failed |
| Unavailable (could not connect) | Yes | Yes | Failed if every partner is down |
| Unsupported currency | No | Yes | Failed if no partner supports it |
| Unknown (timeout, server error) | No | No | Pending |

**Adapters keep partner formats out of the core.** Adding the SOAP partner did not change any business rule.

**Idempotency keys are claimed in one atomic step.** Redis `SET NX` means that only one of several simultaneous requests can win.

**The circuit breaker is outside the retries.** When a partner is down, the gateway skips it at once instead of retrying first.

**Webhooks are checked in three ways.** An HMAC-SHA256 signature proves the sender, a timestamp limits how long a copied message works, and an event id stops repeats. The signature comparison takes constant time.

**Only a pending payment can change.** The rule is enforced inside a Redis transaction, so it also holds when two messages arrive together.

## Known limits

- **Payment status is stored in Redis.** I kept Redis to keep the project small. A real gateway should store payments in a durable database such as PostgreSQL, with a history of every change, and use Redis only for short-lived data. Payments are behind `IPaymentStore`, so that change means adding one class.
- **Pending payments depend on the webhook.** A real gateway would also ask the partner for the status if no webhook arrives.
- **A webhook is not matched to the partner that handled the payment.**
- **Reusing a key with a different amount** returns the first answer instead of an error.
- **Circuit breakers live in memory,** so each running copy of the gateway has its own.
- **There is no login for shops.** A real API would need authentication and rate limits.

## Run the tests

You need the .NET 10 SDK and Docker.

```bash
docker compose up -d redis
dotnet test
```

## Built with

ASP.NET Core 10, Polly, Redis, xUnit, Docker Compose, GitHub Actions
