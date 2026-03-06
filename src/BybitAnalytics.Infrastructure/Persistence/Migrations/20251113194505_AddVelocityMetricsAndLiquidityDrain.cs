using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BybitAnalytics.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddVelocityMetricsAndLiquidityDrain : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "BestBidPrice",
                table: "OrderBookDepthSnapshots",
                type: "numeric",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(38,18)");

            migrationBuilder.AlterColumn<decimal>(
                name: "BestAskPrice",
                table: "OrderBookDepthSnapshots",
                type: "numeric",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(38,18)");

            migrationBuilder.CreateTable(
                name: "LiquidityDrainEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Symbol = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    StartTimeUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EndTimeUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    InitialBidDepth1Percent = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    FinalBidDepth1Percent = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    InitialAskDepth1Percent = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    FinalAskDepth1Percent = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    BidDrainSpeedPercentPerMinute = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    AskDrainSpeedPercentPerMinute = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    InitialCostToMoveBid1Percent = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    FinalCostToMoveBid1Percent = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    InitialCostToMoveAsk1Percent = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    FinalCostToMoveAsk1Percent = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    CostToMoveBidVelocityPercentPerMinute = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    CostToMoveAskVelocityPercentPerMinute = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    IsSignificant = table.Column<bool>(type: "boolean", nullable: false),
                    TriggerReason = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LiquidityDrainEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "VelocityMetrics",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Symbol = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Interval = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    OpenTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CandleId = table.Column<Guid>(type: "uuid", nullable: false),
                    PriceVelocity = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    PriceAcceleration = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    VolumeVelocity = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    VolumeAcceleration = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VelocityMetrics", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VelocityMetrics_Candles_CandleId",
                        column: x => x.CandleId,
                        principalTable: "Candles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LiquidityDrainEvents_Symbol_StartTimeUtc_EndTimeUtc",
                table: "LiquidityDrainEvents",
                columns: new[] { "Symbol", "StartTimeUtc", "EndTimeUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_VelocityMetrics_CandleId",
                table: "VelocityMetrics",
                column: "CandleId");

            migrationBuilder.CreateIndex(
                name: "IX_VelocityMetrics_Symbol_Interval_OpenTime",
                table: "VelocityMetrics",
                columns: new[] { "Symbol", "Interval", "OpenTime" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LiquidityDrainEvents");

            migrationBuilder.DropTable(
                name: "VelocityMetrics");

            migrationBuilder.AlterColumn<decimal>(
                name: "BestBidPrice",
                table: "OrderBookDepthSnapshots",
                type: "numeric(38,18)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric");

            migrationBuilder.AlterColumn<decimal>(
                name: "BestAskPrice",
                table: "OrderBookDepthSnapshots",
                type: "numeric(38,18)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric");
        }
    }
}
