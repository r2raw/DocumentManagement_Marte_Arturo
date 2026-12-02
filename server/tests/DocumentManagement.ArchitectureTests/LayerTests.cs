using NetArchTest.Rules;
public class LayerTests
{
    [Fact]
    public void Domain_has_no_outward_dependencies() =>
        Assert.True(Types.InAssembly(typeof(DocumentManagement.Domain.AssemblyMarker).Assembly)
            .ShouldNot().HaveDependencyOnAny("DocumentManagement.Application", "DocumentManagement.Infrastructure", "DocumentManagement.Api",
                                             "Microsoft.EntityFrameworkCore")
            .GetResult().IsSuccessful);

    [Fact]
    public void Application_does_not_depend_on_Infrastructure() =>
        Assert.True(Types.InAssembly(typeof(DocumentManagement.Application.AssemblyMarker).Assembly)
            .ShouldNot().HaveDependencyOnAny("DocumentManagement.Infrastructure", "DocumentManagement.Api")
            .GetResult().IsSuccessful);

    [Fact]
    public void Infrastructure_does_not_depend_on_Api() =>
        Assert.True(Types.InAssembly(typeof(DocumentManagement.Infrastructure.Persistence.DataContext).Assembly)
            .ShouldNot().HaveDependencyOn("DocumentManagement.Api")
            .GetResult().IsSuccessful);
}
