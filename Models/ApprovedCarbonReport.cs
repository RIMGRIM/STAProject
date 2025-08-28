using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace STAProject.Models
{
    // 在 TaxId + ApprovedDate 上建立唯一索引，避免重複匯入
    [Index(nameof(TaxId), nameof(ApprovedDate), IsUnique = true)]
    public class ApprovedCarbonReport
    {
        public int Id { get; set; }

        public string? AuditResult { get; set; }          // 審核結果
        public string? Auditor { get; set; }              // 碳健檢人員
        public string? Role { get; set; }                 // 會員角色
        public string? Email { get; set; }                // Email

        public DateTime? StartDate { get; set; }          // 實作起算日
        public DateTime? EndDate { get; set; }            // 實作截止日

        // 統編：固定長度 nvarchar(10)，不可為 NULL
        [Required]
        [Column(TypeName = "nvarchar(10)")]
        public string TaxId { get; set; } = default!;

        public string? CompanyName { get; set; }          // 企業名稱
        public string? LeaderGender { get; set; }         // 負責人性別
        public string? City { get; set; }                 // 縣市

        public int? Employees { get; set; }               // 員工人數
        public decimal? Revenue { get; set; }             // 年度營業額(萬元)

        public string? IndustryCategory { get; set; }     // 大業別
        public string? TaxCategoryCustom { get; set; }    // 稅務行業別(自定義)
        public string? TaxCategoryMain { get; set; }      // 稅務行業別(大)
        public string? SubIndustry { get; set; }          // 次產業(中)
        public string? TaxCode { get; set; }              // 稅務行業代碼

        public double? TotalCarbon { get; set; }          // 總碳排量
        public DateTime? ApprovedDate { get; set; }       // 審核通過日期
    }
}
