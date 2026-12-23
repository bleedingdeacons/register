using TheBleedingDeacons.Unity.Intergroup.Data;
using TheBleedingDeacons.Unity.Intergroup.Services;

namespace TheBleedingDeacons.Intergroup.Register.Services.Upload;

/// <summary>
/// One upload under way: what the stages share, and what they have done so far.
/// </summary>
internal sealed class UploadRun(UnityDbContext db, IProgress<SyncProgress>? progress)
{
	/// <summary>One context for the whole upload, so every stage sees the same local state.</summary>
	public UnityDbContext Db { get; } = db;

	public IProgress<SyncProgress>? Progress { get; } = progress;

	/// <summary>
	/// Maps old temporary (negative) member ID → real Unity ID
	/// </summary>
	public Dictionary<int, int> RealIds { get; } = [];

	/// <summary>
	/// Temporary (negative) member IDs whose CreateMemberAsync call failed
	/// while creating. Registering groups and officers consults this
	/// set to skip any registration that depends on a member whose creation
	/// failed, rather than blindly sending the negative temp ID to Unity
	/// (which the API rejects with HTTP 400). The temp member is preserved
	/// in the local DB so the next ReconcileAsync run will retry the
	/// create automatically — and the dependent registration along with it.
	/// </summary>
	public HashSet<int> FailedCreates { get; } = [];

	/// <summary>
	/// Temporary IDs whose real ID is now in the local row (see
	/// AdoptRealIdAsync). Their consent, if any, goes out with every
	/// other member's with the consent records, because the row now has a snapshot
	/// to differ from; only one whose adoption failed needs the
	/// new-member path there.
	/// </summary>
	public HashSet<int> Adopted { get; } = [];

	/// <summary>What Unity answered and would not take.</summary>
	public List<ReconciliationService.ReconcileRefusal> Refusals { get; } = [];

	public int CreatedMembers { get; set; }

	public int ModifiedMembers { get; set; }

	public int RegisteredGroups { get; set; }

	public int UnregisteredGroups { get; set; }

	public int RegisteredPositions { get; set; }

	public int UnregisteredPositions { get; set; }

	public int RecordedCompliance { get; set; }

	public int ApiErrors { get; set; }

	public int ApiWarnings { get; set; }

	public ReconciliationService.ReconcileResult ToResult() => new(
		CreatedMembers, ModifiedMembers,
		RegisteredGroups, UnregisteredGroups,
		RegisteredPositions, UnregisteredPositions,
		RecordedCompliance,
		ApiErrors, ApiWarnings)
	{
		Refusals = Refusals,
	};
}
