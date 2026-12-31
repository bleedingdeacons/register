using System.Net;
using TheBleedingDeacons.Intergroup.Register.UiTests.Support;
using TheBleedingDeacons.Unity.Models;
using static TheBleedingDeacons.Intergroup.Register.UiTests.Support.SampleIntergroup;

namespace TheBleedingDeacons.Intergroup.Register.UiTests.Flows;

/// <summary>The meeting itself: load, start, finish, and what happens when Unity says no.</summary>
public sealed class AdminFlow : UiTest
{
	[Fact]
	public void A_sync_that_fails_can_be_retried()
	{
		Unity.Refusals["/groups"] = (HttpStatusCode.BadRequest, "groups_refused");

		Tablet.StartFresh();
		Tablet.Tap("MainAdminButton");
		Tablet.Tap("AdminLoadUnityButton");
		Tablet.SeeText("AdminStatusMessage", "Sync failed");

		Unity.Refusals.Clear();
		Tablet.Tap("AdminRetrySyncButton");
		Tablet.SeeText("AdminMeetingRowTitle", MeetingTitle);
		Tablet.SeeEnabled("AdminStartMeetingButton", enabled: false);
	}

	[Fact]
	public void A_meeting_and_its_registrations_survive_the_app_being_killed()
	{
		StartMeeting();
		OpenGroup(Riverside);
		Tablet.Tap("VerifyGroupYesButton");
		Tablet.See("MainPage");

		Tablet.Restart();
		Tablet.SeeEnabled("MainGroupRepresentativeButton", enabled: true);
		OpenFromMenu("Registrations");
		Tablet.SeeText("OverviewGroupsSummary", "1 of 4 registered");

		OpenFromMenu("Home");
		FinishMeeting().ShouldContain("1 registrations recorded");
	}

	[Fact]
	public void Starting_a_meeting_clears_the_last_one_s_registrations()
	{
		StartMeeting();
		OpenGroup(Riverside);
		Tablet.Tap("VerifyGroupYesButton");
		Tablet.See("MainPage");
		FinishMeeting();

		// Finished but not purged, so the last meeting's records are still here.
		Tablet.Restart();
		Tablet.Tap("MainAdminButton");
		Tablet.Tap("AdminLoadUnityButton");
		Tablet.Tap("AdminMeetingRowCheckBox");
		Tablet.Tap("AdminStartMeetingButton");
		Tablet.SeeEnabled("MainGroupRepresentativeButton", enabled: true);

		OpenFromMenu("Registrations");
		Tablet.SeeText("OverviewGroupsSummary", "0 of 4 registered");
	}

	[Fact]
	public void A_finish_that_fails_keeps_the_registrations_and_can_be_retried()
	{
		StartMeeting();
		OpenGroup(Riverside);
		Tablet.Tap("VerifyGroupYesButton");
		Tablet.See("MainPage");

		Unity.Refusals["/register-group"] = (HttpStatusCode.BadRequest, "meeting_locked");
		ConfirmFinish();
		Tablet.SeeText("AdminStatusMessage", "could not reach Unity");
		Tablet.SeeNo("AdminPage", "AdminFinishAnywayButton");

		Unity.Refusals.Clear();
		Tablet.Tap("AdminRetryFinishButton");
		Tablet.SeeText("AdminFinishSummary", "1 registrations recorded");
	}

	[Fact]
	public void Refused_consent_can_be_kept_on_the_tablet_and_the_meeting_finished()
	{
		StartMeeting();
		OpenGroup(OldLibrary);
		Tablet.Tap("VerifyGroupYesButton");
		Tablet.Tap("AcceptTermsAgreementCheckBox");
		Tablet.Tap("AcceptTermsAcceptButton");
		Tablet.See("MainPage");

		Unity.Refusals["/compliance"] = (HttpStatusCode.UnprocessableEntity, "consent_refused");
		ConfirmFinish();
		Tablet.SeeText("AdminStatusMessage", "Unity refused these consent records");
		Tablet.Tap("AdminFinishAnywayButton");
		Tablet.SeeText(Morgan);
		Tablet.TapText("Yes, Finish Anyway");

		Tablet.SeeText("AdminFinishSummary", "They are kept on this tablet");
	}

	[Fact]
	public void Purging_empties_the_tablet_ready_for_the_next_meeting()
	{
		StartMeeting();
		FinishMeeting();

		Tablet.Tap("AdminPurgeDatabaseButton");
		Tablet.TapText("Yes, Purge Everything");
		Tablet.See("AdminLoadUnityButton");

		OpenFromMenu("Registrations");
		Tablet.SeeText("OverviewGroupsSummary", "0 of 0 registered");
	}

	[Fact]
	public void Only_one_meeting_can_be_picked_and_that_is_the_one_that_starts()
	{
		const string february = "February Intergroup";
		Unity.IntergroupMeetings.Add(new IntergroupMeeting { Id = 502, Title = february, Date = "2027-02-11" });
		LoadUnity();
		Tablet.SeeText(february);

		Tablet.TapBeside(MeetingTitle, "AdminMeetingRowCheckBox");
		SeePicked(MeetingTitle, picked: true);
		Tablet.TapBeside(february, "AdminMeetingRowCheckBox");
		SeePicked(february, picked: true);
		SeePicked(MeetingTitle, picked: false);

		Tablet.Tap("AdminStartMeetingButton");
		Tablet.See("MainPage");
		OpenFromMenu("Administration");
		Tablet.SeeText("AdminActiveMeetingTitle", february);
		Tablet.SeeText("AdminActiveMeetingDate", "2027-02-11");
	}

	[Fact]
	public void A_site_with_no_intergroup_meetings_says_so()
	{
		Unity.IntergroupMeetings.Clear();

		Tablet.StartFresh();
		Tablet.Tap("MainAdminButton");
		Tablet.Tap("AdminLoadUnityButton");

		Tablet.SeeText("No Intergroup Meetings Found");
		Tablet.See("AdminMeetingListLoadUnityButton");
		Tablet.SeeEnabled("AdminStartMeetingButton", enabled: false);
	}

	[Fact]
	public void Finishing_and_purging_do_nothing_until_they_are_confirmed()
	{
		StartMeeting();
		OpenFromMenu("Administration");
		Tablet.Tap("AdminFinishMeetingButton");
		Tablet.TapText("Cancel");
		Tablet.SeeText("AdminActiveMeetingTitle", MeetingTitle);

		Tablet.Tap("AdminFinishMeetingButton");
		Tablet.TapText("Yes, Finish");
		Tablet.SeeText("AdminFinishSummary", "Pushed to Unity");

		Tablet.Tap("AdminPurgeDatabaseButton");
		Tablet.TapText("No, Keep Data");
		Tablet.See("AdminPurgeDatabaseButton");
		OpenFromMenu("Registrations");
		Tablet.SeeText("OverviewGroupsSummary", "0 of 4 registered");
	}

	private void SeePicked(string title, bool picked) =>
		Tablet.Wait($"\"{title}\" {(picked ? "picked" : "not picked")}", s =>
			s.FindBeside(title, "AdminMeetingRowCheckBox") is { } box && box.Checked == picked ? box : null);
}
