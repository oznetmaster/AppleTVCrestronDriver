// Copyright © 2026 Neil Colvin.
// Licensed under the MIT License with Commons Clause. See LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

using AppleTvControlLibrary.Auth;
using AppleTvControlLibrary.Connection;
using AppleTvControlLibrary.Protocol;
using AppleTvControlLibrary.Tlv8;

namespace AppleTV.CrestronDriver;

internal sealed class AppleTvCompanionSession : IDisposable, IAsyncDisposable
	{
	private readonly TcpClient _client;
	private readonly CompanionConnection _connection;
	private readonly CompanionProtocol _protocol;
	private readonly Thread _readThread;
	private readonly Action<string> _log;
	private volatile bool _disposed;
	private int _disposeStarted;
	private readonly TaskCompletionSource<bool> _shutdown = new (TaskCreationOptions.RunContinuationsAsynchronously);
	private bool _isConnected;

	private AppleTvCompanionSession (TcpClient client, CompanionConnection connection, CompanionProtocol protocol, Action<string> log)
		{
		_client = client;
		_connection = connection;
		_protocol = protocol;
		_log = log;
		_readThread = new Thread (ReadLoop)
			{
			IsBackground = true,
			Name = "AppleTVCompanionLink"
			};
		}

	internal CompanionApi Api
		{
		get;
		private set;
		}

	internal event Action<bool> ConnectionStateChanged;

	// Raised whenever the underlying Companion Link connection is closed or
	// lost (library v1.1.4+ CompanionApi.ConnectionClosed), whether cleanly
	// (e.g. this session's own Dispose) or unexpectedly (transport/decrypt/
	// dispatch failure). The exception is null for a clean/expected close and
	// non-null for an unexpected fault, letting callers decide whether an
	// automatic reconnect is warranted.
	internal event Action<Exception> ConnectionClosed;

	// Raised whenever the Apple TV's pushed SystemStatus/TVSystemStatus updates
	// indicate the device's power state (asleep vs. awake/screensaver/idle) has
	// changed, so the driver can reflect it in Crestron Home instead of only
	// ever reporting "on" once Companion Link is connected.
	internal event Action<bool> PowerStateChanged;

	internal bool IsConnected => !_disposed && _isConnected && !_connection.IsFaulted;

	// Mirrors CompanionApi's own Asleep/Unknown -> off mapping so callers can
	// read the currently known power state without waiting for a change event
	// (e.g. to seed Crestron Home's PowerIsOn right after connect, since
	// ConnectAsync's best-effort initial snapshot does not raise
	// SystemStatusChanged even when it successfully learns the state).
	internal bool IsPoweredOn => Api is not null
		&& Api.CurrentSystemStatus != SystemStatus.Asleep
		&& Api.CurrentSystemStatus != SystemStatus.Unknown;

	internal static async Task<AppleTvCompanionSession> ConnectAsync (
		 string host,
		 int port,
		 HapCredentials credentials,
		 string stableIdentifier,
		 string appleTvName,
		 CancellationToken cancellationToken,
		 Action<string> log,
		 bool pairVerificationOnly = false)
		{
		var client = new TcpClient ();
		log?.Invoke ("Connecting TCP socket.");
		try
			{
			using (cancellationToken.Register (state => ((TcpClient)state).Close (), client))
				{
				await client.ConnectAsync (host, port).ConfigureAwait (false);
				}
			}
		catch
			{
			client.Dispose ();
			throw;
			}

		log?.Invoke ("TCP socket connected; starting pair verification.");

		var connection = new CompanionConnection ();
		var protocol = new CompanionProtocol (connection, new SrpAuthHandler ());
		var session = new AppleTvCompanionSession (client, connection, protocol, log);
		protocol.AsyncSender = session.SendAsync;
		session._readThread.Start ();

		try
			{
			using CancellationTokenRegistration cancellation = cancellationToken.Register (session.Dispose);
			await session.PairVerifyAsync (credentials, cancellationToken).ConfigureAwait (false);
			cancellationToken.ThrowIfCancellationRequested ();
			if (pairVerificationOnly)
				{
				return session;
				}

			log?.Invoke ("Pair verification succeeded; starting Companion API session.");
			session.Api = new CompanionApi (
				 protocol,
				 credentials,
				 stableIdentifier,
				 ToHexString (credentials.AtvId).ToLowerInvariant (),
				 "AppleTV",
				 appleTvName);
			// Subscribed before ConnectAsync so that a status transition arriving
			// during the connect sequence itself (rather than only afterwards)
			// cannot be missed.
			session.Api.SystemStatusChanged += session.HandleSystemStatusChanged;
			// Authoritative connection-loss signal (library v1.1.4+): raised for
			// both a clean close and an unexpected fault (transport/decrypt/
			// dispatch failure), superseding this session's own read-loop-only
			// fault detection below.
			session.Api.ConnectionClosed += session.HandleConnectionClosed;
			await session.Api.ConnectAsync ().ConfigureAwait (false);
			cancellationToken.ThrowIfCancellationRequested ();
			if (session._connection.IsFaulted)
				{
				throw new InvalidOperationException ("The Apple TV connection closed during initialization.");
				}

			log?.Invoke ("Companion API session connected.");
#if DEBUG
			session.Api.MediaControlCapabilitiesChanged += session.HandleMediaControlCapabilitiesChanged;
#endif
			session.SetConnectionState (true);
			return session;
			}
		catch (Exception exception)
			{
			log?.Invoke ($"Companion connection failed: {exception.GetType ().FullName}: {exception.Message}");
			session.Dispose ();
			throw;
			}
		}

	internal async Task SendHidAsync (HidCommand command)
		{
		await SendHidDownAsync (command).ConfigureAwait (false);
		await SendHidUpAsync (command).ConfigureAwait (false);
		}

	// Wake/Sleep are not a real button on the physical Siri Remote and are only
	// recognized by the Apple TV as a single button-up event; sending them as a
	// down+up pair (as SendHidAsync does for genuine buttons) is silently
	// ignored for Wake, which is why "power on" previously did nothing while
	// "power off" (Sleep) appeared to work.
	internal Task SendWakeAsync () => SendHidUpAsync (HidCommand.Wake);

	internal Task SendSleepAsync () => SendHidUpAsync (HidCommand.Sleep);

	// True key-down/key-up semantics, matching the Ultamation reference driver's
	// CLinkClient.Navigate(HidCommand, HidAction) model: the Companion transport
	// itself handles repeat while the key is held, so we must send a single down
	// on press and a single up on release rather than driving our own repeat.
	internal Task SendHidDownAsync (HidCommand command) => Api.SendHidCommandAsync (true, command);

	internal Task SendHidUpAsync (HidCommand command) => Api.SendHidCommandAsync (false, command);

	internal Task SendMediaCommandAsync (MediaControlCommand command) => Api.MediaControlCommandAsync (command);

	private async Task PairVerifyAsync (HapCredentials credentials, CancellationToken cancellationToken)
		{
		var srp = new SrpAuthHandler ();
		(byte[] _, byte[] publicBytes) = srp.Initialize ();
		byte[] pv1 = Tlv8.WriteTlv (new Dictionary<int, byte[]>
			{
				 { (int)TlvValue.SeqNo, new byte[] { 1 } },
				  { (int)TlvValue.PublicKey, publicBytes }
			});
		Dictionary<object, object> pv2Response = await _protocol.ExchangeAuthAsync (
			 FrameType.PV_Start,
			 new Dictionary<string, object> { { "_pd", pv1 }, { "_auTy", 4 } },
			 cancellationToken).ConfigureAwait (false);
		Dictionary<int, byte[]> pv2 = Tlv8.ReadTlv ((byte[])pv2Response["_pd"]);
		Tlv8.ValidatePairingResponse (pv2, 2);
		byte[] pv3 = Tlv8.WriteTlv (new Dictionary<int, byte[]>
			{
				 { (int)TlvValue.SeqNo, new byte[] { 3 } },
				 { (int)TlvValue.EncryptedData, srp.Verify1(credentials, pv2[(int)TlvValue.PublicKey], pv2[(int)TlvValue.EncryptedData]) }
			});
		Dictionary<object, object> pv4Response = await _protocol.ExchangeAuthAsync (
			 FrameType.PV_Next,
			 new Dictionary<string, object> { { "_pd", pv3 } },
			 cancellationToken).ConfigureAwait (false);
		Tlv8.ValidatePairingResponse (Tlv8.ReadTlv ((byte[])pv4Response["_pd"]), 4);

		(byte[] outputKey, byte[] inputKey) = srp.Verify2 (CompanionProtocol.SRP_SALT, CompanionProtocol.SRP_OUTPUT_INFO, CompanionProtocol.SRP_INPUT_INFO);
		_connection.EnableEncryption (outputKey, inputKey);
		}

	private Task SendAsync (byte[] frame) => _client.GetStream ().WriteAsync (frame, 0, frame.Length);

	private void ReadLoop ()
		{
		var buffer = new byte[4096];
		try
			{
			while (!_disposed)
				{
				int read = _client.GetStream ().Read (buffer, 0, buffer.Length);
				if (read == 0)
					{
					if (!_disposed)
						{
						_log?.Invoke ("Companion connection closed by remote end.");
						_connection.Fault (null);
						SetConnectionState (false);
						}

					return;
					}

				var received = new byte[read];
				Array.Copy (buffer, received, read);
				_connection.ReceiveData (received);
				}
			}
		catch (Exception exception)
			{
			if (!_disposed)
				{
				_log?.Invoke ($"Companion read loop failed: {exception.GetType ().FullName}: {exception.Message}");
				_connection.Fault (exception);
				SetConnectionState (false);
				}
			}
		}

	public void Dispose ()
		{
		if (Interlocked.Exchange (ref _disposeStarted, 1) != 0)
			{
			return;
			}

		_disposed = true;
		if (Api is not null)
			{
			Api.SystemStatusChanged -= HandleSystemStatusChanged;
			Api.ConnectionClosed -= HandleConnectionClosed;
#if DEBUG
			Api.MediaControlCapabilitiesChanged -= HandleMediaControlCapabilitiesChanged;
#endif
			}

		SetConnectionState (false);
		_connection.Fault (new ObjectDisposedException (nameof (AppleTvCompanionSession)));
		_client.Close ();
		_ = CompleteProtocolShutdownAsync ();
		}

	public ValueTask DisposeAsync ()
		{
		Dispose ();
		return new ValueTask (_shutdown.Task);
		}

	private async Task CompleteProtocolShutdownAsync ()
		{
		try
			{
			// Await a Task across the patched net472/Mono assembly boundary. The
			// protocol still owns and completes its asynchronous disposal exactly once.
			await _protocol.DisposeAsync ().AsTask ().ConfigureAwait (false);
			_shutdown.TrySetResult (true);
			}
		catch (Exception exception)
			{
			_shutdown.TrySetException (exception);
			}
		}

	// CompanionApi.ConnectionClosed (library v1.1.4+) is the authoritative
	// signal that the connection is gone. Dispose() above unsubscribes from
	// it before closing the socket, so this only ever fires for a genuine
	// external closure - a clean remote close (Exception == null) or an
	// unexpected fault (transport/decrypt/dispatch failure,
	// Exception != null) - never for our own intentional teardown. ReadLoop
	// below still independently detects a dead socket (a zero-byte read or
	// I/O exception) as a fallback for cases the connection layer itself
	// does not observe, but this event is the primary path.
	private void HandleConnectionClosed (object sender, ConnectionClosedEventArgs e)
		{
		if (e.Exception is not null)
			{
			_log?.Invoke ($"Companion connection closed unexpectedly: {e.Exception.GetType ().FullName}: {e.Exception.Message}");
			}

		SetConnectionState (false);
		ConnectionClosed?.Invoke (e.Exception);
		}

	private void SetConnectionState (bool connected)
		{
		if (_isConnected == connected)
			{
			return;
			}

		_isConnected = connected;
#if DEBUG
		_log?.Invoke ($"Companion connection state changed to {(connected ? "connected" : "disconnected")}.");
#endif
		ConnectionStateChanged?.Invoke (connected);
		}

	// CompanionApi already de-dupes so this only fires on an actual on/off
	// transition (Asleep <-> Screensaver/Awake/Idle), matching the pyatv
	// power-state mapping it uses internally.
	private void HandleSystemStatusChanged (object sender, EventArgs e)
		{
		bool isOn = Api.CurrentSystemStatus != SystemStatus.Asleep && Api.CurrentSystemStatus != SystemStatus.Unknown;
		_log?.Invoke ($"Apple TV system status changed to {Api.CurrentSystemStatus} (power {(isOn ? "on" : "off")}).");
		PowerStateChanged?.Invoke (isOn);
		}

#if DEBUG
	// Diagnostic-only for now: the driver's manifest does not expose a volume
	// control attribute, so there is nothing to update in Crestron Home yet if
	// IsVolumeControlSupported flips. Logged so this is visible if volume
	// control support is added later.
	private void HandleMediaControlCapabilitiesChanged (object sender, EventArgs e) =>
		_log?.Invoke ($"Apple TV media control capabilities changed (volume control supported: {Api.IsVolumeControlSupported}).");
#endif

	// Convert.ToString(byte[]) does NOT hex-encode; it calls object.ToString()
	// on the array, always yielding the literal string "System.Byte[]" no
	// matter the actual bytes. That bug meant every session from this driver
	// (regardless of which Apple TV, which stored device, or whether it came
	// from AppleTvVideoServer or AppleTvExtensionDriver) reported the exact
	// same _pubID device identity to the Apple TV, causing each new session to
	// look like a reconnect of an existing client and kick the previous one
	// off Companion Link - producing an endless connect/disconnect loop when
	// more than one session targeted the same Apple TV. Mirrors
	// AppleTv.Remote.Wpf's AppleTvDeviceManager.ToHexString/Compat.ToHexString
	// (this project targets net472, so string.Concat over "X2" is used instead
	// of the newer Convert.ToHexString API).
	private static string ToHexString (byte[] bytes)
		{
		var chars = new char[bytes.Length * 2];
		for (int i = 0; i < bytes.Length; i++)
			{
			string hex = bytes[i].ToString ("X2", System.Globalization.CultureInfo.InvariantCulture);
			chars[i * 2] = hex[0];
			chars[(i * 2) + 1] = hex[1];
			}

		return new string (chars);
		}
	}