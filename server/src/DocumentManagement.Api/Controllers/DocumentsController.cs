using DocumentManagement.Application.Features.Documents.DeleteDocument;
using DocumentManagement.Application.Features.Documents.DownloadDocument;
using DocumentManagement.Application.Features.Documents.GetDocument;
using DocumentManagement.Application.Features.Documents.PaginatedDocument;
using DocumentManagement.Application.Features.Documents.RestoreDocument;
using DocumentManagement.Application.Features.Documents.UploadDocument;
using DocumentManagement.Domain.Entity;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace DocumentManagement.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public sealed class DocumentsController : ControllerBase
    {
        private readonly ISender _sender;

        public DocumentsController(ISender sender)
        {
            _sender = sender;
        }

        [HttpPost]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(Document.MaxFileSize + 1024 * 1024)]
        [RequestFormLimits(
            MultipartBodyLengthLimit = Document.MaxFileSize)]
        public async Task<IActionResult> Upload(
            [FromForm] IFormFile file,
            CancellationToken ct)
        {
            if (file is null || file.Length == 0)
                return BadRequest("Please select a file.");

            await using var stream = file.OpenReadStream();

            var command = new UploadDocumentCommand(
                file.FileName,
                file.ContentType,
                file.Length,
                stream
            );

            var result = await _sender.Send(command, ct);

            return StatusCode(
                StatusCodes.Status201Created,
                result);
        }

        [HttpGet]
        public Task<IActionResult> GetDocuments(
            [FromQuery] string? search = null,
            [FromQuery] int take = 10,
            [FromQuery] int skip = 0,
            [FromQuery] string? sortBy = null,
            [FromQuery] bool sortDesc = false,
            CancellationToken ct = default) =>
            GetDocumentPage(new PaginatedDocumentQuery(search, take, skip, sortBy, sortDesc), ct);

        [HttpGet("archive")]
        public Task<IActionResult> GetArchivedDocuments(
            [FromQuery] string? search = null,
            [FromQuery] int take = 10,
            [FromQuery] int skip = 0,
            [FromQuery] string? sortBy = null,
            [FromQuery] bool sortDesc = false,
            CancellationToken ct = default) =>
            GetDocumentPage(new PaginatedDocumentQuery(search, take, skip, sortBy, sortDesc, Archived: true), ct);

        private async Task<IActionResult> GetDocumentPage(PaginatedDocumentQuery query, CancellationToken ct)
        {
            var result = await _sender.Send(query, ct);

            return result.IsSuccess
            ? Ok(result.Value)
            : Problem(detail: result.Error!.Message, statusCode: StatusCodes.Status400BadRequest, title: result.Error.Code);

        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetDocument(Guid id, CancellationToken ct)
        {
            var preview = await _sender.Send(new GetDocumentQuery(id), ct);
            if (preview is null)
                return NotFound();

            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Content-Security-Policy"] = "sandbox; default-src 'none'; style-src 'unsafe-inline'";
            return File(preview.Content, preview.ContentType, enableRangeProcessing: true);
        }

        [HttpGet("{id:guid}/download")]
        public async Task<IActionResult> Download(Guid id, CancellationToken ct)
        {
            var result = await _sender.Send(
                new DownloadDocumentQuery(id), ct);

            if (!result.IsSuccess || result.Value == null)
                return NotFound(result.Error);

            return File(
                result.Value.Content,
                result.Value.ContentType,
                result.Value.FileName
            );
        }

        [HttpPost("{id:guid}/restore")]
        public async Task<IActionResult> RestoreDocument(Guid id, CancellationToken ct)
        {
            var restored = await _sender.Send(new RestoreDocumentCommand(id), ct);
            return restored ? NoContent() : NotFound();
        }

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> DeleteDocument(Guid id, CancellationToken ct)
        {
            var command = new DeleteDocumentCommand(
                id
            );

            var result = await _sender.Send(command, ct);

            return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(result.Error);
        }

    }
}
