# AGENTS.md — Infrastructure

The root [AGENTS.md](../AGENTS.md) applies here too. This file covers persistence and authentication.

## Database

Single shared `WaydDbContext`. Entity configs in `Wayd.Infrastructure/Persistence/Configuration/`. Migrations in `Wayd.Infrastructure.Migrators.MSSQL`. Auto-applied on startup via `app.Services.InitializeDatabases()`.

**Changing a migration that is not on `main`: roll back, remove, then add.** Startup has usually applied it to
the local database already, so never delete its files or `git checkout` the snapshot — that leaves its tables and
history row with no `Down` to undo them, and the next startup fails creating them again. Run `dotnet ef database
update <PreviousMigration>` with `--connection` set to the database Aspire's API uses, confirmed with the user
(the Web API's own config may name another), then `dotnet ef migrations remove`, then `migrations add` again.
`migrations remove` takes no `--connection`; never pass it `--force`, which rolls back whatever database the
config names. See [Changing an unmerged migration](../docs/contributing/database.mdx#changing-an-unmerged-migration).

**A record with `OwnershipInfo` implements `IHasOwnershipInfo` and maps it with `builder.ConfigureOwnershipInfo()`**, never
by hand (`OwnershipMappingTests`). EF cannot index a complex property's column, so an index on `Ownership`,
`Connector`, `SystemId` or `ExternalId` is created by hand in its migration, dropped by hand in `Down`, and covered
by a migration test. See [Ownership and external references](../docs/contributing/database.mdx#ownership-and-external-references).

**A save commits its rows together with what records them** — audit trails, activity log entries and outbox
envelopes — and dispatches only once that transaction commits. Spanning several saves goes through
`BaseDbContext.BeginUnitOfWork`, whose `CommitAsync` commits *and* dispatches; a bare
`Database.BeginTransactionAsync` commits without delivering what those saves raised, and
`TransactionScopeTests` fails the build if one appears outside the context. Because the save owns the
transaction, `EnableRetryOnFailure` cannot be turned on — a retrying strategy refuses a user transaction it
did not start, which would break every save. See
[domain-events.mdx](../docs/contributing/domain-events.mdx#what-a-save-commits).

**Wayd expects `READ_COMMITTED_SNAPSHOT`**, which Azure SQL Database enables by default and SQL Server does
not. Startup turns it on in Development and warns elsewhere. The command timeout is the context's
(`DatabaseSettings:CommandTimeoutSeconds`, default 30); an operation that legitimately runs longer raises it
for its own scope with `WithCommandTimeout`, never globally. See
[configuration.mdx](../docs/contributing/configuration.mdx#database).

**`IWaydDbContext` and the module `IXxxDbContext` interfaces are views over that one context, not separate contexts.** They constrain what each module can see; they are not persistence boundaries. The older ones overlap by design (`IPlanningDbContext : IWaydDbContext`); a new module's does not extend `IWaydDbContext` and exposes only the module's own sets, so its boundary is checked by the compiler rather than kept by convention (`IDemandManagementDbContext`, held there by `DemandManagementBoundaryTests`). Keeping that true takes two things working together, and either alone leaves it broken:

1. `AddDomainDbContexts` registers each as a **factory** (`sp => sp.GetRequiredService<WaydDbContext>()`). `AddScoped<IFoo, WaydDbContext>()` reads as an alias but is a distinct service descriptor, so it hands out a separate context per interface.
2. Each is **allow-listed for service location** in `WolverineConfiguration`, or codegen inline-constructs its own and never consults the container at all.

A factory is opaque to codegen, so the two cannot drift apart quietly: dropping an allow-list entry fails `codegen write`. `DbContextScopeSharingTests` asserts the result against the booted container, which is the only place it is observable — unit fakes and hand-wired integration tests both pass one context to every role and so assume what is being tested.

**An `IXxxDbContext` names a boundary, not an aggregate**: the tables that would move together if the context were ever split, with the schema they share. A new aggregate joins the interface and schema of the capability it belongs to (metric sets are on `IKpisDbContext`, in `Kpis`). Add an interface and schema only for a new capability, never for a new table, and never because a test fake would be smaller. See [One context, many interfaces](../docs/contributing/database.mdx#one-context-many-interfaces).

## Authentication

Two methods, configured per deployment:

1. **Identity providers (OIDC)** — Database-managed, stored in `Identity.OidcProviders`. Supports Microsoft Entra ID and any standards-compliant OIDC provider (Google, Okta, Auth0, Keycloak). Created and managed entirely by admins via **Settings → Identity Providers** — there is no config-file or environment-variable equivalent. Frontend uses `oidc-client-ts` (PKCE redirect flow). The login page discovers configured providers at runtime from `GET /api/auth/providers`.
2. **Wayd (Local)** — JWT auth. Requires `SecuritySettings:LocalJwt:Secret` in API config.

OAuth access tokens from Wayd's own authorization server (`Auth/OAuth/`) are signed with the same secret but authenticate only on the hosted MCP endpoint: only the `Mcp` policy scheme forwards to `OAuthAccessToken`. Never name that scheme in another policy or widen `LocalJwt` to admit them. A tool call made with one reaches the API with a delegated token (`DelegatedAccessTokens`) that the `DelegatedAccessToken` scheme accepts only alongside the `InProcessDelegation` request feature; never let that scheme read a token from anywhere else. See [mcp-server.mdx](../docs/contributing/mcp-server.mdx#the-hosted-endpoint).

OAuth access tokens and personal access tokens carry a scope (`TokenScope`, `wayd:read` or `wayd:write`) as a `scope` claim, and a scope only narrows the user's permissions. Route every permission check through `TokenScopeAccess` — both permission handlers, `CurrentPrincipal` and the profile's permissions endpoint already do — or a read-only token gains what it should not. `TokenScopeRequirement`, on every policy `PermissionPolicyProvider` builds, refuses a read-only token every request but GET, HEAD and OPTIONS unless the action carries `[ReadOnlyOperation]`; a policy built elsewhere for an endpoint that changes data must add it too. To decide what the caller may *see*, ask `ICurrentPrincipal.HoldsPermission`, which ignores the scope; a "may change" hint also checks `ICurrentPrincipal.IsReadOnly`. See **Scopes** in [mcp-server.mdx](../docs/contributing/mcp-server.mdx#the-hosted-endpoint).

Key files: `Wayd.Infrastructure/Auth/Local/TokenService.cs`, `Wayd.Infrastructure/Auth/Oidc/OidcTokenValidator.cs`, `wayd.web.reactclient/src/components/contexts/auth/auth-context.tsx`, `wayd.web.reactclient/src/components/contexts/auth/oidc-client-registry.ts`

User → login-provider linkage lives in a `UserIdentity` table — one active row per user, keyed by `(Provider, ProviderTenantId, ProviderSubject)`. Every authentication path resolves through the same lookup. Admins can stage tenant migrations per user; the rebind happens transactionally on the user's next sign-in from the new tenant. See [docs/contributing/configuration.mdx](../docs/contributing/configuration.mdx) (Identity model + Tenant migration sections) for schema, invariants, and admin workflow.
