using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Persistence.Migrations;

/// <inheritdoc />
public partial class _20261208054547_AddHeatingStatus : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "heating_status",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false),
                boiler_on = table.Column<bool>(type: "boolean", nullable: false),
                last_switched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                reason = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                evaluated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_heating_status", x => x.id);
                table.CheckConstraint("ck_heating_status_single_row", "id = 1");
            });

        migrationBuilder.CreateTable(
            name: "heating_zone_status",
            columns: table => new
            {
                zone_id = table.Column<int>(type: "integer", nullable: false),
                temperature = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                target_temperature = table.Column<decimal>(type: "numeric(4,1)", precision: 4, scale: 1, nullable: false),
                target_source = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                level = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                lead = table.Column<bool>(type: "boolean", nullable: false),
                lead_demand = table.Column<bool>(type: "boolean", nullable: false),
                guard_demand = table.Column<bool>(type: "boolean", nullable: false),
                evaluated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_heating_zone_status", x => x.zone_id);
                table.ForeignKey(
                    name: "fk_heating_zone_status_heating_zones_zone_id",
                    column: x => x.zone_id,
                    principalTable: "heating_zones",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.UpdateData(
            table: "heating_settings",
            keyColumn: "id",
            keyValue: 1,
            column: "stale_after_minutes",
            value: 240);

        migrationBuilder.InsertData(
            table: "heating_status",
            columns: new[] { "id", "boiler_on", "evaluated_at", "last_switched_at", "reason" },
            values: new object[] { 1, false, null, null, "The controller has not run yet." });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "heating_status");

        migrationBuilder.DropTable(
            name: "heating_zone_status");

        migrationBuilder.UpdateData(
            table: "heating_settings",
            keyColumn: "id",
            keyValue: 1,
            column: "stale_after_minutes",
            value: 15);
    }
}
