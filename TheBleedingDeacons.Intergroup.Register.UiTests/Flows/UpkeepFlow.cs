using TheBleedingDeacons.Intergroup.Register.Models;
using TheBleedingDeacons.Intergroup.Register.UiTests.Support;
using TheBleedingDeacons.Unity.Models;
using static TheBleedingDeacons.Intergroup.Register.UiTests.Support.SampleIntergroup;

namespace TheBleedingDeacons.Intergroup.Register.UiTests.Flows;

/// <summary>What whoever looks after the tablet does: syncing, the policy, the logs and the backups.</summary>
public sealed class UpkeepFlow : UiTest
{
	[Fact]
	public void A_meeting_added_in_Unity_appears_after_Sync_Again()
	{
		LoadUnity();
		Unity.IntergroupMeetings.Add(new IntergroupMeeting { Id = 502, Title = "February Intergroup", Date = "2027-02-11" });

		Tablet.Tap("AdminSyncAgainButton");

		Tablet.SeeText("AdminMeetingRowTitle", "February Intergroup");
	}

	[Fact]
	public void No_meeting_can_start_without_a_published_privacy_policy()
	{
		Policy = null;

		Tablet.StartFresh();
		Tablet.Tap("MainAdminButton");
		Tablet.Tap("AdminLoadUnityButton");

		Tablet.SeeText("AdminStatusMessage", "No active privacy policy is published");
		Tablet.SeeNo("AdminPage", "AdminStartMeetingButton");
	}

	[Fact]
	public void Refresh_brings_in_a_newly_published_policy()
	{
		LoadUnity();
		OpenFromMenu("Settings");
		Tablet.ScrollTo("SettingsPrivacyPolicyVersion").Text.ShouldBe(PolicyVersion);

		Policy = new PrivacyPolicy { Id = 2, Title = "Privacy Policy", Version = "3.0", Active = true, Policy = "Newer.", Modified = "2026-12-20 10:00:00" };
		Tablet.ScrollTo("SettingsRefreshPrivacyPolicyButton");
		Tablet.Tap("SettingsRefreshPrivacyPolicyButton");

		Tablet.ScrollTo("SettingsPrivacyPolicyStatus").Text.ShouldContain("version 3.0");
		Tablet.SeeText("SettingsPrivacyPolicyVersion", "3.0");
	}

	[Fact]
	public void Without_the_event_log_a_registration_is_still_sent()
	{
		StartMeeting();
		Switch("SettingsEventLogSwitch", on: false);

		OpenGroup(Riverside);
		Tablet.Tap("VerifyGroupYesButton");
		Tablet.See("MainPage");

		Tablet.HasFile("files/Documents/registrations.log").ShouldBeFalse();
		FinishMeeting().ShouldContain("1 registrations recorded");
	}

	[Fact]
	public void The_database_and_the_logs_can_be_copied_to_Downloads()
	{
		LoadUnity();
		OpenFromMenu("Settings");
		Tablet.Tap("SettingsDiagnosticsButton");
		Tablet.SeeText("DiagnosticDumpDatabaseRowFileName", "unity.db");
		Tablet.TapText("unity.db");
		Tablet.SeeText("DiagnosticDumpSelectedDatabase", "unity.db");

		var before = Tablet.Exports();
		Tablet.ScrollTo("DiagnosticDumpCreateBackupButton");
		Tablet.Tap("DiagnosticDumpCreateBackupButton");
		Tablet.ScrollTo("DiagnosticDumpStatusMessage");
		var saved = Tablet.SeeText("DiagnosticDumpStatusMessage", "Backup completed successfully!");
		var backup = Tablet.Exports().Except(before).ShouldHaveSingleItem();
		// Android may add an ending of its own, and the message has to name the file it made.
		saved.ShouldEndWith("/" + backup);
		Tablet.CollectExport(backup).ShouldBeGreaterThan(0);

		Tablet.Tap("DiagnosticDumpExportLogsButton");
		Tablet.SeeText("DiagnosticDumpStatusMessage", "Exported");
		// Together, because the note of what has been sent is empty until something has.
		Tablet.Exports().Except(before).ToList().Sum(Tablet.CollectExport).ShouldBeGreaterThan(0);
	}

	[Fact]
	public void Refresh_takes_away_a_policy_the_site_has_withdrawn()
	{
		LoadUnity();
		OpenFromMenu("Settings");
		Tablet.ScrollTo("SettingsPrivacyPolicyVersion").Text.ShouldBe(PolicyVersion);

		Policy = null;
		Tablet.ScrollTo("SettingsRefreshPrivacyPolicyButton");
		Tablet.Tap("SettingsRefreshPrivacyPolicyButton");

		Tablet.ScrollTo("SettingsPrivacyPolicyStatus").Text.ShouldContain("No active privacy policy is published");
		Tablet.SeeNo("SettingsPage", "SettingsPrivacyPolicyVersion");
	}
}
