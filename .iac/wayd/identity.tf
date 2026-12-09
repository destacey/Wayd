# The API's identity: Key Vault reads the secrets, and Azure SQL sees this name as the
# database user the deploy job creates. A user-assigned identity exists before the container
# app, so the vault policy and the SQL user do not have to wait on the app.
resource "azurerm_user_assigned_identity" "api" {
  name                = "id-${local.name_stem}"
  location            = azurerm_resource_group.wayd_dev_rg.location
  resource_group_name = azurerm_resource_group.wayd_dev_rg.name

  tags = local.common_tags
}
