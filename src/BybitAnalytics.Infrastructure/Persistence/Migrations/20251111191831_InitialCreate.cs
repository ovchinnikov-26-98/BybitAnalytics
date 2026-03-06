using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BybitAnalytics.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Candles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Symbol = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Interval = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    OpenTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CloseTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Open = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    High = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    Low = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    Close = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    Volume = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    Turnover = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Candles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OrderBookSnapshots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Symbol = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CapturedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    BestBidPrice = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    BestBidQuantity = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    BestAskPrice = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    BestAskQuantity = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    BidAskSpread = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    BidVolumeUsd = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    AskVolumeUsd = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    Imbalance = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderBookSnapshots", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "VolumeAnomalies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CandleId = table.Column<Guid>(type: "uuid", nullable: false),
                    Symbol = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Interval = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    OpenTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Volume = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    ZScore = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    RollingAverage = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    RollingStandardDeviation = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    TriggerReason = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    DetectedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VolumeAnomalies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VolumeAnomalies_Candles_CandleId",
                        column: x => x.CandleId,
                        principalTable: "Candles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Candles_Symbol_Interval_OpenTime",
                table: "Candles",
                columns: new[] { "Symbol", "Interval", "OpenTime" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderBookSnapshots_Symbol_CapturedAt",
                table: "OrderBookSnapshots",
                columns: new[] { "Symbol", "CapturedAt" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VolumeAnomalies_CandleId",
                table: "VolumeAnomalies",
                column: "CandleId");

            migrationBuilder.CreateIndex(
                name: "IX_VolumeAnomalies_Symbol_Interval_OpenTime",
                table: "VolumeAnomalies",
                columns: new[] { "Symbol", "Interval", "OpenTime" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrderBookSnapshots");

            migrationBuilder.DropTable(
                name: "VolumeAnomalies");

            migrationBuilder.DropTable(
                name: "Candles");
        }
    }
}
