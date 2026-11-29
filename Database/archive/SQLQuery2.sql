USE KitchenManagementDB;
GO

-- Staff
INSERT INTO Staff (Name, Role, Email)
VALUES
('Ali', 'Waiter', 'ali@gmail.com'),
('Ahmed', 'Chef', 'ahmed@gmail.com'),
('Sara', 'Manager', 'sara@gmail.com');
GO

-- Suppliers
INSERT INTO Supplier (Sup_name, Phone)
VALUES
('Fresh Foods', '03001234567'),
('Kitchen Supplies', '03111234567');
GO

-- Menu Items
INSERT INTO Menu_Item (Item_name, Price)
VALUES
('Chicken Burger', 650),
('Pizza', 1200),
('Fries', 300),
('Chicken Sandwich', 550);
GO

-- Ingredients
INSERT INTO Ingredient (Ing_name, Unit, Stock_qty, Sup_id)
VALUES
('Chicken', 'Kg', 20, 1),
('Potato', 'Kg', 30, 1),
('Flour', 'Kg', 50, 2),
('Cheese', 'Kg', 10, 2),
('Oil', 'Liter', 15, 1);
GO

-- Orders
INSERT INTO Orders (Status, Staff_id)
VALUES
('Pending', 1),
('Cooking', 2),
('Ready', 1);
GO

-- Order Details
INSERT INTO Order_Details (Order_id, Item_id, Quantity)
VALUES
(1, 1, 2),
(1, 3, 1),
(2, 2, 1),
(3, 4, 2);
GO

-- Menu Item Ingredients
INSERT INTO Menu_Item_Ingredient (Item_id, Ing_id, Qty_needed)
VALUES
(1, 1, 0.25),
(1, 4, 0.10),
(1, 3, 0.15),
(2, 3, 0.30),
(2, 4, 0.20),
(3, 2, 0.25),
(3, 5, 0.05),
(4, 1, 0.20),
(4, 3, 0.10);
GO