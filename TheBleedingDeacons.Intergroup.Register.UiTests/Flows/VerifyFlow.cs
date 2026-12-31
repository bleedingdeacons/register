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

	[Fact]
	public void An_officer_s_details_are_masked_until_Reveal_is_held()
	{
		StartMeeting();
		OpenPosition(TreasurerLongName);
		Tablet.SeeText("PositionMemberCardRotation", "2028-01-31");
		SeeMasked();

		Tablet.WhileHolding("PositionMemberCardRevealButton", () =>
		{
			Tablet.SeeText("PositionMemberCardEmailText", $"member{ChrisId}@example.org");
			Tablet.SeeText("PositionMemberCardMobileText", $"07400 123{ChrisId}");
		});

		SeeMasked();

		void SeeMasked()
		{
			Tablet.SeeText("PositionMemberCardEmailText", "\u25CF@example.org");
			Tablet.SeeText("PositionMemberCardMobileText", "\u25CF 3405");
		}
	}

	[Fact]
	public void An_officer_is_asked_for_consent_as_well()
	{
		Unity.Members.RemoveAll(m => m.Id == ChrisId);
		Unity.Members.Add(Member(ChrisId, Chris, position: TreasurerId, accepted: "1.0"));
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
}
