using Itmas3.Api.Authorization;
using Itmas3.Api.Contracts.Contacts;
using Itmas3.Application.Contacts;
using Itmas3.Application.Contacts.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Itmas3.Api.Controllers.Contacts;

/// <summary>Existing areas with the number of contacts, to filter and to suggest (SPEC-0013 RF-4, RF-12).</summary>
[ApiController]
[Route("api/v1/contact-areas")]
public sealed class ContactAreasController(IContactQueries queries) : ControllerBase
{
    [HttpGet]
    [RequirePermission(ContactPermissions.Read)]
    public async Task<ContactAreasResponse> List([FromQuery] Guid? customerId, CancellationToken cancellationToken)
    {
        var areas = await queries.ListAreasAsync(customerId, cancellationToken);
        return new ContactAreasResponse([.. areas.Items.Select(area => new ContactAreaResponse(area.Name, area.Count))], areas.WithoutArea);
    }
}
