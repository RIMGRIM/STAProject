using Microsoft.AspNetCore.Mvc;
using OfficeOpenXml;
using STAProject.Data;
using STAProject.Models;  // ApprovedCarbonReport
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace STAProject.Controllers
{
    public class UploadController : Controller
    {
        private readonly STADbContext _context;
        public UploadController(STADbContext context) => _context = context;

        public IActionResult Index() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadExcelFile(IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                TempData["Message"] = "請選擇 Excel 檔案";
                return RedirectToAction(nameof(Index));
            }

            if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                TempData["Message"] = "僅支援 .xlsx 檔案格式";
                return RedirectToAction(nameof(Index));
            }

            int added = 0, updated = 0;
            var errors = new List<string>();

            try
            {
                using var package = new ExcelPackage(file.OpenReadStream());

                // 指定工作表名稱（優先「審核通過名單」），找不到再用第一張
                var sheet = package.Workbook.Worksheets["審核通過名單"]
                            ?? package.Workbook.Worksheets.FirstOrDefault();

                if (sheet == null || sheet.Dimension == null)
                {
                    TempData["Message"] = "找不到工作表或資料範圍";
                    return RedirectToAction(nameof(Index));
                }

                int startRow = 2, endRow = sheet.Dimension.End.Row;

                for (int r = startRow; r <= endRow; r++)
                {
                    // 整列幾個關鍵欄都空就略過
                    bool emptyRow =
                        string.IsNullOrWhiteSpace(sheet.Cells[r, 1].Text) && // AuditResult
                        string.IsNullOrWhiteSpace(sheet.Cells[r, 2].Text) && // Auditor
                        string.IsNullOrWhiteSpace(sheet.Cells[r, 3].Text) && // Role
                        string.IsNullOrWhiteSpace(sheet.Cells[r, 4].Text) && // Email
                        string.IsNullOrWhiteSpace(sheet.Cells[r, 7].Text) && // TaxId
                        string.IsNullOrWhiteSpace(sheet.Cells[r, 8].Text) && // CompanyName
                        string.IsNullOrWhiteSpace(sheet.Cells[r, 19].Text);   // ApprovedDate
                    if (emptyRow) continue;

                    // Key：TaxId + ApprovedDate
                    var taxId = sheet.Cells[r, 7].Text?.Trim();
                    if (string.IsNullOrWhiteSpace(taxId))
                    {
                        errors.Add($"第 {r} 列統編空白，略過");
                        continue;
                    }

                    DateTime? approvedDate = ReadDate(sheet.Cells[r, 19].Value, sheet.Cells[r, 19].Text);
                    if (approvedDate == null)
                    {
                        errors.Add($"第 {r} 列審核通過日期格式錯誤，略過");
                        continue;
                    }

                    // 正規化 Email：Trim + ToLower
                    var emailRaw = sheet.Cells[r, 4].Text?.Trim();
                    var email = string.IsNullOrWhiteSpace(emailRaw) ? null : emailRaw.ToLowerInvariant();

                    // 建立輸入物件（可視需要再補其它欄位的對應）
                    var incoming = new ApprovedCarbonReport
                    {
                        TaxId = taxId,
                        ApprovedDate = approvedDate,
                        CompanyName = sheet.Cells[r, 8].Text?.Trim(),
                        Auditor = sheet.Cells[r, 2].Text?.Trim(),
                        Email = email,
                        AuditResult = sheet.Cells[r, 1].Text?.Trim(),
                        Role = sheet.Cells[r, 3].Text?.Trim(),
                        StartDate = ReadDate(sheet.Cells[r, 5].Value, sheet.Cells[r, 5].Text),   // 實作起算日
                        EndDate = ReadDate(sheet.Cells[r, 6].Value, sheet.Cells[r, 6].Text),   // 實作截止日
                        LeaderGender = sheet.Cells[r, 9].Text?.Trim(),                               // 負責人性別
                        City = sheet.Cells[r, 10].Text?.Trim(),                               // 縣市
                        Employees = ReadInt(sheet.Cells[r, 11].Value, sheet.Cells[r, 11].Text),    // 員工人數
                        Revenue = ReadDecimal(sheet.Cells[r, 12].Value, sheet.Cells[r, 12].Text), // 年度營業額(萬元)
                        IndustryCategory = sheet.Cells[r, 13].Text?.Trim(),
                        TaxCategoryCustom = sheet.Cells[r, 14].Text?.Trim(),
                        TaxCategoryMain = sheet.Cells[r, 15].Text?.Trim(),
                        SubIndustry = sheet.Cells[r, 16].Text?.Trim(),
                        TaxCode = sheet.Cells[r, 17].Text?.Trim(),
                    };

                    // 讀數值（TotalCarbon）：先 Value 再 Text
                    incoming.TotalCarbon = ReadDouble(sheet.Cells[r, 18].Value, sheet.Cells[r, 18].Text);

                    // UPSERT：以 (TaxId, ApprovedDate) 找既有資料
                    var existing = await _context.ApprovedCarbonReports
                        .FirstOrDefaultAsync(x => x.TaxId == incoming.TaxId && x.ApprovedDate == incoming.ApprovedDate);

                    if (existing == null)
                    {
                        _context.ApprovedCarbonReports.Add(incoming);
                        added++;
                    }
                    else
                    {
                        int changed = 0;

                        // 只在 DB 欄位為空時才補值（避免覆蓋既有正確資料）
                        if (IsBlank(existing.CompanyName) && !IsBlank(incoming.CompanyName)) { existing.CompanyName = incoming.CompanyName!.Trim(); changed++; }
                        if (IsBlank(existing.Auditor) && !IsBlank(incoming.Auditor)) { existing.Auditor = incoming.Auditor!.Trim(); changed++; }
                        if (IsBlank(existing.Email) && !IsBlank(incoming.Email)) { existing.Email = incoming.Email!.Trim().ToLowerInvariant(); changed++; }
                        if (IsBlank(existing.AuditResult) && !IsBlank(incoming.AuditResult)) { existing.AuditResult = incoming.AuditResult!.Trim(); changed++; }
                        if (IsBlank(existing.Role) && !IsBlank(incoming.Role)) { existing.Role = incoming.Role!.Trim(); changed++; }

                        if (IsBlank(existing.IndustryCategory) && !IsBlank(incoming.IndustryCategory)) { existing.IndustryCategory = incoming.IndustryCategory!.Trim(); changed++; }
                        if (IsBlank(existing.TaxCategoryCustom) && !IsBlank(incoming.TaxCategoryCustom)) { existing.TaxCategoryCustom = incoming.TaxCategoryCustom!.Trim(); changed++; }
                        if (IsBlank(existing.TaxCategoryMain) && !IsBlank(incoming.TaxCategoryMain)) { existing.TaxCategoryMain = incoming.TaxCategoryMain!.Trim(); changed++; }
                        if (IsBlank(existing.SubIndustry) && !IsBlank(incoming.SubIndustry)) { existing.SubIndustry = incoming.SubIndustry!.Trim(); changed++; }
                        if (IsBlank(existing.TaxCode) && !IsBlank(incoming.TaxCode)) { existing.TaxCode = incoming.TaxCode!.Trim(); changed++; }
                        // 只在 DB 欄位為空時才補值
                        if (existing.StartDate == null && incoming.StartDate != null) { existing.StartDate = incoming.StartDate; changed++; }
                        if (existing.EndDate == null && incoming.EndDate != null) { existing.EndDate = incoming.EndDate; changed++; }

                        if (IsBlank(existing.LeaderGender) && !IsBlank(incoming.LeaderGender)) { existing.LeaderGender = incoming.LeaderGender!.Trim(); changed++; }
                        if (IsBlank(existing.City) && !IsBlank(incoming.City)) { existing.City = incoming.City!.Trim(); changed++; }

                        if (existing.Employees == null && incoming.Employees != null) { existing.Employees = incoming.Employees; changed++; }
                        if (existing.Revenue == null && incoming.Revenue != null) { existing.Revenue = incoming.Revenue; changed++; }


                        if (existing.StartDate == null && incoming.StartDate != null) { existing.StartDate = incoming.StartDate; changed++; }
                        if (existing.EndDate == null && incoming.EndDate != null) { existing.EndDate = incoming.EndDate; changed++; }
                        if (existing.TotalCarbon == null && incoming.TotalCarbon != null) { existing.TotalCarbon = incoming.TotalCarbon; changed++; }

                        if (changed > 0) updated++;
                    }
                }

                try
                {
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateException ex) when (
                    ex.InnerException is SqlException sql &&
                    (sql.Number == 2601 || sql.Number == 2627) // 唯一索引/主鍵衝突
                )
                {
                    errors.Add("部分資料與現有紀錄重複（由資料庫唯一索引保護），必要時請重新上傳補齊。");
                }

                TempData["Message"] =
                    $"新增 {added} 筆、更新 {updated} 筆" +
                    (errors.Count > 0 ? $"；略過/錯誤 {errors.Count} 筆（{string.Join("；", errors.Take(5))}{(errors.Count > 5 ? "…" : "")}）" : "");
            }
            catch (Exception ex)
            {
                TempData["Message"] = $"匯入失敗：{ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }

        // ===== Helper Methods =====

        private static bool IsBlank(string? s) => string.IsNullOrWhiteSpace(s);

        private static DateTime? ReadDate(object? cellValue, string? cellText)
        {
            if (cellValue is DateTime dt) return dt;
            if (cellValue is double d) return DateTime.FromOADate(d);
            if (cellValue is float f) return DateTime.FromOADate(f);
            if (cellValue is decimal m) return DateTime.FromOADate((double)m);
            if (!string.IsNullOrWhiteSpace(cellText) && DateTime.TryParse(cellText.Trim(), out var parsed))
                return parsed;
            return null;
        }

        private static double? ReadDouble(object? cellValue, string? cellText)
        {
            if (cellValue is double d) return d;
            if (cellValue is float f) return (double)f;
            if (cellValue is decimal m) return (double)m;
            if (cellValue is int i) return i;
            if (cellValue is long l) return l;
            if (!string.IsNullOrWhiteSpace(cellText) && double.TryParse(cellText.Trim(), out var parsed))
                return parsed;
            return null;
        }
        
        private static int? ReadInt(object? cellValue, string? cellText)
        {
            if (cellValue is int i) return i;
            if (cellValue is long l) return (int)l;
            if (cellValue is double d) return (int)d;
            if (cellValue is float f) return (int)f;
            if (cellValue is decimal m) return (int)m;
            if (!string.IsNullOrWhiteSpace(cellText) && int.TryParse(cellText.Trim(), out var parsed)) return parsed;
           return null;
        }

        private static decimal? ReadDecimal(object? cellValue, string? cellText)
       {
            if (cellValue is decimal m) return m;
            if (cellValue is double d) return (decimal)d;
            if (cellValue is float f) return (decimal)f;
            if (cellValue is int i) return i;
            if (cellValue is long l) return l;
            if (!string.IsNullOrWhiteSpace(cellText) && decimal.TryParse(cellText.Trim(), out var parsed)) return parsed;
          return null;
       }

    }
}
