using Microsoft.EntityFrameworkCore;
using TheBleedingDeacons.Unity.Intergroup.Data;

namespace TheBleedingDeacons.Intergroup.Register.Services;

/// <summary>Clears the tablet's own copy of Unity's records.</summary>
public class LocalRecords
{
	private readonly IDbContextFactory<UnityDbContext> _dbContextFactory;

	public LocalRecords(IDbContextFactory<UnityDbContext> dbContextFactory) => _dbContextFactory = dbContextFactory;

	/// <summary>Deletes every record and snapshot.</summary>
	public async Task PurgeAsync(CancellationToken ct = default)
	{
		await using var db = await _dbContextFactory.CreateDbContextAsync(ct);
		await db.PurgeDatabaseAsync(ct);
	}

	/// <summary>Marks every group and position as not registered, for a new meeting.</summary>
	public async Task ClearRegisteredAsync(CancellationToken ct = default)
	{
		await using var db = await _dbContextFactory.CreateDbContextAsync(ct);

		await db.Groups
			.Where(g => g.Registered)
			.ExecuteUpdateAsync(s => s.SetProperty(g => g.Registered, false), ct);

		await db.Positions
			.Where(p => p.Registered)
			.ExecuteUpdateAsync(s => s.SetProperty(p => p.Registered, false), ct);
	}
}
