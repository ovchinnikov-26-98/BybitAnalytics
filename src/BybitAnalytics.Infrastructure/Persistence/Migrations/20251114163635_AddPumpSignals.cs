using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BybitAnalytics.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPumpSignals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PumpSignals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Symbol = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Level = table.Column<int>(type: "integer", nullable: false),
                    DetectedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    StartTimeUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EndTimeUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RuleName = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Reason = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    MetricsJson = table.Column<string>(type: "text", nullable: true),
                    Confidence = table.Column<decimal>(type: "numeric(5,2)", nullable: false),
                    IsConfirmed = table.Column<bool>(type: "boolean", nullable: true),
                    ConfirmedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PumpSignals", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PumpSignals_DetectedAtUtc",
                table: "PumpSignals",
                column: "DetectedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_PumpSignals_Symbol_DetectedAtUtc",
                table: "PumpSignals",
                columns: new[] { "Symbol", "DetectedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PumpSignals_Symbol_Level_DetectedAtUtc",
                table: "PumpSignals",
                columns: new[] { "Symbol", "Level", "DetectedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PumpSignals");
        }
    }
}
