-- Run only in the disposable equipment_borrowing_lab5 database.
DO $guard$
BEGIN
  IF current_database() <> 'equipment_borrowing_lab5' THEN
    RAISE EXCEPTION 'Expected the disposable equipment_borrowing_lab5 database';
  END IF;
END $guard$;

BEGIN;
TRUNCATE "Borrowings", "Students", "Equipment" RESTART IDENTITY;
INSERT INTO "Students" ("StudentNumber", "Name", "IsAllowedToBorrow") VALUES
  ('ST-100', 'Ada Cruz', true), ('ST-200', 'Ben Diaz', false),
  ('ST-300', 'Cara Lim', true), ('ST-400', 'Dani Ong', true);
INSERT INTO "Equipment" ("Identifier", "Name", "IsAvailable") VALUES
  ('EQ-001', 'Camera', false), ('EQ-002', 'Laptop', true), ('EQ-003', 'Projector', true),
  ('EQ-004', 'Tablet', false), ('EQ-005', 'Microphone', false),
  ('EQ-006', 'Tripod', true), ('EQ-007', 'Speaker', true);
INSERT INTO "Borrowings" ("StudentId", "EquipmentId", "DateBorrowed", "ExpectedReturnDate", "ActualReturnDate", "Status")
SELECT s."Id", e."Id", CURRENT_DATE - v.borrowed_days, CURRENT_DATE + v.due_offset,
       CASE WHEN v.returned THEN CURRENT_DATE - 2 END,
       CASE WHEN v.returned THEN 'Returned' ELSE 'Active' END
FROM (VALUES
  ('ST-100', 'EQ-001', 9, -1, false), ('ST-100', 'EQ-003', 8, 2, true),
  ('ST-300', 'EQ-004', 7, 2, false), ('ST-300', 'EQ-005', 7, 2, false)
) AS v(student_number, equipment_code, borrowed_days, due_offset, returned)
JOIN "Students" s ON s."StudentNumber" = v.student_number
JOIN "Equipment" e ON e."Identifier" = v.equipment_code;
COMMIT;
