using System.Globalization;
using Humans.Backdoor.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Humans.Backdoor.Controllers;

/// <summary>
/// Where an upload link points. The link is the whole sign-in: it names the person and the upload, so there is no
/// key, cookie or scope here, and a file sent to it only waits in that person's staging area. Answers are plain text
/// for the program that sent the file.
/// </summary>
[ApiController]
[Route(RoutePrefix)]
[AllowAnonymous]
[IgnoreAntiforgeryToken] // The link signs the caller in, never the cookie.
internal sealed class BackdoorUploadController(StagedUploadService uploads) : ControllerBase
{
    internal const string RoutePrefix = "api/backdoor/uploads";

    [HttpPost("{token}")]
    [RequestSizeLimit(StagedUploadService.MaxBytes + (1024 * 1024))] // multipart overhead; the service enforces the cap
    public async Task<IActionResult> Send(string token, IFormFile? file, CancellationToken ct)
    {
        if (file is null)
            return Answer(StatusCodes.Status400BadRequest, "No file: send it as the form field 'file'.");

        await using var stream = file.OpenReadStream();
        var result = await uploads.StageAsync(token, file.FileName, file.ContentType, stream, ct);
        return result.Outcome switch
        {
            StageOutcome.Stored => Answer(StatusCodes.Status200OK, string.Create(CultureInfo.InvariantCulture,
                $"Stored {result.FileName} ({result.Bytes} bytes) as upload {result.Id}. Pass that id to the tool within {StagedUploadService.KeptFor.TotalMinutes:0} minutes.")),
            StageOutcome.BadLink => Answer(StatusCodes.Status404NotFound,
                "This upload link does not work or has run out. Get a new one from upload_links."),
            StageOutcome.LinkUsed => Answer(StatusCodes.Status409Conflict,
                "This upload link already has its file. Get a new one from upload_links to send another."),
            StageOutcome.Empty => Answer(StatusCodes.Status400BadRequest, "The file is empty."),
            StageOutcome.TooLarge => Answer(StatusCodes.Status413PayloadTooLarge, string.Create(CultureInfo.InvariantCulture,
                $"Too large: {StagedUploadService.MaxBytes / (1024 * 1024)} MB at most.")),
            StageOutcome.TooManyWaiting => Answer(StatusCodes.Status422UnprocessableEntity, string.Create(CultureInfo.InvariantCulture,
                $"{StagedUploadService.MaxWaiting} uploads are already waiting. Use them, or wait for them to run out.")),
            _ => throw new InvalidOperationException($"Unknown staging outcome {result.Outcome}."),
        };
    }

    private ContentResult Answer(int status, string text) =>
        new() { StatusCode = status, Content = text + "\n", ContentType = "text/plain; charset=utf-8" };
}
