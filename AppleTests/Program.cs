// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause. See LICENSE.

using System.Net;
using System.Net.Http;

using AppleTV.CrestronDriver.Extension;

using AppleTvControlLibrary.Mrp.PlayerState;
using AppleTvControlLibrary.Mrp.Protobuf;

using MediaFeedback;

using static AppleTV.CrestronDriver.Extension.AppleTvExtensionDriver;

internal static class Program
	{
	private static async Task Main ()
		{
		int count = 0;
		void Check (bool ok, string name)
			{
			if (!ok)
				{
				throw new Exception (name);
				}

			count++;
			Console.WriteLine ("ok " + name);
			}

		async Task Reject<T> (Func<Task> fn, string name) where T : Exception
			{
			try
				{
				await fn ();
				}
			catch (T)
				{
				Check (true, name);
				return;
				}

			throw new Exception (name);
			}

		var callbacksDone = new TaskCompletionSource<bool> (TaskCreationOptions.RunContinuationsAsynchronously);
		int failures = 0;
		var callbacks = new HomeMediaAvailability.OrderedCallbacks (_ => Interlocked.Increment (ref failures));
		var order = new List<int> ();
		object gate = new ();
		lock (gate)
			{
			callbacks.Post (() =>
			{
				lock (gate)
					{
					order.Add (1);
					callbacks.Post (() => callbacksDone.SetResult (true));
					}
			});
			callbacks.Post (() => throw new InvalidOperationException ("expected test failure"));
			callbacks.Post (() => order.Add (2));
			}

		Check (await Task.WhenAny (callbacksDone.Task, Task.Delay (3000)) == callbacksDone.Task && failures == 1 &&
		order.SequenceEqual (new[] { 1, 2 }), "ordered callbacks survive re-entry and failures");
		using (var pairing = new AppleTvNativePairing ())
			{
			AppleTvNativePairing.Attempt retired = pairing.Current;
			pairing.Cancel ();
			Check (retired.Closed && !ReferenceEquals (pairing.Current, retired), "reset retires the prior pairing wizard");
			Check (retired.Apply ("unused", "", out _) != null, "retired pairing rejected before discovery");
			}

		await AvailabilityTests.Run (Check);
		await SelectionWakeTests.Run (Check);
		await StateTests.RunAsync (Check);
		var profiles = new Dictionary<string, string> { { "a", "First" }, { "b", "Alex" }, { "c", "alex" } };
		Check (AppleGestures.Account (profiles, "b") == "b", "exact account id");
		Check (AppleGestures.Account (profiles, " FIRST ") == "a", "case and whitespace");
		foreach (string s in new[] { "alex", "absent", " " })
			{
			await Reject<ArgumentException> (() => Task.FromResult (AppleGestures.Account (profiles, s)), "reject ambiguous or missing " + s);
			}

		foreach (var pair in new[] { ("AppSwitcher", "+Home 45 -Home 110 +Home 45 -Home"), ("ControlCenter", "+Home 950 -Home"), ("HoldMenu", "+Menu 950 -Menu"), ("HoldSelect", "+Select 950 -Select") })
			{
			var log = new List<string> ();
			Task Add (string text)
				{
				log.Add (text);
				return Task.CompletedTask;
				}

			await AppleGestures.PlayAsync (pair.Item1, k => Add ("+" + k), k => Add ("-" + k), d => Add (d.ToString ()));
			Check (string.Join (" ", log) == pair.Item2, pair.Item1);
			log.Clear ();
			await Reject<IOException> (() => AppleGestures.PlayAsync (pair.Item1, k => Add ("+" + k), k => Add ("-" + k), d => throw new IOException ()), pair.Item1 + " error");
			Check (log.Count == 2 && log[1].StartsWith ("-"), pair.Item1 + " releases after failure");
			}

		foreach (bool forward in new[] { true, false })
			{
			foreach (var step in new[] { (CommandFunction.High, "Begin"), (CommandFunction.Low, "End"), (CommandFunction.Pulse, "Pulse") })
				{
				string expected = "SCAN:" + (forward ? "Forward" : "Reverse") + step.Item2;
				Check (AppleTvExtensionDriver.ScanCommand (forward, step.Item1) == expected, expected);
				}
			}

		await Reject<ArgumentOutOfRangeException> (() => Task.FromResult (AppleTvExtensionDriver.ScanCommand (false, (CommandFunction)99)), "invalid scan");
		var states = new MrpPlayerStateManager ();
		var name = "Lounge AppleTV";
		var client = states.GetClient (new NowPlayingClient { BundleIdentifier = "tv.test", DisplayName = "Test TV" });
		typeof (MrpPlayerStateManager).GetProperty ("Client").SetValue (states, client);
		client.HandleSetNowPlayingPlayer (new NowPlayingPlayer { Identifier = "test" });
		var player = states.Playing;
		var md = new ContentItemMetadata { Title = "First & Last", SeriesName = "Test Show", Duration = 3600, ElapsedTime = 1800, PlaybackRate = 1 };
		player.HandleSetState (new SetStateMessage { PlaybackState = PlaybackState.Types.Enum.Playing, PlaybackQueue = new PlaybackQueue { ContentItems = { new ContentItem { Metadata = md } } } });
		var playing = AppleTvNativeLink.ReadPlayback (name, states);
		Check (!playing._confirmedOnDemand, "unknown live flag blocks Pause even with duration");
		md.IsAlwaysLive = true;
		Check (!AppleTvNativeLink.ReadPlayback (name, states)._confirmedOnDemand, "live stream blocks Pause");
		md.IsAlwaysLive = false;
		Check (AppleTvNativeLink.ReadPlayback (name, states)._confirmedOnDemand, "explicitly non-live supports Pause");
		Check (playing.Title == "First & Last" && playing.Detail == "Test Show" && playing.App == "Test TV", "MRP active player");
		Check (playing.Percent == 50 && playing.Time == "30:00 / 1:00:00", "timed item without timestamp");
		Check (Playback.Decode (playing.Encode ()).Summary == playing.Summary, "serialized metadata");
		Directory.CreateDirectory ("work/Media36/samples");
		File.WriteAllBytes ("work/Media36/samples/playing.bin", playing.Encode ());
		player.HandleSetState (new SetStateMessage { PlaybackState = PlaybackState.Types.Enum.Paused });
		md.ElapsedTimeTimestamp = (DateTime.UtcNow - new DateTime (2001, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds - 20;
		var paused = AppleTvNativeLink.ReadPlayback (name, states);
		Check (paused.State == "Paused" && paused.Elapsed == 1800, "pause");
		File.WriteAllBytes ("work/Media36/samples/paused.bin", paused.Encode ());
		md.ClearDuration ();
		md.ElapsedTime = 4;
		Check (!AppleTvNativeLink.ReadPlayback (name, states).Timed, "unknown duration");
		var idle = AppleTvNativeLink.ReadPlayback (name, new MrpPlayerStateManager ());
		Check (idle.State == "Idle" && !idle.Timed && idle.Title == "", "idle clears state");
		File.WriteAllBytes ("work/Media36/samples/idle.bin", idle.Encode ());
		Console.WriteLine ("Apple passed " + count);
		}
	}