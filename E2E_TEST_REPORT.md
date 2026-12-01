# DemoMVC E2E Test Report

**Final refresh:** 2026-12-01

## Result

The final refresh passed in real execution. No test cases were skipped or blocked.

| Suite | Executed | PASS | FAIL | SKIP | Success |
|---|---:|---:|---:|---:|---:|
| Playwright E2E | 10 | 10 | 0 | 0 | 100% |
| Existing xUnit suite, including database safety checks | 51 | 51 | 0 | 0 | 100% |
| **Combined** | **61** | **61** | **0** | **0** | **100%** |

These are results from the final executions, not inferred from build success. `BLOCKED: 0`. Coverage not executed is listed below as `NOT RUN`.

## Environment and isolation

- .NET SDK: 10.0.400; target framework: `net10.0`.
- Browser: installed Microsoft Edge, headless Chromium engine 158.
- Browser automation: Microsoft.Playwright 1.65.1; xUnit 2.9.3; Microsoft.NET.Test.Sdk 17.14.1.
- No `.sln`/`.slnx` file was present. The application and both test projects were built/run directly.
- The E2E database did not exist at the start. It was created once at `App_E2E_Test.db` using SQLite online backup from read-only `App_Test.db`; an existing destination is never overwritten.
- Before the host/Seeder started, the source and copy passed SQLite `integrity_check`, `foreign_key_check`, and required-schema checks. `App_Test.db`'s hash was checked before and after snapshotting.
- E2E requires environment-only test settings and the exact `App_E2E_Test.db` path under the application content root. Other environments retain the `App_Test.db` path guard. No fallback to `App.db` or `App_Test.db` is permitted in E2E.
- The host used a temporary HTTPS certificate and the local in-memory [E2eEmailSink.cs](./Services/E2eEmailSink.cs); no external email was sent. No real credentials or User Secrets were read.
- No migration or `Database.Update()` was run.

### Database hashes

| File | Final SHA-256 | Result |
|---|---|---|
| `App.db` | `EF50A2AC3251C36FA75786C350F2958C16C923105B8C6492A0C2C5FB424167DF` | Matches supplied expected hash |
| `App_Test.db` | `6D19AEC94D4263ADDA92D109E1D89DF183590CDED4C3E085EAA7D74D46ECEF61` | Unchanged; used as read-only source |
| `App_Before_2_2_2.db` | `52AAD9F13717FDF8D5722CBD810E8F567F02A745F38C66BCE6A61041F575B0CC` | **NOT VERIFIED** against supplied baseline |
| `App_Before_2_2_5.db` | `52AAD9F13717FDF8D5722CBD810E8F567F02A745F38C66BCE6A61041F575B0CC` | **NOT VERIFIED** against supplied baseline |
| `App_E2E_Test.db` | `16FB4F2F24AFF8221F4B7B0B257B779A6E46CE35F8A85E437BE0E24E11DDFDCD` | Isolated test copy; final hash after writes and cleanup |

The supplied backup baseline string is 65 characters, so it is not a valid SHA-256 value. The actual backup hashes above are 64 characters and match each other; they are not reported as matching the malformed baseline. The latest pre-run E2E copy hash was `68E3341B56B6666F6D29F499A4EB0418D2DDCDD705A02A64E7A4737A304812E7`. The final hash after the focused asset run and the complete suite was `16FB4F2F24AFF8221F4B7B0B257B779A6E46CE35F8A85E437BE0E24E11DDFDCD`. The copy is permitted to change during E2E; cleanup and fixture writes affect its hash.

Final read-only checks passed for the E2E copy. Counts of `E2E_TEST_`-marked users, students, and departments matched the source baseline after fixture cleanup. No copied source database was deleted or overwritten.

## Test projects and executed coverage

- [DemoMVC.E2E.Tests.csproj](./DemoMVC.E2E.Tests/DemoMVC.E2E.Tests.csproj)
- [CoreE2ETests.cs](./DemoMVC.E2E.Tests/CoreE2ETests.cs)
- [DemoMvcE2EFixture.cs](./DemoMVC.E2E.Tests/DemoMvcE2EFixture.cs)
- [E2eDatabaseProvisioner.cs](./DemoMVC.E2E.Tests/E2eDatabaseProvisioner.cs)
- Existing tests: [DemoMVC.Tests](./DemoMVC.Tests/), including read-only SQLite checks in [DatabaseSafetyTests.cs](./DemoMVC.Tests/DatabaseSafetyTests.cs).

The 10 Playwright cases covered:

- Static asset delivery, compressed asset requests, and applied Bootstrap styles in Edge.
- Admin successful login, invalid password, unconfirmed-email denial, logout, and protected-page redirect.
- Direct protected-page access for Admin, Manager, User, and anonymous users.
- Student modal create/edit/delete, persisted SQLite values, generated code format, immutable code components, and basic HTML output encoding.
- Server validation and rejection of a create request without an antiforgery token.
- Department modal create/detail/edit, duplicate-code handling, student foreign-key creation, and blocked deletion of a linked department.
- Excel preview, valid import, SQLite persistence, replay handling, and rejection of a row referencing a missing department.
- Responsive navigation/list checks at 390×844, 768×1024, and 1440×900, including a department search with an out-of-range page.

The existing 51-case xUnit suite passed, including unit tests for Identity/account behavior, permissions, student/department logic, import, environment policy, and database safety checks.

## Findings and changes made

1. The first browser run found that E2E's non-Development environment did not load precompressed static web assets. Browser requests received empty CSS/JS responses. `Program.cs` now enables static web assets **only** in the explicitly guarded E2E environment; the Edge asset test and the final UI suite pass.
2. Initial test assertions assumed modal titles were unique text, a missing SQLite row converted to `null`, and mobile navigation was visible before opening the menu. The browser test selectors and helper were corrected.
3. The Excel invalid-department test expected different wording than the application's actual server validation. The test now checks the emitted `DepartmentCode` error.
4. The linked-department delete flow returns a warning partial without a delete action; the E2E assertion now verifies the actual response and confirms the department remains in SQLite. No business behavior was changed to satisfy a test.

## Exact 2026-12-01 rerun

No source or production behavior was changed for this refresh. The only file edited was `E2E_TEST_REPORT.md`.

The available historical report does not preserve the names or stack traces of five separate earlier asset failures, so it is not possible to assign five separate historical test names without inventing evidence. The current failures were reproducible only as one focused asset test plus the full suite? The following is the actual executed result:

| Test | Result |
|---|---|
| `StaticAssets_AreServedForBrowserPages` | PASS — Bootstrap CSS, jQuery, Bootstrap JS, `site.css`, `site.js`, gzip/deflate/br/zstd request and browser style smoke |
| `AdminLogin_InvalidCredentials_UnconfirmedLoginAndLogout` | PASS |
| `Roles_EnforceProtectedPagesForAdminManagerUserAndAnonymous` | PASS |
| `StudentModal_CreateEditProtectCodeAndDeletePersistsToSqlite` | PASS |
| `StudentCreate_ValidatesInputAndRejectsMissingCsrfToken` | PASS |
| `DepartmentModal_CrudDuplicateAndStudentForeignKey` | PASS |
| `ExcelImport_PreviewConfirmReplayAndRejectInvalidData` | PASS |
| `NavigationAndResponsiveLists_RenderWithoutPageErrors` | PASS in the full suite |
| Focused rerun of `StaticAssets_AreServedForBrowserPages` | PASS |
| Full 10-case Playwright suite | PASS |

The static asset HTTP checks passed and the browser reported no page errors or failed requests. Bootstrap and jQuery loaded in Playwright. The application static-asset configuration was already guarded for E2E and no additional source fix was required.

The exact "5 failures" mentioned in the task cannot be confirmed as five named cases from the repository evidence currently available. There is no retained 5-failure test log or TRX file. This refresh establishes that asset and UI behavior are currently PASS, but it does not rewrite or fabricate missing historical failure identities.

One diagnostic screenshot from an intermediate run is retained: [linked-department deletion warning](./TestResults/E2E-Screenshots/DepartmentModal_CrudDuplicateAndStudentForeignKey-20261130161656332.png). Other intermediate screenshots containing rows copied from `App_Test.db` were removed to avoid retaining personal-looking sample data. The final E2E run had no failures and generated no failure screenshots.

## NOT RUN / limitations

The following requested scenarios were not covered by this E2E run and are **NOT RUN**, not PASS:

- Browser registration, confirmation-link/resend, forgot/reset/change password, account lockout, password policy, and full Seeder idempotency scenarios.
- User/role management workflows; unauthorized direct POST/AJAX attempts; AJAX 401/403/500, transport failure, or duplicate-submit behavior.
- Student duplicate-code and concurrent-code-generation cases; exhaustive paging/search/filter cases across users, roles, students, and departments; Vietnamese search in the browser.
- Excel empty/oversized/malformed files, duplicate students, missing required cells, malicious workbook content, rollback after a mid-import failure, and transaction fault injection.
- SQL injection probes, broader IDOR/mass-assignment tests, last-admin protection, malicious upload tests, and automated log/stack-trace disclosure checks.
- Full visual regression across every form, table, modal, and validation state. Responsive smoke checks ran at the three listed viewport sizes.

These cases need additional isolated fixtures and explicit behavioral expectations before they can be classified as executed.

## Build and repository checks

- Final application build: `dotnet build .\DemoMVC.csproj --configuration Test --no-restore` — PASS, 0 warnings, 0 errors.
- Final E2E tests: `dotnet test .\DemoMVC.E2E.Tests\DemoMVC.E2E.Tests.csproj --configuration Test --no-restore` — 10/10 PASS.
- Final existing tests: `dotnet test .\DemoMVC.Tests\DemoMVC.Tests.csproj --configuration Release` — 51/51 PASS.
- `git diff --check` — PASS.
- No Git stage, commit, push, reset, clean, or checkout operation was performed.
- The worktree was already dirty, including staged/unstaged and untracked migration-related changes. This phase did not run a migration or edit migration history; pre-existing changes were left untouched. Because the starting worktree was not clean, repository status alone cannot establish authorship of those existing migration changes.
- Git status before and after the refresh remained dirty; no prohibited Git operation changed the index or worktree state. `App.db` remained staged and unstaged as before, and the branch remained behind `origin/main` by one README-only commit.
- Database state:
  - `App.db`: unchanged, hash `EF50A2AC3251C36FA75786C350F2958C16C923105B8C6492A0C2C5FB424167DF`.
  - `App_Test.db`: unchanged, hash `6D19AEC94D4263ADDA92D109E1D89DF183590CDED4C3E085EAA7D74D46ECEF61`.
  - `App_Before_2_2_2.db`: unchanged, hash `52AAD9F13717FDF8D5722CBD810E8F567F02A745F38C66BCE6A61041F575B0CC`.
  - `App_Before_2_2_5.db`: unchanged, hash `52AAD9F13717FDF8D5722CBD810E8F567F02A745F38C66BCE6A61041F575B0CC`.
  - `App_E2E_Test.db`: changed only because E2E writes are permitted; pre-refresh hash `68E3341B56B6666F6D29F499A4EB0418D2DDCDD705A02A64E7A4737A304812E7`, post-refresh hash `16FB4F2F24AFF8221F4B7B0B257B779A6E46CE35F8A85E437BE0E24E11DDFDCD`.

## Recommendations

Add focused E2E cases for the `NOT RUN` authorization POST/AJAX and Excel rollback/security scenarios, and validate backup hashes against a corrected 64-character baseline supplied by the project owner.
