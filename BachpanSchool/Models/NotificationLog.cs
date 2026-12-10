using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class NotificationLog
{
    public long NotificationId { get; set; }

    public long StudentId { get; set; }

    public long? GuardianId { get; set; }

    public string NotificationType { get; set; } = null!;

    public long? ReferenceId { get; set; }

    public string Message { get; set; } = null!;

    public string? WhatsappNumber { get; set; }

    public string Status { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public DateTime? SentAt { get; set; }

    public string? ErrorMessage { get; set; }

    public virtual Guardian? Guardian { get; set; }

    public virtual Student Student { get; set; } = null!;
}
