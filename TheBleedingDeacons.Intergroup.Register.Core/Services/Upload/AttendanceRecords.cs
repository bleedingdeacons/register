using Microsoft.EntityFrameworkCore;
using Serilog;
using TheBleedingDeacons.Intergroup.Register.Support;
using TheBleedingDeacons.Unity.Client;
using TheBleedingDeacons.Unity.Intergroup.Services;
using Group = TheBleedingDeacons.Unity.Intergroup.Entities.Group;
using Member = TheBleedingDeacons.Unity.Intergroup.Entities.Member;
using Position = TheBleedingDeacons.Unity.Intergroup.Entities.Position;

namespace TheBleedingDeacons.Intergroup.Register.Services.Upload;

/// <summary>
/// The last stage: registers and unregisters groups and officers at the
/// meeting. By now every member created has a real ID to do it under.
/// </summary>
internal sealed class AttendanceRecords(LocalChanges changes)
{
	// The upload's own context, whichever stage is speaking, so its log lines stay together.
	private static readonly ILogger Logger = AppLogger.ForContext<ReconciliationService>();

	public async Task SendAsync(UploadRun run, int meetingId, IAttendanceWriter unity, CancellationToken ct)
	{
		// Detect both kinds of registration change up-front so we
		// can quote a single combined total to the UI. From the
		// user's point of view "registering attendance" is one
		// step regardless of whether each item is a group or an
		// officer, and a single bar that fills smoothly across the
		// whole phase reads more naturally than two short bars.
		var groupChanges = await changes.DetectGroupRegistrationChangesAsync(run.Db, ct);
		var positionChanges = await changes.DetectPositionRegistrationChangesAsync(run.Db, ct);
		int registrationTotal = groupChanges.Count + positionChanges.Count;

		if (registrationTotal > 0)
		{
			run.Progress?.Report(new SyncProgress(
				SyncStage.PushRegistrations,
				registrationTotal == 1
					? "Pushing 1 registration…"
					: $"Pushing {registrationTotal} registrations…",
				Current: 0,
				Total: registrationTotal));
		}

		await SendGroupsAsync(run, meetingId, groupChanges, registrationTotal, unity, ct);
		await SendOfficersAsync(run, meetingId, positionChanges, registrationTotal, unity, ct);
	}

	/// <summary>
	/// The GSR a group's registration is sent under. A group may have
	/// several, and the database hands them back in no promised order, so
	/// without a rule the same group could be registered under a different
	/// member on each tablet or each sync. The rule: one already on Unity
	/// before one still to be created, then the lowest id. One whose create
	/// failed this sync is passed over while another can stand, so the
	/// registration is not held back for it; if none can, it is still
	/// returned and the caller skips the registration until the next sync.
	/// </summary>
	internal static Member? ChooseGsr(IEnumerable<Member> gsrs, IReadOnlySet<int> failedCreates) =>
		gsrs
			.OrderBy(m => failedCreates.Contains(m.Id))
			.ThenBy(m => m.Id < 0)
			.ThenBy(m => m.Id < 0 ? -m.Id : m.Id)
			.FirstOrDefault();

	private static async Task SendGroupsAsync(
		UploadRun run,
		int meetingId,
		List<(Group Group, bool Registered)> groupChanges,
		int registrationTotal,
		IAttendanceWriter unity,
		CancellationToken ct)
	{
		var db = run.Db;
		int registrationIndex = 0;

		foreach (var (group, registered) in groupChanges)
		{
			registrationIndex++;
			run.Progress?.Report(new SyncProgress(
				SyncStage.PushRegistrations,
				registered
					? $"Registering group: {group.Name}"
					: $"Unregistering group: {group.Name}",
				Current: registrationIndex,
				Total: registrationTotal));

			try
			{
				if (registered)
				{
					// Find the GSR for this group — resolve temp IDs
					var gsr = ChooseGsr(
						await db.Members
							.Where(m => m.HomeGroupId == group.Id && m.IsGsr)
							.ToListAsync(ct),
						run.FailedCreates);

					var gsrName = gsr?.AnonymousName ?? string.Empty;
					var gsrFound = gsr != null;
					var gsrTempId = gsr?.Id ?? 0;
					var memberIdResolvedFromTempId = false;
					var memberId = 0;
					if (gsr != null)
					{
						if (run.RealIds.TryGetValue(gsr.Id, out var realId))
						{
							memberId = realId;
							memberIdResolvedFromTempId = true;
						}
						else
						{
							memberId = gsr.Id;
						}
					}

					// If this GSR is a still-uncreated temp member whose
					// CreateMemberAsync failed, sending the
					// negative temp ID to Unity would just produce a
					// follow-on HTTP 400. Skip the registration and
					// preserve ApiErrors from the create failure so the
					// event log survives — both the create AND this
					// registration will be retried on the next sync.
					// We do NOT increment ApiErrors here: the underlying
					// error was already counted then, and counting
					// it twice would inflate the failure metric.
					if (gsr != null && run.FailedCreates.Contains(gsr.Id))
					{
						Logger.Information(
							"Skipping group registration for {Name} (ID={Id}): GSR {GsrName} (temp ID {GsrTempId}) failed to create on Unity in Phase 1. Will retry on next sync.",
							group.Name, group.Id, gsrName, gsrTempId);
						continue;
					}

					Logger.Debug(
						"Registering group on Unity — POST params: " +
						"MeetingId={MeetingId}, GroupId={GroupId}, GroupName={GroupName}, " +
						"MemberId={MemberId}, GsrName={GsrName}, GsrProxy={GsrProxy}, GsrProxyName={GsrProxyName}, " +
						"GsrFound={GsrFound}, GsrTempId={GsrTempId}, MemberIdResolvedFromTempId={MemberIdResolvedFromTempId}",
						meetingId, group.Id, group.Name,
						memberId, gsrName, group.GsrProxy, group.GsrProxyName ?? string.Empty,
						gsrFound, gsrTempId, memberIdResolvedFromTempId);

					var response = await unity.RegisterGroupAsync(
						meetingId, group.Id, memberId, gsrName,
						gsrProxy: group.GsrProxy, gsrProxyName: group.GsrProxyName, ct);

					if (response.Success)
					{
						run.RegisteredGroups++;
						Logger.Information("Registered group {Name} (ID={Id}) on Unity", group.Name, group.Id);
					}
					else if (UnityAnswers.IsAlreadyRegisteredError(response))
					{
						run.RegisteredGroups++;
						Logger.Information("Group {Name} (ID={Id}) was already registered on Unity — treating as success",
							group.Name, group.Id);
					}
					else
					{
						run.ApiErrors++;
						Logger.Error(
							"Failed to register group {Id} ({Name}): {ApiFailure}. " +
							"StatusCode={StatusCode}, ErrorCode={ErrorCode}, Error={Error}. " +
							"POST params: MeetingId={MeetingId}, GroupId={GroupId}, MemberId={MemberId}, " +
							"GsrName={GsrName}, GsrProxy={GsrProxy}, GsrProxyName={GsrProxyName}, " +
							"GsrFound={GsrFound}, GsrTempId={GsrTempId}, MemberIdResolvedFromTempId={MemberIdResolvedFromTempId}",
							group.Id, group.Name,
							UnityAnswers.FormatApiFailure(response),
							response.StatusCode,
							response.Error?.Code,
							response.Error?.Message,
							meetingId, group.Id, memberId,
							gsrName, group.GsrProxy, group.GsrProxyName ?? string.Empty,
							gsrFound, gsrTempId, memberIdResolvedFromTempId);
					}
				}
				else
				{
					var response = await unity.UnregisterGroupAsync(meetingId, group.Id, ct);
					if (response.Success)
					{
						run.UnregisteredGroups++;
						Logger.Information("Unregistered group {Name} (ID={Id}) on Unity", group.Name, group.Id);
					}
					else
					{
						run.ApiErrors++;
						Logger.Error(
							"Failed to unregister group {Id}: {ApiFailure}. StatusCode={StatusCode}, ErrorCode={ErrorCode}, Error={Error}",
							group.Id,
							UnityAnswers.FormatApiFailure(response),
							response.StatusCode,
							response.Error?.Code,
							response.Error?.Message);
					}
				}
			}
			catch (Exception ex)
			{
				run.ApiErrors++;
				Logger.Error(ex, "Exception processing group registration for {Id}", group.Id);
			}
		}
	}

	private static async Task SendOfficersAsync(
		UploadRun run,
		int meetingId,
		List<(Position Position, bool Registered)> positionChanges,
		int registrationTotal,
		IAttendanceWriter unity,
		CancellationToken ct)
	{
		var db = run.Db;

		// Carries on from the groups, for the one bar both fill.
		int registrationIndex = registrationTotal - positionChanges.Count;

		foreach (var (position, registered) in positionChanges)
		{
			registrationIndex++;
			var positionLabel = position.ShortDescription ?? position.LongName ?? $"#{position.Id}";
			run.Progress?.Report(new SyncProgress(
				SyncStage.PushRegistrations,
				registered
					? $"Registering officer: {positionLabel}"
					: $"Unregistering officer: {positionLabel}",
				Current: registrationIndex,
				Total: registrationTotal));

			try
			{
				// Find the holder for this position — resolve temp IDs
				var holder = await db.Members
					.Where(m => m.IntergroupPositionId == position.Id)
					.FirstOrDefaultAsync(ct);

				if (registered)
				{
					if (holder == null)
					{
						Logger.Warning("Position {Name} registered but has no holder — skipping API call",
							position.ShortDescription);
						continue;
					}

					// If the holder is a still-uncreated temp member whose
					// CreateMemberAsync failed, sending the
					// negative temp ID to Unity would just produce a
					// follow-on HTTP 400. Skip the registration; both
					// the create AND this registration will be retried
					// on the next sync. Same rationale as the group
					// case — ApiErrors is NOT incremented here.
					if (run.FailedCreates.Contains(holder.Id))
					{
						Logger.Information(
							"Skipping officer registration for position {Position}: holder {HolderName} (temp ID {HolderTempId}) failed to create on Unity in Phase 1. Will retry on next sync.",
							positionLabel, holder.AnonymousName, holder.Id);
						continue;
					}

					var officerId = run.RealIds.TryGetValue(holder.Id, out var realId) ? realId : holder.Id;
					var officerName = holder.AnonymousName;
					var positionName = position.ShortDescription ?? position.LongName ?? string.Empty;

					var response = await unity.RegisterOfficerAsync(
						meetingId, officerId, positionName, officerName, ct);

					if (response.Success)
					{
						run.RegisteredPositions++;
						Logger.Information("Registered officer {Name} for position {Position} on Unity",
							officerName, positionName);
					}
					else if (UnityAnswers.IsAlreadyRegisteredError(response))
					{
						run.RegisteredPositions++;
						Logger.Information("Officer {Name} for position {Position} was already registered on Unity — treating as success",
							officerName, positionName);
					}
					else
					{
						run.ApiErrors++;
						Logger.Error(
							"Failed to register officer for position {Id}: {ApiFailure}. StatusCode={StatusCode}, ErrorCode={ErrorCode}, Error={Error}",
							position.Id,
							UnityAnswers.FormatApiFailure(response),
							response.StatusCode,
							response.Error?.Code,
							response.Error?.Message);
					}
				}
				else
				{
					if (holder == null) continue;

					var officerId = run.RealIds.TryGetValue(holder.Id, out var realId) ? realId : holder.Id;

					var response = await unity.UnregisterOfficerAsync(meetingId, officerId, ct);
					if (response.Success)
					{
						run.UnregisteredPositions++;
						Logger.Information("Unregistered officer {Id} on Unity", officerId);
					}
					else
					{
						run.ApiErrors++;
						Logger.Error(
							"Failed to unregister officer {Id}: {ApiFailure}. StatusCode={StatusCode}, ErrorCode={ErrorCode}, Error={Error}",
							officerId,
							UnityAnswers.FormatApiFailure(response),
							response.StatusCode,
							response.Error?.Code,
							response.Error?.Message);
					}
				}
			}
			catch (Exception ex)
			{
				run.ApiErrors++;
				Logger.Error(ex, "Exception processing position registration for {Id}", position.Id);
			}
		}
	}
}
