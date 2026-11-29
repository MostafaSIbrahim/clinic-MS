# Slice M7d: right-to-left review and Arabic print checks

Group 4, item **M7** (Arabic completion), slice d, the last one. Follows the approved plan (`M7-arabic-completion-plan.md`, approved 29 Nov 2026).

**Claude implemented this slice at the owner's request.** The owner runs one command, goes through the checklist below, and pushes.

| | |
|---|---|
| Branch | `feature/m7d-rtl-review` (from `main` after the M7c PR) |
| Database | None |

## Behaviour change

**1. Arrows follow the reading direction.** In Arabic, the arrows that point back, forward, in or out are mirrored: *Back to patient*, *Sign out*, *Sign in*, and any chevrons. The two-way *Move* arrow and the "opens in a new tab" arrow stay as they are. Printouts are left to right on purpose, because they're bilingual, so their arrows don't change.

**2. The browser test checks every screen in Arabic too.**
- After the English screen check, it switches the admin to **العربية**.
- It opens every screen in the list (about 35: dashboard, appointments, queue, patient tabs, consultation, payments, nutrition, settings and others) at **1366, 1024 and 390 px**. On each it checks:
  - that the page is right to left;
  - accessibility (no serious or critical problems);
  - that there's no sideways scrolling.
- It then switches back to English.

**3. A picture of every screen**, in English and in Arabic at 1366 px, is saved with the test results. On GitHub: the *e2e-results* download of the CI run, folder `results/screens`, for example `patient-overview.en.png` and `patient-overview.ar.png`. These are what the checklist below compares.

## Unchanged

- Screens, rules and text. This slice only checks, and mirrors the arrows.

## Tests

- **A new localisation test:** every pointing arrow used on a screen is mirrored in Arabic.
- **The browser test:** the Arabic screen check at three widths, and the screenshots.

If the Arabic check finds a problem on CI, I'll fix it in this slice before you merge.

## Files

| Action | Path |
|---|---|
| Add | this document |
| Edit | `Web/wwwroot/css/site.css` (the mirrored arrows), `tests/.../Web/LocalisationTests.cs`, `e2e/tests/pilot-flow.spec.js` |

## Rollback

Revert the PR's merge commit.

---

## Right-to-left checklist

Fill this in once, while the app runs in Arabic, and compare with the English screenshots if anything looks off. For each line, write *OK* or what's wrong.

| # | Workspace | Check in Arabic | Result |
|---|---|---|---|
| 1 | **Menu and top bar** | The menu is on the right; the arrow on *Sign out* points the right way; the language button says *English* | |
| 2 | **Dashboard** | Cards and totals read right to left; amounts keep Western digits and *EGP* | |
| 3 | **Appointments** | Day and week views read right to left; times keep Western digits; booking, moving and cancelling work | |
| 4 | **Doctor queues** | Columns read right to left; the status badges and buttons are in Arabic | |
| 5 | **Patient page** | The header and tabs read right to left; *Back* points right; tables become cards at phone width; names in English stay left to right inside Arabic text | |
| 6 | **Consultation** | Record form, prescription (drug names stay as typed), lab requests; allergy warning in Arabic | |
| 7 | **Payments** | Collect, write off, payment history dialog and its *Print*; amounts line up | |
| 8 | **Nutrition** | Enrollment, weekly follow-up and packages; week numbers and quantities line up | |
| 9 | **Settings** | Users, groups, clinics, sources, catalogues, clinic profile | |
| 10 | **Messages** | A toast after an action, and a form error, are in Arabic and on the correct side | |
| 11 | **Phone width (390 px)** | On a phone or the browser's device view: no sideways scrolling on the patient page, appointments and payments | |

### Arabic print checks

Print each of these to PDF **from an Arabic screen**, and compare with the same printout from an English screen. They should be identical, apart from the time printed.

| # | Printout | Expected | Result |
|---|---|---|---|
| P1 | Prescription, A4 and A5 | English labels on the left and Arabic on the right; headings centred in Times New Roman | |
| P2 | Lab request slip | Same as P1 | |
| P3 | Visit history | The same visits and payment states as from English | |
| P4 | Payment receipt (A5) | Same amount and details | |
| P5 | Payment history | Same changes | |

When it's filled in, copy the table into this document, or send it to me and I'll add it, so it's kept with the slice.

---

## Your steps

In PowerShell, on the latest `main`:

```powershell
.\.assessment\slice.ps1 -Branch feature/m7d-rtl-review `
  -Message 'M7d: arrows mirror in Arabic; browser test checks every screen in Arabic at three widths, with screenshots'
```

While the app runs, go through the checklist above in Arabic. Then press Enter in the script, type `YES` to commit and push, and open the PR.

**Before merging, wait for CI.** The browser test's Arabic run is new and may find something. Send me the CI result, and the e2e output if it failed. Then merge, run `git switch main` and `git pull`, and send me the PR number.

## Next: M8

The last item of the roadmap: removing old CSS, unused partials and the remaining inline styles, and a final accessibility sweep. M7 is then complete.
