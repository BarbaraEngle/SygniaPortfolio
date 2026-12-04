# Glossary

Trading terms used in the assignment, in plain language, with two worked examples at the end.

## Trades and instruments

| Term | Meaning | In the assignment |
|---|---|---|
| Trade | One instruction to buy or sell a quantity of a security at a price. | Each trade submission to the API. |
| Security | Any tradeable investment, e.g. a share, bond or fund unit. Not IT security. | Same thing as "instrument". |
| Instrument | The thing being traded; another word for security. | `instrument` field; an Instruments reference table. |
| Share (equity) | A piece of ownership in a company. | AAPL (Apple) in the example. |
| ISIN | International Securities Identification Number: a 12-character ID that uniquely identifies a security worldwide. | `isin`, e.g. US0378331005 = Apple. A natural key. |
| Symbol / ticker | Short trading name for a security. Not guaranteed unique across markets. | `symbol`, e.g. AAPL. |
| Side | Direction of the trade: BUY adds to holdings, SELL reduces them. | `side`. |
| Quantity | Number of units (shares) traded. | `quantity`. |
| Price | Price per unit at which the trade happened. | `price` on the trade. |
| Trade date | The day the trade happened. | `trade_date`. |
| Account | The investor account that owns the holdings. | `account_id`. |
| Reference data | Relatively static data that other records point to, such as accounts, instruments and prices. It is owned and maintained elsewhere; this service only reads it. | Accounts, Instruments, Prices. Unknown account/ISIN is rejected (422). |
| Administration system | The upstream system of record that processes and sends trades. | Source of the trade messages. |
| External reference | The administration system's own ID for a trade. | `external_ref`; used to detect re-sends and corrections. |

## Versions, re-sends and corrections

| Term | Meaning | In the assignment |
|---|---|---|
| As-of | When the administration system issued this version of a record; a version timestamp. | `as_of`. |
| Re-send / duplicate | The same trade sent again with the same or an earlier as-of. Must not be applied twice. | Ignore it, but log it. |
| Correction | The same trade sent with a later as-of and changed details (e.g. quantity). Replaces the earlier version. | Update results; keep the old version. |
| Idempotency | Processing the same message more than once has the same effect as processing it once. | Core requirement for re-sends. |
| Audit trail | A permanent record of every version received and what was done with it. | Keep all trade events, not just the latest. |
| Effective-dated / latest version | Picking the version of a record that was current at a given point in time. | Task 2 SQL "as-of cutoffs". |
| Stale / ignored message | A message with an earlier as-of than the latest version already held. It is out of date, so it is not applied. | Outcome `Ignored`; 200 OK. |
| Conflict | The same ExternalRef and as-of as a version already held, but with different contents. The upstream system has contradicted itself, so it can't be decided automatically. | Outcome `Conflict`; 409; needs a person to investigate. |
| Payload hash | A fingerprint (SHA-256) of a trade's normalised business fields. Identical trades produce the same hash, so it tells a true re-send apart from a conflict. | `PayloadHash` column on TradeVersions. |
| Known-at cutoff | The point in system time that a report is produced "as known at". Only versions issued by then are used, so a past report can be reproduced exactly, before later corrections. | `@KnownAt` parameter (compared with AsOf). |
| Late-arriving trade | A trade that is received after other trades with later trade dates, e.g. traded on 3 March but only sent on 5 March. It changes past reports for its trade date. | TRX-2005 in the seed data. |

## Portfolio and valuation

| Term | Meaning | In the assignment |
|---|---|---|
| Portfolio | Everything an account holds. | Per `account_id`. |
| Position / holding | The quantity of one instrument an account holds: total bought minus total sold. | One row per instrument in the snapshot. |
| Snapshot | A picture of a portfolio on a given date: positions and their values. | Snapshot endpoint for an account and date. |
| Valuation | Working out what holdings are worth. | Quantity x price. |
| Market price | The price of a security on a given day, from a price feed rather than from a trade. | Prices reference data, e.g. AAPL = 186.00 on 2025-03-01. |
| Market value | Quantity held x market price for the day. | 120 x 186.00 = $22,320.00. |
| Cost / cost basis | What was paid to acquire the holdings. | 120 x 185.40 = $22,248.00. |
| Average cost (unit cost) | Total cost / quantity held; the simplified cost basis the brief suggests. | 185.40 per share in the example. |
| P/L (profit and loss) | How much money was made (profit, positive) or lost (loss, negative). Also written PnL or P&L. | `unrealised_pnl` in the snapshot. |
| Unrealised P/L | Profit or loss on holdings not yet sold: market value minus cost. | +$72.00 in the example; Task 2. |
| Realised P/L | Profit or loss locked in when holdings are sold. | Not required, but SELLs raise it. |

## Currency and cash

| Term | Meaning | In the assignment |
|---|---|---|
| Base currency | The currency everything is reported in. | Fixed to USD. |
| FX rate | Exchange rate between two currencies. | Optional. |
| Currency pair | The two currencies an FX rate converts between, e.g. USD-ZAR 18.72 means $1 = R18.72. | One pair is enough if used. |
| Cash | Money held in the account (not invested). | Optional. |
| Fee | A charge that reduces cash, e.g. a brokerage fee. | Optional cash type. |
| Cash adjustment | A manual correction to the cash balance. | Optional cash type. |

## Worked examples

**Valuation** (the brief's trade): BUY 120 AAPL @ 185.40; market price on 2025-03-01 is 186.00.
| | Calculation | Result |
|---|---|---|
| Market value | 120 x 186.00 | 22,320.00 |
| Cost | 120 x 185.40 | 22,248.00 |
| Unrealised P/L | 22,320.00 - 22,248.00 | +72.00 |

A correction to 100 shares gives market value 18,600.00 and P/L +60.00. A re-send changes nothing.

**Cost basis methods**: BUY 100 @ 10, BUY 100 @ 20, then SELL 50 @ 25.
| Method | Unit cost of the 150 left | Realised P/L on the 50 sold |
|---|---|---|
| Average cost (used here) | 3,000 / 200 = 15.00 | 50 x (25 - 15) = 500 |
| FIFO (oldest sold first) | (50 x 10 + 100 x 20) / 150 = 16.67 | 50 x (25 - 10) = 750 |

With average cost, BUYs change the average and SELLs reduce the quantity but not the average.

