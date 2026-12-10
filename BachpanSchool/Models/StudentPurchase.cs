using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class StudentPurchase
{
    public long PurchaseId { get; set; }

    public long StudentId { get; set; }

    public DateTime PurchaseDate { get; set; }

    public decimal TotalAmount { get; set; }

    public string PaymentMethod { get; set; } = null!;

    public string? ReferenceNo { get; set; }

    public int RecordedBy { get; set; }

    public virtual User RecordedByNavigation { get; set; } = null!;

    public virtual Student Student { get; set; } = null!;

    public virtual ICollection<StudentPurchaseItem> StudentPurchaseItems { get; set; } = new List<StudentPurchaseItem>();
}
