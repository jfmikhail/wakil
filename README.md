# Wakil — وكيل

Multi-tenant AI customer-service agent SaaS demo.

Each business signs up, picks its type (clinic / restaurant / store), uploads PDF
knowledge files, defines available slots, and gets a public chat link where its own
isolated agent answers customers and books slots — Arabic and English.

## Stack
- **Backend:** ASP.NET Core 8, Clean Architecture (Domain / Application / Infrastructure / Api), CQRS with MediatR, EF Core (repository interfaces in Application, implementations in Infrastructure, DbContext as Unit of Work)
- **Frontend:** Angular 18 (AR/EN, RTL, dark mode)
- **DB:** PostgreSQL in production (Npgsql), SQLite for local dev fallback
- **LLM:** optional per-tenant Gemini API key (gemini-2.0-flash) for natural phrasing over retrieved PDF chunks; deterministic retrieval + booking flow works without a key
- **Dev orchestration:** .NET Aspire (AppHost spins up Postgres in Docker and wires the API)
- **Deploy:** Docker on Render (free tier)

## Run locally (Aspire, needs Docker)
```
dotnet run --project aspire/Wakil.AppHost
```

## Run locally (plain)
```
cd client && npm install && npx ng build && cd ..
dotnet run --project src/Wakil.Api   # uses wakil.db SQLite
```

## Structure
```
src/Wakil.Domain          entities
src/Wakil.Application     CQRS features, repository interfaces, agent logic
src/Wakil.Infrastructure  EF Core, repositories, PdfPig extractor, Gemini client
src/Wakil.Api             endpoints, cookie auth, static Angular host
aspire/                   AppHost + ServiceDefaults
client/                   Angular app
```
