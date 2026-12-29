// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause; see LICENSE.
#if NATIVE_VIDEO_SIMULATION
global using AppleTvControlLink = AppleTV.CrestronDriver.Extension.AppleTvSimulationLink;

using System;
using System.Threading;
using System.Threading.Tasks;

namespace AppleTV.CrestronDriver.Extension;

internal sealed class AppleTvSimulationLink (Action<string> log) : IDisposable
	{
	private const string NAME = "Native Simulation";
	private bool _awake = true;
	internal bool IsConnected { get; private set; }
	internal event Action<string> LineReceived;
	internal event Action Disconnected { add { } remove { } }

	internal static AppleTvStoredDevice ReadPairing (string name) => name == NAME
		? new () { Name = NAME, UniqueId = "simulation", StableIdentifier = "simulation", Ltpk = [1], Ltsk = [1], AtvId = [1], ClientId = [1] }
		: null;

	internal Task ConnectAsync (string name, string uniqueId, CancellationToken token)
		{
		token.ThrowIfCancellationRequested ();
		if (name != NAME || uniqueId != "simulation")
			throw new ArgumentException ("Use the isolated simulation identity.");
		IsConnected = true;
		return Task.CompletedTask;
		}

	internal Task SendCommandAsync (string line, AppleCommandHistory history = null, AppleCommandHistory.Entry record = null)
		{
		if (!IsConnected)
			throw new InvalidOperationException ("The simulation link is closed.");
		switch (line)
			{
			case "CMD:REFRESHSTATUS":
				LineReceived?.Invoke (AppleTvBridgeProtocol.EVENT_CONNECTED);
				ReportPower ();
				break;
			case "CMD:REFRESHAPPS":
				LineReceived?.Invoke (AppleTvBridgeProtocol.EVENT_APPS_PREFIX +
					AppleTvBridgeProtocol.EncodeApps ([("lab.streaming", "Lab Streaming")]));
				break;
			case "CMD:POWER:On":
			case "CMD:POWER:Off":
				_awake = line.EndsWith (":On", StringComparison.Ordinal);
				ReportPower ();
				break;
			}
		log?.Invoke ("Apple TV simulation handled " + line.Split (':')[1]);
		return Task.CompletedTask;
		}

	private void ReportPower ()
		{
		LineReceived?.Invoke (AppleTvBridgeProtocol.EVENT_POWER_PREFIX + (_awake ? "On" : "Off"));
		LineReceived?.Invoke (AppleTvBridgeProtocol.EVENT_SYSTEM_STATUS_PREFIX + (_awake ? "Awake" : "Asleep"));
		}

	public void Dispose () => IsConnected = false;
	}
#endif