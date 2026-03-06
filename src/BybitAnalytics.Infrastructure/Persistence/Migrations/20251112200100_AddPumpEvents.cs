using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BybitAnalytics.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPumpEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PumpEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Symbol = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    InstrumentType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    EventType = table.Column<int>(type: "integer", nullable: false),
                    StartTimeUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EndTimeUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PriceChangePercent = table.Column<decimal>(type: "numeric(10,4)", nullable: true),
                    VolumeChangePercent = table.Column<decimal>(type: "numeric(10,4)", nullable: true),
                    Source = table.Column<int>(type: "integer", nullable: false),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PumpEvents", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PumpEvents_Symbol_EventType_StartTimeUtc",
                table: "PumpEvents",
                columns: new[] { "Symbol", "EventType", "StartTimeUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PumpEvents");
        }
    }
}
