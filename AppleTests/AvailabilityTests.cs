// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause. See LICENSE.
using AppleTV.CrestronDriver.Extension;
internal static class AvailabilityTests
	{
	internal static async Task Run (Action<bool, string> check)
		{
		check (AppleTvNativeLink.SameDevice ("abc", "ABC"), "same authenticated service ID");
		check (!AppleTvNativeLink.SameDevice ("abc", "xyz") && !AppleTvNativeLink.SameDevice ("", "") &&
			 !AppleTvNativeLink.SameDevice (null, null), "unknown or different device rejected");
		var first = new TaskCompletionSource<bool> (TaskCreationOptions.RunContinuationsAsynchronously);
		var seen = new TaskCompletionSource<bool> (TaskCreationOptions.RunContinuationsAsynchronously);
		bool online = false;
		bool control = false;
		bool weak = true;
		bool other = true;
		bool stale = true;
		int probes = 0;
		using var a = new CompanionAvailability (new object (), x => online = x, x => control = x,
			 (id, ct) =>
			{
				Interlocked.Increment (ref probes);
				return Task.FromResult (id == "A");
			});
		using var b = new CompanionAvailability (new object (), x => weak = x, _ =>
		{
		}, (_, ct) => Task.FromResult (false));
		using var c = new CompanionAvailability (new object (), x => other = x, _ =>
		{
		}, (_, ct) => throw new IOException ());
		using var d = new CompanionAvailability (new object (), x => stale = x, _ =>
		{
		}, (id, ct) =>
		{
			if (id == "old")
				{
				seen.TrySetResult (true);
				return first.Task;
				}

			return Task.FromResult (false);
		});
		a.Report ();
		a.Unavailable ("A");
		check (!control && !online && probes == 0, "disabled retains immediate legacy loss");
		a.Enable (true);
		a.Unavailable ("A");
		check (!control && !online && probes == 0, "startup cannot establish presence");
		a.Report ();
		a.Unavailable ("A");
		check (!control && online, "immediate control loss, held Home feedback");
		foreach (var guard in new[] { b, c, d })
			{
			guard.Enable (true);
			guard.Report ();
			}

		b.Unavailable ("B");
		c.Unavailable ("C");
		d.Unavailable ("old");
		await Task.WhenAny (seen.Task, Task.Delay (1800));
		check (seen.Task.IsCompleted, "discovery attempted");
		d.Unavailable (null, true);
		check (!stale, "unconfiguration bypasses grace");
		d.Report ();
		d.Unavailable ("new");
		first.SetResult (true);
		await Task.Delay (4600);
		b.Unavailable ("B");
		await Task.Delay (6400);
		check (!weak && !other && !stale, "failure, repeated loss and late old discovery cannot renew");
		check (online && !control && probes >= 2, "fresh presence beyond ten seconds without control");
		a.Report ();
		check (control && online, "real session restores control");
		a.Unavailable ("A");
		a.Enable (false);
		check (!control && !online, "disable releases pending hold");
		a.Enable (true);
		a.Report ();
		a.Unavailable ("A");
		a.Report ();
		check (online && control, "quick reconnect");
		a.Dispose ();
		a.Unavailable ("A");
		a.Report ();
		check (!a.Connected, "disposed session stays closed");
		}
	}