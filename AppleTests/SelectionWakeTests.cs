// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause. See LICENSE.
using AppleTvControlLibrary.Protocol;
using AppleTV.CrestronDriver.Extension;
using static AppleTV.CrestronDriver.Extension.AppleTvExtensionDriver;

internal static class SelectionWakeTests
	{
	internal static async Task Run (Action<bool, string> check)
		{
		Dictionary<string, ActiveRoute> Route (string audio, string video) =>
			 new ()
				 {
				 ["hdmiOut"] = new ActiveRoute (audio, video)
				 };
		check (ValidateVideoRoute (Route (null, "appleTv")), "video-only selection");
		check (ValidateVideoRoute (Route ("appleTv", "appleTv")), "combined selection");
		check (!ValidateVideoRoute (Route ("appleTv", null)), "audio-only route never wakes");
		foreach (var bad in new Dictionary<string, ActiveRoute>[] {
				null, new(), new() { ["hdmiOut"] = null }, Route(null, null),
				Route("external", "appleTv"), Route("appleTv", "other"),
				new() { ["other"] = new("appleTv", "appleTv") },
				new() { ["hdmiOut"] = new(null, "appleTv"), ["second"] = new(null, "appleTv") }
		  })
			{
			try
				{
				ValidateVideoRoute (bad);
				throw new Exception ("accepted invalid route");
				}
			catch (ArgumentException)
				{
				check (true, "invalid route rejected");
				}
			}

		using var gate = new SemaphoreSlim (1, 1);
		long ms = 0;
		int sends = 0;
		var recovery = new SelectionWake (() => ms);
		SystemStatus status = SystemStatus.Unknown;
		Task Send ()
			{
			sends++;
			return Task.CompletedTask;
			}

		Task<bool> Select () => recovery.TrySendAsync (gate, () => status, Send);
		foreach (SystemStatus state in Enum.GetValues (typeof (SystemStatus)))
			{
			if (state == SystemStatus.Asleep)
				{
				continue;
				}

			status = state;
			check (!await Select () && sends == 0, "no selection wake for " + state);
			}

		status = SystemStatus.Asleep;
		// Successful devicePower:on followed by Home's warm-up delay with stale power feedback.
		recovery.RecordWake ();
		ms = 2006;
		check (!await Select () && sends == 0, "ordinary wake is not repeated at route");
		// Recreate a selection where power was never delivered to this session.
		recovery = new SelectionWake (() => ms);
		check (await Select () && sends == 1, "missing wake recovered at first video route");
		check (!await Select () && sends == 1, "duplicate route ignored");
		ms += 6000;
		check (await Select () && sends == 2, "subsequent selection can retry if still asleep");
		ms += 6000;
		await gate.WaitAsync ();
		var pending = Select ();
		recovery.CancelPending ();
		gate.Release ();
		check (!await pending && sends == 2, "power or pause supersedes waiting selection");
		await gate.WaitAsync ();
		pending = Select ();
		status = SystemStatus.Unknown;
		gate.Release ();
		check (!await pending && sends == 2, "lost session while waiting");
		status = SystemStatus.Asleep;
		try
			{
			await recovery.TrySendAsync (gate, () => status, () => throw new IOException ());
			throw new Exception ("wake failure hidden");
			}
		catch (IOException)
			{
			check (gate.CurrentCount == 1, "failure releases command lock");
			}

		await gate.WaitAsync ();
		var burst = Enumerable.Range (0, 8).Select (_ => Select ()).ToArray ();
		gate.Release ();
		check ((await Task.WhenAll (burst)).Count (b => b) == 1 && sends == 3,
			 "failed send permits retry and simultaneous routes wake only once");
		ms += 6000;
		await gate.WaitAsync ();
		check (!await Select () && sends == 3, "busy session drops stale selection");
		gate.Release ();
		}
	}