# Azure SQL resolves CREATE USER ... FROM EXTERNAL PROVIDER through this identity, which needs
# Directory Readers. User-assigned so that principal id is available to the assignment in the same
# plan: the server's own identity principal stays null until the server update has applied.
resource "azurerm_user_assigned_identity" "sql" {
  name                = "id-sql-${local.name_stem}"
  location            = azurerm_resource_group.wayd_dev_rg.location
  resource_group_name = azurerm_resource_group.wayd_dev_rg.name

  tags = local.common_tags
}

resource "azurerm_mssql_server" "wayd_sql_server" {
  name                         = "sql-${local.name_stem}"
  resource_group_name          = azurerm_resource_group.wayd_dev_rg.name
  location                     = azurerm_resource_group.wayd_dev_rg.location
  version                      = "12.0"
  administrator_login          = var.sql_admin_login
  administrator_login_password = var.sql_admin_pass
  azuread_administrator {
    tenant_id      = data.azurerm_client_config.current.tenant_id
    object_id      = var.sql_ad_admin_object_id
    login_username = var.sql_ad_admin_login_username
  }

  # An apply that omits this block removes the identity the server uses to query Entra.
  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.sql.id]
  }

  primary_user_assigned_identity_id = azurerm_user_assigned_identity.sql.id

  tags = local.common_tags
}

# Activates the built-in role when this tenant has not already. The assignment must use template_id:
# the role's object id differs per tenant and forces a replacement on every plan.
resource "azuread_directory_role" "directory_readers" {
  display_name = "Directory Readers"
}

# Graph does not see a new managed identity's service principal until replication finishes.
# Assigning Directory Readers in the same second returns 404.
resource "time_sleep" "sql_identity_replication" {
  depends_on = [azurerm_user_assigned_identity.sql]

  create_duration = "60s"
}

resource "azuread_directory_role_assignment" "sql_server" {
  role_id             = azuread_directory_role.directory_readers.template_id
  principal_object_id = azurerm_user_assigned_identity.sql.principal_id

  depends_on = [time_sleep.sql_identity_replication]
}

# The deploy job's token creates the API identity's database user, which only an Entra admin can do.
# Absent until that principal exists; the workflow passes its client id.
data "azuread_service_principal" "deploy" {
  count     = var.deploy_service_principal_client_id != "" ? 1 : 0
  client_id = var.deploy_service_principal_client_id
}

resource "azuread_group_member" "deploy_sql_admin" {
  count            = var.deploy_service_principal_client_id != "" ? 1 : 0
  group_object_id  = var.sql_ad_admin_object_id
  member_object_id = data.azuread_service_principal.deploy[0].object_id
}

resource "azurerm_mssql_database" "wayd_db" {
  name                        = "sqldb-${local.name_stem}"
  server_id                   = azurerm_mssql_server.wayd_sql_server.id
  auto_pause_delay_in_minutes = var.sql_auto_pause_delay_in_minutes
  max_size_gb                 = var.sql_max_size_gb
  sku_name                    = var.sql_sku_name
  min_capacity                = var.sql_min_capacity
  read_replica_count          = 0
  read_scale                  = false

  tags = local.common_tags
}

# Consumption Container Apps have no stable outbound address, so a named public range cannot
# replace this. A private endpoint is the way to drop it, and that also removes the path the
# deploy job uses (a temporary public firewall rule for the runner).
resource "azurerm_mssql_firewall_rule" "allow_azure" {
  count            = var.allow_azure_services_sql_access ? 1 : 0
  name             = "Allow Azure Services"
  server_id        = azurerm_mssql_server.wayd_sql_server.id
  start_ip_address = "0.0.0.0"
  end_ip_address   = "0.0.0.0"
}
