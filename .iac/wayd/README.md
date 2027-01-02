# Wayd Infrastructure

Terraform configuration for deploying Wayd to Azure.

The deployed stack is:

- **Resource Group** — container for all resources
- **Azure SQL Server + Database** (serverless, scale-to-zero compatible)
- **User-assigned managed identities** for the API and for the SQL server's Entra lookups
- **Key Vault** holding the JWT secret, the SignalR connection string and the data-protection master key
- **Container App Environment + Log Analytics** workspace
- **Container Apps** — API (ASP.NET Core) and client (Next.js), both behind HTTPS ingress
- **Azure SignalR Service** — for real-time features

The configuration is designed to be reusable across organizations and environments by overriding variables. The only file you need to edit directly is the `cloud {}` block in [main.tf](./main.tf) to point at your own Terraform Cloud organization — see [Terraform Cloud](#terraform-cloud) below. Everything else is driven by variables.

## Prerequisites

Before `terraform apply` can succeed you need:

### Terraform Cloud

A [Terraform Cloud](https://app.terraform.io) organization and workspace.

The [`cloud {}` block in `main.tf`](./main.tf) currently points at `organization = "wayd"` with workspace tag `wayd`. **Terraform does not allow variables in the `cloud {}` block**, so if you are deploying under a different organization you must either:

- Change those two literals in `main.tf` to match your organization and tag, or
- Use a different backend (e.g. `azurerm` backend with a storage account) by editing the `terraform {}` block.

### Azure subscription

An Azure subscription with permission to create resource groups, SQL, container apps, log analytics, SignalR, a managed identity and a Key Vault. The following Azure resource providers must be registered in the subscription: `Microsoft.App`, `Microsoft.Sql`, `Microsoft.OperationalInsights`, `Microsoft.SignalRService`, `Microsoft.ManagedIdentity`, `Microsoft.KeyVault`.

Sign-in providers are created in the app after the first administrator exists (**Settings → Access → Identity Providers**). Terraform does not register them.

### Azure AD SQL admin group

An AAD group that will be set as the Azure AD administrator on the SQL Server. Members of this group can connect to SQL with their AAD identity (no password). Collect: group display name and object ID.

### Azure service principal (for Terraform)

The Terraform Cloud workspace needs Azure credentials to provision resources. Create a service principal with `Contributor` role on the subscription (or tighter — scope it to the resource group after first apply). Collect: client ID, client secret, subscription ID, tenant ID.

Terraform does not register Azure resource providers. On a new subscription, register `Microsoft.App`, `Microsoft.KeyVault`, `Microsoft.ManagedIdentity`, `Microsoft.OperationalInsights`, `Microsoft.SignalRService` and `Microsoft.Sql` before the first apply (`az provider register --namespace <name>`).

That principal also calls Microsoft Graph. Grant these application roles and admin-consent them: `RoleManagement.ReadWrite.Directory` (the SQL server identity's Directory Readers assignment), `Application.Read.All` (look up the deploy service principal) and `GroupMember.ReadWrite.All` (add that principal to the SQL admin group). Group ownership of the SQL admin group can stand in for `GroupMember.ReadWrite.All`.

### GitHub environment

The **Deploy** job runs in a GitHub environment named `wayd-dev`. Create it under Settings → Environments before the first run: a job that names a missing environment creates it with no protection. Give it:

- **Required reviewers**: whoever may approve a deployment. Leave **Prevent self-review** off when there is only one.
- **Deployment branches**: selected branches, `main` only.

One approval covers the whole deployment: Terraform applies, which puts the new images live, and then the migrations run. If a later step fails, re-running the job applies Terraform again before it retries.

When several runs are waiting, approve the newest and reject the rest. The job fails for a commit `main` has moved past, so an older run cannot roll the environment back. To go back to earlier code, revert it on `main`.

### Azure credential for the deploy job

The workflow's **Deploy** job runs EF Core migrations from a GitHub-hosted runner, and creates the API identity as `db_owner` before that. Those runners can run on AWS as well as Azure, so the `Allow Azure Services` firewall rule does not let them in. The job signs in to Azure and adds a firewall rule for its own public IP (`gh-run-<run id>-<attempt>`). It removes the rule when the job ends, whether the job passed, failed or was cancelled.

Creating an Entra database user needs an Entra token. The SQL administrator login cannot do it. The SQL server uses a user-assigned identity, set as its primary identity, and Terraform assigns that identity Entra **Directory Readers**, which is how `CREATE USER ... FROM EXTERNAL PROVIDER` resolves the API identity. A system-assigned principal id is null until the server update finishes, so the Directory Readers assignment cannot be planned in the same apply. The assignment waits a minute after the identity is created, because Graph returns 404 for that principal until replication finishes. The workflow passes `AZURE_CLIENT_ID` as `deploy_service_principal_client_id`, and Terraform adds that principal to the SQL Entra admin group. Leave the variable empty on an apply that runs before the principal exists.

The first revision can stay unhealthy until that membership exists and the Deploy job has created the user: the API connects as the identity, and Entra can lag behind the identity's creation.

Import from `.iac/wayd` on the branch that defines the resources, with the Terraform version pinned on the workspace (`wayd-dev` is 1.14.0). A newer local CLI refuses the workspace, and `-ignore-remote-version` can write state that 1.14 cannot read.

A group membership created by hand has to be imported, or the apply stops on the duplicate. The member id is the deploy principal's object id, not its client id. Group object id is `sql_ad_admin_object_id`.

```bash
terraform import 'azuread_group_member.deploy_sql_admin[0]' "<group-object-id>/member/<member-object-id>"
```

Import the Directory Readers assignment only when that server principal still exists. If an apply already removed the identity, that principal is gone: importing the old assignment id records a dead principal. Leave the assignment resource alone and let the next apply create it on the new identity.

```bash
# The id field of the assignment whose principalId is the SQL server identity.
# The filter is part of the URL: some Azure CLI versions have no --url-query.
az rest --method GET \
  --url "https://graph.microsoft.com/v1.0/roleManagement/directory/roleAssignments?\$filter=principalId%20eq%20'<sql_server_identity_principal_id>'"

terraform import azuread_directory_role_assignment.sql_server "<assignment-id>"
```

The sign-in uses OIDC (workload identity federation), so GitHub stores no client secret. Set it up once per environment, after the first `terraform apply` has created the SQL server:

```bash
# App registration + service principal for the deploy job
APP_ID=$(az ad app create --display-name "wayd-dev-github-deploy" --query appId -o tsv)
az ad sp create --id "$APP_ID"

# Trust the workflow's tokens for jobs in the wayd-dev GitHub environment
az ad app federated-credential create --id "$APP_ID" --parameters '{
  "name": "github-env-wayd-dev",
  "issuer": "https://token.actions.githubusercontent.com",
  "subject": "repo:<owner>/<repo>:environment:wayd-dev",
  "audiences": ["api://AzureADTokenExchange"]
}'

# Least privilege: manage the SQL server (firewall rules included), nothing else
SQL_ID=$(az sql server show -g rg-wayd-dev -n sql-wayd-dev --query id -o tsv)
az role assignment create --assignee "$APP_ID" --role "SQL Server Contributor" --scope "$SQL_ID"
```

Then add these **environment secrets** to `wayd-dev` in GitHub (Settings → Environments), beside `TF_API_TOKEN`, `SQL_ADMIN_PASSWORD`, `LOCAL_JWT_SECRET` and `DATAPROTECTION_MASTER_KEY`. A repository secret of the same name also works, but every workflow in the repository can read it:

| Secret | Value |
|---|---|
| `AZURE_CLIENT_ID` | `$APP_ID` from above |
| `AZURE_TENANT_ID` | Your Entra tenant ID |
| `AZURE_SUBSCRIPTION_ID` | The subscription holding the SQL server |

Notes:

- In Git Bash on Windows, prefix the last two commands with `MSYS_NO_PATHCONV=1`, or MSYS rewrites the `/subscriptions/...` resource ID into a Windows path. Assigning the role needs Owner or User Access Administrator on the subscription.
- The token's subject must match a federated credential exactly. The job's environment sets it, whichever branch the run is on, so renaming the environment needs a new credential.
- No secret expires, so nothing needs rotating. To revoke access, delete the federated credential or the role assignment. To recreate the identity, run the commands again and update `AZURE_CLIENT_ID`.
- A run whose runner dies before the cleanup step can leave a `gh-run-*` rule behind. Look for them with `az sql server firewall-rule list -g rg-wayd-dev -s sql-wayd-dev -o table` and delete any whose run has finished.

### Container images

Docker images for the API and client must be published to a registry accessible by the Container App. The default config points at `ghcr.io/destacey/wayd-api` and `ghcr.io/destacey/wayd-client` — override `docker_image_registry`, `api_image_name`, and `client_image_name` to point at your own images.

## Configuration

Required and optional variables are declared in [variables.tf](./variables.tf). The GitHub Actions workflow passes `sql_admin_pass`, `local_jwt_secret`, `dataprotection_master_key`, `deploy_service_principal_client_id` and `docker_tag` as `TF_VAR_*` environment variables on every run — you set the rest on the Terraform Cloud workspace.

### Required variables (no default — must be set)

Set these as **Terraform variables** in the TFC workspace:

| Variable                 | Example value | Notes                             |
| ------------------------ | ------------- | --------------------------------- |
| `sql_ad_admin_object_id` | `<guid>`      | AAD group object ID for SQL admin |

Set these as **Terraform variables (sensitive)** in the TFC workspace (or pass them as `TF_VAR_*` environment variables, as the workflow does, which keeps them off the command line):

| Variable                    | Notes                                                                                                                                                                                                                                            |
| --------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `sql_admin_pass`            | Azure SQL Server admin password                                                                                                                                                                                                                  |
| `local_jwt_secret`          | 32+ character random string used to sign local JWTs                                                                                                                                                                                              |
| `dataprotection_master_key` | Base64-encoded 32 bytes (44 chars). The first apply writes it to Key Vault as `dataprotection-master-key`. Later changes to this variable do nothing: the secret uses `value_wo` with `value_wo_version = 1`, and only a bump of that version rotates it. Rotating it makes every stored connector credential unreadable. Generate with `openssl rand -base64 32` and keep a copy outside the vault. Soft-delete is on and purge protection is off, so a destroyed environment can be purged. |

Set these as **Environment variables** in the TFC workspace (typically via a shared variable set so multiple workspaces can inherit them):

| Variable | Notes |
|---|---|
| `ARM_CLIENT_ID` | Terraform service principal client ID |
| `ARM_CLIENT_SECRET` | Terraform service principal secret (sensitive) |
| `ARM_SUBSCRIPTION_ID` | Target Azure subscription |
| `ARM_TENANT_ID` | Target AAD tenant |

### Optional variables (defaults provided)

Override these in the TFC workspace only if the defaults don't fit:

| Variable | Default | Notes |
|---|---|---|
| `project` | `wayd` | Used in resource naming and tags |
| `environment` | `dev` | Used in resource naming and tags |
| `location` | `westus3` | Primary Azure region |
| `docker_image_registry` | `ghcr.io/destacey` | Container image registry host |
| `api_image_name` | `wayd-api` | API image repository name |
| `client_image_name` | `wayd-client` | Client image repository name |
| `docker_tag` | `latest` | Image tag (workflow overrides with commit SHA) |
| `container_app_cpu` | `0.25` | vCPU per replica |
| `container_app_memory` | `0.5Gi` | Memory per replica |
| `container_app_min_replicas` | `0` | `0` enables scale-to-zero |
| `container_app_max_replicas` | `3` | |
| `sql_sku_name` | `GP_S_Gen5_1` | Serverless; change to `GP_Gen5_2` for provisioned |
| `sql_max_size_gb` | `10` | |
| `sql_min_capacity` | `0.5` | Serverless only |
| `sql_auto_pause_delay_in_minutes` | `60` | Set `-1` to disable auto-pause |
| `sql_admin_login` | `waydadmin` | SQL Server admin login name |
| `sql_ad_admin_login_username` | `Wayd SQL Admins` | Display name for AAD admin |
| `deploy_service_principal_client_id` | `""` | Client id of the Deploy job's service principal. The workflow passes `AZURE_CLIENT_ID`. Empty skips adding it to the SQL Entra admin group. |
| `allow_azure_services_sql_access` | `true` | Creates a `0.0.0.0-0.0.0.0` firewall rule. Container Apps consumption has no stable outbound IP, so the app cannot reach SQL through a tighter public firewall. Turn this off only together with a private endpoint, which also removes the path the deploy job uses. |
| `signalr_sku` | `Free_F1` | |
| `signalr_capacity` | `1` | |
| `log_analytics_sku` | `PerGB2018` | |
| `log_analytics_retention_in_days` | `30` | 30 days = free tier; longer incurs cost |
| `client_url` | `""` | Optional additional CORS origin |
| `local_jwt_token_expiration_minutes` | `60` | |
| `local_jwt_refresh_token_expiration_days` | `7` | |
| `key_vault_name` | `""` | Leave empty for `kv-<project>-<environment>`. The name is globally unique; set this when the default is already taken. |

## Resource naming

Most Azure resources are named using the pattern `<prefix>-${project}-${environment}`:

| Resource | Default name (with defaults) | Override via |
|---|---|---|
| Resource group | `rg-wayd-dev` | `project`, `environment` |
| SQL Server | `sql-wayd-dev` | `project`, `environment` |
| SQL Database | `sqldb-wayd-dev` | `project`, `environment` |
| Container App Environment | `cae-wayd-dev` | `project`, `environment` |
| Log Analytics | `la-wayd-dev` | `project`, `environment` |
| Container App (API) | `wayd-api-dev` | `project`, `environment` |
| Container App (client) | `wayd-client-dev` | `project`, `environment` |
| SignalR | `sigr-wayd-dev` | `project`, `environment`, or `signalr_name` to override directly |
| API identity | `id-wayd-dev` | `project`, `environment` |
| Key Vault | `kv-wayd-dev` | `key_vault_name`, or `project` and `environment` |

## Deploying

A pull request that changes this folder runs `terraform validate` and `terraform fmt -check` ([.github/workflows/ci-terraform.yml](../../.github/workflows/ci-terraform.yml)). It shows no plan.

The GitHub Actions workflow ([.github/workflows/docker.yml](../../.github/workflows/docker.yml)) handles the full deploy:

1. Build + push container images to GHCR (tagged with the commit SHA)
2. `terraform apply` against the TFC workspace, passing `docker_tag=sha-<commit>`
3. Open the SQL firewall to the runner's IP, create the API identity as `db_owner`, run EF Core migrations as the SQL administrator, then close the firewall (see [Azure credential for the deploy job](#azure-credential-for-the-deploy-job))

Triggering:

- Automatic on push to `main`
- Manual via **Actions → Docker → Run workflow**, on `main`; the environment refuses other branches

Either way, the Deploy job waits for approval (see [GitHub environment](#github-environment)).

### First-time deploy (new environment)

For a brand-new environment:

1. Create the TFC workspace (tag `wayd`) and set the required variables above
2. Create the AAD SQL admin group and collect its object ID
3. Configure the Terraform service principal on the TFC workspace, including the Graph application roles under [Azure service principal (for Terraform)](#azure-service-principal-for-terraform)
4. Create the [GitHub environment](#github-environment) and its secrets
5. Merge to `main` to run the first automatic apply. Its **Deploy** job applies Terraform, then fails at the Azure sign-in until the deploy credential exists.
6. Create the [deploy job's Azure credential](#azure-credential-for-the-deploy-job), set `AZURE_CLIENT_ID`, and re-run the workflow. That apply adds the principal to the SQL Entra admin group, then the job creates the database user.

## How the API runs

TLS ends at Container Apps ingress. The image listens on HTTP 5150 as uid 1654. This deployment sets `ASPNETCORE_URLS=http://+:8080` and probes `/startup` on that port. `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` makes the app treat `X-Forwarded-Proto` and `X-Forwarded-For` as the caller's. That is safe because ingress is the only path in; do not turn it on where the container can be reached directly.

The API connects to SQL as its managed identity (`Authentication=Active Directory Managed Identity` plus the identity's client id). There is no password in that connection string. The identity is `db_owner` on this database because startup applies EF migrations and Hangfire and Wolverine create their own schemas. The deploy job is what runs the migration history as the SQL administrator and what creates the database user. A narrower database role would fail that startup.

HSTS is on for one day, without `includeSubDomains`, on the API and on the production client. Ingress does not send the header. Raise the max-age only after this hostname has been HTTPS-only.

`SwaggerSettings__Enable=false` unmaps `/scalar`, `/openapi` and the API catalog. The OpenAPI document is still built in process, which is what the hosted MCP server reads.

The `0.0.0.0` "Allow Azure services" firewall rule stays. Consumption Container Apps have no stable outbound IP, so a tighter public rule would disconnect the app. A private endpoint is the way to drop it, and that also removes the public address the deploy job opens a temporary rule on.

### Local development against TF

You typically don't need to run Terraform locally — the workflow handles everything. For local validation:

```bash
cd .iac/wayd
terraform init                  # authenticates to TFC, requires TF_TOKEN env var; -backend=false skips TFC, enough for validate
terraform validate              # syntax + types
terraform fmt -check -diff      # formatting
terraform plan                  # dry-run; requires variables set on the workspace
```

## Cost estimate

With defaults on `dev` and idle usage, expect **$5–$40/month** for a single environment:

- SQL serverless auto-pauses after 60 min idle (free when paused; ~$0.52/vCore-hour active)
- Container apps scale to zero (free when idle)
- Log Analytics free tier covers first 5 GB/month ingested
- SignalR Free_F1 is always-free
- Resource group itself incurs no charge

Provisioned SQL SKUs, longer Log Analytics retention, or `min_replicas >= 1` will increase the baseline cost.

## Related

- [GitHub Actions workflow](../../.github/workflows/docker.yml) — build + deploy pipeline
- [Terraform CLI](https://developer.hashicorp.com/terraform/install)
- [`azurerm` provider docs](https://registry.terraform.io/providers/hashicorp/azurerm/latest/docs)
