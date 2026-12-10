namespace BachpanSchool.Areas.Examination.Models
{
    public enum StudentStatus
    {
        ACTIVE,
        PASSED_OUT,
        TRANSFERRED,
        DROPPED,
        // values used by the Student module's current schema
        GRADUATED,
        LEFT
    }
}