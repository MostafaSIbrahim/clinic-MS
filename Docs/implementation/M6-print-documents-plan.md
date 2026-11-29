# M6 plan: print documents

Group 4, item **M6** of the roadmap (fixes F27 and F28 for printouts): the prescription, the lab slip, the patient's visit history and the payment history on **one shared print stylesheet**, bilingual.

**Approved 29 Nov 2026** ("approve M6") with the recommended choices:
- a payment receipt in M6c;
- the visit history in the *More* menu and on the Visits tab;
- every printout bilingual.

## What I found

| Document | Today |
|---|---|
| **Prescription** (`MedicalRecords/PrintPrescription`) | Bilingual since M3b, clinic profile since M5d. A4, A5 and Letter, three designs. About 90 lines of its own styles inside the page, with **15 hard-coded colours** instead of the design tokens. Found while implementing M6a: **its page set-up line is invalid** (`size: (A4,Letter)`), so the browser ignores it and prints on its own default paper, even when A5 is chosen |
| **Lab slip** (`Analysis/PrintRequestSlip`) | Bilingual since M3c, clinic profile since M5d. Its own small set of styles, with 2 hard-coded colours. Prints on A4 only, by the browser's default margins |
| **Reservation history report** (`Reservations/PatientReservationHistoryReport`, from the patient's *More* menu) | **Arabic only and written into the page**, so it can't be translated and ignores the language setting. It has: <ul><li>6 hard-coded colours and an inline style;</li><li>no clinic details;</li><li>the **server's clock** for the print date, not clinic time;</li><li>the status shown as the raw database name;</li><li>only *paid* or *pending* for payment, so a written-off or free visit shows as *pending*;</li><li>Arabic error messages written in the controller</li></ul> |
| **Payment history** (the dialog on the Payments tab, M2c) | On screen only. **There is no way to print it**, for example for a patient's complaint or a supervisor's review |
| **Shared print rules** | Five separate `@media print` blocks in `site.css`, each hiding a different part of the screen; each document repeats its own page set-up, print button and *Back* links |

## Slices

| Slice | Content | Risk |
|---|---|---|
| **M6a: One print layout and stylesheet** | A shared print layout (`_PrintLayout`) gives every document the same parts: <ul><li>the page head;</li><li>the clinic header (M5d);</li><li>a toolbar that doesn't print, with *Print*, *Back* and, where offered, the paper size;</li><li>the page set-up (`@page` size and margins).</li></ul>A new `print.css` uses the design tokens only. The prescription and the lab slip move onto it, **looking as they do today**: A4 and A5 and the three designs are kept, and the lab slip gains A5. The hard-coded colours go. The five `@media print` blocks in `site.css` become one | Medium. The prescription is the most-printed page, so it's checked at A4 and A5, in each design, from an English and from an Arabic screen |
| **M6b: Visit history report** | The reservation history report is rebuilt on the print layout. It's renamed **Visit history** and is bilingual like the other printouts. It shows: <ul><li>the clinic header and the patient's details (number, name, phone, age);</li><li>each visit's date and time in clinic time, its visit type, clinic and doctor;</li><li>the visit status, translated;</li><li>the **payment state, worked out as on the Payments tab**: paid, balance due (with the amount), written off, free, or not charged for a cancelled visit.</li></ul>An optional date range is added, and a total line. The controller's messages become English with translations | Low. It's read-only |
| **M6c: Printable payment history and receipt** | A *Print* button on the payment history dialog opens a bilingual **Payment history** printout. It shows: <ul><li>the clinic header and the patient;</li><li>the payment's visit, original and current amounts, and status;</li><li>every change, newest first, with who made it and why.</li></ul>A *Print receipt* button on each payment and after collecting opens a bilingual A5 **receipt**. Both use the same permission as the dialog (*Payments.View*) | Low. It's read-only |

Each slice follows the usual flow: I implement it, you run the script, check and push. **No database changes.**

## Decisions (approved)

1. **A payment receipt.** Added in M6c: a *Print receipt* button on each payment on the Payments tab and after collecting. The receipt shows the clinic header, the patient, the visit, the amount paid, the date, who collected it and the payment number, bilingual, on A5.
2. **Where the visit history is offered.** It stays in the patient's *More* menu, opened in a new tab as today, and is added to the Visits tab's toolbar.
3. **Printing language.** Every printout is bilingual (English and Arabic side by side), as the prescription and lab slip already are, whatever the language of the person printing.

## Risks

| Risk | Handling |
|---|---|
| A printout changes size or layout | Before-and-after PDF prints of the prescription (A4, A5, three designs) and the lab slip, from English and Arabic screens. The paper size is now really set with `@page`; before M6a it wasn't (see above) |
| Browsers print differently | Checked in Chrome and Edge, the browsers used at the clinic |
| The visit history's payment state differs from the Payments tab | It uses the same coverage rule as the Payments tab (P6), and a unit test compares them for paid, part-paid, written-off, free and cancelled visits |
| Accessibility of the print pages on screen | The browser test checks each print page for accessibility, and that the toolbar is hidden when printing |

## Rollback

Each slice is reverted on its own by reverting its PR's merge commit.
