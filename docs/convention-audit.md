# Convention Audit — Sales Context

Sources: `.doc/general-api.md`, `.doc/auth-api.md`, `.doc/frameworks.md`, `.doc/overview.md`

## Findings

| # | Convention | Answer | File + Line |
|---|-----------|--------|-------------|
| 1 | List endpoint uses `_page`, `_size`, `_order` (multi-field), `_min<Field>`/`_max<Field>`, wildcard `*` string filters | **NO** | `WebApi/Features/Sales/ListSales/ListSalesRequest.cs:1-15` — params named `Page`, `Size`, `OrderBy`+`OrderDescending`; no `_order`, no `_minSaleDate`/`_maxSaleDate`, no wildcard detection |
| 2 | List response envelope is `{ data, totalItems, currentPage, totalPages }` | **NO** | `Application/Sales/ListSales/ListSalesResult.cs:1-12` — envelope is `{ sales, totalCount, currentPage, pageSize, totalPages }` nested inside `data`; `data` should be the array, not a wrapper object |
| 3 | Errors follow `{ type, error, detail }` with machine-readable types | **NO** | `WebApi/Middleware/ValidationExceptionMiddleware.cs:37-78` — returns `{ success, message, errors }` (ApiResponse); no `type`, `error`, or `detail` fields |
| 4 | Rebus wired to publish domain events; handlers log events | **NO** | `ORM/Repositories/SaleRepository.cs:116-128` — domain events dispatched via `ILogger` only; `frameworks.md` mandates Rebus |
| 5 | MongoDB used for domain event audit log | **NO** | `docker-compose.yml:22-29` — MongoDB service is declared but no driver, no repository, no connection is wired in the application code |
| 6 | Functional tests authenticate (Bearer token) when `[Authorize]` is required | **YES** | `WebApi/Features/Sales/SalesController.cs:21-24` — no `[Authorize]`; functional tests work without tokens by design |
| 7 | All test projects use Bogus (Faker) via dedicated factory classes | **PARTIAL** | Unit: `tests/Unit/Domain/Sales/TestData/SaleTestData.cs:1-29`, `Unit/Application/Sales/TestData/SaleHandlerTestData.cs:1-32` — YES. Integration and Functional: inline anonymous objects, no Bogus factory — NO |

## Fixes Applied

| # | Commit |
|---|--------|
| 1 | `fix(sales): align list query params with _page _size _order convention` |
| 2 | `fix(api): align pagination response to data/totalItems/currentPage/totalPages` |
| 3 | `fix(api): replace error envelope with type/error/detail per convention` |
| 4 | `feat(events): wire Rebus in-memory bus and publish domain events` |
| 5 | `feat(events): add MongoDB domain event audit store` |
| 6 | N/A — no change required |
| 7 | `test(sales): add Bogus test data factories to integration and functional projects` |
