namespace Humans.Base.Interfaces;

/// <summary>
/// Files a program sent ahead of the MCP tool call that uses them, since MCP itself carries no files. The program
/// gets a link from Backdoor's <c>upload_links</c> tool, sends the file there, and passes the upload's id to a
/// section's tool. That tool reads the file here, stores it by its own rules, and discards it.
/// </summary>
/// <remarks>
/// Only the signed-in caller's own uploads are ever returned. Staging checks size alone: which types and contents are
/// acceptable is for the section that takes the file. An upload nobody takes is deleted after an hour.
/// </remarks>
public interface IStagedUploads
{
    /// <summary>Null when the caller has no such upload waiting: unknown, another person's, taken or expired.</summary>
    Task<StagedUpload?> FindAsync(Guid id, CancellationToken ct = default);

    /// <summary>Call once the file is stored where it belongs. A refused file is left for the program to use elsewhere.</summary>
    Task DiscardAsync(Guid id, CancellationToken ct = default);
}

/// <summary>A staged file as the program sent it: the name and content type are its claims, not checked.</summary>
public sealed record StagedUpload(Guid Id, string FileName, string ContentType, byte[] Content);
