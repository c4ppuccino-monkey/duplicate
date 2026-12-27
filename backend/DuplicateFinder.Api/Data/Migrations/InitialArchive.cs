using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace DuplicateFinder.Api.Data;

[DbContext(typeof(ArchiveDb))]
[Migration("20260101000000_InitialArchive")]
public sealed class InitialArchive : Migration
{
    protected override void Up(MigrationBuilder builder)
    {
        builder.Sql("""
            CREATE TABLE [Documents] (
                [Id] uniqueidentifier NOT NULL CONSTRAINT [PK_Documents] PRIMARY KEY,
                [OriginalName] nvarchar(255) NOT NULL,
                [StorageKey] nvarchar(80) NOT NULL,
                [SizeBytes] bigint NOT NULL,
                [Sha256] binary(32) NOT NULL,
                [StoredModifiedUtc] datetimeoffset(7) NOT NULL,
                [CreatedUtc] datetimeoffset(7) NOT NULL,
                CONSTRAINT [CK_Size] CHECK ([SizeBytes] >= 0)
            );
            CREATE UNIQUE INDEX [IX_Documents_StorageKey] ON [Documents] ([StorageKey]);
            CREATE INDEX [IX_Documents_SizeBytes_Sha256] ON [Documents] ([SizeBytes], [Sha256]);
            """);
    }

    protected override void Down(MigrationBuilder builder) => builder.DropTable("Documents");

    protected override void BuildTargetModel(ModelBuilder model) => InitialModel.Build(model);
}

[DbContext(typeof(ArchiveDb))]
public sealed class ArchiveDbModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder) => InitialModel.Build(modelBuilder);
}

// Frozen schema shared by the first migration and its snapshot.
internal static class InitialModel
{
    internal static void Build(ModelBuilder model)
    {
        model.HasAnnotation("ProductVersion", "10.0.0").HasAnnotation("Relational:MaxIdentifierLength", 128);
        model.UseIdentityColumns();
        var d = model.Entity("DuplicateFinder.Api.Data.Document");
        d.Property<Guid>("Id").HasColumnType("uniqueidentifier");
        d.Property<string>("OriginalName").IsRequired().HasMaxLength(255).HasColumnType("nvarchar(255)");
        d.Property<string>("StorageKey").IsRequired().HasMaxLength(80).HasColumnType("nvarchar(80)");
        d.Property<long>("SizeBytes").HasColumnType("bigint");
        d.Property<byte[]>("Sha256").IsRequired().HasColumnType("binary(32)");
        d.Property<DateTimeOffset>("StoredModifiedUtc").HasColumnType("datetimeoffset");
        d.Property<DateTimeOffset>("CreatedUtc").HasColumnType("datetimeoffset");
        d.HasKey("Id");
        d.HasIndex("SizeBytes", "Sha256");
        d.HasIndex("StorageKey").IsUnique();
        d.ToTable("Documents", table => table.HasCheckConstraint("CK_Size", "[SizeBytes] >= 0"));
    }
}
