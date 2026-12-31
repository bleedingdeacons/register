using TheBleedingDeacons.Intergroup.Register.UiTests.Support;
using static TheBleedingDeacons.Intergroup.Register.UiTests.Support.SampleIntergroup;

namespace TheBleedingDeacons.Intergroup.Register.UiTests.Flows;

/// <summary>Registering a group or an officer, from the main page to Unity.</summary>
public sealed class VerifyFlow : UiTest
{
	[Fact]
	public void A_registered_group_reaches_Unity_when_the_meeting_finishes()
	{
		StartMeeting();
		OpenGroup(Riverside);

		Tablet.Tap("VerifyGroupYesButton");
		Tablet.See("MainPage");

		FinishMeeting().ShouldContain("1 registrations recorded");
		Sent($"/intergroup-meetings/{MeetingId}/register-group").Body.ToString()!.ShouldContain($"{RiversideId}");
	}

	[Fact]
	public void A_registered_officer_reaches_Unity_when_the_meeting_finishes()
	{
		StartMeeting();
		OpenPosition(TreasurerLongName);

		Tablet.Tap("VerifyPositionYesButton");
		Tablet.See("MainPage");

		FinishMeeting().ShouldContain("1 registrations recorded");
		Sent($"/intergroup-meetings/{MeetingId}/register-officer").Body.ToString()!.ShouldContain($"{ChrisId}");
	}

	/// <summary>OnDevice.feature: "The Yes button greys out when nobody can be reached".</summary>
	[Fact]
	public void A_group_with_no_GSR_offers_Sign_up_and_no_Yes()
	{
		StartMeeting();
		OpenGroup(Quayside);

		Tablet.SeeText("VerifyGroupSignUpButton", "Sign-up");
		Tablet.SeeNo("VerifyGroupPage", "VerifyGroupYesButton");
	}

	/// <summary>OnDevice.feature: "A stand-in must give a name".</summary>
	[Fact]
	public void A_stand_in_must_give_a_name()
	{
		StartMeeting();
		OpenGroup(Riverside);

		Tablet.SeeEnabled("VerifyGroupYesButton", enabled: true);
		Tablet.Tap("VerifyGroupStandingInCheckBox");
		Tablet.SeeEnabled("VerifyGroupYesButton", enabled: false);

		Tablet.Type("VerifyGroupStandingInNameEntry", "Pat N");
		Tablet.SeeEnabled("VerifyGroupYesButton", enabled: true);
	}

	[Fact]
	public void A_stand_in_s_name_reaches_Unity()
	{
		StartMeeting();
		OpenGroup(Riverside);
		Tablet.Tap("VerifyGroupStandingInCheckBox");
		Tablet.Type("VerifyGroupStandingInNameEntry", "Pat N");
		Tablet.Tap("VerifyGroupYesButton");
		Tablet.See("MainPage");

		FinishMeeting();
		var registered = Sent("/register-group");
		registered.Bool("gsr_proxy").ShouldBe(true);
		registered.Str("gsr_proxy_name").ShouldBe("Pat N");
	}

	[Fact]
	public void A_GSR_s_email_and_phone_show_only_while_Reveal_is_held()
	{
		StartMeeting();
		OpenGroup(Riverside);

		SeeHeldBack("GroupMemberCard", JoId);
	}

	[Fact]
	public void An_officer_s_email_and_phone_show_only_while_Reveal_is_held()
	{
		StartMeeting();
		OpenPosition(TreasurerLongName);

		Tablet.SeeText("PositionMemberCardRotation", "2028-01-31");
		SeeHeldBack("PositionMemberCard", ChrisId);
	}

	[Fact]
	public void An_officer_is_asked_for_consent_as_well()
	{
		Change(Member(ChrisId, Chris, position: TreasurerId, accepted: "1.0"));
		StartMeeting();
		OpenPosition(TreasurerLongName);

		Tablet.Tap("VerifyPositionYesButton");
		Tablet.SeeText("AcceptTermsTitle", Chris);
		Tablet.Tap("AcceptTermsDeclineButton");
		Tablet.SeeNo("VerifyPositionPage", "AcceptTermsPopup");

		Tablet.Tap("VerifyPositionYesButton");
		Tablet.Tap("AcceptTermsAgreementCheckBox");
		Tablet.Tap("AcceptTermsAcceptButton");
		Tablet.See("MainPage");

		FinishMeeting().ShouldContain("1 registrations recorded");
		Sent($"/members/{ChrisId}/compliance").Bool("accepted").ShouldBe(true);
	}

	/// <summary>OnDevice.feature: "The consent popup names the person being asked".</summary>
	[Fact]
	public void Declining_consent_registers_nothing_and_agreeing_is_sent_to_Unity()
	{
		StartMeeting();
		OpenGroup(OldLibrary);

		Tablet.Tap("VerifyGroupYesButton");
		Tablet.SeeText("AcceptTermsTitle", Morgan).ShouldEndWith(Morgan);
		Tablet.SeeEnabled("AcceptTermsAcceptButton", enabled: false);
		Tablet.Tap("AcceptTermsDeclineButton");
		Tablet.SeeNo("VerifyGroupPage", "AcceptTermsPopup");

		Tablet.Tap("VerifyGroupYesButton");
		Tablet.Tap("AcceptTermsAgreementCheckBox");
		Tablet.Tap("AcceptTermsAcceptButton");
		Tablet.See("MainPage");

		FinishMeeting().ShouldContain("1 compliance records recorded");
		var consent = Sent($"/members/{MorganId}/compliance");
		consent.Bool("accepted").ShouldBe(true);
		consent.Str("version").ShouldBe(PolicyVersion);
	}

	/// <summary>The dots, then the details for as long as the button is down, then the dots again.</summary>
	private void SeeHeldBack(string card, int memberId)
	{
		const string dots = "\u25CF\u25CF\u25CF";
		void Hidden()
		{
			Tablet.SeeText($"{card}EmailText", $"{dots}@example.org");
			Tablet.SeeText($"{card}MobileText", dots);
		}

		Hidden();
		Tablet.WhileHolding($"{card}RevealButton", () =>
		{
			Tablet.SeeText($"{card}EmailText", $"member{memberId}@example.org");
			Tablet.SeeText($"{card}MobileText", $"07400 123{memberId}");
		});
		Hidden();
	}
}
