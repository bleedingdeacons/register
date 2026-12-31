using TheBleedingDeacons.Intergroup.Register.UiTests.Support;
using static TheBleedingDeacons.Intergroup.Register.UiTests.Support.SampleIntergroup;

namespace TheBleedingDeacons.Intergroup.Register.UiTests.Flows;

/// <summary>Finding a group, what its page shows, and the Settings that change how registering goes.</summary>
public sealed class RegisteringOptionsFlow : UiTest
{
	private const string EveningOnline = "Evening Online";

	[Fact]
	public void Online_groups_are_listed_apart_from_face_to_face_ones()
	{
		Unity.Groups.Add(Group(105, EveningOnline, online: true));
		StartMeeting();

		Tablet.Tap("MainGroupRepresentativeButton");
		Tablet.Tap("TypeSelectionOnlineButton");
		Tablet.See("DaySelectionPage");
		Tablet.ScrollToText(Day);
		Tablet.TapText(Day);
		Tablet.SeeText(EveningOnline);
		Tablet.Look().FindText(Riverside).ShouldBeNull();

		Tablet.Back();
		Tablet.ScrollToText("Monday");
		Tablet.TapText("Monday");
		Tablet.SeeText("No groups found");
	}

	/// <summary>These pages once came up blank the second time.</summary>
	[Fact]
	public void The_lists_are_still_there_for_the_next_person()
	{
		StartMeeting();
		OpenGroup(Riverside);
		GoHome();
		OpenGroup(Harbour);
		GoHome();
		OpenPosition(TreasurerLongName);
		GoHome();
		OpenPosition(ArchivistLongName);
	}

	[Fact]
	public void Contact_details_are_masked_until_Reveal_is_held()
	{
		StartMeeting();
		OpenGroup(Riverside);
		SeeMasked();

		Tablet.WhileHolding("GroupMemberCardRevealButton", () =>
		{
			Tablet.SeeText("GroupMemberCardEmailText", $"member{JoId}@example.org");
			Tablet.SeeText("GroupMemberCardMobileText", $"07400 123{JoId}");
		});

		SeeMasked();

		void SeeMasked()
		{
			Tablet.SeeText("GroupMemberCardEmailText", "m●●●●●●●●@example.org");
			Tablet.SeeText("GroupMemberCardMobileText", "●●●●●●● 3401");
		}
	}

	[Fact]
	public void A_stand_in_is_named_in_Registrations_and_in_Unity()
	{
		StartMeeting();
		OpenGroup(Riverside);
		Tablet.Tap("VerifyGroupStandingInCheckBox");
		Tablet.Type("VerifyGroupStandingInNameEntry", "Pat N");
		Tablet.Tap("VerifyGroupYesButton");
		Tablet.See("MainPage");

		OpenFromMenu("Registrations");
		Tablet.SeeText("OverviewGroupRowGsr", "Proxy: Pat N");
		OpenFromMenu("Home");

		FinishMeeting();
		var registration = Sent($"/intergroup-meetings/{MeetingId}/register-group");
		registration.Bool("gsr_proxy").ShouldBe(true);
		registration.Str("gsr_proxy_name").ShouldBe("Pat N");
	}

	[Theory]
	[InlineData(true, 2)]
	[InlineData(false, 1)]
	public void A_group_s_officer_is_registered_with_it_when_Settings_says_so(bool on, int registrations)
	{
		Unity.Members.RemoveAll(m => m.Id == JoId);
		Unity.Members.Add(Member(JoId, Jo, group: RiversideId, position: ArchivistId));
		StartMeeting();
		Switch("SettingsAutoRegisterPositionsSwitch", on);

		OpenGroup(Riverside);
		Tablet.Tap("VerifyGroupYesButton");
		Tablet.See("MainPage");

		FinishMeeting().ShouldContain($"{registrations} registrations recorded");
		Unity.Posts("/register-officer").Count().ShouldBe(registrations - 1);
	}

	[Fact]
	public void The_single_GSR_shortcut_opens_the_form_and_registers_on_Finished()
	{
		StartMeeting();
		Switch("SettingsSingleGsrShortcutSwitch", on: true);

		OpenGroup(Riverside);
		Tablet.Tap("VerifyGroupNoButton");
		Tablet.Type("EditGroupNameEntry", "Jo S");
		Tablet.Tap("EditGroupSaveButton");
		Tablet.Tap("EditGroupFinishedButton");
		Tablet.See("MainPage");

		FinishMeeting().ShouldContain("1 registrations recorded");
		Sent($"/members/{JoId}/update").Str("anonymous_name").ShouldBe("Jo S");
	}

	[Fact]
	public void A_welcome_email_is_queued_when_Settings_says_so()
	{
		StartMeeting();
		Switch("SettingsWelcomeEmailSwitch", on: true);

		OpenGroup(Riverside);
		Tablet.Tap("VerifyGroupYesButton");
		Tablet.See("MainPage");

		OpenFromMenu("Settings");
		Tablet.Tap("SettingsEmailStatusButton");
		Tablet.SeeText("EmailStatusRowTo", $"member{JoId}@example.org");
		Tablet.SeeText("EmailStatusRowSubject", $"Registered: {Riverside}");
	}

	[Fact]
	public void No_welcome_email_is_queued_while_the_switch_is_off()
	{
		StartMeeting();
		Switch("SettingsWelcomeEmailSwitch", on: false);

		OpenGroup(Riverside);
		Tablet.Tap("VerifyGroupYesButton");
		Tablet.See("MainPage");

		OpenFromMenu("Settings");
		Tablet.Tap("SettingsEmailStatusButton");
		Tablet.SeeText("No emails in queue");
	}
}
