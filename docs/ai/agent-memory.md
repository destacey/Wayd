# Agent Memory

This file captures compact repo-specific lessons that future coding agents should read early. Keep it short and practical. Use `AGENTS.md`, `docs/llms-full.txt`, and `docs/ai/domain-glossary.mdx` for full architecture and domain context.

## Startup Checklist

1. Read root `AGENTS.md` first — build commands, architecture conventions, and generated-client rules — and the `AGENTS.md` of any directory you change.
2. Read this file for recent implementation lessons and repo habits.
3. For domain work, use `docs/llms-full.txt` and `docs/ai/domain-glossary.mdx`.

## Databases

- Reset a database only through Aspire: start it (`cd Wayd.AppHost && dotnet run`), then **Reset Database** from the `wayd-api` resource's Actions → Commands. It resets the database the API is configured with.
- Never drop, recreate or delete any Wayd database (`wayd`, `wayd-seed`, `wayd-test`, …) another way without the user confirming that database by name. User secrets hold several connection strings, mostly commented out with `//`; reading one out of the file picks the wrong database. If Aspire cannot run, stop and ask.

## Generated API Client

- Do not hand-edit `Wayd.Web/src/wayd.web.reactclient/src/services/api/`; change `orval.config.ts` or the API and regenerate.
- A Debug build of the API project writes `Wayd.Web/src/Wayd.Web.Api/wwwroot/api/v1/specification.json` (`Microsoft.AspNetCore.OpenApi`) and runs Orval (`npm run generate:api`) to regenerate `src/services/api/` from it; it needs the client's `node_modules`.
- Useful command: `dotnet build "Wayd.Web/src/Wayd.Web.Api/Wayd.Web.Api.csproj"`.
- Frontend RTK Query slices call the generated functions from `src/services/api/<tag>`; never `fetch` directly. An endpoint called without a session (sign-in, refresh) needs an `operations` entry in `orval.config.ts` naming the `anonymousApiFetch` mutator.

## Backend Patterns

- Application handlers use EF Core DbContext directly, not repositories.
- New async methods should not use an `Async` suffix.
- Use NodaTime (`Instant`, `LocalDate`) in application/domain code and in API request/response models too; the generated client types a `LocalDate` as a branded `CalendarDate` string (`"YYYY-MM-DD"`) and an `Instant` as a branded `Instant` string. Do not add `DateTime` to a new model.
- Controllers should stay thin and delegate to commands/queries via `IDispatcher` (Wolverine). Handlers must be `public`.
- Wolverine gives each handler type of a message its own chain. Read the handler graph with `Handlers.ChainsFor(type)`; `ChainFor(type)` throws when a message type has several handlers.
- Business validation should use `Result<T>` and FluentValidation where appropriate, not business exceptions.
- Types in `Wayd.Web.Api/Models` are named `*Request` / `*Response`. "Dto" means a type defined in an Application project's `Dtos/` folder.
- Do not add `AsNoTracking()` to a projection (`Select`, `ProjectToType`) that reads only columns: there is nothing to track. A projection that returns an entity is tracked, so it, like a query returning entities read but not saved, still takes `AsNoTracking()`. Passing an entity to a C# method in a projection also builds and tracks it, or throws for an owned entity read without its owner, so project a work item DTO with tags through `ProjectWorkItemsTo<TDto>()`.
- In a database projection, map a reference with `.Map(dest => dest.X, src => src.X)` and let Mapster apply its config. `condition ? src.X : null` and `XDto.From(src.X)` read the whole row; name the columns when there is a condition. See `docs/contributing/database.mdx`.
- With a primary constructor, assign each parameter to a `private readonly _field` and use the field in method bodies.
- The system time zone is `GeneralSettings.TimeZone` (Settings → System → General), read through `ISettings<GeneralSettings>` and `Zone()`. Use it wherever no team's own zone applies. `SchedulingSettings` has no time zone; it holds only scheduling defaults.
- AI provider (Azure OpenAI) and Communication (Microsoft Teams) connectors are called on demand and have nothing to sync. Sync runners, sync buttons and sync dispatch gate on `connector.HasCapability(ConnectorCapability.WorkItems)` / `People`; the connection sync endpoint answers 400 for a connector with neither.

## Local Environment

- Files are CRLF (`.editorconfig`, `core.autocrlf=true`). `sed -i` and writing `git show` output back to disk both produce LF, which turns every touched file into a whole-file diff. Edit files with a tool that keeps the existing line endings.
- Seq receiving nothing, with the Serilog sink timing out after 100s, is an orphaned `wslrelay.exe` on `::1:5341` shadowing the container. `Get-NetTCPConnection -State Listen | ? LocalPort -eq 5341` shows two owners; stop the relay's process. Stop the Seq container with `docker stop`, never by killing Docker or WSL, which is what orphans the relay.

## Frontend Patterns

- Use RTK Query for API data access and cache tags.
- Optional/heavy reports and grids are commonly loaded with `next/dynamic` and `ssr: false`.
- Detail pages use `RecordLayout`: sections in a rail, with reports as rail entries in a **Reports** group, never appended tabs; `PageActions` holds the record-level actions. See `docs/contributing/record-pages.mdx`.
- Ant Design theme tokens and CSS variables are preferred. Do not hardcode visual colors.
- The frontend lint script runs `eslint .` even when file paths are passed, so unrelated warnings may appear.

## Testing Notes

- Domain fakers live in domain test projects and are referenced by application tests when useful. For Work items, use `Wayd.Work.Domain.Tests/Data/WorkItemFaker.cs`.
- Faker `With{Property}` extensions are explicit setters: do not guard against null inside them. Put optional-parameter branching in `As...`/composition helpers before calling `With{Property}`.
- Application test projects often include fake DbContexts, for example `FakeWorkDbContext`.
- React page tests can mock heavy Ant Design surfaces and dynamic imports when the behavior under test is page wiring rather than AntD itself.
- Next.js route `params` are promises in app-router pages. In React 19 tests, a fulfilled thenable can avoid getting stuck in Suspense for unit-level page tests.

## Cycle Time Report Rules

- Cycle time is `DoneTimestamp - ActivatedTimestamp`.
- Cycle-time report work items should remain aligned with the team report rules:
  - Requirement-tier work items only.
  - Done status category for the report query.
  - Done date range filters on `DoneTimestamp`, as whole days: the team's operating-model zone (`TeamReportCalendar`) for a team, the system zone (`ISystemCalendar`) for an employee.
  - The report reads `GET .../cycle-time` (`GetTeamCycleTimeWorkItemsQuery`, `GetEmployeeCycleTimeWorkItemsQuery`), not the general `work-items` endpoints, and returns the zone it used.
  - Items without a valid `WorkItemListDto.CycleTime` are excluded by the shared frontend filtering.
- Team cycle time uses team-owned work items.
- Employee cycle time uses work items assigned to the employee via `AssignedToId`.

## Recent Feature Notes

- Portfolio project ranking:
  - Domain: `Project.Rank` is a required fractional sort key; display `Position` is derived per portfolio in `GetProjectsQuery`.
  - API: `PUT /api/ppm/portfolios/{id}/project-ranks`, `PUT /api/ppm/portfolios/{id}/project-ranks/rebalance`, and `GET /api/ppm/portfolios/{id}/ranking-scoreboard`.
  - Frontend: portfolio details has a `Ranking` section with `ProjectRankingBoard`; drag is disabled while sorted/filtered/searched.
  - Maintenance: `PortfolioRankRebalance` Hangfire job re-spaces dense fractional ranks.
