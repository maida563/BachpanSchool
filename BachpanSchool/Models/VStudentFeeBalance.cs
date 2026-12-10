using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class VStudentFeeBalance
{
    public long? StudentId { get; set; }

    public string? AdmissionNo { get; set; }

    public string? StudentName { get; set; }

    public decimal? TotalCharges { get; set; }

    public decimal? TotalDiscounts { get; set; }

    public decimal? TotalPayments { get; set; }

    public decimal? OutstandingBalance { get; set; }
}
