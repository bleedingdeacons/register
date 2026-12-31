using TheBleedingDeacons.Intergroup.Register.Specs.Support;
using TheBleedingDeacons.Intergroup.Register.Support;
using TheBleedingDeacons.Intergroup.Register.UiTests.Driver;
using TheBleedingDeacons.Unity.Models;
using PrivacyPolicy = TheBleedingDeacons.Intergroup.Register.Models.PrivacyPolicy;
using static TheBleedingDeacons.Intergroup.Register.UiTests.Support.SampleIntergroup;

namespace TheBleedingDeacons.Intergroup.Register.UiTests.Support;

/// <summary>
/// One UI test: a stand-in Unity holding the sample intergroup, and the app on
/// the device as if newly installed. Tests share a device, so they never run
/// side by side.
/// </summary>
[Collection(nameof(OneTabletCollection))]
[Trait("Category", "UI")]
public abstract class UiTest : IDisposable
{
	/// <summary>Names the device to take over. Without it every UI test is skipped.</summary>
	public const string SerialVariable = "REGISTER_UITEST_SERIAL";

	private readonly UnityServer _server;

	protected UiTest()
	{
		var serial = Environment.GetEnvironmentVariable(SerialVariable);
		Assert.SkipWhen(string.IsNullOrWhiteSpace(serial), $"Needs an Android device: set {SerialVariable}, or run Utils/ui-tests.ps1.");

		var adb = new Adb(serial!);
		if (!adb.Shell("pm", "list", "packages", UiTestSettings.Package).Contains(UiTestSettings.Package, StringComparison.Ordinal))
			throw new InvalidOperationException($"{UiTestSettings.Package} is not on {serial}. Utils/ui-tests.ps1 builds and installs it.");

		_server = new UnityServer();
		Fill(_server);

		var port = $"tcp:{UiTestSettings.UnityPort}";
		adb.Run("reverse", port, port);
		Tablet = new Tablet(adb);
	}

	protected Tablet Tablet { get; }

	protected FakeUnity Unity => _server.Unity;

	/// <summary>The privacy policy the site publishes. Null is a site that publishes none.</summary>
	protected PrivacyPolicy? Policy
	{
		get => _server.Policy;
		set => _server.Policy = value;
	}

	public void Dispose()
	{
		_server.Dispose();
		GC.SuppressFinalize(this);
		_server.Failure.ShouldBeNull("The stand-in Unity failed, so this test says nothing about the app.");
	}

	// ── Changing the sample, before the tablet loads it ───────────────

	/// <summary>Put this in place of the sample member with the same id.</summary>
	protected void Change(Member member) =>
		Unity.Members[Unity.Members.FindIndex(m => m.Id == member.Id)] = member;

	/// <summary>Put this in place of the sample group with the same id.</summary>
	protected void Change(Group group) =>
		Unity.Groups[Unity.Groups.FindIndex(g => g.Id == group.Id)] = group;

	// ── What nearly every test does first ─────────────────────────────

	/// <summary>A new tablet, synced with Unity, at the list of intergroup meetings.</summary>
	protected void LoadUnity()
	{
		Tablet.StartFresh();
		Tablet.Tap("MainAdminButton");
		Tablet.Tap("AdminLoadUnityButton");
		Tablet.SeeText("AdminMeetingRowTitle", MeetingTitle);
	}

	/// <summary>A new tablet with the meeting under way, at the main page.</summary>
	protected void StartMeeting()
	{
		LoadUnity();
		Tablet.Tap("AdminMeetingRowCheckBox");
		Tablet.Tap("AdminStartMeetingButton");
		Tablet.SeeEnabled("MainGroupRepresentativeButton", enabled: true);
	}

	/// <summary>From the main page to a group's "Is this correct?".</summary>
	protected void OpenGroup(string name)
	{
		OpenDay("TypeSelectionFaceToFaceButton", Day);
		Tablet.ScrollToText(name);
		Tablet.TapText(name);
		Tablet.See("VerifyGroupPage");
	}

	/// <summary>From the main page to the groups that meet on a day, face to face or online.</summary>
	protected void OpenDay(string typeButton, string day)
	{
		Tablet.Tap("MainGroupRepresentativeButton");
		Tablet.Tap(typeButton);
		Tablet.See("DaySelectionPage");
		Tablet.ScrollToText(day);
		Tablet.TapText(day);
		Tablet.See("GroupSelectionPage");
	}

	/// <summary>Set one of the switches in Settings, from any page with the menu button, and go home.</summary>
	protected void SetInSettings(string id, bool on)
	{
		OpenFromMenu("Settings");
		Tablet.Set(id, on);
		OpenFromMenu("Home");
		Tablet.See("MainPage");
	}

	/// <summary>From the main page to a position's "Is this correct?".</summary>
	protected void OpenPosition(string longName)
	{
		Tablet.Tap("MainOfficerButton");
		Tablet.See("PositionSelectionPage");
		Tablet.ScrollToText(longName);
		Tablet.TapText(longName);
		Tablet.See("VerifyPositionPage");
	}

	/// <summary>From any page with the menu button to another of the menu's pages.</summary>
	protected void OpenFromMenu(string title)
	{
		Tablet.OpenMenu();
		Tablet.TapText(title);
	}

	/// <summary>From a finished edit back to the main page, abandoning the registration.</summary>
	protected void GoHome()
	{
		// Six is deeper than the app goes, and one Back too many leaves it.
		for (var steps = 0; steps < 6 && Tablet.Look().Find("MainPage") is null; steps++)
			Tablet.Back();
		Tablet.See("MainPage");
	}

	/// <summary>Finish the meeting, and wait for the app's own account of it.</summary>
	protected string FinishMeeting()
	{
		ConfirmFinish();
		return Tablet.SeeText("AdminFinishSummary", "Pushed to Unity");
	}

	/// <summary>Tap Finish Meeting and confirm, for a test that expects it to fail.</summary>
	protected void ConfirmFinish()
	{
		Tablet.Tap("MainAdminButton");
		Tablet.Tap("AdminFinishMeetingButton");
		Tablet.SeeText("All registrations and member changes will be pushed to Unity.");
		Tablet.TapText("Yes, Finish");
	}

	/// <summary>The one request the tablet made to a route. Fails when there were none, or several.</summary>
	protected FakeUnity.Call Sent(string route) => Unity.Posts(route).ShouldHaveSingleItem();
}

/// <summary>Keeps the UI tests off each other's device, and off each other's port.</summary>
[CollectionDefinition(nameof(OneTabletCollection), DisableParallelization = true)]
public sealed class OneTabletCollection;
