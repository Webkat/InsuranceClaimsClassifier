# Insurance Claims Classifier

An AI-powered REST API that classifies insurance claims using [Claude](https://www.anthropic.com/claude) (Anthropic).
Built with **.NET 8** and designed around real-world insurance domain knowledge.

## What it does

Send a free-text claim description → get back:

- **Claim type** (car accident, theft, personal injury, etc.)
- **Complexity level** (simple / medium / complex) for routing to the right caseworker
- **Fraud risk assessment** based on rule-based pattern detection
- **AI reasoning** explaining why the claim was classified as it was
- **Confidence score** (0.0 – 1.0)
- **Business event** published to RabbitMQ for downstream BI and audit

## Example

**Request**
```json
POST /api/claims/classify
{
  "description": "I was rear-ended at a red light on the highway yesterday. My car has significant bumper damage and I have neck pain. The other driver admitted fault at the scene.",
  "customerId": "C-10042",
  "policyNumber": "AL-2024-88721"
}
```

**Response**
```json
{
  "classificationId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "classifiedAt": "2025-04-01T10:22:00Z",
  "claimType": "CarAccident",
  "complexity": "Medium",
  "summary": "Rear-end collision with admitted fault, vehicle damage and personal injury reported.",
  "reasoning": "The claim involves both vehicle damage and a personal injury component (neck pain), which elevates complexity beyond Simple. Fault was admitted at the scene, reducing liability ambiguity, but the injury element requires medical follow-up before settlement.",
  "confidenceScore": 0.94,
  "fraudAssessment": {
    "isFlagged": false,
    "riskLevel": "Low",
    "flaggedReasons": []
  }
}
```

## Architecture

```
HTTP Client
    │
    ▼
ClaimsController (.NET 8 Web API)
    │
    ▼
ClassificationService
    ├── AnthropicClient → Claude API (AI classification)
    └── FraudDetectionService (rule-based parallel check)
    │
    ▼
ResultAggregator
    │
    ▼
RabbitMqEventLogService → RabbitMQ (business event)
```

## Tech stack

| Layer | Technology |
|---|---|
| API | .NET 8 Web API |
| AI | Anthropic Claude (claude-sonnet) |
| Messaging | RabbitMQ via `RabbitMQ.Client` |
| Docs | Swagger / OpenAPI |
| CI/CD | GitHub Actions (see `.github/workflows/`) |

## Getting started

### Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- An [Anthropic API key](https://console.anthropic.com/)
- RabbitMQ (optional — the app falls back gracefully to local logging)

### Run locally

```bash
# Clone the repository
git clone https://github.com/YOUR_USERNAME/InsuranceClaimsClassifier.git
cd InsuranceClaimsClassifier

# Add your API key (never commit this — use user secrets in development)
dotnet user-secrets set "Anthropic:ApiKey" "sk-ant-..."

# Run
dotnet run
```

Navigate to `https://localhost:5001` to open the Swagger UI.

### Using Docker

```bash
docker build -t claims-classifier .
docker run -p 5000:8080 -e Anthropic__ApiKey=sk-ant-... claims-classifier
```

## Configuration

All settings are in `appsettings.json`. In development, use [.NET User Secrets](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets) to store the API key:

```bash
dotnet user-secrets set "Anthropic:ApiKey" "YOUR_KEY"
```

| Key | Description | Default |
|---|---|---|
| `Anthropic:ApiKey` | Your Anthropic API key | _(required)_ |
| `Anthropic:Model` | Claude model to use | `claude-sonnet-4-20250514` |
| `RabbitMq:HostName` | RabbitMQ host | `localhost` |
| `RabbitMq:ExchangeName` | Exchange name | `insurance.events` |

## Project structure

```
InsuranceClaimsClassifier/
├── Controllers/
│   └── ClaimsController.cs       # API endpoint
├── Services/
│   ├── ClassificationService.cs  # Orchestration + prompt engineering
│   └── FraudDetectionService.cs  # Rule-based fraud checks
├── Infrastructure/
│   ├── AnthropicClient.cs        # HTTP wrapper for Claude API
│   └── RabbitMqEventLogService.cs # Business event publishing
├── Models/
│   └── ClaimModels.cs            # Request/response records + enums
└── Program.cs                    # DI registration + middleware
```

## Design decisions

**Why rule-based fraud detection alongside AI?**  
AI models are excellent at understanding language and context but can be inconsistent on structured rule evaluation. Combining deterministic rules (keyword matching, field validation) with AI classification gives the best of both worlds — explainability and nuance.

**Why RabbitMQ?**  
Every classification is a meaningful business event. Publishing to RabbitMQ allows downstream systems (BI, case management, fraud analytics) to consume events independently without coupling them to this service.

**Why structured JSON prompts?**  
Prompting Claude to return a strict JSON schema with explicit enum values makes the AI output reliably parseable without brittle regex. The system prompt includes chain-of-thought instructions for the reasoning field to improve classification quality.

---

Built by [Kasper Engberg](https://github.com/YOUR_USERNAME) · .NET 8 · Anthropic Claude
