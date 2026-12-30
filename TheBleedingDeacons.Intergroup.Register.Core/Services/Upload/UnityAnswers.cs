using TheBleedingDeacons.Unity.Client;

namespace TheBleedingDeacons.Intergroup.Register.Services.Upload;

/// <summary>Reads what Unity said when it did not do as asked.</summary>
internal static class UnityAnswers
{
	/// <summary>
	/// Whether a failed call is one a retry may fix: Unity unreachable or
	/// not answering as itself (no response, a 5xx, a timeout or rate
	/// limit, an HTML page from something in front of it), or refusing
	/// this tablet's key, which is fixed in configuration, not by losing
	/// the change. Anything else is Unity refusing the change itself.
	/// </summary>
	public static bool IsTemporary<T>(ApiResponse<T> response) where T : class =>
		response.StatusCode is 0 or 401 or 403 or 408 or 429 or >= 500
		|| response.Error?.Code is "network_error" or "parse_error" or "unexpected_response";

	public static string RefusalReason<T>(ApiResponse<T> response) where T : class =>
		response.Error?.Message is { Length: > 0 } message
			? message
			: $"HTTP {response.StatusCode}";

	/// <summary>
	/// Returns true when the API response indicates the group/position is
	/// already registered for this meeting. Treated as success on register-calls
	/// so the user can still proceed to Completed and purge the database.
	///
	/// <para>
	/// Two recognition paths, either of which is sufficient:
	/// </para>
	/// <list type="number">
	/// <item><b>HTTP 409 Conflict</b> — the REST-correct status for a duplicate
	///       resource. The WordPress plugin returns this for repeat register-*
	///       calls regardless of the JSON body shape, so we treat 409 from a
	///       register endpoint as "already registered" without inspecting the
	///       body. This handles bodies that say "conflict" / "duplicate entry"
	///       / arrive non-JSON / arrive empty.</item>
	/// <item><b>Keyword match</b> — kept as a backstop for any non-409 path
	///       that surfaces the same condition (e.g. a 200 with success=false,
	///       or a 400 with a "duplicate" code).</item>
	/// </list>
	/// </summary>
	public static bool IsAlreadyRegisteredError<T>(ApiResponse<T> response) where T : class
	{
		// Status-based: a register-* POST returning 409 is "already registered".
		if (response.StatusCode == 409) return true;

		var error = response.Error;
		if (error is null) return false;

		var code = error.Code?.ToLowerInvariant() ?? string.Empty;
		var msg = error.Message?.ToLowerInvariant() ?? string.Empty;

		return code.Contains("already", StringComparison.Ordinal) || code.Contains("duplicate", StringComparison.Ordinal) || code.Contains("exists", StringComparison.Ordinal)
			|| msg.Contains("already registered", StringComparison.Ordinal) || msg.Contains("already exists", StringComparison.Ordinal);
	}

	/// <summary>
	/// Formats every diagnostic field on an <see cref="ApiResponse{T}"/> into a
	/// single string for inclusion in a failure log line. Surfaces the HTTP
	/// status, error code, error message, and rate-limit headers — everything
	/// the client returned. Pair this with the Warning-level dump that
	/// the client writes for 400/401/403 (which includes
	/// request/response headers and bodies) to get full forensic detail.
	/// </summary>
	public static string FormatApiFailure<T>(ApiResponse<T> response) where T : class
	{
		var status = response.StatusCode;
		var code = response.Error?.Code ?? "(no code)";
		var message = response.Error?.Message ?? "(no message)";

		var rl = response.RateLimit;
		var rateLimit = rl is null
			? "(no rate-limit headers)"
			: $"limit={rl.Limit}, remaining={rl.Remaining}, reset={rl.Reset} ({rl.ResetDateTime:O})";

		return $"HTTP {status}, code={code}, message=\"{message}\", rate-limit: {rateLimit}";
	}
}
