using Microsoft.EntityFrameworkCore;
using Serilog;
using TheBleedingDeacons.Intergroup.Register.Support;
using TheBleedingDeacons.Unity.Client;
using TheBleedingDeacons.Unity.Intergroup.Data;
using TheBleedingDeacons.Unity.Intergroup.Services;
using TheBleedingDeacons.Unity.Models;
using EntitySnapshot = TheBleedingDeacons.Unity.Intergroup.Entities.EntitySnapshot;
using Member = TheBleedingDeacons.Unity.Intergroup.Entities.Member;

namespace TheBleedingDeacons.Intergroup.Register.Services.Upload;

/// <summary>
/// The first stage: creates on Unity the members added on the tablet, which
/// hold temporary, negative IDs until it answers.
/// </summary>
internal static class MemberCreates
{
	// The upload's own context, whichever stage is speaking, so its log lines stay together.
	private static readonly ILogger Logger = AppLogger.ForContext<ReconciliationService>();

	/// <returns>The members there were to create, as they stood before.</returns>
	public static async Task<List<Member>> SendAsync(UploadRun run, IMemberWriter unity, CancellationToken ct)
	{
		var db = run.Db;

		var newMembers = await db.Members
			.Where(m => m.Id < 0)
			.Include(m => m.HomeGroup)
			.Include(m => m.IntergroupPosition)
			.AsNoTracking()
			.ToListAsync(ct);

		// Only report this phase when there's something to do — an empty
		// loop would flash through the UI for no reason and break the
		// determinate progress bar's "x of N" continuity.
		if (newMembers.Count > 0)
		{
			run.Progress?.Report(new SyncProgress(
				SyncStage.PushCreates,
				newMembers.Count == 1
					? "Creating 1 new member…"
					: $"Creating {newMembers.Count} new members…",
				Current: 0,
				Total: newMembers.Count));
		}

		int createIndex = 0;
		foreach (var member in newMembers)
		{
			createIndex++;
			run.Progress?.Report(new SyncProgress(
				SyncStage.PushCreates,
				$"Creating member: {member.AnonymousName}",
				Current: createIndex,
				Total: newMembers.Count));

			try
			{
				var request = new CreateMemberRequest
				{
					AnonymousName = member.AnonymousName,
					PersonalEmail = member.PersonalEmail,
					MobileNumber = member.MobileNumber,
					HomeGroupId = member.HomeGroupId,
					IsGsr = member.IsGsr,
					IntergroupPositionId = member.IntergroupPositionId,
					IntergroupPositionRotation = member.IntergroupPositionRotation,
				};

				var response = await unity.CreateMemberAsync(request, ct);
				if (response.Success && response.Data != null)
				{
					run.RealIds[member.Id] = response.Data.Id;
					run.CreatedMembers++;
					Logger.Information(
						"Created member {Name} on Unity: temp {TempId} → real {RealId}",
						member.AnonymousName, member.Id, response.Data.Id);

					if (await AdoptRealIdAsync(db, member.Id, response.Data.Id, ct))
						run.Adopted.Add(member.Id);
				}
				else
				{
					// Create-failure is an error, not a warning: it both fails
					// to push the new member AND blocks every dependent
					// registration later. Bumping ApiErrors keeps the
					// registration event log alive so the next ReconcileAsync
					// run can retry the create (member is still in the local
					// DB with a negative ID) plus its dependent registrations.
					run.ApiErrors++;
					run.FailedCreates.Add(member.Id);
					Logger.Error(
						"Failed to create member {Name} on Unity (temp ID {TempId}): {ApiFailure}. StatusCode={StatusCode}, ErrorCode={ErrorCode}, Error={Error}. Dependent registrations in Phase 3 will be skipped and retried on the next sync.",
						member.AnonymousName,
						member.Id,
						UnityAnswers.FormatApiFailure(response),
						response.StatusCode,
						response.Error?.Code,
						response.Error?.Message);
				}
			}
			catch (Exception ex)
			{
				// Same reasoning as above: an exception here also leaves the
				// member uncreated, so register it as a failed-create so
				// registration doesn't try to use the negative ID.
				run.ApiErrors++;
				run.FailedCreates.Add(member.Id);
				Logger.Error(ex, "Exception creating member {Name} on Unity (temp ID {TempId}). Dependent registrations in Phase 3 will be skipped and retried on the next sync.", member.AnonymousName, member.Id);
			}
		}

		return newMembers;
	}

	/// <summary>
	/// Gives a member Unity has just created the ID Unity gave it, in the
	/// local row, and records in the snapshot what Unity now holds for it:
	/// everything the create sent, and no consent yet. So a later attempt
	/// treats it as an existing member — nothing to create, only what has
	/// changed since to send — instead of creating it a second time.
	///
	/// <para>Safe to rewrite the key: nothing in the replica refers to a
	/// member by ID. The member points at its group and position, not the
	/// other way round. The ID change and the snapshot row are one
	/// transaction, so a failure leaves the temporary member exactly as it
	/// was, and false is returned: that attempt carries on with the ID in
	/// memory, as it always did.</para>
	/// </summary>
	private static async Task<bool> AdoptRealIdAsync(UnityDbContext db, int tempId, int realId, CancellationToken ct)
	{
		try
		{
			if (await db.Members.AsNoTracking().AnyAsync(m => m.Id == realId, ct))
			{
				Logger.Error(
					"Unity created member {RealId} for temp {TempId}, but the tablet already holds a member with that ID; keeping the temporary ID",
					realId, tempId);
				return false;
			}

			await using var transaction = await db.Database.BeginTransactionAsync(ct);

			var moved = await db.Database.ExecuteSqlInterpolatedAsync(
				$"UPDATE Members SET Id = {realId} WHERE Id = {tempId}", ct);
			if (moved != 1)
			{
				await transaction.RollbackAsync(ct);
				Logger.Error("Could not give temp member {TempId} its Unity ID {RealId}: {Rows} row(s) matched", tempId, realId, moved);
				return false;
			}

			// The member as it now stands, without navigations — the shape
			// SnapshotService.CaptureAsync records — and without consent,
			// which Unity does not have until the consent stage sends it.
			var created = await db.Members.AsNoTracking().SingleAsync(m => m.Id == realId, ct);
			created.GdprAccepted = null;
			created.GdprAcceptedAt = null;
			created.GdprAcceptanceVersion = null;
			created.GdprAcceptanceMethod = null;
			created.GdprAcceptanceStatement = null;
			created.GdprAcceptancePolicyId = null;

			db.SuppressUpdatedStamp = true;
			try
			{
				db.EntitySnapshots.Add(new EntitySnapshot
				{
					EntityType = "Member",
					EntityKey = realId,
					JsonData = SnapshotService.Serialise(created),
					SnapshotUtc = DateTime.UtcNow,
				});
				await db.SaveChangesAsync(ct);
			}
			finally
			{
				db.SuppressUpdatedStamp = false;
			}

			await transaction.CommitAsync(ct);
			return true;
		}
		catch (Exception ex)
		{
			Logger.Error(ex, "Could not give temp member {TempId} its Unity ID {RealId}; keeping the temporary ID for this attempt", tempId, realId);
			return false;
		}
		finally
		{
			// Whatever the context was tracking under the temporary ID is
			// stale now, or the snapshot row is; read afresh from here on.
			db.ChangeTracker.Clear();
		}
	}
}
