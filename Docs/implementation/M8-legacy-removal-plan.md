# M8 plan: legacy removal

Group 4, item **M8** of the roadmap, and the last item: remove what's left of the old look and old code now that every screen uses the shared design. That covers old styles, inline styles, unused pieces, stale translations and build warnings, followed by a final accessibility sweep.

Acceptance (from the roadmap):
- **No inline styles** in the app's screens, and **no colours written outside the design tokens**.
- **No unused partials, styles or code** left from before the redesign.
- **The final accessibility check passes** on every screen, in English and Arabic.

**Approved 30 Nov 2026** ("M8 approved") with the recommended choices: the old visit-history address stays until after go-live; the home page keeps its look with brand colours; build warnings become errors once they reach zero.

## What I found

| Area | Today |
|---|---|
| **Inline styles in views** | 15 left, in 10 views: <ul><li>*Sign-in page:* the purple background gradient (3 hex colours), the card's width and corner radius, and a hidden error summary.</li><li>*Form card widths:* Follow-ups Book, Reservations Create and Edit, and Patients Edit basic and Edit medical each set their card's width by hand (600, 700 or 800 px).</li><li>*Dashboard payment line details:* a scroll box and a header row that stays in place.</li><li>*Attachment preview:* the dialog's height, plus the picture and PDF frame styles written inside its script.</li><li>*Registered pop-up:* its card width.</li><li>*Home page:* the Instagram embed.</li></ul> |
| **Styles set from scripts** | The medicine search list and the patient picker set their own position, height and scrolling in code. Showing and hiding the list is normal script work and stays |
| **`<style>` blocks** | Two: <ul><li>the print layout's page size and margins, which depend on the paper chosen, so they stay;</li><li>the public home page's own design, about 120 lines with **12 hex colours** outside the tokens.</li></ul> |
| **Unused partials and views** | None. Every partial and view is used |
| **Unused style classes** | 4 classes in `site.css` are used by no view or script: `brand-title`, `min-width-0`, `sidebar-footer`, `wrap-anywhere`. The other classes that a search can't find are built in code, so they stay |
| **Stale translations** | About 30 resource keys look unused. Most are old screen text that no longer exists, for example: <ul><li>*Appointment Board*, *Write Off*, *In Progress*, *On Hold*;</li><li>*Reservation history report*, *Billing Error*, *Staff Or Family*;</li><li>old nutrition texts such as *"Planned: {0} {1}"* and *"This package has no injections or vitamins."*</li></ul>A few are false alarms, because the code builds them from pieces. Each key is checked by hand before it goes. There are also **3 keys that differ only in capitals** (*Phone number*, *Collect payment*, *Write off*), which the build already warns about |
| **Unused code** | <ul><li>The nutrition service still has its own add, edit and delete for injection and vitamin types. The single catalogue editor (M5a) replaced them, and nothing calls them now.</li><li>The old visit-history address now only redirects to the new page (M6b). It's kept so old bookmarks keep working.</li></ul> |
| **Unused third-party files** | Bootstrap ships 8.4 MB of files. The app loads three of them: the left-to-right and right-to-left style sheets, and the script bundle. The grid-only, reboot-only and utilities-only builds, the unminified copies and the other script builds are never loaded |
| **Build warnings** | <ul><li>Possible-null warnings in the nutrition, patient record and reservation services and the weekly follow-up repository.</li><li>xUnit style warnings in the localisation tests.</li><li>The duplicate-key warnings above.</li></ul> |
| **Accessibility checks** | The browser test checks about 38 screens in English and Arabic at three widths. Some aren't in its list yet: <ul><li>the patient list and the add and edit patient forms;</li><li>booking and editing a reservation, and the follow-ups list;</li><li>change password;</li><li>the printouts: prescription, lab slip, visit history (M6b), payment history and receipt (M6c)</li></ul> |
| **The browser test in GitHub** | It runs on every pull request, but it isn't a **required** check yet, so a pull request can be merged while it fails. The workflow file already says to mark it required |

## Slices

| Slice | Content | Risk |
|---|---|---|
| **M8a: Inline styles and the home page stylesheet** | <ul><li>Each inline style becomes a class, using the usual order: token, then shared component, then layout utility, then a page-specific class only where nothing shared fits.</li><li>*New shared pieces:* a form-card width utility (`.form-card` in narrow, medium and wide sizes) for the five form screens and the pop-up; a scroll box with a fixed header row for tables in dialogs; a sign-in background built from brand tokens.</li><li>The attachment preview and the two lists set from scripts use classes instead.</li><li>The home page's design moves to its own `home.css`, with its colours taken from the tokens.</li><li>The sign-in error summary keeps its behaviour: hidden until there's an error.</li><li>A **new test** fails if a view has a `style=""` attribute or a `<style>` block, outside a short list of exceptions: the print layout's page size and the component samples page. The same test also fails on a hex colour in a view or a script.</li></ul>**Nothing changes in how screens behave**; they should look the same | Low–Medium. The sign-in page and the home page are the most visible. Before and after screenshots of both, in both languages |
| **M8b: Unused styles, translations, code and files** | <ul><li>Remove the 4 unused style classes.</li><li>Remove the stale translation keys after checking each one by hand, and merge the 3 keys that differ only in capitals.</li><li>Remove the unused nutrition add, edit and delete for injection and vitamin types, with their unused DTOs.</li><li>Remove the Bootstrap files the app never loads, and update the third-party README.</li><li>A **new test** fails if a resource key isn't used anywhere in the code, views or scripts, with a short list for keys that the code builds from pieces.</li></ul> | Low. Every removal is checked by the build and the existing tests: the translation tests, the access list and the browser test |
| **M8c: Warnings to zero and the final accessibility sweep** | <ul><li>Fix the possible-null warnings, keeping behaviour the same: each one gets a real check or a clear reason it can't be null.</li><li>Fix the xUnit warnings.</li><li>The build then treats warnings as errors, so no new ones creep in (decision 3).</li><li>The browser test's screen list gains every screen it doesn't check yet, in both languages.</li><li>Anything that the run finds is fixed.</li><li>**You** mark the browser test (`e2e`) as a required check in GitHub. It's a repository setting, so I don't change it.</li></ul> | Low–Medium. The null fixes touch four busy services. Each fix keeps the current result and is covered by the existing tests |

Each slice follows the usual flow: I implement it, you run the script, check and push. **No database changes.**

## Decisions for you

1. **The old visit-history address**, which now only redirects (M6b).
   - *Recommended:* **keep it until after go-live**, then remove it in a later clean-up. Staff may have it bookmarked, and the redirect costs nothing.
   - *Alternative:* remove it now. Old bookmarks would then show the "page not found" screen.
2. **The public home page's look.**
   - *Recommended:* **keep its look exactly as it is.** Only move its styles into `home.css` and swap the hex colours for the closest brand tokens. Any colour without a close token gets a new token named for its role.
   - *Alternative:* restyle it with the staff app's components. That's a design change, so it would come with its own screenshots for you to approve first.
3. **Treat build warnings as errors** once they reach zero.
   - *Recommended:* **yes, for the app's own projects.** A new warning then stops the build, and the build log shows where it is.
   - *Alternative:* keep warnings as warnings, and just fix today's.

## Risks

| Risk | Handling |
|---|---|
| A style moved into a class looks slightly different, for example a card width or the sign-in background | Before and after screenshots of the changed screens, in both languages. The browser test's screen check runs on all of them |
| A translation key that looked unused is actually built in code, and an Arabic screen falls back to English | Each key is checked by hand. The untranslated-text and message tests (M7) fail if any text the app shows has no Arabic |
| Removing Bootstrap files breaks a page that loads one of them | A search shows every page loads only the three files that are kept. The browser test opens every screen |
| A null fix changes a result | Each fix keeps today's behaviour. The existing service tests cover the four services |
| A required browser test blocks a merge when it fails for a reason outside the change, such as a slow CI machine | The run can be restarted from GitHub. If that happens often, the test can retry once on CI |

## Rollback

Each slice is reverted on its own by reverting its PR's merge commit. Marking the browser test as required can be undone in the repository settings.

## After M8

M8 completes the roadmap. Left before go-live:
- **The right-to-left checklist** in `M7d-right-to-left-review.md`, for you to fill in.
- **The home page contact form:** hide it, replace it with phone and WhatsApp links, or save messages to a new table.
- **Live database updates:** run the update script (generated with `--idempotent`) for the P8a, P9a, M4d and M5d migrations before the next live publish.
- **The go-live gate** (`D2-go-live-gate.md`).
