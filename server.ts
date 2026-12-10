import path from 'node:path';
import express, { type Request, type Response } from 'express';
import { createInitialStore, type AssessmentType } from './src/store.ts';
import {
  buildTermMarkGrid,
  formatTypeLabel,
  getBudgetDashboard,
  getClassEvaluation,
  prettyCategory,
} from './src/helpers.ts';

const app = express();
const PORT = Number(process.env.PORT) || 3000;
const HOST = '0.0.0.0';

const store = createInitialStore();
let currentUser = 'System Admin';
let isAuthenticated = false;
let activeCaptchaCode = '';
let pendingFlash: string | null = null;

function generateCaptchaSvg(): { code: string; svg: string } {
  const chars = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
  let code = '';
  for (let i = 0; i < 5; i++) {
    code += chars[Math.floor(Math.random() * chars.length)];
  }
  const lineColors = ['#94a3b8', '#e12529', '#001f3f', '#64748b'];
  let svg = '<svg xmlns="http://www.w3.org/2000/svg" width="165" height="46" viewBox="0 0 165 46">';
  svg += '<rect width="165" height="46" rx="8" fill="#f1f5f9" stroke="#cbd5e1" stroke-width="1.5"/>';
  for (let i = 0; i < 6; i++) {
    const x1 = Math.floor(Math.random() * 165);
    const y1 = Math.floor(Math.random() * 46);
    const x2 = Math.floor(Math.random() * 165);
    const y2 = Math.floor(Math.random() * 46);
    svg += `<line x1="${x1}" y1="${y1}" x2="${x2}" y2="${y2}" stroke="${lineColors[i % lineColors.length]}" stroke-width="1.2" opacity="0.45"/>`;
  }
  for (let i = 0; i < code.length; i++) {
    const x = 18 + i * 28;
    const y = 28 + Math.floor(Math.random() * 7);
    const angle = Math.floor(Math.random() * 37) - 18;
    const fill = i % 2 === 0 ? '#001f3f' : '#c62828';
    svg += `<text x="${x}" y="${y}" font-family="Consolas, monospace" font-size="24" font-weight="bold" fill="${fill}" transform="rotate(${angle} ${x} ${y})">${code[i]}</text>`;
  }
  svg += '</svg>';
  return { code, svg };
}

function consumeFlash(): string | null {
  const msg = pendingFlash;
  pendingFlash = null;
  return msg;
}

app.set('view engine', 'ejs');
app.set('views', path.join(process.cwd(), 'views'));

app.use(express.urlencoded({ extended: true }));
app.use(express.json());
app.use(express.static(path.join(process.cwd(), 'BachpanSchool', 'wwwroot')));

app.get('/health', (_req: Request, res: Response) => {
  res.json({ ok: true, status: 'online' });
});

// ========================
// ACCOUNT & PORTAL
// ========================
app.get('/Account/CaptchaImage', (_req: Request, res: Response) => {
  const { code, svg } = generateCaptchaSvg();
  activeCaptchaCode = code;
  res.setHeader('Cache-Control', 'no-store');
  res.type('image/svg+xml').send(svg);
});

app.get('/', (_req: Request, res: Response) => {
  if (isAuthenticated) {
    res.redirect('/Account/PortalOptions');
    return;
  }
  res.render('login', { error: null, username: '' });
});

app.get('/Account/PortalOptions', (_req: Request, res: Response) => {
  res.render('portal', { currentUser });
});

app.get('/Account/Login', (_req: Request, res: Response) => {
  if (isAuthenticated) {
    res.redirect('/Account/PortalOptions');
    return;
  }
  res.render('login', { error: null, username: '' });
});

app.post('/Account/Login', (req: Request, res: Response) => {
  const username = String(req.body.username || '').trim();
  const password = String(req.body.password || '').trim();
  const captchaCode = String(req.body.captchaCode || '').trim().toUpperCase();

  const expectedCaptcha = activeCaptchaCode;
  activeCaptchaCode = '';

  if (!expectedCaptcha || captchaCode !== expectedCaptcha) {
    res.status(400).render('login', {
      error: 'Invalid CAPTCHA code. Please try again.',
      username,
    });
    return;
  }

  if (!username || !password) {
    res.status(400).render('login', {
      error: 'Invalid username or password.',
      username,
    });
    return;
  }

  isAuthenticated = true;
  currentUser =
    username === 'admin' || username === 'admin@bcp2620'
      ? 'System Admin'
      : username;
  res.redirect('/Account/PortalOptions');
});

app.post('/Account/Logout', (_req: Request, res: Response) => {
  isAuthenticated = false;
  res.redirect('/Account/Login');
});

// ========================
// STUDENTS MODULE
// ========================
function getCurrentYear() {
  return store.academicYears.find((y) => y.isCurrent) ?? store.academicYears[0];
}

function getStudentRows(q?: string, classId?: number) {
  const yr = getCurrentYear();
  return store.studentEnrollments
    .filter((e) => e.academicYearId === yr.academicYearId && e.status === 'Active')
    .map((enr) => {
      const student = store.students.find((s) => s.studentId === enr.studentId)!;
      const cls = store.classes.find((c) => c.classId === enr.classId);
      const sec = store.sections.find((s) => s.sectionId === enr.sectionId);
      return {
        ...student,
        rollNumber: enr.rollNumber,
        classId: enr.classId,
        className: cls?.className ?? '—',
        sectionName: sec?.sectionName ?? '—',
      };
    })
    .filter((row) => {
      if (classId && row.classId !== classId) return false;
      if (q) {
        const needle = q.toLowerCase();
        return (
          row.fullName.toLowerCase().includes(needle) ||
          row.admissionNumber.toLowerCase().includes(needle) ||
          row.fatherName.toLowerCase().includes(needle)
        );
      }
      return true;
    })
    .sort((a, b) => a.rollNumber - b.rollNumber);
}

app.get(['/Students', '/Students/Home', '/Students/Home/Index'], (_req: Request, res: Response) => {
  const currentYear = getCurrentYear();
  const activeStudents = store.studentEnrollments.filter(
    (e) => e.academicYearId === currentYear.academicYearId && e.status === 'Active'
  ).length;
  const yearCharges = store.studentCharges.filter((c) => c.academicYearId === currentYear.academicYearId);
  const feesExpected = yearCharges.reduce((acc, c) => acc + c.amount, 0);
  const feesCollected = yearCharges.reduce((acc, c) => acc + c.paidAmount, 0);
  const presentToday = store.studentAttendances.filter((a) => a.status === 'Present').length;

  res.render('students', {
    title: 'Student Dashboard',
    tab: 'dashboard',
    currentUser,
    flash: consumeFlash(),
    currentYear,
    academicYears: store.academicYears,
    classes: store.classes,
    sections: store.sections,
    studentRows: [],
    attendanceRows: [],
    chargeRows: [],
    query: {},
    stats: {
      activeStudents,
      classesCount: store.classes.length,
      sectionsCount: store.sections.length,
      feesExpected,
      feesCollected,
      presentToday,
    },
  });
});

app.get(['/Students/Students', '/Students/Students/Index'], (req: Request, res: Response) => {
  const q = typeof req.query.q === 'string' ? req.query.q.trim() : '';
  const classId = req.query.classId ? Number(req.query.classId) : undefined;
  res.render('students', {
    title: 'All Students',
    tab: 'students',
    currentUser,
    flash: consumeFlash(),
    currentYear: getCurrentYear(),
    academicYears: store.academicYears,
    classes: store.classes,
    sections: store.sections,
    studentRows: getStudentRows(q, classId),
    attendanceRows: [],
    chargeRows: [],
    query: { q, classId: classId ?? '' },
    stats: {},
  });
});

app.get('/Students/Students/Create', (_req: Request, res: Response) => {
  res.render('students', {
    title: 'New Admission',
    tab: 'create',
    currentUser,
    flash: consumeFlash(),
    currentYear: getCurrentYear(),
    academicYears: store.academicYears,
    classes: store.classes,
    sections: store.sections,
    studentRows: [],
    attendanceRows: [],
    chargeRows: [],
    query: {},
    stats: {},
  });
});

app.post('/Students/Students/Create', (req: Request, res: Response) => {
  const yr = getCurrentYear();
  const fullName = String(req.body.fullName || '').trim();
  const fatherName = String(req.body.fatherName || '').trim();
  const gender = req.body.gender === 'Male' ? 'Male' : 'Female';
  const dateOfBirth = String(req.body.dateOfBirth || '2018-01-15');
  const phone = String(req.body.phone || '').trim();
  const sectionId = Number(req.body.sectionId);
  const sec = store.sections.find((s) => s.sectionId === sectionId) ?? store.sections[0];

  const studentId = store.nextIds.studentId++;
  const admissionNumber = `BS-2025-${String(studentId).padStart(3, '0')}`;

  store.students.push({
    studentId,
    admissionNumber,
    fullName,
    fatherName,
    gender,
    dateOfBirth,
    phone,
    currentStatus: 'Active',
  });

  const existingInClass = store.studentEnrollments.filter(
    (e) => e.academicYearId === yr.academicYearId && e.classId === sec.classId
  );
  const nextRoll = existingInClass.length > 0
    ? Math.max(...existingInClass.map((e) => e.rollNumber)) + 1
    : sec.classId * 100 + 1;

  store.studentEnrollments.push({
    enrollmentId: store.nextIds.enrollmentId++,
    studentId,
    academicYearId: yr.academicYearId,
    classId: sec.classId,
    sectionId: sec.sectionId,
    rollNumber: nextRoll,
    status: 'Active',
  });

  store.studentAttendances.push({
    attendanceId: store.nextIds.studentAttendanceId++,
    studentId,
    classId: sec.classId,
    sectionId: sec.sectionId,
    date: new Date().toISOString().slice(0, 10),
    status: 'Present',
  });

  pendingFlash = `Admitted ${fullName} (${admissionNumber}) successfully.`;
  res.redirect('/Students/Students');
});

app.get(['/Students/StudentAttendances', '/Students/StudentAttendances/Mark'], (_req: Request, res: Response) => {
  const studentRows = getStudentRows();
  const attendanceRows = studentRows.map((s) => {
    const rec = store.studentAttendances.find((a) => a.studentId === s.studentId);
    return {
      ...s,
      date: rec?.date ?? new Date().toISOString().slice(0, 10),
      status: rec?.status ?? 'Present',
    };
  });

  res.render('students', {
    title: 'Student Attendance',
    tab: 'attendance',
    currentUser,
    flash: consumeFlash(),
    currentYear: getCurrentYear(),
    academicYears: store.academicYears,
    classes: store.classes,
    sections: store.sections,
    studentRows: [],
    attendanceRows,
    chargeRows: [],
    query: {},
    stats: {},
  });
});

app.post('/Students/StudentAttendances/Mark', (req: Request, res: Response) => {
  const today = new Date().toISOString().slice(0, 10);
  for (const s of store.students) {
    const val = req.body[`status_${s.studentId}`];
    if (val === 'Present' || val === 'Absent' || val === 'Leave') {
      const rec = store.studentAttendances.find((a) => a.studentId === s.studentId);
      if (rec) {
        rec.status = val;
        rec.date = today;
      }
    }
  }
  pendingFlash = 'Student attendance saved.';
  res.redirect('/Students/StudentAttendances');
});

app.get('/Students/StudentCharges', (_req: Request, res: Response) => {
  const yr = getCurrentYear();
  const chargeRows = store.studentCharges
    .filter((c) => c.academicYearId === yr.academicYearId)
    .map((c) => {
      const student = store.students.find((s) => s.studentId === c.studentId);
      const enr = store.studentEnrollments.find((e) => e.studentId === c.studentId && e.academicYearId === yr.academicYearId);
      const cls = store.classes.find((cl) => cl.classId === enr?.classId);
      return {
        ...c,
        studentName: student?.fullName ?? 'Student',
        className: cls?.className ?? '—',
      };
    });

  res.render('students', {
    title: 'Fees & Charges',
    tab: 'charges',
    currentUser,
    flash: consumeFlash(),
    currentYear: yr,
    academicYears: store.academicYears,
    classes: store.classes,
    sections: store.sections,
    studentRows: [],
    attendanceRows: [],
    chargeRows,
    query: {},
    stats: {},
  });
});

app.post('/Students/StudentCharges/Pay/:chargeId', (req: Request, res: Response) => {
  const chargeId = Number(req.params.chargeId);
  const charge = store.studentCharges.find((c) => c.chargeId === chargeId);
  if (charge) {
    charge.paidAmount = charge.amount;
    charge.status = 'Paid';
    pendingFlash = `Recorded fee payment of Rs. ${charge.amount.toLocaleString()}.`;
  }
  res.redirect('/Students/StudentCharges');
});

app.post('/Students/StudentCharges/GenerateFees', (_req: Request, res: Response) => {
  const yr = getCurrentYear();
  let created = 0;
  for (const enr of store.studentEnrollments.filter((e) => e.academicYearId === yr.academicYearId && e.status === 'Active')) {
    const exists = store.studentCharges.some(
      (c) => c.studentId === enr.studentId && c.academicYearId === yr.academicYearId && c.monthLabel === 'June 2025'
    );
    if (!exists) {
      const cls = store.classes.find((c) => c.classId === enr.classId);
      store.studentCharges.push({
        chargeId: store.nextIds.chargeId++,
        studentId: enr.studentId,
        academicYearId: yr.academicYearId,
        title: 'Monthly Tuition Fee',
        monthLabel: 'June 2025',
        amount: cls?.monthlyFee ?? 3500,
        paidAmount: 0,
        dueDate: '2025-06-10',
        status: 'Unpaid',
      });
      created++;
    }
  }
  pendingFlash = created > 0 ? `Generated ${created} June 2025 tuition fee challan(s).` : 'June 2025 fees were already generated.';
  res.redirect('/Students/StudentCharges');
});

app.get(['/Students/Classes', '/Students/AcademicYears', '/Students/Sections'], (_req: Request, res: Response) => {
  res.render('students', {
    title: 'Classes & Academic Setup',
    tab: 'classes',
    currentUser,
    flash: consumeFlash(),
    currentYear: getCurrentYear(),
    academicYears: store.academicYears,
    classes: store.classes,
    sections: store.sections,
    studentRows: [],
    attendanceRows: [],
    chargeRows: [],
    query: {},
    stats: {},
  });
});

app.post('/Students/Classes/Create', (req: Request, res: Response) => {
  const className = String(req.body.className || '').trim();
  const monthlyFee = Number(req.body.monthlyFee) || 4000;
  const sectionName = String(req.body.sectionName || 'A').trim();
  if (className) {
    const classId = store.nextIds.classId++;
    store.classes.push({
      classId,
      className,
      displayOrder: store.classes.length + 1,
      monthlyFee,
    });
    store.sections.push({
      sectionId: store.nextIds.sectionId++,
      classId,
      sectionName: sectionName || 'A',
    });
    pendingFlash = `Added class "${className}" with section "${sectionName || 'A'}".`;
  }
  res.redirect('/Students/Classes');
});

app.get('/Students/StudentPromotion', (_req: Request, res: Response) => {
  res.render('students', {
    title: 'Student Promotion',
    tab: 'promotion',
    currentUser,
    flash: consumeFlash(),
    currentYear: getCurrentYear(),
    academicYears: store.academicYears,
    classes: store.classes,
    sections: store.sections,
    studentRows: getStudentRows(),
    attendanceRows: [],
    chargeRows: [],
    query: {},
    stats: {},
  });
});

// ========================
// TEACHERS MODULE
// ========================
app.get(['/Teachers', '/Teachers/Teachers', '/Teachers/Teachers/Index'], (_req: Request, res: Response) => {
  res.render('teachers', {
    title: 'Teacher Management',
    tab: 'list',
    currentUser,
    flash: consumeFlash(),
    teachers: store.teachers,
    attendanceRows: [],
    assignmentRows: [],
    payrollRows: [],
    classes: store.classes,
    sections: store.sections,
    subjects: store.subjects,
  });
});

app.get('/Teachers/Teachers/Create', (_req: Request, res: Response) => {
  res.render('teachers', {
    title: 'Add Teacher',
    tab: 'create',
    currentUser,
    flash: consumeFlash(),
    teachers: store.teachers,
    attendanceRows: [],
    assignmentRows: [],
    payrollRows: [],
    classes: store.classes,
    sections: store.sections,
    subjects: store.subjects,
  });
});

app.post('/Teachers/Teachers/Create', (req: Request, res: Response) => {
  const fullName = String(req.body.fullName || '').trim();
  const email = String(req.body.email || '').trim();
  const phone = String(req.body.phone || '').trim();
  const qualification = String(req.body.qualification || '').trim();
  const specialization = String(req.body.specialization || '').trim();
  const monthlySalary = Number(req.body.monthlySalary) || 35000;

  if (fullName) {
    const teacherId = store.nextIds.teacherId++;
    store.teachers.push({
      teacherId,
      fullName,
      email,
      phone,
      qualification,
      specialization,
      joiningDate: new Date().toISOString().slice(0, 10),
      monthlySalary,
      currentStatus: 'Active',
    });
    store.teacherAttendances.push({
      attendanceId: store.nextIds.teacherAttendanceId++,
      teacherId,
      date: new Date().toISOString().slice(0, 10),
      status: 'Present',
    });
    store.teacherPayrolls.push({
      payrollId: store.nextIds.payrollId++,
      teacherId,
      academicYearId: getCurrentYear().academicYearId,
      monthLabel: 'May 2025',
      basicSalary: monthlySalary,
      allowances: 0,
      deductions: 0,
      netSalary: monthlySalary,
      status: 'Pending',
    });
    pendingFlash = `Added teacher "${fullName}".`;
  }
  res.redirect('/Teachers/Teachers');
});

app.post('/Teachers/Teachers/Toggle/:teacherId', (req: Request, res: Response) => {
  const teacherId = Number(req.params.teacherId);
  const t = store.teachers.find((x) => x.teacherId === teacherId);
  if (t) {
    t.currentStatus = t.currentStatus === 'Active' ? 'Inactive' : 'Active';
    pendingFlash = `${t.fullName} marked as ${t.currentStatus}.`;
  }
  res.redirect('/Teachers/Teachers');
});

app.get('/Teachers/TeacherAttendances', (_req: Request, res: Response) => {
  const attendanceRows = store.teachers.map((t) => {
    const rec = store.teacherAttendances.find((a) => a.teacherId === t.teacherId);
    return {
      teacherId: t.teacherId,
      fullName: t.fullName,
      specialization: t.specialization,
      date: rec?.date ?? new Date().toISOString().slice(0, 10),
      status: rec?.status ?? 'Present',
    };
  });
  res.render('teachers', {
    title: 'Teacher Attendance',
    tab: 'attendance',
    currentUser,
    flash: consumeFlash(),
    teachers: store.teachers,
    attendanceRows,
    assignmentRows: [],
    payrollRows: [],
    classes: store.classes,
    sections: store.sections,
    subjects: store.subjects,
  });
});

app.post('/Teachers/TeacherAttendances/Mark', (req: Request, res: Response) => {
  const today = new Date().toISOString().slice(0, 10);
  for (const t of store.teachers) {
    const val = req.body[`status_${t.teacherId}`];
    if (val === 'Present' || val === 'Absent' || val === 'Leave') {
      const rec = store.teacherAttendances.find((a) => a.teacherId === t.teacherId);
      if (rec) {
        rec.status = val;
        rec.date = today;
      }
    }
  }
  pendingFlash = 'Teacher attendance updated.';
  res.redirect('/Teachers/TeacherAttendances');
});

app.get('/Teachers/TeacherAssignments', (_req: Request, res: Response) => {
  const assignmentRows = store.teacherAssignments.map((a) => {
    const t = store.teachers.find((x) => x.teacherId === a.teacherId);
    const c = store.classes.find((x) => x.classId === a.classId);
    const s = store.sections.find((x) => x.sectionId === a.sectionId);
    const sub = store.subjects.find((x) => x.subjectId === a.subjectId);
    return {
      teacherName: t?.fullName ?? '—',
      className: c?.className ?? '—',
      sectionName: s?.sectionName ?? '—',
      subjectName: sub?.subjectName ?? '—',
    };
  });
  res.render('teachers', {
    title: 'Teacher Assignments',
    tab: 'assignments',
    currentUser,
    flash: consumeFlash(),
    teachers: store.teachers,
    attendanceRows: [],
    assignmentRows,
    payrollRows: [],
    classes: store.classes,
    sections: store.sections,
    subjects: store.subjects,
  });
});

app.post('/Teachers/TeacherAssignments/Create', (req: Request, res: Response) => {
  const teacherId = Number(req.body.teacherId);
  const sectionId = Number(req.body.sectionId);
  const subjectId = Number(req.body.subjectId);
  const sec = store.sections.find((s) => s.sectionId === sectionId);
  if (sec && teacherId && subjectId) {
    store.teacherAssignments.push({
      assignmentId: store.nextIds.assignmentId++,
      teacherId,
      classId: sec.classId,
      sectionId,
      subjectId,
      academicYearId: getCurrentYear().academicYearId,
    });
    pendingFlash = 'Teacher class/subject assignment saved.';
  }
  res.redirect('/Teachers/TeacherAssignments');
});

app.get('/Teachers/TeacherPayrolls', (_req: Request, res: Response) => {
  const payrollRows = store.teacherPayrolls.map((p) => {
    const t = store.teachers.find((x) => x.teacherId === p.teacherId);
    return { ...p, teacherName: t?.fullName ?? '—' };
  });
  res.render('teachers', {
    title: 'Teacher Payroll',
    tab: 'payroll',
    currentUser,
    flash: consumeFlash(),
    teachers: store.teachers,
    attendanceRows: [],
    assignmentRows: [],
    payrollRows,
    classes: store.classes,
    sections: store.sections,
    subjects: store.subjects,
  });
});

app.post('/Teachers/TeacherPayrolls/MarkPaid/:payrollId', (req: Request, res: Response) => {
  const payrollId = Number(req.params.payrollId);
  const payroll = store.teacherPayrolls.find((p) => p.payrollId === payrollId);
  if (payroll && payroll.status !== 'Paid') {
    const teacher = store.teachers.find((t) => t.teacherId === payroll.teacherId);
    payroll.status = 'Paid';
    payroll.paidDate = new Date().toISOString().slice(0, 10);
    store.expenses.push({
      expenseId: store.nextIds.expenseId++,
      academicYearId: payroll.academicYearId,
      budgetCategoryId: 1,
      description: `Teacher Payroll - ${payroll.monthLabel} (${teacher?.fullName ?? 'Teacher'})`,
      amount: payroll.netSalary,
      expenseDate: payroll.paidDate,
      isActivity: false,
      source: 'PAYROLL',
    });
    pendingFlash = `Marked ${teacher?.fullName ?? 'Teacher'} salary Paid and synced to Budget.`;
  }
  res.redirect('/Teachers/TeacherPayrolls');
});

// ========================
// EXAMINATION MODULE
// ========================
function enrichAssessments(list: typeof store.assessments) {
  return list.map((a) => ({
    ...a,
    yearName:
      store.academicYears.find((y) => y.academicYearId === a.academicYearId)?.yearName ?? '—',
  }));
}

app.get(['/Examination', '/Examination/Assessment/Dashboard'], (_req: Request, res: Response) => {
  const examCount = store.assessments.filter((a) => a.assessmentType !== 'MONTHLY_TEST').length;
  const assessmentCount = store.assessments.filter((a) => a.assessmentType === 'MONTHLY_TEST').length;
  res.render('exam', {
    title: 'Examination Dashboard',
    tab: 'dashboard',
    currentUser,
    flash: consumeFlash(),
    examCount,
    assessmentCount,
    selectedTerm: '',
    listAssessments: [],
    assessments: store.assessments,
    classes: store.classes,
    selectedClassId: 3,
    grid: null,
    evalData: null,
    formatTypeLabel,
  });
});

app.get('/Examination/Assessment/Exams', (_req: Request, res: Response) => {
  const list = enrichAssessments(store.assessments.filter((a) => a.assessmentType !== 'MONTHLY_TEST'));
  res.render('exam', {
    title: 'Exams',
    tab: 'exams',
    currentUser,
    flash: consumeFlash(),
    examCount: list.length,
    assessmentCount: 0,
    selectedTerm: '',
    listAssessments: list,
    assessments: store.assessments,
    classes: store.classes,
    selectedClassId: 3,
    grid: null,
    evalData: null,
    formatTypeLabel,
  });
});

app.get('/Examination/Assessment/Assessments', (_req: Request, res: Response) => {
  const list = enrichAssessments(store.assessments.filter((a) => a.assessmentType === 'MONTHLY_TEST'));
  res.render('exam', {
    title: 'Monthly Assessments',
    tab: 'assessments',
    currentUser,
    flash: consumeFlash(),
    examCount: 0,
    assessmentCount: list.length,
    selectedTerm: '',
    listAssessments: list,
    assessments: store.assessments,
    classes: store.classes,
    selectedClassId: 3,
    grid: null,
    evalData: null,
    formatTypeLabel,
  });
});

app.get('/Examination/Assessment/History', (_req: Request, res: Response) => {
  const list = enrichAssessments([...store.assessments].sort((a, b) => b.assessmentDate.localeCompare(a.assessmentDate)));
  res.render('exam', {
    title: 'Assessment History',
    tab: 'history',
    currentUser,
    flash: consumeFlash(),
    examCount: 0,
    assessmentCount: list.length,
    selectedTerm: '',
    listAssessments: list,
    assessments: store.assessments,
    classes: store.classes,
    selectedClassId: 3,
    grid: null,
    evalData: null,
    formatTypeLabel,
  });
});

app.get('/Examination/Assessment/Index', (req: Request, res: Response) => {
  const viewTerm = typeof req.query.viewTerm === 'string' ? (req.query.viewTerm as AssessmentType) : undefined;
  let assessmentId = req.query.assessmentId ? Number(req.query.assessmentId) : undefined;

  if (!assessmentId && viewTerm) {
    assessmentId = store.assessments.find((a) => a.assessmentType === viewTerm)?.assessmentId;
  }
  const selectedAssessment =
    store.assessments.find((a) => a.assessmentId === assessmentId) ?? store.assessments[0];
  const selectedClassId = req.query.classId ? Number(req.query.classId) : 3;

  const grid = buildTermMarkGrid(store, selectedAssessment.assessmentId, selectedClassId);

  res.render('exam', {
    title: selectedAssessment.assessmentName,
    tab: 'grid',
    currentUser,
    flash: consumeFlash(),
    examCount: 0,
    assessmentCount: 0,
    selectedTerm: selectedAssessment.assessmentType,
    listAssessments: [],
    assessments: store.assessments,
    classes: store.classes,
    selectedClassId,
    grid,
    evalData: null,
    formatTypeLabel,
  });
});

app.post('/Examination/Assessment/SaveTermGrid', (req: Request, res: Response) => {
  const assessmentId = Number(req.body.assessmentId);
  const classId = Number(req.body.classId);

  for (const [key, rawVal] of Object.entries(req.body)) {
    if (!key.startsWith('mark_')) continue;
    const [, sIdStr, subjIdStr] = key.split('_');
    const studentId = Number(sIdStr);
    const subjectId = Number(subjIdStr);
    const trimmed = String(rawVal ?? '').trim();
    if (trimmed === '') continue;

    const marks = Math.max(0, Number(trimmed) || 0);
    const existing = store.assessmentResults.find(
      (r) => r.assessmentId === assessmentId && r.studentId === studentId && r.subjectId === subjectId
    );
    if (existing) {
      existing.obtainedMarks = marks;
    } else {
      store.assessmentResults.push({
        resultId: store.nextIds.resultId++,
        assessmentId,
        studentId,
        subjectId,
        obtainedMarks: marks,
      });
    }
  }

  pendingFlash = 'Exam marks saved and grades recalculated.';
  res.redirect(`/Examination/Assessment/Index?assessmentId=${assessmentId}&classId=${classId}`);
});

app.get('/Examination/Assessment/Create', (_req: Request, res: Response) => {
  res.render('exam', {
    title: 'Create Assessment',
    tab: 'create',
    currentUser,
    flash: consumeFlash(),
    examCount: 0,
    assessmentCount: 0,
    selectedTerm: '',
    listAssessments: [],
    assessments: store.assessments,
    classes: store.classes,
    selectedClassId: 3,
    grid: null,
    evalData: null,
    formatTypeLabel,
  });
});

app.post('/Examination/Assessment/Create', (req: Request, res: Response) => {
  const assessmentName = String(req.body.assessmentName || '').trim();
  const assessmentType = (req.body.assessmentType || 'MONTHLY_TEST') as AssessmentType;
  const assessmentDate = String(req.body.assessmentDate || new Date().toISOString().slice(0, 10));
  const defaultTotalMarks = Number(req.body.defaultTotalMarks) || 50;

  if (assessmentName) {
    const assessmentId = store.nextIds.assessmentId++;
    store.assessments.push({
      assessmentId,
      academicYearId: getCurrentYear().academicYearId,
      assessmentName,
      assessmentType,
      assessmentDate,
      isLocked: false,
    });
    for (const cs of store.classSubjects) {
      store.assessmentSubjects.push({
        assessmentSubjectId: store.nextIds.assessmentSubjectId++,
        assessmentId,
        classId: cs.classId,
        subjectId: cs.subjectId,
        totalMarks: defaultTotalMarks,
      });
    }
    pendingFlash = `Created assessment "${assessmentName}".`;
    res.redirect(`/Examination/Assessment/Index?assessmentId=${assessmentId}&classId=3`);
    return;
  }
  res.redirect('/Examination/Assessment/Dashboard');
});

app.post('/Examination/Assessment/Delete/:assessmentId', (req: Request, res: Response) => {
  const assessmentId = Number(req.params.assessmentId);
  const idx = store.assessments.findIndex((a) => a.assessmentId === assessmentId);
  if (idx >= 0) {
    const removed = store.assessments.splice(idx, 1)[0];
    pendingFlash = `Deleted "${removed.assessmentName}".`;
  }
  res.redirect('/Examination/Assessment/History');
});

app.get('/Examination/Assessment/Evaluation', (req: Request, res: Response) => {
  const assessmentId = req.query.assessmentId ? Number(req.query.assessmentId) : undefined;
  const evalData = getClassEvaluation(store, assessmentId);
  res.render('exam', {
    title: 'Class Evaluation',
    tab: 'evaluation',
    currentUser,
    flash: consumeFlash(),
    examCount: 0,
    assessmentCount: 0,
    selectedTerm: '',
    listAssessments: [],
    assessments: store.assessments,
    classes: store.classes,
    selectedClassId: 3,
    grid: null,
    evalData,
    formatTypeLabel,
  });
});

// ========================
// BUDGET MODULE
// ========================
app.get(['/Budget', '/Budget/Home', '/Budget/Home/Index'], (req: Request, res: Response) => {
  const yearId = req.query.academicYearId ? Number(req.query.academicYearId) : undefined;
  const dash = getBudgetDashboard(store, yearId);
  res.render('budget', {
    title: 'Budget Overview',
    tab: 'overview',
    currentUser,
    flash: consumeFlash(),
    dash,
    categoryFilter: '',
    expensesList: [],
    categories: [],
    productsList: [],
  });
});

app.get('/Budget/Home/SetTotal', (_req: Request, res: Response) => {
  const dash = getBudgetDashboard(store);
  res.render('budget', {
    title: 'Total School Budget',
    tab: 'setTotal',
    currentUser,
    flash: consumeFlash(),
    dash,
    categoryFilter: '',
    expensesList: [],
    categories: [],
    productsList: [],
  });
});

app.post('/Budget/Home/SetTotal', (req: Request, res: Response) => {
  const yr = getCurrentYear();
  const openingBalance = Math.max(0, Number(req.body.openingBalance) || 0);
  const otherFunds = Math.max(0, Number(req.body.otherFunds) || 0);
  let cfg = store.yearBudgetConfigs.find((c) => c.academicYearId === yr.academicYearId);
  if (!cfg) {
    cfg = { academicYearId: yr.academicYearId, openingBalance, otherFunds, openingBalanceSet: true };
    store.yearBudgetConfigs.push(cfg);
  } else {
    cfg.openingBalance = openingBalance;
    cfg.otherFunds = otherFunds;
    cfg.openingBalanceSet = true;
  }
  pendingFlash = 'Updated total school budget funds.';
  res.redirect('/Budget/Home');
});

app.get('/Budget/Expenses', (_req: Request, res: Response) => {
  const dash = getBudgetDashboard(store);
  const expensesList = store.expenses
    .filter((e) => e.academicYearId === dash.activeYear.academicYearId)
    .sort((a, b) => b.expenseDate.localeCompare(a.expenseDate))
    .map((e) => ({
      ...e,
      categoryLabel: prettyCategory(
        store.budgetCategories.find((c) => c.budgetCategoryId === e.budgetCategoryId)?.categoryName ?? 'General'
      ),
    }));
  const categories = store.budgetCategories.map((c) => ({
    ...c,
    label: prettyCategory(c.categoryName),
  }));

  res.render('budget', {
    title: 'Expenses',
    tab: 'expenses',
    currentUser,
    flash: consumeFlash(),
    dash,
    categoryFilter: '',
    expensesList,
    categories,
    productsList: [],
  });
});

app.post('/Budget/Expenses/Create', (req: Request, res: Response) => {
  const dash = getBudgetDashboard(store);
  const budgetCategoryId = Number(req.body.budgetCategoryId) || 1;
  const description = String(req.body.description || '').trim();
  const amount = Math.max(1, Number(req.body.amount) || 0);
  const expenseDate = String(req.body.expenseDate || new Date().toISOString().slice(0, 10));

  if (description && amount > 0) {
    store.expenses.push({
      expenseId: store.nextIds.expenseId++,
      academicYearId: dash.activeYear.academicYearId,
      budgetCategoryId,
      description,
      amount,
      expenseDate,
      isActivity: budgetCategoryId === 4,
    });
    pendingFlash = `Recorded expense of Rs. ${amount.toLocaleString()}.`;
  }
  res.redirect('/Budget/Expenses');
});

app.get(['/Budget/Products', '/Budget/Stock/LowStock'], (req: Request, res: Response) => {
  const isLowStock = req.path.endsWith('/LowStock');
  const categoryFilter = typeof req.query.category === 'string' ? req.query.category.toUpperCase() : '';
  const productsList = store.products.filter((p) => {
    if (isLowStock) return p.stockQty <= p.reorderLevel;
    if (categoryFilter) return p.category === categoryFilter;
    return true;
  });

  res.render('budget', {
    title: isLowStock ? 'Low Stock Alerts' : 'School Stock',
    tab: isLowStock ? 'lowstock' : 'products',
    currentUser,
    flash: consumeFlash(),
    dash: getBudgetDashboard(store),
    categoryFilter,
    expensesList: [],
    categories: [],
    productsList,
  });
});

app.post('/Budget/Stock/Restock/:productId', (req: Request, res: Response) => {
  const productId = Number(req.params.productId);
  const prod = store.products.find((p) => p.productId === productId);
  if (prod) {
    prod.stockQty += 10;
    store.stockMovements.push({
      movementId: store.nextIds.movementId++,
      productId,
      type: 'IN',
      quantity: 10,
      note: 'Quick restock (+10)',
      date: new Date().toISOString().slice(0, 10),
    });
    pendingFlash = `Restocked ${prod.productName} (+10 units).`;
  }
  res.redirect('/Budget/Products');
});

app.listen(PORT, HOST, () => {
  console.log(`Bachpan School Portal listening at http://${HOST}:${PORT}`);
});
