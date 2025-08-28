using Microsoft.EntityFrameworkCore;
using STAProject.Models;

namespace STAProject.Data;

public class STADbContext : DbContext
{
    public STADbContext(DbContextOptions<STADbContext> options)
        : base(options) { }

    public DbSet<ApprovedCarbonReport> ApprovedCarbonReports { get; set; }
}
