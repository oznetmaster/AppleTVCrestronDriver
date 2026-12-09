// Copyright © 2026 Neil Colvin.
// Licensed under the MIT License with Commons Clause. See LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using AppleTV.CrestronDriver;

using AppleTvControlLibrary.Auth;

using NUnit.Framework;
using NUnit.Framework.Legacy;

using Assert = NUnit.Framework.Legacy.ClassicAssert;

namespace AppleTVCrestronDriver.Tests;

[TestFixture, NonParallelizable]
public sealed class AppleTvReconnectTests
	{
	[TearDown]
	public void TearDown ()
		{
		AppleTvPairingSessionState.Instance.CurrentProtocol = null;
		}

	[Test]
	public async Task DisposedDriverStopsDuringRetryDelay ()
		{
		var host = new FakeDriverHost ();
		var protocol = new FakeProtocol ();
		AppleTvPairingSessionState.Instance.CurrentProtocol = protocol;
		using var cancellation = new CancellationTokenSource ();
		var logic = new AppleTvVideoServerLogic (host, () => host, (_, token) =>
			{
			cancellation.Cancel ();
			return Task.FromCanceled (token);
			});
		int attempts = 0;
		await logic.RunConnectionRecoveryAsync (protocol, () => { attempts++; return Task.FromResult (true); }, true, cancellation.Token);
		Assert.AreEqual (0, attempts);
		}

	[Test]
	public async Task ANewProtocolCanRecoverBeforeThePreviousRetryWakes ()
		{
		var host = new FakeDriverHost ();
		var oldProtocol = new FakeProtocol ();
		var current = new FakeProtocol ();
		AppleTvPairingSessionState.Instance.CurrentProtocol = oldProtocol;
		var delay = new TaskCompletionSource<bool> (TaskCreationOptions.RunContinuationsAsynchronously);
		var logic = new AppleTvVideoServerLogic (host, () => host, (_, _) => delay.Task);
		int staleAttempts = 0;
		Task oldRecovery = logic.RunConnectionRecoveryAsync (oldProtocol,
			() => { staleAttempts++; return Task.FromResult (false); }, true, CancellationToken.None);
		AppleTvPairingSessionState.Instance.CurrentProtocol = current;
		int currentAttempts = 0;
		await logic.RunConnectionRecoveryAsync (current,
			() => { currentAttempts++; current.IsConnected = true; return Task.FromResult (false); }, false, CancellationToken.None);
		delay.SetResult (true);
		await oldRecovery;
		Assert.AreEqual (0, staleAttempts);
		Assert.AreEqual (1, currentAttempts);
		}

	[Test]
	public async Task DuplicateDisconnectKeepsOneWorkerAndStopsOnRecovery ()
		{
		var host = new FakeDriverHost ();
		var protocol = new FakeProtocol ();
		AppleTvPairingSessionState.Instance.CurrentProtocol = protocol;
		var delay = new TaskCompletionSource<bool> (TaskCreationOptions.RunContinuationsAsynchronously);
		var logic = new AppleTvVideoServerLogic (host, () => host, (_, _) => delay.Task);
		int attempts = 0;
		Task<bool> Connect ()
			{
			attempts++;
			protocol.IsConnected = true;
			return Task.FromResult (false);
			}
		Task recovery = logic.RunConnectionRecoveryAsync (protocol, Connect, true, CancellationToken.None);
		await logic.RunConnectionRecoveryAsync (protocol, Connect, true, CancellationToken.None);
		delay.SetResult (true);
		await recovery;
		Assert.AreEqual (1, attempts);
		}

	[Test]
	public async Task DisconnectDuringStartupCompletionUsesBackoff ()
		{
		var host = new FakeDriverHost ();
		var protocol = new FakeProtocol ();
		AppleTvPairingSessionState.Instance.CurrentProtocol = protocol;
		var delays = new List<TimeSpan> ();
		var logic = new AppleTvVideoServerLogic (host, () => host, (delay, _) =>
			{
			delays.Add (delay);
			return Task.CompletedTask;
			});
		int attempts = 0;
		async Task<bool> Connect ()
			{
			protocol.IsConnected = true;
			if (++attempts == 1)
				{
				protocol.IsConnected = false;
				await logic.RunConnectionRecoveryAsync (protocol, Connect, true, CancellationToken.None);
				}
			return false;
			}
		await logic.RunConnectionRecoveryAsync (protocol, Connect, false, CancellationToken.None);
		Assert.AreEqual (2, attempts);
		CollectionAssert.AreEqual (new[] { TimeSpan.FromSeconds (2) }, delays);
		}

	[Test]
	public async Task ReloadOfAnUnpairedDeviceDoesNotScheduleReconnects ()
		{
		var host = new FakeDriverHost ();
		var protocol = new FakeProtocol ();
		AppleTvPairingSessionState.Instance.CurrentProtocol = protocol;
		int delays = 0;
		var logic = new AppleTvVideoServerLogic (host, () => host, (_, _) =>
			{
			delays++;
			return Task.CompletedTask;
			});
		await logic.RunConnectionRecoveryAsync (protocol,
			() => logic.ConfigureAppleTvAsync (protocol, "", (_, _, _, _) => throw new InvalidOperationException (), CancellationToken.None),
			false, CancellationToken.None);
		Assert.AreEqual (0, delays);
		}

	private sealed class FakeDriverHost : IAppleTvDriverHost
		{
		internal readonly List<string> Log = [];

		public string BaseModel => "FakeModel";

		public object GetSetting (string key) => null;

		public void SaveSetting (string key, object value)
			{
			}

		public void ModifyUserAttribute (string attributeId, string description) => Log.Add (description);

		public void LogDiagnostic (string message) => Log.Add (message);
		}

	private sealed class FakeProtocol : IAppleTvProtocol
		{
		public string AppleTvName { get; set; } = string.Empty;

		public string PairingPin { get; set; } = string.Empty;

		public bool IsConnected
			{
			get; set;
			}

		public Task ConnectCompanionAsync (string address, int port, HapCredentials credentials, string stableIdentifier, string appleTvName)
			=> Task.CompletedTask;

		public void SetCompanionConnectionState (bool connected) => IsConnected = connected;
		}
	}