using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GhaylFleet.Migrations.PostgreSQL.Fleet;

/// <inheritdoc />
public partial class InitialFleet : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "fleet");

        migrationBuilder.CreateTable(
            name: "Activity",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EntityType = table.Column<string>(type: "text", nullable: false),
                EntityId = table.Column<Guid>(type: "uuid", nullable: false),
                Action = table.Column<string>(type: "text", nullable: false),
                Summary = table.Column<string>(type: "text", nullable: false),
                TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UnitId = table.Column<Guid>(type: "uuid", nullable: true),
                Revision = table.Column<int>(type: "integer", nullable: false),
                CreatedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                LastModifiedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastModifiedBy = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Activity", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Drivers",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Email = table.Column<string>(type: "text", nullable: true),
                Phone = table.Column<string>(type: "text", nullable: true),
                LicenseNumber = table.Column<string>(type: "text", nullable: false),
                LicenseCategories = table.Column<string>(type: "text", nullable: false),
                LicenseExpiry = table.Column<DateOnly>(type: "date", nullable: false),
                Active = table.Column<bool>(type: "boolean", nullable: false),
                TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UnitId = table.Column<Guid>(type: "uuid", nullable: true),
                Revision = table.Column<int>(type: "integer", nullable: false),
                CreatedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                LastModifiedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastModifiedBy = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Drivers", x => x.Id);
                table.UniqueConstraint("AK_Drivers_TenantId_Id", x => new { x.TenantId, x.Id });
            });

        migrationBuilder.CreateTable(
            name: "Parts",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Sku = table.Column<string>(type: "text", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Unit = table.Column<string>(type: "text", nullable: false),
                Quantity = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                ReorderPoint = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                UnitCost = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                Location = table.Column<string>(type: "text", nullable: true),
                TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UnitId = table.Column<Guid>(type: "uuid", nullable: true),
                Revision = table.Column<int>(type: "integer", nullable: false),
                CreatedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                LastModifiedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastModifiedBy = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Parts", x => x.Id);
                table.UniqueConstraint("AK_Parts_TenantId_Id", x => new { x.TenantId, x.Id });
            });

        migrationBuilder.CreateTable(
            name: "Settings",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Mode = table.Column<string>(type: "text", nullable: false),
                Currency = table.Column<string>(type: "text", nullable: false),
                TimeZone = table.Column<string>(type: "text", nullable: false),
                DistanceUnit = table.Column<string>(type: "text", nullable: false),
                VolumeUnit = table.Column<string>(type: "text", nullable: false),
                RequireTripApproval = table.Column<bool>(type: "boolean", nullable: false),
                RequireDriverAssignment = table.Column<bool>(type: "boolean", nullable: false),
                DueSoonDays = table.Column<int>(type: "integer", nullable: false),
                WorkspaceName = table.Column<string>(type: "text", nullable: false),
                TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UnitId = table.Column<Guid>(type: "uuid", nullable: true),
                Revision = table.Column<int>(type: "integer", nullable: false),
                CreatedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                LastModifiedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastModifiedBy = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Settings", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Vehicles",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Code = table.Column<string>(type: "text", nullable: false),
                Registration = table.Column<string>(type: "text", nullable: false),
                Make = table.Column<string>(type: "text", nullable: false),
                Model = table.Column<string>(type: "text", nullable: false),
                Year = table.Column<int>(type: "integer", nullable: false),
                Kind = table.Column<string>(type: "text", nullable: false),
                FuelType = table.Column<string>(type: "text", nullable: false),
                OdometerKm = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                EngineHours = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                TechnicalStatus = table.Column<string>(type: "text", nullable: false),
                Ownership = table.Column<string>(type: "text", nullable: false),
                RegistrationExpiry = table.Column<DateOnly>(type: "date", nullable: true),
                InsuranceExpiry = table.Column<DateOnly>(type: "date", nullable: true),
                Seats = table.Column<int>(type: "integer", nullable: false),
                Notes = table.Column<string>(type: "text", nullable: true),
                TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UnitId = table.Column<Guid>(type: "uuid", nullable: true),
                Revision = table.Column<int>(type: "integer", nullable: false),
                CreatedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                LastModifiedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastModifiedBy = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Vehicles", x => x.Id);
                table.UniqueConstraint("AK_Vehicles_TenantId_Id", x => new { x.TenantId, x.Id });
            });

        migrationBuilder.CreateTable(
            name: "Assignments",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                BeneficiaryUnitId = table.Column<Guid>(type: "uuid", nullable: false),
                StartUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                EndUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Purpose = table.Column<string>(type: "text", nullable: true),
                ReturnedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UnitId = table.Column<Guid>(type: "uuid", nullable: true),
                Revision = table.Column<int>(type: "integer", nullable: false),
                CreatedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                LastModifiedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastModifiedBy = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Assignments", x => x.Id);
                table.ForeignKey(
                    name: "FK_Assignments_Vehicles_TenantId_VehicleId",
                    columns: x => new { x.TenantId, x.VehicleId },
                    principalSchema: "fleet",
                    principalTable: "Vehicles",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "FuelEntries",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                FilledOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                OdometerKm = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                Litres = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                TotalCost = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                FuelType = table.Column<string>(type: "text", nullable: false),
                Station = table.Column<string>(type: "text", nullable: true),
                FullTank = table.Column<bool>(type: "boolean", nullable: false),
                Notes = table.Column<string>(type: "text", nullable: true),
                TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UnitId = table.Column<Guid>(type: "uuid", nullable: true),
                Revision = table.Column<int>(type: "integer", nullable: false),
                CreatedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                LastModifiedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastModifiedBy = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FuelEntries", x => x.Id);
                table.ForeignKey(
                    name: "FK_FuelEntries_Vehicles_TenantId_VehicleId",
                    columns: x => new { x.TenantId, x.VehicleId },
                    principalSchema: "fleet",
                    principalTable: "Vehicles",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ServicePlans",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                DueDate = table.Column<DateOnly>(type: "date", nullable: true),
                DueOdometerKm = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
                DueEngineHours = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
                Completed = table.Column<bool>(type: "boolean", nullable: false),
                TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UnitId = table.Column<Guid>(type: "uuid", nullable: true),
                Revision = table.Column<int>(type: "integer", nullable: false),
                CreatedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                LastModifiedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastModifiedBy = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ServicePlans", x => x.Id);
                table.ForeignKey(
                    name: "FK_ServicePlans_Vehicles_TenantId_VehicleId",
                    columns: x => new { x.TenantId, x.VehicleId },
                    principalSchema: "fleet",
                    principalTable: "Vehicles",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Trips",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Reference = table.Column<string>(type: "text", nullable: false),
                Title = table.Column<string>(type: "text", nullable: false),
                Origin = table.Column<string>(type: "text", nullable: false),
                Destination = table.Column<string>(type: "text", nullable: false),
                StartUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                EndUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                VehicleId = table.Column<Guid>(type: "uuid", nullable: true),
                DriverId = table.Column<Guid>(type: "uuid", nullable: true),
                RequesterId = table.Column<Guid>(type: "uuid", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                StartOdometerKm = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
                EndOdometerKm = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
                StartedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CompletedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Notes = table.Column<string>(type: "text", nullable: true),
                TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UnitId = table.Column<Guid>(type: "uuid", nullable: true),
                Revision = table.Column<int>(type: "integer", nullable: false),
                CreatedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                LastModifiedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastModifiedBy = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Trips", x => x.Id);
                table.ForeignKey(
                    name: "FK_Trips_Drivers_TenantId_DriverId",
                    columns: x => new { x.TenantId, x.DriverId },
                    principalSchema: "fleet",
                    principalTable: "Drivers",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Trips_Vehicles_TenantId_VehicleId",
                    columns: x => new { x.TenantId, x.VehicleId },
                    principalSchema: "fleet",
                    principalTable: "Vehicles",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WorkOrders",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Reference = table.Column<string>(type: "text", nullable: false),
                VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "text", nullable: false),
                Priority = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                DueDate = table.Column<DateOnly>(type: "date", nullable: true),
                BlocksOperation = table.Column<bool>(type: "boolean", nullable: false),
                VendorName = table.Column<string>(type: "text", nullable: true),
                EstimatedCost = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                ActualCost = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                Notes = table.Column<string>(type: "text", nullable: true),
                CompletedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UnitId = table.Column<Guid>(type: "uuid", nullable: true),
                Revision = table.Column<int>(type: "integer", nullable: false),
                CreatedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                LastModifiedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastModifiedBy = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WorkOrders", x => x.Id);
                table.UniqueConstraint("AK_WorkOrders_TenantId_Id", x => new { x.TenantId, x.Id });
                table.ForeignKey(
                    name: "FK_WorkOrders_Vehicles_TenantId_VehicleId",
                    columns: x => new { x.TenantId, x.VehicleId },
                    principalSchema: "fleet",
                    principalTable: "Vehicles",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Inspections",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                VehicleId = table.Column<Guid>(type: "uuid", nullable: false),
                InspectedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                OdometerKm = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                Result = table.Column<string>(type: "text", nullable: false),
                BlocksOperation = table.Column<bool>(type: "boolean", nullable: false),
                Notes = table.Column<string>(type: "text", nullable: true),
                ItemsJson = table.Column<string>(type: "jsonb", nullable: false),
                WorkOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UnitId = table.Column<Guid>(type: "uuid", nullable: true),
                Revision = table.Column<int>(type: "integer", nullable: false),
                CreatedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                LastModifiedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastModifiedBy = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Inspections", x => x.Id);
                table.ForeignKey(
                    name: "FK_Inspections_Vehicles_TenantId_VehicleId",
                    columns: x => new { x.TenantId, x.VehicleId },
                    principalSchema: "fleet",
                    principalTable: "Vehicles",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Inspections_WorkOrders_TenantId_WorkOrderId",
                    columns: x => new { x.TenantId, x.WorkOrderId },
                    principalSchema: "fleet",
                    principalTable: "WorkOrders",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StockMovements",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PartId = table.Column<Guid>(type: "uuid", nullable: false),
                Type = table.Column<string>(type: "text", nullable: false),
                Quantity = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                UnitCost = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                WorkOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                Reason = table.Column<string>(type: "text", nullable: false),
                TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                UnitId = table.Column<Guid>(type: "uuid", nullable: true),
                Revision = table.Column<int>(type: "integer", nullable: false),
                CreatedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                LastModifiedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastModifiedBy = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StockMovements", x => x.Id);
                table.ForeignKey(
                    name: "FK_StockMovements_Parts_TenantId_PartId",
                    columns: x => new { x.TenantId, x.PartId },
                    principalSchema: "fleet",
                    principalTable: "Parts",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StockMovements_WorkOrders_TenantId_WorkOrderId",
                    columns: x => new { x.TenantId, x.WorkOrderId },
                    principalSchema: "fleet",
                    principalTable: "WorkOrders",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Activity_TenantId_EntityType_EntityId_CreatedOnUtc",
            schema: "fleet",
            table: "Activity",
            columns: new[] { "TenantId", "EntityType", "EntityId", "CreatedOnUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_Activity_TenantId_UnitId",
            schema: "fleet",
            table: "Activity",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_Assignments_TenantId_UnitId",
            schema: "fleet",
            table: "Assignments",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_Assignments_TenantId_VehicleId_StartUtc_EndUtc",
            schema: "fleet",
            table: "Assignments",
            columns: new[] { "TenantId", "VehicleId", "StartUtc", "EndUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_Drivers_TenantId_LicenseNumber",
            schema: "fleet",
            table: "Drivers",
            columns: new[] { "TenantId", "LicenseNumber" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Drivers_TenantId_UnitId",
            schema: "fleet",
            table: "Drivers",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_FuelEntries_TenantId_UnitId",
            schema: "fleet",
            table: "FuelEntries",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_FuelEntries_TenantId_VehicleId",
            schema: "fleet",
            table: "FuelEntries",
            columns: new[] { "TenantId", "VehicleId" });

        migrationBuilder.CreateIndex(
            name: "IX_Inspections_TenantId_UnitId",
            schema: "fleet",
            table: "Inspections",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_Inspections_TenantId_VehicleId",
            schema: "fleet",
            table: "Inspections",
            columns: new[] { "TenantId", "VehicleId" });

        migrationBuilder.CreateIndex(
            name: "IX_Inspections_TenantId_WorkOrderId",
            schema: "fleet",
            table: "Inspections",
            columns: new[] { "TenantId", "WorkOrderId" });

        migrationBuilder.CreateIndex(
            name: "IX_Parts_TenantId_Sku",
            schema: "fleet",
            table: "Parts",
            columns: new[] { "TenantId", "Sku" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Parts_TenantId_UnitId",
            schema: "fleet",
            table: "Parts",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_ServicePlans_TenantId_UnitId",
            schema: "fleet",
            table: "ServicePlans",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_ServicePlans_TenantId_VehicleId",
            schema: "fleet",
            table: "ServicePlans",
            columns: new[] { "TenantId", "VehicleId" });

        migrationBuilder.CreateIndex(
            name: "IX_Settings_TenantId",
            schema: "fleet",
            table: "Settings",
            column: "TenantId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Settings_TenantId_UnitId",
            schema: "fleet",
            table: "Settings",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_TenantId_PartId",
            schema: "fleet",
            table: "StockMovements",
            columns: new[] { "TenantId", "PartId" });

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_TenantId_UnitId",
            schema: "fleet",
            table: "StockMovements",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_StockMovements_TenantId_WorkOrderId",
            schema: "fleet",
            table: "StockMovements",
            columns: new[] { "TenantId", "WorkOrderId" });

        migrationBuilder.CreateIndex(
            name: "IX_Trips_TenantId_DriverId_StartUtc_EndUtc",
            schema: "fleet",
            table: "Trips",
            columns: new[] { "TenantId", "DriverId", "StartUtc", "EndUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_Trips_TenantId_Reference",
            schema: "fleet",
            table: "Trips",
            columns: new[] { "TenantId", "Reference" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Trips_TenantId_UnitId",
            schema: "fleet",
            table: "Trips",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_Trips_TenantId_VehicleId_StartUtc_EndUtc",
            schema: "fleet",
            table: "Trips",
            columns: new[] { "TenantId", "VehicleId", "StartUtc", "EndUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_Vehicles_TenantId_Code",
            schema: "fleet",
            table: "Vehicles",
            columns: new[] { "TenantId", "Code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Vehicles_TenantId_Registration",
            schema: "fleet",
            table: "Vehicles",
            columns: new[] { "TenantId", "Registration" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Vehicles_TenantId_UnitId",
            schema: "fleet",
            table: "Vehicles",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_WorkOrders_TenantId_Reference",
            schema: "fleet",
            table: "WorkOrders",
            columns: new[] { "TenantId", "Reference" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WorkOrders_TenantId_UnitId",
            schema: "fleet",
            table: "WorkOrders",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_WorkOrders_TenantId_VehicleId",
            schema: "fleet",
            table: "WorkOrders",
            columns: new[] { "TenantId", "VehicleId" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Activity",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "Assignments",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "FuelEntries",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "Inspections",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "ServicePlans",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "Settings",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "StockMovements",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "Trips",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "Parts",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "WorkOrders",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "Drivers",
            schema: "fleet");

        migrationBuilder.DropTable(
            name: "Vehicles",
            schema: "fleet");
    }
}
