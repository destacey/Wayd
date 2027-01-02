locals {
  # The deploy job migrates with this. The running API does not use it.
  sql_admin_conn_string = "Server=tcp:${azurerm_mssql_server.wayd_sql_server.fully_qualified_domain_name},1433;Initial Catalog=${azurerm_mssql_database.wayd_db.name};Persist Security Info=False;User ID=${var.sql_admin_login};Password=${var.sql_admin_pass};MultipleActiveResultSets=True;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;"

  # No password. User Id selects the user-assigned identity; without it SqlClient asks for a
  # system-assigned one, which this app does not have. The identity is db_owner on the database
  # (the deploy job creates that user), not a narrower role: startup applies EF migrations and
  # Hangfire and Wolverine create their schemas.
  sql_app_conn_string = "Server=tcp:${azurerm_mssql_server.wayd_sql_server.fully_qualified_domain_name},1433;Initial Catalog=${azurerm_mssql_database.wayd_db.name};Authentication=Active Directory Managed Identity;User Id=${azurerm_user_assigned_identity.api.client_id};MultipleActiveResultSets=True;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;"
}

resource "azurerm_container_app_environment" "wayd_cae" {
  name                       = "cae-${local.name_stem}"
  resource_group_name        = azurerm_resource_group.wayd_dev_rg.name
  location                   = azurerm_resource_group.wayd_dev_rg.location
  logs_destination           = "log-analytics"
  log_analytics_workspace_id = azurerm_log_analytics_workspace.wayd.id

  tags = local.common_tags
}

resource "azurerm_log_analytics_workspace" "wayd" {
  location            = azurerm_resource_group.wayd_dev_rg.location
  name                = "la-${local.name_stem}"
  resource_group_name = azurerm_resource_group.wayd_dev_rg.name
  sku                 = var.log_analytics_sku
  retention_in_days   = var.log_analytics_retention_in_days

  tags = local.common_tags
}

resource "azurerm_container_app" "wayd_frontend" {
  name                         = "${var.project}-client-${var.environment}"
  container_app_environment_id = azurerm_container_app_environment.wayd_cae.id
  resource_group_name          = azurerm_resource_group.wayd_dev_rg.name
  revision_mode                = "Single"

  ingress {
    external_enabled = true
    target_port      = 3000

    traffic_weight {
      percentage      = 100
      latest_revision = true
    }
  }

  identity {
    type = "SystemAssigned"
  }

  template {
    min_replicas = var.container_app_min_replicas
    max_replicas = var.container_app_max_replicas

    container {
      name   = "${var.project}-client"
      image  = "${var.docker_image_registry}/${var.client_image_name}:${var.docker_tag}"
      cpu    = var.container_app_cpu
      memory = var.container_app_memory

      readiness_probe {
        port                    = 3000
        transport               = "HTTP"
        path                    = "/api/health"
        timeout                 = 3
        failure_count_threshold = 5
        interval_seconds        = 30
      }

      startup_probe {
        port                    = 3000
        transport               = "HTTP"
        path                    = "/api/health"
        timeout                 = 2
        failure_count_threshold = 5
        interval_seconds        = 10
      }

      env {
        name  = "NEXT_PUBLIC_API_BASE_URL"
        value = "https://${azurerm_container_app.wayd_backend.ingress.0.fqdn}"
      }
    }
  }

  tags = local.common_tags
}

resource "azurerm_container_app" "wayd_backend" {
  name                         = "${var.project}-api-${var.environment}"
  container_app_environment_id = azurerm_container_app_environment.wayd_cae.id
  resource_group_name          = azurerm_resource_group.wayd_dev_rg.name
  revision_mode                = "Single"

  ingress {
    external_enabled = true
    target_port      = 8080

    traffic_weight {
      percentage      = 100
      latest_revision = true
    }
  }

  secret {
    name                = "signalr-conn-string"
    identity            = azurerm_user_assigned_identity.api.id
    key_vault_secret_id = azurerm_key_vault_secret.signalr.versionless_id
  }

  secret {
    name                = "local-jwt-secret"
    identity            = azurerm_user_assigned_identity.api.id
    key_vault_secret_id = azurerm_key_vault_secret.jwt.versionless_id
  }

  # Written once into the vault. Losing or rotating it renders every stored PAT/API key unrecoverable.
  # See variables.tf and key-vault.tf.
  secret {
    name                = "dataprotection-master-key"
    identity            = azurerm_user_assigned_identity.api.id
    key_vault_secret_id = azurerm_key_vault_secret.dataprotection.versionless_id
  }

  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.api.id]
  }

  template {
    min_replicas = var.container_app_min_replicas
    max_replicas = var.container_app_max_replicas

    container {
      name   = "${var.project}-api"
      image  = "${var.docker_image_registry}/${var.api_image_name}:${var.docker_tag}"
      cpu    = var.container_app_cpu
      memory = var.container_app_memory

      readiness_probe {
        port                    = 8080
        transport               = "HTTP"
        path                    = "/startup"
        timeout                 = 3
        failure_count_threshold = 5
        interval_seconds        = 30
        initial_delay           = 60
      }

      startup_probe {
        port                    = 8080
        transport               = "HTTP"
        path                    = "/startup"
        timeout                 = 2
        failure_count_threshold = 5
        interval_seconds        = 10
        initial_delay           = 60
      }

      env {
        name  = "ASPNETCORE_ENVIRONMENT"
        value = "Production"
      }

      env {
        name = "ASPNETCORE_URLS"
        # The image listens on 5150. This override is what the probes below target.
        value = "http://+:8080"
      }

      # One day, without includeSubDomains. Raise the max-age only after this hostname has been
      # served over HTTPS alone. Ingress redirects HTTP but does not send the header, and IsHttps
      # is true because ASPNETCORE_FORWARDEDHEADERS_ENABLED is set below.
      env {
        name  = "SecurityHeaderSettings__EnableHsts"
        value = "true"
      }

      env {
        name  = "SecurityHeaderSettings__HstsMaxAgeSeconds"
        value = "86400"
      }

      env {
        name  = "SecurityHeaderSettings__HstsIncludeSubDomains"
        value = "false"
      }

      # The document is still built for the hosted MCP server. This only unmaps /scalar, /openapi
      # and the API catalog.
      env {
        name  = "SwaggerSettings__Enable"
        value = "false"
      }

      env {
        name = "ApiSettings__PublicUrl"
        # Ingress terminates TLS, so the API sees plain HTTP and cannot work out its own public
        # address. Computed from the name pattern of this container app, which cannot reference
        # its own ingress FQDN.
        value = "https://${var.project}-api-${var.environment}.${azurerm_container_app_environment.wayd_cae.default_domain}"
      }

      env {
        name = "ApiSettings__WebClientUrl"
        # Where the OAuth authorization endpoint sends a user to consent: the custom domain when one is set,
        # otherwise the frontend's name pattern (matches wayd_frontend; referencing it would form a cycle).
        value = var.client_url != "" ? var.client_url : "https://${var.project}-client-${var.environment}.${azurerm_container_app_environment.wayd_cae.default_domain}"
      }

      env {
        name = "ASPNETCORE_FORWARDEDHEADERS_ENABLED"
        # Ingress is the only way in, so trust the X-Forwarded-For and X-Forwarded-Proto it appends. Without this
        # every request appears to come from the proxy: rate limits keyed on the caller's address become one shared
        # limit, and the sessions list records the proxy's address.
        value = "true"
      }

      env {
        name  = "DatabaseSettings__ConnectionString"
        value = local.sql_app_conn_string
      }

      env {
        name  = "HangfireSettings__Storage__ConnectionString"
        value = local.sql_app_conn_string
      }

      env {
        name        = "Azure__SignalR__ConnectionString"
        secret_name = "signalr-conn-string"
      }

      env {
        name        = "SecuritySettings__LocalJwt__Secret"
        secret_name = "local-jwt-secret"
      }

      env {
        name        = "SecuritySettings__DataProtection__MasterKey"
        secret_name = "dataprotection-master-key"
      }

      # Issuer and Audience come from security.json baked into the image.
      # They're JWT claim identifiers — not environment-specific config — and
      # making them per-env variables invited the kind of defaults-drift bug
      # that the URI rename caught.

      env {
        name  = "SecuritySettings__LocalJwt__TokenExpirationInMinutes"
        value = tostring(var.local_jwt_token_expiration_minutes)
      }

      env {
        name  = "SecuritySettings__LocalJwt__RefreshTokenExpirationInDays"
        value = tostring(var.local_jwt_refresh_token_expiration_days)
      }

      env {
        name = "CorsSettings__WebClient"
        # Frontend FQDN computed from the name pattern (matches wayd_frontend definition
        # above) to avoid a wayd_backend -> wayd_frontend -> wayd_backend cycle.
        value = var.client_url != "" ? "https://${var.project}-client-${var.environment}.${azurerm_container_app_environment.wayd_cae.default_domain};${var.client_url}" : "https://${var.project}-client-${var.environment}.${azurerm_container_app_environment.wayd_cae.default_domain}"
      }
    }
  }

  tags = local.common_tags

  # The revision reads its secrets as the API identity, which needs the policy to exist first.
  depends_on = [azurerm_key_vault_access_policy.api]
}
