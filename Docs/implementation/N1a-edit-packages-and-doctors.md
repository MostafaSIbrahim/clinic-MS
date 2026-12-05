# N1a: edit nutrition packages, and doctors manage them

First slice of [N1](N1-nutrition-changes-plan.md), approved 5 Dec 2026 ("approve N1") with the recommended choices.

## What changes

| Where | Now |
|---|---|
| **Package page** | An **Edit** button for people who can manage packages. When patients follow the package, a line says how many, and that they keep the price they agreed |
| **Package list** | A **Patients** column: active or on-hold enrollments |
| **Edit package** (new) | The *New package* screen, filled in. <ul><li>Name, description, price and maximum discount can always change.</li><li>Rows can be added, changed or removed.</li><li>**A row already given to a patient, or in a patient's plan, is locked:** its week and item can't change and it can't be removed. A lock note says why. Its quantity, unit and notes can change.</li><li>A notice says how many patients follow the package.</li><li>The server checks what *New package* checks, plus the lock. If anything is refused, nothing is saved.</li></ul> |
| **Doctors group** | Gets **Nutrition: view** (the Nutrition menu, packages, enrollments and the patient's Nutrition tab, read-only) and **Nutrition: manage packages** (create, edit and deactivate). Enrolling and recording weeks stay with nutritionists |
| **Audit** | Each package edit is recorded (`Package.Edited`) |

**Unchanged:**
- Each enrollment keeps its own price and discount, so editing a package never changes what enrolled patients owe.
- Item changes affect only weeks recorded from now on.

## Database

Migration `20261205180000_DoctorsManageNutritionPackages`. It's data only and hand-written, like P8a, and makes no schema change.
- It adds the two permissions to the built-in **Doctors** group, skipping any that are already there.
- It updates the group's description, only if it's still the original text.
- On a new database the seeder creates the group with these permissions.
- **Down** removes the two permissions from the group again.

## Files

- **Application:**
  - `Services/NutritionService.cs`: the shared package checks (`CheckPackageAsync`), `UpdatePackageAsync`, the locked items, and the patient count on the list and page;
  - `Interfaces/Services/INutritionService.cs`;
  - `DTOs/Nutrition/NutritionPackageDto.cs`: `EnrolledCount`, `IsLocked`, and the item `Id` on the form;
  - `Security/PermissionCatalogue.cs`: the Doctors group defaults, and the text *Create, edit and deactivate nutrition packages*;
  - `Common/Auditing/Audit.cs`.
- **Infrastructure:** the migration.
- **Web:**
  - `Controllers/NutritionController.cs`: `EditPackage`, GET and POST;
  - `Views/Nutrition/CreatePackage.cshtml`: it now also edits, with locked rows;
  - `PackageDetails.cshtml`, `Packages.cshtml`;
  - `Resources/SharedResource.ar.resx`.
- **Tests:**
  - `Application/PackageEditTests.cs` (**new**, 9 cases);
  - `PermissionCatalogueTests`, `NavigationCatalogueTests`, `PatientTabsTests`: the Doctors group now sees Nutrition;
  - `access-matrix.txt`;
  - the browser test edits the package after week 1.

## Run it

```
.\.assessment\slice.ps1 -Branch feature/n1a-edit-packages -Migration DoctorsManageNutritionPackages `
   -Message 'N1a: edit nutrition packages (given items locked); doctors manage packages'
```

The migration is already written, so the script uses it as it is. It's data only, so it lists no changes to the tables.

## Manual check

1. **As Admin, Nutrition → a package that a patient has been given items from → Edit.**
   - The given row shows the lock, and its week and item can't change. Change its quantity.
   - Add a row for week 3 and remove an unused row.
   - Change the price, then **Save changes**. The package page shows the changes.
2. The patient's enrollment page still shows the old price.
3. **Edit again** and set the maximum discount to 150. It's refused, and your rows are still there.
4. **As a doctor** (a user in the Doctors group only):
   - **Nutrition** is in the menu, and the patient has a **Nutrition** tab.
   - The doctor can open packages, create and edit them, but has no **Enroll** or **Record week** buttons.
5. **Arabic:** the Edit screen, the lock note and the messages are in Arabic.

## Live site, after merging

1. Run D3 steps 1–5: the script now includes `DoctorsManageNutritionPackages`.
2. Publish, then start the site.
3. Check that **Settings → Permission groups → Doctors** lists the two nutrition permissions.

## Rollback

- Revert the PR's merge commit.
- To also take the permissions away: untick them in **Settings → Permission groups → Doctors**, or run the migration's Down with your approval.
