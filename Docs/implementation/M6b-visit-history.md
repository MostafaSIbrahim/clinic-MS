# Slice M6b: visit history printout

Group 4, item **M6** (print documents), slice b. Follows the approved plan (`M6-print-documents-plan.md`, approved 29 Nov 2026).

**Claude implemented this slice at the owner's request.** The owner runs one command, does the manual check, and pushes.

| | |
|---|---|
| Branch | `feature/m6b-visit-history` (from `main` after the M6a PR) |
| Database | None |

## Behaviour change

**1. The *Reservation history report* becomes a bilingual Visit history printout** (`/Reservations/VisitHistory?patientId=…`). The old report was in Arabic only, written into the page. The new one is on the shared print layout from M6a, laid out like the prescription and the lab slip:
- **Header:** the clinic's details from the clinic profile (English at the left, Arabic at the right).
- **Title:** *Visit history*.
- **Detail lines** (English label, value, Arabic label): the patient's name and number, phone, age, the period, and when it was printed.
- **Table of visits, newest first:**
  - columns: number, date, time, visit type, clinic, doctor, status and payment;
  - headings in English with the Arabic under it, centred, in Times New Roman;
  - numbers centred and text at the left of its cell.
- **Totals:** the number of visits. For people who may see payments, also the amounts charged, collected, written off and still due.

**2. Each visit's payment state follows the rest of the app.**

| State | When |
|---|---|
| **Paid** | Collected money covers the price |
| **Written off** | Covered, with part or all of it written off |
| **Balance due** (with the amount) | The visit has started or finished and part of the price is still owed: exactly the visits the payment dashboard lists as unpaid, with the same amount |
| **Not due yet** | The visit hasn't started |
| **Free** | No price, or a price of 0 |
| **Not charged** | Cancelled or a no-show, with nothing collected |

Before, every visit that wasn't fully paid showed as *pending*, including written-off and free ones.

**3. Amounts only for people who may see payments** (*Payments.View*). A doctor who can see reservations but not payments still sees each visit's payment state, but no amounts and no money totals.

**4. Other changes:**
- **Dates and times** are clinic time. The *Printed* time uses the clinic clock instead of the server's clock.
- **Statuses** are shown in words in English and Arabic (for example *No Show*), instead of the database name.
- **Date range:** the toolbar has *From* and *To*, with *All visits* to clear them. Both end dates are included.
- **Messages:** the controller's messages are in English, with translations.

**5. Where it's offered:**
- in the patient's ***More actions*** menu, now called *Visit history* and opening in a new tab. **Fix:** before, this menu item was shown only to people who may edit medical information, though anyone who can see reservations may open the report. It now follows that permission (*Reservations.View*).
- on the **Visits tab**, a *Print visit history* button above the table.

**6. The old address** (`/Reservations/PatientReservationHistoryReport`) opens the new printout, and the old page is removed.

**7. In Arabic and English** (+13 translations).

## Unchanged

- Who can open it: anyone with *Reservations.View*, as before.
- The Visits tab's own *Payment coverage* column.

## Tests

- **12 new unit tests** for the payment state, covering every case in the table above and edge cases such as a cancelled visit with money collected.
- **3 new service tests** on the 400-visit test data used for the payment dashboard:
  - for every patient, the visits that show *balance due*, and their amounts, are exactly the payment dashboard's unpaid visits;
  - the date range includes both end dates, and the visits are newest first;
  - a start date after the end date is refused.
- **The design tokens test** checks that the new printout uses the print layout and has no styles or colours of its own.
- **The access baseline** gains the new address. The old one stays, as a redirect.
- **The browser test:** after the supervisor's write-off, it prints the visit history and checks that the visit shows *Written off*. It also checks the page for accessibility, and that the old address lands on the new page.

## Files

| Action | Path |
|---|---|
| Add | `Application/Billing/VisitPaymentState.cs`, `Web/Views/Reservations/VisitHistory.cshtml`, `tests/.../Application/VisitHistoryTests.cs`, this document |
| Edit | `Application/DTOs/Reservation/ReservationDtos.cs` (two DTOs), `Application/Interfaces/Services/IReservationService.cs` and `Application/Services/ReservationService.cs` (`GetVisitHistoryAsync` replaces `GetPatientReservationHistoryAsync`), `Web/Controllers/ReservationsController.cs`, `Web/Views/Patients/Details.cshtml`, `Web/Views/Patients/_PatientVisits.cshtml`, `Web/wwwroot/css/print.css`, `Web/Resources/SharedResource.ar.resx` (+13), `tests/.../Web/DesignTokensTests.cs`, `tests/.../Web/Security/access-matrix.txt`, `e2e/tests/pilot-flow.spec.js` |
| Delete | `Web/Views/Reservations/PatientReservationHistoryReport.cshtml` |

## Rollback

Revert the PR's merge commit.

---

## Your steps

In PowerShell, on the latest `main`:

```powershell
.\.assessment\slice.ps1 -Branch feature/m6b-visit-history `
  -Message 'M6b: bilingual visit history printout on the print layout, with payment state as on the Payments tab and a date range'
```

### Manual check (while the app runs)

As **Admin**, open a patient with several visits:

1. **Visits tab → Print visit history:** a new tab opens with the printout. It shows:
   - the clinic header and the patient lines (English label, value, Arabic label);
   - the visits, newest first.
2. **Payment column:** compare it with the patient's **Payments** tab:
   - a visit with a balance shows *Balance due* and the same amount;
   - a written-off visit shows *Written off*;
   - a cancelled visit shows *Not charged*.
3. **Totals:** under the table, *Balance due* equals the patient's balance on the Payments tab. That's true if all of it is for visits, not nutrition.
4. **Date range:** choose *From* and *To* and *Apply*. Only visits in that range remain, including visits on both end dates. *All visits* clears it.
5. **Print to PDF** (A4): the toolbar isn't in it, and the table headings are bilingual and centred.
6. **More actions → Visit history** opens the same printout.

As a **doctor** (who can't see payments): the printout shows each visit's payment state, but no amounts and no money totals.

When you've finished, press Enter in the script, then type `YES` to commit and push. Open the PR, merge it, run `git switch main` and `git pull`, and send me its number and the CI result.

## Next: M6c

A *Print* button on the payment history dialog opens a bilingual payment history printout, and each payment gets a printable A5 receipt.
