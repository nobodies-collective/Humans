using AwesomeAssertions;
using Humans.Backdoor.Controllers;
using Humans.Backdoor.Mcp;
using Humans.Backdoor.Services;
using Humans.Base.Interfaces;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;
using Xunit;

namespace Humans.Backdoor.Tests.Services;

public sealed class StagedUploadServiceTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 30, 12, 0);

    private readonly Guid _member = Guid.NewGuid();
    private readonly EphemeralDataProtectionProvider _protection = new();
    private readonly InMemoryFileStorage _files = new();
    private readonly FakeCurrentUserContext _caller = new();
    private readonly IBackdoorApiKeyService _keys = Substitute.For<IBackdoorApiKeyService>();
    private readonly FakeClock _clock = new(Now);

    public StagedUploadServiceTests()
    {
        _keys.MayConnectAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);
        _caller.AsUser(_member);
    }

    [HumansFact]
    public async Task Stage_LinkFromTheOwner_WaitsForThem()
    {
        var (id, token) = Service().CreateLink();
        _caller.AsNobody();

        var staged = await StageAsync(token, "invoice.pdf", [1, 2, 3]);

        staged.Should().Be(new StageResult(StageOutcome.Stored, id, "invoice.pdf", 3));
        _caller.AsUser(_member);
        (await Service().FindAsync(id)).Should().BeEquivalentTo(new { Id = id, FileName = "invoice.pdf", ContentType = "application/pdf" })
            .And.Subject.As<StagedUpload>().Content.Should().Equal(1, 2, 3);
    }

    [HumansTheory]
    [InlineData("application/octet-stream")]
    [InlineData("")]
    public async Task Stage_HeicSentAsUnknownType_KnownByItsExtension(string sentAs)
    {
        var (id, token) = Service().CreateLink();
        using var photo = new MemoryStream([1]);

        await Service().StageAsync(token, "IMG_0042.HEIC", sentAs, photo);

        (await Service().FindAsync(id))!.ContentType.Should().Be("image/heic");
    }

    [HumansFact]
    public async Task Stage_TypeTheProgramNamed_KeptAsSent()
    {
        var (id, token) = Service().CreateLink();
        using var file = new MemoryStream([1]);

        await Service().StageAsync(token, "scan.pdf", "image/png", file);

        (await Service().FindAsync(id))!.ContentType.Should().Be("image/png");
    }

    [HumansFact]
    public async Task Erase_OneMember_LeavesOthersUploads()
    {
        await StageAsync(Service().CreateLink().Token, "mine.pdf", [1]);
        var other = Guid.NewGuid();
        _caller.AsUser(other);
        var (theirs, token) = Service().CreateLink();
        await StageAsync(token, "theirs.pdf", [2]);

        await Service().EraseForUserAsync(_member, CancellationToken.None);

        _files.Files.Keys.Should().OnlyContain(key => key.StartsWith($"uploads/staged/{other:N}/", StringComparison.Ordinal));
        (await Service().FindAsync(theirs)).Should().NotBeNull();
    }

    [HumansFact]
    public async Task Contribute_WaitingUpload_NamedInTheExport()
    {
        await StageAsync(Service().CreateLink().Token, "invoice.pdf", [1]);

        var slice = (await Service().ContributeForUserAsync(_member, CancellationToken.None)).Should().ContainSingle().Subject;

        slice.SectionName.Should().Be(StagedUploadService.BackdoorStagedUploads);
        slice.Data.Should().BeEquivalentTo(new[] { new { FileName = "invoice.pdf", ContentType = "application/pdf" } });
        (await Service().ContributeForUserAsync(Guid.NewGuid(), CancellationToken.None)).Single().Data.Should().BeNull();
    }

    [HumansFact]
    public async Task Find_AnotherMembersUpload_Missing()
    {
        var (id, token) = Service().CreateLink();
        await StageAsync(token, "invoice.pdf", [1]);
        _caller.AsUser(Guid.NewGuid());

        (await Service().FindAsync(id)).Should().BeNull();
    }

    [HumansFact]
    public async Task Find_AnHourAfterUpload_Missing()
    {
        var (id, token) = Service().CreateLink();
        await StageAsync(token, "invoice.pdf", [1]);

        _clock.Advance(StagedUploadService.KeptFor + Duration.FromSeconds(1));

        (await Service().FindAsync(id)).Should().BeNull();
    }

    [HumansFact]
    public async Task Discard_TakenUpload_LeavesNothingStored()
    {
        var (id, token) = Service().CreateLink();
        await StageAsync(token, "invoice.pdf", [1]);

        await Service().DiscardAsync(id);

        _files.Files.Should().BeEmpty();
    }

    [HumansTheory]
    [InlineData("not-a-link")]
    [InlineData("")]
    public async Task Stage_MadeUpLink_StoresNothing(string token)
    {
        (await StageAsync(token, "invoice.pdf", [1])).Outcome.Should().Be(StageOutcome.BadLink);
        _files.Files.Should().BeEmpty();
    }

    [HumansFact]
    public async Task Stage_LinkPastItsLifetime_StoresNothing()
    {
        var expired = _protection.CreateProtector("BackdoorUploadLink").ToTimeLimitedDataProtector()
            .Protect($"{_member:N}{Guid.NewGuid():N}", DateTimeOffset.UtcNow.AddMinutes(-1));

        (await StageAsync(expired, "invoice.pdf", [1])).Outcome.Should().Be(StageOutcome.BadLink);
        _files.Files.Should().BeEmpty();
    }

    [HumansFact]
    public async Task Stage_OwnerMayNoLongerConnect_StoresNothing()
    {
        var (_, token) = Service().CreateLink();
        _keys.MayConnectAsync(_member, Arg.Any<CancellationToken>()).Returns(false);

        (await StageAsync(token, "invoice.pdf", [1])).Outcome.Should().Be(StageOutcome.BadLink);
        _files.Files.Should().BeEmpty();
    }

    [HumansFact]
    public async Task Stage_OverTheSizeCap_StoresNothing()
    {
        var (_, token) = Service().CreateLink();
        var content = Substitute.For<Stream>();
        content.Length.Returns(StagedUploadService.MaxBytes + 1);

        var staged = await Service().StageAsync(token, "scan.pdf", "application/pdf", content);

        staged.Outcome.Should().Be(StageOutcome.TooLarge);
        _files.Files.Should().BeEmpty();
    }

    [HumansFact]
    public async Task Stage_EmptyFile_StoresNothing()
    {
        var (_, token) = Service().CreateLink();

        (await StageAsync(token, "invoice.pdf", [])).Outcome.Should().Be(StageOutcome.Empty);
        _files.Files.Should().BeEmpty();
    }

    [HumansFact]
    public async Task Stage_TwentyAlreadyWaiting_Refused()
    {
        for (var i = 0; i < StagedUploadService.MaxWaiting; i++)
            (await StageAsync(Service().CreateLink().Token, "invoice.pdf", [1])).Outcome.Should().Be(StageOutcome.Stored);

        (await StageAsync(Service().CreateLink().Token, "invoice.pdf", [1])).Outcome.Should().Be(StageOutcome.TooManyWaiting);
    }

    [HumansFact]
    public async Task Stage_SameLinkAgain_KeepsTheFirstFile()
    {
        var (id, token) = Service().CreateLink();
        await StageAsync(token, "first.pdf", [1]);

        (await StageAsync(token, "swapped.pdf", [2])).Outcome.Should().Be(StageOutcome.LinkUsed);

        (await Service().FindAsync(id))!.FileName.Should().Be("first.pdf");
    }

    [HumansFact]
    public async Task Prune_FilesOlderThanAnHour_OnlyThoseDeleted()
    {
        var files = Substitute.For<IFileStorage>();
        files.ListAsync(StagedUploadService.Root, Arg.Any<CancellationToken>()).Returns(
        [
            new StoredFileInfo("uploads/staged/a/old", 1, Now - Duration.FromMinutes(61)),
            new StoredFileInfo("uploads/staged/a/old.json", 1, Now - Duration.FromMinutes(61)),
            new StoredFileInfo("uploads/staged/a/fresh", 1, Now - Duration.FromMinutes(59)),
            new StoredFileInfo("uploads/staged/a/fresh.json", 1, Now - Duration.FromMinutes(59)),
        ]);

        var deleted = await Service(files).PruneAsync();

        deleted.Should().Be(1);
        await files.Received(1).DeleteAsync("uploads/staged/a/old", Arg.Any<CancellationToken>());
        await files.Received(1).DeleteAsync("uploads/staged/a/old.json", Arg.Any<CancellationToken>());
        await files.DidNotReceive().DeleteAsync(Arg.Is<string>(k => k.Contains("fresh", StringComparison.Ordinal)), Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task Send_GoodLink_AnswersWithTheUploadId()
    {
        var (id, token) = Service().CreateLink();
        var file = new FormFile(new MemoryStream([1, 2, 3]), 0, 3, "file", "invoice.pdf")
        {
            Headers = new HeaderDictionary(),
            ContentType = "application/pdf",
        };

        var answer = await new BackdoorUploadController(Service()).Send(token, file, CancellationToken.None);

        var text = answer.Should().BeOfType<ContentResult>().Subject;
        text.StatusCode.Should().Be(StatusCodes.Status200OK);
        text.Content.Should().Contain(id.ToString());
    }

    [HumansFact]
    public async Task Send_MadeUpLink_AnswersNotFound()
    {
        var file = new FormFile(new MemoryStream([1]), 0, 1, "file", "invoice.pdf")
        {
            Headers = new HeaderDictionary(),
            ContentType = "application/pdf",
        };

        var answer = await new BackdoorUploadController(Service()).Send("made-up", file, CancellationToken.None);

        answer.Should().BeOfType<ContentResult>().Which.StatusCode.Should().Be(StatusCodes.Status404NotFound);
    }

    [HumansFact]
    public async Task Links_ThreeAsked_EachStagesItsOwnUpload()
    {
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        http.HttpContext.Request.Scheme = "https";
        http.HttpContext.Request.Host = new HostString("humans.test");

        var links = new UploadTool(Service(), http).Links(3);

        links.Should().HaveCount(3);
        const string command = "curl -sS -F file=@PATH https://humans.test/api/backdoor/uploads/";
        foreach (var link in links)
        {
            link.Send.Should().StartWith(command);
            (await StageAsync(link.Send[command.Length..], "invoice.pdf", [1])).Id.Should().Be(link.Upload);
        }
    }

    private StagedUploadService Service(IFileStorage? files = null) =>
        new(_protection, files ?? _files, _caller, _keys, _clock, NullLogger<StagedUploadService>.Instance);

    private async Task<StageResult> StageAsync(string token, string fileName, byte[] content)
    {
        using var stream = new MemoryStream(content);
        return await Service().StageAsync(token, fileName, "application/pdf", stream);
    }
}
