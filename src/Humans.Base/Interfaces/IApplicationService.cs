namespace Humans.Base.Interfaces;

/// <summary>
/// Marker for application service interfaces. Inside its section a service may return the section's entities; they
/// are internal (HUM0081), so a public interface returns DTOs.
/// </summary>
public interface IApplicationService;
