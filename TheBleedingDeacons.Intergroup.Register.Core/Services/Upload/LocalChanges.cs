using Microsoft.EntityFrameworkCore;
using TheBleedingDeacons.Unity.Intergroup.Data;
using TheBleedingDeacons.Unity.Intergroup.Services;
using Group = TheBleedingDeacons.Unity.Intergroup.Entities.Group;
using Member = TheBleedingDeacons.Unity.Intergroup.Entities.Member;
using Position = TheBleedingDeacons.Unity.Intergroup.Entities.Position;

namespace TheBleedingDeacons.Intergroup.Register.Services.Upload;

/// <summary>
/// Finds what has changed on the tablet since the snapshot was taken.
///
/// Each method is handed the upload's own database context, so that they all
/// see the same local state.
/// </summary>
internal sealed class LocalChanges(SnapshotService snapshotService)
{
	/// <summary>
	/// Sentinel key written into the modified-members "changed properties"
	/// set to indicate that one or more of the five GDPR compliance fields
	/// differs from the snapshot. Not a real property name on
	/// <see cref="Member"/>; chosen so it can never collide with a
	/// <c>nameof(Member.X)</c> result.
	/// </summary>
	internal const string GdprComplianceKey = "__gdpr_compliance__";

	/// <summary>
	/// Returns members that existed in the snapshot but have been modified
	/// locally, along with the names of the properties that changed.
	/// </summary>
	public async Task<List<(Member Member, HashSet<string> ChangedProperties)>>
		DetectModifiedMembersAsync(UnityDbContext db, CancellationToken ct)
	{
		var snapshots = await snapshotService.GetSnapshotsAsync("Member", ct);
		var snapshotMap = snapshots.ToDictionary(
			s => s.EntityKey,
			s => SnapshotService.Deserialise<Member>(s));

		var currentMembers = await db.Members.AsNoTracking().ToListAsync(ct);
		var result = new List<(Member, HashSet<string>)>();

		foreach (var member in currentMembers)
		{
			if (!snapshotMap.TryGetValue(member.Id, out var original) || original == null)
				continue;

			var changed = new HashSet<string>(StringComparer.Ordinal);

			if (original.AnonymousName != member.AnonymousName) changed.Add(nameof(Member.AnonymousName));
			if (original.PrivateName != member.PrivateName) changed.Add(nameof(Member.PrivateName));
			if (original.Email != member.Email) changed.Add(nameof(Member.Email));
			if (original.PersonalEmail != member.PersonalEmail) changed.Add(nameof(Member.PersonalEmail));
			if (original.MobileNumber != member.MobileNumber) changed.Add(nameof(Member.MobileNumber));
			if (original.IsGsr != member.IsGsr) changed.Add(nameof(Member.IsGsr));
			if (original.HomeGroupId != member.HomeGroupId) changed.Add(nameof(Member.HomeGroupId));
			if (original.IntergroupPositionId != member.IntergroupPositionId) changed.Add(nameof(Member.IntergroupPositionId));
			if (original.IntergroupPositionRotation != member.IntergroupPositionRotation) changed.Add(nameof(Member.IntergroupPositionRotation));

			// Treat the GDPR fields as a single unit: any field
			// difference flags the synthetic key "GdprCompliance",
			// because they're pushed via the dedicated compliance
			// endpoint as one atomic action rather than via the general
			// member-update endpoint. If we mapped each field to a
			// nameof key the push phase would have to OR them together
			// anyway, and getting that wrong would silently drop
			// changes — better to centralise the union here.
			//
			// GdprAcceptancePolicyId is included even though it isn't
			// returned in server responses (the server only echoes the
			// resolved statement back, not the id it resolved). It can
			// still differ between snapshot and current state when a
			// local acceptance has just been recorded against a freshly
			// synced policy id, and that delta is exactly what triggers
			// the push that informs the server.
			if (original.GdprAccepted != member.GdprAccepted
				|| original.GdprAcceptedAt != member.GdprAcceptedAt
				|| original.GdprAcceptanceVersion != member.GdprAcceptanceVersion
				|| original.GdprAcceptanceMethod != member.GdprAcceptanceMethod
				|| original.GdprAcceptanceStatement != member.GdprAcceptanceStatement
				|| original.GdprAcceptancePolicyId != member.GdprAcceptancePolicyId)
			{
				changed.Add(GdprComplianceKey);
			}

			if (changed.Count > 0)
				result.Add((member, changed));
		}

		return result;
	}

	/// <summary>
	/// Returns groups whose <c>Registered</c> flag changed since the snapshot.
	/// </summary>
	public async Task<List<(Group Group, bool Registered)>>
		DetectGroupRegistrationChangesAsync(UnityDbContext db, CancellationToken ct)
	{
		var snapshots = await snapshotService.GetSnapshotsAsync("Group", ct);
		var snapshotMap = snapshots.ToDictionary(
			s => s.EntityKey,
			s => SnapshotService.Deserialise<Group>(s));

		var currentGroups = await db.Groups.AsNoTracking().ToListAsync(ct);
		var result = new List<(Group, bool)>();

		foreach (var group in currentGroups)
		{
			if (!snapshotMap.TryGetValue(group.Id, out var original) || original == null)
				continue;

			if (original.Registered != group.Registered)
				result.Add((group, group.Registered));
		}

		return result;
	}

	/// <summary>
	/// Returns positions whose <c>Registered</c> flag changed since the snapshot.
	/// </summary>
	public async Task<List<(Position Position, bool Registered)>>
		DetectPositionRegistrationChangesAsync(UnityDbContext db, CancellationToken ct)
	{
		var snapshots = await snapshotService.GetSnapshotsAsync("Position", ct);
		var snapshotMap = snapshots.ToDictionary(
			s => s.EntityKey,
			s => SnapshotService.Deserialise<Position>(s));

		var currentPositions = await db.Positions.AsNoTracking().ToListAsync(ct);
		var result = new List<(Position, bool)>();

		foreach (var position in currentPositions)
		{
			if (!snapshotMap.TryGetValue(position.Id, out var original) || original == null)
				continue;

			if (original.Registered != position.Registered)
				result.Add((position, position.Registered));
		}

		return result;
	}
}
