-- Run only in a randomly named disposable Lab 6 database.
DO $guard$
BEGIN
  IF current_database() !~ '^lab6_[a-f0-9]{32}$' THEN
    RAISE EXCEPTION 'Expected a disposable lab6_<guid> database';
  END IF;
END $guard$;

BEGIN;
TRUNCATE "Borrowings", "Students", "Equipment" RESTART IDENTITY;
INSERT INTO "Students" ("StudentNumber", "Name", "IsAllowedToBorrow", "Contact") VALUES
  ('ST-100', 'Ada Cruz', true, 'Lab 6 contact'), ('ST-200', 'Ben Diaz', false, 'Lab 6 contact'),
  ('ST-300', 'Cara Lim', true, 'Lab 6 contact'), ('ST-400', 'Dani Ong', true, 'Lab 6 contact');
INSERT INTO "Equipment" ("Identifier", "Name", "IsAvailable", "Description") VALUES
  ('EQ-001', 'Camera', false, 'Lab 6 description'), ('EQ-002', 'Laptop', true, 'Lab 6 description'), ('EQ-003', 'Projector', true, 'Lab 6 description'),
  ('EQ-004', 'Tablet', false, 'Lab 6 description'), ('EQ-005', 'Microphone', false, 'Lab 6 description'),
  ('EQ-006', 'Tripod', true, 'Lab 6 description'), ('EQ-007', 'Speaker', true, 'Lab 6 description');
INSERT INTO "Borrowings" ("StudentId", "EquipmentId", "DateBorrowed", "ExpectedReturnDate", "ActualReturnDate", "Status")
SELECT s."Id", e."Id", DATE '2026-11-28' - v.borrowed_days, DATE '2026-11-28' + v.due_offset,
       CASE WHEN v.returned THEN DATE '2026-11-28' - 2 END,
       CASE WHEN v.returned THEN 'Returned' ELSE 'Active' END
FROM (VALUES
  ('ST-100', 'EQ-001', 9, -1, false), ('ST-100', 'EQ-003', 8, 2, true),
  ('ST-300', 'EQ-004', 7, 2, false), ('ST-300', 'EQ-005', 7, 2, false)
) AS v(student_number, equipment_code, borrowed_days, due_offset, returned)
JOIN "Students" s ON s."StudentNumber" = v.student_number
JOIN "Equipment" e ON e."Identifier" = v.equipment_code
ORDER BY e."Identifier";
COMMIT;
