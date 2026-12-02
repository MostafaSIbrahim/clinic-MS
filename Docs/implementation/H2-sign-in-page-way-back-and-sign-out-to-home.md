# H2: a way back from the sign-in page, and signing out ends on the home page

Asked on 2 Dec 2026:
- A visitor who opens **Staff sign-in** on the home page had no way back except the browser's back button.
- Signing out took staff to the sign-in page, not the home page.

**No database changes. Rules unchanged.**

## What changes

| Where | Before | Now |
|---|---|---|
| **Sign-in page** | Only the logo linked to the home page, and nothing showed it was a link | A **Back to the home page** link under the Sign in button (Arabic: العودة إلى الصفحة الرئيسية). Its arrow points back in either language |
| **Sign out** (the user menu) | Went to the sign-in page | Goes to the **home page** |

**Unchanged:**
- **After changing a password,** the user still goes to the sign-in page, to sign in with the new password.
- **When a session ends or a page needs signing in,** the user still goes to the sign-in page, and back to that page after signing in.

## Files

- `SafyaClinic.Web/Controllers/AuthController.cs`: `Logout` redirects to `Home/Index`.
- `SafyaClinic.Web/Views/Auth/Login.cshtml`: the link.
- `SafyaClinic.Web/Resources/SharedResource.ar.resx`: one new text.
- `tests/.../Web/SignInPageTests.cs` (**new**): signing out goes to the home page, and the sign-in page has the link.

## Run it

```
.\.assessment\slice.ps1 -Branch feature/h2-sign-in-way-back -Message 'H2: way back from the sign-in page, sign out to the home page'
```

## Manual check

1. Home page → **Staff sign-in** → **Back to the home page**: the home page opens. Do it in Arabic too: the arrow points right.
2. Sign in, then **Sign out** from the user menu: the home page opens, signed out.
3. Change your password: you're asked to sign in again (unchanged).

## Live site

No database update: publish and start. Then do checks 1 and 2 on the live site.

## Rollback

Revert the PR's merge commit.
