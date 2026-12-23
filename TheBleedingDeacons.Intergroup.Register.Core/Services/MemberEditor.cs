using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Serilog;
using TheBleedingDeacons.Intergroup.Register.Support;
using TheBleedingDeacons.Unity.Intergroup.Data;
using TheBleedingDeacons.Unity.Intergroup.Entities;

namespace TheBleedingDeacons.Intergroup.Register.Services;

/// <summary>A member's own details, as typed on a form.</summary>
public sealed record MemberDetails(string? Name, string? Phone, string? Email);

/// <summary>
/// Where a member is to be: a null group or position is none, and a null
/// rotation is none recorded.
/// </summary>
public sealed record MemberPlacement(int? GroupId, bool IsGsr, int? PositionId, string? Rotation);

/// <summary>
/// Adds, changes, moves and removes members in the tablet's own database, for
/// the Edit Group, Edit Position and Move Member pages.
///
/// Nothing here talks to Unity. The changes are found by comparing with the
/// snapshot, and sent, when the meeting is finished: see
/// <see cref="ReconciliationService"/>.
/// </summary>
public class MemberEditor
{
	private const string RotationFormat = "yyyy-MM-dd";

	private static readonly ILogger Logger = AppLogger.ForContext<MemberEditor>();

	private readonly IDbContextFactory<UnityDbContext> _dbContextFactory;

	public MemberEditor(IDbContextFactory<UnityDbContext> dbContextFactory) => _dbContextFactory = dbContextFactory;

	/// <summary>A rotation date as Unity stores it.</summary>
	public static string FormatRotation(DateTime date) => date.ToString(RotationFormat, CultureInfo.InvariantCulture);

	/// <summary>Every member's id and name, for refusing a name already taken.</summary>
	public async Task<List<(int Id, string Name)>> GetNamesAsync(CancellationToken ct = default)
	{
		await using var db = await _dbContextFactory.CreateDbContextAsync(ct);
		var rows = await db.Members
			.AsNoTracking()
			.Where(m => !string.IsNullOrWhiteSpace(m.AnonymousName))
			.Select(m => new { m.Id, m.AnonymousName })
			.ToListAsync(ct);

		return rows.Select(r => (r.Id, r.AnonymousName)).ToList();
	}

	/// <summary>Adds a new GSR to a group.</summary>
	public Task<Member> AddGsrAsync(int groupId, MemberDetails details, CancellationToken ct = default) =>
		AddAsync(new Member { HomeGroupId = groupId, IsGsr = true }, details, ct);

	/// <summary>Adds a new holder to a position.</summary>
	public Task<Member> AddHolderAsync(int positionId, MemberDetails details, DateTime rotation, CancellationToken ct = default) =>
		AddAsync(
			new Member { IntergroupPositionId = positionId, IntergroupPositionRotation = FormatRotation(rotation) },
			details,
			ct);

	/// <summary>Changes a member's details, and their rotation date when one is given.</summary>
	/// <returns>The member as saved; null if the tablet no longer holds them.</returns>
	public async Task<Member?> UpdateAsync(
		int memberId,
		MemberDetails details,
		DateTime? rotation = null,
		CancellationToken ct = default)
	{
		await using var db = await _dbContextFactory.CreateDbContextAsync(ct);
		var member = await db.Members.FindAsync([memberId], ct);
		if (member is null) return null;

		Apply(details, member);
		if (rotation is { } date) member.IntergroupPositionRotation = FormatRotation(date);

		await db.SaveChangesAsync(ct);
		Logger.Information("Updated member {MemberName} (ID={MemberId})", member.AnonymousName, member.Id);
		return member;
	}

	/// <summary>
	/// Stops members being GSRs. One Unity has never heard of is deleted
	/// instead, as there is nothing to tell it.
	/// </summary>
	/// <returns>The ids of the members deleted.</returns>
	public Task<IReadOnlySet<int>> RemoveGsrsAsync(IEnumerable<int> memberIds, CancellationToken ct = default) =>
		RemoveAsync(memberIds, member => member.IsGsr = false, ct);

	/// <summary>
	/// Takes members out of their position. One Unity has never heard of is
	/// deleted instead, as there is nothing to tell it.
	/// </summary>
	/// <returns>The ids of the members deleted.</returns>
	public Task<IReadOnlySet<int>> RemoveHoldersAsync(IEnumerable<int> memberIds, CancellationToken ct = default) =>
		RemoveAsync(
			memberIds,
			member =>
			{
				member.IntergroupPositionId = null;
				member.IntergroupPositionRotation = null;
			},
			ct);

	/// <summary>Moves a member to another group, position or both.</summary>
	/// <returns>False if the tablet no longer holds them.</returns>
	public async Task<bool> MoveAsync(int memberId, MemberPlacement placement, CancellationToken ct = default)
	{
		await using var db = await _dbContextFactory.CreateDbContextAsync(ct);
		var member = await db.Members.FindAsync([memberId], ct);
		if (member is null) return false;

		member.HomeGroupId = placement.GroupId;
		member.IsGsr = placement.IsGsr;
		member.IntergroupPositionId = placement.PositionId;
		member.IntergroupPositionRotation = placement.Rotation;
		await db.SaveChangesAsync(ct);
		return true;
	}

	/// <remarks>
	/// The id is a temporary, negative one, so that it cannot be one of Unity's,
	/// two tablets do not pick the same one, and <see cref="Member.IsTemporary"/>
	/// says the member is still to be created there.
	/// </remarks>
	private async Task<Member> AddAsync(Member member, MemberDetails details, CancellationToken ct)
	{
		member.Id = TemporaryIdGenerator.Next();
		Apply(details, member);

		await using var db = await _dbContextFactory.CreateDbContextAsync(ct);
		db.Members.Add(member);
		await db.SaveChangesAsync(ct);
		return member;
	}

	private async Task<IReadOnlySet<int>> RemoveAsync(IEnumerable<int> memberIds, Action<Member> clear, CancellationToken ct)
	{
		var deleted = new HashSet<int>();

		await using var db = await _dbContextFactory.CreateDbContextAsync(ct);
		foreach (var id in memberIds)
		{
			var member = await db.Members.FindAsync([id], ct);
			if (member is null) continue;

			if (member.IsTemporary)
			{
				db.Members.Remove(member);
				deleted.Add(id);
				Logger.Information("Deleting temporary member {MemberName} (ID={MemberId})", member.AnonymousName, id);
			}
			else
			{
				clear(member);
				Logger.Information("Removing member {MemberName} (ID={MemberId}) for sync", member.AnonymousName, id);
			}
		}

		await db.SaveChangesAsync(ct);
		return deleted;
	}

	private static void Apply(MemberDetails details, Member member)
	{
		member.AnonymousName = details.Name?.Trim() ?? string.Empty;
		member.MobileNumber = details.Phone?.Trim();
		member.PersonalEmail = details.Email?.Trim();
	}
}
