using DocumentManagement.Application.Abstractions.Persistence;
using DocumentManagement.Application.Abstractions.Storage;
using DocumentManagement.Infrastructure.Persistence;
using DocumentManagement.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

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

            services.AddScoped<IFileStorageService, LocalFileStorageService>();
            services.AddScoped<CloudFileStorageService>();

            services.AddScoped<IFileStorageService>(provider =>
                provider.GetRequiredService<LocalFileStorageService>());
            return services;
        }
    }
}
