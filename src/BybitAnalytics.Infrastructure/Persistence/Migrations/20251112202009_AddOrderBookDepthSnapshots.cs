using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BybitAnalytics.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderBookDepthSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrderBookDepthSnapshots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Symbol = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CapturedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    BestBidPrice = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    BestAskPrice = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    SpreadAbsolute = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    SpreadPercent = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    TotalBidVolume = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    TotalAskVolume = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    BidAskRatio = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    BidDepth01Percent = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    AskDepth01Percent = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    BidDepth05Percent = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    AskDepth05Percent = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    BidDepth1Percent = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    AskDepth1Percent = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    CostToMoveBid1Percent = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    CostToMoveAsk1Percent = table.Column<decimal>(type: "numeric(38,18)", nullable: false),
                    BidsJson = table.Column<string>(type: "jsonb", nullable: false),
                    AsksJson = table.Column<string>(type: "jsonb", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderBookDepthSnapshots", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrderBookDepthSnapshots_Symbol_CapturedAtUtc",
                table: "OrderBookDepthSnapshots",
                columns: new[] { "Symbol", "CapturedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrderBookDepthSnapshots");
        }
    }
}
