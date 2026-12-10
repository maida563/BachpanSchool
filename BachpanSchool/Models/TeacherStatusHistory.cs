using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class TeacherStatusHistory
{
    public long StatusHistoryId { get; set; }

    public long TeacherId { get; set; }

    public string? OldStatus { get; set; }

    public string NewStatus { get; set; } = null!;

    public DateOnly EffectiveDate { get; set; }

    public string? Reason { get; set; }

    public DateOnly? NoticeGivenDate { get; set; }

    public virtual Teacher Teacher { get; set; } = null!;
}
