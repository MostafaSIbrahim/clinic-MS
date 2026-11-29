# Slice M6a: one print layout and stylesheet

Group 4, item **M6** (print documents), slice a. Follows the approved plan (`M6-print-documents-plan.md`, approved 29 Nov 2026).

**Claude implemented this slice at the owner's request.** The owner runs one command, does the manual check, and pushes.

| | |
|---|---|
| Branch | `feature/m6a-print-layout` (from `main` after the M5d PR) |
| Database | None |

## Behaviour change

**1. One layout for printed documents** (`Views/Shared/_PrintLayout.cshtml`). Every printout now has:
- the same page head;
- a toolbar that isn't printed, with *Print*, any choices (paper size, design) and *Back* links;
- the page set-up for the chosen paper.

The page is marked English with each Arabic part marked Arabic, so both read and print correctly whatever the language of the person printing.

**2. One stylesheet for printed documents** (`wwwroot/css/print.css`). It uses the design tokens only, with no colour values of its own. On screen, the document is shown as a sheet of the chosen paper size. When printing, the toolbar is hidden and the sheet fills the page.

**3. Facing bilingual layout** (after the owner's check on 29 Nov). English and Arabic now face each other on every line:
- **Labelled details** (patient, age, gender, diagnosis, date and so on): the English label at the left edge, the value in the middle and the Arabic label at the right edge, for example `Patient: Mostafa Safwat ……… :المريض`.
- **The clinic's details:** each line has the English at the left and the Arabic at the right, with the phones and email centred.
- **Headings and the footer:** the English at the left and the Arabic at the right, wrapping under it (still at the right) when there isn't room.
- **Tables** (the prescription's medicines, the lab slip's analyses):
  - each heading has the English and the Arabic one under the other, both centred in its cell;
  - set in **Times New Roman** (English and Arabic): **13 pt** headings, **11 pt** cells;
  - text sits at the left of its cell, and a number, or a value that starts with one (such as `500 mg` or `7 D`), is centred;
  - the prescription's headings say what to write: *Dosage (per dose)*, *Frequency (times / day)*, *Duration (D / W / M)* and *Route (how taken)*, with their Arabic.

**4. The prescription** moves onto it. It keeps its content, A4, A5 and Letter, and the three designs:
- **Classic:** dark green with serif headings, as before.
- **Modern:** now the clinic's **violet** brand colour instead of the generic blue.
- **Minimal:** near-black with thin rules, as before.

**Fix:** the paper size is now really applied when printing. Before, the page set-up line was invalid, so the browser printed on its own default paper even when A5 was chosen. Now A5 prints on A5, with 10 mm margins.

**5. The lab slip** moves onto it, with the same content. It gains a **paper size** choice (A4 or A5) and uses the same header, details and table styles as the prescription.

**6. The paper-size and design choices** reload the page through a small script (`print-page.js`) instead of code written into each page. Without scripts, an *Apply* button appears.

**7. Printing an ordinary screen:** the five separate print rules in `site.css` are now one block. What's hidden when printing a screen (menu, top bar, action buttons) is unchanged.

## Unchanged

- Who can print each document, and the links that open them.
- The bilingual text (M3b, M3c) and the clinic details from the clinic profile (M5d).
- The visit history report and the payment history (M6b, M6c).

## Tests

- **Design tokens test:**
  - `print.css` has no colour values;
  - the prescription and lab slip use the print layout, with no styles or colours of their own;
  - the layout loads the tokens before the print styles and sets the page size.
- **Localisation test:** the five new texts (*Apply* and the four prescription headings) have their Arabic.
- **Browser test:** it opens the prescription printout at A4 (Classic) and A5 (Modern) and checks each for accessibility. It also checks that the toolbar is hidden when printing. The lab slip is checked as before.

## Files

| Action | Path |
|---|---|
| Add | `Web/Views/Shared/_PrintLayout.cshtml`, `Web/wwwroot/css/print.css`, `Web/wwwroot/js/print-page.js`, `Web/Components/Bilingual.cs` (the English-and-Arabic text helper the printouts share), the M6 plan, this document |
| Edit | `Web/Views/MedicalRecords/PrintPrescription.cshtml`, `Web/Views/Analysis/PrintRequestSlip.cshtml`, `Web/Views/Shared/_PrintClinicDetails.cshtml` (facing lines), `Web/wwwroot/css/site.css` (one print block), `Web/Resources/SharedResource.ar.resx` (+5), `tests/.../Web/DesignTokensTests.cs`, `e2e/tests/pilot-flow.spec.js` |

## Rollback

Revert the PR's merge commit.

---

## Your steps

In PowerShell, on the latest `main`:

```powershell
.\.assessment\slice.ps1 -Branch feature/m6a-print-layout `
  -Message 'M6a: shared print layout and print stylesheet on design tokens; prescription and lab slip moved onto it; paper size really applied'
```

### Manual check (while the app runs)

Open a prescription's printout (*Print* on a visit's prescription):

1. **The sheet** has the logo, then the clinic details with the English at the left and the Arabic at the right, ℞ and the date, the patient band, the medicines table, signature and footer. In the patient band, each line reads *English label — value — Arabic label*, for example `Patient: Mostafa Safwat ……… :المريض`.
2. **Designs:** switch between Classic, Modern and Minimal. Each changes only the colour, the heading type and the rules.
3. **Paper size:** choose **A5**, then *Print → Save as PDF*. The PDF is A5 (148 × 210 mm) and the toolbar isn't in it. Repeat with A4.
4. **From an Arabic screen** (switch the language, then open the printout again): the printout is the same, bilingual.

Then request a lab test. On the slip:

5. Its details (patient, age, gender, phone, national ID, doctor, date) use the same facing lines, and the title has the English at the left and the Arabic at the right. Choose **A5** and print to PDF: it's A5. *Back to the visit* and *Back to the patient's lab requests* still work.
6. **Printing an ordinary screen** (for example the patient page, with Ctrl+P): the menu, top bar and buttons are still hidden.

When you've finished, press Enter in the script, then type `YES` to commit and push. Open the PR, merge it, run `git switch main` and `git pull`, and send me its number and the CI result.

## Next: M6b

The reservation history report becomes a bilingual **Visit history** printout on this layout, in clinic time, with the payment state worked out as on the Payments tab.
