using TheBleedingDeacons.Intergroup.Register.UiTests.Support;
using static TheBleedingDeacons.Intergroup.Register.UiTests.Support.SampleIntergroup;

namespace TheBleedingDeacons.Intergroup.Register.UiTests.Flows;

/// <summary>Getting about: the side menu, and finding a group by where and when it meets.</summary>
public sealed class NavigationFlow : UiTest
{
	[Fact]
	public void The_menu_reaches_every_page()
	{
		Tablet.StartFresh();

		OpenFromMenu("Registrations");
		Tablet.See("RegistrationOverviewPage");
		OpenFromMenu("Administration");
		Tablet.See("AdminPage");
		OpenFromMenu("Settings");
		Tablet.See("SettingsPage");
		OpenFromMenu("Home");
		Tablet.See("MainPage");
	}

	[Fact]
	public void Nobody_can_register_until_a_meeting_starts()
	{
		Tablet.StartFresh();
		Tablet.See("MainStartMeetingBanner");
		Tablet.SeeEnabled("MainGroupRepresentativeButton", enabled: false);
		Tablet.SeeEnabled("MainOfficerButton", enabled: false);

		StartMeeting();
		Tablet.SeeEnabled("MainOfficerButton", enabled: true);
		Tablet.SeeNo("MainPage", "MainStartMeetingBanner");
	}

	[Fact]
	public void An_online_group_is_under_Online_and_not_under_Face_2_Face()
	{
		Change(Group(QuaysideId, Quayside, online: true));
		StartMeeting();

		OpenDay("TypeSelectionOnlineButton", Day);
		Tablet.SeeText("GroupSelectionGroupButton", Quayside);
		Tablet.Look().ById("GroupSelectionGroupButton").Count().ShouldBe(1);
		Tablet.TapText(Quayside);
		Tablet.See("VerifyGroupPage");
		GoHome();

		OpenDay("TypeSelectionFaceToFaceButton", Day);
		Tablet.ScrollToText(Riverside);
		Tablet.Look().HasText(Quayside).ShouldBeFalse();
	}

	[Fact]
	public void A_day_with_no_meetings_says_so()
	{
		StartMeeting();

		OpenDay("TypeSelectionFaceToFaceButton", "Monday");

		Tablet.SeeText("No groups found");
	}
}
