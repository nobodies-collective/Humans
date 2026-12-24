using Humans.Base.Data;
using Humans.Containers.Domain;
using Microsoft.EntityFrameworkCore;
using NodaTime;

namespace Humans.Containers.Data;

internal sealed class Repository(IDbContextFactory<ContainersDbContext> factory) : SectionRepository<ContainersDbContext>(factory), IContainerRepository
{
    public async Task<IReadOnlyList<Container>> GetByCampAsync(Guid campId, CancellationToken ct = default) =>
        await RunAsync(ctx => ctx.Containers
            .AsNoTracking()
            .Where(c => c.CampId == campId)
            .ToListAsync(ct), ct);

    public async Task<IReadOnlyList<Container>> GetAllAsync(CancellationToken ct = default) =>
        await RunAsync(ctx => ctx.Containers
            .AsNoTracking()
            .ToListAsync(ct), ct);

    public Task<Container?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        RunAsync(ctx => ctx.Containers
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, ct), ct);

    public async Task<Container> AddAsync(Container container, IReadOnlyCollection<ContainerImage> images, CancellationToken ct = default)
    {
        await using var ctx = await CreateDbContextAsync(ct);
        ctx.Containers.Add(container);
        ctx.ContainerImages.AddRange(images);
        await ctx.SaveChangesAsync(ct);
        return container;
    }

    public async Task<Container> UpdateAsync(Container container, IReadOnlyCollection<ContainerImage> newImages,
        IReadOnlyCollection<Guid> removeImageIds, CancellationToken ct = default)
    {
        await using var ctx = await CreateDbContextAsync(ct);
        ctx.Containers.Update(container);
        if (removeImageIds.Count > 0)
        {
            var removed = await ctx.ContainerImages
                .Where(i => i.ContainerId == container.Id && removeImageIds.Contains(i.Id))
                .ToListAsync(ct);
            ctx.ContainerImages.RemoveRange(removed);
        }
        ctx.ContainerImages.AddRange(newImages);
        await ctx.SaveChangesAsync(ct);
        return container;
    }

    public async Task<IReadOnlyList<string>> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var ctx = await CreateDbContextAsync(ct);
        var container = await ctx.Containers.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (container is null)
        {
            return [];
        }

        // No FK constraint on ContainerPlacement.ContainerId — delete placements explicitly.
        var placements = await ctx.ContainerPlacements
            .Where(p => p.ContainerId == id)
            .ToListAsync(ct);
        if (placements.Count > 0)
        {
            ctx.ContainerPlacements.RemoveRange(placements);
        }

        // container_images cascades at the DB layer; remove explicitly so the
        // in-memory provider behaves the same.
        var images = await ctx.ContainerImages
            .Where(i => i.ContainerId == id)
            .ToListAsync(ct);
        if (images.Count > 0)
        {
            ctx.ContainerImages.RemoveRange(images);
        }

        var imagePaths = images.Select(image => image.StoragePath)
            .Concat(placements.Select(placement => placement.PlacementImageStoragePath).OfType<string>())
            .ToList();
        if (container.ImageStoragePath is not null)
            imagePaths.Add(container.ImageStoragePath);

        ctx.Containers.Remove(container);
        await ctx.SaveChangesAsync(ct);
        return imagePaths;
    }

    public async Task<IReadOnlyList<ContainerImage>> GetImagesAsync(
        IReadOnlyCollection<Guid> containerIds, CancellationToken ct = default)
    {
        if (containerIds.Count == 0) return [];

        await using var ctx = await CreateDbContextAsync(ct);
        return await ctx.ContainerImages
            .AsNoTracking()
            .Where(i => containerIds.Contains(i.ContainerId))
            .ToListAsync(ct);
    }

    public Task<ContainerPlacement?> GetPlacementAsync(
        Guid containerId, Guid eventSettingsId, CancellationToken ct = default) =>
        RunAsync(ctx => OfEvent(ctx.ContainerPlacements.AsNoTracking(), eventSettingsId)
            .FirstOrDefaultAsync(p => p.ContainerId == containerId, ct), ct);

    public async Task<IReadOnlyList<ContainerPlacement>> GetPlacementsAsync(
        Guid? eventSettingsId, CancellationToken ct = default) =>
        await RunAsync(ctx => (eventSettingsId is { } id ? OfEvent(ctx.ContainerPlacements, id) : ctx.ContainerPlacements)
            .AsNoTracking()
            .ToListAsync(ct), ct);

    public async Task UpsertPlacementAsync(ContainerPlacement placement, CancellationToken ct = default)
    {
        await using var ctx = await CreateDbContextAsync(ct);
        var existing = await ctx.ContainerPlacements
            .FirstOrDefaultAsync(p => p.ContainerId == placement.ContainerId && p.EventSettingsId == placement.EventSettingsId, ct);
        if (existing is null)
        {
            ctx.ContainerPlacements.Add(placement);
        }
        else
        {
            existing.LocationGeoJson = placement.LocationGeoJson;
            existing.PlacementNotes = placement.PlacementNotes;
            existing.PlacementImageStoragePath = placement.PlacementImageStoragePath;
            existing.PlacementImageContentType = placement.PlacementImageContentType;
            existing.PlacementImageFileName = placement.PlacementImageFileName;
            existing.UpdatedAt = placement.UpdatedAt;
        }
        await ctx.SaveChangesAsync(ct);
    }

    public async Task<ContainerPlacement> SavePlacementGeometryAsync(
        Guid containerId, Guid eventSettingsId, string geoJson, Instant now, CancellationToken ct = default)
    {
        await using var ctx = await CreateDbContextAsync(ct);

        var containerExists = await ctx.Containers
            .AsNoTracking()
            .AnyAsync(c => c.Id == containerId, ct);
        if (!containerExists)
        {
            throw new InvalidOperationException("Container not found.");
        }

        var placement = await OfEvent(ctx.ContainerPlacements, eventSettingsId)
            .FirstOrDefaultAsync(p => p.ContainerId == containerId, ct);
        if (placement is null)
        {
            placement = new ContainerPlacement
            {
                ContainerId = containerId,
                EventSettingsId = eventSettingsId,
                LocationGeoJson = geoJson,
                CreatedAt = now,
                UpdatedAt = now,
            };
            ctx.ContainerPlacements.Add(placement);
        }
        else
        {
            placement.LocationGeoJson = geoJson;
            placement.UpdatedAt = now;
        }
        await ctx.SaveChangesAsync(ct);
        return placement;
    }

    public async Task DeletePlacementAsync(Guid containerId, Guid eventSettingsId, CancellationToken ct = default)
    {
        await using var ctx = await CreateDbContextAsync(ct);
        var placement = await OfEvent(ctx.ContainerPlacements, eventSettingsId)
            .FirstOrDefaultAsync(p => p.ContainerId == containerId, ct);
        if (placement is null) return;
        ctx.ContainerPlacements.Remove(placement);
        await ctx.SaveChangesAsync(ct);
    }

    private static IQueryable<ContainerPlacement> OfEvent(IQueryable<ContainerPlacement> placements, Guid eventSettingsId) =>
        placements.Where(p => p.EventSettingsId == eventSettingsId);
}
