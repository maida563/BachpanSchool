-- =====================================================================
-- OPTIONAL: starter list of uniform items (from the school requirements)
-- Each SIZE is its own product. These rows are created with size 'Standard'
-- and price 0 - edit them in Budget > Stock Items, or use "Add size".
-- =====================================================================
INSERT INTO products (category_id, product_name, gender, size, sale_price, reorder_level, is_active)
SELECT ic.category_id, v.name, v.gender, 'Standard', 0, 5, TRUE
FROM inventory_categories ic,
(VALUES
  ('Shirt','BOYS'), ('Pants','BOYS'), ('Belt','BOYS'), ('Cap','BOYS'),
  ('Tie','BOYS'), ('Badge','BOYS'), ('Shoulder','BOYS'),
  ('Frock','GIRLS'), ('Trousers','GIRLS'), ('Sash','GIRLS'), ('Tie','GIRLS'),
  ('Shoulder','GIRLS'), ('Badge','GIRLS'), ('Kameez','GIRLS')
) AS v(name, gender)
WHERE ic.category_name = 'UNIFORM'
  AND NOT EXISTS (SELECT 1 FROM products p
                  WHERE p.product_name = v.name AND p.gender = v.gender
                    AND p.category_id = ic.category_id);
