using Microsoft.Extensions.Caching.Memory;

namespace otw.fings.api.management.Services;

public sealed class HouseholdCatalogCache : IDisposable
{
    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = 512 });
    private readonly object entriesLock = new();

    internal async Task<IReadOnlyList<T>> GetAsync<T>(
        Guid householdId, bool includeInactive, Func<CancellationToken, Task<T[]>> load, CancellationToken cancellationToken)
    {
        HouseholdCatalog entry;
        lock (entriesLock)
        {
            entry = cache.GetOrCreate(householdId, options =>
            {
                options.SetSize(1);
                options.SetAbsoluteExpiration(TimeSpan.FromMinutes(2));
                return new HouseholdCatalog();
            })!;
        }

        await entry.LoadLock.WaitAsync(cancellationToken);
        try
        {
            var key = (typeof(T), includeInactive);
            if (entry.Values.TryGetValue(key, out var cached)) return (IReadOnlyList<T>)cached;

            var items = Array.AsReadOnly(await load(cancellationToken));
            entry.Values.Add(key, items);
            return items;
        }
        finally
        {
            entry.LoadLock.Release();
        }
    }

    internal void Invalidate(Guid householdId)
    {
        // Detach the entire entry so reads already in flight cannot repopulate the current cache.
        lock (entriesLock) cache.Remove(householdId);
    }

    public void Dispose() => cache.Dispose();

    private sealed class HouseholdCatalog
    {
        public SemaphoreSlim LoadLock { get; } = new(1, 1);
        public Dictionary<(Type, bool), object> Values { get; } = [];
    }
}
