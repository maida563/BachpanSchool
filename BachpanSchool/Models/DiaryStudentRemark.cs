using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class DiaryStudentRemark
{
    public long DiaryRemarkId { get; set; }

    public long DiaryEntryId { get; set; }

    public long StudentId { get; set; }

    public string? Remarks { get; set; }

    public virtual DiaryEntry DiaryEntry { get; set; } = null!;

    public virtual Student Student { get; set; } = null!;
}
