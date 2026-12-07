using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Persistence.Migrations;

/// <inheritdoc />
public partial class _20261207230309_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "temperature_sensors",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                logical_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                entity_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                area = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                unit = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                enabled = table.Column<bool>(type: "boolean", nullable: false),
                missing = table.Column<bool>(type: "boolean", nullable: false),
                first_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_temperature_sensors", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_temperature_sensors_entity_id",
            table: "temperature_sensors",
            column: "entity_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_temperature_sensors_logical_id",
            table: "temperature_sensors",
            column: "logical_id",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "temperature_sensors");
    }
}
