using TheBleedingDeacons.Intergroup.Register.UiTests.Support;
using static TheBleedingDeacons.Intergroup.Register.UiTests.Support.SampleIntergroup;

namespace TheBleedingDeacons.Intergroup.Register.UiTests.Flows;

/// <summary>The Registrations page: who is here, and putting right a mistake.</summary>
public sealed class RegistrationsFlow : UiTest
{
	private const string GroupSwitch = "OverviewGroupRowRegisteredSwitch";
	private const string PositionSwitch = "OverviewPositionRowRegisteredSwitch";

	[Fact]
	public void Switching_a_group_on_asks_first_and_comes_back_to_the_list()
	{
		StartMeeting();
		OpenFromMenu("Registrations");
		Tablet.SeeText("OverviewGroupsSummary", "0 of 4 registered");

		Tablet.TapBeside(Riverside, GroupSwitch);
		Tablet.Tap("VerifyGroupYesButton");

		Tablet.See("RegistrationOverviewPage");
		Tablet.SeeText("OverviewGroupsSummary", "1 of 4 registered");
		IsOn(Riverside, GroupSwitch).ShouldBeTrue();
	}

	[Fact]
	public void A_group_registered_by_mistake_can_be_taken_off_and_never_reaches_Unity()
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
		Tablet.SeeText($"Unregister {Riverside}?");
		Tablet.TapText("Yes");
		Tablet.SeeText("OverviewGroupsSummary", "0 of 4 registered");

		OpenFromMenu("Home");
		FinishMeeting().ShouldContain("0 registrations recorded");
		Unity.Posts("/register-group").ShouldBeEmpty();
	}

	[Fact]
	public void An_officer_is_registered_from_Details_and_a_vacant_position_cannot_be()
	{
		StartMeeting();
		OpenFromMenu("Registrations");
		Tablet.Tap("OverviewPositionsTabButton");
		Tablet.SeeText("OverviewPositionsSummary", "0 of 2 registered");
		Tablet.SeeText("OverviewPositionRowHolder", "Vacant");
		Tablet.Look().FindBeside(Archivist, PositionSwitch).ShouldNotBeNull().Enabled.ShouldBeFalse();

		Tablet.TapBeside(Treasurer, "OverviewPositionRowDetailsButton");
		Tablet.Tap("VerifyPositionYesButton");

		Tablet.SeeText("OverviewPositionsSummary", "1 of 2 registered");
		IsOn(Treasurer, PositionSwitch).ShouldBeTrue();
	}

	[Fact]
	public void Members_are_found_by_name_or_by_group()
	{
		StartMeeting();
		OpenFromMenu("Registrations");
		Tablet.Tap("OverviewMembersTabButton");
		Tablet.SeeText("OverviewMembersSummary", "6 members");

		Tablet.Type("OverviewMemberSearchEntry", "harbour");
		Tablet.SeeText("OverviewMemberRowName", Alex);
		Tablet.SeeText("OverviewMemberRowName", Sam);
		Tablet.Look().FindText(Jo).ShouldBeNull();

		Tablet.Type("OverviewMemberSearchEntry", "nobody at all");
		Tablet.SeeText("No members match");
	}

	/// <summary>Whether a row's switch is on, once the list is there to ask.</summary>
	private bool IsOn(string row, string id) =>
		Tablet.Wait($"\"{id}\" beside \"{row}\"", s => s.FindBeside(row, id)).Checked;
}
