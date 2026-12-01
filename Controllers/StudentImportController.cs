using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.IO.Compression;
using System.Security.Claims;
using ClosedXML.Excel;
using DemoMVC.Data;
using DemoMVC.Models;
using DemoMVC.Services;
using DemoMVC.ViewModels;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Controllers;

[Authorize(Policy = "Students.Manage")]
public sealed class StudentImportController(
    ApplicationDbcontext dbContext,
    StudentImportPreviewStore previewStore,
    ILogger<StudentImportController> logger) : Controller
{
    private const long MaximumFileBytes = 5 * 1024 * 1024;
    private const int MaximumRows = 5000;
    private const long MaximumExpandedBytes = 25 * 1024 * 1024;
    private const int DatabaseQueryBatchSize = 500;

    private static readonly string[] RequiredHeaders =
    [
        "StudentCode",
        "FullName",
        "Email",
        "Address",
        "AdmissionYear",
        "TrainingSystemCode",
        "MajorCode",
        "DepartmentCode"
    ];

    [HttpGet]
    public IActionResult Import() => View(new StudentImportViewModel());

    [HttpGet]
    public IActionResult Template()
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("Students");
        for (var index = 0; index < RequiredHeaders.Length; index++)
        {
            worksheet.Cell(1, index + 1).Value = RequiredHeaders[index];
        }

        worksheet.Row(1).Style.Font.Bold = true;
        foreach (var column in new[] { 1, 6, 7, 8 })
        {
            worksheet.Column(column).Style.NumberFormat.Format = "@";
        }

        worksheet.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(
            stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "StudentImportTemplate.xlsx");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaximumFileBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaximumFileBytes + 64 * 1024)]
    public async Task<IActionResult> Preview(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            ModelState.AddModelError("file", "Chọn một tệp Excel .xlsx.");
            return View("Import", new StudentImportViewModel());
        }

        if (file.Length > MaximumFileBytes ||
            !string.Equals(Path.GetExtension(file.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError("file", "Tệp phải là .xlsx và không vượt quá 5 MB.");
            return View("Import", new StudentImportViewModel());
        }

        await using var upload = new MemoryStream();
        await file.CopyToAsync(upload, cancellationToken);
        if (!IsSafeWorkbookArchive(upload))
        {
            ModelState.AddModelError("file", "Tệp không phải workbook Excel hợp lệ hoặc vượt giới hạn nội dung.");
            return View("Import", new StudentImportViewModel());
        }

        List<StudentImportRowViewModel> rows;
        try
        {
            upload.Position = 0;
            using var workbook = new XLWorkbook(upload);
            rows = await ParseAndValidateWorkbookAsync(workbook, cancellationToken);
        }
        catch (Exception exception) when (
            exception is InvalidDataException or
                IOException or
                ArgumentException or
                OpenXmlPackageException)
        {
            logger.LogWarning(exception, "Rejected an invalid student import workbook.");
            ModelState.AddModelError("file", "Không thể đọc workbook. Kiểm tra tệp và thử lại.");
            return View("Import", new StudentImportViewModel());
        }

        if (rows.Count == 0)
        {
            ModelState.AddModelError("file", "Workbook không có dòng dữ liệu.");
            return View("Import", new StudentImportViewModel());
        }

        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(ownerId))
        {
            return Forbid();
        }

        var token = previewStore.Save(ownerId, rows);
        return View("Import", CreateViewModel(rows, token));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(string? previewToken, CancellationToken cancellationToken)
    {
        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(ownerId) ||
            string.IsNullOrWhiteSpace(previewToken) ||
            !previewStore.TryGet(previewToken, ownerId, out var preview))
        {
            return View("Import", new StudentImportViewModel
            {
                Message = "Bản xem trước đã hết hạn hoặc không hợp lệ. Hãy tải tệp lên lại."
            });
        }

        var rows = preview.Rows;
        var validRows = rows.Where(row => row.IsValid).ToList();
        if (validRows.Count == 0)
        {
            return View("Import", CreateViewModel(rows, previewToken, "Không có dòng hợp lệ để nhập."));
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable,
            cancellationToken);

        var currentDepartments = await dbContext.Departments
            .AsNoTracking()
            .Select(department => department.DepartmentCode)
            .ToHashSetAsync(cancellationToken);
        var codes = validRows.Select(row => row.Student.StudentCode).ToArray();
        var existingCodes = await FindExistingCodesAsync(codes, cancellationToken);
        foreach (var row in validRows)
        {
            if (existingCodes.Contains(row.Student.StudentCode))
            {
                row.Errors.Add("Mã sinh viên hiện đã tồn tại trong database.");
            }

            if (!currentDepartments.Contains(row.Student.DepartmentCode))
            {
                row.Errors.Add("Khoa không còn tồn tại trong database.");
            }
        }

        if (validRows.Any(row => !row.IsValid))
        {
            await transaction.RollbackAsync(cancellationToken);
            previewStore.Remove(previewToken);
            var refreshedToken = previewStore.Save(ownerId, rows);
            return View("Import", CreateViewModel(
                rows,
                refreshedToken,
                "Dữ liệu đã thay đổi sau khi xem trước. Hãy kiểm tra lỗi rồi xác nhận lại."));
        }

        dbContext.Student.AddRange(validRows.Select(row => row.Student));
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsSqliteConstraintViolation(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            logger.LogWarning(exception, "Student import conflicted with a database constraint.");
            foreach (var row in validRows)
            {
                row.Errors.Add("Dữ liệu bị trùng hoặc tham chiếu khoa không còn hợp lệ.");
            }

            previewStore.Remove(previewToken);
            var refreshedToken = previewStore.Save(ownerId, rows);
            return View("Import", CreateViewModel(
                rows,
                refreshedToken,
                "Không có dòng nào được nhập. Vui lòng kiểm tra các lỗi và xem trước lại."));
        }
        catch (DbUpdateException exception) when (IsSqliteWriteConflict(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            logger.LogWarning(exception, "Student import was blocked by a SQLite write conflict.");
            return View("Import", CreateViewModel(
                rows,
                previewToken,
                "Database đang được ghi bởi thao tác khác. Hãy xác nhận lại sau."));
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode is 5 or 6)
        {
            await transaction.RollbackAsync(cancellationToken);
            logger.LogWarning(exception, "Student import was blocked by a SQLite write conflict.");
            return View("Import", CreateViewModel(
                rows,
                previewToken,
                "Database đang được ghi bởi thao tác khác. Hãy xác nhận lại sau."));
        }

        previewStore.Remove(previewToken);
        return View("Import", new StudentImportViewModel
        {
            Message = $"Đã nhập thành công {validRows.Count} sinh viên.",
            Rows = rows
        });
    }

    private async Task<List<StudentImportRowViewModel>> ParseAndValidateWorkbookAsync(
        XLWorkbook workbook,
        CancellationToken cancellationToken)
    {
        var worksheet = workbook.Worksheets.FirstOrDefault();
        var usedRange = worksheet?.RangeUsed();
        if (worksheet is null || usedRange is null || usedRange.RangeAddress.LastAddress.RowNumber < 2)
        {
            throw new InvalidDataException("Workbook has no data rows.");
        }

        var lastRow = usedRange.RangeAddress.LastAddress.RowNumber;
        var lastColumn = usedRange.RangeAddress.LastAddress.ColumnNumber;
        if (usedRange.RangeAddress.FirstAddress.RowNumber != 1 ||
            lastRow - 1 > MaximumRows ||
            lastColumn != RequiredHeaders.Length)
        {
            throw new InvalidDataException("Workbook dimensions are outside the allowed shape.");
        }

        var headerColumns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var column = 1; column <= lastColumn; column++)
        {
            var header = worksheet.Cell(1, column).GetString().Trim();
            if (!RequiredHeaders.Contains(header, StringComparer.OrdinalIgnoreCase) ||
                !headerColumns.TryAdd(header, column))
            {
                throw new InvalidDataException("Workbook headers are unknown or duplicated.");
            }
        }

        if (RequiredHeaders.Any(header => !headerColumns.ContainsKey(header)))
        {
            throw new InvalidDataException("Workbook is missing required headers.");
        }

        var departments = await dbContext.Departments
            .AsNoTracking()
            .Select(department => department.DepartmentCode)
            .ToHashSetAsync(cancellationToken);
        var rows = new List<StudentImportRowViewModel>();
        for (var rowNumber = 2; rowNumber <= lastRow; rowNumber++)
        {
            var cells = RequiredHeaders.ToDictionary(
                header => header,
                header => worksheet.Cell(rowNumber, headerColumns[header]));
            if (cells.Values.All(cell => string.IsNullOrWhiteSpace(cell.GetFormattedString())))
            {
                continue;
            }

            var row = new StudentImportRowViewModel
            {
                RowNumber = rowNumber,
                Student = new Student
                {
                    StudentCode = ReadCell(cells["StudentCode"]),
                    FullName = ReadCell(cells["FullName"]),
                    Email = ReadCell(cells["Email"]),
                    Address = ReadCell(cells["Address"]),
                    TrainingSystemCode = ReadCell(cells["TrainingSystemCode"]),
                    MajorCode = ReadCell(cells["MajorCode"]),
                    DepartmentCode = ReadCell(cells["DepartmentCode"]),
                    AdmissionYear = ParseAdmissionYear(cells["AdmissionYear"])
                }
            };

            if (cells.Values.Any(cell => cell.HasFormula))
            {
                row.Errors.Add("Không chấp nhận công thức trong workbook.");
            }

            if (!int.TryParse(
                    cells["AdmissionYear"].GetFormattedString(),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out _))
            {
                row.Errors.Add("AdmissionYear phải là số nguyên.");
            }

            var validationResults = new List<ValidationResult>();
            Validator.TryValidateObject(
                row.Student,
                new ValidationContext(row.Student),
                validationResults,
                validateAllProperties: true);
            row.Errors.AddRange(validationResults
                .Select(result => result.ErrorMessage)
                .Where(message => !string.IsNullOrWhiteSpace(message))
                .Select(message => message!));

            var expectedPrefix = $"{row.Student.AdmissionYear % 100:00}" +
                                 $"{row.Student.TrainingSystemCode}{row.Student.MajorCode}";
            if (row.Student.StudentCode.Length != expectedPrefix.Length + 4 ||
                !row.Student.StudentCode.StartsWith(expectedPrefix, StringComparison.Ordinal) ||
                !int.TryParse(
                    row.Student.StudentCode.AsSpan(expectedPrefix.Length),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var sequence) ||
                sequence is < 1 or > 9999)
            {
                row.Errors.Add("StudentCode phải gồm tiền tố năm/hệ/ngành và hậu tố 4 chữ số.");
            }

            if (!departments.Contains(row.Student.DepartmentCode))
            {
                row.Errors.Add("DepartmentCode không tồn tại.");
            }

            rows.Add(row);
        }

        var duplicateCodes = rows
            .Where(row => !string.IsNullOrWhiteSpace(row.Student.StudentCode))
            .GroupBy(row => row.Student.StudentCode, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.Ordinal);
        var codes = rows
            .Where(row => !string.IsNullOrWhiteSpace(row.Student.StudentCode))
            .Select(row => row.Student.StudentCode)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var existingCodes = await FindExistingCodesAsync(codes, cancellationToken);
        foreach (var row in rows)
        {
            if (duplicateCodes.Contains(row.Student.StudentCode))
            {
                row.Errors.Add("StudentCode bị trùng trong workbook.");
            }

            if (existingCodes.Contains(row.Student.StudentCode))
            {
                row.Errors.Add("StudentCode đã tồn tại trong database.");
            }
        }

        return rows;
    }

    private async Task<HashSet<string>> FindExistingCodesAsync(
        IReadOnlyList<string> codes,
        CancellationToken cancellationToken)
    {
        var existing = new HashSet<string>(StringComparer.Ordinal);
        for (var offset = 0; offset < codes.Count; offset += DatabaseQueryBatchSize)
        {
            var batch = codes.Skip(offset).Take(DatabaseQueryBatchSize).ToArray();
            var matches = await dbContext.Student
                .AsNoTracking()
                .Where(student => batch.Contains(student.StudentCode))
                .Select(student => student.StudentCode)
                .ToListAsync(cancellationToken);
            existing.UnionWith(matches);
        }

        return existing;
    }

    private static string ReadCell(ClosedXML.Excel.IXLCell cell) =>
        cell.GetFormattedString().Trim();

    private static int ParseAdmissionYear(ClosedXML.Excel.IXLCell cell) =>
        int.TryParse(
            cell.GetFormattedString(),
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out var year)
            ? year
            : 0;

    private static bool IsSafeWorkbookArchive(Stream stream)
    {
        try
        {
            stream.Position = 0;
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            if (archive.Entries.Count is 0 or > 1000 ||
                archive.Entries.Any(entry => entry.FullName.Equals(
                    "xl/vbaProject.bin",
                    StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            long expandedBytes = 0;
            foreach (var entry in archive.Entries)
            {
                if (entry.Length > MaximumExpandedBytes - expandedBytes)
                {
                    return false;
                }

                expandedBytes += entry.Length;
            }
            var hasContentTypes = archive.GetEntry("[Content_Types].xml") is not null;
            var hasWorkbook = archive.GetEntry("xl/workbook.xml") is not null;
            return expandedBytes <= MaximumExpandedBytes && hasContentTypes && hasWorkbook;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    private static bool IsSqliteConstraintViolation(DbUpdateException exception) =>
        exception.InnerException is SqliteException
        {
            SqliteExtendedErrorCode: 1555 or 2067 or 787
        };

    private static bool IsSqliteWriteConflict(DbUpdateException exception) =>
        exception.InnerException is SqliteException { SqliteErrorCode: 5 or 6 };

    private static StudentImportViewModel CreateViewModel(
        List<StudentImportRowViewModel> rows,
        string token,
        string? message = null) =>
        new()
        {
            PreviewToken = token,
            Message = message,
            Rows = rows
        };
}
