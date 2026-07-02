# DeveloperStore — Sales API

## Overview

This project is the DeveloperStore Sales API, built on an Ambev/.NET 8 evaluation template
that already provides authentication and user management. The work here adds a complete Sales
bounded context on top of that template: a CRUD API for sales records, with quantity-based
discount rules enforced in the domain, domain events queued on the aggregate and dispatched
after persistence, and an External Identities pattern that snapshots customer, branch, and
product names at sale time rather than joining across contexts.

---

## How to Run

### Prerequisites

- .NET 8 SDK
- Docker Desktop

### 1. Start the database

From the repository root:

```bash
docker compose -f template/backend/docker-compose.yml up -d ambev.developerevaluation.database
```

This starts Postgres 13 on port 5432 with:

- Database: `developer_evaluation`
- Username: `developer`
- Password: `ev@luAt10n`

### 2. Configure the connection string

`template/backend/src/Ambev.DeveloperEvaluation.WebApi/appsettings.Development.json` should
contain:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=developer_evaluation;Username=developer;Password=ev@luAt10n"
  }
}
```

The file already committed uses this format. No additional environment variables are needed
for local development.

### 3. Apply migrations

```bash
cd template/backend
dotnet ef database update \
  --project src/Ambev.DeveloperEvaluation.ORM \
  --startup-project src/Ambev.DeveloperEvaluation.WebApi
```

This creates the `Users`, `Sales`, and `SaleItems` tables.

### 4. Run the API

```bash
cd template/backend
dotnet run --project src/Ambev.DeveloperEvaluation.WebApi
```

Swagger UI is available at: `https://localhost:5119/swagger` (or the port shown in terminal
output).

---

## How to Test

```bash
cd template/backend
dotnet test Ambev.DeveloperEvaluation.sln
```

Expected output: **82 tests passing, 0 failing**.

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

| Project                                  | Layer           | Role                                            |
|------------------------------------------|-----------------|-------------------------------------------------|
| `Ambev.DeveloperEvaluation.Domain`       | Domain          | Aggregates, domain events, repository contracts |
| `Ambev.DeveloperEvaluation.Application`  | Application     | MediatR commands/queries, validators, profiles  |
| `Ambev.DeveloperEvaluation.ORM`          | Infrastructure  | EF Core DbContext, mappings, migrations, repos  |
| `Ambev.DeveloperEvaluation.IoC`          | Composition     | DI wiring via module initializers               |
| `Ambev.DeveloperEvaluation.WebApi`       | Presentation    | ASP.NET controllers, Swagger, middleware        |
| `Ambev.DeveloperEvaluation.Common`       | Cross-cutting   | JWT, hashing, validation pipeline, health checks|

---

## Sales Context

### External Identities and denormalization

Sales exist in their own bounded context. Customer, Branch, and Product each live in
separate contexts with their own lifecycles and storage. Rather than holding foreign keys
and joining at query time — which would couple contexts, force cross-service calls, and
break when a customer name changes — the Sale aggregate stores the names as they were at
the moment of the transaction.

This is the External Identities pattern with denormalization: `CustomerExternalId` and
`CustomerName` both live on `Sale`. The Id allows cross-context lookups when necessary;
the Name is the business truth about what was sold to whom. A customer renaming their
company months later does not retroactively alter past receipts, which is exactly the
correct behavior.

The same principle applies to `BranchExternalId`/`BranchName` and to
`ProductExternalId`/`ProductName` on each `SaleItem`. There are no EF navigation
properties to `Customer`, `Branch`, or `Product` — those tables may not even exist in
this service.

### Aggregate boundary

`SaleItem` is an entity inside the `Sale` aggregate, not an aggregate root in its own
right. A line item has no meaningful existence outside its sale: you cannot cancel an
item without recomputing the sale total; you cannot add an item without checking the sale
is not already cancelled. The invariants cross the boundary of both objects, so they must
be controlled by a single root. `Sale` is that root. It exposes `CancelItem(itemId)`
rather than letting callers touch items directly.

`SaleItem`'s private constructor and the `internal` keyword ensure that only `Sale` can
create items, enforcing the aggregate boundary at compile time.

### Discount rules

The discount tiers are an invariant of the line item, not of the sale or of any service
layer. They live inside `SaleItem.ApplyDiscountRules()`, called from the constructor.
This means the rule cannot be bypassed regardless of which command or handler creates the
item. The handler passes a quantity and a unit price; the item decides its own discount.

### Domain events

Four domain events are defined:

| Event                | Raised by           |
|----------------------|---------------------|
| `SaleCreatedEvent`   | `Sale.Create()`     |
| `SaleModifiedEvent`  | `Sale.Update()`     |
| `SaleCancelledEvent` | `Sale.Cancel()`     |
| `ItemCancelledEvent` | `Sale.CancelItem()` |

Events are queued in a `List<object>` on `BaseEntity` (via `RaiseDomainEvent`) and
dispatched by `SaleRepository` after each successful `SaveChangesAsync` call, using
`ILogger.LogInformation` with structured fields (`EventType`, `SaleId`, `SaleNumber`).

The logger was chosen over a real message broker because the template has no Rebus or
MassTransit wiring. The event objects and the dispatch point (`SaleRepository`) are
structured so that replacing the logger call with `IBus.Publish()` or
`IMediator.Publish()` is a one-line change per method. In a production setup,
RabbitMQ via Rebus (already present in the docker-compose) would be the natural
replacement.

### Pagination, filter, and sort

`GET /api/sales` accepts the following query parameters:

| Parameter            | Type     | Default     | Description                                 |
|----------------------|----------|-------------|---------------------------------------------|
| `_page`              | int      | 1           | Page number (1-based)                       |
| `_size`              | int      | 10          | Items per page (max 100)                    |
| `_order`             | string   | `saleDate`  | Sort field (`saleDate` or `totalAmount`)    |
| `_orderDesc`         | bool     | `true`      | `true` = descending, `false` = ascending    |
| `saleNumber`         | string   | —           | Partial match on sale number                |
| `customerExternalId` | guid     | —           | Exact match on customer ID                  |
| `branchExternalId`   | guid     | —           | Exact match on branch ID                    |
| `cancelled`          | bool     | —           | Filter by cancellation status               |
| `minSaleDate`        | datetime | —           | Lower bound on sale date (inclusive)        |
| `maxSaleDate`        | datetime | —           | Upper bound on sale date (inclusive)        |

---

## Business Rules

| Condition                  | Discount | Notes                              |
|----------------------------|----------|------------------------------------|
| Quantity < 4               | 0%       | No discount                        |
| 4 <= Quantity < 10         | 10%      |                                    |
| 10 <= Quantity <= 20       | 20%      |                                    |
| Quantity > 20              | —        | `DomainException` — not allowed    |

`TotalAmount` per item = `UnitPrice * Quantity * (1 - Discount)`

Sale `TotalAmount` = sum of non-cancelled item totals, recomputed by the aggregate on
every item change.

---

## API Reference

Full request/response schemas are available in Swagger at `/swagger`.

| Verb    | Route                                    | Purpose                              |
|---------|------------------------------------------|--------------------------------------|
| POST    | `/api/sales`                             | Create a new sale (201 + Location)   |
| GET     | `/api/sales/{id}`                        | Get sale by ID                       |
| GET     | `/api/sales`                             | List sales with pagination/filter    |
| PUT     | `/api/sales/{id}`                        | Replace sale data and items          |
| PATCH   | `/api/sales/{id}/cancel`                 | Cancel the sale (idempotency: error if already cancelled) |
| PATCH   | `/api/sales/{id}/items/{itemId}/cancel`  | Cancel a single line item            |

All responses use the envelope format:

```json
{ "success": true, "message": "...", "data": { ... } }
```

Paginated list responses add `currentPage`, `totalPages`, and `totalCount` at the top
level.

---

## Trade-offs and Next Steps

**What was cut for time:**

- **Integration tests with Testcontainers.** The happy-path flows are covered by unit
  tests with NSubstitute mocks. A real integration suite spinning up Postgres in a
  container would catch mapping mismatches between the EF configuration and the domain
  model that mocks cannot surface.

- **Real event publishing.** Domain events are logged via `ILogger`. The docker-compose
  already includes RabbitMQ infrastructure; wiring Rebus `IBus.Publish()` in
  `SaleRepository` would be the next step.

- **Read projections.** The list endpoint queries the write model directly. For high
  read volume, a MongoDB read projection (also in the docker-compose) could be populated
  from the domain events, separating the read and write paths.

- **Optimistic concurrency.** The `Sale` entity has no row-version token. Concurrent
  updates would silently overwrite each other. Adding a `[Timestamp]` column and
  configuring EF's concurrency token is straightforward but was out of scope here.

- **Sale deletion.** The API supports cancel but not hard delete, which is the correct
  behaviour for financial records. A soft-delete via `Cancelled` is already in place.

---

## Tech Stack

| Component       | Version / Package                                      |
|-----------------|--------------------------------------------------------|
| Runtime         | .NET 8                                                 |
| Database        | PostgreSQL 13 (via Docker)                             |
| ORM             | Entity Framework Core 8.0.10 + Npgsql 8.0.8           |
| Mediator        | MediatR 12.4.1                                         |
| Validation      | FluentValidation 11.10.0                               |
| Mapping         | AutoMapper 13.0.1                                      |
| Auth            | JWT Bearer (Microsoft.AspNetCore.Authentication)       |
| API docs        | Swashbuckle.AspNetCore 6.8.1                           |
| Unit tests      | xUnit 2.9.2 + NSubstitute 5.1.0 + FluentAssertions 6.12.0 + Bogus 35.6.1 |
| Logging         | Serilog                                                |
