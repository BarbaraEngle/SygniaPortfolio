# Seed data and expected results

Purpose: reference data the brief asks for, plus a trade history that exercises corrections, late-arriving trades and as-of cutoffs.
The expected numbers below are worked out by hand. They are the check for the Task 2 SQL and the assertions for the tests.

All internal values are full precision; numbers shown to 2 decimals are what the API would return.

## Reference data

**Accounts**
| AccountId | Name | BaseCurrency | Purpose |
|---|---|---|---|
| ACC-001 | Demo Investor | USD | Empty. Used for the live demo (.http) and the end-to-end test |
| ACC-002 | Seeded Investor | USD | Pre-loaded trade history for Task 2 |

**Instruments**
| InstrumentId | ISIN | Symbol | Currency |
|---|---|---|---|
| 1 | US0378331005 | AAPL | USD |
| 2 | US5949181045 | MSFT | USD |

**Prices** (gaps are deliberate, to test "price on or before the date")
| Date | AAPL | MSFT |
|---|---|---|
| 2025-03-01 | 186.00 | 400.00 |
| 2025-03-02 | – | – |
| 2025-03-03 | 190.00 | – |
| 2025-03-04 | – | 410.00 |
| 2025-03-05 | 188.00 | – |

## ACC-002 trade versions

| ExternalRef | Version | Side | Instrument | Qty | Price | TradeDate | AsOf (UTC) | Note |
|---|---|---|---|---|---|---|---|---|
| TRX-2001 | v1 | BUY | AAPL | 100 | 180.00 | 2025-03-01 | 2025-03-01 09:00 | |
| TRX-2002 | v1 | BUY | AAPL | 50 | 190.00 | 2025-03-03 | 2025-03-03 09:00 | Original |
| TRX-2002 | v2 | BUY | AAPL | **60** | 190.00 | 2025-03-03 | 2025-03-04 12:00 | **Correction**: quantity 50 to 60 |
| TRX-2003 | v1 | BUY | MSFT | 20 | 395.00 | 2025-03-02 | 2025-03-02 10:00 | |
| TRX-2004 | v1 | SELL | AAPL | 30 | 192.00 | 2025-03-04 | 2025-03-04 10:00 | SELL after all buys |
| TRX-2005 | v1 | BUY | MSFT | 10 | 405.00 | 2025-03-03 | **2025-03-05 08:00** | **Late-arriving**: traded 3 March, only received 5 March |
| TRX-2006 | v1 | BUY | AAPL | 40 | 185.00 | 2025-03-02 | 2025-03-02 12:00 | Original |
| TRX-2006 | v2 | BUY | AAPL | 40 | 185.00 | **2025-03-06** | 2025-03-04 15:00 | **Correction of trade date**: 2 March to 6 March (after every snapshot date) |

ReceivedAtUtc = AsOf + 1 minute. TradeVersionIds: 1–6 as originally seeded; TRX-2006 v1 = 7, v2 = 8. PayloadHash must be computed with the same normalisation function as ingestion.

## Expected results (ACC-002)

### A. @AsOfDate = 2025-03-05, @KnownAt = now: everything known
| Instrument | Qty | Unit cost | Price used | Market value | Cost | Unrealised P/L |
|---|---|---|---|---|---|---|
| AAPL | 130 | 183.75 | 188.00 (03-05) | 24,440.00 | 23,887.50 | 552.50 |
| MSFT | 30 | 398.33 | 410.00 (03-04) | 12,300.00 | 11,950.00 | 350.00 |
| **Total** | | | | **36,740.00** | | **902.50** |

AAPL: buys 100 x 180 + 60 x 190 (v2) = 29,400 / 160 = 183.75; sell 30 leaves 130 at 183.75.
MSFT: 20 x 395 + 10 x 405 = 11,950 / 30 = 398.333333.
TRX-2006: the latest version (v2) has trade date 6 March, so it is excluded.

### B. @AsOfDate = 2025-03-03, @KnownAt = now: 3 March as we know it today
| Instrument | Qty | Unit cost | Price used | Market value | Cost | Unrealised P/L |
|---|---|---|---|---|---|---|
| AAPL | 160 | 183.75 | 190.00 (03-03) | 30,400.00 | 29,400.00 | 1,000.00 |
| MSFT | 30 | 398.33 | 400.00 (03-01) | 12,000.00 | 11,950.00 | 50.00 |
| **Total** | | | | **42,400.00** | | **1,050.00** |

The SELL (traded 03-04) is excluded. The correction (v2) and the late MSFT trade are included. TRX-2006 is excluded (latest version: trade date 6 March).

### C. @AsOfDate = 2025-03-03, @KnownAt = 2025-03-03 23:59:59: 3 March as it was reported on 3 March
| Instrument | Qty | Unit cost | Price used | Market value | Cost | Unrealised P/L |
|---|---|---|---|---|---|---|
| AAPL | 190 | 183.68 | 190.00 (03-03) | 36,100.00 | 34,900.00 | 1,200.00 |
| MSFT | 20 | 395.00 | 400.00 (03-01) | 8,000.00 | 7,900.00 | 100.00 |
| **Total** | | | | **44,100.00** | | **1,300.00** |

AAPL: 100 x 180 + 50 x 190 (TRX-2002 v1) + 40 x 185 (TRX-2006 v1, trade date 2 March) = 34,900 / 190 = 183.684211.
TRX-2002 uses v1 (50); the correction wasn't known yet. TRX-2005 is excluded (not received yet). TRX-2006's trade-date correction wasn't known yet, so v1 (2 March) counts.
B vs C shows a correction, a late trade and a trade-date correction all changing a past report.

### Filter-order check (must NOT happen)
If the procedure filtered by trade date *before* picking the latest version, TRX-2006 v1 (2 March) would wrongly appear in A and B, giving AAPL **170** instead of 130 in A and **200** instead of 160 in B.

## ACC-001 demo / end-to-end test (via the API, not seeded)
1. POST TRX-1001 BUY 120 AAPL @ 185.40, trade 2025-03-01, as_of 2025-03-01T10:15:00Z: **201 Accepted**
2. Same message again: **200 Duplicate**, nothing changes
3. TRX-1001 qty **100**, as_of 2025-03-01T14:00:00Z: **200 Correction**
4. Snapshot ACC-001, 2025-03-01: 100 AAPL, unit cost 185.40, price 186.00, market value **18,600.00**, cost 18,540.00, unrealised **60.00**

## Decisions (2026-12-03)
- [x] **Seeding**: EF Core migration using `HasData`, so `dotnet ef database update` creates the schema and the seed data in one step.
- [x] **Unit cost**: simple weighted average of all BUYs up to the date (total BUY cost / total BUY quantity). SELLs reduce quantity but do not change unit cost. Set-based and easy to verify. Differs from a running average only when BUYs follow SELLs; the seed data gives the same answer under both.
- [x] **Missing price** (no price on or before the date): the instrument is still shown with quantity, unit cost and cost, but **market value and unrealised P/L are null**. The account total covers priced instruments only, and the response flags that some positions are unpriced. A holding is never silently dropped.
- Seeded trade versions are loaded directly, not through ingestion, so they have no IngestionLog rows.
