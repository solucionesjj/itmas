using Itmas3.Api.Authorization;
using Itmas3.Api.Contracts.Contacts;
using Itmas3.Application.Contacts;
using Itmas3.Application.Contacts.Import;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace Itmas3.Api.Controllers.Contacts;

/// <summary>
/// Import of contacts from Excel (SPEC-0013 §8.2, §12.1). The body is the file itself: no form, no name and nothing saved on
/// disk. With <c>dryRun=true</c> it answers what would happen without saving.
/// </summary>
[ApiController]
[Route("api/v1/contact-imports")]
public sealed class ContactImportsController : ControllerBase
{
    [HttpPost]
    [RequirePermission(ContactPermissions.Read)]
    [RequirePermission(ContactPermissions.Manage)]
    [RequestSizeLimit(ContactImportContract.MaxFileBytes)]
    public async Task<ActionResult<ContactImportResponse>> Import(
        [FromQuery] bool dryRun, [FromServices] ImportContactsHandler handler, CancellationToken cancellationToken)
    {
        // Not [Consumes]: it would choose an endpoint without permissions, which the fallback policy answers with 403.
        if (!MediaTypeHeaderValue.TryParse(Request.ContentType, out var contentType)
            || !contentType.MediaType.Equals(ContactImportContract.ContentType, StringComparison.OrdinalIgnoreCase))
        {
            return Problem(statusCode: StatusCodes.Status415UnsupportedMediaType, title: "El archivo debe ser un libro de Excel (.xlsx).");
        }

        using var file = await ReadBodyAsync(cancellationToken);
        return ContactImportMapping.Of(await handler.HandleAsync(new ImportContactsCommand(file, dryRun), cancellationToken));
    }

    [HttpGet("template")]
    [RequirePermission(ContactPermissions.Read)]
    [RequirePermission(ContactPermissions.Manage)]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, ContactImportContract.ContentType)]
    public IActionResult Template([FromServices] IContactWorkbook workbook) =>
        File(workbook.CreateTemplate(), ContactImportContract.ContentType, ContactImportContract.TemplateFileName);

    /// <summary>The file in memory, as reading it needs to move inside it. It also counts the bytes when the length was not declared.</summary>
    private async Task<MemoryStream> ReadBodyAsync(CancellationToken cancellationToken)
    {
        var file = new MemoryStream();
        var buffer = new byte[81_920];
        int read;
        while ((read = await Request.Body.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (file.Length + read > ContactImportContract.MaxFileBytes)
            {
                throw new BadHttpRequestException("El archivo supera el tamaño máximo.", StatusCodes.Status413PayloadTooLarge);
            }

            file.Write(buffer, 0, read);
        }

        file.Position = 0;
        return file;
    }
}
