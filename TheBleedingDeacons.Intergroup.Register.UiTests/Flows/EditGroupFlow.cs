using TheBleedingDeacons.Intergroup.Register.UiTests.Support;
using static TheBleedingDeacons.Intergroup.Register.UiTests.Support.SampleIntergroup;

namespace TheBleedingDeacons.Intergroup.Register.UiTests.Flows;

/// <summary>Changing who a group's GSRs are, and what Unity is told about it.</summary>
public sealed class EditGroupFlow : UiTest
{
	[Fact]
	public void Editing_a_GSR_shows_on_the_verify_page_and_updates_them_in_Unity()
	{
		StartMeeting();
		EditGroup(Harbour);

		Tablet.TapBeside(Alex, "EditGroupMemberEditButton");
		Tablet.Type("EditGroupNameEntry", "Alex C");
		Tablet.Type("EditGroupPhoneEntry", NewPhone);
		Tablet.Tap("EditGroupSaveButton");
		Tablet.Tap("EditGroupFinishedButton");

		Tablet.See("VerifyGroupPage");
		Tablet.SeeText("Alex C");
		GoHome();

		FinishMeeting().ShouldContain("1 members updated");
		var update = Sent($"/members/{AlexId}/update");
		update.Str("anonymous_name").ShouldBe("Alex C");
		update.Str("mobile_number").ShouldBe(NewPhone);
	}

	[Fact]
	public void Signing_up_a_first_GSR_creates_them_in_Unity()
	{
		StartMeeting();
		OpenGroup(Quayside);

		// Straight to the form: a group with no GSR has nobody to list.
		Tablet.Tap("VerifyGroupSignUpButton");
		Tablet.Type("EditGroupNameEntry", "Pat N");
		Tablet.Type("EditGroupPhoneEntry", NewPhone);
		Tablet.Type("EditGroupEmailEntry", "pat@example.org");
		Tablet.Tap("EditGroupSaveButton");
		Tablet.Tap("EditGroupFinishedButton");

		Tablet.See("VerifyGroupYesButton");
		Tablet.SeeText("Pat N");
		GoHome();

		FinishMeeting().ShouldContain("1 new members created");
		var created = Sent("/members/create");
		created.Str("anonymous_name").ShouldBe("Pat N");
		created.Str("personal_email").ShouldBe("pat@example.org");
		created.Int("home_group_id").ShouldBe(QuaysideId);
		created.Bool("is_gsr").ShouldBe(true);
	}

	[Fact]
	public void A_removal_can_be_undone_until_Finished_is_tapped()
	{
		StartMeeting();
		EditGroup(Harbour);

		Tablet.TapBeside(Sam, "EditGroupMemberRemoveButton");
		Tablet.TapBeside(Sam, "EditGroupMemberUndoButton");
		Tablet.SeeNo("EditGroupPage", "EditGroupMemberUndoButton");

		Tablet.TapBeside(Alex, "EditGroupMemberRemoveButton");
		Tablet.See("EditGroupMemberUndoButton");
		Tablet.Tap("EditGroupFinishedButton");

		Tablet.See("VerifyGroupPage");
		Tablet.SeeText(Sam);
		Tablet.Look().HasText(Alex).ShouldBeFalse();
		GoHome();

		// Only the one removed: the undone removal must leave no trace.
		FinishMeeting();
		var update = Sent("/update");
		update.Path.ShouldEndWith($"/members/{AlexId}/update");
		update.Bool("is_gsr").ShouldBe(false);
	}

	[Fact]
	public void Removing_the_only_GSR_can_be_undone()
	{
		StartMeeting();
		EditGroup(Riverside);

		Tablet.TapBeside(Jo, "EditGroupMemberRemoveButton");
		Tablet.TapBeside(Jo, "EditGroupMemberUndoButton");
		Tablet.See("EditGroupMemberRemoveButton");
		Tablet.Tap("EditGroupFinishedButton");

		Tablet.See("VerifyGroupPage");
		Tablet.SeeText(Jo);
	}

	[Fact]
	public void The_form_says_what_is_wrong_and_will_not_save_it()
	{
		StartMeeting();
		EditGroup(Harbour);

		Tablet.TapBeside(Alex, "EditGroupMemberEditButton");
		Tablet.SeeEnabled("EditGroupSaveButton", enabled: true);

		Tablet.Type("EditGroupNameEntry", Jo);
		Tablet.SeeText("EditGroupNameError", "already exists");
		Tablet.SeeEnabled("EditGroupSaveButton", enabled: false);

		Tablet.Type("EditGroupNameEntry", Alex);
		Tablet.Type("EditGroupPhoneEntry", "12");
		Tablet.SeeText("EditGroupPhoneError", "check the phone number");
		Tablet.SeeEnabled("EditGroupSaveButton", enabled: false);

		Tablet.Type("EditGroupPhoneEntry", NewPhone);
		Tablet.SeeEnabled("EditGroupSaveButton", enabled: true);
	}

	/// <summary>To the list of a group's GSRs.</summary>
	private void EditGroup(string name)
	{
		OpenGroup(name);
		Tablet.Tap("VerifyGroupNoButton");
		Tablet.See("EditGroupMemberEditButton");
	}
}
