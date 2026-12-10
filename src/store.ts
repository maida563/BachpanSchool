export type AssessmentType = 'FIRST_TERM' | 'SECOND_TERM' | 'THIRD_TERM' | 'MONTHLY_TEST';

export interface AcademicYear {
  academicYearId: number;
  yearName: string;
  startDate: string;
  endDate: string;
  isCurrent: boolean;
}

export interface SchoolClass {
  classId: number;
  className: string;
  displayOrder: number;
  monthlyFee: number;
}

export interface Section {
  sectionId: number;
  classId: number;
  sectionName: string;
}

export interface Subject {
  subjectId: number;
  subjectName: string;
}

export interface ClassSubject {
  classSubjectId: number;
  classId: number;
  subjectId: number;
}

export interface Student {
  studentId: number;
  admissionNumber: string;
  fullName: string;
  fatherName: string;
  gender: 'Male' | 'Female';
  dateOfBirth: string;
  phone: string;
  currentStatus: 'Active' | 'Inactive' | 'Graduated';
}

export interface StudentEnrollment {
  enrollmentId: number;
  studentId: number;
  academicYearId: number;
  classId: number;
  sectionId: number;
  rollNumber: number;
  status: 'Active' | 'Promoted' | 'Left';
}

export interface StudentAttendance {
  attendanceId: number;
  studentId: number;
  classId: number;
  sectionId: number;
  date: string;
  status: 'Present' | 'Absent' | 'Leave';
}

export interface StudentCharge {
  chargeId: number;
  studentId: number;
  academicYearId: number;
  title: string;
  monthLabel: string;
  amount: number;
  paidAmount: number;
  dueDate: string;
  status: 'Paid' | 'Unpaid' | 'Partial';
}

export interface Teacher {
  teacherId: number;
  fullName: string;
  email: string;
  phone: string;
  qualification: string;
  specialization: string;
  joiningDate: string;
  monthlySalary: number;
  currentStatus: 'Active' | 'Inactive';
}

export interface TeacherAssignment {
  assignmentId: number;
  teacherId: number;
  classId: number;
  sectionId: number;
  subjectId: number;
  academicYearId: number;
}

export interface TeacherAttendance {
  attendanceId: number;
  teacherId: number;
  date: string;
  status: 'Present' | 'Absent' | 'Leave';
}

export interface TeacherPayroll {
  payrollId: number;
  teacherId: number;
  academicYearId: number;
  monthLabel: string;
  basicSalary: number;
  allowances: number;
  deductions: number;
  netSalary: number;
  status: 'Paid' | 'Pending';
  paidDate?: string;
}

export interface Assessment {
  assessmentId: number;
  academicYearId: number;
  assessmentName: string;
  assessmentType: AssessmentType;
  assessmentDate: string;
  monthNumber?: number;
  isLocked: boolean;
}

export interface AssessmentSubject {
  assessmentSubjectId: number;
  assessmentId: number;
  classId: number;
  subjectId: number;
  totalMarks: number;
}

export interface AssessmentResult {
  resultId: number;
  assessmentId: number;
  studentId: number;
  subjectId: number;
  obtainedMarks: number;
  remarks?: string;
}

export interface BudgetCategory {
  budgetCategoryId: number;
  categoryName: string;
  description: string;
}

export interface YearBudgetConfig {
  academicYearId: number;
  openingBalance: number;
  otherFunds: number;
  openingBalanceSet: boolean;
}

export interface Expense {
  expenseId: number;
  academicYearId: number;
  budgetCategoryId: number;
  description: string;
  amount: number;
  expenseDate: string;
  isActivity: boolean;
  source?: string;
}

export interface Product {
  productId: number;
  productName: string;
  category: 'BOOK' | 'STATIONERY' | 'UNIFORM';
  classId?: number;
  size?: string;
  unitPrice: number;
  stockQty: number;
  reorderLevel: number;
}

export interface StockMovement {
  movementId: number;
  productId: number;
  type: 'IN' | 'OUT' | 'ADJUST';
  quantity: number;
  note: string;
  date: string;
}

export function calculateGrade(percentage: number): string {
  if (percentage >= 90) return 'A+';
  if (percentage >= 80) return 'A';
  if (percentage >= 70) return 'B';
  if (percentage >= 60) return 'C';
  if (percentage >= 50) return 'D';
  return 'F';
}

export function createInitialStore() {
  const academicYears: AcademicYear[] = [
    { academicYearId: 1, yearName: '2025-2026', startDate: '2025-04-01', endDate: '2026-03-31', isCurrent: true },
    { academicYearId: 2, yearName: '2024-2025', startDate: '2024-04-01', endDate: '2025-03-31', isCurrent: false },
  ];

  const classes: SchoolClass[] = [
    { classId: 1, className: 'Nursery', displayOrder: 1, monthlyFee: 3200 },
    { classId: 2, className: 'Prep', displayOrder: 2, monthlyFee: 3500 },
    { classId: 3, className: 'Class 1', displayOrder: 3, monthlyFee: 4000 },
    { classId: 4, className: 'Class 2', displayOrder: 4, monthlyFee: 4200 },
    { classId: 5, className: 'Class 3', displayOrder: 5, monthlyFee: 4500 },
  ];

  const sections: Section[] = [
    { sectionId: 1, classId: 1, sectionName: 'Rose' },
    { sectionId: 2, classId: 2, sectionName: 'Tulip' },
    { sectionId: 3, classId: 3, sectionName: 'A' },
    { sectionId: 4, classId: 3, sectionName: 'B' },
    { sectionId: 5, classId: 4, sectionName: 'A' },
    { sectionId: 6, classId: 5, sectionName: 'A' },
  ];

  const subjects: Subject[] = [
    { subjectId: 1, subjectName: 'English' },
    { subjectId: 2, subjectName: 'Mathematics' },
    { subjectId: 3, subjectName: 'Urdu' },
    { subjectId: 4, subjectName: 'General Science' },
    { subjectId: 5, subjectName: 'Islamiat' },
  ];

  const classSubjects: ClassSubject[] = [];
  let csId = 1;
  for (const cls of classes) {
    const subjIds = cls.classId <= 2 ? [1, 2, 3] : [1, 2, 3, 4, 5];
    for (const sId of subjIds) {
      classSubjects.push({ classSubjectId: csId++, classId: cls.classId, subjectId: sId });
    }
  }

  const students: Student[] = [
    { studentId: 1, admissionNumber: 'BS-2025-001', fullName: 'Ayesha Siddiqui', fatherName: 'Kamran Siddiqui', gender: 'Female', dateOfBirth: '2018-05-14', phone: '0300-4112233', currentStatus: 'Active' },
    { studentId: 2, admissionNumber: 'BS-2025-002', fullName: 'Hamza Tariq', fatherName: 'Tariq Mahmood', gender: 'Male', dateOfBirth: '2018-08-22', phone: '0301-7788990', currentStatus: 'Active' },
    { studentId: 3, admissionNumber: 'BS-2025-003', fullName: 'Zainab Fatima', fatherName: 'Imran Raza', gender: 'Female', dateOfBirth: '2017-03-11', phone: '0321-5544332', currentStatus: 'Active' },
    { studentId: 4, admissionNumber: 'BS-2025-004', fullName: 'Bilal Ahmed', fatherName: 'Waseem Ahmed', gender: 'Male', dateOfBirth: '2017-11-04', phone: '0333-1234567', currentStatus: 'Active' },
    { studentId: 5, admissionNumber: 'BS-2025-005', fullName: 'Hira Nadeem', fatherName: 'Nadeem Akram', gender: 'Female', dateOfBirth: '2016-09-19', phone: '0345-9988776', currentStatus: 'Active' },
    { studentId: 6, admissionNumber: 'BS-2025-006', fullName: 'Usman Ali', fatherName: 'Shaukat Ali', gender: 'Male', dateOfBirth: '2016-02-27', phone: '0302-6655441', currentStatus: 'Active' },
    { studentId: 7, admissionNumber: 'BS-2025-007', fullName: 'Maryam Noor', fatherName: 'Faisal Iqbal', gender: 'Female', dateOfBirth: '2019-06-15', phone: '0312-8877665', currentStatus: 'Active' },
    { studentId: 8, admissionNumber: 'BS-2025-008', fullName: 'Saad Hassan', fatherName: 'Hassan Raza', gender: 'Male', dateOfBirth: '2020-01-10', phone: '0304-3344556', currentStatus: 'Active' },
  ];

  const studentEnrollments: StudentEnrollment[] = [
    { enrollmentId: 1, studentId: 1, academicYearId: 1, classId: 3, sectionId: 3, rollNumber: 101, status: 'Active' },
    { enrollmentId: 2, studentId: 2, academicYearId: 1, classId: 3, sectionId: 3, rollNumber: 102, status: 'Active' },
    { enrollmentId: 3, studentId: 3, academicYearId: 1, classId: 4, sectionId: 5, rollNumber: 201, status: 'Active' },
    { enrollmentId: 4, studentId: 4, academicYearId: 1, classId: 4, sectionId: 5, rollNumber: 202, status: 'Active' },
    { enrollmentId: 5, studentId: 5, academicYearId: 1, classId: 5, sectionId: 6, rollNumber: 301, status: 'Active' },
    { enrollmentId: 6, studentId: 6, academicYearId: 1, classId: 5, sectionId: 6, rollNumber: 302, status: 'Active' },
    { enrollmentId: 7, studentId: 7, academicYearId: 1, classId: 2, sectionId: 2, rollNumber: 21, status: 'Active' },
    { enrollmentId: 8, studentId: 8, academicYearId: 1, classId: 1, sectionId: 1, rollNumber: 11, status: 'Active' },
  ];

  const today = new Date().toISOString().slice(0, 10);
  const studentAttendances: StudentAttendance[] = students.map((s, idx) => {
    const enr = studentEnrollments.find(e => e.studentId === s.studentId)!;
    return {
      attendanceId: idx + 1,
      studentId: s.studentId,
      classId: enr.classId,
      sectionId: enr.sectionId,
      date: today,
      status: idx === 5 ? 'Absent' : 'Present',
    };
  });

  const studentCharges: StudentCharge[] = [
    { chargeId: 1, studentId: 1, academicYearId: 1, title: 'Monthly Tuition Fee', monthLabel: 'May 2025', amount: 4000, paidAmount: 4000, dueDate: '2025-05-10', status: 'Paid' },
    { chargeId: 2, studentId: 2, academicYearId: 1, title: 'Monthly Tuition Fee', monthLabel: 'May 2025', amount: 4000, paidAmount: 4000, dueDate: '2025-05-10', status: 'Paid' },
    { chargeId: 3, studentId: 3, academicYearId: 1, title: 'Monthly Tuition Fee', monthLabel: 'May 2025', amount: 4200, paidAmount: 4200, dueDate: '2025-05-10', status: 'Paid' },
    { chargeId: 4, studentId: 4, academicYearId: 1, title: 'Monthly Tuition Fee', monthLabel: 'May 2025', amount: 4200, paidAmount: 0, dueDate: '2025-05-10', status: 'Unpaid' },
    { chargeId: 5, studentId: 5, academicYearId: 1, title: 'Monthly Tuition Fee', monthLabel: 'May 2025', amount: 4500, paidAmount: 4500, dueDate: '2025-05-10', status: 'Paid' },
    { chargeId: 6, studentId: 6, academicYearId: 1, title: 'Monthly Tuition Fee', monthLabel: 'May 2025', amount: 4500, paidAmount: 2000, dueDate: '2025-05-10', status: 'Partial' },
    { chargeId: 7, studentId: 7, academicYearId: 1, title: 'Monthly Tuition Fee', monthLabel: 'May 2025', amount: 3500, paidAmount: 3500, dueDate: '2025-05-10', status: 'Paid' },
    { chargeId: 8, studentId: 8, academicYearId: 1, title: 'Monthly Tuition Fee', monthLabel: 'May 2025', amount: 3200, paidAmount: 3200, dueDate: '2025-05-10', status: 'Paid' },
  ];

  const teachers: Teacher[] = [
    { teacherId: 1, fullName: 'Sana Javed', email: 'sana.javed@bachpan.edu', phone: '0300-2211445', qualification: 'M.A English', specialization: 'English', joiningDate: '2022-03-15', monthlySalary: 38000, currentStatus: 'Active' },
    { teacherId: 2, fullName: 'Kashif Iqbal', email: 'kashif.iqbal@bachpan.edu', phone: '0321-8899001', qualification: 'M.Sc Mathematics', specialization: 'Mathematics', joiningDate: '2021-08-01', monthlySalary: 42000, currentStatus: 'Active' },
    { teacherId: 3, fullName: 'Rabia Farooq', email: 'rabia.farooq@bachpan.edu', phone: '0332-4455667', qualification: 'B.Ed / M.A Urdu', specialization: 'Urdu & Islamiat', joiningDate: '2023-01-10', monthlySalary: 34000, currentStatus: 'Active' },
    { teacherId: 4, fullName: 'Adnan Qureshi', email: 'adnan.qureshi@bachpan.edu', phone: '0345-6677889', qualification: 'B.Sc Science', specialization: 'General Science', joiningDate: '2024-04-01', monthlySalary: 35000, currentStatus: 'Inactive' },
  ];

  const teacherAssignments: TeacherAssignment[] = [
    { assignmentId: 1, teacherId: 1, classId: 3, sectionId: 3, subjectId: 1, academicYearId: 1 },
    { assignmentId: 2, teacherId: 2, classId: 4, sectionId: 5, subjectId: 2, academicYearId: 1 },
    { assignmentId: 3, teacherId: 3, classId: 5, sectionId: 6, subjectId: 3, academicYearId: 1 },
  ];

  const teacherAttendances: TeacherAttendance[] = teachers.map((t, idx) => ({
    attendanceId: idx + 1,
    teacherId: t.teacherId,
    date: today,
    status: t.currentStatus === 'Active' ? 'Present' : 'Leave',
  }));

  const teacherPayrolls: TeacherPayroll[] = [
    { payrollId: 1, teacherId: 1, academicYearId: 1, monthLabel: 'May 2025', basicSalary: 38000, allowances: 2000, deductions: 0, netSalary: 40000, status: 'Paid', paidDate: '2025-05-30' },
    { payrollId: 2, teacherId: 2, academicYearId: 1, monthLabel: 'May 2025', basicSalary: 42000, allowances: 3000, deductions: 0, netSalary: 45000, status: 'Paid', paidDate: '2025-05-30' },
    { payrollId: 3, teacherId: 3, academicYearId: 1, monthLabel: 'May 2025', basicSalary: 34000, allowances: 1500, deductions: 0, netSalary: 35500, status: 'Pending' },
  ];

  const assessments: Assessment[] = [
    { assessmentId: 1, academicYearId: 1, assessmentName: '1st Term Exam 2025-2026', assessmentType: 'FIRST_TERM', assessmentDate: '2025-09-15', isLocked: false },
    { assessmentId: 2, academicYearId: 1, assessmentName: '2nd Term Exam 2025-2026', assessmentType: 'SECOND_TERM', assessmentDate: '2025-12-10', isLocked: false },
    { assessmentId: 3, academicYearId: 1, assessmentName: '3rd Term Final Exam 2025-2026', assessmentType: 'THIRD_TERM', assessmentDate: '2026-03-10', isLocked: false },
    { assessmentId: 4, academicYearId: 1, assessmentName: 'May Monthly Assessment', assessmentType: 'MONTHLY_TEST', assessmentDate: '2025-05-25', monthNumber: 5, isLocked: false },
  ];

  const assessmentSubjects: AssessmentSubject[] = [];
  let asSubjId = 1;
  for (const a of assessments) {
    for (const cs of classSubjects) {
      assessmentSubjects.push({
        assessmentSubjectId: asSubjId++,
        assessmentId: a.assessmentId,
        classId: cs.classId,
        subjectId: cs.subjectId,
        totalMarks: a.assessmentType === 'MONTHLY_TEST' ? 25 : 100,
      });
    }
  }

  const assessmentResults: AssessmentResult[] = [
    // Assessment 1 (1st Term)
    { resultId: 1, assessmentId: 1, studentId: 1, subjectId: 1, obtainedMarks: 88 },
    { resultId: 2, assessmentId: 1, studentId: 1, subjectId: 2, obtainedMarks: 92 },
    { resultId: 3, assessmentId: 1, studentId: 1, subjectId: 3, obtainedMarks: 85 },
    { resultId: 4, assessmentId: 1, studentId: 1, subjectId: 4, obtainedMarks: 80 },
    { resultId: 5, assessmentId: 1, studentId: 1, subjectId: 5, obtainedMarks: 91 },

    { resultId: 6, assessmentId: 1, studentId: 2, subjectId: 1, obtainedMarks: 74 },
    { resultId: 7, assessmentId: 1, studentId: 2, subjectId: 2, obtainedMarks: 79 },
    { resultId: 8, assessmentId: 1, studentId: 2, subjectId: 3, obtainedMarks: 68 },
    { resultId: 9, assessmentId: 1, studentId: 2, subjectId: 4, obtainedMarks: 72 },
    { resultId: 10, assessmentId: 1, studentId: 2, subjectId: 5, obtainedMarks: 76 },

    { resultId: 11, assessmentId: 1, studentId: 3, subjectId: 1, obtainedMarks: 91 },
    { resultId: 12, assessmentId: 1, studentId: 3, subjectId: 2, obtainedMarks: 94 },
    { resultId: 13, assessmentId: 1, studentId: 3, subjectId: 3, obtainedMarks: 89 },
    { resultId: 14, assessmentId: 1, studentId: 3, subjectId: 4, obtainedMarks: 87 },
    { resultId: 15, assessmentId: 1, studentId: 3, subjectId: 5, obtainedMarks: 93 },

    { resultId: 16, assessmentId: 1, studentId: 4, subjectId: 1, obtainedMarks: 45 },
    { resultId: 17, assessmentId: 1, studentId: 4, subjectId: 2, obtainedMarks: 38 },
    { resultId: 18, assessmentId: 1, studentId: 4, subjectId: 3, obtainedMarks: 52 },
    { resultId: 19, assessmentId: 1, studentId: 4, subjectId: 4, obtainedMarks: 41 },
    { resultId: 20, assessmentId: 1, studentId: 4, subjectId: 5, obtainedMarks: 55 },

    { resultId: 21, assessmentId: 1, studentId: 5, subjectId: 1, obtainedMarks: 65 },
    { resultId: 22, assessmentId: 1, studentId: 5, subjectId: 2, obtainedMarks: 70 },
    { resultId: 23, assessmentId: 1, studentId: 5, subjectId: 3, obtainedMarks: 63 },
    { resultId: 24, assessmentId: 1, studentId: 5, subjectId: 4, obtainedMarks: 60 },
    { resultId: 25, assessmentId: 1, studentId: 5, subjectId: 5, obtainedMarks: 72 },

    { resultId: 26, assessmentId: 1, studentId: 6, subjectId: 1, obtainedMarks: 55 },
    { resultId: 27, assessmentId: 1, studentId: 6, subjectId: 2, obtainedMarks: 49 },
    { resultId: 28, assessmentId: 1, studentId: 6, subjectId: 3, obtainedMarks: 58 },
    { resultId: 29, assessmentId: 1, studentId: 6, subjectId: 4, obtainedMarks: 51 },
    { resultId: 30, assessmentId: 1, studentId: 6, subjectId: 5, obtainedMarks: 61 },

    // Assessment 4 (Monthly Test)
    { resultId: 31, assessmentId: 4, studentId: 1, subjectId: 1, obtainedMarks: 22 },
    { resultId: 32, assessmentId: 4, studentId: 1, subjectId: 2, obtainedMarks: 24 },
    { resultId: 33, assessmentId: 4, studentId: 2, subjectId: 1, obtainedMarks: 19 },
    { resultId: 34, assessmentId: 4, studentId: 2, subjectId: 2, obtainedMarks: 20 },
  ];

  const budgetCategories: BudgetCategory[] = [
    { budgetCategoryId: 1, categoryName: 'SALARIES', description: 'Monthly teacher & staff salaries' },
    { budgetCategoryId: 2, categoryName: 'UTILITIES', description: 'Electricity, water & internet bills' },
    { budgetCategoryId: 3, categoryName: 'MAINTENANCE', description: 'Classroom repairs & furniture' },
    { budgetCategoryId: 4, categoryName: 'ACTIVITIES', description: 'Co-curricular events & sports day' },
    { budgetCategoryId: 5, categoryName: 'SUPPLIES', description: 'Office & teaching supplies' },
  ];

  const yearBudgetConfigs: YearBudgetConfig[] = [
    { academicYearId: 1, openingBalance: 350000, otherFunds: 50000, openingBalanceSet: true },
    { academicYearId: 2, openingBalance: 250000, otherFunds: 20000, openingBalanceSet: true },
  ];

  const expenses: Expense[] = [
    { expenseId: 1, academicYearId: 1, budgetCategoryId: 1, description: 'Teacher Payroll - May 2025 (Sana Javed, Kashif Iqbal)', amount: 85000, expenseDate: '2025-05-30', isActivity: false, source: 'PAYROLL' },
    { expenseId: 2, academicYearId: 1, budgetCategoryId: 2, description: 'WAPDA Electricity & Fiber Internet Bill', amount: 18500, expenseDate: '2025-05-14', isActivity: false },
    { expenseId: 3, academicYearId: 1, budgetCategoryId: 3, description: 'Classroom Whiteboard & Fan Servicing', amount: 12000, expenseDate: '2025-05-08', isActivity: false },
    { expenseId: 4, academicYearId: 1, budgetCategoryId: 4, description: 'Spring Sports & Art Gala Arrangements', amount: 15000, expenseDate: '2025-04-22', isActivity: true },
  ];

  const products: Product[] = [
    { productId: 1, productName: 'Oxford English Reader - Class 1', category: 'BOOK', classId: 3, unitPrice: 650, stockQty: 28, reorderLevel: 10 },
    { productId: 2, productName: 'Primary Mathematics Workbook - Class 2', category: 'BOOK', classId: 4, unitPrice: 520, stockQty: 6, reorderLevel: 10 },
    { productId: 3, productName: 'Bachpan School Note Copy (120 Pages)', category: 'STATIONERY', unitPrice: 120, stockQty: 95, reorderLevel: 25 },
    { productId: 4, productName: 'Summer Uniform Set - Small', category: 'UNIFORM', size: 'S', unitPrice: 1850, stockQty: 4, reorderLevel: 8 },
    { productId: 5, productName: 'Summer Uniform Set - Medium', category: 'UNIFORM', size: 'M', unitPrice: 1950, stockQty: 14, reorderLevel: 8 },
    { productId: 6, productName: 'School Tie & Belt Pack', category: 'UNIFORM', size: 'Free', unitPrice: 450, stockQty: 0, reorderLevel: 10 },
  ];

  const stockMovements: StockMovement[] = [
    { movementId: 1, productId: 1, type: 'IN', quantity: 30, note: 'Initial session stock received', date: '2025-04-02' },
    { movementId: 2, productId: 1, type: 'OUT', quantity: 2, note: 'Issued to students', date: '2025-04-15' },
    { movementId: 3, productId: 3, type: 'IN', quantity: 100, note: 'Stationery vendor delivery', date: '2025-04-05' },
    { movementId: 4, productId: 3, type: 'OUT', quantity: 5, note: 'Student store sale', date: '2025-05-03' },
  ];

  return {
    academicYears,
    classes,
    sections,
    subjects,
    classSubjects,
    students,
    studentEnrollments,
    studentAttendances,
    studentCharges,
    teachers,
    teacherAssignments,
    teacherAttendances,
    teacherPayrolls,
    assessments,
    assessmentSubjects,
    assessmentResults,
    budgetCategories,
    yearBudgetConfigs,
    expenses,
    products,
    stockMovements,
    storeIncome: 24500,
    nextIds: {
      academicYear: 3,
      classId: 6,
      sectionId: 7,
      subjectId: 6,
      studentId: 9,
      enrollmentId: 9,
      studentAttendanceId: 9,
      chargeId: 9,
      teacherId: 5,
      assignmentId: 4,
      teacherAttendanceId: 5,
      payrollId: 4,
      assessmentId: 5,
      assessmentSubjectId: asSubjId,
      resultId: 35,
      budgetCategoryId: 6,
      expenseId: 5,
      productId: 7,
      movementId: 5,
    },
  };
}

export type SchoolStore = ReturnType<typeof createInitialStore>;
