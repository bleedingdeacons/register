using Microsoft.EntityFrameworkCore;
using Serilog;
using TheBleedingDeacons.Intergroup.Register.Services.Interfaces;
using TheBleedingDeacons.Intergroup.Register.Services.Upload;
using TheBleedingDeacons.Intergroup.Register.Support;
using TheBleedingDeacons.Unity.Client;
using TheBleedingDeacons.Unity.Intergroup.Data;
using TheBleedingDeacons.Unity.Intergroup.Services;

namespace TheBleedingDeacons.Intergroup.Register.Services;

/// <summary>
/// Orchestrates the full local-replica lifecycle:
///
///   1. <b>Start of session</b> — caller invokes
///      <see cref="DataService.ImportWithSnapshotAsync"/>:
///      Pull everything from Unity → capture a baseline snapshot.
///
///   2. <b>During session</b> — the Register app edits entities freely.
///      Every <see cref="UnityDbContext.SaveChangesAsync"/> call stamps
///      <c>Updated = DateTime.UtcNow</c> on touched entities.
///      Registrations are additionally written to
///      <see cref="RegistrationEventLog"/> for crash durability.
///
///   3. <b>End of session / refresh</b> — <see cref="ReconcileAsync"/>:
///      Replay the event log (if any pending entries) → detect what changed
///      locally (by diffing current state against the snapshot) → push those
///      changes to the Unity API in the correct dependency order → purge
///      the event log.
///
/// <b>Dependency ordering</b>: locally-created members (negative temp IDs)
/// must be created on Unity first so a real ID is returned. That real ID
/// is then used for any subsequent registration calls that reference
/// the member.
///
/// <b>A created member is created once, however many attempts it takes.</b>
/// The real ID is written into the local row the moment Unity hands it
/// back, together with a snapshot of the member as Unity now holds it, so
/// a retry after a later refusal finds an ordinary member rather than a
/// temporary one. Before this the mapping lived only in memory, and every
/// Retry Sync after an error created each new member again — another copy
/// of their name, email and phone number on Unity each time.
///
/// <b>Durability ordering</b>: the event log is purged only AFTER a clean
/// reconcile (no API errors). If anything goes wrong the log is preserved
/// so the next attempt can replay it.
///
/// <b>Context lifetime</b>: <see cref="ReconcileAsync"/> owns a single
/// DbContext for the duration of the call — reconciliation is a unit of
/// work with a consistent view of the DB. The detect helpers receive
/// that context as a parameter rather than opening their own.
/// </summary>
public class ReconciliationService
{
	private static readonly ILogger Logger = AppLogger.ForContext<ReconciliationService>();

	private readonly SnapshotService _snapshotService;
	private readonly UnitySyncService _syncService;
	private readonly IUnitySettings _configService;
	private readonly Func<Task<IUnityWriter>> _writerFactory;
	private readonly IDbContextFactory<UnityDbContext> _dbContextFactory;
	private readonly RegistrationEventLog _eventLog;
	private readonly ComplianceEventLog _complianceLog;
	private readonly UnitySiteGuard _siteGuard;
	private readonly LocalChanges _changes;
	private readonly AttendanceRecords _attendance;

	public ReconciliationService(
		SnapshotService snapshotService,
		UnitySyncService syncService,
		IUnitySettings configService,
		Func<Task<IUnityWriter>> writerFactory,
		IDbContextFactory<UnityDbContext> dbContextFactory,
		RegistrationEventLog eventLog,
		ComplianceEventLog complianceLog,
		UnitySiteGuard siteGuard)
	{
		_snapshotService = snapshotService;
		_syncService = syncService;
		_configService = configService;
		_writerFactory = writerFactory;
		_dbContextFactory = dbContextFactory;
		_eventLog = eventLog;
		_complianceLog = complianceLog;
		_siteGuard = siteGuard;
		_changes = new LocalChanges(snapshotService);
		_attendance = new AttendanceRecords(_changes);
	}

	// =====================================================================
	// Result records
	// =====================================================================

	public record ReconcileResult(
		int CreatedMembers,
		int ModifiedMembers,
		int RegisteredGroups,
		int UnregisteredGroups,
		int RegisteredPositions,
		int UnregisteredPositions,
		int RecordedCompliance,
		int ApiErrors,
		int ApiWarnings)
	{
		/// <summary>
		/// What Unity answered and would not take: a refusal a retry cannot
		/// change. Each consent refusal is also counted in
		/// <see cref="ApiErrors"/>; each member-update refusal in
		/// <see cref="ApiWarnings"/>.
		/// </summary>
		public IReadOnlyList<ReconcileRefusal> Refusals { get; init; } = [];

		/// <summary>
		/// True when every error left is a consent record Unity refused:
		/// retrying would only be refused again, so the operator may finish
		/// anyway (see <see cref="AcceptRefusedConsentAsync"/>).
		/// </summary>
		public bool OnlyRefusedConsentRemains =>
			ApiErrors > 0 && ApiErrors == Refusals.Count(r => r.Kind == ReconcileRefusalKind.Consent);
	}

	/// <summary>What kind of change Unity refused.</summary>
	public enum ReconcileRefusalKind
	{
		/// <summary>A member's details: name, email, phone, group or position.</summary>
		MemberUpdate,

		/// <summary>An acceptance or a withdrawal of consent.</summary>
		Consent,
	}

	/// <summary>One change Unity refused, in words an operator can act on.</summary>
	/// <param name="Kind">A member update or a consent record.</param>
	/// <param name="MemberId">The member, by the id the tablet holds them under.</param>
	/// <param name="MemberName">The member's anonymous name.</param>
	/// <param name="What">What was being sent, e.g. "mobile number" or "accepted version 2.1".</param>
	/// <param name="Reason">Unity's own message.</param>
	public sealed record ReconcileRefusal(
		ReconcileRefusalKind Kind,
		int MemberId,
		string MemberName,
		string What,
		string Reason);

	// =====================================================================
	// Reconcile — detect and push
	// =====================================================================

	/// <summary>
	/// Detects all local changes since the last snapshot and pushes them
	/// to the Unity API in dependency order. Does not re-sync or
	/// re-snapshot afterwards: callers (Finish Meeting) are expected to
	/// either purge the local DB or treat the local state as terminal.
	///
	/// <para>
	/// When <paramref name="progress"/> is supplied, emits
	/// <see cref="SyncProgress"/> updates at every phase boundary and on a
	/// per-item basis during the API push loops. Pass <c>null</c> to run
	/// without reporting (e.g. during a headless retry).
	/// </para>
	/// </summary>
	public async Task<ReconcileResult> ReconcileAsync(
		CancellationToken ct = default,
		IProgress<SyncProgress>? progress = null)
	{
		// Before anything is replayed, detected or sent: the records came
		// from one Unity site, and Freedom may since have pointed the
		// tablet at another. Refused, the logs and replica stay as they
		// are for whichever way the operator resolves it. See UnitySiteGuard.
		await _siteGuard.EnsureCanSendAsync().ConfigureAwait(false);

		// One context for the whole reconcile — detect / push / stamp
		// all share a consistent view of local state.
		await using var db = await _dbContextFactory.CreateDbContextAsync(ct);

		await ReplayLogsAsync(db, progress, ct);

		var hasSnapshot = await _snapshotService.HasSnapshotAsync(ct);
		if (!hasSnapshot)
		{
			Logger.Warning("ReconcileAsync: no snapshot exists — performing plain sync + snapshot");
			await _syncService.SyncAsync(ct, progress);
			await _snapshotService.CaptureAsync(ct, progress);
			return new ReconcileResult(0, 0, 0, 0, 0, 0, 0, 0, 0);
		}

		// Asked for once, so that members, consent and attendance all go to the
		// same site even if the settings change while this runs.
		var unity = await _writerFactory();

		var run = new UploadRun(db, progress);

		// The order matters: a member has to exist on Unity before anything
		// can be registered under them.
		var newMembers = await MemberCreates.SendAsync(run, unity, ct);

		progress?.Report(new SyncProgress(
			SyncStage.DetectingChanges,
			"Detecting local changes…"));
		var modifiedMembers = await _changes.DetectModifiedMembersAsync(db, ct);

		await MemberUpdates.SendAsync(run, modifiedMembers, unity, ct);
		await ConsentRecords.SendAsync(run, newMembers, modifiedMembers, unity, ct);

		var config = await _configService.LoadUnityConfigurationAsync();
		if (config.ActiveIntergroupMeetingId is { } meetingId)
			await _attendance.SendAsync(run, meetingId, unity, ct);
		else
			Logger.Information("No active intergroup meeting set — skipping registration push");

		// No re-sync from Unity and no new snapshot: Finish Meeting is followed by Purge, which
		// wipes the local DB anyway, so pulling fresh state down from
		// Unity and snapshotting it would only be discarded seconds
		// later. The push counts collected above are the only numbers
		// the caller needs, and the event-log purge below depends only
		// on ApiErrors, not on a successful re-sync.
		if (run.ApiErrors == 0)
		{
			await PurgeLogsAsync(ct);
		}
		else
		{
			Logger.Warning(
				"Reconciliation had {Errors} API error(s) — keeping event logs for next reconcile attempt",
				run.ApiErrors);
		}

		Logger.Information(
			"Reconciliation complete: {Created} created, {Modified} modified, " +
			"{RegGroups} groups registered, {UnregGroups} unregistered, " +
			"{RegPos} positions registered, {UnregPos} unregistered, " +
			"{Compliance} compliance recorded, " +
			"{Errors} API errors, {Warnings} API warnings",
			run.CreatedMembers, run.ModifiedMembers,
			run.RegisteredGroups, run.UnregisteredGroups,
			run.RegisteredPositions, run.UnregisteredPositions,
			run.RecordedCompliance,
			run.ApiErrors, run.ApiWarnings);

		progress?.Report(new SyncProgress(SyncStage.Complete, "Done"));

		return run.ToResult();
	}

	private async Task ReplayLogsAsync(UnityDbContext db, IProgress<SyncProgress>? progress, CancellationToken ct)
	{
		// If the DB was lost or corrupted between a registration and now,
		// this rebuilds the Registered flags so the snapshot diff below
		// will detect them exactly as if the user had just made the
		// changes in the current session. No-op when the log is empty.
		if (_eventLog.HasPendingEntries())
		{
			progress?.Report(new SyncProgress(
				SyncStage.ReplayingLog,
				"Replaying registration log…"));

			Logger.Information("ReconcileAsync: registration log has pending entries — replaying before diff");
			var replay = await _eventLog.ReplayIntoDatabaseAsync(db, ct);
			Logger.Information(
				"Replay applied {Groups} group(s), {Positions} position(s); {Missing} skipped (entity not in DB)",
				replay.GroupsApplied, replay.PositionsApplied, replay.MissingEntities);
		}

		// Same dance for the compliance log — independent of attendance,
		// so a reconcile that finds only one of the two log files will
		// still replay correctly. The order between the two doesn't
		// matter (different fields, no shared keys), but doing
		// registration first matches the order the data was originally
		// written if both logs received entries in the same session.
		if (_complianceLog.HasPendingEntries())
		{
			progress?.Report(new SyncProgress(
				SyncStage.ReplayingLog,
				"Replaying compliance log…"));

			Logger.Information("ReconcileAsync: compliance log has pending entries — replaying before diff");
			var replay = await _complianceLog.ReplayIntoDatabaseAsync(db, ct);
			Logger.Information(
				"Compliance replay applied {Applied} member(s); {Missing} skipped (not in DB)",
				replay.Applied, replay.MissingEntities);
		}
	}

	private async Task PurgeLogsAsync(CancellationToken ct)
	{
		try
		{
			await _eventLog.PurgeAsync(ct);
		}
		catch (Exception ex)
		{
			Logger.Error(ex, "Reconciliation succeeded but failed to purge registration log");
		}

		// Compliance log purges independently — a registration-log
		// purge failure shouldn't keep the compliance log alive
		// (and vice versa). Each is loud-failed via its own catch.
		try
		{
			await _complianceLog.PurgeAsync(ct);
		}
		catch (Exception ex)
		{
			Logger.Error(ex, "Reconciliation succeeded but failed to purge compliance log");
		}
	}

	/// <summary>
	/// Finish anyway, when the only thing stopping a finish is consent
	/// Unity refuses: the compliance log is archived on the tablet, not
	/// deleted, so the acceptance or withdrawal is still on record
	/// somewhere, and the registration log — everything in it was sent —
	/// is purged as a clean finish would have.
	/// </summary>
	/// <param name="result">The reconcile that was refused. Anything but
	/// refused consent left in it is refused here, since a retry could
	/// still fix that.</param>
	/// <returns>Where the compliance log was archived; null if there was none.</returns>
	public async Task<string?> AcceptRefusedConsentAsync(ReconcileResult result, CancellationToken ct = default)
	{
		ArgumentNullException.ThrowIfNull(result);
		if (!result.OnlyRefusedConsentRemains)
		{
			throw new InvalidOperationException(
				"Only refused consent may be finished past. Retry Sync for the other errors.");
		}

		var archive = await _complianceLog.ArchiveAsync(ct).ConfigureAwait(false);
		await _eventLog.PurgeAsync(ct).ConfigureAwait(false);

		Logger.Warning(
			"Finished past {Count} consent record(s) Unity refused; compliance log archived at {Archive}",
			result.Refusals.Count(r => r.Kind == ReconcileRefusalKind.Consent),
			archive);
		return archive;
	}
}
