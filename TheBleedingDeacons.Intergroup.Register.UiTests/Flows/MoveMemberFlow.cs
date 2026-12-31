using TheBleedingDeacons.Intergroup.Register.UiTests.Support;
using static TheBleedingDeacons.Intergroup.Register.UiTests.Support.SampleIntergroup;

namespace TheBleedingDeacons.Intergroup.Register.UiTests.Flows;

/// <summary>Moving a member between groups and positions, from Registrations.</summary>
public sealed class MoveMemberFlow : UiTest
{
	[Fact]
	public void A_move_is_confirmed_then_shown_then_sent_to_Unity()
	{
		StartMeeting();
		OpenMove(Lee);

		Tablet.Choose("MoveMemberGroupPicker", Riverside);
		Tablet.Set("MoveMemberGsrSwitch", on: true);
		Tablet.Choose("MoveMemberPositionPicker", Archivist);
		Tablet.Tap("MoveMemberMoveButton");

		Tablet.SeeText($"Move {Lee}?");
		Tablet.SeeText($"Group: No group → {Riverside}");
		Tablet.SeeText("Becomes GSR");
		Tablet.SeeText($"Position: No position → {Archivist}");
		ConfirmMove();

		Tablet.SeeText($"{Riverside} · GSR");
		OpenFromMenu("Home");

		FinishMeeting().ShouldContain("1 members updated");
		var update = Sent($"/members/{LeeId}/update");
		update.Int("home_group_id").ShouldBe(RiversideId);
		update.Bool("is_gsr").ShouldBe(true);
		update.Int("intergroup_position_id").ShouldBe(ArchivistId);
	}

	[Fact]
	public void Cancelling_a_move_changes_nothing()
	{
		StartMeeting();
		OpenMove(Lee);

		Tablet.Choose("MoveMemberGroupPicker", Riverside);
		Tablet.Tap("MoveMemberMoveButton");
		Tablet.SeeText($"Move {Lee}?");
		Tablet.TapText("Cancel");
		Tablet.See("MoveMemberPage");
		Tablet.Tap("MoveMemberCancelButton");

		Tablet.SeeText("OverviewMemberRowGroup", "No group");
		OpenFromMenu("Home");
		FinishMeeting().ShouldContain("0 members updated");
		Unity.Posts("/update").ShouldBeEmpty();
	}

	[Fact]
	public void The_page_names_who_is_already_there()
	{
		StartMeeting();
		OpenMove(Lee);

		Tablet.Choose("MoveMemberGroupPicker", Harbour);
		Tablet.SeeText("MoveMemberGroupNote", Alex).ShouldContain(Sam);
		Tablet.Choose("MoveMemberGroupPicker", Quayside);
		Tablet.SeeText("MoveMemberGroupNote", "no other GSR");

		Tablet.Choose("MoveMemberPositionPicker", Treasurer);
		Tablet.SeeText("MoveMemberPositionNote", $"Also held by: {Chris}");
		Tablet.Choose("MoveMemberPositionPicker", Archivist);
		Tablet.SeeText("MoveMemberPositionNote", "Nobody else");
	}

	[Fact]
	public void A_GSR_who_leaves_their_group_is_no_longer_its_GSR()
	{
		StartMeeting();
		OpenMove(Jo);

		Tablet.Choose("MoveMemberGroupPicker", "No group");
		Tablet.Tap("MoveMemberMoveButton");
		Tablet.SeeText($"Group: {Riverside} · GSR → No group");
		ConfirmMove();
		Tablet.SeeText("OverviewMemberRowGroup", "No group");
		OpenFromMenu("Home");

		FinishMeeting().ShouldContain("1 members updated");
		Sent($"/members/{JoId}/update").Bool("is_gsr").ShouldBe(false);
	}

	[Fact]
	public void Only_the_rotation_date_can_be_changed()
	{
		StartMeeting();
		OpenMove(Chris);

		Tablet.ChooseDate("MoveMemberRotationDatePicker", new DateOnly(2028, 3, 15));
		Tablet.Tap("MoveMemberMoveButton");
		Tablet.SeeText("Rotation: 2028-01-31 → 2028-03-15");
		ConfirmMove();
		OpenFromMenu("Home");

		FinishMeeting();
		Sent($"/members/{ChrisId}/update").Str("intergroup_position_rotation").ShouldBe("2028-03-15");
	}

	/// <summary>To Move Member, for the only member the search leaves in the list.</summary>
	private void OpenMove(string name)
	{
		OpenFromMenu("Registrations");
		Tablet.Tap("OverviewMembersTabButton");
		Tablet.Type("OverviewMemberSearchEntry", name);
		Tablet.TapBeside(name, "OverviewMemberRowMoveButton");
		Tablet.SeeText("MoveMemberName", name);
	}

	/// <summary>The dialog's Move: Android's own id, because the page behind has a Move as well.</summary>
	private void ConfirmMove()
	{
		Tablet.Tap("button1");
		Tablet.See("RegistrationOverviewPage");
	}
}
