using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Portfolio.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ValidateSnapshotProcedureInputs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) => Deploy(migrationBuilder, ValidatingProcedure);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) => Deploy(migrationBuilder, PreviousProcedure);

        // CREATE PROCEDURE must be alone in its batch. EXEC keeps that true in generated SQL scripts too.
        private static void Deploy(MigrationBuilder migrationBuilder, string procedure) =>
            migrationBuilder.Sql($"EXEC(N'{procedure.Replace("'", "''")}');");

        // A copy of db/StoredProcedures/usp_GetPortfolioSnapshot.sql as it was when this migration was written.
        // A later change to the procedure needs a new migration; do not edit this one.
        private const string ValidatingProcedure = """
/*
    dbo.usp_GetPortfolioSnapshot
    The positions and valuation of one account on a business date, in USD.

    Parameters
        @AccountId  The account to report on.
        @AsOfDate   Business date: trades with TradeDate on or before it, and the latest price on or before it.
        @KnownAt    System time (UTC): only trade versions with AsOf on or before it are used.
                    NULL means now. A past value reproduces a report as it looked before a later
                    correction or late-arriving trade.

    Validation
        The procedure can be called on its own, so it checks its inputs first, in this order, and THROWs:
            50001  @AccountId is NULL or blank.
            50002  @AsOfDate is NULL.
            50003  The account does not exist (otherwise it would look like a real, empty account).
            50004  @KnownAt is given and is earlier than the start of @AsOfDate (00:00).
        The API checks the same things before calling. There is deliberately no TRY/CATCH: an unexpected error,
        such as an overflow, reaches the caller with its original number and message.

    Rules
        1. The current version of a trade is the one with the latest AsOf known at @KnownAt.
        2. The current version is chosen BEFORE filtering by trade date, because a correction can change it.
           Filtering first would bring back a superseded version (seed trade TRX-2006).
        3. Quantity = quantity bought - quantity sold. Instruments with a quantity of 0 are left out.
        4. UnitCost = total BUY cost / total BUY quantity (simple weighted average). SELLs do not change it.
        5. Price = the latest price with PriceDate on or before @AsOfDate; PriceDate shows which was used.
        6. MarketValue = Quantity x Price. Cost = Quantity x UnitCost. UnrealisedPnl = MarketValue - Cost.
        7. Without a price, the instrument is still listed, with NULL MarketValue and UnrealisedPnl.
        8. A position with SELLs but no BUYs has no unit cost: UnitCost, Cost and UnrealisedPnl are NULL.

    Steps (CTEs)
        RankedVersions  The account's versions known at @KnownAt, numbered latest first within each trade.
        CurrentTrades   The latest version of each trade, if its trade date is on or before @AsOfDate.
        Positions       Quantity, bought quantity and bought cost per instrument.
        Costed          Unit cost.
        Priced          Instrument details, the latest price, market value and cost.
        Valued          Unrealised P/L, and what each position adds to the totals.

    Result: one result set. INSTRUMENT rows ordered by Symbol, then one ACCOUNT row.
        The ACCOUNT row totals cover priced instruments only; UnpricedPositionCount says how many are
        missing from them. An account with no positions returns just the ACCOUNT row, with totals of 0.

    Assumptions
        - A trade never moves to another account or instrument: ingestion rejects such a correction, which has
          to arrive as a cancellation and a new trade. So only the account's own trade versions are read.
          Data written another way (e.g. a manual fix) that moved a trade would give wrong results.
        - All instruments are priced in USD (no FX conversion).
        - @KnownAt applies to trades only. Prices are not versioned, so the current price history is used.
        - @KnownAt is compared with AsOf (when the upstream system issued the version), not ReceivedAtUtc.

    Precision
        Nothing is rounded for presentation; the API does that. The explicit casts stop SQL Server's
        decimal arithmetic from reducing the result to 6 decimal places. UnitCost keeps 12.

    Indexes (defined in the EF model; given this shape by the SimplifyPortfolioSnapshotProcedure migration)
        IX_TradeVersions_AccountId_ExternalRef_AsOf  (AccountId, ExternalRef, AsOf DESC)
            INCLUDE (InstrumentId, Side, Quantity, Price, TradeDate)
            Step RankedVersions: seeks on the account and returns its versions by ExternalRef, latest first,
            which is the order ROW_NUMBER needs, so there is no sort. It covers the query, so there are no key
            lookups. It also serves the foreign key to Accounts.
        IX_TradeVersions_ExternalRef_AsOf  UNIQUE (ExternalRef, AsOf)
            Not needed by this procedure. It guarantees that a version is stored only once, and serves
            ingestion's lookup of a trade's versions.
        PK_Prices  (InstrumentId, PriceDate), clustered
            Already enough for the latest price: a seek and TOP (1), with Price in the clustered index.
        PK_Instruments
            Already enough for the instrument details.
*/
CREATE OR ALTER PROCEDURE dbo.usp_GetPortfolioSnapshot
    @AccountId nvarchar(20),
    @AsOfDate  date,
    @KnownAt   datetime2(7) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @AccountId IS NULL OR TRIM(@AccountId) = N''
        THROW 50001, 'AccountId is required.', 1;

    IF @AsOfDate IS NULL
        THROW 50002, 'AsOfDate is required.', 1;

    IF NOT EXISTS (SELECT 1 FROM dbo.Accounts WHERE AccountId = @AccountId)
    BEGIN
        DECLARE @Message nvarchar(100) = CONCAT(N'Account ', @AccountId, N' does not exist.');
        THROW 50003, @Message, 1;
    END;

    -- A NULL @KnownAt passes: it only becomes "now" below.
    IF @KnownAt < CAST(@AsOfDate AS datetime2(7))
        THROW 50004, 'KnownAt cannot be earlier than AsOfDate.', 1;

    SET @KnownAt = COALESCE(@KnownAt, SYSUTCDATETIME());

    WITH RankedVersions AS
    (
        -- The account's versions known at @KnownAt. A trade never moves, so these are all of its versions.
        SELECT tv.InstrumentId, tv.Side, tv.Quantity, tv.Price, tv.TradeDate,
               ROW_NUMBER() OVER (PARTITION BY tv.ExternalRef ORDER BY tv.AsOf DESC) AS VersionRank
        FROM dbo.TradeVersions AS tv
        WHERE tv.AccountId = @AccountId
          AND tv.AsOf <= @KnownAt
    ),
    CurrentTrades AS
    (
        -- The latest version first, THEN the trade date: a correction can move a trade to a later date.
        SELECT InstrumentId, Side, Quantity, Price
        FROM RankedVersions
        WHERE VersionRank = 1
          AND TradeDate <= @AsOfDate
    ),
    Positions AS
    (
        SELECT InstrumentId,
               SUM(CASE WHEN Side = 'BUY' THEN Quantity ELSE -Quantity END) AS Quantity,
               SUM(CASE WHEN Side = 'BUY' THEN Quantity ELSE 0 END)         AS BuyQuantity,
               SUM(CASE WHEN Side = 'BUY' THEN Quantity * Price ELSE 0 END) AS BuyCost
        FROM CurrentTrades
        GROUP BY InstrumentId
        HAVING SUM(CASE WHEN Side = 'BUY' THEN Quantity ELSE -Quantity END) <> 0
    ),
    Costed AS
    (
        SELECT InstrumentId,
               CAST(Quantity AS decimal(19,6)) AS Quantity,
               CAST(CAST(BuyCost AS decimal(38,18)) / NULLIF(BuyQuantity, 0) AS decimal(25,12)) AS UnitCost
        FROM Positions
    ),
    Priced AS
    (
        SELECT c.InstrumentId, i.Isin, i.Symbol, c.Quantity, c.UnitCost, p.Price, p.PriceDate,
               CAST(c.Quantity * p.Price AS decimal(28,12))    AS MarketValue,
               CAST(c.Quantity * c.UnitCost AS decimal(28,12)) AS Cost
        FROM Costed AS c
        INNER JOIN dbo.Instruments AS i
            ON i.InstrumentId = c.InstrumentId
        OUTER APPLY
        (
            SELECT TOP (1) pr.Price, pr.PriceDate
            FROM dbo.Prices AS pr
            WHERE pr.InstrumentId = c.InstrumentId
              AND pr.PriceDate <= @AsOfDate
            ORDER BY pr.PriceDate DESC
        ) AS p
    ),
    Valued AS
    (
        -- The InTotal columns are never NULL for a position, so the totals skip what cannot be valued.
        SELECT InstrumentId, Isin, Symbol, Quantity, UnitCost, Price, PriceDate, MarketValue, Cost,
               CAST(MarketValue - Cost AS decimal(28,12))                AS UnrealisedPnl,
               COALESCE(MarketValue, 0)                                  AS MarketValueInTotal,
               CASE WHEN Price IS NULL THEN 0 ELSE COALESCE(Cost, 0) END AS CostInTotal,
               COALESCE(CAST(MarketValue - Cost AS decimal(28,12)), 0)   AS UnrealisedPnlInTotal,
               CASE WHEN Price IS NULL THEN 1 ELSE 0 END                 AS IsUnpriced
        FROM Priced
    )
    SELECT
        CASE WHEN GROUPING(v.InstrumentId) = 1 THEN 'ACCOUNT' ELSE 'INSTRUMENT' END AS RowType,
        @AccountId AS AccountId,
        v.InstrumentId,
        v.Isin,
        v.Symbol,
        CAST(v.Quantity AS decimal(28,6)) AS Quantity,
        v.UnitCost,
        v.Price,
        v.PriceDate,
        CAST(CASE WHEN GROUPING(v.InstrumentId) = 1 THEN SUM(COALESCE(v.MarketValueInTotal, 0))
                  ELSE v.MarketValue END AS decimal(28,12)) AS MarketValue,
        CAST(CASE WHEN GROUPING(v.InstrumentId) = 1 THEN SUM(COALESCE(v.CostInTotal, 0))
                  ELSE v.Cost END AS decimal(28,12)) AS Cost,
        CAST(CASE WHEN GROUPING(v.InstrumentId) = 1 THEN SUM(COALESCE(v.UnrealisedPnlInTotal, 0))
                  ELSE v.UnrealisedPnl END AS decimal(28,12)) AS UnrealisedPnl,
        CASE WHEN GROUPING(v.InstrumentId) = 1 THEN SUM(COALESCE(v.IsUnpriced, 0)) END AS UnpricedPositionCount,
        'USD'     AS Currency,
        @AsOfDate AS AsOfDate,
        @KnownAt  AS KnownAt
    -- SQL Server returns no total row for an empty input, so join from a single row that is always there.
    FROM (VALUES (1)) AS Anchor (Id)
    LEFT JOIN Valued AS v
        ON 1 = 1
    GROUP BY GROUPING SETS
    (
        (v.InstrumentId, v.Isin, v.Symbol, v.Quantity, v.UnitCost, v.Price, v.PriceDate,
         v.MarketValue, v.Cost, v.UnrealisedPnl),
        ()
    )
    -- Drops the anchor's own empty row when the account has no positions.
    HAVING GROUPING(v.InstrumentId) = 1 OR v.InstrumentId IS NOT NULL
    ORDER BY GROUPING(v.InstrumentId), v.Symbol;
END;
""";

        // The procedure as SimplifyPortfolioSnapshotProcedure left it, restored by Down.
        private const string PreviousProcedure = """
/*
    dbo.usp_GetPortfolioSnapshot
    The positions and valuation of one account on a business date, in USD.

    Parameters
        @AccountId  The account to report on.
        @AsOfDate   Business date: trades with TradeDate on or before it, and the latest price on or before it.
        @KnownAt    System time (UTC): only trade versions with AsOf on or before it are used.
                    NULL means now. An earlier value reproduces a report as it looked before a later
                    correction or late-arriving trade.

    Rules
        1. The current version of a trade is the one with the latest AsOf known at @KnownAt.
        2. The current version is chosen BEFORE filtering by trade date, because a correction can change it.
           Filtering first would bring back a superseded version (seed trade TRX-2006).
        3. Quantity = quantity bought - quantity sold. Instruments with a quantity of 0 are left out.
        4. UnitCost = total BUY cost / total BUY quantity (simple weighted average). SELLs do not change it.
        5. Price = the latest price with PriceDate on or before @AsOfDate; PriceDate shows which was used.
        6. MarketValue = Quantity x Price. Cost = Quantity x UnitCost. UnrealisedPnl = MarketValue - Cost.
        7. Without a price, the instrument is still listed, with NULL MarketValue and UnrealisedPnl.
        8. A position with SELLs but no BUYs has no unit cost: UnitCost, Cost and UnrealisedPnl are NULL.

    Steps (CTEs)
        RankedVersions  The account's versions known at @KnownAt, numbered latest first within each trade.
        CurrentTrades   The latest version of each trade, if its trade date is on or before @AsOfDate.
        Positions       Quantity, bought quantity and bought cost per instrument.
        Costed          Unit cost.
        Priced          Instrument details, the latest price, market value and cost.
        Valued          Unrealised P/L, and what each position adds to the totals.

    Result: one result set. INSTRUMENT rows ordered by Symbol, then one ACCOUNT row.
        The ACCOUNT row totals cover priced instruments only; UnpricedPositionCount says how many are
        missing from them. An account with no positions returns just the ACCOUNT row, with totals of 0.

    Assumptions
        - A trade never moves to another account or instrument: ingestion rejects such a correction, which has
          to arrive as a cancellation and a new trade. So only the account's own trade versions are read.
          Data written another way (e.g. a manual fix) that moved a trade would give wrong results.
        - All instruments are priced in USD (no FX conversion).
        - @KnownAt applies to trades only. Prices are not versioned, so the current price history is used.
        - @KnownAt is compared with AsOf (when the upstream system issued the version), not ReceivedAtUtc.

    Precision
        Nothing is rounded for presentation; the API does that. The explicit casts stop SQL Server's
        decimal arithmetic from reducing the result to 6 decimal places. UnitCost keeps 12.

    Indexes (defined in the EF model; given this shape by the SimplifyPortfolioSnapshotProcedure migration)
        IX_TradeVersions_AccountId_ExternalRef_AsOf  (AccountId, ExternalRef, AsOf DESC)
            INCLUDE (InstrumentId, Side, Quantity, Price, TradeDate)
            Step RankedVersions: seeks on the account and returns its versions by ExternalRef, latest first,
            which is the order ROW_NUMBER needs, so there is no sort. It covers the query, so there are no key
            lookups. It also serves the foreign key to Accounts.
        IX_TradeVersions_ExternalRef_AsOf  UNIQUE (ExternalRef, AsOf)
            Not needed by this procedure. It guarantees that a version is stored only once, and serves
            ingestion's lookup of a trade's versions.
        PK_Prices  (InstrumentId, PriceDate), clustered
            Already enough for the latest price: a seek and TOP (1), with Price in the clustered index.
        PK_Instruments
            Already enough for the instrument details.
*/
CREATE OR ALTER PROCEDURE dbo.usp_GetPortfolioSnapshot
    @AccountId nvarchar(20),
    @AsOfDate  date,
    @KnownAt   datetime2(7) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SET @KnownAt = COALESCE(@KnownAt, SYSUTCDATETIME());

    WITH RankedVersions AS
    (
        -- The account's versions known at @KnownAt. A trade never moves, so these are all of its versions.
        SELECT tv.InstrumentId, tv.Side, tv.Quantity, tv.Price, tv.TradeDate,
               ROW_NUMBER() OVER (PARTITION BY tv.ExternalRef ORDER BY tv.AsOf DESC) AS VersionRank
        FROM dbo.TradeVersions AS tv
        WHERE tv.AccountId = @AccountId
          AND tv.AsOf <= @KnownAt
    ),
    CurrentTrades AS
    (
        -- The latest version first, THEN the trade date: a correction can move a trade to a later date.
        SELECT InstrumentId, Side, Quantity, Price
        FROM RankedVersions
        WHERE VersionRank = 1
          AND TradeDate <= @AsOfDate
    ),
    Positions AS
    (
        SELECT InstrumentId,
               SUM(CASE WHEN Side = 'BUY' THEN Quantity ELSE -Quantity END) AS Quantity,
               SUM(CASE WHEN Side = 'BUY' THEN Quantity ELSE 0 END)         AS BuyQuantity,
               SUM(CASE WHEN Side = 'BUY' THEN Quantity * Price ELSE 0 END) AS BuyCost
        FROM CurrentTrades
        GROUP BY InstrumentId
        HAVING SUM(CASE WHEN Side = 'BUY' THEN Quantity ELSE -Quantity END) <> 0
    ),
    Costed AS
    (
        SELECT InstrumentId,
               CAST(Quantity AS decimal(19,6)) AS Quantity,
               CAST(CAST(BuyCost AS decimal(38,18)) / NULLIF(BuyQuantity, 0) AS decimal(25,12)) AS UnitCost
        FROM Positions
    ),
    Priced AS
    (
        SELECT c.InstrumentId, i.Isin, i.Symbol, c.Quantity, c.UnitCost, p.Price, p.PriceDate,
               CAST(c.Quantity * p.Price AS decimal(28,12))    AS MarketValue,
               CAST(c.Quantity * c.UnitCost AS decimal(28,12)) AS Cost
        FROM Costed AS c
        INNER JOIN dbo.Instruments AS i
            ON i.InstrumentId = c.InstrumentId
        OUTER APPLY
        (
            SELECT TOP (1) pr.Price, pr.PriceDate
            FROM dbo.Prices AS pr
            WHERE pr.InstrumentId = c.InstrumentId
              AND pr.PriceDate <= @AsOfDate
            ORDER BY pr.PriceDate DESC
        ) AS p
    ),
    Valued AS
    (
        -- The InTotal columns are never NULL for a position, so the totals skip what cannot be valued.
        SELECT InstrumentId, Isin, Symbol, Quantity, UnitCost, Price, PriceDate, MarketValue, Cost,
               CAST(MarketValue - Cost AS decimal(28,12))                AS UnrealisedPnl,
               COALESCE(MarketValue, 0)                                  AS MarketValueInTotal,
               CASE WHEN Price IS NULL THEN 0 ELSE COALESCE(Cost, 0) END AS CostInTotal,
               COALESCE(CAST(MarketValue - Cost AS decimal(28,12)), 0)   AS UnrealisedPnlInTotal,
               CASE WHEN Price IS NULL THEN 1 ELSE 0 END                 AS IsUnpriced
        FROM Priced
    )
    SELECT
        CASE WHEN GROUPING(v.InstrumentId) = 1 THEN 'ACCOUNT' ELSE 'INSTRUMENT' END AS RowType,
        @AccountId AS AccountId,
        v.InstrumentId,
        v.Isin,
        v.Symbol,
        CAST(v.Quantity AS decimal(28,6)) AS Quantity,
        v.UnitCost,
        v.Price,
        v.PriceDate,
        CAST(CASE WHEN GROUPING(v.InstrumentId) = 1 THEN SUM(COALESCE(v.MarketValueInTotal, 0))
                  ELSE v.MarketValue END AS decimal(28,12)) AS MarketValue,
        CAST(CASE WHEN GROUPING(v.InstrumentId) = 1 THEN SUM(COALESCE(v.CostInTotal, 0))
                  ELSE v.Cost END AS decimal(28,12)) AS Cost,
        CAST(CASE WHEN GROUPING(v.InstrumentId) = 1 THEN SUM(COALESCE(v.UnrealisedPnlInTotal, 0))
                  ELSE v.UnrealisedPnl END AS decimal(28,12)) AS UnrealisedPnl,
        CASE WHEN GROUPING(v.InstrumentId) = 1 THEN SUM(COALESCE(v.IsUnpriced, 0)) END AS UnpricedPositionCount,
        'USD'     AS Currency,
        @AsOfDate AS AsOfDate,
        @KnownAt  AS KnownAt
    -- SQL Server returns no total row for an empty input, so join from a single row that is always there.
    FROM (VALUES (1)) AS Anchor (Id)
    LEFT JOIN Valued AS v
        ON 1 = 1
    GROUP BY GROUPING SETS
    (
        (v.InstrumentId, v.Isin, v.Symbol, v.Quantity, v.UnitCost, v.Price, v.PriceDate,
         v.MarketValue, v.Cost, v.UnrealisedPnl),
        ()
    )
    -- Drops the anchor's own empty row when the account has no positions.
    HAVING GROUPING(v.InstrumentId) = 1 OR v.InstrumentId IS NOT NULL
    ORDER BY GROUPING(v.InstrumentId), v.Symbol;
END;
""";
    }
}
