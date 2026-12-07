using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GhaylFleet.Migrations.PostgreSQL.Fleet;

/// <inheritdoc />
public partial class FuelCardImportStorage : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "FuelCardTransactions",
            schema: "fleet",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                CreatedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                LastModifiedBy = table.Column<string>(type: "text", nullable: true),
                LastModifiedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Litres = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                OccurredOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                OdometerKm = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: true),
                Provider = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, collation: "C"),
                Revision = table.Column<int>(type: "integer", nullable: false),
                TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                TransactionId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "C"),
                UnitId = table.Column<Guid>(type: "uuid", nullable: true),
                VehicleId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FuelCardTransactions", x => x.Id);
                table.CheckConstraint("CK_FuelCardTransactions_Amount", "\"Amount\" BETWEEN 0 AND 1000000000");
                table.CheckConstraint("CK_FuelCardTransactions_Currency", "\"Currency\" ~ '^[A-Z]{3}$'");
                table.CheckConstraint("CK_FuelCardTransactions_Litres", "\"Litres\" > 0 AND \"Litres\" <= 100000");
                table.CheckConstraint("CK_FuelCardTransactions_Odometer", "\"OdometerKm\" IS NULL OR \"OdometerKm\" BETWEEN 0 AND 100000000");
                table.CheckConstraint("CK_FuelCardTransactions_Provider", "\"Provider\" ~ '^[a-z0-9][a-z0-9-]{0,49}$' AND length(regexp_replace(\"Provider\", '[^0-9]', '', 'g')) < 12");
                table.CheckConstraint("CK_FuelCardTransactions_TransactionId", "\"TransactionId\" ~ '^[A-Za-z0-9][A-Za-z0-9._-]{0,99}$' AND length(regexp_replace(\"TransactionId\", '[^0-9]', '', 'g')) < 12");
                table.ForeignKey(
                    name: "FK_FuelCardTransactions_Vehicles_TenantId_VehicleId",
                    columns: x => new { x.TenantId, x.VehicleId },
                    principalSchema: "fleet",
                    principalTable: "Vehicles",
                    principalColumns: new[] { "TenantId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_FuelCardTransactions_TenantId_UnitId",
            schema: "fleet",
            table: "FuelCardTransactions",
            columns: new[] { "TenantId", "UnitId" });

        migrationBuilder.CreateIndex(
            name: "IX_FuelCardTransactions_TenantId_Provider_TransactionId",
            schema: "fleet",
            table: "FuelCardTransactions",
            columns: new[] { "TenantId", "Provider", "TransactionId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_FuelCardTransactions_TenantId_VehicleId_OccurredOnUtc",
            schema: "fleet",
            table: "FuelCardTransactions",
            columns: new[] { "TenantId", "VehicleId", "OccurredOnUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "FuelCardTransactions", schema: "fleet");
    }
}
