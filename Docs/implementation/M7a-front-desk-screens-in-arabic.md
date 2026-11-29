# Slice M7a: front-desk screens in Arabic

Group 4, item **M7** (Arabic completion), slice a. Follows the approved plan (`M7-arabic-completion-plan.md`, approved 29 Nov 2026).

**Claude implemented this slice at the owner's request.** The owner runs one command, does the manual check, and pushes.

| | |
|---|---|
| Branch | `feature/m7a-front-desk-arabic` (from `main` after the M6c PR) |
| Database | None |

## Behaviour change

**1. Seven screens are now in English and Arabic.** Every heading, label, button, hint, placeholder, empty message and confirmation follows the language setting:

| Screen | Address |
|---|---|
| Reservations (find a reservation) | `/Reservations` |
| New reservation (full form) | `/Reservations/Create` |
| Edit reservation | `/Reservations/Edit/…` |
| Reservation details | `/Reservations/Details/…` |
| Doctor queues / My queue | `/Reservations/Queue` |
| Patient follow-ups | `/FollowUps` |
| Book follow-up | `/FollowUps/Book?recordId=…` |

The payment summary link shown with *Payment coverage* is translated too.

**2. Small consistency fixes on these screens:**
- **Status:** the reservation's status uses the shared badge (text with its status colour) instead of a colour set inside the page. It shows, for example, *No Show* in words rather than *NoShow*.
- **Queue:** the status column uses the same shared badge.
- **Headings:** each screen has a proper page heading. *New reservation*, *Edit reservation*, *Book follow-up* and *Reservation details* had none, which screen readers use to find their way.
- **Buttons in a list** (*Open reservation*, *Check in*, *View patient*, *Book follow-up*, *Dismiss*) say which patient they're for to screen readers.
- **A few labels lose a capital letter** to match the rest of the app: *Check in*, *Save changes*, *Open consultation*, *Follow-up date*.

**3. Fix:** on *Patient follow-ups*, *Overdue* and *Due today* now use the clinic's date instead of the server's. Near midnight, a follow-up could otherwise show as due on the wrong day.

**4. In Arabic and English** (+84 translations).

## Unchanged

- Every rule and action: booking, moving, cancelling, check-in, starting a consultation, status changes, collecting, dismissing follow-ups.
- Who can see and do what.
- The browser test still runs in English and finds the buttons by the same English names.

## Tests

**A new test, `UntranslatedTextTests`,** reads the views and fails if a covered view has any of these that aren't translated:
- visible text;
- placeholders, titles, `aria-label`s, `alt` texts;
- confirmation or hint texts (`data-confirm`, `data-message`, `data-on`, `data-off`);
- text that starts in English and then shows a value, such as `Doctor: @Model.DoctorName`.

It covers the Reservations and Follow-ups screens now, and grows with M7b until it covers every view. A second test checks that it finds plain text and attributes but not translations, comments or code.

**The localisation test** checks that every new text has its Arabic and keeps the same placeholders.

## Files

| Action | Path |
|---|---|
| Add | `tests/.../Web/UntranslatedTextTests.cs`, the M7 plan, this document |
| Edit | `Web/Views/Reservations/Index.cshtml`, `Create.cshtml`, `Edit.cshtml`, `Details.cshtml`, `Queue.cshtml`; `Web/Views/FollowUps/Index.cshtml`, `Book.cshtml`; `Web/Views/Shared/_PaymentStatusToggle.cshtml`; `Web/Resources/SharedResource.ar.resx` (+84) |

## Rollback

Revert the PR's merge commit.

---

## Your steps

In PowerShell, on the latest `main`:

```powershell
.\.assessment\slice.ps1 -Branch feature/m7a-front-desk-arabic `
  -Message 'M7a: reservations, queue and follow-ups screens in English and Arabic; untranslated-text test'
```

### Manual check (while the app runs)

Switch to **العربية**, then:

1. **Appointments → a booking → Open:** the reservation details are in Arabic, including the status badge, the queue box, *Update status*, *Payment* and *Clinical*. **Cancel** asks in Arabic.
2. **Edit** on that reservation, and **New reservation (full form)** from *Reservations*: the labels, hints and buttons are in Arabic. Choosing a past time shows the Arabic message.
3. **Doctor queues:** the filters, counts, status badges, buttons and the *Not checked in yet* list are in Arabic. *Auto-update on* changes to *paused* in Arabic when pressed.
4. **Reservations:** filter by a date; the table and *View* are in Arabic.
5. **Patient follow-ups:** the filters, table and the **Dismiss** dialog are in Arabic. **Book follow-up** opens the booking form in Arabic.
6. Switch back to **English:** everything reads as before, apart from the small capitalisation changes listed above.

When you've finished, press Enter in the script, then type `YES` to commit and push. Open the PR, merge it, run `git switch main` and `git pull`, and send me its number and the CI result.

## Next: M7b

The patients, account and system screens, the browser's form messages and the four scripts in Arabic. The untranslated-text test then covers every view.
