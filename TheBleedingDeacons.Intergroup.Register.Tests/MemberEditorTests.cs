using Microsoft.EntityFrameworkCore;
using TheBleedingDeacons.Intergroup.Register.Services;
using TheBleedingDeacons.Intergroup.Register.Tests.Support;
using TheBleedingDeacons.Unity.Intergroup.Data;
using TheBleedingDeacons.Unity.Intergroup.Entities;

namespace TheBleedingDeacons.Intergroup.Register.Tests;

/// <summary>
/// What the edit pages write to the tablet's database, and clearing it.
/// </summary>
public sealed class MemberEditorTests : IDisposable
{
	private readonly InMemoryDb<UnityDbContext> _db = Databases.Unity();
	private readonly MemberEditor _editor;

	public MemberEditorTests()
	{
		_editor = new MemberEditor(_db);

		using var db = _db.CreateDbContext();
		db.Groups.AddRange(new Group { Id = 1, Name = "Monday" }, new Group { Id = 2, Name = "Tuesday" });
		db.Positions.AddRange(
			new Position { Id = 11, ShortDescription = "Chair" },
			new Position { Id = 12, ShortDescription = "Treasurer" });
		db.Members.AddRange(
			new Member { Id = 101, AnonymousName = "Alex T", HomeGroupId = 1, IsGsr = true, MobileNumber = "07700900001" },
			new Member { Id = 102, AnonymousName = "Bea", IntergroupPositionId = 11, IntergroupPositionRotation = "2027-01-31" },
			new Member { Id = -500, AnonymousName = "New here", HomeGroupId = 1, IsGsr = true });
		db.SaveChanges();
	}

	public void Dispose() => _db.Dispose();

	private async Task<Member?> MemberAsync(int id)
	{
		await using var db = _db.CreateDbContext();
		return await db.Members.AsNoTracking().SingleOrDefaultAsync(m => m.Id == id, TestContext.Current.CancellationToken);
	}

	[Fact]
	public async Task ANewGsrIsTemporaryAndTrimmed()
	{
		var added = await _editor.AddGsrAsync(2, new MemberDetails(" Cy ", " 07700900002 ", " cy@example.com "), TestContext.Current.CancellationToken);

		var saved = await MemberAsync(added.Id);
		Assert.True(saved!.IsTemporary);
		Assert.Equal(
			("Cy", "07700900002", "cy@example.com", 2, true, (int?)null),
			(saved.AnonymousName, saved.MobileNumber, saved.PersonalEmail, saved.HomeGroupId, saved.IsGsr, saved.IntergroupPositionId));
	}

	[Fact]
	public async Task ANewHolderHasTheirRotationAndIsNoGsr()
	{
		var added = await _editor.AddHolderAsync(12, new MemberDetails("Dee", null, null), new DateTime(2027, 3, 4), TestContext.Current.CancellationToken);

		var saved = await MemberAsync(added.Id);
		Assert.True(saved!.IsTemporary);
		Assert.Equal((12, "2027-03-04", false, (int?)null), (saved.IntergroupPositionId, saved.IntergroupPositionRotation, saved.IsGsr, saved.HomeGroupId));
	}

	[Fact]
	public async Task ChangingDetailsLeavesTheRotationAloneUnlessOneIsGiven()
	{
		var details = new MemberDetails("Bea W", "07700900003", null);

		await _editor.UpdateAsync(102, details, ct: TestContext.Current.CancellationToken);
		var first = await MemberAsync(102);
		await _editor.UpdateAsync(102, details, new DateTime(2028, 2, 1), TestContext.Current.CancellationToken);
		var second = await MemberAsync(102);

		Assert.Equal(("Bea W", "07700900003", "2027-01-31"), (first!.AnonymousName, first.MobileNumber, first.IntergroupPositionRotation));
		Assert.Equal((11, "2028-02-01"), (second!.IntergroupPositionId, second.IntergroupPositionRotation));
	}

	[Fact]
	public async Task RemovingAGsrKeepsTheMemberButDeletesOneUnityNeverHad()
	{
		var deleted = await _editor.RemoveGsrsAsync([101, -500, 999], TestContext.Current.CancellationToken);

		Assert.Equal([-500], deleted);
		Assert.Null(await MemberAsync(-500));
		var kept = await MemberAsync(101);
		Assert.Equal((false, 1), (kept!.IsGsr, kept.HomeGroupId));
	}

	[Fact]
	public async Task RemovingAHolderClearsThePositionAndRotation()
	{
		var deleted = await _editor.RemoveHoldersAsync([102], TestContext.Current.CancellationToken);

		Assert.Empty(deleted);
		var kept = await MemberAsync(102);
		Assert.Equal((null, null), (kept!.IntergroupPositionId, kept.IntergroupPositionRotation));
	}

	[Fact]
	public async Task AMoveSetsEveryPartOfThePlacement()
	{
		Assert.True(await _editor.MoveAsync(101, new MemberPlacement(2, false, 12, "2027-06-01"), TestContext.Current.CancellationToken));

		var moved = await MemberAsync(101);
		Assert.Equal(
			(2, false, 12, "2027-06-01"),
			(moved!.HomeGroupId, moved.IsGsr, moved.IntergroupPositionId, moved.IntergroupPositionRotation));
	}

	[Fact]
	public async Task AMemberNoLongerHeldIsReportedNotAdded()
	{
		Assert.Null(await _editor.UpdateAsync(999, new MemberDetails("X", null, null), ct: TestContext.Current.CancellationToken));
		Assert.False(await _editor.MoveAsync(999, new MemberPlacement(1, false, null, null), TestContext.Current.CancellationToken));
		Assert.Null(await MemberAsync(999));
	}

	[Fact]
	public async Task NamesCoverEveryMember()
	{
		var names = await _editor.GetNamesAsync(TestContext.Current.CancellationToken);

		Assert.Equal([(-500, "New here"), (101, "Alex T"), (102, "Bea")], names.OrderBy(n => n.Id));
	}

	[Fact]
	public async Task ANewMeetingStartsWithNothingRegisteredAndAPurgeLeavesNothing()
	{
		var records = new LocalRecords(_db);
		await using var db = _db.CreateDbContext();
		await db.Groups.ExecuteUpdateAsync(s => s.SetProperty(g => g.Registered, true), TestContext.Current.CancellationToken);
		await db.Positions.ExecuteUpdateAsync(s => s.SetProperty(p => p.Registered, true), TestContext.Current.CancellationToken);

		await records.ClearRegisteredAsync(TestContext.Current.CancellationToken);
		Assert.False(await db.Groups.AnyAsync(g => g.Registered, TestContext.Current.CancellationToken));
		Assert.False(await db.Positions.AnyAsync(p => p.Registered, TestContext.Current.CancellationToken));
		Assert.Equal(3, await db.Members.CountAsync(TestContext.Current.CancellationToken));

		await records.PurgeAsync(TestContext.Current.CancellationToken);
		Assert.Equal(0, await db.Members.CountAsync(TestContext.Current.CancellationToken) + await db.Groups.CountAsync(TestContext.Current.CancellationToken));
	}
}
