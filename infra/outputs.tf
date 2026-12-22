output "web_identity_client_id" {
  description = "Client ID the web app uses to reach the database."
  value       = azurerm_user_assigned_identity.web.client_id
}
