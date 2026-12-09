// Copyright (c) 2026 Neil Colvin.
// Licensed under the MIT License with Commons Clause. See LICENSE in the repository root.

using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

using AppleTV.CrestronDriver;
using AppleTvControlLibrary.Auth;
using AppleTvControlLibrary.Discovery.Companion;
using AppleTvControlLibrary.FakeDevice;
using AppleTvControlLibrary.Tlv8;
using NUnit.Framework;

namespace AppleTVCrestronDriver.Tests;

[TestFixture, NonParallelizable]
public sealed class AppleTvConfigurationTests
	{
	private Host _host;
	private Scanner _scanner;
	private FakeCredentialFileStore _store;
	private AppleTvVideoServerLogic _logic;
	private Protocol _protocol;
	private CancellationTokenSource _cancellation;
	[SetUp]
	public void SetUp ()
		{
		_host = new Host ();
		_scanner = new Scanner ();
		_store = new FakeCredentialFileStore ();
		_protocol = new Protocol ();
		_logic = new AppleTvVideoServerLogic (_host, () => _host, discovery: _scanner, credentialStore: _store);
		_cancellation = new CancellationTokenSource ();
		AppleTvPairingSessionState.Instance.CurrentProtocol = _protocol;
		}
	[TearDown]
	public void TearDown ()
		{
		AppleTvPairingSessionState.Instance.Clear ();
		_cancellation.Dispose ();
		AppleTvPairingSessionState.Instance.CurrentProtocol = null;
		}
	private static AppleTvStoredDevice Paired () => new () { Name = "Lounge", UniqueId = "test-id", Address = "192.0.2.1", Port = 4321, Ltpk = new byte[] { 1 }, Ltsk = new byte[] { 1 }, AtvId = new byte[] { 1 }, ClientId = new byte[] { 1 } };
	private static CompanionDiscoveryResult Found () => new ("Lounge", IPAddress.Parse ("192.0.2.2"), 4322, "test-id", CompanionPairingRequirement.Mandatory, new Dictionary<string, string> ());
	[Test]
	public async Task NameChangedWhilePairingStartsDisposesTheSupersededHandshake ()
		{
		using var host = new PairingResponseTcpHost ((_, bytes) =>
			{
			_protocol.AppleTvName = "Other Apple TV";
			return bytes;
			});
		_protocol.AppleTvName = "Lounge";
		_host.Device = new AppleTvStoredDevice { Name = "Lounge", UniqueId = "synthetic", Address = "127.0.0.1", Port = host.Port };
		await _logic.BeginPairingAsync ();
		Assert.That (AppleTvPairingSessionState.Instance.Pairing, Is.Null);
		Assert.That (_store.EnumerateEntries (), Is.Empty);
		}

	[Test]
	public async Task NameChangedWhilePairingCompletesDoesNotPersistOrConnectTheOldTarget ()
		{
		using var host = new PairingResponseTcpHost ((_, bytes) =>
			{
			if (Tlv8.ReadTlv (bytes)[(int)TlvValue.SeqNo][0] == 6)
				_protocol.AppleTvName = "Other Apple TV";
			return bytes;
			});
		_protocol.AppleTvName = "Lounge";
		_host.Device = new AppleTvStoredDevice { Name = "Lounge", UniqueId = "synthetic", Address = "127.0.0.1", Port = host.Port };
		await _logic.BeginPairingAsync ();
		Assert.That (AppleTvPairingSessionState.Instance.Pairing, Is.Not.Null);
		await _logic.CompletePairingAsync (_protocol, FakeCompanionDevice.PIN_CODE.ToString (), NoConnect);
		Assert.That (AppleTvPairingSessionState.Instance.Pairing, Is.Null);
		Assert.That (_host.Device.IsPaired, Is.False);
		Assert.That (_store.EnumerateEntries (), Is.Empty);
		}

	[Test]
	public async Task SavedPairingConnectsWithoutDiscovery ()
		{
		_host.Device = Paired ();
		int connects = 0;
		await _logic.ConfigureAppleTvAsync (_protocol, "Lounge", (p, device, address, port) =>
			{
			connects++;
			Assert.That (device, Is.SameAs (_host.Device));
			Assert.That (address, Is.EqualTo ("192.0.2.1"));
			Assert.That (port, Is.EqualTo (4321));
			return Task.CompletedTask;
			}, _cancellation.Token);
		Assert.That (connects, Is.EqualTo (1));
		Assert.That (_scanner.Calls, Is.Zero);
		}
	[Test]
	public async Task RecoveredEndpointIsSavedForNextConnectionWithoutRewritingPairing ()
		{
		AppleTvStoredDevice original = Paired ();
		AppleTvStoredDevice.Save (original, _store);
		byte[] pairingBefore;
		using (var stream = _store.OpenRead ("TEST-ID.json"))
		using (var bytes = new System.IO.MemoryStream ())
			{
			stream.CopyTo (bytes);
			pairingBefore = bytes.ToArray ();
			}
		_host.Device = original;
		_scanner.Result = Found ();
		int connects = 0;
		await _logic.ConfigureAppleTvAsync (_protocol, "Lounge", (p, device, address, port) =>
			{
			connects++;
			if (address == "192.0.2.1") throw new System.Net.Sockets.SocketException ();
			return Task.CompletedTask;
			}, _cancellation.Token);
		Assert.That (connects, Is.EqualTo (2));
		Assert.That (_host.Device.Address, Is.EqualTo ("192.0.2.2"));
		Assert.That (_host.Device.Port, Is.EqualTo (4322));
		using (var stream = _store.OpenRead ("TEST-ID.json"))
		using (var bytes = new System.IO.MemoryStream ())
			{
			stream.CopyTo (bytes);
			Assert.That (bytes.ToArray (), Is.EqualTo (pairingBefore));
			}
		int scans = _scanner.Calls;
		await _logic.ConfigureAppleTvAsync (_protocol, "Lounge", (p, device, address, port) =>
			{
			Assert.That (address, Is.EqualTo ("192.0.2.2"));
			Assert.That (port, Is.EqualTo (4322));
			return Task.CompletedTask;
			}, _cancellation.Token);
		Assert.That (_scanner.Calls, Is.EqualTo (scans));
		}

	[Test]
	public async Task SupersededEndpointRecoveryDoesNotSaveTheNewEndpoint ()
		{
		_host.Device = Paired ();
		_scanner.Result = Found ();
		await _logic.ConfigureAppleTvAsync (_protocol, "Lounge", (p, device, address, port) =>
			{
			if (address == "192.0.2.1") throw new System.Net.Sockets.SocketException ();
			_cancellation.Cancel ();
			return Task.CompletedTask;
			}, _cancellation.Token);
		Assert.That (_host.Device.Address, Is.EqualTo ("192.0.2.1"));
		Assert.That (_host.Device.Port, Is.EqualTo (4321));
		}

	[Test]
	public async Task StoredUnpairedIdentityIsRestoredWithoutRescanningOrConnecting ()
		{
		AppleTvStoredDevice.Save (new AppleTvStoredDevice { Name = "Lounge", UniqueId = "test-id", Address = "192.0.2.1", Port = 4321 }, _store);
		await _logic.ConfigureAppleTvAsync (_protocol, "Lounge", NoConnect, _cancellation.Token);
		Assert.That (_host.Device.UniqueId, Is.EqualTo ("test-id"));
		Assert.That (_host.Device.IsPaired, Is.False);
		Assert.That (_scanner.Calls, Is.Zero);
		}
	[Test]
	public async Task DiscoverySavesIdentityForPairingWithoutConnecting ()
		{
		_scanner.Result = Found ();
		await _logic.ConfigureAppleTvAsync (_protocol, "Lounge", NoConnect, _cancellation.Token);
		Assert.That (_host.Device.Address, Is.EqualTo ("192.0.2.2"));
		Assert.That (AppleTvStoredDevice.LoadForName ("Lounge", _store).UniqueId, Is.EqualTo ("test-id"));
		Assert.That (_scanner.Calls, Is.EqualTo (1));
		}
	[Test]
	public async Task ChangingConfiguredNameDiscardsTheOldPairing ()
		{
		_host.Device = Paired ();
		_protocol.IsConnected = true;
		await _logic.ConfigureAppleTvAsync (_protocol, "Office", NoConnect, _cancellation.Token);
		Assert.That (_host.Device, Is.Null);
		Assert.That (_protocol.IsConnected, Is.False);
		Assert.That (_scanner.Calls, Is.EqualTo (1));
		}
	[Test]
	public async Task SupersededDiscoveryDoesNotPersistOrChangeStatus ()
		{
		_scanner.Result = Found ();
		_scanner.BeforeReturn = () => _cancellation.Cancel ();
		await _logic.ConfigureAppleTvAsync (_protocol, "Lounge", NoConnect, _cancellation.Token);
		Assert.That (_host.Device, Is.Null);
		Assert.That (_host.Status, Is.Empty);
		Assert.That (_store.EnumerateEntries (), Is.Empty);
		}
	[Test]
	public async Task SupersededSavedConnectionDoesNotOverwriteNewerStatus ()
		{
		_host.Device = Paired ();
		await _logic.ConfigureAppleTvAsync (_protocol, "Lounge", (p, d, a, port) =>
			{
			_cancellation.Cancel ();
			_host.Status.Clear ();
			return Task.CompletedTask;
			}, _cancellation.Token);
		Assert.That (_host.Status, Is.Empty);
		}
	[TestCase (true)]
	[TestCase (false)]
	public async Task RecoversAfterThreeMinuteOutageWithoutReplacingTheSavedPairing (bool afterDisconnect)
		{
		AppleTvStoredDevice pairing = Paired ();
		AppleTvStoredDevice.Save (pairing, _store);
		byte[] pairingBefore = ReadPairingBytes ();
		// A newly loaded host may have to restore the pairing from shared storage.
		_host.Device = afterDisconnect ? pairing : null;
		_protocol.AppleTvName = "Lounge";
		var delays = new List<int> ();
		TimeSpan elapsed = TimeSpan.Zero;
		int refused = 0;
		int connected = 0;
		var discovered = new CompanionDiscoveryResult ("Renamed Lounge", IPAddress.Parse ("192.0.2.2"), 4322,
			"test-id", CompanionPairingRequirement.Mandatory, new Dictionary<string, string> ());
		var logic = new AppleTvVideoServerLogic (_host, () => _host, (delay, _) =>
			{
			delays.Add ((int)delay.TotalSeconds);
			if (delays.Count > 10) _cancellation.Cancel ();
			elapsed += delay;
			if (elapsed >= TimeSpan.FromMinutes (3))
				_scanner.Result = discovered;
			return Task.CompletedTask;
			}, _scanner, _store);

		Task Connect (IAppleTvProtocol protocol, AppleTvStoredDevice device, string address, int port)
			{
			if (address == "192.0.2.1")
				{
				refused++;
				throw new System.Net.Sockets.SocketException ();
				}
			Assert.That (elapsed, Is.GreaterThanOrEqualTo (TimeSpan.FromMinutes (3)));
			Assert.That (address, Is.EqualTo ("192.0.2.2"));
			Assert.That (port, Is.EqualTo (4322));
			Assert.That (device.ClientId, Is.EqualTo (pairing.ClientId));
			Assert.That (device.Ltsk, Is.EqualTo (pairing.Ltsk));
			connected++;
			protocol.SetCompanionConnectionState (true);
			return Task.CompletedTask;
			}

		await logic.RunConnectionRecoveryAsync (_protocol,
			() => logic.ConfigureAppleTvAsync (_protocol, _protocol.AppleTvName, Connect, _cancellation.Token),
			afterDisconnect, _cancellation.Token);

		Assert.That (delays, Is.EqualTo (new[] { 2, 5, 10, 20, 30, 30, 30, 30, 30 }));
		Assert.That (refused, Is.EqualTo (afterDisconnect ? delays.Count : delays.Count + 1));
		Assert.That (connected, Is.EqualTo (1));
		Assert.That (_protocol.IsConnected, Is.True);
		Assert.That (_host.Device.Name, Is.EqualTo ("Lounge"));
		Assert.That (_host.Device.Address, Is.EqualTo ("192.0.2.2"));
		Assert.That (_host.Device.Port, Is.EqualTo (4322));
		Assert.That (ReadPairingBytes (), Is.EqualTo (pairingBefore));
		}

	private byte[] ReadPairingBytes ()
		{
		using var pairing = _store.OpenRead ("TEST-ID.json");
		using var bytes = new MemoryStream ();
		pairing.CopyTo (bytes);
		return bytes.ToArray ();
		}

	private static Task NoConnect (IAppleTvProtocol protocol, AppleTvStoredDevice device, string address, int port)
		{
		Assert.Fail ("Discovery must not connect an unpaired device.");
		return Task.CompletedTask;
		}
	private sealed class Host : IAppleTvDriverHost
		{
		internal AppleTvStoredDevice Device;
		internal readonly List<string> Status = new ();
		public string BaseModel => "configuration-test";
		public object GetSetting (string key) => Device;
		public void SaveSetting (string key, object value) => Device = value as AppleTvStoredDevice;
		public void ModifyUserAttribute (string id, string description) => Status.Add (description);
		public void LogDiagnostic (string message) { }
		}
	private sealed class Protocol : IAppleTvProtocol
		{
		public string AppleTvName { get; set; }
		public string PairingPin { get; set; }
		public bool IsConnected { get; set; }
		public void SetCompanionConnectionState (bool connected) => IsConnected = connected;
		public Task ConnectCompanionAsync (string address, int port, HapCredentials credentials, string stableIdentifier, string appleTvName) => Task.CompletedTask;
		}
	private sealed class Scanner : IAppleTvDiscovery
		{
		internal CompanionDiscoveryResult Result;
		internal int Calls;
		internal System.Action BeforeReturn;
		public Task<CompanionDiscoveryResult> DiscoverByNameAsync (string name, TimeSpan timeout, CancellationToken cancellationToken)
			{
			Calls++;
			BeforeReturn?.Invoke ();
			return Task.FromResult (Result);
			}
		public Task<IReadOnlyList<CompanionDiscoveryResult>> ScanAsync (TimeSpan timeout, CancellationToken cancellationToken)
			{
			Calls++;
			BeforeReturn?.Invoke ();
			return Task.FromResult<IReadOnlyList<CompanionDiscoveryResult>> (Result == null ? Array.Empty<CompanionDiscoveryResult> () : new[] { Result });
			}
		}
	}
