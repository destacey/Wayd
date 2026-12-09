# The deploy job runs EF migrations as the SQL administrator. The API connects as its managed identity.
output "sql_server_connection_string" {
  value     = local.sql_admin_conn_string
  sensitive = true
}

output "sql_server_fqdn" {
  value = azurerm_mssql_server.wayd_sql_server.fully_qualified_domain_name
}

output "sql_database_name" {
  value = azurerm_mssql_database.wayd_db.name
}

output "api_identity_name" {
  value = azurerm_user_assigned_identity.api.name
}

# The deploy job opens the SQL firewall to its runner's IP by name, so it needs these two.
output "resource_group_name" {
  value = azurerm_resource_group.wayd_dev_rg.name
}

output "sql_server_name" {
  value = azurerm_mssql_server.wayd_sql_server.name
}

output "sql_server_identity_principal_id" {
  value = azurerm_mssql_server.wayd_sql_server.identity[0].principal_id
}

output "api_hostname" {
  value = azurerm_container_app.wayd_backend.ingress.0.fqdn
}

output "client_hostname" {
  value = azurerm_container_app.wayd_frontend.ingress.0.fqdn
}

output "signalr_hostname" {
  value = azurerm_signalr_service.wayd_signalr.hostname
}
