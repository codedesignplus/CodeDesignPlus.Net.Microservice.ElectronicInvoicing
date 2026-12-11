using StoredFile = CodeDesignPlus.Net.ValueObjects.FileServer.File;

namespace CodeDesignPlus.Net.Microservice.ElectronicInvoicing.Domain.Test;

/// <summary>
/// A validated document without any of its three files (the XML, the attached document and the graphic representation)
/// asks for them again until it has them or runs out of attempts (pendings/661).
/// </summary>
public class ElectronicDocumentFilesTest
{
    private static readonly Instant Now = TestData.Now;

    private static DocumentFiles WithXml() => new(StoredFile.Create(Guid.NewGuid(), "electronic-documents", "SETP990000001.xml", ".xml", "application/xml", 3), null, null);

    private static StoredFile Attached() => StoredFile.Create(Guid.NewGuid(), "electronic-documents", "SETP990000001-attached.xml", ".xml", "application/xml", 3);

    private static StoredFile Pdf() => StoredFile.Create(Guid.NewGuid(), "electronic-documents", "SETP990000001.pdf", ".pdf", "application/pdf", 3);

    private static DocumentFiles Complete() => WithXml() with { AttachedDocument = Attached(), Pdf = Pdf() };

    private static ElectronicDocumentAggregate ValidatedWith(DocumentFiles files)
    {
        var document = TestData.Document();

        document.AssignNumber(new DocumentNumber("SETP", 990000001), Guid.NewGuid());
        document.Validate("provider-1", "cufe-1", null, null, "Aprobada", files, Now);
        document.GetAndClearEvents();

        return document;
    }

    /// <summary>
    /// Validated with no files and no next look, as the documents validated before the files were retried.
    /// </summary>
    private static ElectronicDocumentAggregate ValidatedWithoutFiles()
    {
        var document = TestData.Document();

        document.AssignNumber(new DocumentNumber("SETP", 990000001), Guid.NewGuid());
        document.Validate("provider-1", "cufe-1", null, null, "Aprobada", null, Now);
        document.GetAndClearEvents();

        return document;
    }

    [Fact]
    public void Claim_ValidatedWithoutFilesNorNextLook_IsDue()
    {
        // Arrange
        var document = ValidatedWithoutFiles();

        // Act
        var claimed = document.Claim(Now, Now + Duration.FromMinutes(3));

        // Assert
        Assert.True(claimed);
    }

    [Fact]
    public void Claim_ValidatedWithItsThreeFiles_IsRefused()
    {
        // Arrange
        var document = ValidatedWith(Complete());

        // Act
        var claimed = document.Claim(Now, Now + Duration.FromMinutes(3));

        // Assert
        Assert.False(claimed);
    }

    [Fact]
    public void RecordMissingFiles_AttemptsLeft_LooksAgainAtTheNextCheck()
    {
        // Arrange
        var document = ValidatedWithoutFiles();
        var next = Now + Duration.FromMinutes(1);

        // Act
        var stalled = document.RecordMissingFiles(null, Now, next, 3);

        // Assert
        Assert.Equal((false, 1, (Instant?)next, true, "files-missing"), (stalled, document.FilesAttempts, document.NextCheckAt, document.FilesPending, document.LastCheckOutcome));
    }

    [Fact]
    public void RecordMissingFiles_LastAttempt_StallsAndAnnouncesIt()
    {
        // Arrange
        var document = ValidatedWithoutFiles();

        document.RecordMissingFiles(null, Now, Now, 2);

        // Act
        var stalled = document.RecordMissingFiles(null, Now, Now + Duration.FromMinutes(2), 2);

        // Assert
        var announced = Assert.IsType<ElectronicDocumentFilesStalledDomainEvent>(document.GetAndClearEvents().Single());

        Assert.Equal((true, (Instant?)Now, (Instant?)null, false, 2, "cufe-1"), (stalled, document.FilesStalledAt, document.NextCheckAt, document.Claim(Now, Now + Duration.FromMinutes(3)), announced.Attempts, announced.Cufe));
    }

    [Fact]
    public void KeepFiles_WithTheThreeFiles_StopsAskingForThem()
    {
        // Arrange
        var document = ValidatedWithoutFiles();

        document.RecordMissingFiles(null, Now, Now + Duration.FromMinutes(1), 3);

        // Act
        document.KeepFiles(Complete(), Now);

        // Assert
        Assert.Equal((false, (Instant?)null, "files-stored"), (document.FilesPending, document.NextCheckAt, document.LastCheckOutcome));
    }

    [Fact]
    public void KeepFiles_WithoutTheXml_ThrowsFilesAreRequired()
    {
        // Arrange
        var document = ValidatedWithoutFiles();

        // Act
        var exception = Assert.Throws<CodeDesignPlusException>(() => document.KeepFiles(new DocumentFiles(null, null, null), Now));

        // Assert
        Assert.Equal(Errors.FilesAreRequired.GetCode(), exception.Code);
    }

    [Fact]
    public void Expedite_FilesStalled_RestartsTheirRetries()
    {
        // Arrange
        var document = ValidatedWithoutFiles();

        document.RecordMissingFiles(null, Now, Now, 1);

        // Act
        var expedited = document.Expedite(Now, TestData.User);

        // Assert
        Assert.Equal((true, 0, (Instant?)null, (Instant?)Now), (expedited, document.FilesAttempts, document.FilesStalledAt, document.NextCheckAt));
    }

    [Fact]
    public void Expedite_ValidatedWithItsThreeFiles_DoesNothing()
    {
        // Arrange
        var document = ValidatedWith(Complete());

        // Act
        var expedited = document.Expedite(Now, TestData.User);

        // Assert
        Assert.False(expedited);
    }

    [Fact]
    public void KeepFiles_WithTheThreeFiles_TellsWhoWaitsForThem()
    {
        // Arrange
        var document = ValidatedWithoutFiles();
        var attached = StoredFile.Create(Guid.NewGuid(), "electronic-documents", "SETP990000001-attached.xml", ".xml", "application/xml", 3);
        var pdf = StoredFile.Create(Guid.NewGuid(), "electronic-documents", "SETP990000001.pdf", ".pdf", "application/pdf", 3);
        var files = WithXml() with { AttachedDocument = attached, Pdf = pdf };

        // Act
        document.KeepFiles(files, Now);

        // Assert
        var kept = Assert.IsType<ElectronicDocumentFilesKeptDomainEvent>(document.GetAndClearEvents().Single());

        Assert.Equal((document.Id, "orders:order:1", "SETP", (long?)990000001, files.Xml!.Id, attached.Id, pdf.Id), (kept.AggregateId, kept.Reference, kept.Prefix, kept.Consecutive, kept.Xml.Id, kept.AttachedDocument!.Id, kept.Pdf!.Id));
    }

    [Fact]
    public void Validate_WithItsFiles_CarriesTheAttachedDocument()
    {
        // Arrange
        var document = TestData.Document();
        var attached = StoredFile.Create(Guid.NewGuid(), "electronic-documents", "SETP990000001-attached.xml", ".xml", "application/xml", 3);

        document.AssignNumber(new DocumentNumber("SETP", 990000001), Guid.NewGuid());

        // Act
        document.Validate("provider-1", "cufe-1", null, null, "Aprobada", WithXml() with { AttachedDocument = attached }, Now);

        // Assert
        var validated = Assert.IsType<ElectronicDocumentValidatedDomainEvent>(document.GetAndClearEvents().Single());

        Assert.Equal(attached.Id, validated.AttachedDocument!.Id);
    }

    [Fact]
    public void MissingFiles_ValidatedWithoutThePdf_IsTrue()
    {
        // Arrange
        var document = ValidatedWith(Complete() with { Pdf = null });

        // Act
        var missing = document.MissingFiles;

        // Assert
        Assert.True(missing);
    }

    [Fact]
    public void MissingFiles_ValidatedWithoutTheAttachedDocument_IsTrue()
    {
        // Arrange
        var document = ValidatedWith(Complete() with { AttachedDocument = null });

        // Act
        var missing = document.MissingFiles;

        // Assert
        Assert.True(missing);
    }

    [Fact]
    public void MissingFiles_ValidatedWithoutTheXml_IsTrue()
    {
        // Arrange
        var document = ValidatedWith(Complete() with { Xml = null });

        // Act
        var missing = document.MissingFiles;

        // Assert
        Assert.True(missing);
    }

    [Fact]
    public void MissingFiles_ValidatedWithTheThreeFiles_IsFalse()
    {
        // Arrange
        var document = ValidatedWith(Complete());

        // Act
        var missing = document.MissingFiles;

        // Assert
        Assert.False(missing);
    }

    [Fact]
    public void Claim_ValidatedWithoutThePdfNorNextLook_IsDue()
    {
        // Arrange
        var document = ValidatedWith(Complete() with { Pdf = null });

        // Act
        var claimed = document.Claim(Now, Now + Duration.FromMinutes(3));

        // Assert
        Assert.True(claimed);
    }

    [Fact]
    public void KeepFiles_WithoutThePdf_ThrowsFilesAreRequired()
    {
        // Arrange
        var document = ValidatedWithoutFiles();

        // Act
        var exception = Assert.Throws<CodeDesignPlusException>(() => document.KeepFiles(Complete() with { Pdf = null }, Now));

        // Assert
        Assert.Equal(Errors.FilesAreRequired.GetCode(), exception.Code);
    }

    [Fact]
    public void KeepFiles_WithoutTheAttachedDocument_ThrowsFilesAreRequired()
    {
        // Arrange
        var document = ValidatedWithoutFiles();

        // Act
        var exception = Assert.Throws<CodeDesignPlusException>(() => document.KeepFiles(Complete() with { AttachedDocument = null }, Now));

        // Assert
        Assert.Equal(Errors.FilesAreRequired.GetCode(), exception.Code);
    }

    [Fact]
    public void RecordMissingFiles_LastAttemptWithTheXmlButWithoutTheAttachedDocument_StallsAndAnnouncesIt()
    {
        // Arrange
        var document = ValidatedWith(WithXml() with { Pdf = Pdf() });

        // Act
        var stalled = document.RecordMissingFiles(null, Now, Now + Duration.FromMinutes(1), 1);

        // Assert
        Assert.Equal((true, (Instant?)Now, 1), (stalled, document.FilesStalledAt, document.GetAndClearEvents().OfType<ElectronicDocumentFilesStalledDomainEvent>().Count()));
    }

    [Fact]
    public void RecordMissingFiles_RoundWithFewerFiles_KeepsTheOnesKeptBefore()
    {
        // Arrange
        var kept = WithXml() with { Pdf = Pdf() };
        var document = ValidatedWith(kept);
        var attached = Attached();

        // Act
        document.RecordMissingFiles(new DocumentFiles(null, attached, null), Now, Now + Duration.FromMinutes(1), 3);

        // Assert
        Assert.Equal((kept.Xml, attached, kept.Pdf), (document.Files!.Xml, document.Files.AttachedDocument, document.Files.Pdf));
    }

    [Fact]
    public void Expedite_ValidatedWithoutTheAttachedDocumentAndStalled_RestartsTheirRetries()
    {
        // Arrange
        var document = ValidatedWith(WithXml() with { Pdf = Pdf() });

        document.RecordMissingFiles(null, Now, Now, 1);

        // Act
        var expedited = document.Expedite(Now, TestData.User);

        // Assert
        Assert.Equal((true, 0, (Instant?)null, (Instant?)Now), (expedited, document.FilesAttempts, document.FilesStalledAt, document.NextCheckAt));
    }
}
