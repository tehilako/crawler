using Crawl.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Crawl.Infrastructure.Persistence;

public class CrawlDbContext : DbContext
{
    public CrawlDbContext(DbContextOptions<CrawlDbContext> options) : base(options)
    {
    }

    public DbSet<Job> Jobs => Set<Job>();
    public DbSet<Page> Pages => Set<Page>();
    public DbSet<Edge> Edges => Set<Edge>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Job>(e =>
        {
            e.ToTable("Jobs");
            e.HasKey(x => x.Id);
            e.Property(x => x.InputUrl).HasMaxLength(2048).IsRequired();
            e.Property(x => x.FailureReason).HasMaxLength(4000);
            e.Property(x => x.Status).HasConversion<int>();
        });

        modelBuilder.Entity<Page>(e =>
        {
            e.ToTable("Pages");
            e.HasKey(x => x.Id);
            e.Property(x => x.Url).HasMaxLength(2048).IsRequired();
            e.HasIndex(x => new { x.JobId, x.Url }).IsUnique();
            e.HasOne<Job>().WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Edge>(e =>
        {
            e.ToTable("Edges");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.JobId, x.ParentPageId, x.ChildPageId }).IsUnique();
            e.HasOne<Job>().WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Page>().WithMany().HasForeignKey(x => x.ParentPageId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Page>().WithMany().HasForeignKey(x => x.ChildPageId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
