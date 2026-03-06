using BybitAnalytics.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace BybitAnalytics.Infrastructure.Persistence;

public class AnalyticsDbContext(DbContextOptions<AnalyticsDbContext> options) : DbContext(options)
{
    public DbSet<Candle> Candles => Set<Candle>();

    public DbSet<OrderBookSnapshot> OrderBookSnapshots => Set<OrderBookSnapshot>();

    public DbSet<OrderBookDepthSnapshot> OrderBookDepthSnapshots => Set<OrderBookDepthSnapshot>();

    public DbSet<VolumeAnomaly> VolumeAnomalies => Set<VolumeAnomaly>();

    public DbSet<PumpEvent> PumpEvents => Set<PumpEvent>();

    public DbSet<VelocityMetrics> VelocityMetrics => Set<VelocityMetrics>();

    public DbSet<LiquidityDrainEvent> LiquidityDrainEvents => Set<LiquidityDrainEvent>();

    public DbSet<PumpSignal> PumpSignals => Set<PumpSignal>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ConfigureCandles(modelBuilder);
        ConfigureOrderBookSnapshots(modelBuilder);
        ConfigureVolumeAnomalies(modelBuilder);
        ConfigurePumpEvents(modelBuilder);
        ConfigureOrderBookDepthSnapshots(modelBuilder);
        ConfigureVelocityMetrics(modelBuilder);
        ConfigureLiquidityDrainEvents(modelBuilder);
        ConfigurePumpSignals(modelBuilder);
    }

    private static void ConfigureCandles(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Candle>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Symbol)
                .IsRequired()
                .HasMaxLength(64);

            entity.Property(e => e.Interval)
                .IsRequired()
                .HasMaxLength(16);

            entity.HasIndex(e => new { e.Symbol, e.Interval, e.OpenTime })
                .IsUnique();

            entity.Property(e => e.Open).HasColumnType("numeric(38,18)");
            entity.Property(e => e.High).HasColumnType("numeric(38,18)");
            entity.Property(e => e.Low).HasColumnType("numeric(38,18)");
            entity.Property(e => e.Close).HasColumnType("numeric(38,18)");
            entity.Property(e => e.Volume).HasColumnType("numeric(38,18)");
            entity.Property(e => e.Turnover).HasColumnType("numeric(38,18)");
        });
    }

    private static void ConfigureOrderBookSnapshots(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OrderBookSnapshot>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Symbol)
                .IsRequired()
                .HasMaxLength(64);

            entity.HasIndex(e => new { e.Symbol, e.CapturedAt })
                .IsUnique();

            entity.Property(e => e.BestBidPrice).HasColumnType("numeric(38,18)");
            entity.Property(e => e.BestAskPrice).HasColumnType("numeric(38,18)");
            entity.Property(e => e.BestBidQuantity).HasColumnType("numeric(38,18)");
            entity.Property(e => e.BestAskQuantity).HasColumnType("numeric(38,18)");
            entity.Property(e => e.BidAskSpread).HasColumnType("numeric(38,18)");
            entity.Property(e => e.BidVolumeUsd).HasColumnType("numeric(38,18)");
            entity.Property(e => e.AskVolumeUsd).HasColumnType("numeric(38,18)");
            entity.Property(e => e.Imbalance).HasColumnType("numeric(38,18)");
        });
    }

    private static void ConfigureVolumeAnomalies(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<VolumeAnomaly>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Symbol)
                .IsRequired()
                .HasMaxLength(64);

            entity.Property(e => e.Interval)
                .IsRequired()
                .HasMaxLength(16);

            entity.Property(e => e.Volume).HasColumnType("numeric(38,18)");
            entity.Property(e => e.ZScore).HasColumnType("numeric(38,18)");
            entity.Property(e => e.RollingAverage).HasColumnType("numeric(38,18)");
            entity.Property(e => e.RollingStandardDeviation).HasColumnType("numeric(38,18)");

            entity.Property(e => e.TriggerReason)
                .IsRequired()
                .HasMaxLength(256);

            entity.HasIndex(e => new { e.Symbol, e.Interval, e.OpenTime });

            entity.HasOne(e => e.Candle)
                .WithMany(c => c.VolumeAnomalies)
                .HasForeignKey(e => e.CandleId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigurePumpEvents(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PumpEvent>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Symbol)
                .IsRequired()
                .HasMaxLength(64);

            entity.Property(e => e.InstrumentType)
                .IsRequired()
                .HasMaxLength(32);

            entity.Property(e => e.EventType)
                .HasConversion<int>();

            entity.Property(e => e.Source)
                .HasConversion<int>();

            entity.Property(e => e.PriceChangePercent)
                .HasColumnType("numeric(10,4)");

            entity.Property(e => e.VolumeChangePercent)
                .HasColumnType("numeric(10,4)");

            entity.Property(e => e.Notes)
                .HasMaxLength(2000);

            entity.Property(e => e.CreatedAtUtc)
                .IsRequired();

            entity.HasIndex(e => new { e.Symbol, e.EventType, e.StartTimeUtc });
        });
    }

    private static void ConfigureOrderBookDepthSnapshots(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OrderBookDepthSnapshot>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Symbol)
                .IsRequired()
                .HasMaxLength(64);

            entity.Property(e => e.BidsJson)
                .IsRequired()
                .HasColumnType("jsonb");

            entity.Property(e => e.AsksJson)
                .IsRequired()
                .HasColumnType("jsonb");

            entity.Property(e => e.CreatedAtUtc)
                .IsRequired();

            entity.Property(e => e.SpreadAbsolute).HasColumnType("numeric(38,18)");
            entity.Property(e => e.SpreadPercent).HasColumnType("numeric(38,18)");
            entity.Property(e => e.TotalBidVolume).HasColumnType("numeric(38,18)");
            entity.Property(e => e.TotalAskVolume).HasColumnType("numeric(38,18)");
            entity.Property(e => e.BidAskRatio).HasColumnType("numeric(38,18)");
            entity.Property(e => e.BidDepth01Percent).HasColumnType("numeric(38,18)");
            entity.Property(e => e.AskDepth01Percent).HasColumnType("numeric(38,18)");
            entity.Property(e => e.BidDepth05Percent).HasColumnType("numeric(38,18)");
            entity.Property(e => e.AskDepth05Percent).HasColumnType("numeric(38,18)");
            entity.Property(e => e.BidDepth1Percent).HasColumnType("numeric(38,18)");
            entity.Property(e => e.AskDepth1Percent).HasColumnType("numeric(38,18)");
            entity.Property(e => e.CostToMoveBid1Percent).HasColumnType("numeric(38,18)");
            entity.Property(e => e.CostToMoveAsk1Percent).HasColumnType("numeric(38,18)");

            entity.HasIndex(e => new { e.Symbol, e.CapturedAtUtc });
        });
    }

    private static void ConfigureVelocityMetrics(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<VelocityMetrics>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Symbol)
                .IsRequired()
                .HasMaxLength(64);

            entity.Property(e => e.Interval)
                .IsRequired()
                .HasMaxLength(16);

            entity.Property(e => e.PriceVelocity).HasColumnType("numeric(38,18)");
            entity.Property(e => e.PriceAcceleration).HasColumnType("numeric(38,18)");
            entity.Property(e => e.VolumeVelocity).HasColumnType("numeric(38,18)");
            entity.Property(e => e.VolumeAcceleration).HasColumnType("numeric(38,18)");

            entity.Property(e => e.CreatedAtUtc)
                .IsRequired();

            entity.HasIndex(e => new { e.Symbol, e.Interval, e.OpenTime });

            entity.HasOne(e => e.Candle)
                .WithMany()
                .HasForeignKey(e => e.CandleId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureLiquidityDrainEvents(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LiquidityDrainEvent>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Symbol)
                .IsRequired()
                .HasMaxLength(64);

            entity.Property(e => e.InitialBidDepth1Percent).HasColumnType("numeric(38,18)");
            entity.Property(e => e.FinalBidDepth1Percent).HasColumnType("numeric(38,18)");
            entity.Property(e => e.InitialAskDepth1Percent).HasColumnType("numeric(38,18)");
            entity.Property(e => e.FinalAskDepth1Percent).HasColumnType("numeric(38,18)");
            entity.Property(e => e.BidDrainSpeedPercentPerMinute).HasColumnType("numeric(38,18)");
            entity.Property(e => e.AskDrainSpeedPercentPerMinute).HasColumnType("numeric(38,18)");
            entity.Property(e => e.InitialCostToMoveBid1Percent).HasColumnType("numeric(38,18)");
            entity.Property(e => e.FinalCostToMoveBid1Percent).HasColumnType("numeric(38,18)");
            entity.Property(e => e.InitialCostToMoveAsk1Percent).HasColumnType("numeric(38,18)");
            entity.Property(e => e.FinalCostToMoveAsk1Percent).HasColumnType("numeric(38,18)");
            entity.Property(e => e.CostToMoveBidVelocityPercentPerMinute).HasColumnType("numeric(38,18)");
            entity.Property(e => e.CostToMoveAskVelocityPercentPerMinute).HasColumnType("numeric(38,18)");

            entity.Property(e => e.TriggerReason)
                .IsRequired()
                .HasMaxLength(512);

            entity.Property(e => e.CreatedAtUtc)
                .IsRequired();

            entity.HasIndex(e => new { e.Symbol, e.StartTimeUtc, e.EndTimeUtc });
        });
    }

    private static void ConfigurePumpSignals(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PumpSignal>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Symbol)
                .IsRequired()
                .HasMaxLength(64);

            entity.Property(e => e.RuleName)
                .IsRequired()
                .HasMaxLength(128);

            entity.Property(e => e.Reason)
                .IsRequired()
                .HasMaxLength(1024);

            entity.Property(e => e.Confidence)
                .IsRequired()
                .HasColumnType("numeric(5,2)");

            entity.Property(e => e.DetectedAtUtc)
                .IsRequired();

            entity.Property(e => e.StartTimeUtc)
                .IsRequired();

            entity.Property(e => e.CreatedAtUtc)
                .IsRequired()
                .HasDefaultValueSql("NOW()");

            entity.HasIndex(e => new { e.Symbol, e.DetectedAtUtc });
            entity.HasIndex(e => new { e.Symbol, e.Level, e.DetectedAtUtc });
            entity.HasIndex(e => e.DetectedAtUtc);
        });
    }
}

