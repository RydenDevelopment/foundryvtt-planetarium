using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Planetarium.Data.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "instances",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    service_name = table.Column<string>(type: "TEXT", maxLength: 63, nullable: false),
                    hostname = table.Column<string>(type: "TEXT", maxLength: 253, nullable: true),
                    foundry_version = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    mode = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    created_utc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_instances", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "worlds",
                columns: table => new
                {
                    id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    instance_id = table.Column<int>(type: "INTEGER", nullable: false),
                    foundry_id = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    title = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    game_system = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    is_active = table.Column<bool>(type: "INTEGER", nullable: false),
                    last_played_utc = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_worlds", x => x.id);
                    table.ForeignKey(
                        name: "fk_worlds_instances",
                        column: x => x.instance_id,
                        principalTable: "instances",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ux_instances_service_name",
                table: "instances",
                column: "service_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_worlds_instance_foundry_id",
                table: "worlds",
                columns: new[] { "instance_id", "foundry_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "worlds");

            migrationBuilder.DropTable(
                name: "instances");
        }
    }
}
