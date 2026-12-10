using System;
using System.Collections.Generic;

namespace BachpanSchool.Models;

public partial class FeeStructure
{
    public long FeeStructureId { get; set; }

    public int AcademicYearId { get; set; }

    public int ClassId { get; set; }

    public decimal MonthlyFee { get; set; }

    public decimal AnnualFund { get; set; }

    public DateOnly EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    public virtual AcademicYear AcademicYear { get; set; } = null!;

    public virtual Class Class { get; set; } = null!;
}
