

BEGIN;

-- 1. Add nullable class_id foreign key to assessment_subjects for per-class total marks
ALTER TABLE assessment_subjects
ADD COLUMN IF NOT EXISTS class_id INTEGER NULL
REFERENCES classes(class_id) ON DELETE CASCADE;

-- 2. Drop the legacy 2-column unique constraint on (assessment_id, subject_id)
ALTER TABLE assessment_subjects
DROP CONSTRAINT IF EXISTS assessment_subjects_assessment_id_subject_id_key;

-- 3. Create the class-aware unique index using COALESCE(class_id, 0)
CREATE UNIQUE INDEX IF NOT EXISTS ux_assessment_subjects_assessment_class_subject
ON assessment_subjects (assessment_id, COALESCE(class_id, 0), subject_id);

COMMIT;