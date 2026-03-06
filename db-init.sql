CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;

CREATE TABLE "Candles" (
    "Id" uuid NOT NULL,
    "Symbol" character varying(64) NOT NULL,
    "Interval" character varying(16) NOT NULL,
    "OpenTime" timestamp with time zone NOT NULL,
    "CloseTime" timestamp with time zone NOT NULL,
    "Open" numeric(38,18) NOT NULL,
    "High" numeric(38,18) NOT NULL,
    "Low" numeric(38,18) NOT NULL,
    "Close" numeric(38,18) NOT NULL,
    "Volume" numeric(38,18) NOT NULL,
    "Turnover" numeric(38,18) NOT NULL,
    "CreatedAtUtc" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_Candles" PRIMARY KEY ("Id")
);

CREATE TABLE "OrderBookSnapshots" (
    "Id" uuid NOT NULL,
    "Symbol" character varying(64) NOT NULL,
    "CapturedAt" timestamp with time zone NOT NULL,
    "BestBidPrice" numeric(38,18) NOT NULL,
    "BestBidQuantity" numeric(38,18) NOT NULL,
    "BestAskPrice" numeric(38,18) NOT NULL,
    "BestAskQuantity" numeric(38,18) NOT NULL,
    "BidAskSpread" numeric(38,18) NOT NULL,
    "BidVolumeUsd" numeric(38,18) NOT NULL,
    "AskVolumeUsd" numeric(38,18) NOT NULL,
    "Imbalance" numeric(38,18) NOT NULL,
    "CreatedAtUtc" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_OrderBookSnapshots" PRIMARY KEY ("Id")
);

CREATE TABLE "VolumeAnomalies" (
    "Id" uuid NOT NULL,
    "CandleId" uuid NOT NULL,
    "Symbol" character varying(64) NOT NULL,
    "Interval" character varying(16) NOT NULL,
    "OpenTime" timestamp with time zone NOT NULL,
    "Volume" numeric(38,18) NOT NULL,
    "ZScore" numeric(38,18) NOT NULL,
    "RollingAverage" numeric(38,18) NOT NULL,
    "RollingStandardDeviation" numeric(38,18) NOT NULL,
    "TriggerReason" character varying(256) NOT NULL,
    "DetectedAtUtc" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_VolumeAnomalies" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_VolumeAnomalies_Candles_CandleId" FOREIGN KEY ("CandleId") REFERENCES "Candles" ("Id") ON DELETE CASCADE
);

CREATE UNIQUE INDEX "IX_Candles_Symbol_Interval_OpenTime" ON "Candles" ("Symbol", "Interval", "OpenTime");

CREATE UNIQUE INDEX "IX_OrderBookSnapshots_Symbol_CapturedAt" ON "OrderBookSnapshots" ("Symbol", "CapturedAt");

CREATE INDEX "IX_VolumeAnomalies_CandleId" ON "VolumeAnomalies" ("CandleId");

CREATE INDEX "IX_VolumeAnomalies_Symbol_Interval_OpenTime" ON "VolumeAnomalies" ("Symbol", "Interval", "OpenTime");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20251111191831_InitialCreate', '8.0.4');

COMMIT;

