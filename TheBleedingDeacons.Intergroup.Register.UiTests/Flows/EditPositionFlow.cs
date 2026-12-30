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

	private void EditPosition(string longName)
	{
		OpenPosition(longName);
		Tablet.Tap("VerifyPositionNoButton");
		Tablet.See("EditPositionPage");
	}
}
