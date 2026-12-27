using Humans.Base.Interfaces;

namespace Humans.Roles.Contracts;

/// <summary>
/// Told after every write to roles or their holders, including one that threw after it may have committed, so a section
/// can flush what it caches off them. Called inline on the write path: must not throw, so keep it to a cache flush.
/// </summary>
public interface IRoleChangeListener : IFanout
{
    void RolesChanged();
}
