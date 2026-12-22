variable "environment" {
  description = "Deployment environment."
  type        = string

  validation {
    condition     = contains(["dev", "prod"], var.environment)
    error_message = "Use dev or prod."
  }
}

variable "location" {
  description = "Azure region for every resource."
  type        = string
  default     = "uksouth"
}
