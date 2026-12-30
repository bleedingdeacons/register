using System.Net;
using TheBleedingDeacons.Intergroup.Register.Support;
using TheBleedingDeacons.Unity.Client;
using static TheBleedingDeacons.Intergroup.Register.UiTests.Support.SampleIntergroup;

namespace TheBleedingDeacons.Intergroup.Register.UiTests.Support;

/// <summary>The stand-in Unity, asked by the client the tablet uses. These need no device.</summary>
[Collection(nameof(OneTabletCollection))]
public sealed class UnityServerTests : IDisposable
{
	private readonly HttpClient _http = new();
	private readonly UnityServer _server = new();

	public UnityServerTests() => Fill(_server);

	public void Dispose()
	{
		_http.Dispose();
		_server.Dispose();
	}

	[Fact]
	public async Task It_serves_the_sample_intergroup_to_the_real_client()
	{
		var ct = TestContext.Current.CancellationToken;
		using var client = Client(UiTestSettings.UnityApiKey);

		var groups = await client.GetGroupsAsync(expandMeetings: true, cancellationToken: ct);
		var members = await client.GetMembersAsync(cancellationToken: ct);

		groups.Data.ShouldNotBeNull().Count.ShouldBe(4);
		groups.Data.ShouldAllBe(g => g.Meetings.Single().DayOfWeek == Day);
		members.Data.ShouldNotBeNull().Single(m => m.Id == MorganId).GdprCompliance!.Version.ShouldBe("1.0");
		_server.Failure.ShouldBeNull();
	}

	[Fact]
	public async Task It_refuses_a_wrong_key()
	{
		using var client = Client("somebody-else");

		var groups = await client.GetGroupsAsync(cancellationToken: TestContext.Current.CancellationToken);

		groups.Success.ShouldBeFalse();
		_server.Unity.Calls.ShouldBeEmpty();
	}

	[Fact]
	public async Task It_publishes_the_policy_until_there_is_none()
	{
		var ct = TestContext.Current.CancellationToken;
		var url = $"{UiTestSettings.UnityBaseUrl}/wp-json/scrutiny/v1/privacy-policies/active";

		(await _http.GetStringAsync(url, ct)).ShouldContain($"\"version\":\"{PolicyVersion}\"");

		_server.Policy = null;
		(await _http.GetAsync(url, ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
	}

	private UnityRestSharp Client(string key) => new(UiTestSettings.UnityBaseUrl, key, _http, allowInsecureBaseUrl: true);
}
