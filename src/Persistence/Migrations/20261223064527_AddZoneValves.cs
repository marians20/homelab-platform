using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223064527_AddZoneValves : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "valves_open",
            table: "heating_zone_status",
            type: "boolean",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "heating_zone_valves",
            columns: table => new
            {
                actuator_id = table.Column<int>(type: "integer", nullable: false),
                zone_id = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_heating_zone_valves", x => new { x.actuator_id, x.zone_id });
                table.ForeignKey(
                    name: "fk_heating_zone_valves_actuators_actuator_id",
                    column: x => x.actuator_id,
                    principalTable: "actuators",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_heating_zone_valves_heating_zones_zone_id",
                    column: x => x.zone_id,
                    principalTable: "heating_zones",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_heating_zone_valves_zone_id",
            table: "heating_zone_valves",
            column: "zone_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "heating_zone_valves");

        migrationBuilder.DropColumn(
            name: "valves_open",
            table: "heating_zone_status");
    }
}
