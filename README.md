# Document Management System

This project is my submission for the **P&A Grant Thornton Backend Developer Technical Assessment**. It provides a C# REST API to upload, list, read, download, and archive documents. SQL Server stores document metadata and storage identifiers. The API host stores file contents separately on its filesystem. Evaluators can use Postman or cURL with the API alone, or run the optional React client.

## Table of contents

- [Implemented features](#implemented-features)
- [Technology stack](#technology-stack)
- [Architecture and design decisions](#architecture-and-design-decisions)
- [Repository structure](#repository-structure)
- [Prerequisites](#prerequisites)
- [Quick start](#quick-start)
- [Database setup](#database-setup)
- [Local file storage](#local-file-storage)
- [Configuration reference](#configuration-reference)
- [Running the backend](#running-the-backend)
- [Running the frontend](#running-the-frontend)
- [API reference](#api-reference)
- [Postman walkthrough](#postman-walkthrough)
- [cURL examples](#curl-examples)
- [Archive lifecycle and cleanup](#archive-lifecycle-and-cleanup)
- [Validation and security](#validation-and-security)
- [Automated testing](#automated-testing)
- [AI-assisted development disclosure](#ai-assisted-development-disclosure)
- [Assumptions and known limitations](#assumptions-and-known-limitations)
- [Future improvements](#future-improvements)
- [Assessment requirements mapping](#assessment-requirements-mapping)
- [Troubleshooting](#troubleshooting)

## Implemented features

- **Core workflow.** Upload one file per multipart request, list document metadata, stream active files inline, download attachments, and archive documents through the DELETE route. The API enforces a 10 MiB file limit and accepts a defined set of image, video, and audio MIME types. Duplicate filenames receive a numbered suffix during upload, with a unique database index as the final safeguard.
- **Enhancements.** Active and archived lists support filename search, sorting, and offset pagination. Archived documents can be restored until cleanup claims them. An optional hosted worker permanently purges expired archives. The React client provides upload, preview, download, archive, and restore controls.
- **Storage support.** Local filesystem storage is available. The cloud adapter is a placeholder and the storage abstraction supports adding a real provider later.

## Technology stack

| Responsibility | Implementation |
| --- | --- |
| Backend | C# on .NET 10, ASP.NET Core controllers and built-in dependency injection |
| Persistence | Microsoft SQL Server, EF Core and SQL Server provider 10.0.10 |
| Architecture and requests | Onion Architecture, CQRS with MediatR 15.0.0 |
| Validation | Domain and handler checks, ASP.NET Core model binding, FluentValidation 12.2.0 validators |
| API description | ASP.NET Core OpenAPI 10.0.12 |
| Storage and scheduling | Local filesystem via `IFileStorageService`, .NET `BackgroundService` and `PeriodicTimer` |
| Frontend | React 19.3.1, TypeScript 6.0.3, Vite 8.4.0, Tailwind CSS 4.3.5 and component styles |
| HTTP and server state | Axios 1.21.1 and TanStack React Query 5.108.4 |
| Automated tests | xUnit 2.9.3, NSubstitute 6.2.0, ASP.NET Core MVC Testing 10.0.10, NetArchTest 1.3.2, Vitest 5.1.2 and Testing Library |

Frontend versions are from [package-lock.json](client/package-lock.json). Backend package references are in the project files under [server](server).

## Architecture and design decisions

```mermaid
flowchart LR
    Client["React, Postman or cURL"] -->|HTTP| API["ASP.NET Core API"]
    API --> App["Application"]
    API --> Infra["Infrastructure"]
    App --> Domain["Domain"]
    Infra --> App
    Infra --> SQL["SQL Server"]
    Infra --> Files["Local file storage"]
```

| Layer | Responsibilities |
| --- | --- |
| Domain | `Document` owns creation and archive/restore invariants. `MimeType` normalizes and classifies supported MIME values. Base types provide identity, audit fields, value equality, domain events, and results. |
| Application | MediatR commands and queries orchestrate uploads, reads, downloads, archiving, restoration, and purge. This layer owns DTOs, validators, and persistence and storage interfaces. |
| Infrastructure | EF Core maps entities and translates queries. Repositories implement persistence contracts and the Unit of Work saves changes and dispatches pending domain events. Infrastructure also implements storage, options binding, and cleanup scheduling. |
| API | Controllers bind requests and translate handler outcomes to HTTP responses. The API is the dependency injection composition root. Development adds OpenAPI and CORS, while other environments use HTTPS redirection. |
| Frontend | A separate React application uses Axios for HTTP and React Query for fetching, caching, and refreshing lists. |

Arrows between backend projects show dependency direction. Domain is the innermost layer. The API references Infrastructure to register implementations, while Application defines the interfaces those implementations satisfy.

### Why I chose Onion Architecture

I am still learning Onion Architecture. I have used it in personal projects and maintain a reusable template based on it. I chose it for this assessment to practice keeping rules such as upload limits and archive transitions separate from EF Core, HTTP, and filesystem operations. I also wanted to improve the conventions in my template and understand where dependency inversion is worth the extra structure.

A simpler layered design would also fit the assessment. Onion Architecture adds projects, interfaces, and wiring, which makes small changes more involved. It gives me a clear place to test the rules independently and a way to replace local storage later while keeping the use cases stable. Deciding when that flexibility justifies another abstraction is the part I am least confident about and am still developing.

### Other technical decisions

- **CQRS and MediatR.** Read queries and write commands express separate use cases. Both operate on one SQL Server database.
- **Repositories, Unit of Work, and EF Core.** Repositories own query and persistence details such as deterministic sorting and archive filtering. Write handlers save tracked changes through the Unit of Work. Purge claims use an immediate conditional database update to coordinate independent workers before external file deletion.
- **Results and exceptions.** Some handlers return `Result<T>` for expected outcomes, while preview and restore use nullable and Boolean responses. The controller explicitly maps several failure paths. The API has no central exception-to-ProblemDetails mapping for application and storage exceptions.
- **Storage abstraction.** Handlers work with streams and persisted storage identifiers. Upload writes the file first and attempts to delete it if metadata persistence fails. SQL Server and the filesystem have separate failure boundaries.
- **Cleanup timing.** One scheduled worker checks UTC timestamps in batches. Archive expiry remains meaningful across application restarts.

## Repository structure

```text
.
├── README.md
├── .gitignore
├── client/
│   ├── .env.example
│   ├── package.json
│   ├── package-lock.json
│   ├── vite.config.ts
│   └── src/
│       ├── features/documents/
│       └── lib/
└── server/
    ├── Directory.Build.props
    ├── DocumentManagement.slnx
    ├── src/
    │   ├── DocumentManagement.Api/
    │   │   ├── Controllers/
    │   │   ├── Properties/launchSettings.json
    │   │   └── appsettings.json
    │   ├── DocumentManagement.Application/
    │   ├── DocumentManagement.Domain/
    │   └── DocumentManagement.Infrastructure/
    │       ├── BackgroundServices/
    │       ├── Migrations/
    │       ├── Persistence/
    │       └── Storage/
    └── tests/
        ├── DocumentManagement.Api.Tests/
        ├── DocumentManagement.Application.Tests/
        ├── DocumentManagement.ArchitectureTests/
        ├── DocumentManagement.Domain.Tests/
        └── DocumentManagement.Infrastructure.Tests/
```

`client` contains the optional UI. The backend solution under `server` contains the API and the three backend layers. The five backend test projects separate unit, infrastructure, HTTP, and architecture coverage.

## Prerequisites

| Tool | Requirement |
| --- | --- |
| Git | Required to clone. [Git downloads](https://git-scm.com/downloads/) |
| .NET SDK | .NET 10 SDK for the backend and tests. [Download .NET 10](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) |
| SQL Server | A reachable instance, such as SQL Server Express on Windows. The migration identity needs database creation and schema permissions, or an administrator must provision the database. [SQL Server downloads](https://www.microsoft.com/en-us/sql-server/sql-server-downloads) |
| EF CLI | `dotnet-ef` 10.0.10 matches the EF Core packages. [EF CLI installation and reference](https://learn.microsoft.com/en-us/ef/core/cli/dotnet) |
| Node.js and npm | Required only for the client. Use Node 22.13 or newer within the 22.x line for the locked Vite, ESLint, jsdom, and Vitest toolchain. [Node.js downloads](https://nodejs.org/en/download) |
| Optional tools | Visual Studio with the ASP.NET and web development workload, SSMS for SQL Server, or Postman for HTTP requests. [Visual Studio](https://visualstudio.microsoft.com/downloads/) · [SSMS](https://learn.microsoft.com/en-us/ssms/install/install) · [Postman](https://www.postman.com/downloads/) |

From any directory, verify the tools you plan to use:

```powershell
git --version
dotnet --version
dotnet ef --version
node --version
npm --version
```

## Quick start

These commands use PowerShell and a local SQL Server Express instance. Adjust the connection string if your instance uses another name or login.

1. From a parent directory where you want the checkout, clone the repository and restore backend dependencies:

   ```powershell
   git clone https://github.com/r2raw/DocumentManagement_Marte_Arturo.git
   cd DocumentManagement_Marte_Arturo
   dotnet restore server/DocumentManagement.slnx
   ```

2. From the repository root, create `server/src/DocumentManagement.Api/appsettings.Development.json` with the [complete development configuration](#development-configuration). This sets both SQL Server and the local storage path. Install the EF CLI if `dotnet ef --version` fails:

   ```powershell
   dotnet tool install --global dotnet-ef --version 10.0.10
   ```

3. From the repository root, apply the existing migrations and start the API:

   ```powershell
   dotnet ef database update --project server/src/DocumentManagement.Infrastructure --startup-project server/src/DocumentManagement.Api --context DataContext -- --environment Development
   dotnet run --project server/src/DocumentManagement.Api --launch-profile http
   ```

4. For the UI, open a second terminal at the repository root and run:

   ```powershell
   cd client
   npm ci
   npm run dev
   ```

5. Open `http://localhost:5173`, or use the API directly at `http://localhost:5271`. Development exposes the OpenAPI JSON at `http://localhost:5271/openapi/v1.json`.

## Database setup

1. Install or start SQL Server. In Windows Services, `SQL Server (SQLEXPRESS)` corresponds to the local named instance `.\SQLEXPRESS`. A default local instance typically uses `localhost`. For a remote or TCP instance, obtain its server name and port from its administrator.
2. With Windows Authentication, connect as your Windows account in SSMS and use `Integrated Security=True`. For SQL Server Authentication, use a SQL login on an instance configured for mixed mode. Give the migration identity access to the target database and permission to apply schema changes.
3. If permitted, EF creates the specified database during `database update`. Otherwise, ask the database administrator to create the database and grant migration access before running the command.

### Development configuration

Create this file at `server/src/DocumentManagement.Api/appsettings.Development.json`. Git ignores this machine-specific file. This example uses Windows Authentication and a sample storage directory. Replace either value for your environment.

```json
{
  "ConnectionStrings": {
    "Default": "Server=.\\SQLEXPRESS;Database=DocumentManagement;Integrated Security=True;TrustServerCertificate=True"
  },
  "Storage": {
    "Local": {
      "RootPath": "C:/DocumentManagementStorage"
    }
  },
  "ArchivedDocumentCleanup": {
    "Enabled": false,
    "RetentionSeconds": 60,
    "CheckIntervalSeconds": 10,
    "BatchSize": 100
  }
}
```

A SQL Server Authentication connection string could use these placeholders:

```text
Server=localhost,1433;Database=DocumentManagement;User ID=<sql-login>;Password=<sql-password>;Encrypt=True;TrustServerCertificate=True
```

Use `TrustServerCertificate=True` only for a controlled local development instance with an untrusted certificate. Keep real connection strings private. ASP.NET Core also supports environment overrides such as `ConnectionStrings__Default` and `Storage__Local__RootPath`. Set overrides in the terminal that starts the API or EF CLI.

### Apply and verify migrations

From the repository root, run the commands below. If your Visual Studio Package Manager Console is already in `server`, use `src/DocumentManagement.Infrastructure` and `src/DocumentManagement.Api` for the two project paths.

```powershell
dotnet ef database update --project server/src/DocumentManagement.Infrastructure --startup-project server/src/DocumentManagement.Api --context DataContext -- --environment Development
dotnet ef migrations list --project server/src/DocumentManagement.Infrastructure --startup-project server/src/DocumentManagement.Api --context DataContext -- --environment Development
```

The checked-in migrations are `InitialCreate` and `AddArchivedDocumentPurgeLease`. Verify that neither is pending. In SSMS, the configured database should contain `dbo.documents` and `dbo.__EFMigrationsHistory`. The API expects the schema to be applied before it handles document requests.

## Local file storage

On upload, the API reads one file from multipart form data. The handler validates the declared media type, buffers and bounds the actual bytes, and resolves the display filename. The local adapter writes bytes under a generated GUID key in `N` format, with no original filename or extension in the storage path. SQL Server stores the final and original filenames, MIME type, size, timestamps, storage key, and provider.

Set `Storage:Local:RootPath` to an absolute directory outside the repository, such as `C:/DocumentManagementStorage` on Windows or `/home/your-user/document-management-storage` on Linux. The adapter creates the directory when resolved and uses `Path.GetFullPath`, which resolves relative paths against the API process working directory. The API account needs permission to create or access the directory and read, write, and delete files. Choose a writable path or create it with the appropriate permissions before starting the API.

Uploaded files live on the backend host. To move or back up the application, preserve SQL Server metadata and the storage directory together. If a local file goes missing, the inline preview returns 404. The attachment download path currently propagates the storage error. An inaccessible directory can cause storage operations to fail. The cleanup worker retains metadata when storage reports failure and treats an already absent file as removed.

The current cloud adapter reports unavailability. The configured wrapper can fall back to local for an upload when the primary reports that condition. Reads and deletion select the persisted provider. Local setup requires no cloud account or credentials. A future adapter could target Azure Blob Storage, Amazon S3, or Cloudflare R2 through the existing storage interface.

## Configuration reference

| Setting | Checked-in default or current value | Use |
| --- | --- | --- |
| `ConnectionStrings:Default` | Required, no checked-in value | SQL Server connection string for the API and EF CLI |
| `Storage:Local:RootPath` | Required, no checked-in value | Writable storage directory |
| `ArchivedDocumentCleanup:Enabled` | `false` | Start the cleanup loop when true |
| `ArchivedDocumentCleanup:RetentionSeconds` | `60` | Positive number of seconds from archiving to eligibility |
| `ArchivedDocumentCleanup:CheckIntervalSeconds` | `10` | Period in seconds, from 1 to 4,294,967 |
| `ArchivedDocumentCleanup:BatchSize` | `100` | Positive batch size per cycle |
| `Logging:LogLevel:Default` | `Information` | Default application log level |
| `Logging:LogLevel:Microsoft.AspNetCore` | `Warning` | ASP.NET Core log threshold |
| `AllowedHosts` | `*` | ASP.NET Core host filtering configuration |
| `VITE_API_BASE_URL` | `/api` | API base URL embedded in the client, including the `/api` prefix |
| `API_PROXY_TARGET` | `http://localhost:5271` | Development target for the Vite `/api` proxy |

The 10 MiB file limit and MIME allowlist are code constants. Direct cross-origin requests are allowed from `http://localhost:5173` by the hardcoded Development CORS policy in [Program.cs](server/src/DocumentManagement.Api/Program.cs). The default Vite proxy uses same-origin browser requests.

## Running the backend

From the repository root, after [configuring SQL Server and storage](#development-configuration) and [applying migrations](#apply-and-verify-migrations):

```powershell
dotnet restore server/DocumentManagement.slnx
dotnet build server/DocumentManagement.slnx -c Release
dotnet run --project server/src/DocumentManagement.Api --launch-profile http
```

In **Visual Studio**, open `server/DocumentManagement.slnx`, set `DocumentManagement.Api` as the startup project, select the `http` profile, and run it. The [launch profiles](server/src/DocumentManagement.Api/Properties/launchSettings.json) use Development and listen on `http://localhost:5271`. The `https` profile also listens on `https://localhost:7148` and requires a development certificate. On Windows, use `dotnet dev-certs https --trust` if a trusted development certificate is missing.

Development serves raw OpenAPI JSON at `/openapi/v1.json`. Use Postman, cURL, or the frontend to execute requests.

## Running the frontend

Keep the API running. In a separate terminal at the repository root:

```powershell
cd client
npm ci
npm run dev
```

Open the address printed by Vite, usually `http://localhost:5173`. For the default API port the client needs no environment file. To customize the proxy target, run `Copy-Item .env.example .env.local` from `client`, edit `API_PROXY_TARGET`, and restart Vite. Keep `VITE_API_BASE_URL=/api` for proxy mode. For direct requests, set it to an absolute base such as `http://localhost:5271/api` and use the allowed frontend origin.

- Use **Upload** to browse or drop a file, then select **Upload file**. The active list refreshes after a confirmed upload.
- Use **Documents** to search by filename, select a column header to sort, and choose 10, 50, or 100 rows per page.
- Use **View** to open an inline image, video, or audio preview when the browser supports the format. Use **Download** to save the attachment.
- Select **Delete** and confirm to move the file to **Archive**. Select **Restore** from the Archive page to return it to Documents. Permanent purge is handled by the worker.

From `client`, `npm run build` writes `dist`. A static host should serve the app for `/archive` and route `/api` to the ASP.NET Core API, or use a build-time API URL and a backend with matching CORS configuration. A deployment is outside the local assessment setup.

## API reference

The base address for the HTTP launch profile is `http://localhost:5271`. See [DocumentsController.cs](server/src/DocumentManagement.Api/Controllers/DocumentsController.cs) for the route definitions.

| Method and route | Input | Success | Other current behavior |
| --- | --- | --- | --- |
| `POST /api/documents` | Multipart form-data, File field named `file` | `201` with `{"id":"<guid>"}` | `400` for missing, empty, or invalid multipart input handled by MVC or the controller. Request limits can reject oversized uploads. Handler and storage exceptions have no dedicated HTTP mapping. |
| `GET /api/documents` | Optional list parameters below | `200` with active `items` and `totalCount` | `400` ProblemDetails when query model binding fails, such as a nonnumeric `take` |
| `GET /api/documents/archive` | Same list parameters | `200` with archived `items` and `totalCount` | Same model-binding behavior |
| `GET /api/documents/{id}` | GUID, optional byte range | `200` inline bytes or `206` for a satisfiable range | `404` for missing or archived documents, or a missing file. The framework handles unsatisfiable ranges with `416`. |
| `GET /api/documents/{id}/download` | GUID | `200` attachment bytes, stored MIME type and stored display filename | A missing row or physical file currently raises an exception instead of following a dedicated 404 mapping. This route looks up storage metadata by ID, including archived rows while their files exist. |
| `DELETE /api/documents/{id}` | GUID, no request body | `200` with `{"id":"<guid>"}` | `404` with `Document.NotFound` for missing or already archived documents |
| `POST /api/documents/{id}/restore` | GUID, no request body | `204` with an empty body | `404` for missing, active, or purge-claimed documents, including a lost restore race |
| `GET /openapi/v1.json` | Development environment | `200` OpenAPI JSON | Available through the Development launch profiles |

A non-GUID path segment does not match the document ID routes. There is no separate JSON detail endpoint. The list endpoints expose public metadata, and the single-document GET streams bytes inline.

### List parameters and response

| Parameter | Default | Behavior |
| --- | --- | --- |
| `search` | Unset | Trimmed substring match on `fileName`. String comparison follows SQL Server collation. |
| `take` | `10` | Maximum rows to return for the requested offset. The UI and validator use 10, 50, and 100. The API's MediatR validation behavior is currently unregistered, so these sizes are not enforced at the HTTP boundary. |
| `skip` | `0` | Row offset. Use nonnegative values. |
| `sortBy` | Unset | Case-insensitive field name. Supports `fileName`, `fileSize`, `createdAtUtc`, and `archivedAtUtc` on Archive. With no recognized field the active endpoint sorts by creation time descending and Archive sorts by archive time descending. ID breaks ties. |
| `sortDesc` | `false` | Direction for a recognized field. Set to `true` for descending. |

Example active response:

```json
{
  "items": [
    {
      "id": "d403fe20-41a7-4daa-a9e9-7568aed24b4b",
      "fileName": "sample.png",
      "fileSize": 2048,
      "mimeType": "image/png",
      "createdAtUtc": "2026-12-02T02:00:00+00:00",
      "archivedAtUtc": null
    }
  ],
  "totalCount": 1
}
```

`totalCount` counts all rows matching the archive filter and search before pagination. A page past the end has an empty `items` array while preserving the matching total. Archived rows expose their archive timestamp through `archivedAtUtc`.

## Postman walkthrough

1. Create and select a Postman environment with `baseUrl` set to `http://localhost:5271` and an empty `documentId`. Use the API terminal's listening address if it differs.
2. **Upload.** Send `POST {{baseUrl}}/api/documents`. Under **Body → form-data**, create `file`, change its type from **Text** to **File**, and select a supported file under 10 MiB. Let Postman generate the multipart boundary. A successful request returns `201`. Copy `id` into `documentId`.
3. **List.** Send `GET {{baseUrl}}/api/documents`. In **Params**, try `search=sample`, `take=10`, `skip=0`, `sortBy=fileName`, and `sortDesc=false`. Use `totalCount` to decide whether another page is available. Look up your row here to see its metadata.
4. **View.** Send `GET {{baseUrl}}/api/documents/{{documentId}}` to inspect the inline response. Check the media type in `Content-Type`.
5. **Download.** Send `GET {{baseUrl}}/api/documents/{{documentId}}/download`. Inspect `Content-Type` and the attachment filename in `Content-Disposition`. Save the response to a file and compare it with the original. For example, use `Get-FileHash` on both files in PowerShell.
6. **Archive and restore.** Send `DELETE {{baseUrl}}/api/documents/{{documentId}}` and check `GET {{baseUrl}}/api/documents/archive`. The active list no longer shows the document. Send `POST {{baseUrl}}/api/documents/{{documentId}}/restore` and check that the active row returns.
7. **Permanent deletion.** Use the isolated [cleanup demonstration](#safe-cleanup-demonstration). There is no permanent-delete HTTP endpoint.

| Negative check | Expected response or behavior |
| --- | --- |
| Preview an unused GUID | `404` |
| Upload with the `file` field missing, or with an empty file | `400` |
| Supply `take=abc` or a value beyond the integer range | `400` validation ProblemDetails |
| Upload with an unsupported declared MIME type | The handler rejects it. There is no dedicated 400 response mapping for this exception. |
| Upload a file over 10 MiB | The request or upload size checks reject it. Status and response shape depend on the layer that stops the request. |

## cURL examples

From a PowerShell directory containing a disposable `sample.png`, run:

```powershell
$baseUrl = 'http://localhost:5271'
$upload = curl.exe --fail-with-body -sS -F 'file=@sample.png;type=image/png' "$baseUrl/api/documents"
$documentId = ($upload | ConvertFrom-Json).id
curl.exe -sS "$baseUrl/api/documents?search=sample&take=10&skip=0&sortBy=fileName&sortDesc=false"
curl.exe -S --output inline.png "$baseUrl/api/documents/$documentId"
curl.exe -S --dump-header - --output downloaded.png "$baseUrl/api/documents/$documentId/download"
curl.exe -i -X DELETE "$baseUrl/api/documents/$documentId"
curl.exe -sS "$baseUrl/api/documents/archive?sortBy=archivedAtUtc&sortDesc=true"
curl.exe -i -X POST "$baseUrl/api/documents/$documentId/restore"
```

On shells where cURL is available as `curl`, use that executable name and adapt the PowerShell variable assignments.

## Archive lifecycle and cleanup

```mermaid
stateDiagram-v2
    [*] --> Active
    Active --> Archived: DELETE
    Archived --> Active: Restore before claim
    Archived --> PurgeClaimed: Retention elapsed and worker claims
    PurgeClaimed --> PurgeClaimed: Retry after failed or interrupted attempt
    PurgeClaimed --> Purged: File removed or absent, then row deleted
    Purged --> [*]
```

Archive sets `IsArchived` and records the transition in `UpdatedAtUtc`. Restoration makes the document active and updates the audit timestamp. Re-archiving sets a fresh retention boundary. Expiry is inclusive of the UTC cutoff. A document remains restorable after expiry until the worker claims it.

When enabled, the worker runs at startup and then periodically. It acquires a database-backed claim for each candidate, deletes files using the recorded provider, and commits database removal after storage succeeds or confirms absence. The claim blocks restoration and stale database commits. If an attempt fails or is interrupted, the row and storage key survive for retry after the five-minute lease expires. Already-absent files are handled idempotently. Scheduling depends on the API process running, so expiry is eligibility rather than an exact deletion time.

### Safe cleanup demonstration

**Permanent deletion is irreversible.** Use a separate database, an empty storage directory, and disposable uploads. Keep cleanup disabled on the primary development or assessment dataset.

1. In the development configuration, use a dedicated database such as `DocumentManagementCleanupDemo` and a separate local storage root. Apply the existing migrations to that database, then start the API with `ArchivedDocumentCleanup:Enabled` set to `true` and the 60-second retention and 10-second interval from the example.
2. Upload a disposable file. Use its response ID to look up the storage key in the demo database, then confirm that file exists in the demo storage root:

   ```sql
   SELECT Id, FileName, StorageKey, IsArchived, UpdatedAtUtc, PurgeLeaseUntilUtc
   FROM dbo.documents
   WHERE Id = 'REPLACE-WITH-UPLOAD-GUID';
   ```

3. Archive, then restore before expiry. Confirm the document returns to the active list and the physical file remains.
4. Archive it again. Wait for the new retention window and an eligible cleanup cycle. Check that the file is absent, the query returns no row, and the archive endpoint no longer lists the document.
5. Stop the demo API or reset cleanup to disabled before using your regular development settings.

## Validation and security

- The handler and local store enforce an actual-byte size limit of **10,485,760 bytes (10 MiB)**. Multipart request and body limits also apply. The handler strips directory components when deriving an original filename and the local store accepts generated GUID storage keys.
- Supported declared media types are `image/jpeg`, `image/png`, `image/gif`, `image/webp`, `image/bmp`, `image/tiff`, `image/svg+xml`, `image/heic`, `image/avif`, `video/mp4`, `video/webm`, `video/x-msvideo`, `video/quicktime`, `video/mpeg`, `video/x-matroska`, `video/x-ms-wmv`, `audio/mpeg`, `audio/wav`, `audio/aac`, `audio/ogg`, `audio/flac`, `audio/mp4`, and `audio/webm`. See [MimeType.cs](server/src/DocumentManagement.Domain/ValueObject/MimeType.cs).
- MIME validation checks the client-declared media type against that list. There is no binary signature verification or malware scanning. Inline previews send `nosniff` and a sandbox policy.
- EF Core queries apply the search and sort rules through LINQ. SQL Server unique indexes enforce final filename and provider/storage-key uniqueness. A concurrent duplicate can still fail at database commit and trigger upload compensation.
- MVC provides validation responses for model-binding failures. FluentValidation validators exist and are tested, while the MediatR validation behavior is unregistered. Application and storage exceptions lack a centralized ProblemDetails mapping.
- Document endpoints have no authentication or resource authorization. Those controls are outside this assessment's scope. Run the API locally or in a controlled evaluation environment.

## Automated testing

[Backend tests](server/tests) use xUnit. Application and API tests use NSubstitute for collaborators. The API tests exercise the request pipeline with `WebApplicationFactory` and substitute persistence and storage. Infrastructure tests use temporary filesystem directories, a controlled clock for the cleanup worker, and optional real SQL Server integration tests. Cloud routing tests use simulated providers.

From the repository root:

```powershell
dotnet test server/DocumentManagement.slnx -c Release
dotnet test server/tests/DocumentManagement.Domain.Tests -c Release
dotnet test server/tests/DocumentManagement.Application.Tests -c Release
dotnet test server/tests/DocumentManagement.Api.Tests -c Release
dotnet test server/tests/DocumentManagement.Infrastructure.Tests -c Release --filter FullyQualifiedName~ArchivedDocumentCleanupTests
dotnet test server/tests/DocumentManagement.Domain.Tests -c Release --collect 'XPlat Code Coverage'
```

Coverage collection is installed in the Domain, Application, and Architecture test projects. The collector writes coverage artifacts under the test results directory.

To include SQL Server integration tests, use a **test instance** with permission to create and drop databases. The fixture creates uniquely named disposable databases and does not use the application connection string. Example from the repository root:

```powershell
$env:DOCUMENT_PURGE_TEST_SQLSERVER = 'Server=.\SQLEXPRESS;Integrated Security=True;TrustServerCertificate=True'
dotnet test server/DocumentManagement.slnx -c Release
Remove-Item Env:DOCUMENT_PURGE_TEST_SQLSERVER
```

From `client`, run `npm test`, `npm run lint`, and `npm run build`. Frontend tests cover upload, list controls, previews, downloads, archive, and restore.

The verification run passed 151 backend tests with SQL Server enabled and 13 frontend tests. The Release backend build, frontend build, and frontend lint also passed.

## AI-assisted development disclosure

I built the core backend and based its structure on my personal Onion Architecture template and conventions from other personal projects. I used OpenAI Codex to assist with the React frontend, expand the automated test suite, and draft this README. I also used Codex for technical consultation, troubleshooting, and a validation fix.

I am still learning Onion Architecture, especially how to decide when an abstraction will help and when it adds more complexity than the project needs. That is the area of this implementation I feel least confident about.

## Assumptions and known limitations

- This setup targets local evaluation. Its storage directory belongs to the API host. Container or multi-instance deployment would need persistent storage accessible to each instance that serves or purges the corresponding files.
- Cleanup is disabled by default and runs only while the API is active. File operations and database commits are separate, so retries handle partial failures rather than relying on a shared transaction.
- The real cloud adapter, document access controls, binary file verification, and centralized error mapping are outside the current implementation. The list responses contain metadata and the document GET returns the file. The DELETE route archives a row. Permanent cleanup is asynchronous and opt-in.
- The repository documents local execution and provides no public deployment address.

## Future improvements

Implement a real cloud adapter using the existing storage contract. Add authentication and per-document authorization, strengthen file inspection, wire request validation into the API pipeline, standardize exception responses, and add operational monitoring for storage failures and cleanup retries.

## Assessment requirements mapping

This matrix maps the assessment areas described for this submission to the observed implementation.

| Area | Status | Evidence or scope |
| --- | --- | --- |
| REST API, C# and ASP.NET Core | Implemented | `DocumentManagement.Api` controller endpoints |
| Relational persistence and setup | Implemented | SQL Server, EF Core `DataContext`, checked-in migrations, setup above |
| Upload, listing, retrieval and download | Implemented | Multipart upload, public list metadata, inline document bytes, attachment download |
| Document deletion | Implemented as archive plus optional purge | DELETE archives immediately. The worker permanently removes expired archives. |
| Size limit, input validation and local storage | Implemented with gaps | File limits and storage safeguards apply. FluentValidation is available but unregistered in the HTTP request pipeline. |
| Filename collision protection | Implemented | Numbered suffixes and SQL Server unique index |
| Error handling | Partial | Several endpoints map expected errors. Some application and storage failures lack a specific HTTP response. |
| Automated testing | Implemented | Domain, Application, Infrastructure, HTTP, architecture, and frontend test suites |
| Documentation and AI disclosure | Documented | Local setup, walkthroughs, and AI-assisted development disclosure. |
| Optional enhancements | Implemented where described | React UI, pagination, search, restore, and the cleanup worker. Cloud deployment is outside the local setup. |

## Troubleshooting

| Symptom | Check |
| --- | --- |
| SDK error or missing `dotnet ef` | Run `dotnet --list-sdks` and install a .NET 10 SDK. Install `dotnet-ef` 10.0.10 if the tool is missing, then reopen the terminal if needed. |
| Restore or npm install fails | Run `dotnet restore` against `server/DocumentManagement.slnx`. Run `npm ci` from `client`, verify Node, and check connectivity to your configured registries. |
| EF cannot retrieve project metadata | Check the current directory. From the repository root use `server/src/...`. From `server` use `src/...`. |
| SQL Server connection refused or login failed | Confirm the service is running and the instance name or TCP port is correct. Connect using the same authentication in SSMS and verify the account's database permissions. |
| Missing connection string, database, or table | Check `appsettings.Development.json` under the API project and the environment passed to EF. Apply existing migrations to the same database used by the API. |
| Untrusted certificate | For local SQL Server development, review `TrustServerCertificate` in the example. For the API HTTPS profile, trust the ASP.NET Core development certificate or use the HTTP profile. |
| Port already in use or Vite command lock | Stop the earlier instance or reuse it. For an alternate API port, update `API_PROXY_TARGET` in `client/.env.local` and restart Vite. |
| Browser calls fail or show a CORS error | Verify the API is listening and the frontend uses `/api` with the Vite proxy. For direct browser calls, check the API base includes `/api` and the frontend origin is allowed. |
| Storage initialization or file access fails | Confirm the API account can create and write the configured directory and that the database's storage key identifies a file under that root. |
| Archive stays visible after expiry | Check that cleanup is enabled for the running instance, migrations are applied, the retention interval has elapsed, and the worker logs show no storage failure. Check the claim before attempting restore. |
| Six backend tests are skipped | Set `DOCUMENT_PURGE_TEST_SQLSERVER` to a test instance with create/drop permission and rerun the suite. |
