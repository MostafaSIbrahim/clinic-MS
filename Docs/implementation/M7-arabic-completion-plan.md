# M7 plan: Arabic completion

Group 4, item **M7** of the roadmap (fixes E8 and F28): every remaining screen, message and script text in English and Arabic, a right-to-left review of every workspace, and Arabic print checks.

Acceptance (from the roadmap):
- **100 % of UI text** is in the resource files, in both languages.
- **The right-to-left checklist** has passed.

**Approved 29 Nov 2026** ("approve M7") with the recommended choices: the public home page follows the language setting (Arabic by default); the component samples page stays in English; patient data stays as typed.

## What I found

| Area | Today |
|---|---|
| **Screens still in English only** | 17 staff screens have no translations at all. In order of size: <ul><li>*Reservations:* Queue, Details, Create, Edit, Index;</li><li>*Follow-ups:* Index, Book;</li><li>*Patients:* Create, Index, Edit basic, Edit medical, the registered pop-up;</li><li>*Others:* Change password, Access denied, the error page, the site readiness page, the attachment preview, and the payment line details on the dashboard.</li></ul>A scan finds about **320 untranslated texts** in views (labels, headings, buttons, hints, placeholders). The real number is higher, because text spread over several lines isn't caught |
| **Messages after an action** (the toasts) | About **195** success and error messages written in the controllers, plus about **210** error messages from the services, are shown as written: **in English** on an Arabic screen. Some service messages are **in Arabic only**, such as some in the payment service and the drug list. Messages with a value in them (*"Payment of 500.00 EGP collected."*) can't be looked up in the translations as they're built today |
| **Form checks** | The browser's own checks (*"This field is required."*, *"Please enter a valid number."*) are in English: the Arabic file for them ships with the app but isn't loaded. The server's checks on typed values (*"The value 'abc' is not valid"*) are also English only |
| **Scripts** | 4 scripts have English text written into them: the booking time guard, the patient picker, the contact forms and the payment history dialog. Most other scripts already read their text from the page |
| **Right to left** | The app's own styles already use logical sides (checked by a test since F9). Left to check: <ul><li>9 arrow and chevron icons that point the wrong way in Arabic;</li><li>tables, dialogs and the queue at phone width in Arabic;</li><li>the 18 inline styles that are left (removed in M8)</li></ul> |
| **The public home page** (`/`) | Arabic only, by design, with its own styles. The clinic's name, tagline and social links are written into the page |
| **The component samples page** | A staff-only page for checking the shared components. English only |

## Slices

| Slice | Content | Risk |
|---|---|---|
| **M7a: Front-desk screens** | Reservations (Index, Create, Edit, Details, Queue) and Follow-ups (Index, Book) in English and Arabic. They use the shared layout pieces where they don't yet: page toolbar, fields, tables that become cards on phones, status badges. A **new test** fails if any view, outside a short list of exceptions, has visible text, a placeholder, a title or an `aria-label` that isn't translated. It starts with these screens and grows with each slice. **Rules unchanged** | Medium. These are the busiest screens; the browser test already books, checks in and completes visits through them |
| **M7b: Patients, account and system screens; form checks; scripts** | <ul><li>*Patients:* Index, Create, Edit basic, Edit medical, the registered pop-up.</li><li>*Account and system:* Change password, Access denied, the error page, site readiness, the attachment preview, the dashboard's payment line details.</li><li>*Form checks:* the browser's checks load their Arabic messages on Arabic screens, and the server's messages for typed values are translated.</li><li>*Scripts:* the 4 scripts read their text from the page, translated.</li></ul>The untranslated-text test then covers every view | Low–Medium |
| **M7c: Messages** | Every success and error message from the controllers and services is a translation key, shown in the person's language. A message with a value is written as a template with placeholders (*"Payment of {0} collected."*), and the value is filled in after translating. The Arabic-only service messages get English keys with their Arabic as the translation. A **new test** reads the controllers and services and fails if a message isn't in the translations or is built in a way that can't be translated | Medium. Many files change, but only the message text |
| **M7d: Right-to-left review and Arabic print checks** | <ul><li>The browser test signs in **in Arabic** too and runs the screen check (accessibility and no sideways scrolling at 1366, 1024 and 390 px) on every screen in the list.</li><li>The directional icons mirror in Arabic.</li><li>Anything the run finds is fixed.</li><li>A short **RTL checklist** is filled in for each workspace (dashboard, appointments, queue, patient, consultation, payments, nutrition, settings, printouts), with screenshots in English and Arabic, and kept in `Docs/`.</li><li>Each printout is printed from an Arabic screen and compared with English.</li></ul> | Low. Mostly checks; fixes are small |

Each slice follows the usual flow: I implement it, you run the script, check and push. **No database changes.**

## Decisions for you

1. **The public home page.**
   - *Recommended:* **follow the language setting, Arabic by default**, with the same English/Arabic switch as the sign-in page. Its name, tagline and phones come from the clinic profile (M5d).
   - *Alternative:* keep it Arabic only, as today, and leave it out of the untranslated-text test.
2. **The component samples page** (staff only, for checking components).
   - *Recommended:* **leave it in English** and on the test's list of exceptions. It's a tool for checking components, not a clinic screen.
   - *Alternative:* translate it too.
3. **Patient data in Arabic screens.** Names, notes and drug names stay as they were typed, in whatever language. That's already how the patient screens work.
   - *Recommended:* **keep this.** Only the app's own text is translated.
   - *Alternative:* none sensible. Listed so it's an explicit choice.

## Risks

| Risk | Handling |
|---|---|
| A translated label breaks a browser test that finds buttons by their English name | The browser test runs in English by default, as today. The new Arabic run checks screens, not flows |
| A message template loses its value or gets the wrong one | The existing test that the Arabic keeps the same placeholders as the English covers the new messages. The message test checks that every template's placeholders are filled |
| Arabic text is longer or shorter and breaks a layout | The Arabic screen check at three widths in M7d catches sideways scrolling and overlaps |
| Front-desk screens change look | The same shared components as the patient workspace. Rules and actions are unchanged, and the browser test runs through them |

## Rollback

Each slice is reverted on its own by reverting its PR's merge commit.
