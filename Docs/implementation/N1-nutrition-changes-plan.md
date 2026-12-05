# N1 plan: edit packages, simpler weekly follow-ups, weight charts

From the owner's review on 5 Dec 2026, with these answers:

| Question | Answer |
|---|---|
| Who edits packages | **Admin and the Doctor group** |
| What may change once patients are enrolled | **Everything except removing an item already given or planned.** <ul><li>Name, description, price and maximum discount can always change. Enrolled patients keep the price they agreed, because each enrollment stores its own price.</li><li>Items can be added or adjusted.</li><li>With no patients yet, everything can change.</li></ul> |
| Which "next weeks" fields go | **Both:** <ul><li>the *Plan for the coming weeks* section on Record/Edit week;</li><li>the boxes for weeks not recorded yet on the enrollment page.</li></ul> |
| Where the weight chart goes | **The week's follow-up page** and **the patient's Nutrition tab** |

**Status:** waiting for approval ("approve N1").

## Slices

### N1a: edit packages, and the Doctor group

**What changes**
- **Package page:** an **Edit** button, for people who can manage packages.
- **Edit package:** the same form as *New package*, filled in.
  - Name, description, price and maximum discount can always change.
  - Items: change the week, item, quantity, unit or notes; add rows; remove rows.
  - **A row already given to a patient, or in a patient's plan, can't be removed** or moved to another item. It shows a lock and *Given to or planned for a patient*, with an explanation. Its quantity, unit and notes can still change; that affects only weeks recorded from now on.
  - The server checks the same things as *New package*, plus the lock.
- **The package list and page** say how many patients are enrolled, and that changes don't affect the price those patients agreed.
- **The Doctor group** gets two permissions:
  - **Nutrition: view**: the Nutrition menu, packages, enrollments, and the patient's Nutrition tab;
  - **Nutrition: manage packages**: create, edit and deactivate packages.

  Doctors don't get *record follow-ups* or *enroll*; those stay with nutritionists. Tell me if doctors should have them too.

**Database:** a data-only migration, `DoctorsManageNutritionPackages`. It adds the two permissions to the Doctor group, in the same way as P8a, and skips them if they're already there. No tables change.

**Permission text:** *Create and deactivate nutrition packages* becomes *Create, edit and deactivate nutrition packages*.

**Files**
- `NutritionService` and `INutritionService`: `GetPackageForEditAsync`, `UpdatePackageAsync`, and the lock check.
- `NutritionController`: `EditPackage` GET and POST, with `Nutrition.ManagePackages`.
- Views: `EditPackage.cshtml` (new), sharing the item rows with `CreatePackage.cshtml` through a partial; `PackageDetails.cshtml`, `Packages.cshtml`.
- `PermissionCatalogue.cs`: the Doctor group's defaults for new databases, and the permission text.
- The migration.
- `access-matrix.txt`: two new rows.
- Arabic texts.

**Tests**
- **Service:**
  - details change;
  - adding, changing and removing items when there are no patients;
  - removing a locked item is refused and nothing is saved;
  - a locked item's quantity can change;
  - enrolled patients keep their price;
  - an invalid price or discount is refused.
- **Permissions:** the Doctor group's defaults, and the access list.
- **Browser test:** edit the package created earlier, and check that week 1's item, given in the flow, can't be removed.

### N1b: weekly follow-ups without the coming weeks, and weight charts

**What changes**
- **Record and Edit week:** the *Plan for the coming weeks* section is removed.
  - *Given this week* starts from the package's items for that week, ticked, and the doctor adjusts them as now.
  - If a patient already has a saved plan for that week, from before this change, it's used once, as now. Saving a week no longer creates a plan.
- **Enrollment page:** *Weekly follow-ups* lists only the recorded weeks. Weeks not recorded yet, and their *Planned:* lines, are gone. *Record week N* stays at the top.
- **Weight chart (new),** shared by two pages:
  - **A week's follow-up page:** the weight for each week of this enrollment up to that week, and the change since week 1, for example *−2.4 kg since week 1*.
  - **The patient's Nutrition tab:** the weight at every recorded week across all their enrollments, by date, with each enrollment's start marked.
  - **The chart is drawn on the server as a picture** (SVG). It needs no chart library, works offline, and prints. It uses the brand colours, so it looks right in the app's light theme.
  - **Accessibility:** screen readers get a short summary, for example *Weight from 92 kg to 88.4 kg over 4 weeks*, and a table with the values.
  - **With fewer than two weights**, the chart is replaced by a line: *The chart appears after two weekly weights.*
  - **In Arabic,** labels and numbers follow the page. Time runs left to right, as on most medical charts (decision 1).
- **Kept:** the saved plan data stays in the database, and nothing is deleted. The enrollment page no longer shows it.

**Database:** none.

**Files**
- `Components/WeightChart.cs` (new): turns weights into an SVG with labels, using tokens.
- `Views/Shared/_WeightChart.cshtml` (new).
- `NutritionService`: weight points per enrollment and per patient; saving a week no longer saves a plan.
- Views: `RecordFollowUp.cshtml` (plan section removed), `EnrollmentDetails.cshtml`, `FollowUpDetails.cshtml`, `Patients/_PatientNutrition.cshtml`.
- `wwwroot/js`: the plan section's script is removed if nothing else uses it.
- `site.css`: chart styles from tokens.
- Arabic texts. The stale plan texts are removed, as the unused-text test requires.

**Tests**
- **Chart:**
  - the points' order and scale;
  - one weight shows the message instead of a chart;
  - missing weights are skipped;
  - the summary text;
  - no colour values.
- **Service:**
  - saving a week saves no plan;
  - the next week starts from the package;
  - an existing old plan is still used once;
  - the weight points for an enrollment and for a patient.
- **Browser test:** the follow-up page and the Nutrition tab show the chart after week 2, and both are checked for accessibility in English and Arabic.

## Decisions for you

1. **The chart's direction in Arabic.** *Recommended:* time runs left to right in both languages, as on most medical charts. *Alternative:* mirror it in Arabic, so time runs right to left.
2. **Doctors and follow-ups.** *Recommended:* doctors only manage packages and can view enrollments, as you asked. *Alternative:* also let them enroll patients and record weeks.

## Risks

| Risk | Handling |
|---|---|
| Editing a package changes what enrolled patients get | <ul><li>Their price is stored on the enrollment, so it never changes.</li><li>Item changes affect only weeks recorded from then on.</li><li>Items already given or planned can't be removed, so their history keeps its names.</li></ul> |
| A nutritionist relied on the coming-weeks plan | Old plans are still used once. *Given this week* can still be adjusted, and items outside the package added, every week |
| The Doctor group was changed by hand on the live site | The migration only adds the two permissions where they're missing. Nothing is removed |

## Rollback

- Each slice is reverted on its own by reverting its PR's merge commit.
- For N1a's permissions: untick them in **Settings → Permission groups → Doctors**, or run the migration's Down, with your approval.

## Acceptance

- **Packages:** a doctor and an admin can edit a package. An item already given can't be removed, and enrolled patients' prices don't change.
- **Follow-ups:** Record and Edit week and the enrollment page show no coming-weeks fields.
- **Charts:** the weight chart shows on a week's page and on the Nutrition tab, in English and Arabic, and passes the accessibility check.
- **Build:** no warnings; all tests and the browser test pass.
