################################################################################
# Dev Environment — US East 1
################################################################################

environment = "dev"
region      = "us-east-1"

################################################################################
# Network
################################################################################

vpc_cidr_block = "10.10.0.0/16"

public_subnets = {
  a = { cidr_block = "10.10.0.0/24", az = "us-east-1a" }
  b = { cidr_block = "10.10.1.0/24", az = "us-east-1b" }
}

private_subnets = {
  a = { cidr_block = "10.10.10.0/24", az = "us-east-1a" }
  b = { cidr_block = "10.10.11.0/24", az = "us-east-1b" }
}

single_nat_gateway = true

enable_s3_endpoint   = true
enable_ecr_endpoints = true
enable_logs_endpoint = true

################################################################################
# S3
################################################################################

app_s3_bucket_name        = "dev-ghaylfleet-app-bucket"
app_s3_enable_public_read = false
app_s3_enable_cloudfront  = true

################################################################################
# Frontend SPAs (S3 + CloudFront) — bucket names must be globally unique
################################################################################

dashboard_s3_bucket_name = "dev-ghaylfleet-dashboard"
admin_s3_bucket_name     = "dev-ghaylfleet-admin"
dashboard_demo_mode      = true

# HTTPS for the API without a custom domain: front the ALB with CloudFront
# (free *.cloudfront.net cert) so the HTTPS SPAs can call it (no mixed content).
enable_api_cloudfront = true

################################################################################
# Database
################################################################################

db_name                        = "ghaylfleetdb"
db_username                    = "ghaylfleetadmin"
db_manage_master_user_password = true

################################################################################
# Container Images
#
# Final image refs are "<registry>/<image_name>:<tag>", e.g.
#   YOUR_PRIVATE_REGISTRY/ghaylfleet-api:<tag>
#   YOUR_PRIVATE_REGISTRY/ghaylfleet-db-migrator:<tag>
# The tag is SHARED by both images (built together from the same commit) and must
# be immutable. Fleet CI does not publish images. Set the exact tag you have
# deliberately built and uploaded to your private registry.
################################################################################

container_registry  = "" # Required: set your own private registry before deployment.
api_image_name      = "ghaylfleet-api"
migrator_image_name = "ghaylfleet-db-migrator"
container_image_tag = "" # Required: set an existing immutable image tag.

################################################################################
# DbMigrator — dev migrates AND seeds (admin + default tenant) on every deploy.
# Seeding is idempotent; Seed:* config comes from the image's appsettings.Development.json.
# Override explicitly via seed_default_admin_password / seed_demo_password if needed.
# Demo tenants (acme/globex) are opt-in: run deploy with --seed-demo / -SeedDemo.
################################################################################

migrator_command = ["apply", "--seed"]

################################################################################
# Services (Fargate Spot for cost savings)
################################################################################

api_cpu              = "1024" # 1 vCPU
api_memory           = "2048" # 2 GB — Fargate's minimum memory for 1 vCPU
api_desired_count    = 1
api_use_fargate_spot = true
