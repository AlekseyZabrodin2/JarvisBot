using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JarvisBot.Storage.Migrations
{
    /// <inheritdoc />
    public partial class AddLunchMenuDays : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LunchMenuDays",
                schema: "jarvis",
                columns: table => new
                {
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    OrdersAccepted = table.Column<bool>(type: "boolean", nullable: false),
                    ComplexesJson = table.Column<string>(type: "text", nullable: false),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastCheckedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LunchMenuDays", x => x.Date);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LunchMenuDays",
                schema: "jarvis");
        }
    }
}
