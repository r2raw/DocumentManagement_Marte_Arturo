using System;
using System.Collections.Generic;
using System.Text;

namespace DocumentManagement.Application.DTOs.Documents
{
    public sealed record DownloadDocumentResultDTO(Stream Content,string FileName,string ContentType);
}
