using TheBleedingDeacons.Intergroup.Register.Support;
using TheBleedingDeacons.Intergroup.Register.UiTests.Support;
using static TheBleedingDeacons.Intergroup.Register.UiTests.Support.SampleIntergroup;

namespace TheBleedingDeacons.Intergroup.Register.UiTests.Flows;

/// <summary>The settings pages, whose one big interface became several.</summary>
public sealed class SettingsFlow : UiTest
{
	[Fact]
	public void Switches_and_the_device_label_are_remembered()
	{
		Tablet.StartFresh();
		OpenFromMenu("Settings");
		Tablet.Set("SettingsSingleGsrShortcutSwitch", on: !IsOn("SettingsSingleGsrShortcutSwitch", out var shortcut));
		Tablet.Set("SettingsButtonSoundSwitch", on: !IsOn("SettingsButtonSoundSwitch", out var sound));
		Tablet.ScrollTo("SettingsSaveDeviceLabelButton");
		Tablet.Type("SettingsDeviceLabelEntry", "Front Desk");
		// The page moves as the keyboard goes, so bring what is below the button into sight.
		Tablet.ScrollTo("SettingsDebugLoggingSwitch");
		Tablet.Tap("SettingsSaveDeviceLabelButton");
		Tablet.See("SettingsDeviceLabelStatus");

		Tablet.Restart();
		OpenFromMenu("Settings");
		Tablet.ScrollTo("SettingsSingleGsrShortcutSwitch").Checked.ShouldBe(!shortcut);
		Tablet.ScrollTo("SettingsButtonSoundSwitch").Checked.ShouldBe(!sound);
		Tablet.ScrollTo("SettingsDeviceLabelEntry");
		Tablet.Look().HasText("Front Desk").ShouldBeTrue();
	}

	/// <summary>All but the screen code's: once that is on, no test can get back in.</summary>
	[Fact]
	public void Every_other_switch_is_remembered()
	{
		// In the order they are on the page, because the page is only scrolled down.
		string[] switches =
		[
			"SettingsEventLogSwitch",
			"SettingsAutoRegisterPositionsSwitch",
			"SettingsWelcomeEmailSwitch",
			"SettingsAddPositionHolderSwitch",
			"SettingsDebugLoggingSwitch",
		];
		Tablet.StartFresh();
		OpenFromMenu("Settings");
		var before = new Dictionary<string, bool>(StringComparer.Ordinal);
		foreach (var id in switches)
		{
			Tablet.Set(id, on: !IsOn(id, out var on));
			before[id] = on;
		}

		Tablet.Restart();
		OpenFromMenu("Settings");
		foreach (var id in switches)
			Tablet.ScrollTo(id).Checked.ShouldBe(!before[id], id);
	}

	[Fact]
	public void Reset_Device_does_nothing_until_it_is_confirmed()
	{
		StartMeeting();
		OpenFromMenu("Settings");
		Tablet.ScrollTo("SettingsResetDeviceButton");
		Tablet.Tap("SettingsResetDeviceButton");
		Tablet.TapText("No, Keep Data");

		OpenFromMenu("Registrations");
		Tablet.SeeText("OverviewGroupsSummary", "0 of 4 registered");
		OpenFromMenu("Home");
		Tablet.SeeEnabled("MainGroupRepresentativeButton", enabled: true);
	}

	[Fact]
	public void Better_Stack_says_when_the_site_has_not_set_it_up()
	{
		Tablet.StartFresh();
		OpenFromMenu("Settings");
		Tablet.Tap("SettingsApiSettingsButton");
		Tablet.ScrollTo("ApiSettingsTestBetterStackButton");
		Tablet.Tap("ApiSettingsTestBetterStackButton");
		Tablet.SeeText("ApiSettingsBetterStackStatusMessage", "Better Stack is not set up on the site");
	}

	/// <summary>OnDevice.feature: "Reset Device deletes both logs".</summary>
	[Fact]
	public void Reset_Device_deletes_the_records_the_meeting_and_both_logs()
	{
		StartMeeting();
		OpenGroup(OldLibrary);
		Tablet.Tap("VerifyGroupYesButton");
		Tablet.Tap("AcceptTermsAgreementCheckBox");
		Tablet.Tap("AcceptTermsAcceptButton");
		Tablet.See("MainPage");
		Tablet.HasFile(RegistrationsLog).ShouldBeTrue();
		Tablet.HasFile(ComplianceLog).ShouldBeTrue();

		OpenFromMenu("Settings");
		Tablet.ScrollTo("SettingsResetDeviceButton");
		Tablet.Tap("SettingsResetDeviceButton");
		Tablet.TapText("Yes, Reset Device");
		Tablet.SeeText("SettingsResetDeviceStatus", "Device reset successfully");

		Tablet.HasFile(RegistrationsLog).ShouldBeFalse();
		Tablet.HasFile(ComplianceLog).ShouldBeFalse();
		OpenFromMenu("Home");
		Tablet.See("MainStartMeetingBanner");
	}

	/// <summary>OnDevice.feature: "A tablet that has not signed in to Freedom says so".</summary>
	[Fact]
	public void A_tablet_that_has_not_signed_in_says_so()
	{
		Tablet.StartFresh(signedIn: false);
		Tablet.Tap("MainAdminButton");
		Tablet.Tap("AdminLoadUnityButton");
		Tablet.SeeText("AdminStatusMessage", "Unity is not set up for this tablet");

		OpenFromMenu("Settings");
		Tablet.Tap("SettingsMailSettingsButton");
		Tablet.SeeText("MailSettingsHost", "Not set");
		Tablet.SeeText("SMTP is not set up for this tablet");
		Tablet.Back();
		Tablet.Tap("SettingsApiSettingsButton");
		Tablet.ScrollTo("ApiSettingsUnityBaseUrl").Text.ShouldBe("Not set");
	}

	[Fact]
	public void Mail_and_API_settings_show_what_the_site_sent()
	{
		Tablet.StartFresh();
		OpenFromMenu("Settings");
		Tablet.Tap("SettingsMailSettingsButton");
		Tablet.SeeText("MailSettingsHost", UiTestSettings.SmtpHost);
		Tablet.SeeText("MailSettingsPassword", "Set").ShouldBe("Set");
		Tablet.ScrollTo("MailSettingsTestConnectionButton");
		Tablet.Tap("MailSettingsTestConnectionButton");
		Tablet.SeeText("MailSettingsStatusMessage", "Could not connect to the SMTP server");
		Tablet.Back();

		Tablet.Tap("SettingsApiSettingsButton");
		Tablet.ScrollTo("ApiSettingsUnityBaseUrl").Text.ShouldBe(UiTestSettings.UnityBaseUrl);
		Tablet.ScrollTo("ApiSettingsTestUnityButton");
		Tablet.Tap("ApiSettingsTestUnityButton");
		Tablet.SeeText("ApiSettingsUnityStatusMessage", "Connection successful!");
	}

	/// <summary>Consent queues an email; nothing listens for it, so it waits where the operator can see it.</summary>
	[Fact]
	public void An_email_that_cannot_be_sent_waits_in_the_queue()
	{
		StartMeeting();
		OpenGroup(OldLibrary);
		Tablet.Tap("VerifyGroupYesButton");
		Tablet.Tap("AcceptTermsAgreementCheckBox");
		Tablet.Tap("AcceptTermsAcceptButton");
		Tablet.See("MainPage");

		OpenFromMenu("Settings");
		Tablet.Tap("SettingsEmailStatusButton");
		Tablet.SeeText("EmailStatusRowTo", $"member{MorganId}@example.org");
		Tablet.SeeText("EmailStatusSentCount", "0");

		var online = Tablet.See("EmailStatusOnlineLabel").Text;
		Tablet.ScrollTo("EmailStatusToggleOfflineButton");
		Tablet.Tap("EmailStatusToggleOfflineButton");
		Tablet.SeeText("EmailStatusMessage", "Offline mode enabled");
		Tablet.See("EmailStatusOnlineLabel").Text.ShouldNotBe(online);
	}

	private const string RegistrationsLog = "files/Documents/registrations.log";
	private const string ComplianceLog = "files/Documents/compliance.log";

	private bool IsOn(string id, out bool on) => on = Tablet.ScrollTo(id).Checked;
}
