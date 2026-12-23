using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBleedingDeacons.Unity.Client;
using TheBleedingDeacons.Unity.Intergroup.Data;
using TheBleedingDeacons.Unity.Intergroup.Services;
using Xunit;

namespace TheBleedingDeacons.Unity.Intergroup.Tests;

/// <summary>
/// A sync fed what Integrity really sends, where <see cref="UnitySyncServiceTests"/>
/// feeds it JSON written by hand for the case in question.
/// </summary>
public sealed class ContractTests : IDisposable
{
	private readonly Microsoft.Data.Sqlite.SqliteConnection _connection = new("DataSource=:memory:");
	private readonly DbContextOptions<UnityDbContext> _options;
	private readonly List<string> _unexpected = [];

	public ContractTests()
	{
		_connection.Open();
		_options = new DbContextOptionsBuilder<UnityDbContext>().UseSqlite(_connection).Options;
		using var db = new UnityDbContext(_options);
		db.Database.EnsureCreated();
	}

	public void Dispose() => _connection.Dispose();

	[Fact]
	public async Task A_Sync_Stores_What_Integrity_Sends()
	{
		var result = await SyncAsync("list-groups", "list-positions", "list-members", "list-intergroup-meetings");

		// Every request was one a fixture answers, page size and all.
		Assert.Empty(_unexpected);
		Assert.Equal((2, 2, 3, 2, 1, 2), (result.Groups, result.Meetings, result.Positions, result.Members, result.Contacts, result.IntergroupMeetings));

		await using var db = new UnityDbContext(_options);

		var group = await db.Groups.SingleAsync(g => g.Id == 101);
		Assert.Equal("Riverside Thursday", group.Name);
		Assert.Equal("riverside@example.org", group.Email);
		Assert.Equal("0117 496 0456", group.Phone);
		Assert.Equal("https://riverside.example.org/", group.Website);
		Assert.Equal("Meets all year.", group.Notes);
		Assert.Equal(7, group.DistrictId);
		Assert.False(group.Registered);

		var bareGroup = await db.Groups.SingleAsync(g => g.Id == 102);
		Assert.Null(bareGroup.Email);
		Assert.Null(bareGroup.DistrictId);

		var meeting = await db.Meetings.SingleAsync(m => m.Id == 201);
		Assert.Equal("Riverside Thursday Big Book", meeting.Name);
		Assert.Equal(4, meeting.Day);
		Assert.Equal("Thursday", meeting.DayOfWeek);
		Assert.Equal("19:30", meeting.Time);
		Assert.Equal("20:45", meeting.EndTime);
		Assert.Equal("Example Hall", meeting.LocationName);
		Assert.Equal("1 Example Street, Bristol, England, BS1 0AA, UK", meeting.Address);
		Assert.Equal("Open, Big Book", meeting.Types);
		Assert.Equal(101, meeting.GroupId);
		Assert.False(meeting.IsOnline);

		var online = await db.Meetings.SingleAsync(m => m.Id == 202);
		Assert.True(online.IsOnline);
		Assert.Equal("https://meet.example.org/riverside", online.OnlineLink);
		Assert.Null(online.LocationName);

		// Integrity masks a group's contacts whatever the key may see.
		var contact = await db.Contacts.SingleAsync();
		Assert.Equal(("Jo R", "j__@e______.org", "***** **0456", 101), (contact.Name, contact.Email, contact.Phone, contact.GroupId));

		var position = await db.Positions.SingleAsync(p => p.Id == 301);
		Assert.Equal("Treasurer", position.ShortDescription);
		Assert.Equal("Treasurer of the Intergroup", position.LongName);
		Assert.Equal("treasurer@example.org", position.Email);
		Assert.Equal((3, 2), (position.MinimumSobriety, position.TermYears));

		var member = await db.Members.SingleAsync(m => m.Id == 401);
		Assert.Equal("Alex T", member.AnonymousName);
		Assert.Equal("alex@example.org", member.PersonalEmail);
		Assert.Equal("07700 900123", member.MobileNumber);
		Assert.True(member.IsGsr);
		Assert.Equal(101, member.HomeGroupId);
		Assert.Equal(301, member.IntergroupPositionId);
		Assert.Equal("2028-04-01", member.IntergroupPositionRotation);
		Assert.True(member.GdprAccepted);
		Assert.Equal(new DateTime(2026, 5, 6, 18, 30, 0, DateTimeKind.Utc), member.GdprAcceptedAt);
		Assert.Equal("2.1", member.GdprAcceptanceVersion);
		Assert.Equal("register-app", member.GdprAcceptanceMethod);
		Assert.Equal("We keep your name and number.", member.GdprAcceptanceStatement);

		var bareMember = await db.Members.SingleAsync(m => m.Id == 402);
		Assert.Null(bareMember.PersonalEmail);
		Assert.Null(bareMember.HomeGroupId);
		Assert.Null(bareMember.IntergroupPositionId);
		Assert.False(bareMember.GdprAccepted);
		Assert.Null(bareMember.GdprAcceptedAt);

		var held = await db.IntergroupMeetings.SingleAsync(m => m.Id == 501);
		Assert.Equal(("May Intergroup", "2026-05-06"), (held.Title, held.Date));
		Assert.Equal("101,102", held.GroupAttendeeIds);
		Assert.Equal("Riverside Thursday, Harbour Newcomers", held.GroupAttendeeNames);
		Assert.Equal("301,302", held.OfficerAttendeeIds);
	}

	/// <summary>
	/// Columns the sync fills from fields Integrity never sends. Recorded as
	/// they are, not as they should be: when one is fixed, this should fail.
	/// </summary>
	[Fact]
	public async Task Some_Columns_Are_Never_Filled()
	{
		await SyncAsync("list-groups", "list-positions", "list-members", "list-intergroup-meetings");

		await using var db = new UnityDbContext(_options);
		Assert.All(await db.Members.ToListAsync(), m => Assert.Equal((null, null), (m.PrivateName, m.Email)));

		// It sends officer_name; the client reads name. Two officers, no names.
		Assert.Equal(", ", (await db.IntergroupMeetings.SingleAsync(m => m.Id == 501)).OfficerAttendeeNames);
	}

	/// <summary>
	/// The one check that these are the plugin's own files. It needs Integrity
	/// checked out beside this repository, so it is skipped in CI.
	/// </summary>
	[Fact]
	public void The_Fixtures_Are_Integritys()
	{
		var root = new DirectoryInfo(AppContext.BaseDirectory);
		while (root is not null && !Directory.Exists(Path.Combine(root.FullName, "TheBleedingDeacons.Unity.Intergroup.Tests")))
			root = root.Parent;

		var theirs = Path.Combine(root?.Parent?.FullName ?? string.Empty, "integrity", "tests", "fixtures", "contract");
		Assert.SkipUnless(Directory.Exists(theirs), "Integrity's fixtures are not checked out beside this repository.");

		Assert.Equal(Contents(theirs), Contents(ContractFixture.Folder));
	}

	private static SortedDictionary<string, string> Contents(string folder) => new(
		Directory.GetFiles(folder, "*.json").ToDictionary(f => Path.GetFileName(f)!, f => File.ReadAllText(f).ReplaceLineEndings("\n")),
		StringComparer.Ordinal);

	/// <summary>Syncs from the named fixtures, noting any request that none of them answers.</summary>
	private Task<UnitySyncService.SyncResult> SyncAsync(params string[] names)
	{
		var fixtures = names.Select(ContractFixture.Load).ToList();

		(HttpStatusCode, string) Respond(Uri uri)
		{
			var answer = fixtures.SingleOrDefault(f => f.Route == uri.AbsolutePath && SameQuery(f.Query, uri.Query));
			if (answer is not null) return (answer.Status, answer.ResponseBody);

			_unexpected.Add(uri.PathAndQuery);
			return (HttpStatusCode.NotFound, """{"success":false,"error":{"code":"no_fixture","message":"no fixture"}}""");
		}

		Task<UnityRestSharp> Client() =>
			Task.FromResult(new UnityRestSharp("https://unity.test", "int_key", new HttpClient(new StubHttpMessageHandler(Respond))));

		return new UnitySyncService(new Factory(_options), Client, NullLogger<UnitySyncService>.Instance).SyncAsync();
	}

	private static bool SameQuery(string a, string b) =>
		a.Split('&').Order(StringComparer.Ordinal).SequenceEqual(b.TrimStart('?').Split('&').Order(StringComparer.Ordinal));

	private sealed class Factory(DbContextOptions<UnityDbContext> options) : IDbContextFactory<UnityDbContext>
	{
		public UnityDbContext CreateDbContext() => new(options);
	}
}
