using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Documents;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Issuers;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Common.Numbering;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.ElectronicDocument.Commands.ProcessElectronicDocument;
using CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Test.Helpers;
using StoredFile = CodeDesignPlus.Net.ValueObjects.FileServer.File;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Application.Test.ElectronicDocument;

public class ProcessElectronicDocumentCommandHandlerTest
{
    private static readonly DocumentNumber Number = new("SETP", 990000000);

    private readonly Mock<IElectronicDocumentRepository> repository = new();
    private readonly Mock<IIssuerRepository> issuers = new();
    private readonly Mock<IElectronicInvoiceProviderFactory> factory = new();
    private readonly Mock<IElectronicInvoiceProvider> provider = new();
    private readonly Mock<INumberingService> numbering = new();
    private readonly Mock<IDocumentFileStore> files = new();
    private readonly Mock<IPubSub> pubsub = new();
    private readonly RecordingAvailability availability = new();
    private readonly IssuerAggregate issuer = TestData.EnabledIssuer();
    private readonly ElectronicDocumentAggregate document;
    private readonly ElectronicInvoicingOptions settings = Fakes.Options();
    private readonly ProcessElectronicDocumentCommandHandler handler;

    public ProcessElectronicDocumentCommandHandlerTest()
    {
        document = TestData.Document();
        document.AssignNumber(Number, Guid.NewGuid());

        repository.Setup(x => x.FindAsync<ElectronicDocumentAggregate>(document.Id, It.IsAny<CancellationToken>())).ReturnsAsync(document);
        repository.EmulateOptimisticUpdate<IElectronicDocumentRepository, ElectronicDocumentAggregate>();
        issuers.Setup(x => x.FindAsync<IssuerAggregate>(issuer.Id, It.IsAny<CancellationToken>())).ReturnsAsync(issuer);
        issuers.EmulateOptimisticUpdate<IIssuerRepository, IssuerAggregate>();
        provider.Setup(x => x.Capabilities).Returns(Fakes.Capabilities());
        factory.Setup(x => x.Find("Simulated")).Returns(provider.Object);
        files.Setup(x => x.StoreAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<ProviderFiles>(), It.IsAny<CancellationToken>())).ReturnsAsync(new DocumentFiles(null, null, null));
        provider.Setup(x => x.GetFilesAsync(It.IsAny<ProviderIssuer>(), It.IsAny<ProviderDocumentLookup>(), It.IsAny<CancellationToken>())).ReturnsAsync(ProviderFiles.None);

        handler = new ProcessElectronicDocumentCommandHandler(repository.Object, issuers.Object, factory.Object, numbering.Object, files.Object, pubsub.Object, availability, Fakes.Clock(), Fakes.Options(settings), NullLogger<ProcessElectronicDocumentCommandHandler>.Instance);
    }

    private void Answers(ProviderDocumentStatus status, string? cufe = null, IReadOnlyList<string>? reasons = null)
    {
        var state = new ProviderDocumentState(status, "provider-1", cufe, Number, new LocalDate(2026, 11, 4), reasons ?? [], RejectionOrigin.Dian, status.ToString());

        provider.Setup(x => x.SubmitAsync(It.IsAny<ProviderIssuer>(), It.IsAny<ProviderDocument>(), It.IsAny<CancellationToken>())).ReturnsAsync(new ProviderSubmission("provider-1", state));
        provider.Setup(x => x.GetStateAsync(It.IsAny<ProviderIssuer>(), It.IsAny<ProviderDocumentLookup>(), It.IsAny<CancellationToken>())).ReturnsAsync(state);
    }

    private ValueTask<ProcessOutcome> Run() => handler.Handle(new ProcessElectronicDocumentCommand(document.Id), CancellationToken.None);

    [Fact]
    public async Task Handle_ProviderAccepts_ValidatesAndAnnouncesIt()
    {
        // Arrange
        Answers(ProviderDocumentStatus.Accepted, "cufe-1");

        // Act
        var outcome = await Run();

        // Assert
        Assert.Equal((ProcessOutcome.Validated, ElectronicDocumentStatus.Validated, 1), (outcome, document.Status, pubsub.Published().OfType<ElectronicDocumentValidatedDomainEvent>().Count()));
    }

    [Fact]
    public async Task Handle_ProviderAccepts_StoresTheFilesOfTheDocument()
    {
        // Arrange
        Answers(ProviderDocumentStatus.Accepted, "cufe-1");

        // Act
        await Run();

        // Assert
        files.Verify(x => x.StoreAsync(TestData.Tenant, document.Id, It.IsAny<ProviderFiles>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_FilesCannotBeStored_ValidatesAnyway()
    {
        // Arrange
        Answers(ProviderDocumentStatus.Accepted, "cufe-1");
        files.Setup(x => x.StoreAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<ProviderFiles>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("filestorage down"));

        // Act
        var outcome = await Run();

        // Assert
        Assert.Equal(ProcessOutcome.Validated, outcome);
    }

    [Fact]
    public async Task Handle_FilesCannotBeStored_AsksForThemAgainWithTheBackoff()
    {
        // Arrange
        Answers(ProviderDocumentStatus.Accepted, "cufe-1");
        files.Setup(x => x.StoreAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<ProviderFiles>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("filestorage down"));

        // Act
        await Run();

        // Assert
        Assert.Equal((true, 1, (Instant?)(TestData.Now + Duration.FromMinutes(1))), (document.FilesPending, document.FilesAttempts, document.NextCheckAt));
    }

    [Fact]
    public async Task Handle_ValidatedWithoutFiles_AsksTheProviderAgainAndKeepsThem()
    {
        // Arrange
        ValidateWithoutFiles();

        var xml = Xml();

        Stores(new DocumentFiles(xml, Attached(), Pdf()));

        // Act
        var outcome = await Run();

        // Assert
        provider.Verify(x => x.GetFilesAsync(It.IsAny<ProviderIssuer>(), It.Is<ProviderDocumentLookup>(l => l.ProviderDocumentId == "provider-1"), It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal((ProcessOutcome.FilesKept, xml, false), (outcome, document.Files!.Xml, document.FilesPending));
    }

    [Fact]
    public async Task Handle_ValidatedFilesStillMissing_WaitsItsBackoffWithoutTouchingTheValidation()
    {
        // Arrange
        ValidateWithoutFiles();

        // Act
        var outcome = await Run();

        // Assert
        Assert.Equal((ProcessOutcome.Waiting, ElectronicDocumentStatus.Validated, 1, (Instant?)(TestData.Now + Duration.FromMinutes(1))), (outcome, document.Status, document.FilesAttempts, document.NextCheckAt));
    }

    [Fact]
    public async Task Handle_ValidatedFilesOutOfAttempts_StallsAndAnnouncesIt()
    {
        // Arrange
        ValidateWithoutFiles();

        for (var i = 1; i < settings.StatusCheck.MaxAttempts; i++)
        {
            document.RecordMissingFiles(null, TestData.Now, TestData.Now, settings.StatusCheck.MaxAttempts);
        }

        // Act
        var outcome = await Run();

        // Assert
        Assert.Equal((ProcessOutcome.Stalled, (Instant?)TestData.Now, 1), (outcome, document.FilesStalledAt, pubsub.Published().OfType<ElectronicDocumentFilesStalledDomainEvent>().Count()));
    }

    [Fact]
    public async Task Handle_ProviderAcceptsWithTheThreeFiles_KeepsThemWithoutAskingAgain()
    {
        // Arrange
        Answers(ProviderDocumentStatus.Accepted, "cufe-1");
        Stores(new DocumentFiles(Xml(), Attached(), Pdf()));

        // Act
        await Run();

        // Assert
        Assert.Equal((false, 0, (Instant?)null), (document.MissingFiles, document.FilesAttempts, document.NextCheckAt));
    }

    [Fact]
    public async Task Handle_ProviderAcceptsWithoutThePdf_AsksForTheFilesAgain()
    {
        // Arrange
        Answers(ProviderDocumentStatus.Accepted, "cufe-1");
        Stores(new DocumentFiles(Xml(), Attached(), null));

        // Act
        await Run();

        // Assert
        Assert.Equal((true, 1, (Instant?)(TestData.Now + Duration.FromMinutes(1))), (document.FilesPending, document.FilesAttempts, document.NextCheckAt));
    }

    [Fact]
    public async Task Handle_ValidatedFilesArriveWithoutThePdf_WaitsAndAnnouncesNoFiles()
    {
        // Arrange
        ValidateWithoutFiles();
        Stores(new DocumentFiles(Xml(), Attached(), null));

        // Act
        var outcome = await Run();

        // Assert
        Assert.Equal((ProcessOutcome.Waiting, 0, true), (outcome, pubsub.Published().OfType<ElectronicDocumentFilesKeptDomainEvent>().Count(), document.FilesPending));
    }

    [Fact]
    public async Task Handle_ValidatedFilesArriveWithoutTheAttachedDocument_WaitsAndAnnouncesNoFiles()
    {
        // Arrange
        ValidateWithoutFiles();
        Stores(new DocumentFiles(Xml(), null, Pdf()));

        // Act
        var outcome = await Run();

        // Assert
        Assert.Equal((ProcessOutcome.Waiting, 0, true), (outcome, pubsub.Published().OfType<ElectronicDocumentFilesKeptDomainEvent>().Count(), document.FilesPending));
    }

    [Fact]
    public async Task Handle_ValidatedFilesArriveWithoutTheXml_WaitsAndAnnouncesNoFiles()
    {
        // Arrange
        ValidateWithoutFiles();
        Stores(new DocumentFiles(null, Attached(), Pdf()));

        // Act
        var outcome = await Run();

        // Assert
        Assert.Equal((ProcessOutcome.Waiting, 0, true), (outcome, pubsub.Published().OfType<ElectronicDocumentFilesKeptDomainEvent>().Count(), document.FilesPending));
    }

    [Fact]
    public async Task Handle_LastAttemptWithoutThePdf_StallsAndAnnouncesIt()
    {
        // Arrange
        ValidateWithoutFiles();
        Stores(new DocumentFiles(Xml(), Attached(), null));
        ExhaustAllButOneAttempt();

        // Act
        var outcome = await Run();

        // Assert
        Assert.Equal((ProcessOutcome.Stalled, 1), (outcome, pubsub.Published().OfType<ElectronicDocumentFilesStalledDomainEvent>().Count()));
    }

    [Fact]
    public async Task Handle_LastAttemptWithoutTheAttachedDocument_StallsAndAnnouncesIt()
    {
        // Arrange
        ValidateWithoutFiles();
        Stores(new DocumentFiles(Xml(), null, Pdf()));
        ExhaustAllButOneAttempt();

        // Act
        var outcome = await Run();

        // Assert
        Assert.Equal((ProcessOutcome.Stalled, 1), (outcome, pubsub.Published().OfType<ElectronicDocumentFilesStalledDomainEvent>().Count()));
    }

    [Fact]
    public async Task Handle_LastAttemptWithoutTheXml_StallsAndAnnouncesIt()
    {
        // Arrange
        ValidateWithoutFiles();
        Stores(new DocumentFiles(null, Attached(), Pdf()));
        ExhaustAllButOneAttempt();

        // Act
        var outcome = await Run();

        // Assert
        Assert.Equal((ProcessOutcome.Stalled, 1), (outcome, pubsub.Published().OfType<ElectronicDocumentFilesStalledDomainEvent>().Count()));
    }

    [Fact]
    public async Task Handle_RoundBringsTheFileAnEarlierRoundMissed_KeepsTheThreeAndAnnouncesThem()
    {
        // Arrange
        var xml = Xml();
        var pdf = Pdf();
        var attached = Attached();

        document.Validate("provider-1", "cufe-1", null, new LocalDate(2026, 11, 4), "Aprobada", new DocumentFiles(xml, null, pdf), TestData.Now);
        document.GetAndClearEvents();
        Stores(new DocumentFiles(null, attached, null));

        // Act
        var outcome = await Run();

        // Assert
        var kept = Assert.Single(pubsub.Published().OfType<ElectronicDocumentFilesKeptDomainEvent>());

        Assert.Equal((ProcessOutcome.FilesKept, xml.Id, attached.Id, pdf.Id), (outcome, kept.Xml.Id, kept.AttachedDocument!.Id, kept.Pdf!.Id));
    }

    private static StoredFile Xml() => StoredFile.Create(Guid.NewGuid(), "electronic-documents", "SETP990000000.xml", ".xml", "application/xml", 3);

    private static StoredFile Attached() => StoredFile.Create(Guid.NewGuid(), "electronic-documents", "SETP990000000-attached.xml", ".xml", "application/xml", 3);

    private static StoredFile Pdf() => StoredFile.Create(Guid.NewGuid(), "electronic-documents", "SETP990000000.pdf", ".pdf", "application/pdf", 3);

    private void Stores(DocumentFiles stored) => files.Setup(x => x.StoreAsync(TestData.Tenant, document.Id, It.IsAny<ProviderFiles>(), It.IsAny<CancellationToken>())).ReturnsAsync(stored);

    private void ExhaustAllButOneAttempt()
    {
        for (var i = 1; i < settings.StatusCheck.MaxAttempts; i++)
        {
            document.RecordMissingFiles(null, TestData.Now, TestData.Now, settings.StatusCheck.MaxAttempts);
        }
    }

    /// <summary>
    /// Leaves the document validated with no files and no next look, as f69e089b was before the files were retried.
    /// </summary>
    private void ValidateWithoutFiles()
    {
        document.Validate("provider-1", "cufe-1", null, new LocalDate(2026, 11, 4), "Aprobada", null, TestData.Now);
        document.GetAndClearEvents();
    }

    [Fact]
    public async Task Handle_TaxAuthorityRejects_RejectsWithTheReasons()
    {
        // Arrange
        Answers(ProviderDocumentStatus.Rejected, reasons: ["Regla FAU04: el total no corresponde."]);

        // Act
        var outcome = await Run();

        // Assert
        Assert.Equal((ProcessOutcome.Rejected, "Regla FAU04: el total no corresponde."), (outcome, document.Rejection!.Reasons.Single()));
    }

    [Fact]
    public async Task Handle_TaxAuthorityDoesNotAnswer_StaysSentInContingencyAndIsNotRejected()
    {
        // Arrange
        Answers(ProviderDocumentStatus.DianUnavailable);

        // Act
        var outcome = await Run();

        // Assert
        Assert.Equal((ProcessOutcome.Waiting, ElectronicDocumentStatus.Sent, true, (Instant?)(TestData.Now + Duration.FromMinutes(1))), (outcome, document.Status, document.Contingency, document.NextCheckAt));
    }

    private ValueTask<ProcessOutcome> RunAt(Instant now) => new ProcessElectronicDocumentCommandHandler(repository.Object, issuers.Object, factory.Object, numbering.Object, files.Object, pubsub.Object, availability, Fakes.Clock(now), Fakes.Options(settings), NullLogger<ProcessElectronicDocumentCommandHandler>.Instance)
        .Handle(new ProcessElectronicDocumentCommand(document.Id), CancellationToken.None);

    private List<ElectronicDocumentContingencyChangedDomainEvent> ContingencyChanges() => [.. pubsub.Published().OfType<ElectronicDocumentContingencyChangedDomainEvent>()];

    [Fact]
    public async Task Handle_TaxAuthorityDoesNotAnswer_AnnouncesTheContingencyWhenItIsSent()
    {
        // Arrange
        Answers(ProviderDocumentStatus.DianUnavailable);

        // Act
        await Run();

        // Assert
        var changed = Assert.Single(ContingencyChanges());

        Assert.Equal((document.Id, TestData.Tenant, issuer.Id, document.Reference, true, 1, "DianUnavailable"), (changed.AggregateId, changed.Tenant, changed.IssuerId, changed.Reference, changed.Contingency, changed.Attempts, changed.ProviderStatus));
    }

    [Fact]
    public async Task Handle_TaxAuthorityStillDoesNotAnswerAndThenValidates_AnnouncesTheContingencyOnlyOnce()
    {
        // Arrange: what the simulated provider does with ChecksUntilResolved = 2.
        Answers(ProviderDocumentStatus.DianUnavailable);

        // Act
        var sent = await Run();
        var checkedOnce = await RunAt(document.NextCheckAt!.Value);

        Answers(ProviderDocumentStatus.Accepted, "cufe-1");

        var validated = await RunAt(document.NextCheckAt!.Value);

        // Assert
        Assert.Equal((ProcessOutcome.Waiting, ProcessOutcome.Waiting, ProcessOutcome.Validated, 1, true, 1, false),
            (sent, checkedOnce, validated, ContingencyChanges().Count, ContingencyChanges()[0].Contingency, pubsub.Published().OfType<ElectronicDocumentValidatedDomainEvent>().Count(), document.Contingency));
    }

    [Fact]
    public async Task Handle_TaxAuthorityAnswersAgainButHasNoFinalAnswer_AnnouncesThatItLeftTheContingency()
    {
        // Arrange
        Answers(ProviderDocumentStatus.DianUnavailable);

        await Run();

        Answers(ProviderDocumentStatus.Processing);

        // Act
        await RunAt(document.NextCheckAt!.Value);
        await RunAt(document.NextCheckAt!.Value);

        // Assert
        Assert.Equal([true, false], ContingencyChanges().Select(x => x.Contingency));
    }

    [Fact]
    public async Task Handle_ProviderIsProcessing_AnnouncesNoContingency()
    {
        // Arrange
        Answers(ProviderDocumentStatus.Processing);

        // Act
        await Run();
        await RunAt(document.NextCheckAt!.Value);

        // Assert
        Assert.Empty(ContingencyChanges());
    }

    [Fact]
    public async Task Handle_ProviderDoesNotAnswer_KeepsTheDraftWithItsBackoff()
    {
        // Arrange
        provider.Setup(x => x.SubmitAsync(It.IsAny<ProviderIssuer>(), It.IsAny<ProviderDocument>(), It.IsAny<CancellationToken>())).ThrowsAsync(new CodeDesignPlusException(Layer.Infrastructure, "301", "unavailable"));

        // Act
        var outcome = await Run();

        // Assert
        Assert.Equal((ProcessOutcome.Deferred, ElectronicDocumentStatus.Draft, 1, "unavailable"), (outcome, document.Status, document.Attempts, document.LastCheckOutcome));
    }

    [Fact]
    public async Task Handle_PrecedingDocumentNotValidated_WaitsWithoutSending()
    {
        // Arrange
        var preceding = TestData.Document(type: ElectronicDocumentType.CreditNote);
        var follower = TestData.Document(precededBy: preceding.Id);

        repository.Setup(x => x.FindAsync<ElectronicDocumentAggregate>(follower.Id, It.IsAny<CancellationToken>())).ReturnsAsync(follower);
        repository.Setup(x => x.FindAsync<ElectronicDocumentAggregate>(preceding.Id, It.IsAny<CancellationToken>())).ReturnsAsync(preceding);

        // Act
        var outcome = await handler.Handle(new ProcessElectronicDocumentCommand(follower.Id), CancellationToken.None);

        // Assert
        provider.Verify(x => x.SubmitAsync(It.IsAny<ProviderIssuer>(), It.IsAny<ProviderDocument>(), It.IsAny<CancellationToken>()), Times.Never);

        Assert.Equal((ProcessOutcome.Waiting, "waiting-preceding"), (outcome, follower.LastCheckOutcome));
    }

    [Fact]
    public async Task Handle_PreviousRoundMayHaveArrived_AdoptsWhatTheProviderHasInsteadOfSendingTwice()
    {
        // Arrange: a first round that did not get its answer.
        provider.Setup(x => x.SubmitAsync(It.IsAny<ProviderIssuer>(), It.IsAny<ProviderDocument>(), It.IsAny<CancellationToken>())).ThrowsAsync(new CodeDesignPlusException(Layer.Infrastructure, "301", "unavailable"));

        await Run();

        document.Expedite(TestData.Now, TestData.User);
        Answers(ProviderDocumentStatus.Accepted, "cufe-1");

        // Act
        var outcome = await Run();

        // Assert
        provider.Verify(x => x.SubmitAsync(It.IsAny<ProviderIssuer>(), It.IsAny<ProviderDocument>(), It.IsAny<CancellationToken>()), Times.Once);

        Assert.Equal(ProcessOutcome.Validated, outcome);
    }

    [Fact]
    public async Task Handle_LookupFindsARejection_SendsTheCorrectionAnyway()
    {
        // Arrange: the round before failed; the provider still has the rejection of before the correction.
        provider.Setup(x => x.SubmitAsync(It.IsAny<ProviderIssuer>(), It.IsAny<ProviderDocument>(), It.IsAny<CancellationToken>())).ThrowsAsync(new CodeDesignPlusException(Layer.Infrastructure, "301", "unavailable"));

        await Run();

        document.Expedite(TestData.Now, TestData.User);

        var rejected = new ProviderDocumentState(ProviderDocumentStatus.Rejected, "old", null, Number, null, ["old rejection"], RejectionOrigin.Dian, "Rechazada");
        var accepted = new ProviderDocumentState(ProviderDocumentStatus.Accepted, "provider-2", "cufe-2", Number, null, [], null, "Aprobada");

        provider.Setup(x => x.GetStateAsync(It.IsAny<ProviderIssuer>(), It.IsAny<ProviderDocumentLookup>(), It.IsAny<CancellationToken>())).ReturnsAsync(rejected);
        provider.Setup(x => x.SubmitAsync(It.IsAny<ProviderIssuer>(), It.IsAny<ProviderDocument>(), It.IsAny<CancellationToken>())).ReturnsAsync(new ProviderSubmission("provider-2", accepted));

        // Act
        var outcome = await Run();

        // Assert
        Assert.Equal((ProcessOutcome.Validated, "cufe-2"), (outcome, document.Cufe));
    }

    [Fact]
    public async Task Handle_AnotherRoundHoldsTheDocument_DoesNotTalkToTheProvider()
    {
        // Arrange
        document.Claim(TestData.Now, TestData.Now + Duration.FromMinutes(3));

        // Act
        var outcome = await Run();

        // Assert
        provider.Verify(x => x.SubmitAsync(It.IsAny<ProviderIssuer>(), It.IsAny<ProviderDocument>(), It.IsAny<CancellationToken>()), Times.Never);

        Assert.Equal(ProcessOutcome.Skipped, outcome);
    }

    [Fact]
    public async Task Handle_LastAttemptWithoutAnswer_StallsAndAnnouncesIt()
    {
        // Arrange
        Answers(ProviderDocumentStatus.Processing);
        settings.StatusCheck.MaxAttempts = 1;

        // Act
        var outcome = await Run();

        // Assert
        Assert.Equal((ProcessOutcome.Stalled, 1), (outcome, pubsub.Published().OfType<ElectronicDocumentStalledDomainEvent>().Count()));
    }

    [Fact]
    public async Task Handle_CredentialsRejected_CountsTheRejectionOnTheIssuer()
    {
        // Arrange
        provider.Setup(x => x.SubmitAsync(It.IsAny<ProviderIssuer>(), It.IsAny<ProviderDocument>(), It.IsAny<CancellationToken>())).ThrowsAsync(new CodeDesignPlusException(Layer.Infrastructure, "302", "rejected"));

        // Act
        var outcome = await Run();

        // Assert
        Assert.Equal((ProcessOutcome.Deferred, 1), (outcome, issuer.ConsecutiveCredentialRejections));
    }

    [Fact]
    public async Task Handle_CredentialsRejectedBelowTheThreshold_DoesNotAnnounceTheStateOfTheIssuer()
    {
        // Arrange: the issuer still can issue after one rejection.
        provider.Setup(x => x.SubmitAsync(It.IsAny<ProviderIssuer>(), It.IsAny<ProviderDocument>(), It.IsAny<CancellationToken>())).ThrowsAsync(new CodeDesignPlusException(Layer.Infrastructure, "302", "rejected"));

        // Act
        await Run();

        // Assert
        Assert.Empty(availability.Announced);
    }

    [Fact]
    public async Task Handle_CredentialsRejectedUpToTheThreshold_SuspendsTheIssuerAndAnnouncesItsState()
    {
        // Arrange
        settings.SuspendAfterCredentialRejections = 1;
        provider.Setup(x => x.SubmitAsync(It.IsAny<ProviderIssuer>(), It.IsAny<ProviderDocument>(), It.IsAny<CancellationToken>())).ThrowsAsync(new CodeDesignPlusException(Layer.Infrastructure, "302", "rejected"));

        // Act
        await Run();

        // Assert
        Assert.Equal((IssuerStatus.Suspended, issuer.Tenant), (issuer.Status, Assert.Single(availability.Announced)));
    }

    [Fact]
    public async Task Handle_IssuerNotReadyInTheProvider_WaitsAndCountsItOnTheIssuer()
    {
        // Arrange
        provider.Setup(x => x.SubmitAsync(It.IsAny<ProviderIssuer>(), It.IsAny<ProviderDocument>(), It.IsAny<CancellationToken>())).ThrowsAsync(new CodeDesignPlusException(Layer.Infrastructure, "314", "not ready"));

        // Act
        var outcome = await Run();

        // Assert
        Assert.Equal((ProcessOutcome.Deferred, ElectronicDocumentStatus.Draft, 1, "issuer-not-ready"), (outcome, document.Status, issuer.ConsecutiveCredentialRejections, document.LastCheckOutcome));
    }

    [Fact]
    public async Task Handle_CorrectedDocument_SendsItsRevision()
    {
        // Arrange
        document.Claim(TestData.Now, TestData.Now + Duration.FromMinutes(3));
        document.Reject(RejectionOrigin.Provider, ["FAILED"], "provider-1", "FAILED", TestData.Now);
        document.Correct(document.Content, TestData.Now, TestData.User);
        Answers(ProviderDocumentStatus.Processing);

        // Act
        await Run();

        // Assert
        provider.Verify(x => x.SubmitAsync(It.IsAny<ProviderIssuer>(), It.Is<ProviderDocument>(sent => sent.Revision == 1), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_DraftWithoutNumber_TakesItBeforeSending()
    {
        // Arrange
        var unnumbered = TestData.Document();
        var range = TestData.Range(issuer);

        repository.Setup(x => x.FindAsync<ElectronicDocumentAggregate>(unnumbered.Id, It.IsAny<CancellationToken>())).ReturnsAsync(unnumbered);
        numbering.Setup(x => x.SelectAsync(TestData.Tenant, ElectronicDocumentType.Invoice, It.IsAny<LocalDate>(), It.IsAny<CancellationToken>())).ReturnsAsync(range);
        numbering.Setup(x => x.ReserveAsync(range.Id, It.IsAny<LocalDate>(), It.IsAny<CancellationToken>())).ReturnsAsync(Number);
        Answers(ProviderDocumentStatus.Processing);

        // Act
        await handler.Handle(new ProcessElectronicDocumentCommand(unnumbered.Id), CancellationToken.None);

        // Assert
        provider.Verify(x => x.SubmitAsync(It.IsAny<ProviderIssuer>(), It.Is<ProviderDocument>(sent => sent.Number == Number), It.IsAny<CancellationToken>()), Times.Once);
    }
}
