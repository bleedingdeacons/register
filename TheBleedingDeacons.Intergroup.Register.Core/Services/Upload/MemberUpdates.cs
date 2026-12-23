using Serilog;
using TheBleedingDeacons.Intergroup.Register.Support;
using TheBleedingDeacons.Unity.Client;
using TheBleedingDeacons.Unity.Intergroup.Services;
using TheBleedingDeacons.Unity.Models;
using Member = TheBleedingDeacons.Unity.Intergroup.Entities.Member;

namespace TheBleedingDeacons.Intergroup.Register.Services.Upload;

/// <summary>
/// The second stage: sends the details changed on members Unity already has.
/// Consent is not among them; see <see cref="ConsentRecords"/>.
/// </summary>
internal static class MemberUpdates
{
	// The upload's own context, whichever stage is speaking, so its log lines stay together.
	private static readonly ILogger Logger = AppLogger.ForContext<ReconciliationService>();

	public static async Task SendAsync(
		UploadRun run,
		List<(Member Member, HashSet<string> ChangedProperties)> modifiedMemberChanges,
		IMemberWriter unity,
		CancellationToken ct)
	{
		// Updates and compliance pushes both walk this list, so count up
		// front how many fall into each bucket. Without these counts the
		// determinate progress bar would jerk between the two phases.
		// Skipping temp members keeps the count honest — they're handled
		// when created and the loop body below also skips them.
		int updateTotal = modifiedMemberChanges.Count(c =>
			c.Member.Id >= 0 &&
			c.ChangedProperties.Any(p => p != LocalChanges.GdprComplianceKey));

		if (updateTotal > 0)
		{
			run.Progress?.Report(new SyncProgress(
				SyncStage.PushUpdates,
				updateTotal == 1
					? "Updating 1 member…"
					: $"Updating {updateTotal} members…",
				Current: 0,
				Total: updateTotal));
		}

		int updateIndex = 0;
		foreach (var (member, changedProps) in modifiedMemberChanges)
		{
			// Skip temp members — they were just created above
			if (member.Id < 0) continue;

			// Skip rows where the only thing that changed is GDPR
			// compliance — that's pushed separately, next, and
			// shouldn't be counted against the "updating member" total.
			if (!changedProps.Any(p => p != LocalChanges.GdprComplianceKey)) continue;

			updateIndex++;
			run.Progress?.Report(new SyncProgress(
				SyncStage.PushUpdates,
				$"Updating member: {member.AnonymousName}",
				Current: updateIndex,
				Total: updateTotal));

			try
			{
				// UpdateMemberRequest leaves null fields out of the body, and
				// Integrity reads an absent field as "keep". So a group or
				// position cleared locally has to go as Unity's own "none" —
				// 0 for an id, "" for a rotation (MemberController accepts
				// both and skips the existence check for 0) — or the clear
				// never reaches Unity.
				var request = new UpdateMemberRequest
				{
					AnonymousName = changedProps.Contains(nameof(Member.AnonymousName)) ? member.AnonymousName : null,
					PersonalEmail = changedProps.Contains(nameof(Member.PersonalEmail)) ? member.PersonalEmail : null,
					MobileNumber = changedProps.Contains(nameof(Member.MobileNumber)) ? member.MobileNumber : null,
					HomeGroupId = changedProps.Contains(nameof(Member.HomeGroupId)) ? member.HomeGroupId ?? 0 : null,
					IsGsr = changedProps.Contains(nameof(Member.IsGsr)) ? member.IsGsr : null,
					IntergroupPositionId = changedProps.Contains(nameof(Member.IntergroupPositionId))
						? member.IntergroupPositionId ?? 0 : null,
					IntergroupPositionRotation = changedProps.Contains(nameof(Member.IntergroupPositionRotation))
						? member.IntergroupPositionRotation ?? string.Empty : null,
				};

				var response = await unity.UpdateMemberAsync(member.Id, request, ct);
				if (response.Success)
				{
					run.ModifiedMembers++;
					Logger.Information("Updated member {Name} (ID={Id}) on Unity", member.AnonymousName, member.Id);
				}
				else if (UnityAnswers.IsTemporary(response))
				{
					// Unity never really answered: a retry may well work,
					// and until it does the change exists only in the
					// tablet's database, which Purge would wipe.
					run.ApiErrors++;
					Logger.Error(
						"Could not update member {Id} on Unity, keeping it for a retry: {ApiFailure}. StatusCode={StatusCode}, ErrorCode={ErrorCode}, Error={Error}",
						member.Id,
						UnityAnswers.FormatApiFailure(response),
						response.StatusCode,
						response.Error?.Code,
						response.Error?.Message);
				}
				else
				{
					// Refused: retrying would be refused again. A warning,
					// so the meeting can finish, but named, so the operator
					// is told what will be lost before Purge loses it.
					run.ApiWarnings++;
					run.Refusals.Add(new ReconciliationService.ReconcileRefusal(
						ReconciliationService.ReconcileRefusalKind.MemberUpdate,
						member.Id,
						member.AnonymousName,
						DescribeUpdate(changedProps),
						UnityAnswers.RefusalReason(response)));
					Logger.Warning(
						"Unity refused the update to member {Id}: {ApiFailure}. StatusCode={StatusCode}, ErrorCode={ErrorCode}, Error={Error}",
						member.Id,
						UnityAnswers.FormatApiFailure(response),
						response.StatusCode,
						response.Error?.Code,
						response.Error?.Message);
				}
			}
			catch (Exception ex)
			{
				run.ApiErrors++;
				Logger.Error(ex, "Exception updating member {Id} on Unity", member.Id);
			}
		}
	}

	private static string DescribeUpdate(HashSet<string> changedProps)
	{
		var fields = changedProps
			.Where(p => p != LocalChanges.GdprComplianceKey)
			.Select(p => p switch
			{
				nameof(Member.AnonymousName) => "name",
				nameof(Member.PersonalEmail) => "email",
				nameof(Member.MobileNumber) => "mobile number",
				nameof(Member.HomeGroupId) => "home group",
				nameof(Member.IsGsr) => "GSR",
				nameof(Member.IntergroupPositionId) => "position",
				nameof(Member.IntergroupPositionRotation) => "rotation",
				_ => p,
			})
			.OrderBy(f => f, StringComparer.Ordinal);

		return string.Join(", ", fields);
	}
}
