using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Humans.Base.Authorization;
using Humans.Base.Extensions;
using Humans.Base.Interfaces;
using Humans.Gdpr.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.StaticFiles;
using NodaTime;

namespace Humans.Backdoor.Services;

/// <summary>
/// The staging area behind upload links. A link is a signed, short-lived token naming one person and one upload id;
/// whoever holds it can put one file in that person's staging folder and nothing else. The file does nothing until
/// that person's own MCP call hands its id to a tool.
/// </summary>
internal sealed class StagedUploadService(
    IDataProtectionProvider dataProtection,
    IFileStorage files,
    ICurrentUserContext caller,
    IBackdoorApiKeyService keys,
    IClock clock,
    ILogger<StagedUploadService> logger) : IStagedUploads, IUserDataContributor
{
    /// <summary>The Shell keeps this folder away from the static-file server.</summary>
    internal const string Root = "uploads/staged";

    internal const long MaxBytes = 25 * 1024 * 1024;
    internal const int MaxWaiting = 20;
    internal static readonly Duration LinkLifetime = Duration.FromMinutes(15);
    internal static readonly Duration KeptFor = Duration.FromHours(1);

    private const string MetaSuffix = ".json";
    private const string UnknownType = "application/octet-stream";

    private static readonly FileExtensionContentTypeProvider TypesByExtension = new() { Mappings = { [".heic"] = "image/heic" } };

    private readonly ITimeLimitedDataProtector _protector =
        dataProtection.CreateProtector("BackdoorUploadLink").ToTimeLimitedDataProtector();

    /// <summary>A link token for the signed-in caller, and the id its file will have.</summary>
    public (Guid Id, string Token) CreateLink()
    {
        var id = Guid.NewGuid();
        return (id, _protector.Protect($"{caller.RequireUserId():N}{id:N}", LinkLifetime.ToTimeSpan()));
    }

    /// <summary>A link takes one file: a second send could swap the file under a tool call already on its way.</summary>
    public async Task<StageResult> StageAsync(
        string token, string fileName, string contentType, Stream content, CancellationToken ct = default)
    {
        // An account that may no longer connect gets nothing staged, as its MCP calls get nothing done.
        if (Resolve(token) is not (var userId, var id) || !await keys.MayConnectAsync(userId, ct))
            return new StageResult(StageOutcome.BadLink);
        if (content.Length == 0)
            return new StageResult(StageOutcome.Empty);
        if (content.Length > MaxBytes)
            return new StageResult(StageOutcome.TooLarge);

        var metaKey = MetaKey(userId, id);
        var waiting = (await files.ListAsync(Folder(userId), ct))
            .Where(f => f.Key.EndsWith(MetaSuffix, StringComparison.Ordinal)).ToList();
        if (waiting.Any(f => string.Equals(f.Key, metaKey, StringComparison.Ordinal)))
            return new StageResult(StageOutcome.LinkUsed);
        if (waiting.Count >= MaxWaiting)
            return new StageResult(StageOutcome.TooManyWaiting);

        var name = Path.GetFileName(fileName);
        // curl sends a type it does not know, HEIC among them, as unknown; the tool taking the file checks the type.
        if ((contentType.Length == 0 || string.Equals(contentType, UnknownType, StringComparison.OrdinalIgnoreCase))
            && TypesByExtension.TryGetContentType(name, out var known))
            contentType = known;
        await files.SaveAsync(DataKey(userId, id), content, ct);
        await files.SaveAsync(metaKey, JsonSerializer.SerializeToUtf8Bytes(
            new StagedUploadMeta(name, contentType, clock.GetCurrentInstant().ToUnixTimeSeconds())), ct);
        logger.LogInformation("Staged upload {UploadId} for user {UserId}: {Bytes} bytes", id, userId, content.Length);
        return new StageResult(StageOutcome.Stored, id, name, content.Length);
    }

    public async Task<StagedUpload?> FindAsync(Guid id, CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        if (await files.TryReadAsync(MetaKey(userId, id), ct) is not { } stored
            || JsonSerializer.Deserialize<StagedUploadMeta>(stored) is not { } meta
            || Instant.FromUnixTimeSeconds(meta.UploadedAt) + KeptFor < clock.GetCurrentInstant()
            || await files.TryReadAsync(DataKey(userId, id), ct) is not { } bytes)
            return null;

        return new StagedUpload(id, meta.FileName, meta.ContentType, bytes);
    }

    public async Task DiscardAsync(Guid id, CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        await files.DeleteAsync(MetaKey(userId, id), ct);
        await files.DeleteAsync(DataKey(userId, id), ct);
    }

    /// <summary>Deletes every staged file last written more than <see cref="KeptFor"/> ago, whoever it belongs to.</summary>
    public async Task<int> PruneAsync(CancellationToken ct = default)
    {
        var cutoff = clock.GetCurrentInstant() - KeptFor;
        var expired = (await files.ListAsync(Root, ct)).Where(f => f.LastWrittenAt < cutoff).ToList();
        foreach (var file in expired)
            await files.DeleteAsync(file.Key, ct);
        return expired.Count(f => f.Key.EndsWith(MetaSuffix, StringComparison.Ordinal));
    }

    internal const string BackdoorStagedUploads = "BackdoorStagedUploads";

    /// <summary>What waits, not the bytes: as other exports list a file by name.</summary>
    public async Task<IReadOnlyList<UserDataSlice>> ContributeForUserAsync(Guid userId, CancellationToken ct)
    {
        var waiting = new List<object>();
        foreach (var file in (await files.ListAsync(Folder(userId), ct)).Where(f => f.Key.EndsWith(MetaSuffix, StringComparison.Ordinal)))
        {
            if (await files.TryReadAsync(file.Key, ct) is { } stored && JsonSerializer.Deserialize<StagedUploadMeta>(stored) is { } meta)
                waiting.Add(new { meta.FileName, meta.ContentType, UploadedAt = Instant.FromUnixTimeSeconds(meta.UploadedAt).ToIso8601() });
        }

        return [new UserDataSlice(BackdoorStagedUploads, waiting.Count == 0 ? null : waiting)];
    }

    private static readonly IReadOnlyDictionary<string, string?> Erasure =
        new Dictionary<string, string?>(StringComparer.Ordinal) { [BackdoorStagedUploads] = null };

    public IReadOnlyDictionary<string, string?> ErasureDeclaration => Erasure;

    public Task EraseForUserAsync(Guid userId, CancellationToken ct) =>
        files.DeleteAsync(Folder(userId), ct, recursiveDirectory: true);

    private (Guid UserId, Guid Id)? Resolve(string token)
    {
        try
        {
            var payload = _protector.Unprotect(token);
            return payload.Length == 64
                && Guid.TryParseExact(payload[..32], "N", out var userId)
                && Guid.TryParseExact(payload[32..], "N", out var id)
                    ? (userId, id)
                    : null;
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            // Expired, tampered and made-up links are ordinary input on a route that needs no sign-in.
            return null;
        }
    }

    private static string Folder(Guid userId) => $"{Root}/{userId:N}";

    private static string DataKey(Guid userId, Guid id) => $"{Folder(userId)}/{id:N}";

    private static string MetaKey(Guid userId, Guid id) => DataKey(userId, id) + MetaSuffix;

    /// <summary>Stored beside the bytes: never rename a property.</summary>
    [method: JsonConstructor]
    private sealed record StagedUploadMeta(string FileName, string ContentType, long UploadedAt);
}

internal enum StageOutcome
{
    Stored,
    BadLink,
    LinkUsed,
    Empty,
    TooLarge,
    TooManyWaiting,
}

/// <summary><see cref="Id"/>, <see cref="FileName"/> and <see cref="Bytes"/> are set when stored.</summary>
internal sealed record StageResult(StageOutcome Outcome, Guid Id = default, string FileName = "", long Bytes = 0);
