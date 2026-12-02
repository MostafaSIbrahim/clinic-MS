# D3: update the live site to the finished version

The live site (safyaclinic.runasp.net, site83728) was built in D2b at the `WriteOffReasons` migration (9 Nov 2026). Since then the roadmap finished (P8–P9, M1–M8). This brings the live site up to `main`, **keeping its data**: four database updates, then a publish.

**Result (2 Dec 2026): done.** The four updates ran (the live database is now at `20261123212254_ClinicProfile`), the site was published from `main` at PR 90, and all 12 step 8 checks passed. The admin password was reset on the way (see *Locked out of the admin account* below).

**Still no real patients** until the go-live gate in `D2-go-live-gate.md` has passed (hosting choice A or B, and the lawyer check).

| | |
|---|---|
| Before you start | `main` is green in GitHub (PR 90 or later) |
| You need | The MonsterASP control panel; **SSMS**; Visual Studio with the `site83728-WebDeploy` profile |
| Time | About 30 minutes |
| Data | Kept. A `.bak` backup is taken first |

Keep every password and connection string to yourself. Never send them to me, put them in git, or paste them into a chat.

## What changes in the live database

| Migration | What it does |
|---|---|
| `20261110160000_SupervisorsIncludeFrontDesk` (P8a) | The Supervisor group gets the front-desk permissions, so a supervisor needs no other group |
| `20261112130000_ReceptionCannotAdjustPayments` (P9a) | The Reception group loses *change and cancel payments*; supervisors keep it |
| `20261113220434_PatientPlanAndExtraItems` (M4d) | New tables for a patient's own nutrition plan and extra items |
| `20261123212254_ClinicProfile` (M5d) | New table for the clinic profile: name, tagline and address in English and Arabic, phones, email and a licence line, used on printouts and the home page |

The first two change the **Supervisor** and **Reception** groups. If you changed those groups on the live site by hand, check them in **Settings → Permission groups** afterwards (step 8).

---

## Step 1: the script (your PC)

```powershell
cd D:\MyDevWork\clinic-MS
git switch main
git pull
dotnet run --project SafyaClinic\tests\DeploymentChecks -- D:\MyDevWork\migrations-idempotent.sql
```

It must print `Model changes without a migration: False`. The script is **idempotent**: on the live database it runs only the migrations that are missing, so the four above.

## Step 2: check the live database (read-only, SSMS)

Connect to the live database as in D2b step 4b. In a **New Query** on it:

```sql
SELECT TOP 5 MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId DESC;
```

| You see first | Means |
|---|---|
| `20261109181730_WriteOffReasons` | As expected: the four updates are missing. Continue |
| `20261123212254_ClinicProfile` | The updates are already there. Skip steps 4–5 |
| Something else, or the table is missing | **Stop** and send me what you see (it holds no passwords) |

## Step 3: back up

1. Control panel → **Databases** → the live database → **Backup**. Wait until it finishes.
2. **Download** the `.bak` and keep it with the other backups (the D2d routine).

If anything later goes wrong, this file brings the database back exactly as it is now.

## Step 4: stop the site

Control panel → **site83728** → **Stop**.

## Step 5: run the script (SSMS)

1. Right-click **the live database** → **New Query**. Check the toolbar's database drop-down shows the live database, not `master`.
2. **File → Open → File…** → `D:\MyDevWork\migrations-idempotent.sql`. Check the drop-down again.
3. Ignore red underlines and the Error List (see D2b 4c). Press **F5**.
4. The **Messages** tab must end with *Commands completed successfully*, with **no red `Msg …` lines**.
5. Run the step 2 query again. The first line must be `20261123212254_ClinicProfile`.

If a red error appears: **stop**, don't run it again, and send me the red message. Each migration runs in its own transaction, so a failed one leaves nothing half-applied.

## Step 6: publish (Visual Studio)

Right-click **SafyaClinic.Web** → **Publish** → **site83728-WebDeploy** → **Publish**.

The server's `appsettings.json` and `App_Data` are kept. The profile leaves files that the new version no longer has on the server (the third-party files M8b removed); they're harmless, and no page loads them.

## Step 7: start the site

Control panel → site83728 → **Start**.

## Step 8: checks

| # | Check | Expected |
|---|---|---|
| 1 | `https://safyaclinic.runasp.net/health` | `Healthy` |
| 2 | Sign in as your admin | The dashboard opens |
| 3 | `/System/Readiness` | **Problem** count 0 |
| 4 | **Settings** | The Settings page with People, Clinic and Catalogues groups |
| 5 | **Settings → Clinic profile** | Shows the details from `appsettings.json` (*not saved yet*). Check them, correct anything, and **Save**. From now on printouts use this page, not the file |
| 6 | **Settings → Permission groups → Supervisor** | Includes the front-desk permissions (booking, check-in, collect) |
| 7 | **Settings → Permission groups → Reception** | No *change or cancel payments* |
| 8 | **العربية**, then open the dashboard, a patient and the Settings page | Everything in Arabic, right to left. Then switch back |
| 9 | With the test patient: book, check in, collect a payment, then **Print receipt** | The receipt shows the clinic profile's details, in English and Arabic |
| 10 | The test patient's **Visits** tab → **Visit history** | The printout opens |
| 11 | The home page `https://safyaclinic.runasp.net/` (signed out) | Opens in Arabic, with the clinic profile's name and phone |
| 12 | Control panel → **Restart**, then reload | Still signed in |

## Send me

The step 8 results (✓ or what you saw) and a screenshot of the readiness page (it holds no secrets).

## If something goes wrong

| Problem | What to do |
|---|---|
| The script fails in step 5 | Don't continue or rerun. Send me the red message |
| The site doesn't start and the error lists missing migrations | Step 5 ran against another database. Check the database name in SSMS and in `appsettings.json` |
| The site shows an error after step 7 | File Manager → `App_Data/logs` → send me the last few lines of today's file |
| You need to go back | Stop the site and restore the step 3 `.bak` in the control panel. Then tell me: I'll give you the exact version to publish that matches the restored database |

## Locked out of the admin account

If nobody can sign in as an admin, the site can't reset it (the first-admin seed only runs on an empty database). After a backup:

1. On the live database, find the admin accounts (read-only): `Users` joined to `UserGroups` and `PermissionGroups` where `SystemKey = N'Admin'`.
2. Copy a `PasswordHash` from an account whose password you know, for example a test account on your PC's database. Hashes carry their own salt, so they work in any database.
3. On the live database, set that hash on the admin account with `MustChangePassword = 1`, `FailedLoginCount = 0`, `LockoutEndUtc = NULL` and a new `SecurityStamp`. It must affect **1 row**.
4. Sign in. The site asks for a new password straight away; choose a long one and keep it in a password manager.

If another admin can still sign in, use **Settings → Users → Reset password** instead.
