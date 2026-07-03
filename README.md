# DeveloperStore — Sales API

## Overview

This project is the DeveloperStore Sales API, built on an Ambev/.NET 8 evaluation template
that already provides authentication and user management. The work here adds a complete Sales
bounded context on top of that template: a CRUD API for sales records, with quantity-based
discount rules enforced in the domain, domain events dispatched via Rebus (in-memory transport)
after persistence, an audit log stored in MongoDB, and the External Identities pattern that
snapshots customer, branch, and product names at sale time rather than joining across contexts.

---

## How to Run

### Prerequisites

- .NET 8 SDK
- Docker Desktop

### 1. Start the infrastructure

From the repository root:

```bash
docker compose -f template/backend/docker-compose.yml -f template/backend/docker-compose.override.yml up -d \
  ambev.developerevaluation.database \
  ambev.developerevaluation.nosql
```

This starts:
- **PostgreSQL 13** on `localhost:5432` — stores sales and users
- **MongoDB 8.0** on `localhost:27017` — stores domain event audit records

Default credentials (same for both):

| Setting  | Value               |
|----------|---------------------|
| Username | `developer`         |
| Password | `ev@luAt10n`        |
| PG DB    | `developer_evaluation` |
| Mongo DB | `developer_evaluation` |

### 2. Run the API

```bash
cd template/backend
dotnet run --project src/Ambev.DeveloperEvaluation.WebApi
```

Migrations are applied automatically on startup. Swagger UI is available at:

```
https://localhost:7181/swagger
```

(The exact port is printed in the terminal on startup.)

---

## How to Test

### Automated tests

```bash
cd template/backend
dotnet test Ambev.DeveloperEvaluation.sln
```

Expected output: **101 tests passing, 0 failing** (83 unit · 10 functional · 8 integration).

The integration and functional suites spin up real PostgreSQL and MongoDB containers via
Testcontainers — Docker must be running.

### Manual tests via Swagger

Open `/swagger` after starting the API. Key flows to exercise:

| Flow | Endpoint |
|------|----------|
| Create sale | `POST /api/sales` |
| Get by ID | `GET /api/sales/{id}` |
| List with filters | `GET /api/sales?_page=1&_size=10&_order=saleDate desc` |
| Update sale | `PUT /api/sales/{id}` |
| Cancel sale | `PATCH /api/sales/{id}/cancel` |
| Cancel item | `PATCH /api/sales/{id}/items/{itemId}/cancel` |

---

## Architecture

The solution follows Clean Architecture with four concentric layers. Dependencies point inward;
the domain has no reference to any framework.

```
+----------------------------------------------------------+
|  WebApi  (HTTP, controllers, request/response mapping)   |
+----------------------------------------------------------+
|  Application  (use cases, MediatR handlers, validators)  |
+----------------------------------------------------------+
|  Domain  (aggregates, entities, events, repositories)    |
+----------------------------------------------------------+
|  ORM / IoC / Common  (EF Core, DI, cross-cutting)        |
+----------------------------------------------------------+
```

| Project | Layer | Role |
|---------|-------|------|
| `Ambev.DeveloperEvaluation.Domain` | Domain | Aggregates, domain events, repository contracts |
| `Ambev.DeveloperEvaluation.Application` | Application | MediatR commands/queries, validators, profiles |
| `Ambev.DeveloperEvaluation.ORM` | Infrastructure | EF Core DbContext, mappings, migrations, repos |
| `Ambev.DeveloperEvaluation.IoC` | Composition | DI wiring via module initializers |
| `Ambev.DeveloperEvaluation.WebApi` | Presentation | ASP.NET controllers, Swagger, middleware |
| `Ambev.DeveloperEvaluation.Common` | Cross-cutting | JWT, hashing, validation pipeline, health checks |

---

## Sales Context

### External Identities and denormalization

Sales exist in their own bounded context. Customer, Branch, and Product each live in
separate contexts with their own lifecycles and storage. Rather than holding foreign keys
and joining at query time, the Sale aggregate stores the names as they were at the moment
of the transaction.

This is the **External Identities pattern with denormalization**: `CustomerExternalId` and
`CustomerName` both live on `Sale`. The Id allows cross-context lookups when necessary;
the Name is the business truth about what was sold to whom. A customer renaming their
company months later does not retroactively alter past receipts — exactly the correct behaviour.

The same principle applies to `BranchExternalId`/`BranchName` and to
`ProductExternalId`/`ProductName` on each `SaleItem`.

### Aggregate boundary

`SaleItem` is an entity inside the `Sale` aggregate, not an aggregate root in its own
right. A line item has no meaningful existence outside its sale: cancelling an item
requires recomputing the sale total; adding an item requires checking the sale is not
already cancelled. The invariants cross both objects, so a single root controls them.
`Sale` exposes `CancelItem(itemId)` rather than letting callers touch items directly.

### Discount rules

Discount tiers are an invariant of the line item, enforced in `SaleItem.ApplyDiscountRules()`
called from the constructor. The rule cannot be bypassed regardless of which command creates
the item.

| Quantity | Discount | Notes |
|----------|----------|-------|
| < 4 | 0% | No discount |
| 4–9 | 10% | |
| 10–20 | 20% | |
| > 20 | — | `DomainException` — not allowed |

`TotalAmount` per item = `UnitPrice × Quantity × (1 − Discount)`

Sale `TotalAmount` = sum of non-cancelled item totals, recomputed by the aggregate on every change.

### Domain events

Four domain events are raised by the aggregate and dispatched after each successful
`SaveChangesAsync` via **Rebus** (in-memory transport):

| Event | Raised by |
|-------|-----------|
| `SaleCreatedEvent` | `Sale.Create()` |
| `SaleModifiedEvent` | `Sale.Update()` |
| `SaleCancelledEvent` | `Sale.Cancel()` |
| `ItemCancelledEvent` | `Sale.CancelItem()` |

Each event is handled by a dedicated `IHandleMessages<T>` handler that logs the event and
writes an audit record to MongoDB (`developer_evaluation.saleEventAudit`). MongoDB writes
are non-fatal: failures are caught and logged without breaking the main request flow.

The in-memory Rebus transport is production-ready to swap for RabbitMQ or any other
transport by changing a single line in `InfrastructureModuleInitializer`.

### Pagination, filtering, and sorting

`GET /api/sales` accepts:

| Parameter | Type | Default | Description |
|-----------|------|---------|-------------|
| `_page` | int | 1 | Page number (1-based) |
| `_size` | int | 10 | Items per page (max 100) |
| `_order` | string | `saleDate desc` | e.g. `"totalAmount desc, saleDate asc"` |
| `_minSaleDate` | datetime | — | Lower bound on sale date (inclusive) |
| `_maxSaleDate` | datetime | — | Upper bound on sale date (inclusive) |
| `saleNumber` | string | — | Supports `*` wildcards: `SALE*`, `*001`, `*AL*` |
| `customerExternalId` | guid | — | Exact match |
| `branchExternalId` | guid | — | Exact match |
| `cancelled` | bool | — | Filter by cancellation status |

### API response conventions

All responses use the envelope format:

```json
{ "success": true, "message": "...", "data": { ... } }
```

Paginated list responses:

```json
{
  "data": [ ... ],
  "totalItems": 42,
  "currentPage": 1,
  "totalPages": 5
}
```

Error responses:

```json
{
  "type": "ResourceNotFound",
  "error": "Resource not found",
  "detail": "Sale with ID 00000000-... not found."
}
```

Machine-readable `type` values: `ValidationError`, `BusinessRuleViolation`, `ResourceNotFound`.

---

## API Reference

| Verb | Route | Status | Description |
|------|-------|--------|-------------|
| POST | `/api/sales` | 201 | Create sale (returns Location header) |
| GET | `/api/sales/{id}` | 200 / 404 | Get sale by ID |
| GET | `/api/sales` | 200 | Paginated list with filters |
| PUT | `/api/sales/{id}` | 200 / 404 | Replace sale data and items |
| PATCH | `/api/sales/{id}/cancel` | 200 / 400 | Cancel sale (400 if already cancelled) |
| PATCH | `/api/sales/{id}/items/{itemId}/cancel` | 200 / 404 | Cancel a single line item |

Full schemas are in Swagger at `/swagger`.

---

## Tech Stack

| Component | Technology |
|-----------|-----------|
| Runtime | .NET 8 |
| Web framework | ASP.NET Core 8 |
| Database | PostgreSQL 13 (EF Core 8 + Npgsql 8) |
| Event audit | MongoDB 8.0 (MongoDB.Driver 3.x) |
| Messaging | Rebus 8.x (in-memory transport) |
| Mediator | MediatR 12.4.1 |
| Validation | FluentValidation 11.10.0 |
| Mapping | AutoMapper 13.0.1 |
| Auth | JWT Bearer |
| API docs | Swashbuckle / Swagger |
| Unit tests | xUnit + NSubstitute + FluentAssertions + Bogus |
| Integration tests | Testcontainers (PostgreSQL + MongoDB) |
