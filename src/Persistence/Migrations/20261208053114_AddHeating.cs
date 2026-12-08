using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Persistence.Migrations;

/// <inheritdoc />
public partial class _20261208053114_AddHeating : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "heating_levels",
            columns: table => new
            {
                level = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                temperature = table.Column<decimal>(type: "numeric(4,1)", precision: 4, scale: 1, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_heating_levels", x => x.level);
            });

        migrationBuilder.CreateTable(
            name: "heating_settings",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false),
                enabled = table.Column<bool>(type: "boolean", nullable: false),
                boiler_actuator_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                time_zone = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                frost_floor = table.Column<decimal>(type: "numeric(4,1)", precision: 4, scale: 1, nullable: false),
                turn_on_below = table.Column<decimal>(type: "numeric(3,1)", precision: 3, scale: 1, nullable: false),
                turn_off_above = table.Column<decimal>(type: "numeric(3,1)", precision: 3, scale: 1, nullable: false),
                minimum_on_minutes = table.Column<int>(type: "integer", nullable: false),
                minimum_off_minutes = table.Column<int>(type: "integer", nullable: false),
                guard_margin = table.Column<decimal>(type: "numeric(3,1)", precision: 3, scale: 1, nullable: false),
                lead_ceiling = table.Column<decimal>(type: "numeric(3,1)", precision: 3, scale: 1, nullable: false),
                maximum_run_minutes = table.Column<int>(type: "integer", nullable: false),
                stale_after_minutes = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_heating_settings", x => x.id);
                table.CheckConstraint("ck_heating_settings_single_row", "id = 1");
            });

        migrationBuilder.CreateTable(
            name: "heating_zones",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                minimum_temperature = table.Column<decimal>(type: "numeric(4,1)", precision: 4, scale: 1, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_heating_zones", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "heating_holidays",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                level = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                priority = table.Column<int>(type: "integer", nullable: false),
                zone_id = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_heating_holidays", x => x.id);
                table.ForeignKey(
                    name: "fk_heating_holidays_heating_zones_zone_id",
                    column: x => x.zone_id,
                    principalTable: "heating_zones",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "heating_overrides",
            columns: table => new
            {
                zone_id = table.Column<int>(type: "integer", nullable: false),
                kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                temperature = table.Column<decimal>(type: "numeric(4,1)", precision: 4, scale: 1, nullable: true),
                until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_heating_overrides", x => x.zone_id);
                table.ForeignKey(
                    name: "fk_heating_overrides_heating_zones_zone_id",
                    column: x => x.zone_id,
                    principalTable: "heating_zones",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "heating_switch_points",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                zone_id = table.Column<int>(type: "integer", nullable: false),
                days = table.Column<int>(type: "integer", nullable: false),
                time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                level = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                lead = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_heating_switch_points", x => x.id);
                table.ForeignKey(
                    name: "fk_heating_switch_points_heating_zones_zone_id",
                    column: x => x.zone_id,
                    principalTable: "heating_zones",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "heating_zone_levels",
            columns: table => new
            {
                zone_id = table.Column<int>(type: "integer", nullable: false),
                level = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                temperature = table.Column<decimal>(type: "numeric(4,1)", precision: 4, scale: 1, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_heating_zone_levels", x => new { x.zone_id, x.level });
                table.ForeignKey(
                    name: "fk_heating_zone_levels_heating_zones_zone_id",
                    column: x => x.zone_id,
                    principalTable: "heating_zones",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "heating_zone_sensors",
            columns: table => new
            {
                sensor_id = table.Column<int>(type: "integer", nullable: false),
                zone_id = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_heating_zone_sensors", x => new { x.sensor_id, x.zone_id });
                table.ForeignKey(
                    name: "fk_heating_zone_sensors_heating_zones_zone_id",
                    column: x => x.zone_id,
                    principalTable: "heating_zones",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_heating_zone_sensors_temperature_sensors_sensor_id",
                    column: x => x.sensor_id,
                    principalTable: "temperature_sensors",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.InsertData(
            table: "heating_levels",
            columns: new[] { "level", "temperature" },
            values: new object[,]
            {
                { "Comfort", 21m },
                { "Eco", 18m },
                { "Frost", 7m },
                { "Night", 17m }
            });

        migrationBuilder.InsertData(
            table: "heating_settings",
            columns: new[] { "id", "boiler_actuator_id", "enabled", "frost_floor", "guard_margin", "lead_ceiling", "maximum_run_minutes", "minimum_off_minutes", "minimum_on_minutes", "stale_after_minutes", "time_zone", "turn_off_above", "turn_on_below" },
            values: new object[] { 1, null, false, 5m, 0.5m, 1.5m, 240, 5, 5, 15, "Europe/Bucharest", 0.2m, 0.3m });

        migrationBuilder.CreateIndex(
            name: "ix_heating_holidays_end",
            table: "heating_holidays",
            column: "end");

        migrationBuilder.CreateIndex(
            name: "ix_heating_holidays_zone_id",
            table: "heating_holidays",
            column: "zone_id");

        migrationBuilder.CreateIndex(
            name: "ix_heating_switch_points_zone_id",
            table: "heating_switch_points",
            column: "zone_id");

        migrationBuilder.CreateIndex(
            name: "ix_heating_zone_sensors_zone_id",
            table: "heating_zone_sensors",
            column: "zone_id");

        migrationBuilder.CreateIndex(
            name: "ix_heating_zones_name",
            table: "heating_zones",
            column: "name",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "heating_holidays");

        migrationBuilder.DropTable(
            name: "heating_levels");

        migrationBuilder.DropTable(
            name: "heating_overrides");

        migrationBuilder.DropTable(
            name: "heating_settings");

        migrationBuilder.DropTable(
            name: "heating_switch_points");

        migrationBuilder.DropTable(
            name: "heating_zone_levels");

        migrationBuilder.DropTable(
            name: "heating_zone_sensors");

        migrationBuilder.DropTable(
            name: "heating_zones");
    }
}
