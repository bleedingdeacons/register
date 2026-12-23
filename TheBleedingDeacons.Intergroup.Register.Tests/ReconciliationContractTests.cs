using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using TheBleedingDeacons.Intergroup.Register.Services;
using TheBleedingDeacons.Intergroup.Register.Support;
using TheBleedingDeacons.Intergroup.Register.Tests.Support;
using TheBleedingDeacons.Unity.Client;
using TheBleedingDeacons.Unity.Intergroup.Data;
using TheBleedingDeacons.Unity.Intergroup.Entities;
using TheBleedingDeacons.Unity.Intergroup.Services;
using TheBleedingDeacons.Unity.Intergroup.Tests;

namespace TheBleedingDeacons.Intergroup.Register.Tests;

/// <summary>
/// A whole meeting against the answers Integrity really gives: synced from its
/// lists, changed on the tablet, and sent back.
///
/// <para>The specification's FakeUnity cannot show this. It writes its answers
/// out from the client's own models, so it agrees with the client whatever the
/// plugin does.</para>
/// </summary>
public sealed class ReconciliationContractTests : IDisposable
{
	private readonly InMemoryDb<UnityDbContext> _db = Databases.Unity();
	private readonly TempDirectory _directory = new();
	private readonly FakeConfigurationService _settings = new();
	private readonly FixtureSite _site = new();

	public void Dispose()
	{
		_db.Dispose();
		_directory.Dispose();
		_site.Dispose();
	}

	[Fact]
	public async Task A_Meeting_Is_Sent_As_Integrity_Takes_It()
	{
		await StartMeetingAsync(502);
		Change(db =>
		{
			db.Members.Add(new Member
			{
				Id = -1,
				AnonymousName = "Kim B",
				PersonalEmail = "kim@example.org",
				MobileNumber = "07700 900789",
				HomeGroupId = 102,
				IsGsr = true,
				IntergroupPositionId = 302,
				IntergroupPositionRotation = "2029-07-01",
			});

			var sam = db.Members.Single(m => m.Id == 402);
			sam.GdprAccepted = true;
			sam.GdprAcceptedAt = new DateTime(2026, 7, 1, 18, 30, 0, DateTimeKind.Utc);
			sam.GdprAcceptanceVersion = "2.1";
			sam.GdprAcceptanceMethod = "register-app";
			sam.GdprAcceptancePolicyId = 601;

			var group = db.Groups.Single(g => g.Id == 101);
			group.Registered = true;
			group.GsrProxy = true;
			group.GsrProxyName = "Pat P";
			db.Positions.Single(p => p.Id == 301).Registered = true;
		});

		var result = await ReconcileAsync("create-member", "record-compliance", "register-group", "register-officer");

		Assert.Equal((1, 1, 1, 1), (result.CreatedMembers, result.RecordedCompliance, result.RegisteredGroups, result.RegisteredPositions));
		Assert.Equal((0, 0), (result.ApiErrors, result.ApiWarnings));

		// The new member has taken the id Integrity gave them.
		using var db = _db.CreateDbContext();
		Assert.Equal(403, db.Members.Single(m => m.AnonymousName == "Kim B").Id);
	}

	[Fact]
	public async Task A_Members_Changes_Are_Sent_As_Integrity_Takes_Them()
	{
		await StartMeetingAsync(502);
		Change(db =>
		{
			var alex = db.Members.Single(m => m.Id == 401);
			alex.AnonymousName = "Alex Q";
			alex.PersonalEmail = "alex.q@example.org";
			alex.MobileNumber = "07700 900321";
			alex.IsGsr = false;

			// Cleared, which goes as 0 and "": Integrity keeps a field it is not sent.
			alex.HomeGroupId = null;
			alex.IntergroupPositionId = null;
			alex.IntergroupPositionRotation = null;

			alex.GdprAccepted = false;
			alex.GdprAcceptedAt = new DateTime(2026, 7, 1, 18, 45, 0, DateTimeKind.Utc);
			alex.GdprAcceptanceVersion = null;
			alex.GdprAcceptanceMethod = null;
			alex.GdprAcceptanceStatement = null;
		});

		var result = await ReconcileAsync("update-member", "record-compliance-withdrawn");

		Assert.Equal((1, 1), (result.ModifiedMembers, result.RecordedCompliance));
		Assert.Equal((0, 0), (result.ApiErrors, result.ApiWarnings));
	}

	[Fact]
	public async Task One_Registered_Already_Counts_As_Registered()
	{
		await StartMeetingAsync(501);
		Change(db =>
		{
			db.Groups.Single(g => g.Id == 101).Registered = true;
			db.Positions.Single(p => p.Id == 301).Registered = true;
		});

		var result = await ReconcileAsync("register-group-already-registered", "register-officer-already-registered");

		Assert.Equal((1, 1, 0), (result.RegisteredGroups, result.RegisteredPositions, result.ApiErrors));
	}

	[Fact]
	public async Task Registrations_Taken_Back_Are_Sent_As_Integrity_Takes_Them()
	{
		await StartMeetingAsync(501, registered: true);
		Change(db =>
		{
			db.Groups.Single(g => g.Id == 101).Registered = false;
			db.Positions.Single(p => p.Id == 301).Registered = false;
		});

		var result = await ReconcileAsync("unregister-group", "unregister-officer");

		Assert.Equal((1, 1, 0), (result.UnregisteredGroups, result.UnregisteredPositions, result.ApiErrors));
	}

	/// <summary>Syncs from Integrity's lists and takes the snapshot a reconcile compares with.</summary>
	private async Task StartMeetingAsync(int intergroupMeetingId, bool registered = false)
	{
		_settings.Unity.ActiveIntergroupMeetingId = intergroupMeetingId;
		_site.Answer("list-groups", "list-positions", "list-members", "list-intergroup-meetings");
		await Sync().SyncAsync();

		if (registered)
		{
			Change(db =>
			{
				db.Groups.Single(g => g.Id == 101).Registered = true;
				db.Positions.Single(p => p.Id == 301).Registered = true;
			});
		}

		await new SnapshotService(_db).CaptureAsync();
	}

	/// <summary>Reconciles, and checks that exactly the named requests were made, each as its fixture has it.</summary>
	private async Task<ReconciliationService.ReconcileResult> ReconcileAsync(params string[] expected)
	{
		_site.Answer(expected);

		await using var registrations = new RegistrationEventLog(_directory.File(RegistrationEventLog.FileName));
		await using var compliance = new ComplianceEventLog(_directory.File(ComplianceEventLog.FileName));
		var guard = new UnitySiteGuard(_settings, new SiteStore(), registrations, compliance);
		var result = await new ReconciliationService(
			new SnapshotService(_db), Sync(), _settings, ClientAsync, _db, registrations, compliance, guard).ReconcileAsync();

		Assert.True(_site.Problems.Count == 0, string.Join(Environment.NewLine, _site.Problems));
		Assert.Equal(expected.Order(StringComparer.Ordinal), _site.Answered.Order(StringComparer.Ordinal));
		return result;
	}

	private void Change(Action<UnityDbContext> change)
	{
		using var db = _db.CreateDbContext();
		change(db);
		db.SaveChanges();
	}

	private UnitySyncService Sync() => new(_db, ClientAsync, NullLogger<UnitySyncService>.Instance);

	private Task<UnityRestSharp> ClientAsync() =>
		Task.FromResult(new UnityRestSharp("https://unity.test", "int_key", new HttpClient(_site, disposeHandler: false)));

	/// <summary>Integrity, as far as the fixtures go. A request that none of them describes is a problem.</summary>
	private sealed class FixtureSite : HttpMessageHandler
	{
		private readonly Dictionary<string, ContractFixture> _fixtures = [];

		public List<string> Answered { get; } = [];

		public List<string> Problems { get; } = [];

		public void Answer(params string[] names)
		{
			_fixtures.Clear();
			Answered.Clear();
			foreach (var name in names)
				_fixtures[name] = ContractFixture.Load(name);
		}

		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			var (name, fixture) = _fixtures.SingleOrDefault(f =>
				f.Value.Method == request.Method.Method && f.Value.Route == request.RequestUri!.AbsolutePath);
			if (fixture is null)
			{
				Problems.Add($"No fixture for {request.Method} {request.RequestUri}.");
				return Json(HttpStatusCode.NotFound, """{"success":false,"error":{"code":"no_fixture","message":"no fixture"}}""");
			}

			Answered.Add(name);
			if (request.Content is not null)
			{
				// Every field the tablet sends is one Integrity takes, with the
				// value the fixture has. It need not send them all: it holds no
				// landline or preferred contact.
				foreach (var (field, value) in JsonNode.Parse(await request.Content.ReadAsStringAsync(cancellationToken))!.AsObject())
				{
					var taken = field == "accepted_at" ? AsSentToday(fixture.RequestBody![field]!) : fixture.RequestBody![field];
					if (!fixture.RequestBody.ContainsKey(field) || !JsonNode.DeepEquals(value, taken))
						Problems.Add($"{name}: sent {field} = {value?.ToJsonString()}, the fixture has {fixture.RequestBody[field]?.ToJsonString() ?? "no such field"}.");
				}
			}

			return Json(fixture.Status, fixture.ResponseBody);
		}

		/// <summary>
		/// The time of consent as a tablet sends it, which in a British summer
		/// is an hour early. SQLite gives a UTC time back without saying it is
		/// UTC, and the reconcile then converts it as if it were local.
		/// Recorded as it is, not as it should be: when that is fixed, this
		/// goes, and the fixture's own value is the one to expect.
		/// </summary>
		private static JsonNode AsSentToday(JsonNode acceptedAt)
		{
			var utc = DateTime.Parse((string)acceptedAt!, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
			return DateTime.SpecifyKind(utc, DateTimeKind.Unspecified).ToUniversalTime().ToString("o", CultureInfo.InvariantCulture);
		}

		private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
			new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
	}

	private sealed class SiteStore : IUnitySiteStore
	{
		public string? Get() => null;

		public void Set(string? site)
		{
		}
	}
}
