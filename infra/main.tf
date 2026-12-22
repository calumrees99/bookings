locals {
  names = {
    resource_group = "rg-bookings-${var.environment}-uks"
    identity       = "id-bookings-${var.environment}-uks"
  }
}

resource "azurerm_resource_group" "main" {
  name     = local.names.resource_group
  location = var.location
}

resource "azurerm_user_assigned_identity" "web" {
  name                = local.names.identity
  location            = azurerm_resource_group.main.location
  resource_group_name = azurerm_resource_group.main.name
}
