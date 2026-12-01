# M8a: inline styles and the home page stylesheet

First slice of [M8](M8-legacy-removal-plan.md). Every inline style left in the screens and scripts is now a class in the style sheets, and the public home page's own design moves to `css/home.css`, with its colours taken from the design tokens. A new test stops inline styles and colour values from coming back.

**No database changes. Rules and actions unchanged.**

## What changed

| Where | Before | Now |
|---|---|---|
| **Sign-in page** | Background gradient with 3 hex colours, card width and radius written on the page. An error summary hidden with `display:none` that never showed (the errors are listed in the alert under it) | `.auth-backdrop` (the gradient is the new `--gradient-sign-in` token) and `.auth-card`. The always-hidden summary is removed; the error alert is unchanged |
| **Form cards** (Follow-ups Book, Reservations Create and Edit, Patients Edit basic and Edit medical, the registered pop-up) | `max-width` written on each card | Shared `.form-card` (700 px) with `--narrow` (400), `--compact` (600) and `--wide` (800). Same widths as before |
| **Registered pop-up** | Plain Bootstrap: blue button, default font | Loads the app's fonts, tokens, Bootstrap bridge and `site.css` like every other screen, so its button and font match the booking screen it opens from |
| **Dashboard payment line details** | Scroll box and fixed header row written on the page | Shared `.table-scroll`: the table scrolls inside 420 px and its header row stays in view |
| **Attachment preview** | Height, picture and PDF frame styles written on the page and inside its script | `.attachment-preview__body`, `__image` and `__frame`. The file name in the picture's `alt` is now escaped like the rest of the dialog, and the PDF frame has a title for screen readers |
| **Medicine search and patient picker** | Position, layer, height and scrolling set from the script | Shared `.suggestion-list` (and `--below` for the medicine list, which opens under its box). Showing and hiding still happens in the script |
| **Public home page** | A 150-line `<style>` block with about 20 hex colours and 10 `rgba()` values; the Instagram post's style written on the page | `css/home.css`, loaded after the tokens. Colours use the tokens; see below |

### Colours on the home page

The look is kept. Each colour became the matching token, or the closest one:

| Was | Now | Change you can see |
|---|---|---|
| Violet `#5B21B6`, gradient to `#7C3AED` | `--color-primary`, `--gradient-brand` | None (same values) |
| Page `#F8FAFC`, text `#1E293B` | `--color-bg-page`, `--color-text` | Barely: the brand's off-white and ink |
| Teal `#0D9488` / `#0F766E` | `--color-accent` / `--color-accent-hover` | The *Staff sign-in* and *Visit our Instagram* buttons and the *Coming soon* badges use the brand's teal. It's slightly bluer, and the button text now meets the contrast rule (5.4:1 instead of 3.7:1) |
| Footer `#0F172A` with `#94A3B8` text | `--color-surface-inverse` with `--color-text-inverse-muted` | The footer is the brand's dark violet-ink, with lighter text |
| Shadows and tints in `rgba()` | The same strengths, mixed from the tokens with `color-mix()` | None |
| Instagram and Facebook colours | New third-party tokens `--social-instagram`, `--social-facebook` | None |

### New tokens

Added to `tokens.css` and to the specification copy in `Docs/design/tokens.css` (the test keeps them identical):

- Primitives: `--violet-500` (#7C3AED, gradients only), `--violet-950` (#171223, sign-in background only).
- Semantic: `--color-brand-bright`, `--gradient-brand`, `--gradient-sign-in`, `--color-surface-inverse`, `--color-text-inverse-muted`.
- Layers: `--z-suggestions` (1050, as before).
- Third-party: `--social-facebook`, `--social-instagram`.

## Tests

New tests in `DesignTokensTests`:

| Test | Fails when |
|---|---|
| `Views_have_no_inline_styles` | A view has `style=""` or a `<style>` block. Exceptions: the print layout's `<style>` (paper size) and the component samples page |
| `Views_and_scripts_have_no_colour_values` | A view or script has a hex colour or `rgb()`/`rgba()` |
| `Scripts_set_classes_not_styles` | A script sets a style other than `display`, uses `cssText`, or writes `style=` into HTML |
| `Public_pages_load_their_styles_after_the_tokens` | The home page or the pop-up loads its styles before `tokens.css` |
| `Shared_styles_use_tokens_not_colour_values` | Now also checks `home.css` |

## Files

- `Docs/design/tokens.css`, `wwwroot/css/tokens.css`: new tokens.
- `wwwroot/css/site.css`: the M8a section (sign-in, form cards, table scroll, suggestion lists, attachment preview).
- `wwwroot/css/home.css`: **new**.
- Views: `Auth/Login`, `FollowUps/Book`, `Home/Index`, `Patients/CreateSuccessPopup`, `Patients/EditBasic`, `Patients/EditMedical`, `Reservations/Create`, `Reservations/Edit`, `Shared/_AttachmentPreviewModal`, `Shared/_DashboardLineDetails`.
- Scripts: `medicine-autocomplete.js`, `reservation-patient-picker.js`.
- `tests/.../Web/DesignTokensTests.cs`.

## Manual check

In English and Arabic:
1. **Sign-in page:** same purple background and white card as before; a wrong password still shows the red message.
2. **Home page:** same layout, gradient buttons and cards. The teal buttons are slightly bluer; the footer is dark violet. The Instagram post still loads.
3. **Book a reservation:** the patient search list opens under the box and scrolls. Register a new patient: the pop-up has the violet button.
4. **Consultation, prescription:** the medicine search list opens under the box, and the arrow keys and Enter still work.
5. **Dashboard:** open a payment line's details. The list scrolls and the header row stays in view.
6. **Patient, records:** preview a picture and a PDF attachment.
7. **Form widths:** Edit basic, Edit medical, Reservations Create and Edit, and Follow-ups Book look as wide as before.

## Rollback

Revert the PR's merge commit.
