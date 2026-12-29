using Dmitry_Task5.Models;
using Microsoft.EntityFrameworkCore;

namespace Dmitry_Task5.Data;
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var users = modelBuilder.Entity<User>();
        users.ToTable("task_users");
        users.Property<string>("NormalizedEmail").HasComputedColumnSql("LOWER(\"Email\")", stored: true);
        users.HasIndex("NormalizedEmail").IsUnique().HasDatabaseName("users_email_uniq");
    }
}