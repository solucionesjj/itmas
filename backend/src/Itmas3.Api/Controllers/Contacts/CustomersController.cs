using System.ComponentModel.DataAnnotations;
using Itmas3.Api.Authorization;
using Itmas3.Api.Contracts.Authorization;
using Itmas3.Api.Contracts.Contacts;
using Itmas3.Api.Controllers.Authorization;
using Itmas3.Application.Contacts;
using Itmas3.Application.Contacts.Customers;
using Itmas3.Application.Contacts.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Itmas3.Api.Controllers.Contacts;

/// <summary>
/// Customers of the emergency contacts (SPEC-0013 §12.1). Renaming to the name of another customer is a conflict; merging two
/// repeated customers is an explicit operation with a dry run (RF-14b). Every change also requires <c>contacts.read</c> (§7).
/// </summary>
[ApiController]
[Route("api/v1/customers")]
public sealed class CustomersController(IContactQueries queries) : ControllerBase
{
    private const string MissingIfMatch = "Falta la cabecera If-Match con la versión del cliente.";

    /// <param name="search">Words that the name must contain.</param>
    /// <param name="name">Finds the same customer (RN-3), for example to offer a merge.</param>
    [HttpGet]
    [RequirePermission(ContactPermissions.Read)]
    public async Task<PagedResponse<CustomerResponse>> Search(
        [FromQuery, StringLength(Domain.Contacts.Customer.MaxNameLength)] string? search,
        [FromQuery, StringLength(Domain.Contacts.Customer.MaxNameLength)] string? name,
        [FromQuery, Range(1, ContactsContract.MaxPage)] int page = 1,
        [FromQuery, Range(1, PagingDefaults.MaxPageSize)] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await queries.SearchCustomersAsync(search, name, PagingDefaults.Page(page, pageSize), cancellationToken);
        return new PagedResponse<CustomerResponse>([.. result.Items.Select(ContactMapping.Of)], result.Page, result.PageSize, result.Total);
    }

    [HttpGet("{id:guid}")]
    [RequirePermission(ContactPermissions.Read)]
    public async Task<ActionResult<CustomerResponse>> Get(Guid id, CancellationToken cancellationToken)
    {
        if (await queries.GetCustomerAsync(id, cancellationToken) is not { } view)
        {
            return NotFound();
        }

        Response.Headers.ETag = EntityTags.Format(view.Revision);
        return ContactMapping.Of(view);
    }

    [HttpPost]
    [RequirePermission(ContactPermissions.Read)]
    [RequirePermission(ContactPermissions.Manage)]
    [ProducesResponseType<CustomerResponse>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CustomerRequest request, [FromServices] CreateCustomerHandler handler, CancellationToken cancellationToken)
    {
        var customer = await handler.HandleAsync(request.Name, cancellationToken);
        if (await queries.GetCustomerAsync(customer.Id, cancellationToken) is not { } view)
        {
            return NotFound();
        }

        Response.Headers.ETag = EntityTags.Format(view.Revision);
        return Created($"/api/v1/customers/{view.Id}", ContactMapping.Of(view));
    }

    [HttpPut("{id:guid}")]
    [RequirePermission(ContactPermissions.Read)]
    [RequirePermission(ContactPermissions.Manage)]
    [ProducesResponseType<CustomerResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Rename(
        Guid id,
        CustomerRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        [FromServices] RenameCustomerHandler handler,
        CancellationToken cancellationToken)
    {
        if (!EntityTags.TryParse(ifMatch, out var expectedRevision))
        {
            return Problem(statusCode: StatusCodes.Status428PreconditionRequired, title: MissingIfMatch);
        }

        await handler.HandleAsync(new RenameCustomerCommand(id, expectedRevision, request.Name), cancellationToken);
        if (await queries.GetCustomerAsync(id, cancellationToken) is not { } view)
        {
            return NotFound();
        }

        Response.Headers.ETag = EntityTags.Format(view.Revision);
        return Ok(ContactMapping.Of(view));
    }

    /// <summary>
    /// Moves every contact of the customer to the target and deletes the customer. With <c>dryRun=true</c> it only says how many
    /// would move and which names both have. <c>If-Match</c> is the version of the customer that is deleted.
    /// </summary>
    [HttpPost("{id:guid}/merge")]
    [RequirePermission(ContactPermissions.Read)]
    [RequirePermission(ContactPermissions.Manage)]
    [ProducesResponseType<CustomerMergeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Merge(
        Guid id,
        MergeCustomersRequest request,
        [FromQuery] bool dryRun,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        [FromServices] MergeCustomersHandler handler,
        CancellationToken cancellationToken)
    {
        if (!EntityTags.TryParse(ifMatch, out var expectedRevision))
        {
            return Problem(statusCode: StatusCodes.Status428PreconditionRequired, title: MissingIfMatch);
        }

        var result = await handler.HandleAsync(new MergeCustomersCommand(id, expectedRevision, request.TargetCustomerId, dryRun), cancellationToken);
        return Ok(ContactMapping.Of(result, dryRun));
    }

    [HttpDelete("{id:guid}")]
    [RequirePermission(ContactPermissions.Read)]
    [RequirePermission(ContactPermissions.Manage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, [FromServices] DeleteCustomerHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, cancellationToken);
        return NoContent();
    }
}
