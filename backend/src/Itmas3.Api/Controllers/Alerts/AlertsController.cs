using System.ComponentModel.DataAnnotations;
using Itmas3.Api.Authorization;
using Itmas3.Api.Contracts.Alerts;
using Itmas3.Api.Contracts.Authorization;
using Itmas3.Api.Controllers.Authorization;
using Itmas3.Application.Alerts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Itmas3.Api.Controllers.Alerts;

/// <summary>
/// The caller's own alert inbox (SPEC-0012 §12.1). It grants nothing for being signed in: every use case keeps only the
/// sources whose <c>alerts.&lt;source&gt;.read</c> permission the caller holds (§10.4, constitution §3.3 and §3.4).
/// </summary>
[ApiController]
[Route("api/v1/alerts")]
[Authorize(Policy = AuthorizationPolicies.AuthenticatedUser)]
public sealed class AlertsController : ControllerBase
{
    [HttpGet]
    public async Task<PagedResponse<AlertResponse>> List(
        [FromServices] ListAlertsHandler handler,
        [FromQuery, StringLength(AlertsContract.MaxSourceLength)] string? source,
        [FromQuery, RegularExpression(AlertsContract.SeverityPattern)] string? severity,
        [FromQuery, RegularExpression(AlertsContract.StatePattern)] string? state,
        [FromQuery, Range(1, AlertsContract.MaxPage)] int page = 1,
        [FromQuery, Range(1, PagingDefaults.MaxPageSize)] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await handler.HandleAsync(AlertsContract.Filter(source, severity, state), PagingDefaults.Page(page, pageSize), cancellationToken);
        return new PagedResponse<AlertResponse>([.. result.Items.Select(AlertResponse.Of)], result.Page, result.PageSize, result.Total);
    }

    [HttpGet("unread-count")]
    public async Task<UnreadCountResponse> UnreadCount([FromServices] CountUnreadAlertsHandler handler, CancellationToken cancellationToken) =>
        new(await handler.HandleAsync(cancellationToken));

    [HttpGet("sources")]
    public async Task<IReadOnlyList<AlertSourceResponse>> Sources([FromServices] ListAlertSourcesHandler handler, CancellationToken cancellationToken) =>
        [.. (await handler.HandleAsync(cancellationToken)).Select(AlertSourceResponse.Of)];

    [HttpPut("{id:guid}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkRead(Guid id, [FromServices] MarkAlertReadHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, read: true, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkUnread(Guid id, [FromServices] MarkAlertReadHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(id, read: false, cancellationToken);
        return NoContent();
    }

    [HttpPost("read-all")]
    public async Task<ReadAllResponse> ReadAll(
        [FromServices] MarkAllAlertsReadHandler handler, ReadAllRequest? request, CancellationToken cancellationToken) =>
        new(await handler.HandleAsync(AlertsContract.Filter(request?.Source, request?.Severity, request?.State), cancellationToken));
}
