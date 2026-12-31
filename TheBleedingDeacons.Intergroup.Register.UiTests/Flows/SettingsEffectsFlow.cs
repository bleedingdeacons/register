using TheBleedingDeacons.Intergroup.Register.Models;
using TheBleedingDeacons.Intergroup.Register.UiTests.Support;
using static TheBleedingDeacons.Intergroup.Register.UiTests.Support.SampleIntergroup;

namespace TheBleedingDeacons.Intergroup.Register.UiTests.Flows;

/// <summary>What each switch in Settings changes, seen where it changes it.</summary>
public sealed class SettingsEffectsFlow : UiTest
{
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void An_officer_registers_with_their_group_only_while_the_switch_is_on(bool on)
	{
		Change(Member(ChrisId, Chris, group: RiversideId, position: TreasurerId));
		StartMeeting();
		SetInSettings("SettingsAutoRegisterPositionsSwitch", on);

		RegisterRiverside();

		FinishMeeting().ShouldContain($"{(on ? 2 : 1)} registrations recorded");
		Unity.Posts("/register-officer").Count().ShouldBe(on ? 1 : 0);
	}

	[Fact]
	public void With_the_shortcut_on_No_opens_the_only_GSR_and_Finished_registers()
	{
		StartMeeting();
		SetInSettings("SettingsSingleGsrShortcutSwitch", on: true);
		OpenGroup(Riverside);

		Tablet.Tap("VerifyGroupNoButton");
		Tablet.SeeText("EditGroupNameEntryInput", Jo);
		Tablet.Type("EditGroupPhoneEntry", NewPhone);
		Tablet.Tap("EditGroupSaveButton");
		Tablet.Tap("EditGroupFinishedButton");
		Tablet.See("MainPage");

		var summary = FinishMeeting();
		summary.ShouldContain("1 members updated");
		summary.ShouldContain("1 registrations recorded");
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void A_welcome_email_is_queued_only_while_the_switch_is_on(bool on)
	{
		StartMeeting();
		SetInSettings("SettingsWelcomeEmailSwitch", on);

		RegisterRiverside();

		OpenFromMenu("Settings");
		Tablet.ScrollTo("SettingsEmailStatusButton");
		Tablet.Tap("SettingsEmailStatusButton");
		if (on)
		{
			Tablet.SeeText("EmailStatusRowTo", $"member{JoId}@example.org");
			Tablet.SeeText("EmailStatusRowSubject", $"Registered: {Riverside}");
		}
		else
		{
			Tablet.SeeText("No emails in queue");
		}
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void Registrations_are_logged_only_while_the_switch_is_on(bool on)
	{
		StartMeeting();
		SetInSettings("SettingsEventLogSwitch", on);

		RegisterRiverside();

		Tablet.HasFile(SettingsFlow.RegistrationsLog).ShouldBe(on);
	}

	[Fact]
	public void Refresh_fetches_the_policy_the_site_publishes_now()
	{
		LoadUnity();
		OpenFromMenu("Settings");
		Tablet.ScrollTo("SettingsPrivacyPolicyVersion").Text.ShouldBe(PolicyVersion);

		Policy = new PrivacyPolicy { Id = 2, Title = "Privacy Policy", Version = "3.0", Active = true, Policy = "Changed.", Modified = "2026-12-20 10:00:00" };
		Refresh();
		Tablet.SeeText("SettingsPrivacyPolicyVersion", "3.0");

		Policy = null;
		Refresh();
		Tablet.SeeNo("SettingsPage", "SettingsPrivacyPolicyVersion");
	}

	private void Refresh()
	{
		Tablet.ScrollTo("SettingsRefreshPrivacyPolicyButton");
		Tablet.Tap("SettingsRefreshPrivacyPolicyButton");
	}

	private void RegisterRiverside()
	{
		OpenGroup(Riverside);
		Tablet.Tap("VerifyGroupYesButton");
		Tablet.See("MainPage");
	}
}
