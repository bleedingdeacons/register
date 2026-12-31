using TheBleedingDeacons.Intergroup.Register.Models;
using TheBleedingDeacons.Unity.Models;

namespace TheBleedingDeacons.Intergroup.Register.UiTests.Support;

/// <summary>
/// The intergroup every UI test starts from. All of it is invented: no real
/// member, group or number belongs here.
/// </summary>
public static class SampleIntergroup
{
	public const string Day = "Thursday";
	public const string PolicyVersion = "2.0";

	/// <summary>One GSR, who has accepted the current policy.</summary>
	public const int RiversideId = 101;
	public const string Riverside = "Riverside Thursday";
	public const int JoId = 401;
	public const string Jo = "Jo R";

	/// <summary>Two GSRs.</summary>
	public const int HarbourId = 102;
	public const string Harbour = "Harbour Newcomers";
	public const int AlexId = 402;
	public const string Alex = "Alex B";
	public const int SamId = 403;
	public const string Sam = "Sam T";

	/// <summary>No GSR.</summary>
	public const int QuaysideId = 103;
	public const string Quayside = "Quayside Steps";

	/// <summary>A GSR who accepted an earlier version of the policy.</summary>
	public const int OldLibraryId = 104;
	public const string OldLibrary = "Old Library";
	public const int MorganId = 404;
	public const string Morgan = "Morgan F";

	public const int TreasurerId = 301;
	public const string Treasurer = "Treasurer";
	public const string TreasurerLongName = "Treasurer of the Intergroup";
	public const int ChrisId = 405;
	public const string Chris = "Chris P";

	/// <summary>Nobody holds it.</summary>
	public const int ArchivistId = 302;
	public const string Archivist = "Archivist";
	public const string ArchivistLongName = "Archivist of the Intergroup";

	/// <summary>In no group and no position.</summary>
	public const int LeeId = 406;
	public const string Lee = "Lee W";

	public const int MeetingId = 501;
	public const string MeetingTitle = "January Intergroup";

	/// <summary>A number the app accepts, for tests to type.</summary>
	public const string NewPhone = "07400 123999";

	public static void Fill(UnityServer server)
	{
		server.Policy = new PrivacyPolicy
		{
			Id = 1,
			Title = "Privacy Policy",
			Version = PolicyVersion,
			Active = true,
			// Short enough to need no scrolling. The arrow that asks for a scroll
			// never stops moving, and UI Automator cannot read a moving screen.
			Policy = "We keep your name and number so the intergroup can reach you.",
			Modified = "2026-12-01 10:00:00",
		};

		server.Unity.Groups.AddRange(
		[
			Group(RiversideId, Riverside),
			Group(HarbourId, Harbour),
			Group(QuaysideId, Quayside),
			Group(OldLibraryId, OldLibrary),
		]);

		server.Unity.Positions.AddRange(
		[
			new Position { Id = TreasurerId, ShortDescription = Treasurer, LongName = TreasurerLongName, TermYears = 2 },
			new Position { Id = ArchivistId, ShortDescription = Archivist, LongName = ArchivistLongName, TermYears = 2 },
		]);

		server.Unity.Members.AddRange(
		[
			Member(JoId, Jo, group: RiversideId),
			Member(AlexId, Alex, group: HarbourId),
			Member(SamId, Sam, group: HarbourId),
			Member(MorganId, Morgan, group: OldLibraryId, accepted: "1.0"),
			Member(ChrisId, Chris, position: TreasurerId),
			Member(LeeId, Lee),
		]);

		server.Unity.IntergroupMeetings.Add(new IntergroupMeeting { Id = MeetingId, Title = MeetingTitle, Date = "2027-01-14" });
	}

	/// <summary>A group with one Thursday meeting. Public so a test can change one before it loads Unity.</summary>
	public static Group Group(int id, string name, bool online = false) => new()
	{
		Id = id,
		Title = name,
		Email = $"group{id}@example.org",
		MeetingIds = [id + 100],
		Meetings =
		[
			new Meeting { Id = id + 100, Name = name, Day = 4, DayOfWeek = Day, Time = "19:30", State = "publish", IsOnline = online },
		],
	};

	/// <summary>A member who has agreed to the policy; one with a group is its GSR.</summary>
	public static Member Member(int id, string name, int? group = null, int? position = null, string accepted = PolicyVersion) => new()
	{
		Id = id,
		AnonymousName = name,
		PersonalEmail = $"member{id}@example.org",
		MobileNumber = $"07400 123{id}",
		HomeGroupId = group,
		IsGsr = group is not null,
		IntergroupPositionId = position,
		IntergroupPositionRotation = position is null ? string.Empty : "2028-01-31",
		GdprCompliance = new GdprCompliance
		{
			Accepted = true,
			AcceptedAt = new DateTime(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc),
			Version = accepted,
			Method = "register-app",
		},
	};
}
