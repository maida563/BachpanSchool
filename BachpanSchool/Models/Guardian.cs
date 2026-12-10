using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace BachpanSchool.Models;

public partial class Guardian
{
    public long GuardianId { get; set; }

    public string GuardianName { get; set; } = null!;

    public string? RelationshipDefault { get; set; }

    [RegularExpression(@"^03\d{9}$",
   ErrorMessage = "Enter a valid Pakistani phone number (e.g. 03XXXXXXXXX)")]
    public string Phone { get; set; } = null!;

    [RegularExpression(@"^03\d{9}$",
   ErrorMessage = "Enter a valid Pakistani phone number (e.g. 03XXXXXXXXX)")]
    public string? WhatsappNumber { get; set; }

    [RegularExpression(@"^\d{5}-\d{7}-\d{1}$",
   ErrorMessage = "CNIC must be in format XXXXX-XXXXXXX-X")]
    public string? Cnic { get; set; }

    public string? Address { get; set; }

    public virtual ICollection<NotificationLog> NotificationLogs { get; set; } = new List<NotificationLog>();

    public virtual ICollection<StudentGuardian> StudentGuardians { get; set; } = new List<StudentGuardian>();
}
