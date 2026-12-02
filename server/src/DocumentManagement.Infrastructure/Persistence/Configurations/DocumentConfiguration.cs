using DocumentManagement.Domain.Entity;
using DocumentManagement.Domain.ValueObject;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocumentManagement.Infrastructure.Persistence.Configurations
{
    public sealed class DocumentConfiguration : IEntityTypeConfiguration<Document>
    {
        public void Configure(EntityTypeBuilder<Document> builder) 
        {
            builder.ToTable("documents");
            builder.HasKey(d => d.Id);

            builder.Property(d => d.Id)
                .ValueGeneratedNever();

            builder.Property(d => d.FileName)
                .HasMaxLength(255)
                .IsRequired();

            builder.Property(d => d.OriginalFileName)
                .HasMaxLength(255)
                .IsRequired();

            builder.Property(d => d.FileSize)
                .IsRequired();

            builder.Property(d => d.MimeType)
                .HasConversion(mimeType => mimeType.Value, value => MimeType.Create(value))
                .HasMaxLength(50)
                .IsUnicode(false)
                .IsRequired();

            builder.Property(d => d.StorageKey)
                .HasMaxLength(255)
                .IsRequired();
            builder.Property(d => d.StorageProvider)
                .HasConversion<string>()
                .HasMaxLength(20)
                .IsUnicode(false)
                .IsRequired();

            builder.Property(d => d.CreatedAtUtc)
                .IsRequired();

            builder.Property(d => d.UpdatedAtUtc)
                .IsRequired(false);

            builder.Property(d => d.IsArchived)
                .IsRequired();

            builder.Property(d => d.PurgeLeaseUntilUtc).IsConcurrencyToken();
            builder.HasIndex(d => new { d.IsArchived, d.PurgeLeaseUntilUtc, d.UpdatedAtUtc, d.Id });
            
            builder.HasIndex(d => d.FileName)
                .IsUnique();

                builder.HasIndex(d => new
                {
                    d.StorageProvider,
                    d.StorageKey
                })
                .IsUnique();

        }
    }
}
