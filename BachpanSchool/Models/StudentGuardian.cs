using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class StudentGuardian
{
    public long StudentId { get; set; }

    public long GuardianId { get; set; }

    public string Relationship { get; set; } = null!;

    public bool IsPrimary { get; set; }

    public bool CanReceiveWhatsapp { get; set; }

    public virtual Guardian Guardian { get; set; } = null!;

    public virtual Student Student { get; set; } = null!;
}
