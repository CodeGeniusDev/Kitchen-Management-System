# Phase 5 Test Report

Report date: 2026-12-12

This report records only actions that were actually run. No real database
write or DDL statement was executed.

## Environment

| Item | Result |
|---|---|
| Branch | `cleanup/phase-5-final` |
| .NET SDK | `10.0.404` |
| Build | `dotnet build --no-restore`: 0 warnings, 0 errors |
| CSS build | `npm run css:build`: succeeded |
| Real database | `kitchen_management`, SELECT-only inspection and `mysqldump` |
| Test databases | `kitchen_management_test`, `kitchen_management_cleanup` |
| Test database status | Both left intact; neither was dropped |
| Clean clone | `npm install`, `npm run css:build`, `dotnet build`: succeeded |

The dedicated MySQL account was absent on the server. It was created on
`localhost` with the supplied password and only the requested test-database
privileges plus SELECT/SHOW VIEW/LOCK TABLES on the real database. The app
account was granted the same application privileges on both test databases.
Passwords are intentionally omitted from this report.

## Real database findings

The real database was inspected with SELECT-only statements. The following
findings were present at inspection time:

| Finding | Before |
|---|---|
| Placeholder-hash users | `admin`, `manager` |
| Test users | `staff1`, `manager2`, `testx` |
| Test orders | IDs 3, 4, 5 |
| Test purchases | IDs 3, 5 |
| Demo supplier | ID 4 |
| Test customers | None found |
| Test ingredients | None found |
| CSV-INJ-TEST ledger rows | IDs 62, 63 |
| Missing-reference test movements | IDs 7, 9, 10 |
| Purchase 1 mismatch | 5400.00 stored; 18500.00 line sum |
| Stock mismatches | 13/13 ingredients |
| Stock mismatches after test-reference exclusion | 13/13 ingredients |

## Part 1 — test database regression

The full HTTP/browser regression was run against
`kitchen_management_test`. Database assertions used SELECTs through the
dedicated MySQL account.

| Step | Expected | Actual | Result |
|---|---|---|---|
| Admin login success | Redirect to `/` | 302 `/` | Pass |
| Manager login success | Redirect to `/` | 302 `/` | Pass |
| Staff login success | Redirect to `/` | 302 `/` | Pass |
| Invalid login | Generic message | `Invalid email or password.` | Pass |
| Lockout after 5 failures | Valid credentials remain blocked | 5 failures then valid login returned generic failure | Pass |
| Logout with stale token | Logout succeeds | 302 `/Account/Login`; protected page redirected | Pass |
| Anonymous protected route | Login redirect | 302 `/Account/Login?ReturnUrl=%2FUsers` | Pass |
| Staff write/report access | Access denied | Stock In and Orders report redirected to AccessDenied | Pass |
| Manager User Management | Access denied | Redirected to AccessDenied | Pass |
| Staff order create | Allowed | 200 on `/Orders/Create` | Pass |
| User create | Row created with supplied role/status | ID 7 created as Staff, active | Pass |
| User edit | Fields and role updated | Username/email/role updated | Pass |
| Invalid user edit | Validation, no write | 200 with validation; row unchanged | Pass |
| User deactivate/reactivate | IsActive toggles | 0 then 1 | Pass |
| Duplicate username/email | Rejected | Both duplicate attempts returned validation error | Pass |
| Self-deactivation | Blocked | Admin remained active | Pass |
| Last-admin protection | Cannot remove only real Admin | Abdullah remained Admin/active | Pass |
| Profile password change | Hash changes; new password signs in | Staff password changed; new login 302 `/` | Pass |
| Category create/edit invalid | Validation, no write | 200 with required-name validation | Pass |
| Category create/edit valid | Row updated | Created ID 9; edited name saved | Pass |
| Category delete used | Blocked | Category remained | Pass |
| Category delete unused | Deleted | Remaining count 0 | Pass |
| Ingredient create/edit invalid | Validation, no write | 200 with validation | Pass |
| Ingredient create/edit valid | Row updated | Created ID 18; cost/reorder updated | Pass |
| Ingredient delete used | Blocked | Ingredient 1 remained | Pass |
| Ingredient delete unused | Deleted | Remaining count 0 | Pass |
| Supplier create/edit invalid | Validation, no write | 200 with validation | Pass |
| Supplier create/edit valid | Row updated | Created ID 5; edited values saved | Pass |
| Supplier delete used | Blocked | Supplier 1 remained | Pass |
| Supplier delete unused | Deleted | Remaining count 0 | Pass |
| Customer create/edit invalid | Validation, no write | 200 with validation | Pass |
| Customer create/edit valid | Row updated | Created ID 5; edited values saved | Pass |
| Customer delete used | Blocked | Customer 1 remained | Pass |
| Customer delete unused | Deleted | Remaining count 0 | Pass |
| Catalogue search/filter/pagination | GETs succeed | 8 tested GETs returned 200 | Pass |
| Stock In | Stock and ledger change | 24.80 -> 26.05; transaction count 11 -> 12 | Pass |
| Stock Out | Stock and ledger change | 26.05 -> 25.80 | Pass |
| Adjust | Absolute count applied | 25.80 -> 26.30 | Pass |
| Stock Out above available | Rejected, no change | `Insufficient stock`; 26.30 unchanged | Pass |
| Zero/negative Stock Out | Rejected | 200 validation for 0 and -1 | Pass |
| History and reference | Movement visible | `/Inventory/History` 200 and `PHASE5-IN` present | Pass |
| Purchase invalid create/edit | Validation, no write | 200 validation on both | Pass |
| Purchase server total | Header equals lines | 2 x 10.5 => 21.00; edit 3 x 10.5 => 31.50 | Pass |
| Purchase double receive | Stock/ledger once | Received; stock 26.30 -> 29.30; one `PO-8` row | Pass |
| Purchase second receive | No second stock movement | Status Received; transaction count remained 1 | Pass |
| Purchase concurrent receive | Exactly one movement | Both requests 302; status Received; one `PO-10` row | Pass |
| Purchase atomicity failure | Purchase stays Ordered; no stock/ledger | 500 from denied ledger INSERT; Ordered; stock unchanged; 0 `PO-11` rows | Pass |
| Purchase cancel/delete | Cancelled purchase deletable; received blocked | Cancelled row deleted; received row remained | Pass |
| Staff purchase create | Access denied | 302 to AccessDenied | Pass |
| Recipe invalid create/edit | Validation, no write | 200 validation | Pass |
| Recipe create cost | Manual cost matches | 0.5 x 120 + 0.25 x 80 = 80.00; 2 lines | Pass |
| Duplicate ingredient line | Rejected | 200 with duplicate error | Pass |
| Zero ingredient quantity | Rejected | 200 validation | Pass |
| Recipe edit | Values/line count updated | Name/price updated; 1 line remained | Pass |
| Recipe deactivate/reactivate | IsActive toggles | 0 then 1 | Pass |
| Recipe delete used | Blocked | Recipe 1 remained | Pass |
| Recipe delete unused | Deleted | Remaining count 0 | Pass |
| Order invalid create/edit | Validation, no write | 200 validation | Pass |
| Customer and walk-in order | Both created; server total | Customer ID 1 and NULL customer; 350.00 each | Pass |
| Order price snapshot | UnitPrice server-side | 350.00 | Pass |
| Order edit while Pending | Server total updated | 350.00 -> 700.00 | Pass |
| Pending -> Preparing | Stock deducted once | 30.30 -> 29.90; 6 ledger rows for recipe ingredients | Pass |
| Preparing -> Completed | No second deduction | Stock unchanged | Pass |
| Cancel Pending | No stock change | Status Cancelled; stock unchanged | Pass |
| Cancel Preparing | Stock restored once | 29.70 -> 29.90; 6 `ORD-...:REV` rows | Pass |
| Second cancel | Rejected | Status remained Cancelled | Pass |
| Insufficient stock | Rejected with short ingredients; no change | Pending; 29.90 unchanged; short-stock text present | Pass |
| Concurrent Preparing | Exactly one deduction | Both 302; status Preparing; 6 ledger rows | Pass |
| Cancel Completed | Blocked | Status remained Completed | Pass |
| Order delete rules | Pending/cancelled deletable; completed blocked | Pending/cancelled deleted; completed remained | Pass |
| Staff order create/forward | Allowed | Created Pending; moved to Preparing | Pass |
| Staff cancel/edit/delete | Blocked | Cancel remained Preparing; edit/delete redirects denied | Pass |
| Dashboard manual totals | Match SQL | Revenue 700.00; pipeline 4 / 351050.00; ingredients 13; low stock 0 | Pass |
| Dashboard chart | Matches completed-day SQL | December 12: 700.00 | Pass |
| Inventory report | Matches Inventory module | Stock value 68245.00; 13 rows | Pass |
| Purchases report | Matches line-based SQL | 5 current-month rows; received 1519.00; ordered 8.00 | Pass |
| Orders report | Matches dashboard | Completed 700.00; pipeline 351050.00 | Pass |
| Print view | Returns usable report | `/Reports/Inventory?print=true` 200 | Pass |
| Staff report visibility | Inventory only | `/Reports` showed Inventory; Orders/Purchases redirected denied | Pass |
| Staff dashboard money | No money figures | Dashboard contained no `Rs ` text | Pass |
| Cross-check stock delta | Test movements reconcile baseline | No mismatching ingredient rows | Pass |
| Cross-check negative stock | None | 0 rows | Pass |
| Cross-check impossible states | None | 0 order/purchase status rows | Pass |
| Cross-check missing references | None | 0 rows after exact test-row cleanup | Pass |

## UI regression

The role GET sweep used Playwright Chromium. All three roles had 0 browser
console errors and 0 page errors. Admin, Manager, and Staff all returned 200
for their permitted pages; Manager/Staff User Management redirected to
AccessDenied.

| Viewport | Dashboard | List (`/Inventory`) | Form (`/Inventory/StockIn`) | Reports | Login |
|---|---|---|---|---|---|
| 375 px | 375/375 no overflow | 375/375 no overflow | 375/375 no overflow | 375/375 no overflow | 375/375 no overflow |
| 768 px | 768/768 no overflow | 768/768 no overflow | 768/768 no overflow | 768/768 no overflow | 768/768 no overflow |
| 1280 px | 1280/1280 no overflow | 1280/1280 no overflow | 1280/1280 no overflow | 1280/1280 no overflow | 1280/1280 no overflow |

The first viewport run found dashboard chart and Inventory action-row
horizontal overflow. The fixes were:

- contained the dashboard chart with horizontal scrolling;
- stacked/wrapped the Inventory action row on small screens.

The rerun passed all viewport checks with 0 console errors.

## Part 2 — cleanup script test

`Database/08_CleanupData.sql` was tested on a fresh copy loaded into
`kitchen_management_cleanup`. The real database was never executed by the
script.

| Table/check | Before | After |
|---|---:|---:|
| Users | 6 | 6 |
| Active users | 6 | 1 |
| Orders | 5 | 2 |
| Purchases | 4 | 2 |
| Suppliers | 3 | 2 |
| StockTransactions | 63 | 31 |
| Customers | 2 | 2 |
| Ingredients | 13 | 13 |
| Purchase 1 mismatch | 1 | 0 |
| Stock mismatch count | 13 | 0 |
| Missing-reference movement count | 3 | 0 |
| Negative stock count | 0 | 0 |
| Active real Admins | 1 | 1 |

The first run's verification block returned 0 for all test-data,
purchase-header, stock-mismatch, negative-stock, and missing-reference
checks, with one active real Admin. The second run returned the same
verification results and added no new adjustment rows.

The app was then run against `kitchen_management_cleanup`:

| Page/check | SQL/manual value | App result |
|---|---:|---|
| Dashboard completed revenue | 0.00 | Rs 0 |
| Dashboard pipeline | 0 / 0.00 | 0 / Rs 0 |
| Dashboard ingredients | 13 | 13 |
| Dashboard low stock | 0 | 0 |
| Inventory stock value | 68725.00 | Rs 68,725.00 |
| Purchases total | 21300.00 | Rs 21,300.00 |
| Purchase report current month | 0 rows | 0 rows |
| Order report current month | 0 rows | 0 rows |
| Inventory report stock value | 68725.00 | Rs 68,725 |

## Known limitations

- The test database was modified by the regression tests and is intentionally
  left intact.
- No real database write or DDL statement was executed.
- No password was printed or stored in a document.
- No test database was dropped.

## Extra phase — header responsive fix and data-entry verification

Branch: `cleanup/phase-6-ui-entry`

### Header and shell

The header was tested in Playwright Chromium against
`kitchen_management_test` at 320, 375, 414, 768, 1024, 1280, and 1536 px.

| Check | Expected | Actual | Result |
|---|---|---|---|
| Header at 1030 px | Title left; avatar right edge | Avatar right edge; title and avatar did not overlap | Pass |
| Dropdown anchor | Right edge of avatar; within viewport | Menu right edge matched avatar; 180 px wide | Pass |
| Dropdown click outside | Closes | `aria-expanded` changed true -> false | Pass |
| Dropdown Escape | Closes and restores button focus | `aria-expanded=false`; focus returned to button | Pass |
| Dropdown keyboard | Opens and focuses first menu item | ArrowDown opened; first item had focus | Pass |
| Sidebar at <=1023 px | Toggle opens/closes | Open/close verified at 320-768 px | Pass |
| Page title | Truncates and does not overlap avatar | No overlap at all tested widths | Pass |
| Shell sweep | All sidebar pages for all roles, 7 widths | 252 page/width checks, 0 failures | Pass |
| Modal at 320 px | Fits viewport | 280 px card, left 20/right 300 | Pass |
| Toast at 320 px | Fits viewport | 280 px toast, left 32/right 312 | Pass |
| Print view | Header/sidebar hidden | `display:none` for sidebar and topbar | Pass |

The first sweep found:

- Dashboard chart overflow at 320 px.
- Inventory action row overflow at 320 px.
- The 1030 px header avatar was too close to the title and the dropdown was
  anchored to the wrong place.

Fixes:

- `b7fac45` — responsive header, right-anchored accessible dropdown,
  title truncation, shell overflow containment, and mobile Inventory action
  wrapping.

The header fix was re-tested after the commit. The corrected shell sweep
reported 0 failures and 0 browser console errors.

### Data-entry verification

The HTTP field matrix ran against `kitchen_management_test`. Database values
were checked with SELECTs. The browser checks used Playwright Chromium.

| Form | Field/case | Expected | Actual | Result |
|---|---|---|---|---|
| Login | Valid credentials | Redirect `/` | 302 `/` | Pass |
| Login | Invalid credentials | Generic message | `Invalid email or password.` | Pass |
| Users create/edit | FullName, Username, Email, Role, IsActive, Password | Exact round trip and validation | UTF-8 text saved; invalid/too-long rejected; edit unchanged | Pass |
| Profile | FullName, Email, CurrentPassword | Valid save and validation | 302 save; unchanged edit round trip | Pass |
| Password | Current/New/Confirm | Valid change; new password signs in | 302; new login succeeded | Pass |
| Categories | Name, Description | Typical, spaces, over-limit, text round trip | Exact text saved; required/too-long rejected | Pass |
| Ingredients | Name, CategoryId, Unit, CostPerUnit, ReorderLevel, IsActive | Valid/invalid, decimal precision, edit unchanged | 0.001 stored as 0.00; proposed SQL required | Fail |
| Suppliers | Name, ContactPerson, Phone, Email, Address, IsActive | Valid/invalid, UTF-8, edit unchanged | Exact round trip; invalid phone/email rejected | Pass |
| Customers | Name, Phone, Email, Address | Valid/invalid, UTF-8, edit unchanged | Exact round trip; invalid phone/email rejected | Pass |
| Recipes | Header and dynamic ingredient lines | Valid/invalid, duplicate/zero, cost, edit unchanged | Valid saved; duplicate/zero rejected; cost matched server | Pass |
| Purchases | Header and dynamic ingredient lines | Valid/invalid, date, server total, edit unchanged | Exact date/total; invalid rejected; edit unchanged | Pass |
| Orders | Header and dynamic recipe lines | Valid/invalid, date, server total, edit unchanged | Exact date/total; invalid rejected; edit unchanged | Pass |
| Inventory Stock In | IngredientId, Quantity, UnitCost, Reference, Notes | Valid/invalid, exact decimal | Valid 302; negative/too-long rejected | Pass |
| Inventory Stock Out | IngredientId, Quantity, Reason, Reference | Valid/invalid | Valid 302; overstock/zero/negative rejected | Pass |
| Inventory Adjust | IngredientId, CountedQuantity, Reason | Valid/invalid | Valid 302; negative rejected | Pass |
| List/report filters | Search, date, special characters, SQL-like, long input | No 500, sensible result | 6 tested paths returned 200 | Pass |

The field matrix produced 29 cases: 28 pass and 1 fail. The failure is the
`Ingredients.CostPerUnit` 0.001 precision case: the form accepts 0.001, but
the database column is DECIMAL(18,2), so MySQL stores 0.00.

Text round-trip cases used apostrophes, quotes, ampersands, `<b>`,
`<script>`, percent signs, backslashes, emoji, and Urdu/Arabic text.
Database values were exact, rendered HTML was escaped, and no `&amp;amp;`
double encoding was observed.

Edit round trips were run for Category, Ingredient, Supplier, Customer,
Recipe, Purchase, and Order. Save-without-change preserved all values.

Dynamic editor checks:

- Recipe: add 3, remove middle, re-add, invalid submit; values and indexes
  were preserved. Live preview 2260.00 matched the server cost in a separate
  valid save (1620.00).
- Purchase: add 3, remove middle, re-add, invalid submit; ingredient,
  quantity, and unit cost values were preserved after the dropdown fix.
- Order: add 3, remove middle, re-add, invalid submit; recipe and quantity
  values were preserved.

Browser behavior:

- Enter-key submit created one category record.
- Double-click submit created one user record.
- Cancel navigated to the list.
- Stale antiforgery token showed a friendly `Request failed (400).` page.
- 55 form controls across 13 form pages were visible at 375 px and had
  tied labels or wrapping labels.
- Numeric controls used `type=number` and `step=0.01`.

### Bugs found and fixed

| Bug | Commit | Verification |
|---|---|---|
| Recipe Create/Edit 500 due nullable left-join projection | `b83a50e` | `/Recipes/Create` returned 200 and recipe create succeeded |
| Purchase failed-validation dropdown options became value 0 / empty | `fead01d` | Failed validation preserved selected ingredient IDs |
| Header avatar/title placement and dropdown anchor | `b7fac45` | 7-width header test and dropdown keyboard/outside/Escape checks |
| 320 px inventory and dashboard shell overflow | `b7fac45` | 252 shell checks and 7-width viewport sweep passed |

### Proposed SQL — not run

The form currently accepts 0.001, but the database stores two decimal places.
The following proposal raises the affected decimal columns to three places:

```sql
ALTER TABLE Ingredients
  MODIFY CostPerUnit DECIMAL(18,3) NOT NULL DEFAULT 0,
  MODIFY ReorderLevel DECIMAL(18,3) NOT NULL DEFAULT 0;

ALTER TABLE Inventories
  MODIFY QuantityInStock DECIMAL(18,3) NOT NULL DEFAULT 0;

ALTER TABLE StockTransactions
  MODIFY Quantity DECIMAL(18,3) NOT NULL;

ALTER TABLE Recipes
  MODIFY ServingSize DECIMAL(18,3) NOT NULL DEFAULT 1,
  MODIFY SellingPrice DECIMAL(18,3) NOT NULL DEFAULT 0;

ALTER TABLE RecipeIngredients
  MODIFY Quantity DECIMAL(18,3) NOT NULL;

ALTER TABLE Purchases
  MODIFY TotalAmount DECIMAL(18,3) NOT NULL DEFAULT 0;

ALTER TABLE PurchaseItems
  MODIFY Quantity DECIMAL(18,3) NOT NULL,
  MODIFY UnitCost DECIMAL(18,3) NOT NULL DEFAULT 0;

ALTER TABLE Orders
  MODIFY TotalAmount DECIMAL(18,3) NOT NULL DEFAULT 0;

ALTER TABLE OrderItems
  MODIFY UnitPrice DECIMAL(18,3) NOT NULL DEFAULT 0;
```

This SQL was not run. The test database was not altered by it.

### Extra-phase limitations

- The real database was not written to.
- `kitchen_management_test` and `kitchen_management_cleanup` remain intact.
- The cleanup script was not run on the real database.
- The representative field matrix did not run a full minimum/maximum value
  matrix for every field. It covered typical values, invalid/empty values,
  one-character-over limits, decimals, dates, text round trips, and edit
  round trips.
- Inactive dropdown-item behavior and every list/report filter combination
  were not exhaustively tested.
