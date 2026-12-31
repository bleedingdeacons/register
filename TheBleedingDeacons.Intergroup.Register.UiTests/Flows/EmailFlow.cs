using TheBleedingDeacons.Intergroup.Register.UiTests.Support;
using static TheBleedingDeacons.Intergroup.Register.UiTests.Support.SampleIntergroup;

namespace TheBleedingDeacons.Intergroup.Register.UiTests.Flows;

/// <summary>
/// The email queue, with nothing to send through: a UI test has no mail server,
/// so what these check is that an unsent email is never lost. Sending one, and
/// clearing sent ones, are EmailServiceTests' business.
/// </summary>
public sealed class EmailFlow : UiTest
{
	[Fact]
	public void Sending_retrying_and_clearing_leave_an_unsent_email_waiting()
	{
		QueueAnEmail();

		TapAction("EmailStatusSendNowButton");
		Waiting();

		TapAction("EmailStatusRetryAllButton");
		Tablet.SeeText("EmailStatusMessage", "All emails queued for retry");
		Waiting();

		TapAction("EmailStatusRetryFailedButton");
		Tablet.SeeText("EmailStatusMessage", "Failed emails queued for retry");
		Waiting();

		TapAction("EmailStatusClearSentButton");
		Tablet.SeeText("Clear sent emails?");
		Tablet.TapText("Clear");
		Tablet.SeeText("EmailStatusMessage", "Sent emails cleared");
		Waiting();

		Tablet.Tap("EmailStatusRefreshButton");
		Tablet.SeeText("EmailStatusMessage", "Loaded 1 emails");
	}

	[Fact]
	public void An_email_s_own_buttons_are_behind_a_swipe_and_Delete_asks_first()
	{
		QueueAnEmail();

		Tablet.SwipeLeft("EmailStatusRow");
		Tablet.TapText("Retry");
		Tablet.SeeText("EmailStatusMessage", "queued for retry");
		Waiting();

		Tablet.SwipeLeft("EmailStatusRow");
		Tablet.TapText("Delete");
		Tablet.SeeText("Delete email?");
		Tablet.TapText("Cancel");
		Waiting();
	}

	[Fact]
	public void Offline_mode_goes_on_and_off()
	{
		Tablet.StartFresh();
		OpenFromMenu("Settings");
		Tablet.Tap("SettingsEmailStatusButton");
		Tablet.SeeText("No emails in queue");
		Tablet.SeeText("EmailStatusOnlineLabel", "Online");

		TapAction("EmailStatusToggleOfflineButton");
		Tablet.SeeText("EmailStatusOnlineLabel", "Offline");
		TapAction("EmailStatusToggleOfflineButton");
		Tablet.SeeText("EmailStatusOnlineLabel", "Online");
	}

	/// <summary>Consent queues an email to the member; then to the page that lists it.</summary>
	private void QueueAnEmail()
	{
		StartMeeting();
		OpenGroup(OldLibrary);
		Tablet.Tap("VerifyGroupYesButton");
		Tablet.Tap("AcceptTermsAgreementCheckBox");
		Tablet.Tap("AcceptTermsAcceptButton");
		Tablet.See("MainPage");

		OpenFromMenu("Settings");
		Tablet.Tap("SettingsEmailStatusButton");
		Waiting();
	}

	private void TapAction(string id)
	{
		Tablet.ScrollTo(id);
		Tablet.Tap(id);
	}

	private void Waiting()
	{
		Tablet.SeeText("EmailStatusRowTo", $"member{MorganId}@example.org");
		Tablet.SeeText("EmailStatusRowStatus", "Pending");
		Tablet.SeeText("EmailStatusPendingCount", "1");
		Tablet.SeeText("EmailStatusSentCount", "0");
	}
}
