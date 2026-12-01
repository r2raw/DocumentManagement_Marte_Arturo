using DocumentManagement.Application.Features.Documents.PaginatedDocument;
using DocumentManagement.Application.Features.Documents.UploadDocument;
using DocumentManagement.Domain.Entity;
using MediatR;
using Microsoft.AspNetCore.Mvc;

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

        [HttpPost("upload")]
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

        [HttpGet("documents")]
        public async Task<IActionResult> GetDocuments(
            [FromQuery] string? search = null,
            [FromQuery] int take = 10,
            [FromQuery] int skip = 0,
            [FromQuery] string? sortBy = null,
            [FromQuery] bool sortDesc = false, 
            CancellationToken ct = default) 
        {
            var query = new PaginatedDocumentQuery(search, take, skip, sortBy, sortDesc);

            var result = await _sender.Send(query, ct);

            return result.IsSuccess
            ? Ok(result.Value)
            : Problem(detail: result.Error!.Message, statusCode: StatusCodes.Status400BadRequest, title: result.Error.Code);

        }
    }
}