using System.Globalization;
using TheBleedingDeacons.Intergroup.Register.UiTests.Support;
using static TheBleedingDeacons.Intergroup.Register.UiTests.Support.SampleIntergroup;

namespace TheBleedingDeacons.Intergroup.Register.UiTests.Flows;

/// <summary>Changing who holds a position, and what Unity is told about it.</summary>
public sealed class EditPositionFlow : UiTest
{
	[Fact]
	public void Editing_a_holder_updates_them_in_Unity()
	{
		StartMeeting();
		EditPosition(TreasurerLongName);

		Tablet.TapBeside(Chris, "EditPositionHolderEditButton");
		Tablet.Type("EditPositionPhoneEntry", NewPhone);
		Tablet.Tap("EditPositionSaveButton");
		Tablet.Tap("EditPositionOkButton");
		Tablet.See("VerifyPositionPage");
		GoHome();

		FinishMeeting().ShouldContain("1 members updated");
		Sent($"/members/{ChrisId}/update").Str("mobile_number").ShouldBe(NewPhone);
	}

	[Fact]
	public void Removing_the_only_holder_leaves_the_position_empty()
	{
		StartMeeting();
		EditPosition(TreasurerLongName);

		Tablet.TapBeside(Chris, "EditPositionHolderRemoveButton");
		Tablet.Tap("EditPositionOkButton");

		Tablet.See("VerifyPositionEmptyState");
		GoHome();
		FinishMeeting();
		Sent($"/members/{ChrisId}/update").Int("intergroup_position_id").ShouldBe(0, "0 is how Unity is told: no position");
	}

	[Fact]
	public void Removing_the_only_holder_can_be_undone()
	{
		StartMeeting();
		EditPosition(TreasurerLongName);

		Tablet.TapBeside(Chris, "EditPositionHolderRemoveButton");
		Tablet.TapBeside(Chris, "EditPositionHolderUndoButton");
		Tablet.See("EditPositionHolderRemoveButton");
		Tablet.Tap("EditPositionOkButton");

		Tablet.See("VerifyPositionPage");
		Tablet.SeeText(Chris);
	}

	[Fact]
	public void Adding_a_holder_is_off_until_Settings_allows_it()
	{
		StartMeeting();
		EditPosition(ArchivistLongName);
		Tablet.SeeNo("EditPositionPage", "EditPositionAddButton");
		GoHome();

		OpenFromMenu("Settings");
		Tablet.Set("SettingsAddPositionHolderSwitch", on: true);
		OpenFromMenu("Home");

		EditPosition(ArchivistLongName);
		Tablet.Tap("EditPositionAddButton");
		Tablet.Type("EditPositionNameEntry", "Pat N");
		Tablet.Type("EditPositionPhoneEntry", NewPhone);
		Tablet.Type("EditPositionEmailEntry", "pat@example.org");
		Tablet.AcceptDay("EditPositionRotationDatePicker");
		Tablet.Tap("EditPositionSaveButton");
		Tablet.Tap("EditPositionOkButton");
		Tablet.See("VerifyPositionPage");
		Tablet.SeeText("Pat N");
		GoHome();

		FinishMeeting().ShouldContain("1 new members created");
		var created = Sent("/members/create");
		created.Str("anonymous_name").ShouldBe("Pat N");
		created.Int("intergroup_position_id").ShouldBe(ArchivistId);
		created.Str("intergroup_position_rotation").ShouldBe(DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
	}

	[Fact]
	public void A_new_rotation_date_reaches_Unity()
	{
		StartMeeting();
		EditPosition(TreasurerLongName);

		Tablet.TapBeside(Chris, "EditPositionHolderEditButton");
		Tablet.ChooseDate("EditPositionRotationDatePicker", new DateOnly(2028, 3, 15));
		Tablet.Tap("EditPositionSaveButton");
		Tablet.Tap("EditPositionOkButton");
		Tablet.SeeText("PositionMemberCardRotation", "2028-03-15");
		GoHome();

		FinishMeeting().ShouldContain("1 members updated");
		Sent($"/members/{ChrisId}/update").Str("intergroup_position_rotation").ShouldBe("2028-03-15");
	}

	[Fact]
	public void Cancelling_the_page_asks_first_and_then_undoes_a_removal()
	{
		StartMeeting();
		EditPosition(TreasurerLongName);

		Tablet.TapBeside(Chris, "EditPositionHolderRemoveButton");
		Tablet.Tap("EditPositionCancelPageButton");
		Tablet.TapText("Keep Editing");
		Tablet.See("EditPositionHolderUndoButton");
		Tablet.Tap("EditPositionCancelPageButton");
		Tablet.TapText("Discard");

		Tablet.See("VerifyPositionPage");
		Tablet.SeeText(Chris);
		GoHome();
		FinishMeeting().ShouldContain("0 members updated");
		Unity.Posts("/update").ShouldBeEmpty();
	}

	[Fact]
	public void Cancel_asks_before_it_loses_what_was_typed()
	{
		StartMeeting();
		EditPosition(TreasurerLongName);
		Tablet.TapBeside(Chris, "EditPositionHolderEditButton");
		Tablet.Type("EditPositionNameEntry", "Chris Q");

		Tablet.Tap("EditPositionCancelEditButton");
		Tablet.TapText("No");
		Tablet.SeeText("EditPositionNameEntryInput", "Chris Q");

		Tablet.Tap("EditPositionCancelEditButton");
		Tablet.TapText("Yes");
		Tablet.SeeText("PositionMemberCardName", Chris);
	}

	[Fact]
	public void The_form_says_what_is_wrong_and_will_not_save_it()
	{
		StartMeeting();
		EditPosition(TreasurerLongName);
		Tablet.TapBeside(Chris, "EditPositionHolderEditButton");

		Tablet.Type("EditPositionNameEntry", Jo);
		Tablet.SeeText("EditPositionNameError", "already exists");
		Tablet.Type("EditPositionNameEntry", Chris);

		Tablet.Type("EditPositionPhoneEntry", "12");
		Tablet.SeeText("EditPositionPhoneError", "check the phone number");
		Tablet.Type("EditPositionPhoneEntry", NewPhone);

		Tablet.Type("EditPositionEmailEntry", "treasurer@aa-bristol.org");
		Tablet.SeeText("EditPositionEmailError", "not their aa-bristol.org service address");
		Tablet.Tap("EditPositionSaveButton");
		Tablet.SeeText("Please fix the form errors before saving.");
		Tablet.TapText("OK");
		Tablet.See("EditPositionSaveButton");
	}

	private void EditPosition(string longName)
	{
		OpenPosition(longName);
		Tablet.Tap("VerifyPositionNoButton");
		Tablet.See("EditPositionPage");
	}
}
