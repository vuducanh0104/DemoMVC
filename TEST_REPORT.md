# DemoMVC Automated Test Report

**Date:** 2026-11-30

**Target:** ASP.NET Core MVC / .NET 10

**Test runner:** VSTest through `Microsoft.NET.Test.Sdk` and xUnit 2

**Final result:** **26 PASS, 0 FAIL, 0 SKIP; 100% of executed tests passed**

## 1. Test architecture

- Added `DemoMVC.Tests`, targeting `net10.0` and referencing the existing web project.
- Each test creates a dedicated SQLite `Data Source=:memory:` connection, keeps it open for the test lifetime, and initializes only that in-memory database with `EnsureCreatedAsync`.
- No test starts the production web host. The fixture does not read application settings, user secrets, or any file-database connection string.
- Identity tests use synthetic test-only accounts/configuration. Emails are captured by `TestEmailSink`; no SMTP service is called.
- Controller tests invoke actions directly with a test `HttpContext`. They exercise database-backed action logic but do not replace full HTTP middleware/model-binding tests.
- Build and test ran in the separate `Test` configuration because an existing `DemoMVC.exe` process held the default Debug output open. That process was not stopped.

## 2. Test project and files

Project: `DemoMVC.Tests/DemoMVC.Tests.csproj`

- `AccountTests.cs` — registration email sink and confirmed-email sign-in policy.
- `IdentityPermissionTests.cs` — seeder, permission handler, authorization/antiforgery metadata, and registration-model validation.
- `StudentDepartmentTests.cs` — student/department actions, validation, search, pagination, and relationship behavior.
- `StudentImportTests.cs` — Excel template, preview validation, confirmation, and preview ownership/replay.
- `TestDatabase.cs` — per-test in-memory SQLite and controller setup.
- `TestEmailSink.cs` — local, recording email replacement.
- `TestUrlHelper.cs` — deterministic URL helper for account tests.
- `GlobalUsings.cs` — xUnit and test dependency imports.

The web project excludes `DemoMVC.Tests/**/*.cs` from its default compile glob so test source is not compiled into the application.

## 3. Executed tests

| Test group | PASS | FAIL | SKIP |
|---|---:|---:|---:|
| Student and department | 12 | 0 | 0 |
| Identity and permissions | 7 | 0 | 0 |
| Account | 2 | 0 | 0 |
| Excel import | 5 | 0 | 0 |
| **Total** | **26** | **0** | **0** |

**Success rate:** 26 / 26 = **100%**.
**NOT RUN / BLOCKED tests are not included in this execution count.**

The final execution was:

```text
dotnet test .\DemoMVC.Tests\DemoMVC.Tests.csproj --configuration Test --no-build --verbosity minimal
Passed! - Failed: 0, Passed: 26, Skipped: 0, Total: 26
```

Build verification:

```text
dotnet build .\DemoMVC.csproj --configuration Test --no-restore --verbosity minimal
Build succeeded. 0 Warning(s), 0 Error(s)
```

## 4. Coverage and results

### Student and department

**PASS:** sequential next student-code generation using year/system/major prefix; invalid department rejection; rejection of admission-year changes during edit; Vietnamese search combined with pagination; out-of-range page clamping and department filter; missing student details; department creation with trimming; duplicate department-code rejection; prevention of department deletion while students reference it; Vietnamese department search; student data-annotation validation; SQL-LIKE wildcard escaping.

### Identity, account, and permissions

**PASS:** seeder creates expected roles/admin and Manager permission claims; repeated seeding is idempotent and does not reset an existing admin password; missing seed settings, weak password, and username/email conflict are rejected; permission handler permits Admin/claimed permission and rejects an unclaimed User; controller authorization and antiforgery attributes are present; registration model validation; registration creates an unconfirmed User-role account and sends its confirmation message only to the local email sink; correct password is not sufficient to sign in before email confirmation.

### Excel import

**PASS:** template workbook shape; non-Excel extension rejection without database writes; valid row preview and import; preview token cannot be replayed after success; unknown department and malformed student code are marked invalid without importing; preview token belonging to another user is rejected.

### UI source inspection

**INSPECTED, NOT BROWSER-TESTED:** user-management, student-list, import, pagination Razor views and `wwwroot/js/site.js`. Source inspection confirms responsive Bootstrap layout classes, table wrappers, pagination links preserving search/filter values, modal AJAX handling, disabled submit button during request, server-error messaging, and antiforgery-capable form helpers. These observations are not browser test results.

## 5. Errors found and fixes

- No application behavior defect was confirmed by the executed tests.
- Test implementation/setup issues were corrected: the new source initially needed exclusion from the web project's recursive compile, a missing test namespace/reference was added, and the import preview store was registered in the test fixture.
- One intermediate test run failed because that fixture registration was missing; after correction, the complete suite passed. This was a test-fixture error, not a product test failure.
- Initial Debug build attempts could not replace a locked output executable/DLL. The existing process was left running; builds/tests then succeeded in the separate `Test` configuration.
- No production business logic was changed for the purpose of making tests pass.

## 6. Not run / blocked

The following are **NOT RUN**; a green result must not be inferred:

- Full-host HTTP integration tests, middleware authorization responses, actual CSRF rejection, and real model binding.
- Browser automation, desktop/tablet/mobile visual validation, and interactive modal/AJAX verification.
- Concurrent student-code allocation and concurrent import/idempotency race tests.
- Full CRUD permutations such as student deletion, department edit/detail/delete without references, and user/role management actions.
- Password reset/change, lockout, confirmation resend, and invalid/expired Identity token flows.
- User/role list pagination and all search/filter combinations.
- Excel file-size/expanded-archive limits, formula rejection, in-workbook duplicates, database duplicate-at-confirmation, rollback after a multi-row failure, and upload abuse cases.
- Dedicated XSS, SQL injection, IDOR, mass assignment, sensitive-log, stack-trace, and broader access-control testing.
- Automated responsive/layout/accessibility assertions.

**BLOCKED:** Full-host testing was deliberately not attempted. The current `Program.cs` hardcodes the absolute `App_Test.db` path and runs Identity seeding during host startup; starting the app or a `WebApplicationFactory` could write to that protected database. Safely testing the full HTTP pipeline requires an application test-host configuration that injects an isolated database without executing the production startup path.

## 7. Security assessment

**PASS (focused checks only):** permission handler role/claim decisions, authorization and antiforgery metadata, email-confirmation sign-in policy, invalid registration model, import preview ownership, and no import write on the tested invalid-upload/preview paths.

**NOT RUN:** This is not a penetration test or a complete security audit. Direct HTTP enforcement, CSRF token rejection, XSS/SQLi payload handling, IDOR, upload resource limits, mass assignment, logging disclosure, and error-page disclosure were not exercised end-to-end.

## 8. Database and repository safety

- Tests used only a live SQLite in-memory connection and called `EnsureCreatedAsync` on it. No `Migrate`, `Database.Update`, or production seeder invocation was run against a file database.
- Hashes below were recorded before testing and verified unchanged after testing:

| Database | SHA-256 before and after |
|---|---|
| `App.db` | `EF50A2AC3251C36FA75786C350F2958C16C923105B8C6492A0C2C5FB424167DF` |
| `App_Test.db` | `6D19AEC94D4263ADDA92D109E1D89DF183590CDED4C3E085EAA7D74D46ECEF61` |
| `App_Before_2_2_2.db` | `52AAD9F13717FDF8D5722CBD810E8F567F02A745F38C66BCE6A61041F575B0CC` |
| `App_Before_2_2_5.db` | `52AAD9F13717FDF8D5722CBD810E8F567F02A745F38C66BCE6A61041F575B0CC` |

- No migration file was edited by this test work. Migration/snapshot changes already present in the initial working tree were left untouched.
- `git diff --check` completed successfully (exit code 0).
- No Git add, commit, push, reset, clean, or checkout operation was performed. The repository already contained staged, unstaged, and untracked changes before work began; those changes were preserved.

## 9. Recommendations

1. Add a test-host entry point that injects a test-only SQLite connection and disables production seeding/configuration access; then add HTTP-level authorization, antiforgery, model-binding, and error-response tests.
2. Add deterministic concurrency tests for student-code generation and multi-row import transaction rollback.
3. Add focused account/user/role management and import edge-case tests from the NOT RUN list.
4. Add browser automation only after confirming an isolated test host and an available browser/runtime; validate modal behavior, keyboard/accessibility, and responsive breakpoints.
