using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Persistence.Migrations;

/// <inheritdoc />
public partial class _20261208050055_AddActuators : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "actuators",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                logical_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                entity_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                area = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                missing = table.Column<bool>(type: "boolean", nullable: false),
                first_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_actuators", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_actuators_entity_id",
            table: "actuators",
            column: "entity_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_actuators_logical_id",
            table: "actuators",
            column: "logical_id",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "actuators");
    }
}
