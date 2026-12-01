# M8b: unused styles, translations, code and files

Second slice of [M8](M8-legacy-removal-plan.md). Removes what's left from before the redesign that nothing uses any more, and adds tests so new leftovers fail the build.

**No database changes. Rules and actions unchanged.**

## What was removed

| Area | Removed | How it was checked |
|---|---|---|
| **Style classes** (`site.css`) | `brand-title`, `min-width-0`, `sidebar-footer` (2 rules), `wrap-anywhere` | No view, script, component or test uses them |
| **Old screen text** (7 translations) | *Appointment Board* (replaced in P2d), *Reservation history report* (replaced by Visit history in M6b), and five old nutrition texts: *"Items from other weeks (given early or late)"*, *"Planned: {0} {1}"*, *"The package plans nothing for week {0}."*, *"This package has no injections or vitamins."*, *"Tick each item given and check the quantity."* | The text is nowhere in the code |
| **Keys that differed only in capitals** | *Phone Number* → *Phone number* (sign-in, add patient); *Collect Payment* → *Collect payment* (Collect screen button, reservation details) | The build warned about both. The Arabic is the same for *Phone number*; *Collect payment* is now **تحصيل دفعة** everywhere (the reservation button said تحصيل الدفعة) |
| **Unused nutrition code** | The nutrition service's own get-one, add, edit and delete for injection and vitamin types, their 4 request DTOs, and the 15 messages only they used | The catalogue editor (M5a) does this work; nothing called them. The lists of injection and vitamin types that the package screens use are kept |
| **Third-party files** | 171 files (7.8 MB): Bootstrap's grid-only, reboot-only and utilities-only builds, unminified copies and other script builds; jQuery's unminified and slim builds; jQuery Validation's extra methods and its other 125 languages; the unminified unobtrusive script | The app loads only Bootstrap's two style sheets and script bundle, jQuery, jQuery Validation with its Arabic messages, and the unobtrusive script. Those, their source maps and the licences are kept. The third-party README lists what's kept |

**Kept on purpose:** *Write Off*, *Credit Card*, *Bank Transfer*, *Mobile Payment*, *Staff Or Family*, *Billing Error*, *In Progress* and *On Hold* looked unused, but they're the readable labels of payment methods, write-off reasons and statuses, made from the code values. *Write Off* (a payment method, مشطوب) and *Write off* (the action, إعفاء) mean different things, so both stay. Some long messages looked unused because the code writes them in two pieces; they stay too.

## New tests

| Test | Fails when |
|---|---|
| `UnusedTranslationsTests` | An Arabic translation is for English text that isn't in the code, views or scripts, isn't the readable label of a code value, and (for a key with values in it) whose words aren't in the code |
| `LocalAssetsTests.Every_third_party_script_and_style_sheet_is_loaded_by_a_page` | A script or style sheet under `wwwroot/lib` isn't loaded by any page |

The browser test now clicks **Collect payment** (it matched either spelling before).

## Files

- `SafyaClinic.Application`: `DTOs/Nutrition/CatalogDtos.cs`, `Interfaces/Services/INutritionService.cs`, `Services/NutritionService.cs`.
- `SafyaClinic.Web`: `Resources/SharedResource.ar.resx` (24 keys fewer); views `Auth/Login`, `Patients/Create`, `Payments/Collect`, `Reservations/Details`; `wwwroot/css/site.css`; `wwwroot/lib/README.md`; 171 files deleted under `wwwroot/lib/bootstrap`, `jquery`, `jquery-validation`, `jquery-validation-unobtrusive`.
- Tests: `Web/UnusedTranslationsTests.cs` (**new**), `Web/LocalAssetsTests.cs`; `e2e/tests/pilot-flow.spec.js`.

## Manual check

1. Every screen looks and works as before. The browser test opens them all.
2. **Arabic:** the sign-in and add-patient phone labels read رقم الهاتف; the *Collect payment* buttons read تحصيل دفعة.
3. **Settings → Catalogues:** add, edit and remove an injection and a vitamin as before (the catalogue editor wasn't changed).
4. **Nutrition → new package:** the injection and vitamin lists still fill.
5. Pages that check forms in the browser (for example Add patient with an empty name) still show the messages, in Arabic too.

## Rollback

Revert the PR's merge commit. That restores the deleted third-party files too.
