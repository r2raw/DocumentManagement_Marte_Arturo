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
    }
}