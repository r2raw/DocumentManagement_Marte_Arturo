using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DocumentManagement.Api.Controllers;
using DocumentManagement.Application.Abstractions.Persistence;
using DocumentManagement.Application.Abstractions.Storage;
using DocumentManagement.Application.DTOs.Documents;
using DocumentManagement.Domain.Entity;
using DocumentManagement.Domain.Enums;
using DocumentManagement.Domain.ValueObject;
using DocumentManagement.Infrastructure.Persistence;
using DocumentManagement.Infrastructure.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace DocumentManagement.Api.Tests;

public sealed class DocumentsApiTests
{
    private const string Route = "/api/documents";

    [Fact]
    public async Task Multipart_upload_returns_created_id_and_normalizes_duplicate_name()
    {
        await using var app = new TestApi();
        app.Documents.FileNameExistsAsync("sample.png", Arg.Any<CancellationToken>()).Returns(true);
        app.Storage.UploadAsync(Arg.Any<Stream>(), "image/png", Arg.Any<CancellationToken>())
            .Returns(new FileStorageResult("generated", StorageProvider.Local));
        using var client = app.CreateClient();
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent([1, 2, 3]);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(file, "file", "sample.png");
        using var response = await client.PostAsync(Route, form);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = body.GetProperty("id").GetGuid();
        Assert.NotEqual(Guid.Empty, id);
        Assert.False(body.TryGetProperty("storageKey", out _));
        await app.Documents.Received(1).AddAsync(Arg.Is<Document>(d =>
            d.Id == id && d.FileName == "sample (1).png" && d.OriginalFileName == "sample.png" && d.FileSize == 3),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("empty")]
    [InlineData("malformed")]
    [InlineData("oversized")]
    public async Task Invalid_multipart_bodies_are_rejected_before_storage(string scenario)
    {
        await using var app = new TestApi();
        using var client = app.CreateClient();
        using var form = new MultipartFormDataContent();
        if (scenario == "missing")
            form.Add(new StringContent("value"), "other");
        else
            form.Add(new ByteArrayContent(new byte[scenario == "oversized" ? Document.MaxFileSize + 1 : 0]), "file", "file.png");
        using var malformed = new StringContent("invalid multipart boundary");
        malformed.Headers.ContentType = new MediaTypeHeaderValue("multipart/form-data");
        using var response = await client.PostAsync(Route, scenario == "malformed" ? malformed : form);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(app.Storage.ReceivedCalls());
    }

    [Theory]
    [InlineData("", null, 10, 0, null, false, false)]
    [InlineData("/archive?search=report&take=50&skip=50&sortBy=archivedAtUtc&sortDesc=true",
        "report", 50, 50, "archivedAtUtc", true, true)]
    public async Task Lists_bind_query_and_serialize_public_metadata(string path, string? search, int take,
        int skip, string? sortBy, bool descending, bool archived)
    {
        await using var app = new TestApi();
        var now = DateTimeOffset.UtcNow;
        var item = new DocumentListItemDTO(Guid.NewGuid(), "report.png", 7, "image/png", now, archived ? now : null);
        app.Documents.GetPaginatedDocuments(search, take, skip, sortBy, descending, Arg.Any<CancellationToken>(), archived)
            .Returns((new List<DocumentListItemDTO> { item }, 51));
        using var client = app.CreateClient();
        using var response = await client.GetAsync(Route + path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(51, body.GetProperty("totalCount").GetInt32());
        var row = Assert.Single(body.GetProperty("items").EnumerateArray());
        Assert.Equal(item.Id, row.GetProperty("id").GetGuid());
        Assert.Equal("image/png", row.GetProperty("mimeType").GetString());
        Assert.Equal(item.ArchivedAtUtc, row.GetProperty("archivedAtUtc").Deserialize<DateTimeOffset?>());
        Assert.False(row.TryGetProperty("storageKey", out _));
    }

    [Theory]
    [InlineData("take=abc", "take")]
    [InlineData("skip=2147483648", "skip")]
    [InlineData("sortDesc=maybe", "sortDesc")]
    public async Task Invalid_query_binding_returns_validation_problem_details(string query, string field)
    {
        await using var app = new TestApi();
        using var client = app.CreateClient();
        using var response = await client.GetAsync(Route + "?" + query);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("errors").TryGetProperty(field, out _));
        Assert.Empty(app.Documents.ReceivedCalls());
    }

    [Fact]
    public async Task Preview_supports_byte_ranges_and_download_uses_an_attachment_filename()
    {
        await using var app = new TestApi();
        var document = Document.Create("résumé.png", "résumé.png", MimeType.Png, "internal", 4, StorageProvider.Local);
        app.Documents.GetActiveDocumentAsync(document.Id, Arg.Any<CancellationToken>()).Returns(document);
        app.Documents.GetDocumentStorageAsync(document.Id, Arg.Any<CancellationToken>()).Returns(
            new DocumentStorageDTO(document.Id, document.FileName, document.MimeType, document.StorageKey, document.StorageProvider));
        using var preview = new MemoryStream([10, 20, 30, 40]);
        using var download = new MemoryStream([10, 20, 30, 40]);
        app.Storage.DownloadAsync("internal", StorageProvider.Local, Arg.Any<CancellationToken>()).Returns(preview, download);
        using var client = app.CreateClient();
        using var range = new HttpRequestMessage(HttpMethod.Get, $"{Route}/{document.Id}");
        range.Headers.Range = new RangeHeaderValue(1, 2);
        using var partial = await client.SendAsync(range);
        Assert.Equal(HttpStatusCode.PartialContent, partial.StatusCode);
        Assert.Equal("image/png", partial.Content.Headers.ContentType?.MediaType);
        Assert.Equal("bytes 1-2/4", partial.Content.Headers.ContentRange?.ToString());
        Assert.Equal(new byte[] { 20, 30 }, await partial.Content.ReadAsByteArrayAsync());
        Assert.Equal("nosniff", Assert.Single(partial.Headers.GetValues("X-Content-Type-Options")));
        Assert.StartsWith("sandbox", Assert.Single(partial.Headers.GetValues("Content-Security-Policy")));
        using var attachment = await client.GetAsync($"{Route}/{document.Id}/download");
        Assert.Equal(HttpStatusCode.OK, attachment.StatusCode);
        Assert.Equal("image/png", attachment.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", attachment.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal(document.FileName, attachment.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.Equal(new byte[] { 10, 20, 30, 40 }, await attachment.Content.ReadAsByteArrayAsync());
        Assert.False(preview.CanRead);
        Assert.False(download.CanRead);
    }

    [Fact]
    public async Task Archive_and_restore_return_success_once_and_missing_for_repeated_transitions()
    {
        await using var app = new TestApi();
        var id = Guid.NewGuid();
        app.Documents.DeleteDocumentAsync(id, Arg.Any<CancellationToken>()).Returns(true, false);
        app.Documents.RestoreDocumentAsync(id, Arg.Any<CancellationToken>()).Returns(true, false);
        using var client = app.CreateClient();
        using var archive = await client.DeleteAsync($"{Route}/{id}");
        Assert.Equal(HttpStatusCode.OK, archive.StatusCode);
        Assert.Equal(id, (await archive.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
        using var archived = await client.DeleteAsync($"{Route}/{id}");
        Assert.Equal(HttpStatusCode.NotFound, archived.StatusCode);
        Assert.Equal("Document.NotFound", (await archived.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        using var restore = await client.PostAsync($"{Route}/{id}/restore", null);
        Assert.Equal(HttpStatusCode.NoContent, restore.StatusCode);
        using var restored = await client.PostAsync($"{Route}/{id}/restore", null);
        Assert.Equal(HttpStatusCode.NotFound, restored.StatusCode);
        Assert.Empty(app.Storage.ReceivedCalls());
    }

    [Theory]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task Preview_returns_not_found_for_invalid_or_missing_identifier(string id)
    {
        await using var app = new TestApi();
        using var client = app.CreateClient();
        using var response = await client.GetAsync($"{Route}/{id}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(app.Storage.ReceivedCalls());
    }

    [Fact]
    public async Task Missing_preview_file_is_reported_as_not_found_without_storage_details()
    {
        await using var app = new TestApi();
        var document = Document.Create("sample.png", "sample.png", MimeType.Png, "internal", 4, StorageProvider.Local);
        app.Documents.GetActiveDocumentAsync(document.Id, Arg.Any<CancellationToken>()).Returns(document);
        app.Storage.DownloadAsync("internal", StorageProvider.Local, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<Stream>(new FileNotFoundException("Private storage location")));
        using var client = app.CreateClient();
        using var result = await client.GetAsync($"{Route}/{document.Id}");
        Assert.Equal(HttpStatusCode.NotFound, result.StatusCode);
        Assert.DoesNotContain("Private storage location", await result.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Development_preflight_allows_configured_frontend_origin()
    {
        await using var app = new TestApi();
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, Route);
        request.Headers.Add("Origin", "http://localhost:5173");
        request.Headers.Add("Access-Control-Request-Method", "POST");
        using var result = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NoContent, result.StatusCode);
        Assert.Equal("http://localhost:5173",
            Assert.Single(result.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Empty(app.Documents.ReceivedCalls());
    }

    private sealed class TestApi : WebApplicationFactory<DocumentsController>
    {
        public IDocumentRepository Documents { get; } = Substitute.For<IDocumentRepository>();
        public IFileStorageService Storage { get; } = Substitute.For<IFileStorageService>();

        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = "Server=unused;Database=unused",
                [$"{LocalStorageOptions.SectionName}:RootPath"] = Path.GetTempPath(),
                ["ArchivedDocumentCleanup:Enabled"] = "false"
            }));
            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder) => builder
            .UseEnvironment("Development")
            .ConfigureTestServices(services =>
            {
                services.RemoveAll<DataContext>();
                services.RemoveAll<IDocumentRepository>();
                services.RemoveAll<IUnitOfWork>();
                services.RemoveAll<IFileStorageService>();
                services.AddSingleton(Documents);
                services.AddSingleton(Substitute.For<IUnitOfWork>());
                services.AddSingleton(Storage);
            });
    }
}
