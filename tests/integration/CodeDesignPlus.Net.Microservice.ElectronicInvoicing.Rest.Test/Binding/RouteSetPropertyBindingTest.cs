using System.Reflection;
using CodeDesignPlus.Net.Core.Abstractions;
using CodeDesignPlus.Net.PubSub.Abstractions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Rest.Test.Binding;

/// <summary>
/// A property of a body that the body cannot carry (<c>[JsonIgnore]</c>) is set by the endpoint from its route. If ASP.NET
/// treats it as required (a non-nullable reference), it refuses every request with 400 before the endpoint can set it:
/// the unit tests of the controllers call the method directly and never see it (pendings/785, edit of the provider plan).
/// </summary>
public class RouteSetPropertyBindingTest : ServerBase<Program>, IClassFixture<Server<Program>>
{
    public RouteSetPropertyBindingTest(Server<Program> server) : base(server)
    {
        server.InMemoryCollection = x =>
        {
            x.Add("Vault:Enable", "false");
            x.Add("Vault:Address", "http://localhost:8200");
            x.Add("Vault:Token", "root");
            x.Add("Solution", "CodeDesignPlus");
            x.Add("AppName", "my-test");
            x.Add("RabbitMQ:UserName", "guest");
            x.Add("RabbitMQ:Password", "guest");
            x.Add("ServiceBus:Enable", "false");
            x.Add("Security:ValidAudiences:0", Guid.NewGuid().ToString());
            x.Add("Security:ValidIssuer", "https://login.microsoftonline.com/00000000-0000-0000-0000-000000000000/v2.0");
        };
        server.ConfigureServices = services => services.AddSingleton<IPubSub, NoBus>();
    }

    private sealed class NoBus : IPubSub
    {
        public Task PublishAsync(IDomainEvent @event, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task PublishAsync(IReadOnlyList<IDomainEvent> @event, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    [Fact]
    public void BodyProperties_TheBodyCannotCarry_AreNotRequiredByModelValidation()
    {
        // Arrange
        var metadata = this.Services.GetRequiredService<IModelMetadataProvider>();
        var bodies = typeof(Program).Assembly.GetTypes()
            .Where(type => typeof(ControllerBase).IsAssignableFrom(type) && !type.IsAbstract)
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
            .SelectMany(method => method.GetParameters())
            .Where(parameter => parameter.GetCustomAttribute<FromBodyAttribute>() is not null)
            .Select(parameter => parameter.ParameterType)
            .Distinct()
            .ToList();

        // Act
        var required = bodies
            .SelectMany(body => body.GetProperties()
                .Where(property => property.GetCustomAttribute<Newtonsoft.Json.JsonIgnoreAttribute>() is not null)
                // A value type always has a value, so its implicit [Required] never fails; a missing reference does.
                .Where(property => !property.PropertyType.IsValueType)
                .Where(property => metadata.GetMetadataForProperty(body, property.Name).IsRequired)
                .Select(property => $"{body.Name}.{property.Name}"))
            .ToList();

        // Assert
        Assert.NotEmpty(bodies);
        Assert.True(required.Count == 0, $"Required although the body cannot carry them: {string.Join(", ", required)}");
    }
}
