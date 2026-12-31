using TheBleedingDeacons.Intergroup.Register.UiTests.Support;
using static TheBleedingDeacons.Intergroup.Register.UiTests.Support.SampleIntergroup;

namespace TheBleedingDeacons.Intergroup.Register.UiTests.Flows;

/// <summary>The Registrations page: who is here, and putting right a mistake.</summary>
public sealed class RegistrationsFlow : UiTest
{
	private const string GroupSwitch = "OverviewGroupRowRegisteredSwitch";
	private const string PositionSwitch = "OverviewPositionRowRegisteredSwitch";

	[Fact]
	public void Switching_a_group_on_asks_for_its_details_first()
	{
		StartMeeting();
		OpenFromMenu("Registrations");
		Tablet.SeeText("OverviewGroupsSummary", "0 of 4 registered");

		Tablet.TapBeside(Riverside, GroupSwitch);
		Tablet.See("VerifyGroupPage");
		Tablet.SeeText(Jo);
		Tablet.Tap("VerifyGroupYesButton");

		// Back here, and not to the main page as from the front of the app.
		Tablet.SeeText("OverviewGroupsSummary", "1 of 4 registered");
		IsOn(Riverside, GroupSwitch).ShouldBeTrue();
		IsOn(Harbour, GroupSwitch).ShouldBeFalse();
	}

	[Fact]
	public void Switching_a_group_off_is_confirmed_and_nothing_is_sent()
	{
		StartMeeting();
		OpenGroup(Riverside);
		Tablet.Tap("VerifyGroupYesButton");
		Tablet.See("MainPage");
		OpenFromMenu("Registrations");

		Tablet.TapBeside(Riverside, GroupSwitch);
		Tablet.SeeText($"Unregister {Riverside}?");
		Tablet.TapText("No");
		Tablet.SeeText("OverviewGroupsSummary", "1 of 4 registered");
		IsOn(Riverside, GroupSwitch).ShouldBeTrue();

		Tablet.TapBeside(Riverside, GroupSwitch);
		Tablet.TapText("Yes");
		Tablet.SeeText("OverviewGroupsSummary", "0 of 4 registered");

		OpenFromMenu("Home");
		FinishMeeting().ShouldContain("0 registrations recorded");
		Unity.Posts("/register-group").ShouldBeEmpty();
	}

	[Fact]
	public void An_officer_is_switched_on_and_off_from_the_Positions_tab()
	{
		StartMeeting();
		OpenFromMenu("Registrations");
		Tablet.Tap("OverviewPositionsTabButton");
		Tablet.SeeText("OverviewPositionsSummary", "0 of 2 registered");

		Tablet.TapBeside(Treasurer, PositionSwitch);
		Tablet.See("VerifyPositionPage");
		Tablet.Tap("VerifyPositionYesButton");
		Tablet.SeeText("OverviewPositionsSummary", "1 of 2 registered");

		Tablet.TapBeside(Treasurer, PositionSwitch);
		Tablet.SeeText($"Unregister {Treasurer}?");
		Tablet.TapText("Yes");
		Tablet.SeeText("OverviewPositionsSummary", "0 of 2 registered");
	}

	[Fact]
	public void Nobody_there_means_nothing_to_switch_on()
	{
		StartMeeting();
		OpenFromMenu("Registrations");
		Tablet.ScrollToText(Quayside);
		Row(Quayside, GroupSwitch).Enabled.ShouldBeFalse();
		Tablet.SeeText("OverviewGroupRowGsr", "No GSR assigned");

		Tablet.Tap("OverviewPositionsTabButton");
		Tablet.SeeText("OverviewPositionRowHolder", "Vacant");
		Row(Archivist, PositionSwitch).Enabled.ShouldBeFalse();
	}

	[Fact]
	public void Details_opens_the_group_or_the_position()
	{
		StartMeeting();
		OpenFromMenu("Registrations");
		Tablet.TapBeside(Harbour, "OverviewGroupRowDetailsButton");
		Tablet.See("VerifyGroupPage");
		Tablet.SeeText(Alex);
		Tablet.Back();

		Tablet.See("RegistrationOverviewPage");
		Tablet.Tap("OverviewPositionsTabButton");
		Tablet.TapBeside(Treasurer, "OverviewPositionRowDetailsButton");
		Tablet.See("VerifyPositionPage");
		Tablet.SeeText(Chris);
	}

	[Fact]
	public void Members_are_found_by_name_by_group_and_by_position()
	{
		StartMeeting();
		OpenFromMenu("Registrations");
		Tablet.Tap("OverviewMembersTabButton");
		Tablet.SeeText("OverviewMembersSummary", "6 members · 4 in a group · 1 in a position");

		Search("lee", Lee);
		Search("Riverside", Jo);
		Search("treasurer", Chris);

		Tablet.Type("OverviewMemberSearchEntry", "nobody");
		Tablet.SeeText("No members");

		Tablet.Tap("OverviewMemberSearchEntryClearButton");
		Tablet.SeeText("OverviewMemberRowName", Alex);
	}

	/// <summary>Search for something only one member matches, and see that member alone.</summary>
	private void Search(string term, string only)
	{
		Tablet.Type("OverviewMemberSearchEntry", term);
		Tablet.Wait($"only \"{only}\" in the list", s =>
			s.ById("OverviewMemberRowName").Select(n => n.Text).SequenceEqual([only]) ? s : null);
	}

	private Driver.ScreenNode Row(string name, string id) =>
		Tablet.Wait($"\"{id}\" beside \"{name}\"", s => s.FindBeside(name, id));

	private bool IsOn(string name, string id) => Row(name, id).Checked;
}
