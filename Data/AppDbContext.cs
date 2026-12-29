using Microsoft.EntityFrameworkCore;
namespace Dmitry_Task5.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }
        //public DbSet<Dmitry_Task5.Models.Product> Products { get; set; }
    }
}
