# M8c: warnings to zero and the final accessibility sweep

Last slice of [M8](M8-legacy-removal-plan.md), and of the roadmap. The build had 17 warnings; it now has none, and a new warning stops the build. The browser test now checks every screen it didn't check before, in English and Arabic.

**No database changes. Rules unchanged.** One button label changes (below).

## The warnings (from your build of `main` at PR 89)

| Warning | Where | Fix |
|---|---|---|
| **Duplicate resource "Write off"** (1) | `SharedResource.ar.resx` | See *The "Write off" button* below |
| **Possibly null** (14) | <ul><li>`NutritionService` (4)</li><li>`WeeklyFollowUpRepository` (6)</li><li>`PatientRecordService` (2)</li><li>`ReservationService` (2)</li></ul> | All 14 are inside database queries, not in code that runs line by line: <ul><li>*Loading a package item's injection or vitamin:* the item is marked as present (`a.PackageItem!`), the pattern EF Core documents for this.</li><li>*Follow-up date:* both queries already keep only records that have one (`FollowUpDate.HasValue`), so it's marked as present.</li><li>*Reservation status:* marked as present.</li></ul>The `!` mark only tells the compiler; the database query is exactly the same, so the results don't change |
| **xUnit style** (2) | `LocalisationTests` | `Assert.Empty(list.Where(…))` became `Assert.DoesNotContain(list, …)`. Same check |

### The "Write off" button

The Arabic file had two keys that differ only in capitals:
- *Write Off*, the payment method, translated مشطوب;
- *Write off*, the button, translated إعفاء.

The resource build treats them as one, keeps the first and drops the second. So on Arabic pages the **Write off** button showed in English. M8b's review kept both keys, which was wrong: only the build warning showed the problem.

**Fix:** the two Write off buttons now use the existing text **Write off balance** (إعفاء من المتبقي), which is already the write-off page's title. The *Write off* key is gone; the payment method's *Write Off* is unchanged.

| Where | Before (English / Arabic) | Now |
|---|---|---|
| Patient → Payments tab, the row button | Write off / *Write off* (English) | Write off balance / إعفاء من المتبقي |
| Write off page, the submit button | Write off / *Write off* (English) | Write off balance / إعفاء من المتبقي |

The browser test clicks the new label. A new test, `No_two_Arabic_keys_differ_only_in_capitals`, stops this from happening again.

## New warnings stop the build

The new `SafyaClinic/Directory.Build.props` turns warnings into errors for every project in the solution: the app, the tests and the two check tools. The exception is NuGet's security notices about packages (NU1900–NU1904). Those can appear any day without a code change, and the fix is a package update, so they stay warnings.

If a build stops on a warning, its log says where. Fix it, or send me the output.

## Final accessibility sweep

The browser test's screen list gains the screens it didn't check yet:

| Added | Checks |
|---|---|
| <ul><li>Patients</li><li>Register patient</li><li>Edit patient</li><li>Edit medical details</li><li>Reservations</li><li>New reservation</li><li>Follow-ups</li><li>Change password</li></ul> | Accessibility and no sideways scrolling at 1366, 1024 and 390 px, in English and Arabic (right to left), with a screenshot of each |
| Printouts: <ul><li>prescription</li><li>lab slip</li><li>receipt</li><li>payment history</li><li>visit history</li></ul> | Accessibility and a screenshot in English and Arabic, at full width. Printouts are paper-sized and stay left to right in both languages (English left, Arabic right), so they skip the right-to-left and narrow-screen checks. In English they were already checked during the visit |

That makes 46 screens and 5 printouts.

## Your step in GitHub

Make the browser test a **required check**, so a pull request can't be merged while it fails:

1. Open the repository's **Settings → Branches**.
2. Add a rule for `main`, or edit the existing one.
3. Tick **Require status checks to pass before merging**.
4. Add **e2e**. Add **build-and-test** too, if it isn't there yet.
5. Save.

To undo it, untick the box.

## Files

- `SafyaClinic/Directory.Build.props`: **new**.
- `SafyaClinic.Application/Services/NutritionService.cs`, `PatientRecordService.cs`, `ReservationService.cs`; `SafyaClinic.Infrastructure/Repositories/WeeklyFollowUpRepository.cs`.
- `SafyaClinic.Web/Resources/SharedResource.ar.resx` (one key fewer); `Views/Payments/WriteOff.cshtml`, `Views/Patients/_PatientPayments.cshtml`.
- `tests/.../Web/LocalisationTests.cs`; `e2e/tests/pilot-flow.spec.js`.

## Manual check

1. The build shows **0 warnings**.
2. **Arabic:** a patient's Payments tab with a balance (as a supervisor): the row button reads إعفاء من المتبقي, and so does the button on the write-off page.
3. **English:** the same buttons read *Write off balance*.
4. **Nutrition:** open an enrollment and a weekly follow-up. The injections and vitamins given still show.
5. **Follow-ups list** and **Book a follow-up:** dates show as before.
6. **Patient → Visits:** the Collect button still shows on completed visits with a balance.
7. In the browser test's results, the new screens have screenshots in `results/screens`, in both languages.

## Rollback

Revert the PR's merge commit. To turn off only the warnings rule, delete `Directory.Build.props`.
