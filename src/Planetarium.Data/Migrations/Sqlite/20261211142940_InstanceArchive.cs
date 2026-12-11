using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Planetarium.Data.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class InstanceArchive : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "archived_utc",
                table: "instances",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "archived_utc",
                table: "instances");
        }
    }
}
