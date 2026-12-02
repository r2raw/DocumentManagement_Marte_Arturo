using DocumentManagement.Application.Abstractions.Persistence;
using DocumentManagement.Application.Abstractions.Storage;
using DocumentManagement.Infrastructure.BackgroundServices;
using DocumentManagement.Infrastructure.Options;
using DocumentManagement.Infrastructure.Persistence;
using DocumentManagement.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace DocumentManagement.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
        {
            var connectionString = configuration.GetConnectionString("Default")
                ?? throw new InvalidOperationException("Connection string 'Default' not found.");

            services.AddDbContext<DataContext>(options => options.UseSqlServer(connectionString));

            services.AddScoped<IUnitOfWork, UnitOfWork>();
            services.AddScoped(typeof(IRepository<,>), typeof(Repository<,>));

            services.AddScoped<IDocumentRepository, DocumentRepository>();

            //FILE STORAGE
            services.AddOptions<LocalStorageOptions>().Bind(configuration.GetSection(LocalStorageOptions.SectionName))
                .Validate(
                options => !string.IsNullOrWhiteSpace(options.RootPath),"Local storage path is required.").ValidateOnStart();

            services.AddScoped<LocalFileStorageService>();

            services.AddScoped<CloudFileStorageService>();

            services.AddScoped<IFileStorageService>(provider =>
                new FallbackFileStorageService(
                    provider.GetRequiredService<CloudFileStorageService>(),
                    provider.GetRequiredService<LocalFileStorageService>(),
                    provider.GetRequiredService<ILogger<FallbackFileStorageService>>()));

            services.TryAddSingleton(TimeProvider.System);
            services.AddOptions<ArchivedDocumentCleanupOptions>()
                .Bind(configuration.GetSection(ArchivedDocumentCleanupOptions.SectionName))
                .Validate(o => o.RetentionSeconds > 0, "ArchivedDocumentCleanup retention must be positive.")
                .Validate(o => o.CheckIntervalSeconds is > 0 and <= 4_294_967,
                    "ArchivedDocumentCleanup check interval must be between 1 and 4294967 seconds.")
                .Validate(o => o.BatchSize > 0, "ArchivedDocumentCleanup batch size must be positive.")
                .ValidateOnStart();
            services.AddHostedService<ArchivedDocumentCleanupService>();
            return services;
        }
    }
}
