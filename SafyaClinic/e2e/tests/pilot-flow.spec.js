// P7: the pilot front-desk visit, end to end, as the real roles:
// register a patient (with an allergy) → book a free time → check in → doctor starts the consultation →
// record → prescription with the allergy warning → complete visit → collect part → supervisor writes off the rest.
// Every screen gets an axe check; the key screens are then checked at 1366, 1024 and 390 px.
const { test, expect } = require('@playwright/test');
const { USERS, newSession, clickCounter, checkA11y, checkNoSidewaysScroll, recordMetric, expectMovedTo, saveScreens, loadScreens, writeResults } = require('../lib/helpers');

// Not 'serial': the screen-size test runs even when the flow reports accessibility findings.

const stamp = Date.now().toString().slice(-6);
const patient = {
    first: 'E2E',
    last: `Pilot ${stamp}`,
    phone: `010${Date.now().toString().slice(-8)}`,
};
const patientName = `${patient.first} ${patient.last}`;
const screens = {};   // name → path, for the screen-size checks

test.afterAll(() => writeResults());
test.afterEach(() => { if (Object.keys(screens).length) saveScreens(screens); });

test('pilot visit: book, check in, consult, prescribe, complete, collect, write off', async ({ browser }) => {
    const reception = await newSession(browser, USERS.reception);
    const page = reception.page;
    const clicks = clickCounter();
    let patientId;

    await test.step('Reception registers the patient (allergic to penicillin)', async () => {
        await page.goto('/Patients/Create');
        await checkA11y(page, 'Register patient');
        await page.locator('input[name="FirstName"]').fill(patient.first);
        await page.locator('input[name="LastName"]').fill(patient.last);
        await page.locator('input[name="Phones[0].PhoneNumber"]').fill(patient.phone);
        await page.locator('textarea[name="Allergies"]').fill('Penicillin');
        await page.getByRole('button', { name: 'Register Patient' }).click();
        await expectMovedTo(page, /\/Patients\/Details\/\d+/, 'Registering the patient');
        patientId = Number(page.url().match(/Details\/(\d+)/)[1]);
        screens['Patient page'] = new URL(page.url()).pathname;
        await checkA11y(page, 'Patient page');
    });

    await test.step('Reception books the first free time with the doctor', async () => {
        clicks.reset();
        await clicks.click(page.getByRole('link', { name: 'Book appointment' }));
        await expect(page.getByText(`Booking for ${patientName}`)).toBeVisible();
        screens['Appointments'] = '/Appointments';
        // A priced visit (800), so there is a balance to collect and write off later.
        const visit = page.locator('#apptType');
        const options = await visit.locator('option').allInnerTexts();
        const consultation = options.find(o => o.startsWith('General Consultation'));
        if (!consultation) throw new Error(`No "General Consultation" visit type. The list has: ${options.join(' | ')}`);
        await visit.selectOption({ label: consultation });
        await clicks.click(page.getByRole('button', { name: 'Show', exact: true }));
        await expect(page.getByText(`Booking for ${patientName}`)).toBeVisible();
        await checkA11y(page, 'Appointments');
        const slot = page.getByRole('link', { name: new RegExp(`^\\d\\d:\\d\\d with ${USERS.doctor.name}$`) }).first();
        await expect(slot, 'a free time today (none are left after about 23:30 clinic time)').toBeVisible();
        await clicks.click(slot);
        await checkA11y(page, 'Book appointment');
        await clicks.click(page.getByRole('button', { name: 'Book', exact: true }));
        await expect(page.locator('.app-day')).toContainText(patientName);
        recordMetric('Clicks to book a known patient (patient page → booked)', clicks.count);
    });

    await test.step('The patient workspace lists the booking on its Visits tab', async () => {
        // M1a: the front desk opens a patient on Visits; the Overview tab holds the details.
        await page.goto(`/Patients/Details/${patientId}`);
        await expect(page.getByRole('link', { name: 'Visits' })).toHaveAttribute('aria-current', 'page');
        await expect(page.locator('main')).toContainText(USERS.doctor.name);
        screens['Patient visits'] = `/Patients/Details/${patientId}?tab=visits`;
        screens['Patient overview'] = `/Patients/Details/${patientId}?tab=overview`;
        await page.getByRole('link', { name: 'Overview' }).click();
        await expect(page.getByRole('link', { name: 'Overview' })).toHaveAttribute('aria-current', 'page');
        await checkA11y(page, 'Patient overview');
    });

    await test.step('Patient arrives: reception checks them in (from the dashboard)', async () => {
        await page.goto('/');
        screens['Dashboard'] = '/';
        await checkA11y(page, 'Dashboard');
        clicks.reset();
        // P8a: today's list on the dashboard has the check-in button.
        await clicks.click(page.getByRole('button', { name: `Check in ${patientName}` }));
        await expect(page.locator('main')).toContainText('Waiting');
        recordMetric('Clicks from "patient arrives" to "checked in" (existing booking, from the dashboard)', clicks.count);
    });

    const doctor = await newSession(browser, USERS.doctor);
    const dpage = doctor.page;
    let recordPath;

    await test.step('Doctor sees the patient waiting and starts the consultation', async () => {
        await dpage.goto('/Reservations/Queue');
        screens['Queue'] = '/Reservations/Queue';
        await checkA11y(dpage, 'My queue');
        const row = dpage.locator('tr', { hasText: patientName });
        await expect(row).toContainText('Waiting');
        await row.getByRole('button', { name: 'Start Consultation' }).click();
        await checkA11y(dpage, 'New medical record');
        await dpage.locator('textarea[name="Diagnosis"]').fill('Acute pharyngitis');
        await dpage.locator('form:has(textarea[name="Diagnosis"]) button[type="submit"]').click();
        await expectMovedTo(dpage, /\/MedicalRecords\/Details\/\d+/, 'Saving the medical record');
        recordPath = new URL(dpage.url()).pathname;
        screens['Consultation workspace'] = recordPath;
        await expect(dpage.locator('.app-patient-header')).toContainText('Penicillin');
        await checkA11y(dpage, 'Consultation workspace');
    });

    await test.step('Doctor prescribes: the allergy warning needs "Prescribe anyway"', async () => {
        await dpage.getByRole('tab', { name: /^Prescriptions/ }).click();
        await dpage.getByRole('link', { name: 'New prescription' }).click();
        await checkA11y(dpage, 'New prescription');
        await dpage.locator('input[name="Items[0].MedicationName"]').fill('Penicillin V 500mg');
        await dpage.keyboard.press('Escape');   // close the medicine suggestions, if any
        const warning = dpage.locator('[data-allergy-confirm]');
        await expect(warning).toBeVisible();
        await expect(warning).toContainText('penicillin');
        await checkA11y(dpage, 'New prescription (allergy warning)');
        await dpage.getByRole('button', { name: 'Save Prescription' }).click();
        await expect(dpage).toHaveURL(/CreatePrescription/);   // blocked until confirmed
        await dpage.locator('[data-allergy-override]').check();
        await dpage.getByRole('button', { name: 'Save Prescription' }).click();
        await expectMovedTo(dpage, /tab=prescriptions/, 'Saving the prescription');
        await expect(dpage.getByRole('tabpanel')).toContainText('Prescription #');
        // M6a: the printout on the shared print layout, at A4 and A5. Its toolbar is not printed.
        const printUrl = await dpage.locator('a[href*="PrintPrescription"]').first().getAttribute('href');
        screens['Printout: prescription'] = printUrl;   // M8c: checked in Arabic too
        const rx = await dpage.context().newPage();
        await rx.goto(printUrl);
        await expect(rx.locator('.print-sheet')).toContainText('Prescription #');
        await checkA11y(rx, 'Prescription printout, A4');
        await rx.goto(`${printUrl}&paperSize=A5&design=modern`);
        await expect(rx.locator('.print-sheet--A5')).toBeVisible();
        await checkA11y(rx, 'Prescription printout, A5');
        await rx.emulateMedia({ media: 'print' });
        await expect(rx.locator('.print-toolbar')).toBeHidden();
        await rx.close();
    });

    await test.step('Doctor completes the visit', async () => {
        await dpage.getByRole('button', { name: 'Complete visit' }).click();
        await dpage.locator('[data-confirm-ok]').click();
        await expect(dpage).toHaveURL(/\/Reservations\/Queue/);
        await expect(dpage.locator('main')).not.toContainText(patientName);
    });

    await test.step('The doctor opens the patient on the Records tab, with the allergies in view', async () => {
        // M1b: doctors start on Records; the Lab tab lists lab requests. Both show the patient header.
        await dpage.goto(`/Patients/Details/${patientId}`);
        await expect(dpage.getByRole('link', { name: 'Records', exact: true })).toHaveAttribute('aria-current', 'page');
        await expect(dpage.locator('main')).toContainText('Acute pharyngitis');
        await expect(dpage.locator('.app-patient-header')).toContainText('Penicillin');
        screens['Patient records'] = `/Patients/Details/${patientId}?tab=records`;
        await checkA11y(dpage, 'Patient records');
        await dpage.getByRole('link', { name: 'Lab', exact: true }).click();
        await expect(dpage.getByRole('link', { name: 'Lab', exact: true })).toHaveAttribute('aria-current', 'page');
        screens['Patient lab'] = `/Patients/Details/${patientId}?tab=lab`;
        await checkA11y(dpage, 'Patient lab');
        // M3c: request a lab test, print the slip, then record a result. Changing only the status keeps the notes.
        await dpage.locator('main').getByRole('link', { name: 'Request analysis' }).click();
        await checkA11y(dpage, 'Request analysis');
        await dpage.getByRole('checkbox', { name: /Blood Test/ }).check();
        await dpage.getByRole('button', { name: 'Request selected analyses' }).click();
        await expectMovedTo(dpage, /\/Analysis\/PrintRequestSlip/, 'Requesting the analysis');
        await expect(dpage.locator('h1')).toContainText('Laboratory analysis request');
        await checkA11y(dpage, 'Lab request slip');
        screens['Printout: lab slip'] = new URL(dpage.url()).pathname + new URL(dpage.url()).search;
        await dpage.goto(`/Patients/Details/${patientId}?tab=lab`);
        await dpage.locator('main').getByRole('link', { name: /^Open\s+Blood Test/ }).first().click();
        await expect(dpage).toHaveURL(/\/Analysis\/Details\/\d+/);
        screens['Lab request'] = new URL(dpage.url()).pathname;
        screens['Lab requests list'] = '/Analysis?status=Completed';
        await dpage.getByLabel('Status', { exact: true }).selectOption('Completed');
        await dpage.getByLabel('Result notes').fill('Within normal limits');
        await dpage.getByRole('button', { name: 'Save', exact: true }).click();
        await expect(dpage.locator('#analysis-details')).toContainText('Within normal limits');
        await dpage.getByLabel('Status', { exact: true }).selectOption('InProgress');
        await dpage.getByRole('button', { name: 'Save', exact: true }).click();
        await expect(dpage.locator('#analysis-details')).toContainText('Within normal limits');
        await checkA11y(dpage, 'Lab request');
        await dpage.goto(`/Patients/Details/${patientId}?tab=lab`);
        // The old records page lands on the tab.
        await dpage.goto(`/MedicalRecords/PatientRecords?patientId=${patientId}`);
        await expect(dpage).toHaveURL(new RegExp(`/Patients/Details/${patientId}\\?tab=records`));
        // M1d: the timeline is a tab too, listing the visit and its record; the old address lands on it.
        await dpage.getByRole('link', { name: 'Timeline', exact: true }).click();
        await expect(dpage.getByRole('link', { name: 'Timeline', exact: true })).toHaveAttribute('aria-current', 'page');
        await expect(dpage.locator('.patient-timeline')).toContainText('Medical record');
        screens['Patient timeline'] = `/Patients/Details/${patientId}?tab=timeline`;
        await checkA11y(dpage, 'Patient timeline');
        await dpage.goto(`/Patients/Timeline/${patientId}`);
        await expect(dpage).toHaveURL(new RegExp(`/Patients/Details/${patientId}\\?tab=timeline`));
    });

    await test.step('Reception collects part of the balance', async () => {
        // M1c: the old payment summary address lands on the patient's Payments tab.
        await page.goto(`/Payments/PatientSummary?patientId=${patientId}`);
        await expect(page).toHaveURL(new RegExp(`/Patients/Details/${patientId}\\?tab=payments`));
        await expect(page.getByRole('link', { name: 'Payments', exact: true })).toHaveAttribute('aria-current', 'page');
        screens['Patient payments'] = `/Patients/Details/${patientId}?tab=payments`;
        screens['Patient nutrition'] = `/Patients/Details/${patientId}?tab=nutrition`;
        // M4a: the Enroll form (no packages exist in a test run yet, so it shows that message).
        screens['Enroll in a package'] = `/Nutrition/Enroll?patientId=${patientId}`;
        // M2b: the payment dashboards, checked at the three widths by the screen test (as admin).
        screens['Payment dashboard'] = '/Payments/Dashboard';
        screens['Payment dashboard, all time'] = '/Payments/Dashboard?all=true';
        // M2d: the payments report with this run's payments in it.
        screens['Payments report'] = '/Payments/Report?from=2020-01-01&to=2099-12-31&run=true';
        // M5a: the catalogue editor (as admin, at the three widths).
        screens['Catalogue: treatment types'] = '/Lookups/Catalogue?kind=Treatment';
        screens['Catalogue: injection types'] = '/Lookups/Catalogue?kind=Injection';
        screens['Catalogue: add a treatment type'] = '/Lookups/EditCatalogueItem?kind=Treatment';
        // M5b: users and permission groups (as admin, at the three widths).
        screens['Users'] = '/Users';
        screens['Add user'] = '/Users/Create';
        screens['Permission groups'] = '/PermissionGroups';
        screens['Permission group'] = '/PermissionGroups/Edit/1';
        // M5c: the Settings home, clinics (the seeded clinic is number 1) and patient sources.
        screens['Settings'] = '/Lookups';
        screens['Clinics'] = '/Clinics';
        screens['Clinic'] = '/Clinics/Details/1';
        screens['Edit clinic'] = '/Clinics/Edit/1';
        screens['Patient sources'] = '/PatientSources';
        screens['Add patient source'] = '/PatientSources/Create';
        // M5d: the clinic profile.
        screens['Clinic profile'] = '/ClinicProfile';
        // M8c: the remaining front-desk and account screens.
        screens['Patients'] = '/Patients';
        screens['Register patient'] = '/Patients/Create';
        screens['Edit patient'] = `/Patients/EditBasic/${patientId}`;
        screens['Edit medical details'] = `/Patients/EditMedical/${patientId}`;
        screens['Reservations'] = '/Reservations';
        screens['New reservation'] = `/Reservations/Create?patientId=${patientId}`;
        screens['Follow-ups'] = '/FollowUps';
        screens['Change password'] = '/Auth/ChangePassword';
        await checkA11y(page, 'Patient payments');
        // Icon fonts can add a character to a link's name, so match the end of it.
        const collect = page.locator('main').getByRole('link', { name: /Collect$/ }).first();
        try {
            await collect.waitFor({ timeout: 10_000 });
        } catch {
            const text = (await page.locator('body').innerText()).replace(/\s+/g, ' ').slice(0, 2000);
            throw new Error(`No Collect button for the completed visit. The page says: ${text}`);
        }
        await collect.click();
        await checkA11y(page, 'Collect payment');
        await page.locator('input[name="Amount"]').fill('500');
        await page.getByRole('button', { name: 'Collect payment' }).click();
        await expect(page.locator('body')).toContainText('Payment of');
        // M6c: the Payments tab offers the receipt of the payment just collected: a bilingual A5 printout.
        const receiptUrl = await page.locator('main').getByRole('link', { name: /Print receipt/ }).getAttribute('href');
        const receipt = await page.context().newPage();
        await receipt.goto(receiptUrl);
        await expect(receipt.locator('h1')).toContainText('Payment receipt');
        await expect(receipt.locator('.print-receipt-amount')).toContainText('500.00 EGP');
        await expect(receipt.locator('.print-sheet--A5')).toBeVisible();
        await checkA11y(receipt, 'Payment receipt');
        screens['Printout: receipt'] = receiptUrl;
        screens['Printout: payment history'] = receiptUrl.replace('/Receipt', '/PrintHistory');
        // M6c: the same payment's history as a printout.
        await receipt.goto(receiptUrl.replace('/Receipt', '/PrintHistory'));
        await expect(receipt.locator('h1')).toContainText('Payment history');
        await checkA11y(receipt, 'Payment history printout');
        await receipt.close();
        await expect(page.locator('main').getByRole('link', { name: /Write off balance$/ })).toHaveCount(0);   // the front desk can't write off
    });

    const supervisor = await newSession(browser, USERS.supervisor);
    const spage = supervisor.page;

    await test.step('Supervisor writes off the rest, with a reason', async () => {
        // P8a: a supervisor needs no other group to work the front desk.
        await spage.goto('/');
        await expect(spage.getByRole('link', { name: 'Book appointment' })).toBeVisible();
        await expect(spage.locator('main').getByRole('link', { name: new RegExp(`^${patientName}$`) })).toBeVisible();
        await spage.goto(`/Payments/PatientSummary?patientId=${patientId}`);
        await spage.locator('main').getByRole('link', { name: /Write off balance$/ }).first().click();
        await checkA11y(spage, 'Write off balance');
        await spage.locator('select[name="Reason"]').selectOption('Discount');
        await spage.getByRole('button', { name: 'Write off balance', exact: true }).click();
        await expect(spage.locator('body')).toContainText('written off for reservation');
        await expect(spage.locator('main')).toContainText('Written off');
        await expect(spage.locator('main').getByRole('link', { name: /Write off balance$/ })).toHaveCount(0);   // nothing left to write off
    });

    await test.step('Supervisor prints the visit history: the visit shows as written off', async () => {
        // M6b: the bilingual visit history printout; its payment state follows the Payments tab.
        await spage.goto(`/Reservations/VisitHistory?patientId=${patientId}`);
        await expect(spage.locator('h1')).toContainText('Visit history');
        await expect(spage.locator('.print-table')).toContainText('Written off');
        await checkA11y(spage, 'Visit history');
        screens['Printout: visit history'] = `/Reservations/VisitHistory?patientId=${patientId}`;
        // The old address lands on it.
        await spage.goto(`/Reservations/PatientReservationHistoryReport?patientId=${patientId}`);
        await expect(spage).toHaveURL(/\/Reservations\/VisitHistory/);
    });

    for (const s of [reception, doctor, supervisor]) await s.context.close();
});

// M4c: nutrition as Admin: create a package through the screens, enroll a patient, record week 1, then edit it.
// Editing must change week 1, not add a week (M4b, defect N1).
test('nutrition: package, enroll, record and edit a week', async ({ browser }) => {
    const admin = await newSession(browser, USERS.admin);
    const apage = admin.page;
    const packageName = `E2E Package ${stamp}`;
    let patientId;

    await test.step('Admin creates a package with one item in week 1', async () => {
        await apage.goto('/Nutrition/CreatePackage');
        await checkA11y(apage, 'New package');
        await apage.locator('input[name="PackageName"]').fill(packageName);
        await apage.locator('input[name="BasePrice"]').fill('1000');
        await apage.locator('#pkg-0-item').selectOption({ index: 1 });
        await apage.getByRole('button', { name: 'Create package' }).click();
        await expectMovedTo(apage, /\/Nutrition\/PackageDetails\/\d+/, 'Creating the package');
        screens['Nutrition package'] = new URL(apage.url()).pathname;
        screens['Nutrition packages'] = '/Nutrition/Packages';
        screens['New package'] = '/Nutrition/CreatePackage';
        await checkA11y(apage, 'Nutrition package');
    });

    await test.step('Admin enrolls a new patient', async () => {
        await apage.goto('/Patients/Create');
        await apage.locator('input[name="FirstName"]').fill('E2E');
        await apage.locator('input[name="LastName"]').fill(`Nutrition ${stamp}`);
        await apage.locator('input[name="Phones[0].PhoneNumber"]').fill(`011${Date.now().toString().slice(-8)}`);
        await apage.getByRole('button', { name: 'Register Patient' }).click();
        await expectMovedTo(apage, /\/Patients\/Details\/\d+/, 'Registering the nutrition patient');
        patientId = Number(apage.url().match(/Details\/(\d+)/)[1]);

        await apage.goto(`/Nutrition/Enroll?patientId=${patientId}`);
        const option = await apage.locator('#PackageId option', { hasText: packageName }).getAttribute('value');
        await apage.locator('#PackageId').selectOption(option);
        await apage.locator('#DoctorId').selectOption({ index: 1 });
        await apage.getByRole('button', { name: 'Enroll', exact: true }).click();
        await expectMovedTo(apage, /\/Nutrition\/EnrollmentDetails\/\d+/, 'Enrolling the patient');
        screens['Enrollment'] = new URL(apage.url()).pathname;
        await checkA11y(apage, 'Enrollment');
    });

    await test.step('Week 1 is recorded, then edited without adding a week', async () => {
        await apage.locator('main').getByRole('link', { name: /Record week 1$/ }).click();
        await checkA11y(apage, 'Record week 1 follow-up');
        await apage.locator('input[name="WeightKg"]').fill('80');
        await expect(apage.locator('#given-0-given')).toBeChecked();   // M4d: this week's item starts ticked
        await expect(apage.locator('#followup-plan')).toHaveCount(0);   // N1b: no plan for the coming weeks
        await apage.getByRole('button', { name: 'Save follow-up' }).click();
        await expectMovedTo(apage, /\/Nutrition\/EnrollmentDetails\/\d+/, 'Recording week 1');
        await expect(apage.locator('main').getByRole('link', { name: /Record week 2$/ })).toBeVisible();

        await apage.locator('main').getByRole('link', { name: /^Open\s+Week 1/ }).click();
        await expectMovedTo(apage, /\/Nutrition\/FollowUpDetails\/\d+/, 'Opening week 1');
        screens['Weekly follow-up'] = new URL(apage.url()).pathname;
        await checkA11y(apage, 'Weekly follow-up');
        await apage.locator('a[href*="/Nutrition/EditFollowUp/"]').first().click();
        await expect(apage.locator('#given-0-given')).toBeChecked();
        await apage.locator('input[name="WeightKg"]').fill('78');
        await apage.getByRole('button', { name: 'Save changes' }).click();
        await expectMovedTo(apage, /\/Nutrition\/FollowUpDetails\/\d+/, 'Saving the edited week 1');
        await expect(apage.locator('h1')).toContainText('Week 1 follow-up');
        await expect(apage.locator('#followup-measurements')).toContainText('78 kg');
        await apage.goto(screens['Enrollment']);
        await expect(apage.locator('main').getByRole('link', { name: /Record week 2$/ })).toBeVisible();   // still only week 1
        await expect(apage.locator('#enrollment-weeks .enrollment-week')).toHaveCount(1);   // N1b: only recorded weeks

        // N1b: week 1 alone has no chart yet; week 2 adds the second weight and the chart appears.
        await apage.goto(screens['Weekly follow-up']);
        await expect(apage.locator('#followup-weight')).toContainText('The chart appears after two weekly weights.');
        await apage.goto(screens['Enrollment']);
        await apage.locator('main').getByRole('link', { name: /Record week 2$/ }).click();
        screens['Record week 2'] = new URL(apage.url()).pathname + new URL(apage.url()).search;
        await checkA11y(apage, 'Record week 2 follow-up');
        await apage.locator('input[name="WeightKg"]').fill('77');
        await apage.getByRole('button', { name: 'Save follow-up' }).click();
        await expectMovedTo(apage, /\/Nutrition\/EnrollmentDetails\/\d+/, 'Recording week 2');
        await apage.locator('main').getByRole('link', { name: /^Open\s+Week 2/ }).click();
        await expectMovedTo(apage, /\/Nutrition\/FollowUpDetails\/\d+/, 'Opening week 2');
        screens['Weekly follow-up with weight chart'] = new URL(apage.url()).pathname;
        await expect(apage.locator('#followup-weight-chart svg[role="img"]')).toBeVisible();
        await expect(apage.locator('#followup-weight-chart')).toContainText('\u22121 kg since week 1');   // 78 kg to 77 kg
        await checkA11y(apage, 'Weekly follow-up with weight chart');

        await apage.goto(`/Patients/Details/${patientId}?tab=nutrition`);
        await expect(apage.locator('#nutrition-weight-chart svg[role="img"]')).toBeVisible();
        screens['Nutrition tab with weight chart'] = `/Patients/Details/${patientId}?tab=nutrition`;
        await checkA11y(apage, 'Nutrition tab with weight chart');
    });

    // N1a: the package is edited after week 1. The item given in week 1 keeps its week and item; the price changes.
    await test.step('Admin edits the package; the item given in week 1 stays locked', async () => {
        await apage.goto(screens['Nutrition package']);
        await apage.locator('main').getByRole('link', { name: 'Edit', exact: true }).click();
        await expectMovedTo(apage, /\/Nutrition\/EditPackage\/\d+/, 'Opening Edit package');
        screens['Edit package'] = new URL(apage.url()).pathname;
        await expect(apage.locator('#pkg-0-week')).toBeDisabled();
        await expect(apage.locator('#pkg-0-item')).toBeDisabled();
        await expect(apage.locator('#item-rows .package-item').first()).toContainText('Given to or planned for a patient');
        await checkA11y(apage, 'Edit package');
        await apage.locator('input[name="BasePrice"]').fill('1100');
        await apage.getByRole('button', { name: 'Save changes' }).click();
        await expectMovedTo(apage, /\/Nutrition\/PackageDetails\/\d+/, 'Saving the package');
        await expect(apage.locator('main')).toContainText('Patients following this package: 1');
    });

    await admin.context.close();
});

test('pilot screens at 1366, 1024 and 390 px', async ({ browser }) => {
    const visited = loadScreens();
    test.skip(Object.keys(visited).length === 0, 'needs the pilot visit to have run');
    const admin = await newSession(browser, USERS.admin);
    for (const width of [1366, 1024, 390]) {
        await admin.page.setViewportSize({ width, height: width === 390 ? 844 : 768 });
        for (const [name, path] of Object.entries(visited)) {
            if (isPrintout(name) && width !== 1366) continue;
            await admin.page.goto(path);
            // M7d: a picture of each screen in English (and in Arabic below), for the right-to-left checklist.
            if (width === 1366) await admin.page.screenshot({ path: screenshotPath(name, 'en'), fullPage: true });
            if (!isPrintout(name)) await checkNoSidewaysScroll(admin.page, name);
            await checkA11y(admin.page, `${name} @${width}`);
        }
    }
    await admin.context.close();
});

// M8c: printouts are paper-sized sheets laid out left to right in both languages (English left, Arabic right), so
// they get the accessibility check and a screenshot once, at full width, but no right-to-left or narrow-screen checks.
function isPrintout(name) {
    return name.startsWith('Printout: ');
}

// M7d: screenshots go with the test results (results/screens), named after the screen and the language.
function screenshotPath(name, language) {
    const file = name.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '');
    return require('node:path').join(__dirname, '..', 'results', 'screens', `${file}.${language}.png`);
}

// M7d: the same screens in Arabic, right to left: accessibility and no sideways scrolling at the three widths.
test('pilot screens in Arabic at 1366, 1024 and 390 px', async ({ browser }) => {
    const visited = loadScreens();
    test.skip(Object.keys(visited).length === 0, 'needs the pilot visit to have run');
    const admin = await newSession(browser, USERS.admin);
    const { page } = admin;
    await page.goto(Object.values(visited)[0]);
    await page.locator('.app-language-switch button').first().click();
    await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
    try {
        for (const width of [1366, 1024, 390]) {
            await page.setViewportSize({ width, height: width === 390 ? 844 : 768 });
            for (const [name, path] of Object.entries(visited)) {
                if (isPrintout(name) && width !== 1366) continue;
                await page.goto(path);
                if (width === 1366) await page.screenshot({ path: screenshotPath(name, 'ar'), fullPage: true });
                if (isPrintout(name)) {
                    await checkA11y(page, `${name} (Arabic)`);
                    continue;
                }
                await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
                await checkNoSidewaysScroll(page, `${name} (Arabic)`);
                await checkA11y(page, `${name} (Arabic) @${width}`);
            }
        }
    } finally {
        // Back to English, so a saved language preference doesn't change later runs.
        await page.goto(Object.values(visited)[0]);
        await page.locator('.app-language-switch button').first().click();
        await admin.context.close();
    }
});
