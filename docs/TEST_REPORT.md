# Phase 5 Test Report

Report date: 2026-12-12

This report records only actions that were actually run. It does not claim
that blocked database tests passed.

## Environment

| Item | Result |
|---|---|
| Branch | `cleanup/phase-5-final` |
| .NET SDK | `10.0.404` |
| Build | `dotnet build --no-restore` succeeded with 0 warnings and 0 errors |
| CSS build | `npm run css:build` succeeded |
| Real database used for read-only inspection | `kitchen_management` |
| Test databases | Not created |
| Clean clone | `npm install`, `npm run css:build`, and `dotnet build` succeeded |

## Read-only database inspection

The real database was queried with SELECT-only statements as the configured
application user. No real database write or DDL statement was executed.

| Finding | Result |
|---|---|
| Placeholder-hash users | `admin` and `manager` |
| Test users | `staff1`, `manager2`, `testx` |
| Test orders | IDs 3, 4, 5 |
| Test purchases | IDs 3, 5 |
| Demo supplier | ID 4 |
| Test customers | None found |
| Test ingredients | None found |
| CSV injection ledger rows | IDs 62, 63 |
| Purchase 1 mismatch | Stored 5400.00; lines 18500.00 |
| Stock mismatches before test cleanup | 13 of 13 ingredients |
| Stock mismatches after excluding test references | 13 of 13 ingredients |

## Part 1 regression test

The provided dedicated MySQL administrator account returned
`Access denied for user 'kms_test_admin'@'localhost' (using password: YES)`.
The account password could not be corrected by the user. Therefore no test
database was created and no HTTP/browser regression tests were run.

| Test area | Expected | Actual | Result |
|---|---|---|---|
| Authentication | Login, failure, lockout, logout, redirects, role gates | Not run; test database unavailable | Not tested |
| Users | CRUD, deactivation, last-admin protection, duplicate checks | Not run; test database unavailable | Not tested |
| Catalogue CRUD | Create/edit/delete/search/filter/pagination/validation | Not run; test database unavailable | Not tested |
| Inventory | Stock In/Out/Adjust, history, low stock, consistency | Not run; test database unavailable | Not tested |
| Recipes | Create/edit/delete/deactivate and cost checks | Not run; test database unavailable | Not tested |
| Purchases | Totals, receive exactly once, concurrency, rollback | Not run; test database unavailable | Not tested |
| Orders | Totals, state transitions, concurrency, cancellation, stock restore | Not run; test database unavailable | Not tested |
| Dashboard/reports | Manual totals and role visibility | Not run; test database unavailable | Not tested |
| Cross-checks | Ledger, stock, impossible states, references | Not run; test database unavailable | Not tested |
| UI | Role GET sweep, console, 375/768/1280 px | Not run; test database unavailable | Not tested |

## Cleanup script

`Database/08_CleanupData.sql` was written and reviewed. It was not executed
against a test database because the dedicated MySQL account could not
authenticate. Its fresh-copy test, second-run idempotence test, and app
re-check remain unverified.

## Known limitations

- No test database was left behind.
- No real database write or DDL statement was executed.
- No login/password reset was performed.
- No HTTP/browser tests were run.
- Cleanup script execution and second-run behavior are unverified.
