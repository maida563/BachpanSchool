import {
  type AssessmentType,
  type SchoolStore,
  calculateGrade,
} from './store.ts';

export function formatTypeLabel(type: AssessmentType): string {
  switch (type) {
    case 'FIRST_TERM':
      return '1st Term Exam';
    case 'SECOND_TERM':
      return '2nd Term Exam';
    case 'THIRD_TERM':
      return '3rd Term (Finals)';
    case 'MONTHLY_TEST':
      return 'Monthly Assessment';
  }
}

export function prettyCategory(name: string): string {
  return name
    .replace(/_/g, ' ')
    .toLowerCase()
    .replace(/\b\w/g, (ch) => ch.toUpperCase());
}

export function getBudgetDashboard(store: SchoolStore, yearId?: number) {
  const activeYear =
    store.academicYears.find((y) => y.academicYearId === yearId) ??
    store.academicYears.find((y) => y.isCurrent) ??
    store.academicYears[0];

  const cfg = store.yearBudgetConfigs.find(
    (c) => c.academicYearId === activeYear.academicYearId
  ) ?? {
    academicYearId: activeYear.academicYearId,
    openingBalance: 0,
    otherFunds: 0,
    openingBalanceSet: false,
  };

  const yearCharges = store.studentCharges.filter(
    (c) => c.academicYearId === activeYear.academicYearId
  );
  const expectedFeeIncome = yearCharges.reduce((acc, c) => acc + c.amount, 0);
  const feeIncome = yearCharges.reduce((acc, c) => acc + c.paidAmount, 0);
  const feeOutstanding = Math.max(0, expectedFeeIncome - feeIncome);

  const totalBudget =
    cfg.openingBalance + feeIncome + store.storeIncome + cfg.otherFunds;

  const yearExpenses = store.expenses.filter(
    (e) => e.academicYearId === activeYear.academicYearId
  );
  const totalSpent = yearExpenses.reduce((acc, e) => acc + e.amount, 0);
  const remaining = Math.max(0, totalBudget - totalSpent);

  const paidPayrolls = store.teacherPayrolls.filter(
    (p) => p.academicYearId === activeYear.academicYearId && p.status === 'Paid'
  );
  const salarySpent = paidPayrolls.reduce((acc, p) => acc + p.netSalary, 0);

  const categories = store.budgetCategories.map((cat) => {
    const spent = yearExpenses
      .filter((e) => e.budgetCategoryId === cat.budgetCategoryId)
      .reduce((acc, e) => acc + e.amount, 0);
    return {
      ...cat,
      label: prettyCategory(cat.categoryName),
      spent,
    };
  });

  const lowStock = store.products
    .filter((p) => p.stockQty <= p.reorderLevel)
    .map((p) => ({
      ...p,
      className: store.classes.find((c) => c.classId === p.classId)?.className,
      status: p.stockQty <= 0 ? 'OUT' : 'LOW',
    }));

  const stockValue = store.products.reduce(
    (acc, p) => acc + p.unitPrice * p.stockQty,
    0
  );

  const recentExpenses = [...yearExpenses]
    .sort((a, b) => b.expenseDate.localeCompare(a.expenseDate))
    .slice(0, 6)
    .map((e) => ({
      ...e,
      categoryLabel: prettyCategory(
        store.budgetCategories.find(
          (c) => c.budgetCategoryId === e.budgetCategoryId
        )?.categoryName ?? 'General'
      ),
    }));

  const months = ['Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec', 'Jan', 'Feb', 'Mar'];
  const monthIdxMap = [3, 4, 5, 6, 7, 8, 9, 10, 11, 0, 1, 2];
  const monthlySpend = months.map((label, idx) => {
    const mNum = monthIdxMap[idx];
    const amt = yearExpenses
      .filter((e) => new Date(e.expenseDate).getMonth() === mNum)
      .reduce((acc, e) => acc + e.amount, 0);
    return { label, fullLabel: `${label} ${activeYear.yearName}`, amount: amt };
  });

  return {
    activeYear,
    cfg,
    expectedFeeIncome,
    feeIncome,
    feeOutstanding,
    storeIncome: store.storeIncome,
    totalBudget,
    totalSpent,
    remaining,
    salarySpent,
    salaryPayments: paidPayrolls.length,
    enrolledStudents: store.studentEnrollments.filter(
      (e) => e.academicYearId === activeYear.academicYearId && e.status === 'Active'
    ).length,
    categories,
    lowStock,
    stockValue,
    recentExpenses,
    monthlySpend,
  };
}

export function getClassEvaluation(store: SchoolStore, assessmentId?: number) {
  const selectedAssessment =
    store.assessments.find((a) => a.assessmentId === assessmentId) ??
    store.assessments[0];

  const rankedClasses = store.classes.map((cls) => {
    const enrolled = store.studentEnrollments.filter(
      (e) =>
        e.classId === cls.classId &&
        e.academicYearId === selectedAssessment.academicYearId &&
        e.status === 'Active'
    );

    const subjConfigs = store.assessmentSubjects.filter(
      (as) =>
        as.assessmentId === selectedAssessment.assessmentId &&
        as.classId === cls.classId
    );
    const maxTotal = subjConfigs.reduce((acc, s) => acc + s.totalMarks, 0);

    let evaluatedCount = 0;
    let passedCount = 0;
    let totalPct = 0;
    let topStudentName = '—';
    let topPct = -1;

    for (const enr of enrolled) {
      const results = store.assessmentResults.filter(
        (r) =>
          r.assessmentId === selectedAssessment.assessmentId &&
          r.studentId === enr.studentId
      );
      if (results.length > 0 && maxTotal > 0) {
        evaluatedCount++;
        const obtained = results.reduce((acc, r) => acc + r.obtainedMarks, 0);
        const pct = Math.round((obtained / maxTotal) * 1000) / 10;
        totalPct += pct;
        if (pct >= 50) passedCount++;
        if (pct > topPct) {
          topPct = pct;
          topStudentName =
            store.students.find((s) => s.studentId === enr.studentId)
              ?.fullName ?? '—';
        }
      }
    }

    const avgPct =
      evaluatedCount > 0 ? Math.round((totalPct / evaluatedCount) * 10) / 10 : 0;
    const passRate =
      evaluatedCount > 0
        ? Math.round((passedCount / evaluatedCount) * 1000) / 10
        : 0;

    return {
      classId: cls.classId,
      className: cls.className,
      displayOrder: cls.displayOrder,
      enrolledCount: enrolled.length,
      evaluatedStudentsCount: evaluatedCount,
      passedStudentsCount: passedCount,
      averagePercentage: avgPct,
      passRatePercentage: passRate,
      topStudentName,
      topStudentPct: topPct >= 0 ? topPct : 0,
    };
  });

  const evaluated = rankedClasses
    .filter((c) => c.evaluatedStudentsCount > 0)
    .sort((a, b) => b.averagePercentage - a.averagePercentage);

  const bestClass = evaluated[0] ?? null;
  const weakestClass =
    evaluated.length > 1 ? evaluated[evaluated.length - 1] : null;

  const summary = bestClass
    ? `${bestClass.className} leads ${selectedAssessment.assessmentName} with a ${bestClass.averagePercentage}% average and ${bestClass.passRatePercentage}% pass rate${
        weakestClass
          ? `, while ${weakestClass.className} (${weakestClass.averagePercentage}% avg) needs targeted revision in core subjects.`
          : '.'
      }`
    : 'No evaluated student marks recorded yet for this assessment.';

  return {
    selectedAssessment,
    rankedClasses,
    evaluated,
    bestClass,
    weakestClass,
    summary,
  };
}

export function buildTermMarkGrid(
  store: SchoolStore,
  assessmentId: number,
  classId: number,
  sectionId?: number
) {
  const assessment = store.assessments.find(
    (a) => a.assessmentId === assessmentId
  );
  if (!assessment) return null;

  const subjectConfigs = store.assessmentSubjects
    .filter((as) => as.assessmentId === assessmentId && as.classId === classId)
    .map((as) => ({
      ...as,
      subjectName:
        store.subjects.find((s) => s.subjectId === as.subjectId)?.subjectName ??
        'Subject',
    }));

  const maxTotal = subjectConfigs.reduce((acc, s) => acc + s.totalMarks, 0);

  const enrollments = store.studentEnrollments.filter(
    (e) =>
      e.academicYearId === assessment.academicYearId &&
      e.classId === classId &&
      (!sectionId || e.sectionId === sectionId) &&
      e.status === 'Active'
  );

  const rows = enrollments.map((enr) => {
    const student = store.students.find((s) => s.studentId === enr.studentId)!;
    const section = store.sections.find((s) => s.sectionId === enr.sectionId);
    const marksBySubject: Record<number, number | ''> = {};
    let obtainedTotal = 0;
    let hasAnyMark = false;

    for (const sc of subjectConfigs) {
      const res = store.assessmentResults.find(
        (r) =>
          r.assessmentId === assessmentId &&
          r.studentId === student.studentId &&
          r.subjectId === sc.subjectId
      );
      if (res !== undefined) {
        marksBySubject[sc.subjectId] = res.obtainedMarks;
        obtainedTotal += res.obtainedMarks;
        hasAnyMark = true;
      } else {
        marksBySubject[sc.subjectId] = '';
      }
    }

    const percentage =
      hasAnyMark && maxTotal > 0
        ? Math.round((obtainedTotal / maxTotal) * 1000) / 10
        : 0;
    const grade = hasAnyMark ? calculateGrade(percentage) : '—';

    return {
      studentId: student.studentId,
      admissionNumber: student.admissionNumber,
      rollNumber: enr.rollNumber,
      fullName: student.fullName,
      sectionName: section?.sectionName ?? '',
      marksBySubject,
      obtainedTotal,
      maxTotal,
      percentage,
      grade,
      hasAnyMark,
      position: null as number | null,
    };
  });

  const ranked = [...rows]
    .filter((r) => r.hasAnyMark)
    .sort((a, b) => b.obtainedTotal - a.obtainedTotal);

  ranked.forEach((r, idx) => {
    if (idx < 3) r.position = idx + 1;
  });

  return {
    assessment,
    subjectConfigs,
    maxTotal,
    rows: rows.sort((a, b) => a.rollNumber - b.rollNumber),
  };
}
