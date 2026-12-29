// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause; see LICENSE.
#if !NATIVE_VIDEO_SIMULATION

global using AppleTvControlLink = AppleTV.CrestronDriver.Extension.AppleTvNativeLink;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using AppleTvControlLibrary.Discovery.Companion;
using AppleTvControlLibrary.Protocol;

namespace AppleTV.CrestronDriver.Extension;

// Adapts the V2 entity's existing commands/feedback in process. No bridge socket or V1
// controller participates. Connection setup uses the saved Companion credentials.
internal sealed partial class AppleTvNativeLink : IDisposable
	{
#if NATIVE_VIDEO_PAIR_VERIFY
	private const bool PAIR_VERIFICATION_ONLY = true;
	private volatile bool _pairingVerified;
#else
	private const bool PAIR_VERIFICATION_ONLY = false;
	private static readonly TimeSpan _connectionCheckInterval = TimeSpan.FromSeconds (10);
	private static readonly TimeSpan _connectionCheckTimeout = TimeSpan.FromSeconds (5);
	private static readonly TimeSpan _discoveryRefreshInterval = TimeSpan.FromSeconds (25);
	private static readonly AppleTvNativeDiscoveryIdentity _discoveryIdentity = new (new CrestronCredentialFileStore (NATIVE_CREDENTIAL_SCOPE + " Discovery"));
	private string _sessionHost;
	private int _sessionPort;
	private AppleTvStoredDevice _sessionPairing;
#endif
	private static readonly TimeSpan _discoveryTimeout = TimeSpan.FromSeconds (5);
	private readonly Action<string> _log;
	private readonly object _lifetime = new ();
	private readonly SemaphoreSlim _commands = new (1, 1);
	private readonly AppleTvKeyboardBridge _keyboard;
	private AppleTvCompanionSession _session;
	private volatile bool _disposed;
	private int _disconnectReported;

	internal AppleTvNativeLink (Action<string> log)
		{
		_log = log;
		_keyboard = new AppleTvKeyboardBridge (() => Volatile.Read (ref _session), log);
		_keyboard.BridgeEventRaised += Publish;
		}

	internal event Action<string> LineReceived;

	internal event Action Disconnected;

	internal bool IsConnected =>
#if NATIVE_VIDEO_PAIR_VERIFY
		_pairingVerified;
#else
		Volatile.Read (ref _session)?.IsConnected == true;
#endif

	internal async Task ConnectAsync (string name, string uniqueId, CancellationToken token, bool discoverFirst = false)
		{
		AppleTvStoredDevice pairing = ReadPairing (name);
		if (pairing is null || !pairing.IsPaired || string.IsNullOrWhiteSpace (pairing.StableIdentifier)
			|| !string.Equals (pairing.UniqueId, uniqueId, StringComparison.Ordinal))
			{
			throw new InvalidOperationException ("The existing Apple TV pairing could not be resolved.");
			}

		AppleTvNativeDiscoveryIdentity.Binding binding = null;
#if !NATIVE_VIDEO_PAIR_VERIFY
		binding = _discoveryIdentity.Read (uniqueId);
#endif
		var savedEndpoints = new[] { (Host: binding?.Address, Port: binding?.Port ?? 0), (Host: pairing.Address, Port: pairing.Port) }
			.Where (endpoint => !string.IsNullOrWhiteSpace (endpoint.Host) && endpoint.Port is > 0 and <= 65535)
			.Distinct ()
			.ToArray ();
		AppleTvCompanionSession session = null;
		string host = null;
		int port = 0;
		var tried = new HashSet<(string Host, int Port)> ();
		if (discoverFirst)
			{
			await TryAdvertisedAsync (TimeSpan.FromSeconds (2)).ConfigureAwait (false);
			}

		if (session == null)
			{
			await TryCandidatesAsync (savedEndpoints).ConfigureAwait (false);
			}

		if (session == null && !discoverFirst)
			{
			await TryAdvertisedAsync (_discoveryTimeout).ConfigureAwait (false);
			}

		if (session == null)
			{
			throw new InvalidOperationException ("No discovered endpoint authenticated with the saved Apple TV pairing.");
			}

		async Task TryAdvertisedAsync (TimeSpan window)
			{
			IReadOnlyList<CompanionDiscoveryResult> services;
			try
				{
				services = await new AppleTvMulticastDiscoveryAdapter ().ScanAsync (window, token).ConfigureAwait (false);
				}
			catch (System.Net.Sockets.SocketException) when (!token.IsCancellationRequested)
				{
				// A network without multicast can still use the saved endpoint.
				return;
				}

			token.ThrowIfCancellationRequested ();
			var discovered = AppleTvNativeDiscoveryIdentity.Candidates (pairing, binding, services)
				.Select (device => (device.Address.ToString (), device.Port));
			await TryCandidatesAsync (discovered).ConfigureAwait (false);
			}

		async Task TryCandidatesAsync (IEnumerable<(string Host, int Port)> endpoints)
			{
			foreach (var candidate in endpoints)
				{
				token.ThrowIfCancellationRequested ();
				if (!tried.Add (candidate))
					{
					continue;
					}

				session = await TryOpenAsync (pairing, candidate.Host, candidate.Port, token).ConfigureAwait (false);
				if (session != null)
					{
					(host, port) = candidate;
					return;
					}
				}
			}

#if NATIVE_VIDEO_PAIR_VERIFY
		await session.DisposeAsync ().AsTask ().ConfigureAwait (false);
		lock (_lifetime)
			{
			if (_disposed)
				throw new ObjectDisposedException (nameof (AppleTvNativeLink));
			token.ThrowIfCancellationRequested ();
			_pairingVerified = true;
			}
#else
		bool accepted;
		lock (_lifetime)
			{
			accepted = !_disposed && !token.IsCancellationRequested && session.IsConnected;
			if (accepted)
				{
				_sessionHost = host;
				_sessionPort = port;
				_sessionPairing = pairing;
				_gridApps = null;
				Volatile.Write (ref _session, session);
				session.ConnectionClosed += OnClosed;
				session.Api.SystemStatusChanged += OnStatusChanged;
				session.Api.MediaControlCapabilitiesChanged += OnCapabilitiesChanged;
				session.Api.TextFocusStateChanged += OnTextFocusChanged;
				}
			}

		if (!accepted)
			{
			session.Dispose ();
			throw new OperationCanceledException ("The Apple TV session closed before it could be installed.");
			}

		_ = MonitorConnectionAsync (session, token);
#endif
		}

#if !NATIVE_VIDEO_PAIR_VERIFY
	internal async Task TrackAdvertisedNameAsync (string pairingId, string configuredName, Action<string> onName, CancellationToken token)
		{
		AppleTvCompanionSession session = Volatile.Read (ref _session);
		var discovery = new AppleTvMulticastDiscoveryAdapter ();
		try
			{
			while (session?.IsConnected == true && ReferenceEquals (session, Volatile.Read (ref _session)))
				{
				try
					{
					var services = await discovery.ScanAsync (_discoveryTimeout, token).ConfigureAwait (false);
					token.ThrowIfCancellationRequested ();
					if (!ReferenceEquals (session, Volatile.Read (ref _session)) || !session.IsConnected)
						{
						return;
						}

					CompanionDiscoveryResult[] matches = services.Where (service => service.Address?.ToString () == _sessionHost
						&& service.Port == _sessionPort && !string.IsNullOrWhiteSpace (service.Name))
						.GroupBy (service => service.Name, StringComparer.OrdinalIgnoreCase)
						.Select (group => group.First ())
						.Take (2)
						.ToArray ();
					if (matches is [var service])
						{
						var recorded = _discoveryIdentity.Read (pairingId);
						if (string.IsNullOrEmpty (recorded?.AdvertisedId) || string.IsNullOrEmpty (service.UniqueId)
							|| string.Equals (recorded.AdvertisedId, service.UniqueId, StringComparison.OrdinalIgnoreCase))
							{
							_discoveryIdentity.Remember (pairingId, configuredName, service);
							string newName = service.Name.Trim ();
							if (string.Equals (ReadPairing (newName)?.UniqueId, pairingId, StringComparison.Ordinal))
								{
								RefreshOwnedPairingName (session, newName, token);
								onName (newName);
								}
							}
						}
					}
				catch (Exception) when (!token.IsCancellationRequested)
					{
					_log?.Invoke ("Could not refresh the authenticated Apple TV discovery information.");
					}

				await Task.Delay (_discoveryRefreshInterval, token).ConfigureAwait (false);
				}
			}
		catch (OperationCanceledException) when (token.IsCancellationRequested)
			{
			}
		}

	private void RefreshOwnedPairingName (AppleTvCompanionSession session, string name, CancellationToken token)
		{
		try
			{
			AppleTvStoredDevice pairing;
			lock (_lifetime)
				{
				if (_disposed || token.IsCancellationRequested || !ReferenceEquals (session, _session) || !session.IsConnected)
					{
					return;
					}

				pairing = _sessionPairing;
				}

			var owned = new CrestronCredentialFileStore (NATIVE_CREDENTIAL_SCOPE, readOnly: true);
			if (HasCompletePairing (AppleTvStoredDevice.LoadForUniqueId (pairing.UniqueId, owned)) &&
			!token.IsCancellationRequested && ReferenceEquals (session, Volatile.Read (ref _session)))
				{
				AppleTvStoredDevice.UpdateNameForPairing (pairing, name, new CrestronCredentialFileStore (NATIVE_CREDENTIAL_SCOPE));
				}
			}
		catch (Exception) when (!token.IsCancellationRequested)
			{
			_log?.Invoke ("Could not update the name in the Native V2 pairing record.");
			}
		}

	private async Task MonitorConnectionAsync (AppleTvCompanionSession session, CancellationToken token)
		{
		var health = CompanionHealth.Healthy;
		try
			{
			while (ReferenceEquals (session, Volatile.Read (ref _session)))
				{
				await Task.Delay (_connectionCheckInterval, token).ConfigureAwait (false);
				if (!ReferenceEquals (session, Volatile.Read (ref _session)))
					{
					return;
					}

				var result = session.IsConnected
					? await CheckConnectionAsync (session, token).ConfigureAwait (false)
					: ProbeResult.Closed;
				health = CompanionProbe.Next (health, result);
				if (health == CompanionHealth.Lost)
					{
					break;
					}
				}

			if (!token.IsCancellationRequested && ReferenceEquals (session, Volatile.Read (ref _session)))
				{
				_log?.Invoke ("The Apple TV Companion connection stopped responding.");
				ReportDisconnected ();
				}
			}
		catch (OperationCanceledException) when (token.IsCancellationRequested)
			{
			}
		}

	private async Task<ProbeResult> CheckConnectionAsync (AppleTvCompanionSession session, CancellationToken token)
		{
		if (!await _commands.WaitAsync (_connectionCheckTimeout, token).ConfigureAwait (false))
			{
			return ProbeResult.Busy;
			}

		try
			{
			if (!session.IsConnected || !ReferenceEquals (session, Volatile.Read (ref _session)))
				{
				return ProbeResult.Closed;
				}

			// AppList is a read-only request supported by the same Companion session
			// as the remote controls. A power cut can leave its TCP socket half-open.
			var request = session.Api.AppListAsync ();
			using var timeout = CancellationTokenSource.CreateLinkedTokenSource (token);
			Task delay = Task.Delay (_connectionCheckTimeout, timeout.Token);
			if (await Task.WhenAny (request, delay).ConfigureAwait (false) != request)
				{
				_ = request.ContinueWith (
					failed => _ = failed.Exception, CancellationToken.None,
					TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
				token.ThrowIfCancellationRequested ();
				return ProbeResult.Missed;
				}

			timeout.Cancel ();
			var apps = await request.ConfigureAwait (false);
			PublishApps (session, apps);
			return ProbeResult.Reply;
			}
		catch (Exception) when (!token.IsCancellationRequested)
			{
			return ProbeResult.Missed;
			}
		finally
			{
			_ = _commands.Release ();
			}
		}
#endif

	private static async Task<AppleTvCompanionSession> TryOpenAsync (AppleTvStoredDevice pairing, string host, int port, CancellationToken token)
		{
		using var deadline = CancellationTokenSource.CreateLinkedTokenSource (token);
		deadline.CancelAfter (TimeSpan.FromSeconds (8));
		try
			{
			return await AppleTvCompanionSession.ConnectAsync (host, port, pairing.ToCredentials (),
				pairing.StableIdentifier, pairing.Name, deadline.Token, null, PAIR_VERIFICATION_ONLY).ConfigureAwait (false);
			}
		catch (Exception) when (!token.IsCancellationRequested)
			{
			return null;
			}
		}

#if !NATIVE_VIDEO_PAIR_VERIFY
	internal HomePlaybackProtection.ResumeOnSelection ResumePolicy
		{
		get;
		set;
		}

	internal async Task<bool> ChangeIfCurrent (bool play, Func<bool> valid, CancellationToken token)
		{
		var session = Volatile.Read (ref _session);
		await _commands.WaitAsync (token).ConfigureAwait (false);
		try
			{
			if (session?.IsConnected != true || !ReferenceEquals (session, Volatile.Read (ref _session))
				 || token.IsCancellationRequested || !valid ())
				{
				return false;
				}

			await session.SendMediaCommandAsync (play ? MediaControlCommand.Play : MediaControlCommand.Pause).ConfigureAwait (false);
			return true;
			}
		finally
			{
			_commands.Release ();
			}
		}
#endif
	internal readonly object CommandStream = new ();
	internal async Task SendCommandAsync (string line, AppleCommandHistory history = null, AppleCommandHistory.Entry record = null)
		{
		string[] parts = line.Split ([':'], 3);
		if (parts.Length < 2 || parts[0] != "CMD")
			{
			throw new ArgumentException ("Invalid Apple TV command.", nameof (line));
			}
#if NATIVE_VIDEO_PAIR_VERIFY
		if (_pairingVerified && parts[1] == "REFRESHSTATUS")
			Publish (AppleTvBridgeProtocol.EVENT_CONNECTED);
		await Task.CompletedTask.ConfigureAwait (false);
#else
		string argument = parts.Length == 3 ? parts[2] : null;
		if (argument == "PlayPause" || parts[1] is "LAUNCH" or "SCAN")
			{
			ResumePolicy?.Cancel ();
			}

		if (parts[1] == "POWER" || (parts[1] == "MEDIA" && argument == "Pause"))
			{
			_selection.CancelPending ();
			}

		AppleTvCompanionSession session = Volatile.Read (ref _session);
		await _commands.WaitAsync ().ConfigureAwait (false);
		try
			{
			if (session?.IsConnected != true || !ReferenceEquals (session, Volatile.Read (ref _session)))
				{
				history?.Finish (record, "session-lost");
				throw new InvalidOperationException ("The Apple TV session has closed.");
				}

			if (parts[1] != "MEDIA") history?.Sending (record, CommandStream);
			if (parts[1] == "SCAN")
				{
				await ScanAsync (session, argument).ConfigureAwait (false);
				return;
				}

			if (parts[1] != "REFRESHAPPS" && parts[1] != "REFRESHSTATUS")
				{
				await EndScanAsync (session).ConfigureAwait (false);
				}

			switch (parts[1])
				{
				case "HID" or "ARROW" when Enum.TryParse (argument, true, out HidCommand button):
					await session.SendHidAsync (button).ConfigureAwait (false);
					break;
				case "HIDDOWN" when Enum.TryParse (argument, true, out HidCommand down):
					await session.SendHidDownAsync (down).ConfigureAwait (false);
					break;
				case "HIDUP" when Enum.TryParse (argument, true, out HidCommand up):
					await session.SendHidUpAsync (up).ConfigureAwait (false);
					break;
				case "MEDIA" when argument is "FastForwardBegin" or "RewindBegin":
					await ScanAsync (session, argument == "FastForwardBegin" ? "ForwardPulse" : "ReversePulse").ConfigureAwait (false);
					break;
				case "GESTURE":
					await AppleGestures.PlayAsync (argument, session.SendHidDownAsync, session.SendHidUpAsync, Task.Delay).ConfigureAwait (false);
					break;
				case "SKIP":
					if (!int.TryParse (argument, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var seconds)
						 || seconds == 0 || seconds < -600 || seconds > 600)
						{
						throw new ArgumentException ("Choose a skip between one and 600 seconds.");
						}

					await session.Api.MediaControlCommandAsync (MediaControlCommand.SkipBy,
						 new System.Collections.Generic.Dictionary<string, object> { ["_skpS"] = (double)seconds }).ConfigureAwait (false);
					break;
				case "ACCOUNT":
					var profiles = await session.Api.AccountListAsync ().ConfigureAwait (false);
					if (argument == null)
						{
						Publish ("PROFILES:" + string.Join (" | ", profiles.Values.OrderBy (x => x, StringComparer.OrdinalIgnoreCase)));
						}
					else
						{
						await session.Api.SwitchAccountAsync (AppleGestures.Account (profiles, argument)).ConfigureAwait (false);
						}

					break;
				case "MEDIA" when Enum.TryParse (argument, true, out MediaControlCommand command):
					var policy = ResumePolicy;
					long ticket = 0;
					if (command == MediaControlCommand.Pause && policy != null)
						{
						ticket = await policy.BeforePauseAsync (CancellationToken.None).ConfigureAwait (false);
						}
					else
						{
						policy?.Cancel ();
						}

					bool sent = false;
					try
						{
						if (!ReferenceEquals (session, Volatile.Read (ref _session)))
							{
							history?.Finish (record, "session-lost");
							return;
							}

						history?.Sending (record, CommandStream);
						await session.SendMediaCommandAsync (command).ConfigureAwait (false);
						sent = true;
						}
					finally
						{
						policy?.CompletePause (ticket, sent);
						}

					break;
				case "POWER" when argument == "On":
					await session.SendWakeAsync ().ConfigureAwait (false);
					_selection.RecordWake ();
					break;
				case "POWER" when argument == "Off":
					await session.SendSleepAsync ().ConfigureAwait (false);
					break;
				case "LAUNCH" when !string.IsNullOrWhiteSpace (argument):
					await session.Api.LaunchAppAsync (argument).ConfigureAwait (false);
					break;
				case "REFRESHAPPS":
					var apps = await session.Api.AppListAsync ().ConfigureAwait (false);
					PublishApps (session, apps, true);
					break;
				case "REFRESHSTATUS":
					Publish (AppleTvBridgeProtocol.EVENT_CONNECTED);
					try
						{
						await session.Api.FetchAttentionStateAsync ().ConfigureAwait (false);
						}
					catch (Exception) when (session.IsConnected)
						{
						_log?.Invoke ("Apple TV status refresh was unavailable. Keeping the last observed status.");
						}

					PublishPower (session);
					OnCapabilitiesChanged (session.Api, EventArgs.Empty);
					await _keyboard.HandleTextFocusStateChangedAsync (session).ConfigureAwait (false);
					break;
				case "MUTE" when argument == "Toggle":
					bool muted = await session.Api.ToggleMuteAsync ().ConfigureAwait (false);
					if (ReferenceEquals (session, Volatile.Read (ref _session)))
						{
						Publish (AppleTvBridgeProtocol.EVENT_MUTE_PREFIX + (muted ? "1" : "0"));
						}

					break;
				case "SETTEXT" when argument is not null:
					await _keyboard.SetTextAsync (AppleTvBridgeProtocol.DecodeText (argument)).ConfigureAwait (false);
					break;
				default:
					throw new ArgumentException ("Unsupported Apple TV command.", nameof (line));
				}
			}
		finally
			{
			_commands.Release ();
			}
#endif
		}

	private Dictionary<string, string> _gridApps;

	private void PublishApps (AppleTvCompanionSession session, Dictionary<string, string> apps, bool force = false)
		{
		if (!ReferenceEquals (session, Volatile.Read (ref _session)))
			{
			return;
			}

		// The serialized health probe already obtained this inventory.
		if (!force && _gridApps != null && apps.Count == _gridApps.Count
			 && apps.All (pair => _gridApps.TryGetValue (pair.Key, out string name) && name == pair.Value))
			{
			return;
			}

		Publish (AppleTvBridgeProtocol.EVENT_APPS_PREFIX + AppleTvBridgeProtocol.EncodeApps (
			 apps.OrderBy (app => app.Value, StringComparer.OrdinalIgnoreCase).Select (app => (app.Key, app.Value)).ToList ()));
		_gridApps = apps;
		}

	private void Publish (string line) => LineReceived?.Invoke (line);

	private void PublishPower (AppleTvCompanionSession session)
		{
		if (!ReferenceEquals (session, Volatile.Read (ref _session)))
			{
			return;
			}

		Publish (AppleTvBridgeProtocol.EVENT_POWER_PREFIX + (session.IsPoweredOn ? "On" : "Off"));
		Publish (AppleTvBridgeProtocol.EVENT_SYSTEM_STATUS_PREFIX + session.Api.CurrentSystemStatus);
		}

	private void OnStatusChanged (object sender, EventArgs args)
		{
		var session = Volatile.Read (ref _session);
		if (session is not null && ReferenceEquals (session.Api, sender))
			{
			PublishPower (session);
			}
		}

	private void OnCapabilitiesChanged (object sender, EventArgs args)
		{
		var session = Volatile.Read (ref _session);
		if (session is not null && ReferenceEquals (session.Api, sender))
			{
			Publish (AppleTvBridgeProtocol.EVENT_VOLUME_SUPPORTED_PREFIX + (session.Api.IsVolumeControlSupported ? "1" : "0"));
			}
		}

	private async void OnTextFocusChanged (object sender, EventArgs args)
		{
		var session = Volatile.Read (ref _session);
		if (session is not null && ReferenceEquals (session.Api, sender))
			{
			try
				{
				await _keyboard.HandleTextFocusStateChangedAsync (session).ConfigureAwait (false);
				}
			catch (Exception)
				{
				_log?.Invoke ("Apple TV keyboard feedback was unavailable.");
				}
			}
		}

	private void OnClosed (Exception error) => ReportDisconnected ();

	private void ReportDisconnected ()
		{
		if (Interlocked.Exchange (ref _disconnectReported, 1) == 0)
			{
			Disconnected?.Invoke ();
			}
		}

	public void Dispose ()
		{
		AppleTvCompanionSession session;
		lock (_lifetime)
			{
			_disposed = true;
#if NATIVE_VIDEO_PAIR_VERIFY
			_pairingVerified = false;
#else
			StopMedia ();
			_sessionPairing = null;
#endif
			session = Interlocked.Exchange (ref _session, null);
			}

		if (session is null)
			{
			return;
			}

		session.ConnectionClosed -= OnClosed;
		session.Api.SystemStatusChanged -= OnStatusChanged;
		session.Api.MediaControlCapabilitiesChanged -= OnCapabilitiesChanged;
		session.Api.TextFocusStateChanged -= OnTextFocusChanged;
		_keyboard.BridgeEventRaised -= Publish;
		session.Dispose ();
		}
	// beta.1 stored pairings and discovery aliases under this name. Keep the storage key across model renames.
	internal const string NATIVE_CREDENTIAL_SCOPE = "Apple TV Native V2 Lab";
	internal const string PAIRED_ID_PREFIX = "paired-";

	internal static bool HasCompletePairing (AppleTvStoredDevice device) =>
		device is not null && device.IsPaired && !string.IsNullOrWhiteSpace (device.UniqueId)
			&& !string.IsNullOrWhiteSpace (device.StableIdentifier);

	internal static AppleTvStoredDevice ReadPairing (string name)
		{
		var legacyStore = new CrestronCredentialFileStore (AppleTvStoredDevice.VIDEO_SERVER_BASE_MODEL, readOnly: true);
#if !NATIVE_VIDEO_PAIR_VERIFY
		var nativeStore = new CrestronCredentialFileStore (NATIVE_CREDENTIAL_SCOPE, readOnly: true);
		var native = AppleTvStoredDevice.LoadForName (name, nativeStore);
		if (HasCompletePairing (native))
			{
			return native;
			}

		var legacy = AppleTvStoredDevice.LoadForName (name, legacyStore);
		if (HasCompletePairing (legacy))
			{
			return legacy;
			}

		string alias = _discoveryIdentity.FindPairingId (name);
		native = AppleTvStoredDevice.LoadForUniqueId (alias, nativeStore);
		return HasCompletePairing (native) ? native : AppleTvStoredDevice.LoadForUniqueId (alias, legacyStore) ?? legacy;
#else
		return AppleTvStoredDevice.LoadForName (name, legacyStore);
#endif
		}
	}
#endif
