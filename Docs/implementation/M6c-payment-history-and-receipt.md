# Slice M6c: printable payment history and receipt

Group 4, item **M6** (print documents), slice c, the last one. Follows the approved plan (`M6-print-documents-plan.md`, approved 29 Nov 2026), including decision 1 (a payment receipt).

**Claude implemented this slice at the owner's request.** The owner runs one command, does the manual check, and pushes.

| | |
|---|---|
| Branch | `feature/m6c-payment-printouts` (from `main` after the M6b PR) |
| Database | None |

## Behaviour change

**1. Payment receipt** (`/Payments/Receipt?paymentId=…`). A bilingual **A5** receipt on the shared print layout (M6a). It shows:
- the clinic header;
- detail lines (English label, value, Arabic label): receipt number (the payment number), date and time in clinic time, patient, what it's for (the visit's type, date and time, or the nutrition enrollment), doctor, clinic, method, reference if any, and who collected it;
- the **amount paid**, in large type;
- a *Received by* signature line;
- a footer: *Thank you* and *Please keep this receipt*.

Where it's offered:
- **Right after collecting:** the Payments tab shows *Payment collected. Print a receipt for the patient?* with a *Print receipt* button.
- **On the Payments tab:** a *Receipt* button on each collected payment.

Both open the receipt in a new tab.

**Only collected payments have a receipt.** A voided or written-off payment isn't money received. Its receipt address returns to the Payments tab with a message saying so.

**2. Printable payment history** (`/Payments/PrintHistory?paymentId=…`). A *Print* button in the payment history dialog opens the same history as a bilingual A4 printout. It shows:
- the clinic header;
- the payment's details: number, patient, what it's for, when and by whom it was collected, method, original and current amounts, status and any reason;
- every change, newest first: date and time, action, previous and new amounts, reason, and who made it.

It shows up to 100 changes, and says so when there are more.

**3. Both** use the facing English and Arabic layout and the table style from M6a: headings centred in Times New Roman, numbers centred and text at the left.

**4. In Arabic and English** (+15 translations).

## Unchanged

- Who can see payments: both printouts need *Payments.View*, like the dialog (Admin, Reception, Reception supervisors, Clinic admin).
- Collecting, changing, cancelling and writing off payments.

## Tests

- **The design tokens test** checks that both printouts use the print layout and have no styles or colours of their own.
- **The access baseline** gains the two new addresses.
- **The localisation test** checks the Arabic of every new text on the Payments tab and in the dialog.
- **The browser test**, after reception collects 500:
  - it opens *Print receipt* from the Payments tab;
  - it checks the receipt is A5, titled *Payment receipt*, with **500.00 EGP** as the amount paid;
  - it opens that payment's history printout;
  - it checks both pages for accessibility.

## Files

| Action | Path |
|---|---|
| Add | `Web/Views/Payments/Receipt.cshtml`, `Web/Views/Payments/PrintHistory.cshtml`, this document |
| Edit | `Web/Controllers/PaymentsController.cs` (two actions; it remembers the payment just collected for the receipt banner), `Web/Views/Patients/_PatientPayments.cshtml`, `Web/Views/Payments/Audit.cshtml`, `Web/wwwroot/css/print.css`, `Web/Resources/SharedResource.ar.resx` (+15), `tests/.../Web/DesignTokensTests.cs`, `tests/.../Web/Security/access-matrix.txt`, `e2e/tests/pilot-flow.spec.js` |

## Rollback

Revert the PR's merge commit.

---

## Your steps

In PowerShell, on the latest `main`:

```powershell
.\.assessment\slice.ps1 -Branch feature/m6c-payment-printouts `
  -Message 'M6c: bilingual A5 payment receipt and printable payment history'
```

### Manual check (while the app runs)

As **Reception** (or Admin):

1. **Collect** part of a visit's balance. Back on the Payments tab, the green notice offers **Print receipt**. Open it. The receipt shows:
   - the clinic header;
   - the receipt number, the date, the patient and the visit;
   - the method and who collected it;
   - the amount paid in large type.
2. **Print → Save as PDF:** the PDF is A5, without the toolbar.
3. On the Payments tab, the **Receipt** button on an older collected payment opens its receipt. A cancelled or written-off payment has no *Receipt* button.
4. **History** on a payment that was changed or cancelled: in the dialog, **Print** opens the payment history printout, with every change and who made it.
5. **Arabic:** the notice and buttons on the Payments tab are in Arabic, and both printouts are bilingual.

When you've finished, press Enter in the script, then type `YES` to commit and push. Open the PR, merge it, run `git switch main` and `git pull`, and send me its number and the CI result.

## Next

M6 is then complete. Next on the roadmap is **M7: Arabic completion**. I'll send its plan for your review first.
