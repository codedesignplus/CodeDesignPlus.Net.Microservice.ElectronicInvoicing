using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Infrastructure.Repositories;
using CodeDesignPlus.Net.Mongo.Extensions;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Infrastructure.Test;

/// <summary>
/// The queries of the numbering ranges never see a deleted range: the screen lists the inactive ones, which can be
/// activated again, but not a deleted one, and a deleted range never numbers. The real filter is rendered to BSON.
/// </summary>
public class NumberingRangeFiltersTest
{
    private static readonly Guid Tenant = Guid.Parse("cc000000-0000-4000-8000-000000000800");

    static NumberingRangeFiltersTest() => MongoSerializerRegistration.RegisterSerializers();

    private static RenderArgs<NumberingRangeAggregate> Args() => new(BsonSerializer.SerializerRegistry.GetSerializer<NumberingRangeAggregate>(), BsonSerializer.SerializerRegistry);

    [Fact]
    public void ListedFilter_AnyType_ListsActiveAndInactiveButNotDeleted()
    {
        // Act
        var rendered = NumberingRangeRepository.ListedFilter(Tenant, null).Render(Args());

        // Assert
        Assert.Equal(new BsonDocument { { "Tenant", new BsonBinaryData(Tenant, GuidRepresentation.Standard) }, { "IsDeleted", false } }, rendered);
    }

    [Fact]
    public void ListedFilter_OneType_ExcludesDeleted()
    {
        // Act
        var rendered = NumberingRangeRepository.ListedFilter(Tenant, ElectronicDocumentType.Invoice).Render(Args());

        // Assert
        Assert.Equal((BsonBoolean.False, false), (rendered["IsDeleted"], rendered.Contains("IsActive")));
    }

    [Fact]
    public void NumberingFilter_Type_TakesOnlyActiveRangesThatAreNotDeleted()
    {
        // Act
        var rendered = NumberingRangeRepository.NumberingFilter(Tenant, ElectronicDocumentType.Invoice).Render(Args());

        // Assert
        Assert.Equal((BsonBoolean.True, BsonBoolean.False), (rendered["IsActive"], rendered["IsDeleted"]));
    }
}
