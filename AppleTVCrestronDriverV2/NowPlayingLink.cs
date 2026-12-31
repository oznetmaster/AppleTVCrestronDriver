// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause. See LICENSE.
#if !NATIVE_VIDEO_SIMULATION && !NATIVE_VIDEO_PAIR_VERIFY
using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

using AppleTvControlLibrary.Auth;
using AppleTvControlLibrary.Discovery.AirPlay;
using AppleTvControlLibrary.Mrp.AirPlay;
using AppleTvControlLibrary.Mrp.AirPlay.Auth;
using AppleTvControlLibrary.Mrp.AirPlay.Http;
using AppleTvControlLibrary.Mrp.PlayerState;
using AppleTvControlLibrary.Mrp.Protocol;

using Crestron.DeviceDrivers.EntityModel;
using Crestron.DeviceDrivers.EntityModel.Data;
using Crestron.DeviceDrivers.SDK.EntityModel.Attributes;

using MediaFeedback;

namespace AppleTV.CrestronDriver.Extension;

public sealed class AppleMediaInfo : Crestron.DeviceDrivers.SDK.EntityModel.ExtensionObject
	{
	public AppleMediaInfo ()
		{
		ExtensionObjectId = "nowPlaying";
		}

	[EntityProperty (Id = "title")]
	public string Title
		{
		get;
		internal set;
		} = "";

	[EntityProperty (Id = "description")]
	public string Description
		{
		get;
		internal set;
		} = "";

	[EntityProperty (Id = "artist")]
	public string Artist
		{
		get;
		internal set;
		} = "";

	[EntityProperty (Id = "album")]
	public string Album
		{
		get;
		internal set;
		} = "";
	}
public sealed partial class AppleTvExtensionDriver
	{
	[EntityProperty (Id = "mediaPlayback:contentInfo")]
	public AppleMediaInfo ContentInfo
		{
		get;
		private set;
		} = new ();

	private void PublishContent (Playback p)
		{
		var item = new AppleMediaInfo { Title = p?.Title ?? "", Description = p?.Detail ?? "", Artist = p?.Artist ?? "", Album = p?.Album ?? "" };
		if (ContentInfo.Title == item.Title && ContentInfo.Description == item.Description && ContentInfo.Artist == item.Artist && ContentInfo.Album == item.Album)
			{
			return;
			}

		ContentInfo = item;
		FeedbackChanged (() => NotifyPropertyChanged ("mediaPlayback:contentInfo", CreateValueForObject (item)));
		}

	[EntityProperty (Id = "nowPlayingTitle")]
	[EntityPropertyMetadata (ExtensionUiProperty = true, Programmable = true)]
	public string NowTitle
		{
		get;
		private set => SetAndNotify ("nowPlayingTitle", value, ref field);
		} = "";

	[EntityProperty (Id = "nowPlayingDetail")]
	[EntityPropertyMetadata (ExtensionUiProperty = true)]
	public string NowDetail
		{
		get;
		private set => SetAndNotify ("nowPlayingDetail", value, ref field);
		} = "";

	[EntityProperty (Id = "nowPlayingApp", FriendlyName = "Now Playing App")]
	[EntityPropertyMetadata (ExtensionUiProperty = true, Programmable = true)]
	public string NowApp
		{
		get;
		private set => SetAndNotify ("nowPlayingApp", value, ref field);
		} = "";

	[EntityProperty (Id = "nowPlayingState")]
	[EntityPropertyMetadata (ExtensionUiProperty = true, Programmable = true)]
	public string NowState
		{
		get;
		private set => SetAndNotify ("nowPlayingState", value, ref field);
		} = "Offline";

	[EntityProperty (Id = "nowPlayingElapsed")]
	[EntityPropertyMetadata (ExtensionUiProperty = true)]
	public int NowElapsed
		{
		get;
		private set => SetAndNotify ("nowPlayingElapsed", value, ref field);
		} = -1;

	[EntityProperty (Id = "nowPlayingDuration")]
	[EntityPropertyMetadata (ExtensionUiProperty = true)]
	public int NowDuration
		{
		get;
		private set => SetAndNotify ("nowPlayingDuration", value, ref field);
		} = -1;

	[EntityProperty (Id = "nowPlayingProgress")]
	[EntityPropertyMetadata (ExtensionUiProperty = true)]
	public int NowProgress
		{
		get;
		private set => SetAndNotify ("nowPlayingProgress", value, ref field);
		} = -1;

	[EntityProperty (Id = "nowPlayingSummary")]
	[EntityPropertyMetadata (ExtensionUiProperty = true)]
	public string NowSummary
		{
		get;
		private set => SetAndNotify ("nowPlayingSummary", value, ref field);
		} = "";

	[EntityProperty (Id = "appleTvTiming")]
	public string TimingData
		{
		get;
		private set => SetAndNotify ("appleTvTiming", value, ref field);
		} = "";

	private static string FormatTiming (MrpTimingSample s)
		{
		double? Age (double? ts) => (s.ObservedUtc - new DateTime (2001, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds - ts;
		string Times (MrpTimingFields t) => FormattableString.Invariant ($"{t.Elapsed:F3}/{Age(t.Timestamp):F3}/{t.Rate:G}");
		return FormattableString.Invariant ($"{s.Sequence} {s.ObservedUtc:HHmmss.fff} {(s.ContentUpdate?"U":"S")}{(s.Active?"+":"-")}{(s.IncludesItem?"i":"_")} {s.IncomingState}@{Age(s.StateTimestamp):F3} {Times(s.Incoming)}>{Times(s.Retained)} {s.State}={s.Position}");
		}

	[EntityProperty (Id = "nowPlayingStatus")]
	[EntityPropertyMetadata (ExtensionUiProperty = true)]
	public string NowStatus
		{
		get;
		private set => SetAndNotify ("nowPlayingStatus", value, ref field);
		} = "Offline";

	private void UpdatePlayback ()
		{
		var link = _bridgeClient;
		if (_disposed || link == null)
			{
			return;
			}

		link.ResumePolicy = Guard.Resume;
		if (PowerIsOn && PowerStatusLabel != "Asleep")
			{
			link.StartMedia (_appleTvName, (run, frame, status) => MediaChanged (link, frame, status, run));
			}
		else if (link.PauseMedia ())
			{
			MediaChanged (link, null, "Standby");
			}
		}

	private void SetAndNotify (string id, int value, ref int storage)
		{
		if (storage == value)
			{
			return;
			}

		storage = value;
		// Progress, elapsed and duration are scalar integers, including the reset to -1.
		FeedbackChanged (() => NotifyPropertyChanged (id, new DriverEntityValue (value)));
		}

	private readonly HomePlaybackProtection.PlaybackSettings _routes = new ();
	private HomePlaybackProtection.PlaybackMonitor _monitor;

	private HomePlaybackProtection.PlaybackMonitor Guard => _monitor ??= new (_stateLock, IgnoreSelection, PauseUnselected)
		{
		Transport = ChangeForSelection,
		OnDecision = ReportPlaybackDecision
		};

	private static void IgnoreSelection (bool selected)
		{
		// The monitor handles transport changes through ChangeForSelection.
		}

	private void ReportPlaybackDecision (string value)
		{
		if (!_disposed)
			{
			FeedbackChanged (() => NotifyPropertyChanged ("playbackProtectionStatus", new DriverEntityValue (value)));
			}
		}

	[EntityProperty (Id = "playbackProtectionStatus")]
	public string ProtectionStatus
		{
		get
			{
			lock (_stateLock)
				{
				return Guard.Decision;
				}
			}
		}

	private async Task<bool> ChangeForSelection (bool play, Func<bool> commit, CancellationToken token)
		{
		AppleTvNativeLink link = _bridgeClient;

		bool Ready ()
			{
			lock (_stateLock)
				{
				return !_disposed && ControlAvailable && _bridgeClient == link && PowerIsOn &&
						 NowState == (play ? "Paused" : "Playing") && commit ();
				}
			}

		return link != null && await link.ChangeIfCurrent (play, Ready, token).ConfigureAwait (false);
		}

	private Task PauseUnselected (Func<bool> valid, CancellationToken token)
		{
		AppleTvNativeLink link = _bridgeClient;

		bool Check ()
			{
			lock (_stateLock)
				{
				return !_disposed && PowerIsOn && ControlAvailable && _bridgeClient == link && valid ();
				}
			}

		return link != null && Check () ? link.ChangeIfCurrent (false, Check, token) : Task.CompletedTask;
		}

	private string _playbackCaption = "";

	private void MediaChanged (AppleTvNativeLink client, Playback p, string status, ConnectionOwner run = null)
		{
		lock (_stateLock)
			{
			if (_disposed || client != _bridgeClient || (run != null && !client.IsCurrentMedia (run)) || (p != null && !PowerIsOn))
				{
				return;
				}

			Guard.Report (p?.State switch
				{
					"Playing" => true,
					"Paused" or "Idle" => false,
					_ => (bool?)null
					},
				 p?._confirmedOnDemand == true, (p?.App ?? "") + "\n" + (p?.Title ?? "") + "\n" + p?.Duration, p?.State == "Paused");
			NowStatus = status;
			NowState = p?.State ?? "Offline";
			NowTitle = p?.Title ?? "";
			NowDetail = p?.Detail ?? "";
			NowApp = p?.App ?? "";
			NowElapsed = p?.Elapsed ?? -1;
			NowDuration = p?.Duration ?? -1;
			NowProgress = p?.Timed == true ? p.Percent : -1;
			_playbackCaption = p?.Summary ?? "";
			NowSummary = _playbackCaption.Length > 0 ? _playbackCaption : StatusSummary;
			PublishContent (p);
			if (client == null) { TimingData = ""; return; }
			var samples = client.Timing.Snapshot ();
			if (_history != null)
				foreach (var sample in samples)
					if (sample.Active && sample.IncomingState != null)
						_history.Observe (client.CommandStream, sample.Sequence, sample.ObservedUtc, sample.IncomingState.ToString ());
			TimingData = string.Join ("|", samples.Skip (Math.Max (0, samples.Length - 12)).Select (FormatTiming));
			}
		}
	}

internal sealed partial class AppleTvNativeLink
	{
	internal readonly MrpTimingTrace Timing = new MrpTimingTrace ();
	private ConnectionOwner _mediaStop;

	internal bool IsCurrentMedia (ConnectionOwner run) => ReferenceEquals (run, Volatile.Read (ref _mediaStop));

	internal void StartMedia (string name, Action<ConnectionOwner, Playback, string> changed)
		{
		lock (_lifetime)
			{
			if (_disposed || _mediaStop != null || _sessionPairing == null)
				{
				return;
				}

			var run = new ConnectionOwner ();
			var host = _sessionHost;
			var saved = _sessionPairing;
			_mediaStop = run;
			_ = Task.Run (() => MediaLoopAsync (host, saved, name.Trim (), run, changed));
			}
		}

	internal bool PauseMedia ()
		{
		lock (_lifetime)
			{
			return StopMedia ();
			}
		}

	private bool StopMedia ()
		{
		var run = Interlocked.Exchange (ref _mediaStop, null);
		if (run == null)
			{
			return false;
			}

		_ = Task.Run (run.Stop);
		return true;
		}

	private async Task MediaLoopAsync (string host, AppleTvStoredDevice saved, string name,
		ConnectionOwner run, Action<ConnectionOwner, Playback, string> notify)
		{
		var token = run.Token;
		var plan = new MediaPlan ();
		void Report (Playback frame, string status)
			{
			if (!IsCurrentMedia (run))
				{
				return;
				}

			try
				{
				notify (run, frame, status);
				}
			catch (Exception error)
				{
				_log?.Invoke ($"Metadata feedback failed ({error.GetType ().Name}).");
				}
			}

		try
			{
			Report (null, "Connecting");
			while (IsCurrentMedia (run))
				{
				try
					{
					await SubscribeAsync ().ConfigureAwait (false);
					Report (null, "Reconnecting");
					}
				catch (Exception error) when (!token.IsCancellationRequested)
					{
					Report (null, $"{plan.Phase} failed ({error.GetBaseException ().GetType ().Name})");
					}

				if (IsCurrentMedia (run))
					{
					await Task.Delay (plan.Retry (), token).ConfigureAwait (false);
					}
				}
			}
		catch (OperationCanceledException) when (token.IsCancellationRequested)
			{
			}
		finally
			{
			if (Interlocked.CompareExchange (ref _mediaStop, null, run) == run)
				{
				run.Stop ();
				}

			await run.Cancelled.ConfigureAwait (false);
			run.Dispose ();
			}

		async Task SubscribeAsync ()
			{
			using var deadline = CancellationTokenSource.CreateLinkedTokenSource (token);
			deadline.CancelAfter (20000);
			plan.Begin ();
			int port = await AirPlayEndpoint.Port (host, deadline.Token).ConfigureAwait (false);
			plan.Advance ();
			var credentials = saved.ToCredentials ();
			using var ap = new Ap2Session (host, port, credentials);
			var fault = new TaskCompletionSource<bool> (TaskCreationOptions.RunContinuationsAsynchronously);
			ap.KeepAliveFinished += () => fault.TrySetResult (true);
			ap.KeepAliveFailed += error => fault.TrySetResult (true);
			await ap.ConnectAsync (deadline.Token).ConfigureAwait (false);
			plan.Advance ();
			await ap.SetupRemoteControlAsync (deadline.Token).ConfigureAwait (false);
			plan.Advance ();
			ap.StartKeepAlive ();
			using var link = new AirPlayMrpConnection (ap);
			link.ConnectionLost += error => fault.TrySetResult (true);
			link.Connect ();
			var states = new MrpPlayerStateManager { TimingTrace = Timing };
			var protocol = new MrpProtocol (link, new SrpAuthHandler { PairingId = credentials.ClientId }, new MrpInfoSettings ())
				{
				AsyncSender = link.SendAsync,
				Listener = states
				};
			try
				{
				await protocol.StartAsync (cancellationToken: deadline.Token).ConfigureAwait (false);
				deadline.CancelAfter (Timeout.Infinite);
				plan.Advance ();
				while (IsCurrentMedia (run) && !fault.Task.IsCompleted)
					{
					Playback frame = ReadPlayback (name, states);
					Report (frame, "Connected");
					if (!IsCurrentMedia (run))
						{
						return;
						}

					SendLocal (frame);
					await Task.WhenAny (fault.Task, Task.Delay (2000, token)).ConfigureAwait (false);
					}
				}
			finally
				{
				protocol.Stop ();
				}
			}
		}

	internal static Playback ReadPlayback (string name, MrpPlayerStateManager states)
		{
		var player = states.Playing;
		var md = player?.Metadata;
		var state = player?.PlaybackStateValue?.ToString ();
		if (md == null || state is not ("Paused" or "Playing" or "Seeking" or "Buffering"))
			{
			state = "Idle";
			}

		var p = new Playback
			{
			Source = name,
			State = state,
			Title = md?.Title,
			Detail = new[] { md?.SeriesName, md?.TrackArtistName, md?.AlbumArtistName, md?.AlbumName }.FirstOrDefault (x => !string.IsNullOrWhiteSpace (x) && x != md?.Title),
			App = states.Client?.DisplayName,
			Artist = string.IsNullOrWhiteSpace (md?.TrackArtistName) ? md?.AlbumArtistName : md.TrackArtistName,
			Album = md?.AlbumName
			};
		if (state != "Idle")
			{
			p._confirmedOnDemand = md.HasIsAlwaysLive && !md.IsAlwaysLive;
			p.Duration = player.TotalTime;
			p.Elapsed = player.Position;
			if (!p.Elapsed.HasValue && md.HasElapsedTime && !double.IsNaN (md.ElapsedTime) && md.ElapsedTime >= 0 && md.ElapsedTime < int.MaxValue)
				{
				p.Elapsed = (int)md.ElapsedTime;
				}
			}

		p.Normalize ();
		return p;
		}

	private static void SendLocal (Playback p)
		{
		try
			{
			using var socket = new UdpClient (AddressFamily.InterNetwork);
			var bytes = p.Encode ();
			socket.Send (bytes, bytes.Length, new IPEndPoint (IPAddress.Loopback, Playback.PORT));
			}
		catch (Exception)
			{ /* Home metadata remains available without the panel driver. */
			}
		}
	}
#endif
