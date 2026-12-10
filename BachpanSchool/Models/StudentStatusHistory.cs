using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class StudentStatusHistory
{
    public long StatusHistoryId { get; set; }

    public long StudentId { get; set; }

    public string? OldStatus { get; set; }

    public string NewStatus { get; set; } = null!;

    public DateOnly StatusDate { get; set; }

    public string? Reason { get; set; }

    public int? RecordedBy { get; set; }

    public virtual User? RecordedByNavigation { get; set; }

    public virtual Student Student { get; set; } = null!;
}
