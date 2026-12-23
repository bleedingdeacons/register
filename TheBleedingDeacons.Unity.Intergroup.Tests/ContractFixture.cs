using System.Net;
using System.Text.Json.Nodes;

namespace TheBleedingDeacons.Unity.Intergroup.Tests;

/// <summary>
/// One request to Integrity and its whole answer, as the plugin really gives
/// it. The files in Fixtures are Integrity's own, copied: its tests compare
/// them with what its controllers send. See "The API contract" in the README.
/// Register.Tests links this file and the folder.
/// </summary>
public sealed class ContractFixture
{
	private readonly JsonNode _json;

	private ContractFixture(JsonNode json) => _json = json;

	public static string Folder => Path.Combine(AppContext.BaseDirectory, "Fixtures");

	public string Method => (string)_json["request"]!["method"]!;

	public string Route => "/wp-json" + (string)_json["request"]!["path"]!;

	/// <summary>The query string, in the order the file gives it.</summary>
	public string Query => string.Join('&', _json["request"]!["query"]?.AsObject().Select(p => $"{p.Key}={p.Value}") ?? []);

	public JsonObject? RequestBody => _json["request"]!["body"]?.AsObject();

	public HttpStatusCode Status => (HttpStatusCode)(int)_json["response"]!["status"]!;

	public string ResponseBody => _json["response"]!["body"]!.ToJsonString();

	public static ContractFixture Load(string name) => new(Read(name));

	public static JsonNode Read(string name) => JsonNode.Parse(File.ReadAllText(Path.Combine(Folder, name + ".json")))!;
}
