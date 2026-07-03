# Template Analysis: DeveloperStore Backend

## Solution Structure

The backend solution (`template/backend/`) is organized as a Clean Architecture with six projects:

| Project | Role |
|---|---|
| `Ambev.DeveloperEvaluation.Domain` | Entities, value objects, domain events, repository interfaces, domain exceptions |
| `Ambev.DeveloperEvaluation.Application` | MediatR handlers, commands, queries, validators, AutoMapper profiles |
| `Ambev.DeveloperEvaluation.ORM` | EF Core `DefaultContext`, entity configurations, repository implementations, migrations |
| `Ambev.DeveloperEvaluation.IoC` | `IModuleInitializer` implementations that wire up DI registrations |
| `Ambev.DeveloperEvaluation.Common` | Cross-cutting concerns: security, validation utilities, health checks, logging |
| `Ambev.DeveloperEvaluation.WebApi` | ASP.NET Core host, controllers, feature folders (request/response/profile/validator) |

Test projects live under `template/backend/tests/`:

| Project | Role |
|---|---|
| `Ambev.DeveloperEvaluation.Unit` | Pure unit tests for domain entities and application handlers |

---

## Domain Layer Conventions

### BaseEntity

`BaseEntity` lives in `Ambev.DeveloperEvaluation.Domain.Common` and exposes:
- `Guid Id { get; set; }` — public setter (used by EF Core and factory methods)
- `Task<IEnumerable<ValidationErrorDetail>> ValidateAsync()` — delegates to a static `Validator` helper
- `int CompareTo(BaseEntity? other)` — IComparable implementation

For the Sales context, `BaseEntity` is extended with a minimal domain events collection:
```csharp
private readonly List<object> _domainEvents = [];
public IReadOnlyCollection<object> DomainEvents => _domainEvents.AsReadOnly();
protected void RaiseDomainEvent(object domainEvent) => _domainEvents.Add(domainEvent);
public void ClearDomainEvents() => _domainEvents.Clear();
```

This avoids taking a dependency on MediatR's `INotification` in the domain layer.

### DomainException

`DomainException` has **no namespace** — it sits in the global namespace. Both constructors mirror `System.Exception`:
```csharp
public DomainException(string message) : base(message) { }
public DomainException(string message, Exception innerException) : base(message, innerException) { }
```

Because it is globally scoped, no `using` directive is required in any file that references it.

### Aggregate Design

Entities use **private setters** and **factory static methods** (`Sale.Create(...)`) to enforce invariants at construction time. The primary private constructor (`private Sale() {}`) satisfies EF Core's requirement for a parameterless constructor without exposing it to application code.

Aggregate roots own child collections via a backing `List<T>` field exposed as `IReadOnlyCollection<T>`:
```csharp
private readonly List<SaleItem> _items = [];
public IReadOnlyCollection<SaleItem> Items => _items.AsReadOnly();
```

### Domain Events

Domain events are plain C# classes in `Ambev.DeveloperEvaluation.Domain.Events` with no interfaces — they are stored as `object` in the base entity. The repository is responsible for logging them (structured logging) and clearing them after persistence. This avoids MediatR in the domain and keeps events as a simple audit trail for the current challenge scope.

---

## Application Layer Conventions

### Command / Query Pattern

- Commands implement `IRequest<TResult>` from MediatR.
- Commands expose a `Validate()` method that instantiates its own validator and returns `ValidationResultDetail`.
- Handlers implement `IRequestHandler<TCommand, TResult>`.
- Inside `Handle(...)`, the handler instantiates the validator, calls `ValidateAsync`, and throws `FluentValidation.ValidationException` on failure (not a custom result type).
- On not-found: `throw new KeyNotFoundException(...)`.
- No `Result<T>` / monad pattern anywhere.

Example handler structure:
```csharp
public async Task<TResult> Handle(TCommand command, CancellationToken cancellationToken)
{
    var validator = new TCommandValidator();
    var validationResult = await validator.ValidateAsync(command, cancellationToken);
    if (!validationResult.IsValid)
        throw new ValidationException(validationResult.Errors);

    // ... domain work ...
    return _mapper.Map<TResult>(entity);
}
```

### AutoMapper Profiles

Each feature has a dedicated `Profile` class. Profiles only call `CreateMap<TSource, TDest>()` — no custom resolvers unless strictly necessary.

### Folder Structure (Application)

```
Application/
  Sales/
    CreateSale/
      CreateSaleCommand.cs
      CreateSaleCommandValidator.cs
      CreateSaleResult.cs
      CreateSaleProfile.cs
      CreateSaleHandler.cs
    UpdateSale/
    CancelSale/
    CancelSaleItem/
    GetSaleById/
    ListSales/
```

---

## ORM Layer Conventions

### DefaultContext

`DbSet<T>` properties are added for every aggregate root and child entity that needs its own table. `OnModelCreating` calls `modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly())` — all configuration classes must be in the ORM assembly.

The design-time factory (`YourDbContextFactory`) reads `appsettings.json` from the current directory (the WebApi project directory when running `dotnet ef`). `MigrationsAssembly` must point to `"Ambev.DeveloperEvaluation.ORM"`.

### Entity Type Configuration

Each entity has a `IEntityTypeConfiguration<T>` implementation:
- Table name via `builder.ToTable("TableName")`
- Primary key: `uuid` column type with `gen_random_uuid()` default
- All required columns marked with `.IsRequired()`
- String columns have explicit `HasMaxLength(...)`
- Decimal columns use `HasColumnType("decimal(18,2)")`
- Relationships declared on the configuration of the owning side

### Repository Implementation

Repositories:
- Take `DefaultContext` (and optionally `ILogger<T>`) via constructor injection
- Use `AsNoTracking()` on read queries
- Use `Include(...)` when loading aggregate with children
- Call `SaveChangesAsync` inside the repository method (unit of work is the DbContext)

---

## WebApi Layer Conventions

### BaseController

All controllers inherit `BaseController` which wraps standard action results:
- `Ok<T>(data)` — 200 with `ApiResponseWithData<T>`
- `Created(routeName, routeValues, data)` — 201 with `ApiResponseWithData<T>`
- `BadRequest(message)` — 400 with `ApiResponse`
- `NotFound(message)` — 404 with `ApiResponse`
- `OkPaginated<T>(PaginatedList<T>)` — 200 with `PaginatedResponse<T>`

### Feature Folder Structure (WebApi)

```
WebApi/Features/Sales/
  CreateSale/
    CreateSaleRequest.cs
    CreateSaleRequestValidator.cs
    CreateSaleProfile.cs        (Request → Command mapping)
    CreateSaleResponse.cs
  UpdateSale/
  GetSale/
  ListSales/
  SalesController.cs
```

### Controller Pattern

Controllers:
1. Accept the feature-level `Request` DTO from the route/body/query
2. Validate the request with the feature-level `RequestValidator`
3. Map the request to an application `Command`/`Query` via `IMapper`
4. Send via `IMediator`
5. Map the result to a `Response` DTO and return via `BaseController` helpers

Validation errors at the controller level are returned as `BadRequest` with the errors list. Exceptions thrown by handlers propagate through the global `ValidationExceptionMiddleware`.

---

## Test Patterns

### Naming

- Test classes: `{Subject}Tests` (e.g. `SaleTests`, `CreateSaleHandlerTests`)
- Test methods: `Given_{context}_When_{action}_Then_{outcome}()`
- Test attribute: `[Fact(DisplayName = "Given ... When ... Then ...")]` or `[Theory(DisplayName = "...")]`

### Arrange / Act / Assert

Comments mark sections:
```csharp
// Given
// When
// Then
```

### Test Data

Static `TestData` classes with a `Faker<T>` or a `Faker` instance to generate valid and invalid entities. Located in a `TestData/` subfolder of the test namespace.

### Dependencies

- **NSubstitute** for mocking (`Substitute.For<IInterface>()`)
- **FluentAssertions** for assertions (`.Should().Be(...)`, `.Should().Throw<...>()`)
- **Bogus** for fake data generation

### Test Project References

The unit test project references Domain, Application, and ORM projects. It does NOT reference WebApi.

---

## Migration Workflow

1. Add new `DbSet<T>` properties to `DefaultContext`
2. Add `IEntityTypeConfiguration<T>` implementations in `ORM/Mapping/`
3. Run from `template/backend/`:
   ```
   dotnet ef migrations add <MigrationName> \
     --project src/Ambev.DeveloperEvaluation.ORM \
     --startup-project src/Ambev.DeveloperEvaluation.WebApi
   ```
4. Commit the generated migration files from `ORM/Migrations/`
5. The migration is applied on application startup via `app.MigrateDatabase()` or manually via `dotnet ef database update`

---

## IoC / DI Registration

`InfrastructureModuleInitializer.Initialize(WebApplicationBuilder builder)` is called from `Program.cs` via `builder.RegisterDependencies()`. To register a new repository:

```csharp
builder.Services.AddScoped<ISaleRepository, SaleRepository>();
```

MediatR handlers are auto-discovered via:
```csharp
builder.Services.AddMediatR(cfg =>
    cfg.RegisterServicesFromAssemblies(typeof(ApplicationLayer).Assembly, ...));
```

AutoMapper profiles are auto-discovered via:
```csharp
builder.Services.AddAutoMapper(typeof(Program).Assembly, typeof(ApplicationLayer).Assembly);
```

---

## Sales Context: Business Rules

| Rule | Implementation |
|---|---|
| Quantity <= 20 per line item | `SaleItem` constructor throws `DomainException` if > 20 |
| Discount 10% for qty 4–9 | `ApplyDiscountRules()` switch expression |
| Discount 20% for qty 10–20 | `ApplyDiscountRules()` switch expression |
| No discount for qty 1–3 | Default case in switch |
| Cannot cancel an already-cancelled sale | `Sale.Cancel()` throws `DomainException` |
| Cancelling an item recalculates sale total | `RecalculateTotal()` sums only non-cancelled items |

## Sales Context: Domain Events

| Event | Trigger |
|---|---|
| `SaleCreatedEvent` | `Sale.Create(...)` |
| `SaleModifiedEvent` | `Sale.Update(...)` |
| `SaleCancelledEvent` | `Sale.Cancel()` |
| `ItemCancelledEvent` | `Sale.CancelItem(itemId)` |

Events are stored in the aggregate's `DomainEvents` collection, dispatched (logged) by the repository after `SaveChangesAsync`, and cleared from the aggregate.
