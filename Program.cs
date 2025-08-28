using Microsoft.EntityFrameworkCore;
using STAProject.Data;
using OfficeOpenXml;

var builder = WebApplication.CreateBuilder(args);

// ✅ EPPlus 8 授權設定（保留這一行就好）
ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

builder.Services.AddDbContext<STADbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddControllersWithViews();

var app = builder.Build();

app.UseStaticFiles();
app.UseRouting();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Upload}/{action=Index}/{id?}");

app.Run();
