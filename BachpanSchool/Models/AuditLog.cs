using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class AuditLog
{
    public long AuditId { get; set; }

    public int? UserId { get; set; }

    public string ActionType { get; set; } = null!;

    public string TableName { get; set; } = null!;

    public string? RecordId { get; set; }

    public string? OldValues { get; set; }

    public string? NewValues { get; set; }

    public DateTime ActionAt { get; set; }

    public virtual User? User { get; set; }
}
