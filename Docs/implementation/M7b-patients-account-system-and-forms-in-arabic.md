# Slice M7b: patient, account and system screens, form messages and scripts in Arabic

Group 4, item **M7** (Arabic completion), slice b. Follows the approved plan (`M7-arabic-completion-plan.md`, approved 29 Nov 2026), including decision 1: the public home page follows the language setting and opens in Arabic.

**Claude implemented this slice at the owner's request.** The owner runs one command, does the manual check, and pushes.

| | |
|---|---|
| Branch | `feature/m7b-patients-account-arabic` (from `main` after the M7a PR) |
| Database | None |

## Behaviour change

**1. These screens are now in English and Arabic:**

| Area | Screens |
|---|---|
| **Patients** | Find patients, Register patient, Edit basic information, Edit medical information, the "patient registered" pop-up (now right to left in Arabic too) |
| **Account** | Change password, Access denied |
| **System** | The error page, Site readiness (the check names and summary; the details of each check follow in M7c with the other messages) |
| **Shared pieces** | The attachment preview, the payment line details on the dashboard, the clinic logo's description |

On the patient forms:
- **Blood types** show as *A+*, *A−*, *O+* and so on, instead of *APositive*.
- **The address fields** lose their placeholders, which only repeated the labels.
- The phone placeholder is the number pattern `01xxxxxxxxx`.

**2. The public home page** (`/`):
- **Language:** it follows the language switch like the rest of the site, with the same *English / العربية* button. It **opens in Arabic** for a visitor who hasn't chosen a language. In English it's left to right.
- **Clinic details:** the name in the title and the welcome heading, the tagline and the footer come from the **clinic profile** (M5d), in the page's language. The Arabic texts are the ones the page had.
- **Accessibility:** the menu button has a name, the contact fields have proper labels, and the Instagram and Facebook links say what they are.

**3. Form messages:**
- **The browser's own checks** (*"This field is required."*, *"Please enter a valid number."*) are in Arabic on Arabic screens, using the Arabic file that ships with the validation library.
- **The server's messages** for a value it can't read (a word in a number field, an empty required value) are translated: *"Enter a number."*, *"The value 'abc' is not valid."*, *"A value is required."*. They're also shorter in English than before.

**4. Scripts:** the patient search on the booking forms and the phone and address dialogs on the patient page read their messages from the page, translated. For example *Searching…*, *No matching patients…*, *Saving…* and *Could not confirm the save…*. The booking time check and the payment history dialog already did.

**5. The untranslated-text test now covers every view.** The exceptions are listed in the test:
- the component samples page (decision 2);
- three names that are the same in every language: *English* on the language button, the *Letter* paper size, and the *Instagram* and *Facebook* link names.

It also checks the shared components' texts (`label`, `caption`, `submit-text`, `hint`).

**6. In Arabic and English** (+117 translations). Some labels lose a capital letter to match the rest of the app, such as *Register patient* and *Date of birth*.

## Found: the home page's contact form doesn't send anything

**The contact form on the public home page doesn't send or save the message.** It only shows a thank-you, now in the page's language, and the visitor's message is lost. I've kept that behaviour, because changing it is a decision for you.

The options:
- hide the form;
- replace it with the clinic's phone and a WhatsApp link from the clinic profile;
- make it really save messages for the staff (a small new feature, with a database table).

## Unchanged

- Every rule: registering and editing patients, passwords, readiness checks.
- The Instagram and Facebook addresses on the home page.
- The browser test still runs in English and finds buttons by the same names. Playwright matches names regardless of capital letters.

## Tests

- **The untranslated-text test** covers every view, apart from the listed exceptions.
- **The localisation test** checks that every new text has its Arabic and keeps the same placeholders.
- **The patient search script's tests** run as before, with the English fallbacks.

## Files

| Action | Path |
|---|---|
| Add | `Web/Localization/ValidationMessages.cs`, this document |
| Edit | `Web/Views/Patients/Index.cshtml`, `Create.cshtml`, `EditBasic.cshtml`, `EditMedical.cshtml`, `CreateSuccessPopup.cshtml`, `_PatientOverview.cshtml`; `Web/Views/Auth/ChangePassword.cshtml`, `AccessDenied.cshtml`; `Web/Views/Shared/Error.cshtml`, `_AttachmentPreviewModal.cshtml`, `_DashboardLineDetails.cshtml`, `_ClinicLogo.cshtml`, `_ValidationScriptsPartial.cshtml`; `Web/Views/System/Readiness.cshtml`; `Web/Views/Home/Index.cshtml`; `Web/Views/Appointments/Book.cshtml` and `Web/Views/Reservations/Create.cshtml` (the patient search's texts); `Web/wwwroot/js/reservation-patient-picker.js`, `contact-modal-forms.js`; `Web/Program.cs` (one line); `Web/Resources/SharedResource.ar.resx` (+117); `tests/.../Web/UntranslatedTextTests.cs` |

## Rollback

Revert the PR's merge commit.

---

## Your steps

In PowerShell, on the latest `main`:

```powershell
.\.assessment\slice.ps1 -Branch feature/m7b-patients-account-arabic `
  -Message 'M7b: patient, account and system screens, the home page, form messages and scripts in English and Arabic; untranslated-text test covers every view'
```

### Manual check (while the app runs)

1. **Home page:** open the site in a private window, where no language has been chosen yet.
   - It's in **Arabic**, with the clinic's name from the clinic profile.
   - Press **English**: it switches to English, left to right.
   - Then sign in.
2. Switch to **العربية**, then:
   - **Patients:** search for a patient, then **Register patient**.
     - Leave a required field empty: the browser's message is in Arabic.
     - Type letters in *Height*: the message is in Arabic.
     - Blood types show as *A+*, *A−* and so on.
   - Open a patient:
     - **Edit basic information** and **Edit medical information** are in Arabic.
     - **Add phone** shows *جارٍ الحفظ…* while saving.
   - **Appointments → Book:** type one letter in the patient search; the hint is in Arabic. Search for a patient; *جارٍ البحث…* shows, then the result.
   - **Change password** (from your account menu) is in Arabic.
   - **System → Readiness** shows the check names and the summary in Arabic.
3. Switch back to **English:** everything reads as before, apart from the small capitalisation changes.

When you've finished, press Enter in the script, then type `YES` to commit and push. Open the PR, merge it, run `git switch main` and `git pull`, and send me its number and the CI result. **Tell me what you'd like for the home page's contact form.**

## Next: M7c

Every success and error message from the screens and services, in the person's language.
