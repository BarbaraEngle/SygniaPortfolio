# Seed data and expected results

Reference data, plus a trade history that exercises corrections, a late-arriving trade and as-of cutoffs. Loaded by the EF migrations (`HasData`).
The expected results were worked out by hand before the SQL was written; they check the procedure, the API and the test. Values to 2 decimals are what the API returns.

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

TradeVersionIds 1–8 in table order. ReceivedAtUtc = AsOf + 1 minute. PayloadHash uses the same function as ingestion. Seeded versions bypass ingestion, so they have no IngestionLog rows.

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

## ACC-001: demo and end-to-end test (through the API, not seeded)
1. POST TRX-1001 BUY 120 AAPL @ 185.40, trade 2025-03-01, as_of 2025-03-01T10:15:00Z: **201 Accepted**
2. Same message again: **200 Duplicate**, nothing changes
3. TRX-1001 qty **100**, as_of 2025-03-01T14:00:00Z: **200 Correction**
4. Snapshot ACC-001, 2025-03-01: 100 AAPL, unit cost 185.40, price 186.00, market value **18,600.00**, cost 18,540.00, unrealised **60.00**
5. Same snapshot known at 2025-03-01T12:00:00Z (before the correction): 120 AAPL, market value **22,320.00**, cost 22,248.00, unrealised **72.00**

Rules used (unit cost, missing prices, filter order): [SOLUTION.md](../SOLUTION.md) §6.
