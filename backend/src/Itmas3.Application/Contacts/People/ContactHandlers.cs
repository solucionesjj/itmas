using Itmas3.Application.Common.Exceptions;
using Itmas3.Application.Contacts.Abstractions;
using Itmas3.Application.Contacts.Customers;
using Itmas3.Domain.Common;
using Itmas3.Domain.Contacts;

namespace Itmas3.Application.Contacts.People;

/// <summary>The data of a contact and the customer it belongs to (SPEC-0013 RF-11).</summary>
public sealed record ContactInput(Guid CustomerId, ContactDraft Draft);

public sealed record UpdateContactCommand(Guid ContactId, int ExpectedRevision, ContactInput Input);

/// <summary>Use case: create a contact. An area that exists keeps its spelling (SPEC-0013 RN-5, CA-10).</summary>
public sealed class CreateContactHandler(
    ICustomerRepository customers, IContactRepository contacts, IContactsUnitOfWork unitOfWork, TimeProvider timeProvider)
{
    public Task<Contact> HandleAsync(ContactInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        return unitOfWork.ExecuteAsync(async (audit, ct) =>
        {
            var customer = await ContactRules.GetCustomerAsync(customers, input.CustomerId, ct);
            var details = ContactDetails.Create(input.Draft);
            await ContactRules.EnsureNameAvailableAsync(contacts, customer.Id, details.NameKey, null, ct);

            if (details.AreaKey is { } areaKey
                && (await contacts.FindAreaSpellingsAsync([areaKey], ct)).TryGetValue(areaKey, out var spelling))
            {
                details = details.WithArea(spelling);
            }

            var contact = Contact.Create(customer.Id, details, timeProvider.GetUtcNow());
            contacts.Add(contact);
            audit.Record(
                ContactAuditActions.ContactCreated, ContactAuditActions.ContactResourceType, contact.Id.ToString(), null, ContactAuditViews.Of(contact, customer.Name));
            return contact;
        }, cancellationToken);
    }
}

/// <summary>Use case: change a contact, also its customer. The area stays as it was written, so that a spelling can be corrected (RN-5).</summary>
public sealed class UpdateContactHandler(
    ICustomerRepository customers, IContactRepository contacts, IContactsUnitOfWork unitOfWork, TimeProvider timeProvider)
{
    public Task<Contact> HandleAsync(UpdateContactCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return unitOfWork.ExecuteAsync(async (audit, ct) =>
        {
            var contact = await ContactRules.GetAsync(contacts, command.ContactId, ct);
            if (contact.Revision != command.ExpectedRevision)
            {
                throw new PreconditionFailedException("Otra persona modificó este contacto. Recarga los datos e inténtalo de nuevo.");
            }

            var customer = await ContactRules.GetCustomerAsync(customers, command.Input.CustomerId, ct);
            var details = ContactDetails.Create(command.Input.Draft);
            await ContactRules.EnsureNameAvailableAsync(contacts, customer.Id, details.NameKey, contact.Id, ct);

            var previous = contact.CustomerId == customer.Id ? customer : await ContactRules.GetCustomerAsync(customers, contact.CustomerId, ct);
            var before = ContactAuditViews.Of(contact, previous.Name);
            if (contact.Update(customer.Id, details, timeProvider.GetUtcNow()))
            {
                audit.Record(
                    ContactAuditActions.ContactUpdated, ContactAuditActions.ContactResourceType, contact.Id.ToString(), before, ContactAuditViews.Of(contact, customer.Name));
            }

            return contact;
        }, cancellationToken);
    }
}

/// <summary>Use case: delete a contact for good (SPEC-0013 RF-13). The data it had stay in the audit log.</summary>
public sealed class DeleteContactHandler(ICustomerRepository customers, IContactRepository contacts, IContactsUnitOfWork unitOfWork)
{
    public Task HandleAsync(Guid contactId, CancellationToken cancellationToken) =>
        unitOfWork.ExecuteAsync(async (audit, ct) =>
        {
            var contact = await ContactRules.GetAsync(contacts, contactId, ct);
            var customer = await ContactRules.GetCustomerAsync(customers, contact.CustomerId, ct);

            contacts.Remove(contact);
            audit.Record(
                ContactAuditActions.ContactDeleted, ContactAuditActions.ContactResourceType, contact.Id.ToString(), ContactAuditViews.Of(contact, customer.Name), null);
            return true;
        }, cancellationToken);
}

internal static class ContactRules
{
    public static async Task<Contact> GetAsync(IContactRepository contacts, Guid id, CancellationToken cancellationToken) =>
        await contacts.GetAsync(id, cancellationToken) ?? throw new NotFoundException($"Contact {id} does not exist.");

    public static async Task<Customer> GetCustomerAsync(ICustomerRepository customers, Guid id, CancellationToken cancellationToken) =>
        await customers.GetAsync(id, cancellationToken) ?? throw new DomainException(CustomerRules.UnknownCustomer);

    public static async Task EnsureNameAvailableAsync(
        IContactRepository contacts, Guid customerId, string nameKey, Guid? excludeId, CancellationToken cancellationToken)
    {
        if (await contacts.NameExistsAsync(customerId, nameKey, excludeId, cancellationToken))
        {
            throw new ConflictException("Este cliente ya tiene un contacto con ese nombre.");
        }
    }
}
