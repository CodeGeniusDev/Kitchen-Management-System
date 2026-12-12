# Business rules

## Inventory

- Stock changes go through `InventoryService`.
- A stock operation opens a database transaction, locks inventory rows with `SELECT ... FOR UPDATE`, calculates the new quantity, rejects a negative result, updates inventory, and records the movement in `StockTransactions`.
- Purchase receipt and order transitions call the inventory service inside their owning transaction so header/status, inventory, and ledger changes succeed or roll back together.
- Stock In records `Purchase`; Stock Out records `Sale`; count corrections record `Adjustment`; the database also permits `Wastage`.
- A physical adjustment stores the absolute difference as a positive ledger quantity and identifies whether it adds or removes stock by its reference.

## Purchases

- A new purchase starts as `Ordered`.
- Only an `Ordered` purchase can be edited or received.
- Receive locks and rechecks the purchase row in a transaction. If the status is no longer `Ordered`, the request does not add stock. Each purchase line is added through `InventoryService`, then the purchase becomes `Received` before commit.
- A purchase can be cancelled while it has not been received. A received purchase cannot be deleted because receipt has already changed stock.
- Purchase totals in reports are calculated from `PurchaseItems.Quantity * UnitCost`, not trusted header totals.

## Orders

- Orders start as `Pending`. Allowed forward transitions are `Pending → Preparing → Completed`.
- Moving `Pending → Preparing` locks and rechecks the order, verifies sufficient stock, deducts recipe ingredients, writes stock movements, and updates status in one transaction. If any ingredient is insufficient, the transaction does not deduct any stock.
- An Admin or Manager may cancel a Pending order without a stock movement. Cancelling a Preparing order restores its previous deductions once, using reversal ledger entries. Completed and Cancelled are terminal states.
- Editing is allowed only while Pending. Deletion is limited to eligible Pending or Cancelled orders with no stock movements.
- Order prices are copied from the recipe's current `SellingPrice` into `OrderItems.UnitPrice` when the order is created or edited. Later recipe price changes do not change existing order lines.
- Revenue and average order value include `Completed` orders only. Pending and Preparing totals are shown separately as pipeline values.

## Recipe cost

Estimated cost per serving is `SUM(RecipeIngredients.Quantity * Ingredients.CostPerUnit)`. Each recipe line quantity uses the ingredient's own unit; there is no unit conversion. The estimate uses the current ingredient cost and is not the purchase line total.

## Roles

| Capability | Admin | Manager | Staff |
|---|---|---|---|
| Manage users | Yes | No | No |
| Manage categories, ingredients, suppliers, recipes, and customers | Yes | Yes | No |
| Manage inventory movements and purchases | Yes | Yes | No |
| Create orders | Yes | Yes | Yes |
| Edit/delete orders and cancel orders | Yes | Yes | No |
| Advance orders from Pending to Preparing to Completed | Yes | Yes | Yes |
| Cancel purchases | Yes | Yes | No |
| Inventory report | Yes | Yes | Yes |
| Orders and Purchases reports | Yes | Yes | No |
| See revenue and money values on dashboard/inventory report | Yes | Yes | No |

The role restrictions are applied in controller authorization and role-aware views. Order state and stock checks are enforced in services as well.
