using Microsoft.EntityFrameworkCore;

namespace DuplicateFinder.Api.Data;

public sealed class Document
{
    public Guid Id { get; set; }
    public required string OriginalName { get; set; }
    public required string StorageKey { get; set; }
    public long SizeBytes { get; set; }
    public required byte[] Sha256 { get; set; }
    public DateTimeOffset StoredModifiedUtc { get; set; }
    public DateTimeOffset CreatedUtc { get; set; }
}

public sealed class ArchiveDb(DbContextOptions<ArchiveDb> options) : DbContext(options)
{
    public DbSet<Document> Documents => Set<Document>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        var doc = model.Entity<Document>();
        doc.ToTable("Documents", table => table.HasCheckConstraint("CK_Size", "[SizeBytes] >= 0"));
        doc.Property(d => d.Id).ValueGeneratedNever();
        doc.Property(d => d.OriginalName).HasMaxLength(255);
        doc.Property(d => d.StorageKey).HasMaxLength(80);
        doc.Property(d => d.Sha256).HasColumnType("binary(32)");
        doc.HasIndex(d => new { d.SizeBytes, d.Sha256 });
        doc.HasIndex(d => d.StorageKey).IsUnique();
    }
}
