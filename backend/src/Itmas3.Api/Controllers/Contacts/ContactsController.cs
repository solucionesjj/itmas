using System.ComponentModel.DataAnnotations;
using Itmas3.Api.Authorization;
using Itmas3.Api.Contracts.Authorization;
using Itmas3.Api.Contracts.Contacts;
using Itmas3.Api.Controllers.Authorization;
using Itmas3.Application.Contacts;
using Itmas3.Application.Contacts.People;
using Itmas3.Application.Contacts.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Itmas3.Api.Controllers.Contacts;

/// <summary>
/// Emergency contacts of the customers (SPEC-0013 §12.1). Updates use <c>ETag</c> and <c>If-Match</c>. Every change also
/// requires <c>contacts.read</c> (§7).
/// </summary>
[ApiController]
[Route("api/v1/contacts")]
public sealed class ContactsController(IContactQueries queries) : ControllerBase
{
    [HttpGet]
    [RequirePermission(ContactPermissions.Read)]
    public async Task<ActionResult<PagedResponse<ContactResponse>>> Search(
        [FromQuery, StringLength(ContactsContract.MaxSearchLength)] string? search,
        [FromQuery] Guid? customerId,
        [FromQuery, StringLength(Domain.Contacts.ContactDetails.MaxAreaLength)] string? area,
        [FromQuery] bool withoutArea,
        [FromQuery, RegularExpression(ContactsContract.SortPattern)] string? sort,
        [FromQuery, Range(1, ContactsContract.MaxPage)] int page = 1,
        [FromQuery, Range(1, PagingDefaults.MaxPageSize)] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (withoutArea && !string.IsNullOrWhiteSpace(area))
        {
            ModelState.AddModelError(nameof(withoutArea), "Elige un área o «Sin área», no las dos.");
            return ValidationProblem();
        }

        var sortBy = sort?.TrimStart('-') switch
        {
            "name" => ContactSort.Name,
            "area" => ContactSort.Area,
            _ => ContactSort.Customer,
        };
        var result = await queries.SearchContactsAsync(
            new ContactFilter(search, customerId, area, withoutArea, sortBy, sort?.StartsWith('-') == true, PagingDefaults.Page(page, pageSize)), cancellationToken);
        return new PagedResponse<ContactResponse>([.. result.Items.Select(ContactMapping.Of)], result.Page, result.PageSize, result.Total);
    }

    [HttpGet("{id:guid}")]
    [RequirePermission(ContactPermissions.Read)]
    public async Task<ActionResult<ContactResponse>> Get(Guid id, CancellationToken cancellationToken)
    {
        if (await queries.GetContactAsync(id, cancellationToken) is not { } view)
        {
            return NotFound();
        }

        Response.Headers.ETag = EntityTags.Format(view.Revision);
        return ContactMapping.Of(view);
    }

    [HttpPost]
    [RequirePermission(ContactPermissions.Read)]
    [RequirePermission(ContactPermissions.Manage)]
    [ProducesResponseType<ContactResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(ContactRequest request, [FromServices] CreateContactHandler handler, CancellationToken cancellationToken)
    {
        var contact = await handler.HandleAsync(request.ToInput(), cancellationToken);
        if (await queries.GetContactAsync(contact.Id, cancellationToken) is not { } view)
        {
            return NotFound();
        }

        Response.Headers.ETag = EntityTags.Format(view.Revision);
        return Created($"/api/v1/contacts/{view.Id}", ContactMapping.Of(view));
    }

    [HttpPut("{id:guid}")]
    [RequirePermission(ContactPermissions.Read)]
    [RequirePermission(ContactPermissions.Manage)]
    [ProducesResponseType<ContactResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(
        Guid id,
        ContactRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        [FromServices] UpdateContactHandler handler,
        CancellationToken cancellationToken)
    {
        if (!EntityTags.TryParse(ifMatch, out var expectedRevision))
        {
            return Problem(statusCode: StatusCodes.Status428PreconditionRequired, title: "Falta la cabecera If-Match con la versión del contacto.");
        }

        await handler.HandleAsync(new UpdateContactCommand(id, expectedRevision, request.ToInput()), cancellationToken);
        if (await queries.GetContactAsync(id, cancellationToken) is not { } view)
        {
            return NotFound();
        }

        Response.Headers.ETag = EntityTags.Format(view.Revision);
        return Ok(ContactMapping.Of(view));
    }

    /// <summary>Deletes the contact for good; its data stay in the audit log (RF-13).</summary>
    [HttpDelete("{id:guid}")]
    [RequirePermission(ContactPermissions.Read)]
    [RequirePermission(ContactPermissions.Manage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, [FromServices] DeleteContactHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, cancellationToken);
        return NoContent();
    }
}
