using TheBleedingDeacons.Intergroup.Register.UiTests.Support;

namespace TheBleedingDeacons.Intergroup.Register.UiTests.Flows;

/// <summary>Getting about: the side menu, and what the main page allows.</summary>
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
}
