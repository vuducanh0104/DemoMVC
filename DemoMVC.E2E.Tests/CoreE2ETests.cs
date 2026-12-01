using System.Net;
using System.Security.Cryptography;
using ClosedXML.Excel;
using Microsoft.Data.Sqlite;
using Microsoft.Playwright;

namespace DemoMVC.E2E.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class E2ECollection : ICollectionFixture<DemoMvcE2EFixture>
{
    public const string Name = "DemoMVC E2E";
}

[Collection(E2ECollection.Name)]
public sealed class CoreE2ETests(DemoMvcE2EFixture fixture)
{
    [Fact]
    public async Task StaticAssets_AreServedForBrowserPages()
    {
        using var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback =
                HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        };
        using var client = new HttpClient(handler);

        foreach (var path in new[]
                 {
                     "/lib/bootstrap/dist/css/bootstrap.min.css",
                     "/lib/jquery/dist/jquery.min.js",
                     "/lib/bootstrap/dist/js/bootstrap.bundle.min.js",
                     "/css/site.css",
                     "/js/site.js"
                 })
        {
            using var response = await client.GetAsync(fixture.BaseUrl + path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.NotNull(response.Content.Headers.ContentType);
            Assert.Contains(
                path.EndsWith(".css", StringComparison.OrdinalIgnoreCase) ? "text/css" : "javascript",
                response.Content.Headers.ContentType.MediaType,
                StringComparison.OrdinalIgnoreCase);
            var body = await response.Content.ReadAsStringAsync();
            if (string.Equals(path, "/css/site.css", StringComparison.Ordinal))
            {
                Assert.Contains(".crud-modal-form", body, StringComparison.Ordinal);
            }
            else
            {
                Assert.True(body.Length > 1000, $"{path} returned only {body.Length} characters.");
            }
        }

        using (var compressedRequest = new HttpRequestMessage(
                   HttpMethod.Get,
                   fixture.BaseUrl + "/lib/bootstrap/dist/css/bootstrap.min.css"))
        {
            compressedRequest.Headers.TryAddWithoutValidation(
                "Accept-Encoding",
                "gzip, deflate, br, zstd");
            using var response = await client.SendAsync(compressedRequest);
            var body = await response.Content.ReadAsByteArrayAsync();
            Assert.NotEmpty(body);
        }

        await using var session = await fixture.OpenPageAsync();
        await session.Page.GotoAsync($"{fixture.BaseUrl}/Student");
        var fontFamily = await session.Page.Locator("body").EvaluateAsync<string>(
            "element => getComputedStyle(element).fontFamily");
        Assert.Contains("system-ui", fontFamily, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(session.PageErrors);
        Assert.Empty(session.FailedRequests);
    }

    [Fact]
    public async Task AdminLogin_InvalidCredentials_UnconfirmedLoginAndLogout()
    {
        await using var session = await fixture.OpenPageAsync();
        await session.RunAsync(nameof(AdminLogin_InvalidCredentials_UnconfirmedLoginAndLogout), async page =>
        {
            await page.GotoAsync($"{fixture.BaseUrl}/Account/Login");
            await page.Locator("#UserNameOrEmail").FillAsync(fixture.AdminUserName);
            await page.Locator("#Password").FillAsync("Incorrect-E2E-Password-27!");
            await page.GetByRole(AriaRole.Button, new() { Name = "Đăng nhập" }).ClickAsync();
            await page.Locator(".validation-summary-errors").WaitForAsync();
            Assert.Contains(
                "không chính xác",
                await page.Locator(".validation-summary-errors").InnerTextAsync(),
                StringComparison.OrdinalIgnoreCase);

            await page.Locator("#UserNameOrEmail").FillAsync(fixture.UnconfirmedUserName);
            await page.Locator("#Password").FillAsync(fixture.UnconfirmedPassword);
            await page.GetByRole(AriaRole.Button, new() { Name = "Đăng nhập" }).ClickAsync();
            var unconfirmedMessage = page.Locator(".validation-summary-errors");
            await unconfirmedMessage.WaitForAsync();
            Assert.Contains(
                "xác thực email",
                await unconfirmedMessage.InnerTextAsync(),
                StringComparison.OrdinalIgnoreCase);

            await page.Locator("#UserNameOrEmail").FillAsync(fixture.AdminUserName);
            await page.Locator("#Password").FillAsync(fixture.AdminPassword);
            await page.GetByRole(AriaRole.Button, new() { Name = "Đăng nhập" }).ClickAsync();
            await page.GetByText(fixture.AdminUserName, new() { Exact = true }).WaitForAsync();
            Assert.DoesNotContain("/Account/Login", page.Url, StringComparison.OrdinalIgnoreCase);

            await page.GetByRole(AriaRole.Button, new() { Name = "Đăng xuất" }).ClickAsync();
            await page.WaitForURLAsync(url =>
                url.Contains("/Account/Login", StringComparison.OrdinalIgnoreCase));
            await page.GotoAsync($"{fixture.BaseUrl}/UserManagement");
            Assert.Contains("/Account/Login", page.Url, StringComparison.OrdinalIgnoreCase);
            Assert.Empty(session.PageErrors);
        });
    }

    [Fact]
    public async Task Roles_EnforceProtectedPagesForAdminManagerUserAndAnonymous()
    {
        await using var anonymous = await fixture.OpenPageAsync();
        await anonymous.RunAsync(nameof(Roles_EnforceProtectedPagesForAdminManagerUserAndAnonymous), async _ =>
        {
            await anonymous.Page.GotoAsync($"{fixture.BaseUrl}/Student");
            Assert.Contains("/Account/Login", anonymous.Page.Url, StringComparison.OrdinalIgnoreCase);
            await anonymous.Page.GotoAsync($"{fixture.BaseUrl}/UserManagement");
            Assert.Contains("/Account/Login", anonymous.Page.Url, StringComparison.OrdinalIgnoreCase);
        });

        await using var admin = await fixture.OpenPageAsync();
        await admin.RunAsync(nameof(Roles_EnforceProtectedPagesForAdminManagerUserAndAnonymous), async page =>
        {
            await LoginAsync(page, fixture.BaseUrl, fixture.AdminUserName, fixture.AdminPassword);
            foreach (var path in new[] { "/UserManagement", "/RoleManagement", "/Student", "/Department" })
            {
                var response = await page.GotoAsync(fixture.BaseUrl + path);
                Assert.NotNull(response);
                Assert.Equal(200, response.Status);
            }
        });

        await using var manager = await fixture.OpenPageAsync();
        await manager.RunAsync(nameof(Roles_EnforceProtectedPagesForAdminManagerUserAndAnonymous), async page =>
        {
            await LoginAsync(page, fixture.BaseUrl, fixture.ManagerUserName, fixture.ManagerPassword);
            foreach (var path in new[] { "/Student", "/Department" })
            {
                var response = await page.GotoAsync(fixture.BaseUrl + path);
                Assert.NotNull(response);
                Assert.Equal(200, response.Status);
            }

            foreach (var path in new[] { "/UserManagement", "/RoleManagement" })
            {
                await page.GotoAsync(fixture.BaseUrl + path);
                Assert.Contains("/Account/AccessDenied", page.Url, StringComparison.OrdinalIgnoreCase);
            }
        });

        await using var user = await fixture.OpenPageAsync();
        await user.RunAsync(nameof(Roles_EnforceProtectedPagesForAdminManagerUserAndAnonymous), async page =>
        {
            await LoginAsync(page, fixture.BaseUrl, fixture.UserUserName, fixture.UserPassword);
            foreach (var path in new[] { "/Student", "/Department", "/UserManagement", "/RoleManagement" })
            {
                await page.GotoAsync(fixture.BaseUrl + path);
                Assert.Contains("/Account/AccessDenied", page.Url, StringComparison.OrdinalIgnoreCase);
            }
        });
    }

    [Fact]
    public async Task StudentModal_CreateEditProtectCodeAndDeletePersistsToSqlite()
    {
        await using var session = await fixture.OpenPageAsync();
        var email = fixture.StudentEmail("crud");
        var initialName = fixture.StudentName("Student");
        var changedName = fixture.StudentName("Student-Updated");

        await session.RunAsync(nameof(StudentModal_CreateEditProtectCodeAndDeletePersistsToSqlite), async page =>
        {
            await LoginAsync(page, fixture.BaseUrl, fixture.AdminUserName, fixture.AdminPassword);
            await page.GotoAsync($"{fixture.BaseUrl}/Student");
            await page.GetByRole(AriaRole.Button, new() { Name = "Thêm sinh viên" }).ClickAsync();
            var modal = page.Locator("#crudModal");
            await WaitForModalTitleAsync(modal, "Thêm sinh viên");
            await page.Locator("#FullName").FillAsync($"{initialName} <img src=x onerror=alert(1)>");
            await page.Locator("#Email").FillAsync(email);
            await page.Locator("#Address").FillAsync("E2E test address");
            await page.Locator("#DepartmentCode").SelectOptionAsync(fixture.AvailableDepartmentCode);
            await page.Locator("#AdmissionYear").FillAsync("2026");
            await page.Locator("#TrainingSystemCode").FillAsync("21");
            await page.Locator("#MajorCode").FillAsync("05");

            var createResponse = page.WaitForResponseAsync(response =>
                response.Request.Method == "POST" &&
                response.Url.Contains("/Student/Create", StringComparison.OrdinalIgnoreCase));
            await modal.Locator("form button[type=submit]").ClickAsync();
            Assert.Equal(200, (await createResponse).Status);

            await page.Locator("#searchString").FillAsync(email);
            await page.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();
            var row = page.Locator("tbody tr").Filter(new LocatorFilterOptions { HasText = email });
            await row.WaitForAsync();
            var code = ReadStudentCode(fixture.DatabaseSnapshot.DatabasePath, email);
            Assert.NotNull(code);
            Assert.Matches(@"^262105\d{4}$", code);
            Assert.Equal($"{initialName} <img src=x onerror=alert(1)>",
                ReadStudentName(fixture.DatabaseSnapshot.DatabasePath, email));
            Assert.Equal(fixture.AvailableDepartmentCode,
                ReadStudentDepartment(fixture.DatabaseSnapshot.DatabasePath, email));
            Assert.Empty(await row.Locator("img").AllAsync());

            await row.Locator("button[data-crud-modal]").Nth(1).ClickAsync();
            await WaitForModalTitleAsync(modal, "Sửa thông tin sinh viên");
            Assert.False(await page.Locator("#AdmissionYear").IsEditableAsync());
            Assert.False(await page.Locator("#TrainingSystemCode").IsEditableAsync());
            Assert.False(await page.Locator("#MajorCode").IsEditableAsync());
            await page.Locator("#FullName").FillAsync(changedName);
            var editResponse = page.WaitForResponseAsync(response =>
                response.Request.Method == "POST" &&
                response.Url.Contains("/Student/Edit/", StringComparison.OrdinalIgnoreCase));
            await modal.Locator("form button[type=submit]").ClickAsync();
            Assert.Equal(200, (await editResponse).Status);
            Assert.Equal(changedName, ReadStudentName(fixture.DatabaseSnapshot.DatabasePath, email));

            row = page.Locator("tbody tr").Filter(new LocatorFilterOptions { HasText = email });
            await row.Locator("button[data-crud-modal]").Nth(1).ClickAsync();
            await WaitForModalTitleAsync(modal, "Sửa thông tin sinh viên");
            await page.Locator("#crudModal input[name='StudentCode']").EvaluateAsync(
                "(element) => { element.value = 'E2E_TEST_TAMPERED'; }");
            var tamperResponse = page.WaitForResponseAsync(response =>
                response.Request.Method == "POST" &&
                response.Url.Contains("/Student/Edit/", StringComparison.OrdinalIgnoreCase));
            await modal.Locator("form button[type=submit]").ClickAsync();
            Assert.Equal(404, (await tamperResponse).Status);
            Assert.Equal(changedName, ReadStudentName(fixture.DatabaseSnapshot.DatabasePath, email));
            await modal.GetByRole(AriaRole.Button, new() { Name = "Hủy", Exact = true }).ClickAsync();
            await modal.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Hidden });

            row = page.Locator("tbody tr").Filter(new LocatorFilterOptions { HasText = email });
            await row.Locator("button[data-crud-modal]").Nth(2).ClickAsync();
            await WaitForModalTitleAsync(modal, "Xóa sinh viên");
            var deleteResponse = page.WaitForResponseAsync(response =>
                response.Request.Method == "POST" &&
                response.Url.Contains("/Student/Delete/", StringComparison.OrdinalIgnoreCase));
            await modal.GetByRole(AriaRole.Button, new() { Name = "Xóa", Exact = true }).ClickAsync();
            Assert.Equal(200, (await deleteResponse).Status);
            Assert.Null(ReadStudentCode(fixture.DatabaseSnapshot.DatabasePath, email));
            Assert.Empty(session.PageErrors);
        });
    }

    [Fact]
    public async Task StudentCreate_ValidatesInputAndRejectsMissingCsrfToken()
    {
        await using var session = await fixture.OpenPageAsync();
        await session.RunAsync(nameof(StudentCreate_ValidatesInputAndRejectsMissingCsrfToken), async page =>
        {
            await LoginAsync(page, fixture.BaseUrl, fixture.AdminUserName, fixture.AdminPassword);
            await page.GotoAsync($"{fixture.BaseUrl}/Student");
            await page.GetByRole(AriaRole.Button, new() { Name = "Thêm sinh viên" }).ClickAsync();
            var modal = page.Locator("#crudModal");
            await page.Locator("#Email").FillAsync("not-an-email");
            await modal.Locator("form button[type=submit]").ClickAsync();
            Assert.NotEmpty(await modal.Locator(".field-validation-error").AllAsync());

            var status = await page.EvaluateAsync<int>(
                """
                async () => {
                    const response = await fetch('/Student/Create', {
                        method: 'POST',
                        credentials: 'same-origin',
                        headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
                        body: new URLSearchParams({
                            FullName: 'E2E_TEST_missing_csrf',
                            Email: 'invalid@example.test',
                            AdmissionYear: '2026',
                            TrainingSystemCode: '21',
                            MajorCode: '05',
                            DepartmentCode: 'CNTT'
                        })
                    });
                    return response.status;
                }
                """);
            Assert.Equal(400, status);
            Assert.Null(ReadStudentCode(
                fixture.DatabaseSnapshot.DatabasePath,
                "invalid@example.test"));
        });
    }

    [Fact]
    public async Task DepartmentModal_CrudDuplicateAndStudentForeignKey()
    {
        await using var session = await fixture.OpenPageAsync();
        var departmentName = fixture.DepartmentNamePrefix + "Khoa E2E";
        var studentEmail = fixture.StudentEmail("department-link");
        var studentName = fixture.StudentName("DepartmentStudent");

        await session.RunAsync(nameof(DepartmentModal_CrudDuplicateAndStudentForeignKey), async page =>
        {
            await LoginAsync(page, fixture.BaseUrl, fixture.AdminUserName, fixture.AdminPassword);
            await page.GotoAsync($"{fixture.BaseUrl}/Department");
            await page.GetByRole(AriaRole.Button, new() { Name = "Thêm khoa" }).ClickAsync();
            var modal = page.Locator("#crudModal");
            await WaitForModalTitleAsync(modal, "Thêm khoa");
            await page.Locator("#DepartmentCode").FillAsync(fixture.DepartmentCode);
            await page.Locator("#Name").FillAsync(departmentName);
            var createResponse = page.WaitForResponseAsync(response =>
                response.Request.Method == "POST" &&
                response.Url.Contains("/Department/Create", StringComparison.OrdinalIgnoreCase));
            await modal.Locator("form button[type=submit]").ClickAsync();
            Assert.Equal(200, (await createResponse).Status);
            Assert.Equal(departmentName, ReadDepartmentName(
                fixture.DatabaseSnapshot.DatabasePath,
                fixture.DepartmentCode));
            await page.Locator("#searchString").FillAsync(fixture.DepartmentCode);
            await page.GetByRole(AriaRole.Button, new() { Name = "Tìm kiếm" }).ClickAsync();

            await page.GetByRole(AriaRole.Button, new() { Name = "Thêm khoa" }).ClickAsync();
            await WaitForModalTitleAsync(modal, "Thêm khoa");
            await page.Locator("#DepartmentCode").FillAsync(fixture.DepartmentCode);
            await page.Locator("#Name").FillAsync(departmentName);
            var duplicateResponse = page.WaitForResponseAsync(response =>
                response.Request.Method == "POST" &&
                response.Url.Contains("/Department/Create", StringComparison.OrdinalIgnoreCase));
            await modal.Locator("form button[type=submit]").ClickAsync();
            Assert.Equal(200, (await duplicateResponse).Status);
            Assert.Contains("đã tồn tại", await modal.InnerTextAsync(), StringComparison.OrdinalIgnoreCase);
            await modal.GetByRole(AriaRole.Button, new() { Name = "Hủy", Exact = true }).ClickAsync();
            await modal.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Hidden });

            var row = page.Locator("tbody tr").Filter(new LocatorFilterOptions
            {
                HasText = fixture.DepartmentCode
            });
            await row.Locator("button[data-crud-modal]").Nth(0).ClickAsync();
            await WaitForModalTitleAsync(modal, "Chi tiết khoa");
            Assert.Contains(departmentName, await modal.InnerTextAsync());
            await modal.GetByRole(AriaRole.Button, new() { Name = "Đóng", Exact = true }).Last.ClickAsync();
            await modal.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Hidden });

            row = page.Locator("tbody tr").Filter(new LocatorFilterOptions
            {
                HasText = fixture.DepartmentCode
            });
            await row.Locator("button[data-crud-modal]").Nth(1).ClickAsync();
            await WaitForModalTitleAsync(modal, "Sửa thông tin khoa");
            var updatedName = fixture.DepartmentNamePrefix + "Khoa E2E Updated";
            await page.Locator("#Name").FillAsync(updatedName);
            var editResponse = page.WaitForResponseAsync(response =>
                response.Request.Method == "POST" &&
                response.Url.Contains("/Department/Edit/", StringComparison.OrdinalIgnoreCase));
            await modal.Locator("form button[type=submit]").ClickAsync();
            Assert.Equal(200, (await editResponse).Status);
            Assert.Equal(updatedName, ReadDepartmentName(
                fixture.DatabaseSnapshot.DatabasePath,
                fixture.DepartmentCode));

            await page.GotoAsync($"{fixture.BaseUrl}/Student");
            await page.GetByRole(AriaRole.Button, new() { Name = "Thêm sinh viên" }).ClickAsync();
            modal = page.Locator("#crudModal");
            await page.Locator("#FullName").FillAsync(studentName);
            await page.Locator("#Email").FillAsync(studentEmail);
            await page.Locator("#Address").FillAsync("E2E foreign key address");
            await page.Locator("#DepartmentCode").SelectOptionAsync(fixture.DepartmentCode);
            await page.Locator("#AdmissionYear").FillAsync("2026");
            await page.Locator("#TrainingSystemCode").FillAsync("21");
            await page.Locator("#MajorCode").FillAsync("05");
            var studentCreate = page.WaitForResponseAsync(response =>
                response.Request.Method == "POST" &&
                response.Url.Contains("/Student/Create", StringComparison.OrdinalIgnoreCase));
            await modal.Locator("form button[type=submit]").ClickAsync();
            Assert.Equal(200, (await studentCreate).Status);
            Assert.Equal(fixture.DepartmentCode,
                ReadStudentDepartment(fixture.DatabaseSnapshot.DatabasePath, studentEmail));

            await page.GotoAsync($"{fixture.BaseUrl}/Department");
            row = page.Locator("tbody tr").Filter(new LocatorFilterOptions
            {
                HasText = fixture.DepartmentCode
            });
            var blockedDelete = page.WaitForResponseAsync(response =>
                response.Request.Method == "GET" &&
                response.Url.Contains("/Department/Delete/", StringComparison.OrdinalIgnoreCase));
            await row.Locator("button[data-crud-modal]").Nth(2).ClickAsync();
            await WaitForModalTitleAsync(modal, "Xóa khoa");
            Assert.Equal(200, (await blockedDelete).Status);
            Assert.Contains("đang có sinh viên", await modal.InnerTextAsync(), StringComparison.OrdinalIgnoreCase);
            Assert.Equal(updatedName, ReadDepartmentName(
                fixture.DatabaseSnapshot.DatabasePath,
                fixture.DepartmentCode));
        });
    }

    [Fact]
    public async Task ExcelImport_PreviewConfirmReplayAndRejectInvalidData()
    {
        await using var session = await fixture.OpenPageAsync();
        var email = fixture.StudentEmail("import");
        var studentCode = FindUnusedImportCode(fixture.DatabaseSnapshot.DatabasePath);

        await session.RunAsync(nameof(ExcelImport_PreviewConfirmReplayAndRejectInvalidData), async page =>
        {
            await LoginAsync(page, fixture.BaseUrl, fixture.AdminUserName, fixture.AdminPassword);
            await page.GotoAsync($"{fixture.BaseUrl}/StudentImport/Import");
            await page.Locator("#file").SetInputFilesAsync(new FilePayload
            {
                Name = "e2e-valid-students.xlsx",
                MimeType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                Buffer = CreateWorkbook(studentCode, email, fixture.AvailableDepartmentCode)
            });
            var previewResponse = page.WaitForResponseAsync(response =>
                response.Request.Method == "POST" &&
                response.Url.Contains("/StudentImport/Preview", StringComparison.OrdinalIgnoreCase));
            await page.GetByRole(AriaRole.Button, new() { Name = "Xem trước dữ liệu" }).ClickAsync();
            Assert.Equal(200, (await previewResponse).Status);
            Assert.Contains("Hợp lệ: 1", await page.Locator("body").InnerTextAsync());
            var previewToken = await page.Locator("input[name='previewToken']").InputValueAsync();
            var csrfToken = await page.Locator("form[action*='Confirm'] input[name='__RequestVerificationToken']")
                .InputValueAsync();

            var confirmResponse = page.WaitForResponseAsync(response =>
                response.Request.Method == "POST" &&
                response.Url.Contains("/StudentImport/Confirm", StringComparison.OrdinalIgnoreCase));
            await page.GetByRole(AriaRole.Button, new() { Name = "Nhập 1 dòng hợp lệ" }).ClickAsync();
            Assert.Equal(200, (await confirmResponse).Status);
            Assert.Equal(studentCode, ReadStudentCode(fixture.DatabaseSnapshot.DatabasePath, email));
            Assert.Equal(fixture.AvailableDepartmentCode,
                ReadStudentDepartment(fixture.DatabaseSnapshot.DatabasePath, email));

            var replayStatus = await page.EvaluateAsync<int>(
                """
                async ({ token, csrf }) => {
                    const body = new URLSearchParams({
                        previewToken: token,
                        __RequestVerificationToken: csrf
                    });
                    const response = await fetch('/StudentImport/Confirm', {
                        method: 'POST',
                        credentials: 'same-origin',
                        headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
                        body
                    });
                    return response.status;
                }
                """,
                new { token = previewToken, csrf = csrfToken });
            Assert.Equal(200, replayStatus);
            Assert.Equal(studentCode, ReadStudentCode(fixture.DatabaseSnapshot.DatabasePath, email));

            await page.GotoAsync($"{fixture.BaseUrl}/StudentImport/Import");
            await page.Locator("#file").SetInputFilesAsync(new FilePayload
            {
                Name = "e2e-invalid-department.xlsx",
                MimeType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                Buffer = CreateWorkbook(
                    FindUnusedImportCode(fixture.DatabaseSnapshot.DatabasePath),
                    fixture.StudentEmail("invalid-import"),
                    "E2E_MISSING")
            });
            await page.GetByRole(AriaRole.Button, new() { Name = "Xem trước dữ liệu" }).ClickAsync();
            Assert.Contains("DepartmentCode không tồn tại", await page.Locator("body").InnerTextAsync());
            Assert.Null(ReadStudentCode(
                fixture.DatabaseSnapshot.DatabasePath,
                fixture.StudentEmail("invalid-import")));
        });
    }

    [Theory]
    [InlineData(390, 844)]
    [InlineData(768, 1024)]
    [InlineData(1440, 900)]
    public async Task NavigationAndResponsiveLists_RenderWithoutPageErrors(int width, int height)
    {
        await using var session = await fixture.OpenPageAsync(width, height);
        await session.RunAsync(
            $"{nameof(NavigationAndResponsiveLists_RenderWithoutPageErrors)}_{width}",
            async page =>
            {
                await LoginAsync(page, fixture.BaseUrl, fixture.AdminUserName, fixture.AdminPassword);
                await page.GotoAsync($"{fixture.BaseUrl}/Student");
                await page.Locator(".table-responsive").WaitForAsync();
                if (width < 576)
                {
                    var toggler = page.Locator(".navbar-toggler");
                    Assert.True(await toggler.IsVisibleAsync());
                    await toggler.ClickAsync();
                    await page.Locator(".navbar-collapse.show").WaitForAsync();
                }

                Assert.True(await page.GetByRole(AriaRole.Link, new() { Name = "Sinh viên" }).IsVisibleAsync());
                Assert.True(await page.GetByRole(AriaRole.Link, new() { Name = "Khoa" }).IsVisibleAsync());

                await page.GotoAsync(
                    $"{fixture.BaseUrl}/Department?searchString={Uri.EscapeDataString(fixture.AvailableDepartmentCode)}&pageNumber=999&pageSize=5");
                Assert.Contains(fixture.AvailableDepartmentCode, await page.Locator("tbody").InnerTextAsync());
                Assert.Empty(session.PageErrors);
            });
    }

    private static async Task LoginAsync(
        IPage page,
        string baseUrl,
        string userName,
        string password)
    {
        await page.GotoAsync($"{baseUrl}/Account/Login");
        await page.Locator("#UserNameOrEmail").FillAsync(userName);
        await page.Locator("#Password").FillAsync(password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Đăng nhập" }).ClickAsync();
        await page.Locator(".navbar-nav")
            .GetByText(userName, new() { Exact = true })
            .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached });
    }

    private static async Task WaitForModalTitleAsync(ILocator modal, string expectedTitle)
    {
        var title = modal.Locator(".modal-title");
        await title.WaitForAsync();
        Assert.Equal(expectedTitle, await title.InnerTextAsync());
    }

    private static byte[] CreateWorkbook(string studentCode, string email, string departmentCode)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Students");
        var headers = new[]
        {
            "StudentCode", "FullName", "Email", "Address",
            "AdmissionYear", "TrainingSystemCode", "MajorCode", "DepartmentCode"
        };
        for (var index = 0; index < headers.Length; index++)
        {
            sheet.Cell(1, index + 1).Value = headers[index];
        }

        var values = new object[]
        {
            studentCode,
            "E2E_TEST_imported_student",
            email,
            "E2E import address",
            2000,
            "98",
            "87",
            departmentCode
        };
        for (var index = 0; index < values.Length; index++)
        {
            sheet.Cell(2, index + 1).Value = XLCellValue.FromObject(values[index]);
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static string FindUnusedImportCode(string databasePath)
    {
        using var connection = OpenReadOnly(databasePath);
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var sequence = RandomNumberGenerator.GetInt32(1, 10_000);
            var code = $"009887{sequence:0000}";
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM Student WHERE StudentCode = $code";
            command.Parameters.AddWithValue("$code", code);
            if (Convert.ToInt32(command.ExecuteScalar()) == 0)
            {
                return code;
            }
        }

        throw new InvalidOperationException("Could not allocate an unused import test code.");
    }

    private static string? ReadStudentCode(string databasePath, string email) =>
        ReadStudentValue(databasePath, "StudentCode", email);

    private static string? ReadStudentName(string databasePath, string email) =>
        ReadStudentValue(databasePath, "FullName", email);

    private static string? ReadStudentDepartment(string databasePath, string email) =>
        ReadStudentValue(databasePath, "DepartmentCode", email);

    private static string? ReadStudentValue(string databasePath, string column, string email)
    {
        if (column is not ("StudentCode" or "FullName" or "DepartmentCode"))
        {
            throw new ArgumentOutOfRangeException(nameof(column));
        }

        using var connection = OpenReadOnly(databasePath);
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {column} FROM Student WHERE Email = $email";
        command.Parameters.AddWithValue("$email", email);
        var result = command.ExecuteScalar();
        return result is null or DBNull ? null : Convert.ToString(result);
    }

    private static string? ReadDepartmentName(string databasePath, string code)
    {
        using var connection = OpenReadOnly(databasePath);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Name FROM Departments WHERE DepartmentCode = $code";
        command.Parameters.AddWithValue("$code", code);
        return Convert.ToString(command.ExecuteScalar());
    }

    private static SqliteConnection OpenReadOnly(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadOnly
        }.ToString());
        connection.Open();
        return connection;
    }
}
