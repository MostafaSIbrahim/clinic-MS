# Slice M7c: messages in Arabic

Group 4, item **M7** (Arabic completion), slice c. Follows the approved plan (`M7-arabic-completion-plan.md`, approved 29 Nov 2026).

**Claude implemented this slice at the owner's request.** The owner runs one command, does the manual check, and pushes.

| | |
|---|---|
| Branch | `feature/m7c-messages-arabic` (from `main` after the M7b PR) |
| Database | None |

## Behaviour change

**1. Every message after an action is shown in the person's language.** That covers the notice at the top right (toasts), the errors in a form, the sign-in page's messages, and the errors in the phone and address dialogs. For example:

| English | Arabic |
|---|---|
| Patient checked in successfully. | تم تسجيل حضور المريض. |
| Payment of 500.00 EGP collected. | تم تحصيل دفعة بقيمة 500.00 EGP. |
| The doctor already has a booking from 10:00 to 10:30 on Sat 14 Nov 2026 (#41). Choose another time. | لدى الطبيب حجز من 10:00 إلى 10:30 يوم Sat 14 Nov 2026 (رقم 41). اختر وقتًا آخر. |
| Saturday: 09:00–12:00 and 11:00–13:00 overlap. | (in Arabic, with the times kept) |

**2. How it works:**
- **Messages are still written in English** in the services and screens, so nothing changes for English screens, the logs or the tests.
- **When a message is shown in Arabic:**
  - A fixed message is looked up as it is.
  - A message with a value in it, such as an amount, a time, a booking number or a day, is matched against the translations written with placeholders, such as *"Payment of {0} collected."*. The value is then put into the Arabic. A value that is itself translatable, such as a day name or a sub-message like *"There are no free times that day."*, is translated too.
  - A message that has no translation yet is shown in English rather than left blank.
- **Where it happens:**
  - form errors, translated after each action;
  - toasts, translated where they're shown;
  - the dialogs' error lists and the site readiness details.

**3. The readiness page's details** are now in Arabic as well (M7b translated the check names).

**4. In Arabic and English** (+432 translations). In the plan I had noted some Arabic-only messages in the services; those were in the old reservation report, which M6b removed, so none were left.

## Unchanged

- Every rule and every English message: same words, same places.
- What's saved in the database, such as payment notes and audit reasons, stays as entered.
- Patient data inside a message (names, clinic names) stays as typed.
- Dates inside messages keep the English short form (*Sat 14 Nov 2026*), as on the rest of the screens.

## Tests

**New `MessagesTests`:**
- **Every message has its Arabic:** it reads the services and controllers and fails if a message has no Arabic translation. That covers a `Failure`, `Success`, `Error`, `Warning`, a form error, a check's problem or a readiness detail. For a message with values (`$"…{x}…"`), there must be a translation key with placeholders in the same words.
- **Every sentence has its Arabic:** it also fails for any other sentence written in the services or controllers without an Arabic translation, such as a message kept in a constant or chosen in a ternary. The exceptions are the paging guard's internal errors and a note stored with automatic zero payments.
- **The reader** finds plain, joined and interpolated messages.
- **Translation:** in Arabic, a fixed message, a message with values, and a message containing another message come out right; an untranslated message and English screens are left as they are.

**The localisation test** checks that every Arabic message keeps the same placeholders as its English.

## Files

| Action | Path |
|---|---|
| Add | `Web/Localization/MessageTranslator.cs`, `tests/.../Web/MessagesTests.cs`, this document |
| Edit | `Web/Controllers/BaseController.cs` (form errors translated after each action; `Translate` helper), `PatientsController.cs` (dialog errors), `AppointmentsController.cs`, `SchedulesController.cs`, `UsersController.cs` (joined messages translated one by one); `Web/Views/Shared/_Toasts.cshtml`, `Web/Views/Auth/Login.cshtml`, `Web/Views/System/Readiness.cshtml`; `Web/Resources/SharedResource.ar.resx` (+432) |

## Rollback

Revert the PR's merge commit.

---

## Your steps

In PowerShell, on the latest `main`:

```powershell
.\.assessment\slice.ps1 -Branch feature/m7c-messages-arabic `
  -Message 'M7c: every message after an action in English and Arabic; message translation tests'
```

### Manual check (while the app runs)

Switch to **العربية**, then:

1. **Appointments:** book a visit. The green notice is in Arabic, with the time and date in it.
2. Try to book the **same doctor at the same time** again. The error names the clash in Arabic, with the times and the booking number.
3. **Check in** a patient. The notice is in Arabic.
4. **Collect** a payment. *"تم تحصيل دفعة بقيمة … EGP."*
5. **Register a patient** with a phone number that's already used. The message is in Arabic, with the other patient's name and number.
6. A doctor's **calendar** (*Doctor schedules*): enter two overlapping periods and save. The error is in Arabic, with the day and the times.
7. **Sign out**, then sign in with a wrong password. The error is in Arabic.
8. **System → Readiness:** the details column is in Arabic.
9. Switch back to **English:** the same actions show the same English messages as before.

When you've finished, press Enter in the script, then type `YES` to commit and push. Open the PR, merge it, run `git switch main` and `git pull`, and send me its number and the CI result.

**Still open from M7b:** your choice for the home page's contact form, which doesn't send anything. The options are hide it, phone and WhatsApp link, or save messages.

## Next: M7d

The browser test checks every screen in Arabic at the three widths, the directional icons mirror, and the right-to-left checklist and Arabic print checks are written up.
