using Serilog;
using TheBleedingDeacons.Intergroup.Register.Support;
using TheBleedingDeacons.Unity.Client;
using TheBleedingDeacons.Unity.Intergroup.Services;
using TheBleedingDeacons.Unity.Models;
using Member = TheBleedingDeacons.Unity.Intergroup.Entities.Member;

namespace TheBleedingDeacons.Intergroup.Register.Services.Upload;

/// <summary>
/// The third stage: sends each acceptance and withdrawal of consent.
/// </summary>
internal static class ConsentRecords
{
	// The upload's own context, whichever stage is speaking, so its log lines stay together.
	private static readonly ILogger Logger = AppLogger.ForContext<ReconciliationService>();

	public static async Task SendAsync(
		UploadRun run,
		List<Member> newMembers,
		List<(Member Member, HashSet<string> ChangedProperties)> modifiedMemberChanges,
		IMemberWriter unity,
		CancellationToken ct)
	{
		// Compliance changes ride on a dedicated endpoint
		// (POST /members/{id}/compliance) rather than the general
		// member-update path because the server applies special rules
		// there: it normalises accepted_at, defaults method to "api"
		// when missing, and clears version/method/statement on a
		// revocation. Going through UpdateMemberAsync would silently
		// drop the GDPR fields (UpdateMemberRequest carries none) and
		// even if it carried them, it wouldn't trigger the compliance
		// audit-log entries on the server side.
		//
		// We re-iterate the same modifiedMemberChanges list — anything
		// flagged with LocalChanges.GdprComplianceKey goes through this
		// loop in addition to (not instead of) the member update.
		// Members may legitimately have both kinds of change in the
		// same session (e.g. an officer corrects a phone number AND
		// records an acceptance); each pushes to its own endpoint.

		// New members with compliance recorded this session: not in the
		// snapshot so DetectModifiedMembersAsync never returns them, and
		// the loop below guards on Id < 0. Collect them separately now
		// that run.RealIds is fully populated; only include those
		// whose create succeeded (i.e. have a resolved real ID).
		//
		// A member whose real ID was adopted is not among them: it is in
		// the snapshot now, without consent, so its consent shows up as a
		// change in modifiedMemberChanges like anyone else's.
		var newMembersWithCompliance = newMembers
			.Where(m => m.GdprAccepted is not null && run.RealIds.ContainsKey(m.Id) && !run.Adopted.Contains(m.Id))
			.ToList();

		// Pre-count compliance pushes for the same reason as the updates:
		// the determinate progress bar needs a stable total, and a
		// member with only-GDPR changes on a temp ID (Id < 0) is a
		// no-op down in the loop body, so it shouldn't be counted.
		int complianceTotal = modifiedMemberChanges.Count(c =>
			c.Member.Id >= 0 &&
			c.ChangedProperties.Contains(LocalChanges.GdprComplianceKey) &&
			c.Member.GdprAccepted is not null)
			+ newMembersWithCompliance.Count;

		if (complianceTotal > 0)
		{
			run.Progress?.Report(new SyncProgress(
				SyncStage.PushCompliance,
				complianceTotal == 1
					? "Recording 1 compliance update…"
					: $"Recording {complianceTotal} compliance updates…",
				Current: 0,
				Total: complianceTotal));
		}

		int complianceIndex = 0;
		foreach (var (member, changedProps) in modifiedMemberChanges)
		{
			if (member.Id < 0) continue; // temp members handled below
			if (!changedProps.Contains(LocalChanges.GdprComplianceKey)) continue;

			// Skip "noise" changes where the snapshot had no value
			// recorded and the local value is also effectively unset.
			// This shouldn't happen via ComplianceService — it always
			// stamps GdprAccepted — but defends against a third party
			// nulling fields back out without going through the service.
			if (member.GdprAccepted is null)
			{
				Logger.Debug(
					"Skipping compliance push for member {Id}: GdprAccepted is null (no recorded state)",
					member.Id);
				continue;
			}

			complianceIndex++;
			run.Progress?.Report(new SyncProgress(
				SyncStage.PushCompliance,
				$"Recording compliance: {member.AnonymousName}",
				Current: complianceIndex,
				Total: complianceTotal));

			try
			{
				var response = await unity.RecordComplianceAsync(member.Id, RequestFor(member), ct);
				if (response.Success)
				{
					run.RecordedCompliance++;
					Logger.Information(
						"Recorded compliance for member {Name} (ID={Id}, accepted={Accepted}) on Unity",
						member.AnonymousName, member.Id, member.GdprAccepted);
				}
				else
				{
					ConsentNotStored(run, member.Id, member.AnonymousName, member, response);
				}
			}
			catch (Exception ex)
			{
				run.ApiErrors++;
				Logger.Error(ex, "Exception recording compliance for member {Id} on Unity", member.Id);
			}
		}

		foreach (var member in newMembersWithCompliance)
		{
			var realId = run.RealIds[member.Id];

			complianceIndex++;
			run.Progress?.Report(new SyncProgress(
				SyncStage.PushCompliance,
				$"Recording compliance: {member.AnonymousName}",
				Current: complianceIndex,
				Total: complianceTotal));

			try
			{
				var response = await unity.RecordComplianceAsync(realId, RequestFor(member), ct);
				if (response.Success)
				{
					run.RecordedCompliance++;
					Logger.Information(
						"Recorded compliance for new member {Name} (ID={Id}, accepted={Accepted}) on Unity",
						member.AnonymousName, realId, member.GdprAccepted);
				}
				else
				{
					ConsentNotStored(run, realId, member.AnonymousName, member, response);
				}
			}
			catch (Exception ex)
			{
				run.ApiErrors++;
				Logger.Error(ex, "Exception recording compliance for new member {Id} on Unity", realId);
			}
		}
	}

	private static RecordComplianceRequest RequestFor(Member member)
	{
		// AcceptedAt is sent as ISO 8601 round-trip ("o") so
		// the wire payload is timezone-explicit. The server
		// accepts any DateTime-parseable string and normalises
		// to its own UTC Y-m-d H:i:s storage; we send "o" to
		// avoid relying on the server's parser to guess UTC
		// from a naïve local-style timestamp.
		var acceptedAt = member.GdprAcceptedAt?
			.ToUniversalTime()
			.ToString("o");

		return new RecordComplianceRequest
		{
			Accepted = member.GdprAccepted!.Value,
			AcceptedAt = acceptedAt,
			// On revocations these will be null on the entity
			// (ComplianceService and replay both clear them),
			// JsonIgnore-when-null on RecordComplianceRequest
			// drops them from the wire payload, which is what
			// the server expects.
			Version = member.GdprAcceptanceVersion,
			Method = member.GdprAcceptanceMethod,
			// PolicyId replaces the statement body on the wire —
			// the server resolves the body itself via Scrutiny's
			// PrivacyPolicyRepository. Null when a pre-Scrutiny
			// log line replayed without an id, or when the device
			// accepted before ever syncing a policy; the server
			// treats the omission as "wording unknown" and stores
			// an empty statement, which is the same fallback
			// ComplianceService applied locally.
			PolicyId = member.GdprAcceptancePolicyId,
		};
	}

	/// <remarks>
	/// A consent record Unity did not store is always an error, so the
	/// consent log is kept and the meeting does not finish on its own:
	/// an acceptance or a withdrawal Unity never stored must not be
	/// cleared from the tablet as well. Refused rather than unreachable,
	/// it is also named, which is what lets the operator finish anyway
	/// once a retry has shown it will only be refused again.
	/// </remarks>
	private static void ConsentNotStored<T>(UploadRun run, int memberId, string name, Member member, ApiResponse<T> response) where T : class
	{
		run.ApiErrors++;
		var temporary = UnityAnswers.IsTemporary(response);
		if (!temporary)
		{
			run.Refusals.Add(new ReconciliationService.ReconcileRefusal(
				ReconciliationService.ReconcileRefusalKind.Consent,
				memberId,
				name,
				DescribeConsent(member),
				UnityAnswers.RefusalReason(response)));
		}

		Logger.Error(
			"Unity did not store the consent record for member {Id} ({How}), keeping the compliance log: {ApiFailure}. StatusCode={StatusCode}, ErrorCode={ErrorCode}, Error={Error}",
			memberId,
			temporary ? "unreachable" : "refused",
			UnityAnswers.FormatApiFailure(response),
			response.StatusCode,
			response.Error?.Code,
			response.Error?.Message);
	}

	private static string DescribeConsent(Member member) =>
		member.GdprAccepted == true
			? $"accepted version {member.GdprAcceptanceVersion}".TrimEnd()
			: "withdrew consent";
}
