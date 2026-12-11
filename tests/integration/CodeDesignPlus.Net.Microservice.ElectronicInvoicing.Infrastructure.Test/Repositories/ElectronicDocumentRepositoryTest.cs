using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Numbering;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain.Enums;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain.ValueObjects;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Tests.Shared;
using NodaTime;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Infrastructure.Test.Repositories;

/// <summary>
/// The repositories against a real Mongo: one document per id however many requests create it at once, every
/// field read back as it was written, and no number nor unit of quota lost when two writers race.
/// </summary>
[Collection(MongoContainerFixture.Collection)]
public class ElectronicDocumentRepositoryTest
{
    private readonly IServiceProvider provider;

    private readonly IElectronicDocumentRepository documents;

    public ElectronicDocumentRepositoryTest(MongoContainerFixture fixture)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mongo:Enable"] = "true",
                ["Mongo:ConnectionString"] = fixture.ConnectionString,
                ["Mongo:Database"] = $"db-ms-electronicinvoicing-{Guid.NewGuid():N}",
                ["Mongo:RegisterHealthCheck"] = "false",
            })
            .Build();

        var services = new ServiceCollection();

        services.AddLogging();
        services.AddMongo<Startup>(configuration);

        provider = services.BuildServiceProvider();
        documents = provider.GetRequiredService<IElectronicDocumentRepository>();
    }

    private static ElectronicDocumentAggregate Sent(Instant at, Guid? tenant = null)
    {
        var document = TestData.Document(tenant: tenant);

        document.AssignNumber(new DocumentNumber("SETP", 1), Guid.NewGuid());
        document.Claim(TestData.Now, TestData.Now + Duration.FromMinutes(3));
        document.MarkSent("provider-1", "Procesando", null, false, at, at + Duration.FromMinutes(1));

        return document;
    }

    [Fact]
    public async Task CreateIfAbsentAsync_TwoRequestsWithTheSameId_SavesASingleDocument()
    {
        // Arrange
        var id = Guid.NewGuid();

        Task<bool> Create() => documents.CreateIfAbsentAsync(TestData.Document(id), CancellationToken.None);

        // Act
        var results = await Task.WhenAll(Create(), Create());

        // Assert
        Assert.Single(results, written => written);
    }

    [Fact]
    public async Task FindAsync_SavedDocument_ReadsBackItsContentAndHash()
    {
        // Arrange
        var document = TestData.Document(content: TestData.InvoiceContent() with { Prepayments = [new Prepayment("credit-1", 100_000, new LocalDate(2026, 11, 1))], Totals = TestData.Totals() with { PrepaymentAmount = 100_000, PayableAmount = 2_280_000 } });

        await documents.CreateIfAbsentAsync(document, CancellationToken.None);

        // Act
        var stored = await documents.FindAsync<ElectronicDocumentAggregate>(document.Id, TestData.Tenant, CancellationToken.None);

        // Assert
        Assert.Equal((document.ContentHash, ElectronicDocumentAggregate.ContentHashOf(stored.Type, stored.Reference, stored.PrecededBy, stored.Content), 2m, new LocalDate(2026, 11, 1)), (stored.ContentHash, stored.ContentHash, stored.Content.Lines[0].Quantity, stored.Content.Prepayments[0].ReceivedOn));
    }

    [Fact]
    public async Task FindDueAsync_DraftsAndSentDue_ReturnsThemButNotTheStalledNorTheFuture()
    {
        // Arrange
        var due = TestData.Document(tenant: Guid.NewGuid());
        var stalled = TestData.Document(tenant: Guid.NewGuid());
        var future = Sent(TestData.Now + Duration.FromDays(3650));

        stalled.Stall(TestData.Now);

        foreach (var document in new[] { due, stalled, future })
        {
            await documents.CreateIfAbsentAsync(document, CancellationToken.None);
        }

        // Act
        var found = await documents.FindDueAsync(TestData.Now + Duration.FromMinutes(1), 1000, CancellationToken.None);

        // Assert
        Assert.Equal((true, false, false), (found.Any(x => x.Id == due.Id), found.Any(x => x.Id == stalled.Id), found.Any(x => x.Id == future.Id)));
    }

    [Fact]
    public async Task FindDueAsync_ValidatedWithoutAnyOfTheirFiles_ReturnsThoseStillAskingForTheirFiles()
    {
        // Arrange
        ElectronicDocumentAggregate Validated(DocumentFiles? files)
        {
            var document = Sent(TestData.Now, Guid.NewGuid());

            document.Validate("provider-1", "cufe-1", null, null, "Aprobada", files, TestData.Now);

            return document;
        }

        static CodeDesignPlus.Net.ValueObjects.FileServer.File FileOf(string name, string extension, string contentType) => CodeDesignPlus.Net.ValueObjects.FileServer.File.Create(Guid.NewGuid(), "electronic-documents", name, extension, contentType, 3);

        var xml = FileOf("SETP1.xml", ".xml", "application/xml");
        var attached = FileOf("SETP1-attached.xml", ".xml", "application/xml");
        var pdf = FileOf("SETP1.pdf", ".pdf", "application/pdf");
        var withoutFiles = Validated(null);
        var withoutPdf = Validated(new DocumentFiles(xml, attached, null));
        var withoutAttached = Validated(new DocumentFiles(xml, null, pdf));
        var withoutXml = Validated(new DocumentFiles(null, attached, pdf));
        var complete = Validated(new DocumentFiles(xml, attached, pdf));
        var stalled = Validated(null);
        var later = Validated(null);

        stalled.RecordMissingFiles(null, TestData.Now, TestData.Now, 1);
        later.RecordMissingFiles(null, TestData.Now, TestData.Now + Duration.FromDays(3650), 5);

        foreach (var document in new[] { withoutFiles, withoutPdf, withoutAttached, withoutXml, complete, stalled, later })
        {
            await documents.CreateIfAbsentAsync(document, CancellationToken.None);
        }

        // Act
        var found = await documents.FindDueAsync(TestData.Now + Duration.FromMinutes(1), 1000, CancellationToken.None);

        // Assert
        bool Due(ElectronicDocumentAggregate document) => found.Any(x => x.Id == document.Id);

        Assert.Equal((true, true, true, true, false, false, false), (Due(withoutFiles), Due(withoutPdf), Due(withoutAttached), Due(withoutXml), Due(complete), Due(stalled), Due(later)));
    }

    [Fact]
    public async Task CountValidatedBetweenAsync_DocumentsOfTheIssuersOfThePlan_CountsThoseValidatedInThePeriod()
    {
        // Arrange: the provider bills the validated ones; a rejected or a waiting one does not count.
        var from = Instant.FromUtc(2030, 1, 1, 0, 0);
        var tenant = Guid.NewGuid();

        ElectronicDocumentAggregate ValidatedAt(Instant at, Guid owner)
        {
            var document = Sent(at, owner);

            document.Validate("provider-1", "cufe-1", null, null, "Aprobada", null, at);

            return document;
        }

        var rejected = Sent(from + Duration.FromDays(4), tenant);

        rejected.Reject(RejectionOrigin.Provider, ["Rechazado"], "provider-2", "Rechazada", from + Duration.FromDays(4));

        await documents.CreateIfAbsentAsync(ValidatedAt(from + Duration.FromDays(1), tenant), CancellationToken.None);
        await documents.CreateIfAbsentAsync(ValidatedAt(from + Duration.FromDays(2), tenant), CancellationToken.None);
        await documents.CreateIfAbsentAsync(ValidatedAt(from - Duration.FromDays(1), tenant), CancellationToken.None);
        await documents.CreateIfAbsentAsync(ValidatedAt(from + Duration.FromDays(3), Guid.NewGuid()), CancellationToken.None);
        await documents.CreateIfAbsentAsync(Sent(from + Duration.FromDays(3), tenant), CancellationToken.None);
        await documents.CreateIfAbsentAsync(rejected, CancellationToken.None);

        // Act
        var count = await documents.CountValidatedBetweenAsync(from, from + Duration.FromDays(30), [IssuerAggregate.IdFor(tenant)], CancellationToken.None);

        // Assert
        Assert.Equal(2, count);
    }

    [Fact]
    public async Task FindIdsByProviderAsync_IssuersOfTwoProvidersAndEnvironments_FindsOnlyThoseOfTheProviderInTheEnvironment()
    {
        // Arrange
        var issuers = provider.GetRequiredService<IIssuerRepository>();
        var simulated = TestData.EnabledIssuer("Simulated", Guid.NewGuid());
        var inProduction = TestData.EnabledIssuer("Alanube", Guid.NewGuid());
        var inTests = TestData.EnabledIssuer("Alanube", Guid.NewGuid());

        simulated.Enable(IssuerEnvironment.Production, false, TestData.User);
        inProduction.Enable(IssuerEnvironment.Production, false, TestData.User);

        foreach (var issuer in new[] { simulated, inProduction, inTests })
        {
            await issuers.CreateIfAbsentAsync(issuer, CancellationToken.None);
        }

        // Act
        var ids = await issuers.FindIdsByProviderAsync("Alanube", IssuerEnvironment.Production, CancellationToken.None);

        // Assert
        Assert.Equal([inProduction.Id], ids);
    }

    [Fact]
    public async Task FindAsync_CorrectedDocument_ReadsItsRevisionBack()
    {
        // Arrange
        var document = Sent(TestData.Now);

        document.Reject(RejectionOrigin.Dian, ["rule"], "provider-1", "SENT/REJECTED", TestData.Now);
        document.Correct(TestData.InvoiceContent(), TestData.Now, TestData.User);

        await documents.CreateIfAbsentAsync(document, CancellationToken.None);

        // Act
        var read = await documents.FindAsync<ElectronicDocumentAggregate>(document.Id, CancellationToken.None);

        // Assert
        Assert.Equal(1, read!.Revision);
    }

    [Fact]
    public async Task FindWaitingOnAsync_DraftThatWaits_IsFound()
    {
        // Arrange
        var preceding = Guid.NewGuid();
        var follower = TestData.Document(precededBy: preceding);

        await documents.CreateIfAbsentAsync(follower, CancellationToken.None);

        // Act
        var found = await documents.FindWaitingOnAsync(preceding, CancellationToken.None);

        // Assert
        Assert.Equal(follower.Id, Assert.Single(found).Id);
    }

    [Fact]
    public async Task FindByProviderDocumentIdAsync_SentDocument_IsFound()
    {
        // Arrange
        var document = Sent(TestData.Now);

        await documents.CreateIfAbsentAsync(document, CancellationToken.None);

        // Act
        var found = await documents.FindByProviderDocumentIdAsync("provider-1", CancellationToken.None);

        // Assert
        Assert.Equal(document.Id, found!.Id);
    }

    [Fact]
    public async Task ReserveAsync_TwoDocumentsAtOnce_NeverGetTheSameNumber()
    {
        // Arrange
        var ranges = provider.GetRequiredService<INumberingRangeRepository>();
        var issuer = TestData.EnabledIssuer(tenant: Guid.NewGuid());
        var range = TestData.Range(issuer, from: 1, to: 1000);
        var numbering = new NumberingService(ranges);
        var today = new LocalDate(2026, 11, 4);

        await ranges.CreateIfAbsentAsync(range, CancellationToken.None);

        // Act
        var numbers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => numbering.ReserveAsync(range.Id, today, CancellationToken.None)));

        // Assert
        Assert.Equal(8, numbers.Select(x => x.Consecutive).Distinct().Count());
    }

    [Fact]
    public async Task FindAllAsync_InactiveRange_IsListedButNotUsedToNumber()
    {
        // Arrange
        var ranges = provider.GetRequiredService<INumberingRangeRepository>();
        var issuer = TestData.EnabledIssuer(tenant: Guid.NewGuid());
        var range = TestData.Range(issuer, from: 1, to: 1000);

        range.Deactivate(TestData.User);
        await ranges.CreateIfAbsentAsync(range, CancellationToken.None);

        // Act
        var listed = await ranges.FindAllAsync(issuer.Tenant, null, CancellationToken.None);
        var numbering = await ranges.FindByTypeAsync(issuer.Tenant, ElectronicDocumentType.Invoice, CancellationToken.None);

        // Assert
        Assert.Equal((range.Id, false, 0), (listed.Single().Id, listed.Single().IsActive, numbering.Count));
    }

    [Fact]
    public async Task FindAllAsync_DeletedRange_IsNeitherListedNorUsedToNumber()
    {
        // Arrange
        var ranges = provider.GetRequiredService<INumberingRangeRepository>();
        var issuer = TestData.EnabledIssuer(tenant: Guid.NewGuid());
        var kept = TestData.Range(issuer, from: 1, to: 1000);
        var deleted = NumberingRangeAggregate.Create(issuer.Tenant, issuer.Id, TestData.Resolution(prefix: "POSB", from: 1, to: 1000), NumberingSource.Platform, TestData.User);

        deleted.IsDeleted = true;
        await ranges.CreateIfAbsentAsync(kept, CancellationToken.None);
        await ranges.CreateIfAbsentAsync(deleted, CancellationToken.None);

        // Act
        var listed = await ranges.FindAllAsync(issuer.Tenant, null, CancellationToken.None);
        var numbering = await ranges.FindByTypeAsync(issuer.Tenant, ElectronicDocumentType.Invoice, CancellationToken.None);

        // Assert
        Assert.Equal((kept.Id, kept.Id), (listed.Single().Id, numbering.Single().Id));
    }

    [Fact]
    public async Task UpdateWithRetryAsync_TwoReservationsOfQuotaAtOnce_CountsBoth()
    {
        // Arrange
        var quotas = provider.GetRequiredService<IDocumentQuotaRepository>();
        var tenant = Guid.NewGuid();
        var quota = DocumentQuotaAggregate.CreateEmpty(tenant, TestData.SystemUser);

        quota.ApplyAllowance(100, TestData.Now + Duration.FromDays(300), TestData.Now, TestData.Now, TestData.SystemUser);
        await quotas.CreateAsync(quota, CancellationToken.None);

        Task Reserve() => quotas.UpdateWithRetryAsync(
            () => quotas.FindAsync<DocumentQuotaAggregate>(quota.Id, CancellationToken.None),
            fresh =>
            {
                fresh.Reserve(TestData.Now, true, [], TestData.SystemUser);

                return true;
            },
            CancellationToken.None);

        // Act
        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Reserve()));

        // Assert
        Assert.Equal(6, (await quotas.FindAsync<DocumentQuotaAggregate>(quota.Id, CancellationToken.None)).Used);
    }

    [Fact]
    public async Task FindAsync_SavedIssuer_ReadsBackItsMandateAndAddress()
    {
        // Arrange
        var issuers = provider.GetRequiredService<IIssuerRepository>();
        var issuer = TestData.EnabledIssuer(tenant: Guid.NewGuid());

        await issuers.CreateIfAbsentAsync(issuer, CancellationToken.None);

        // Act
        var stored = await issuers.FindAsync<IssuerAggregate>(issuer.Id, CancellationToken.None);

        // Assert
        Assert.Equal(("1.0", "11001", IssuerStatus.Enabled, true), (stored.Mandate!.Version, stored.Address.CityCode, stored.Status, stored.CanIssue));
    }
}
