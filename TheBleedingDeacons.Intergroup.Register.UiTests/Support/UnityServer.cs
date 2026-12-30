using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using TheBleedingDeacons.Intergroup.Register.Models;
using TheBleedingDeacons.Intergroup.Register.Specs.Support;
using TheBleedingDeacons.Intergroup.Register.Support;

namespace TheBleedingDeacons.Intergroup.Register.UiTests.Support;

/// <summary>
/// The specs' <see cref="FakeUnity"/> on a real port, for an app that is on a
/// tablet and not in this process. It adds what the specs never needed: the
/// API key, checked, and Scrutiny's privacy policy, which the app fetches
/// before every sync.
/// </summary>
public sealed class UnityServer : IDisposable
{
	private readonly HttpListener _listener = new();
	private readonly HttpMessageInvoker _unity;
	private readonly Task _serving;

	public UnityServer(int port = UiTestSettings.UnityPort)
	{
		_unity = new HttpMessageInvoker(Unity, disposeHandler: false);
		_listener.Prefixes.Add($"http://127.0.0.1:{port}/");
		_listener.Start();
		_serving = Task.Run(ServeAsync);
	}

	/// <summary>The intergroup's records, and everything the tablet asked or sent.</summary>
	public FakeUnity Unity { get; } = new();

	/// <summary>The policy members consent to. Null is a site that publishes none.</summary>
	public PrivacyPolicy? Policy { get; set; }

	/// <summary>What went wrong here rather than in the app, for the test to report.</summary>
	public Exception? Failure { get; private set; }

	public void Dispose()
	{
		_listener.Stop();
		_serving.Wait(TimeSpan.FromSeconds(5));
		_listener.Close();
		_unity.Dispose();
		Unity.Dispose();
	}

	/// <summary>One request at a time: <see cref="FakeUnity"/> keeps plain lists.</summary>
	private async Task ServeAsync()
	{
		while (_listener.IsListening)
		{
			HttpListenerContext context;
			try
			{
				context = await _listener.GetContextAsync();
			}
			catch (Exception e) when (e is HttpListenerException or ObjectDisposedException)
			{
				return; // Stopped.
			}

			try
			{
				await AnswerAsync(context);
			}
			catch (Exception e)
			{
				Failure ??= e;
				context.Response.Abort();
			}
		}
	}

	private async Task AnswerAsync(HttpListenerContext context)
	{
		var path = context.Request.Url!.AbsolutePath;
		if (path.StartsWith("/wp-json/scrutiny/", StringComparison.Ordinal))
		{
			await SendAsync(
				context,
				Policy is null ? HttpStatusCode.NotFound : HttpStatusCode.OK,
				JsonSerializer.Serialize(Policy));
			return;
		}

		if (context.Request.Headers["Authorization"] != $"Bearer {UiTestSettings.UnityApiKey}")
		{
			await SendAsync(context, HttpStatusCode.Unauthorized, """{"success":false,"error":{"code":"invalid_api_key","message":"Refused: invalid_api_key"}}""");
			return;
		}

		using var request = new HttpRequestMessage(new HttpMethod(context.Request.HttpMethod), context.Request.Url);
		if (context.Request.HasEntityBody)
		{
			// Passed on byte for byte, as it was sent.
			using var body = new MemoryStream();
			await context.Request.InputStream.CopyToAsync(body);
			request.Content = new ByteArrayContent(body.ToArray());
			request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
		}

		using var response = await _unity.SendAsync(request, CancellationToken.None);
		await SendAsync(context, response.StatusCode, await response.Content.ReadAsStringAsync());
	}

	private static async Task SendAsync(HttpListenerContext context, HttpStatusCode status, string json)
	{
		var body = Encoding.UTF8.GetBytes(json);
		context.Response.StatusCode = (int)status;
		context.Response.ContentType = "application/json";
		context.Response.ContentLength64 = body.Length;
		await context.Response.OutputStream.WriteAsync(body);
		context.Response.Close();
	}
}
