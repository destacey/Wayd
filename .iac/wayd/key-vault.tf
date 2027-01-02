# Access policies rather than RBAC: creating a role assignment needs permission the Terraform
# service principal is not granted (Contributor cannot assign roles). The vault stays reachable
# on its public endpoint; the policies are what limit who can read a secret. Container Apps
# pulls secrets as the API identity when a revision starts.
resource "azurerm_key_vault" "wayd" {
  name                       = var.key_vault_name != "" ? var.key_vault_name : "kv-${local.name_stem}"
  location                   = azurerm_resource_group.wayd_dev_rg.location
  resource_group_name        = azurerm_resource_group.wayd_dev_rg.name
  tenant_id                  = data.azurerm_client_config.current.tenant_id
  sku_name                   = "standard"
  soft_delete_retention_days = 90
  rbac_authorization_enabled = false

  tags = local.common_tags
}

resource "azurerm_key_vault_access_policy" "terraform" {
  key_vault_id = azurerm_key_vault.wayd.id
  tenant_id    = data.azurerm_client_config.current.tenant_id
  object_id    = data.azurerm_client_config.current.object_id

  secret_permissions = ["Get", "List", "Set", "Delete", "Recover", "Purge"]
}

resource "azurerm_key_vault_access_policy" "api" {
  key_vault_id = azurerm_key_vault.wayd.id
  tenant_id    = data.azurerm_client_config.current.tenant_id
  object_id    = azurerm_user_assigned_identity.api.principal_id

  secret_permissions = ["Get"]
}

resource "azurerm_key_vault_secret" "signalr" {
  name         = "signalr-conn-string"
  value        = azurerm_signalr_service.wayd_signalr.primary_connection_string
  key_vault_id = azurerm_key_vault.wayd.id

  depends_on = [azurerm_key_vault_access_policy.terraform]
  tags       = local.common_tags
}

resource "azurerm_key_vault_secret" "jwt" {
  name         = "local-jwt-secret"
  value        = var.local_jwt_secret
  key_vault_id = azurerm_key_vault.wayd.id

  depends_on = [azurerm_key_vault_access_policy.terraform]
  tags       = local.common_tags
}

# Written once. value_wo is not stored in state, and a later apply updates the secret only when
# value_wo_version changes. Incrementing it rotates the key and makes every stored connector
# credential unreadable. Back the value up outside this vault: soft-delete can still be purged.
resource "azurerm_key_vault_secret" "dataprotection" {
  name             = "dataprotection-master-key"
  value_wo         = var.dataprotection_master_key
  value_wo_version = 1
  key_vault_id     = azurerm_key_vault.wayd.id

  depends_on = [azurerm_key_vault_access_policy.terraform]
  tags       = local.common_tags
}
