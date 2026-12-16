using Itmas3.Domain.Common;
using Itmas3.Domain.Contacts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Itmas3.Infrastructure.Persistence.Configurations;

/// <summary>
/// Persistence of the emergency contacts (SPEC-0013 §13). The keys are calculated by the domain, so the unique indexes are plain
/// ones. With the expected volume (RNF-1) a search scans the table: there is no trigram index, because the migrator role cannot
/// install extensions.
/// </summary>
internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers");
        builder.HasKey(customer => customer.Id);
        builder.Property(customer => customer.Id).ValueGeneratedNever();
        builder.Property(customer => customer.Name).HasMaxLength(Customer.MaxNameLength).IsRequired();
        builder.Property(customer => customer.NameKey).HasMaxLength(Customer.MaxNameLength).IsRequired();
        builder.HasIndex(customer => customer.NameKey).IsUnique().HasDatabaseName("ux_customers_name_key");
        // Revision is the user-facing ETag; xmin protects every write.
        builder.Property<uint>("RowVersion").IsRowVersion();
    }
}

internal sealed class ContactConfiguration : IEntityTypeConfiguration<Contact>
{
    public void Configure(EntityTypeBuilder<Contact> builder)
    {
        builder.ToTable("contacts");
        builder.HasKey(contact => contact.Id);
        builder.Property(contact => contact.Id).ValueGeneratedNever();
        builder.Property(contact => contact.Name).HasMaxLength(ContactDetails.MaxNameLength).IsRequired();
        builder.Property(contact => contact.NameKey).HasMaxLength(ContactDetails.MaxNameLength).IsRequired();
        builder.Property(contact => contact.Position).HasMaxLength(ContactDetails.MaxPositionLength);
        builder.Property(contact => contact.Area).HasMaxLength(ContactDetails.MaxAreaLength);
        builder.Property(contact => contact.AreaKey).HasMaxLength(ContactDetails.MaxAreaLength);
        builder.Property(contact => contact.Email).HasMaxLength(EmailAddress.MaxLength);
        builder.Property(contact => contact.PrimaryPhone).HasMaxLength(PhoneNumber.MaxLength);
        builder.Property(contact => contact.SecondaryPhone).HasMaxLength(PhoneNumber.MaxLength);
        builder.Property(contact => contact.WhatsApp).HasMaxLength(ContactDetails.MaxWhatsAppLength);
        builder.Property(contact => contact.Notes).HasMaxLength(ContactDetails.MaxNotesLength);
        builder.Property(contact => contact.SearchText).IsRequired();
        builder.Property<uint>("RowVersion").IsRowVersion();

        // Restrict: a customer with contacts is never deleted (RN-13). The relationship also orders the writes of a merge.
        builder.HasOne<Customer>().WithMany().HasForeignKey(contact => contact.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(contact => new { contact.CustomerId, contact.NameKey }).IsUnique().HasDatabaseName("ux_contacts_customer_name");
        builder.HasIndex(contact => contact.AreaKey).HasDatabaseName("ix_contacts_area_key");
    }
}
