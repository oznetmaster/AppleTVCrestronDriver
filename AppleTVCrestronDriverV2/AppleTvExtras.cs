// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause. See LICENSE.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using AppleTvControlLibrary.Protocol;

using Crestron.DeviceDrivers.SDK.EntityModel.Attributes;

namespace AppleTV.CrestronDriver.Extension;

internal static class AppleGestures
	{
	internal static string Account (IDictionary<string, string> profiles, string requested)
		{
		if (string.IsNullOrWhiteSpace (requested))
			{
			throw new ArgumentException ("Choose a profile.");
			}

		if (profiles.ContainsKey (requested))
			{
			return requested;
			}

		var matches = profiles.Where (x => string.Equals (x.Value, requested.Trim (), StringComparison.OrdinalIgnoreCase)).Take (2).ToArray ();
		if (matches.Length != 1)
			{
			throw new ArgumentException ("Choose a unique Apple TV profile.");
			}

		return matches[0].Key;
		}

	internal static async Task PlayAsync (string action, Func<HidCommand, Task> down, Func<HidCommand, Task> up, Func<int, Task> delay)
		{
		var key = action switch
			{
				"ControlCenter" or "AppSwitcher" => HidCommand.Home,
				"HoldSelect" => HidCommand.Select,
				"HoldMenu" => HidCommand.Menu,
				_ => throw new ArgumentException ("Unknown gesture.")
				};
		bool twice = action == "AppSwitcher";
		for (int i = 0; i < (twice ? 2 : 1); i++)
			{
			if (i != 0)
				{
				await delay (110).ConfigureAwait (false);
				}

			try
				{
				await down (key).ConfigureAwait (false);
				await delay (twice ? 45 : 950).ConfigureAwait (false);
				}
			finally
				{
				await up (key).ConfigureAwait (false);
				}
			}
		}
	}

#if !NATIVE_VIDEO_SIMULATION && !NATIVE_VIDEO_PAIR_VERIFY
internal sealed partial class AppleTvNativeLink
	{
	// Access only while holding _commands. A timeout belongs to exactly one session and scan.
	private int _scanGeneration;
	private AppleTvCompanionSession _scanSession;
	private MediaControlCommand _endCommand;

	private async Task EndScanAsync (AppleTvCompanionSession session)
		{
		if (_scanSession == null)
			{
			return;
			}

		if (ReferenceEquals (_scanSession, session))
			{
			await session.SendMediaCommandAsync (_endCommand).ConfigureAwait (false);
			}

		_scanSession = null;
		++_scanGeneration;
		}

	private async Task ScanAsync (AppleTvCompanionSession session, string request)
		{
		bool forward = request.StartsWith ("Forward", StringComparison.Ordinal);
		var end = forward ? MediaControlCommand.FastForwardEnd : MediaControlCommand.RewindEnd;
		if (request == "Stop" || request.EndsWith ("End", StringComparison.Ordinal))
			{
			if (request == "Stop" || _endCommand == end)
				{
				await EndScanAsync (session).ConfigureAwait (false);
				}

			return;
			}

		if (request is not ("ForwardPulse" or "ReversePulse" or "ForwardBegin" or "ReverseBegin"))
			{
			throw new ArgumentException ("Unknown scan action.");
			}

		await EndScanAsync (session).ConfigureAwait (false);
		_scanSession = session;
		_endCommand = end;
		_ = StopAfterAsync (session, ++_scanGeneration, request.EndsWith ("Pulse", StringComparison.Ordinal) ? 750 : 8000);
		await session.SendMediaCommandAsync (forward ? MediaControlCommand.FastForwardBegin : MediaControlCommand.RewindBegin).ConfigureAwait (false);
		}

	private async Task StopAfterAsync (AppleTvCompanionSession session, int generation, int milliseconds)
		{
		await Task.Delay (milliseconds).ConfigureAwait (false);
		await _commands.WaitAsync ().ConfigureAwait (false);
		try
			{
			if (generation == _scanGeneration && session.IsConnected && ReferenceEquals (session, Volatile.Read (ref _session)))
				{
				await EndScanAsync (session).ConfigureAwait (false);
				}
			}
		catch (Exception)
			{
			_log?.Invoke ("Could not end Apple TV scan.");
			}
		finally
			{
			_commands.Release ();
			}
		}
	}
#endif

public sealed partial class AppleTvExtensionDriver
	{
	private volatile string _availableProfiles = "";

	[EntityProperty (Id = "appleTvProfiles")]
	public string AvailableProfiles => _availableProfiles;

	private void Extra (string action) => _ = SendBridgeCommandAsync ("CMD:" + action, "send Apple TV command");

	[EntityCommand (Id = "appleTvSwitchProfile", FriendlyName = "Apple TV Switch Profile")]
	[EntityCommandMetadata (Programmable = true)]
	public void SwitchProfile ([EntityParameter] string name)
		{
		if (!string.IsNullOrWhiteSpace (name) && name.Length <= 128 && !name.Any (char.IsControl))
			{
			Extra ("ACCOUNT:" + name);
			}
		}

	[EntityCommand (Id = "appleTvSkipSeconds", FriendlyName = "Apple TV Skip Seconds")]
	[EntityCommandMetadata (Programmable = true)]
	public void SkipSeconds ([EntityParameter (RangeMinimum = -600, RangeMaximum = 600)] long seconds)
		{
		if (seconds is >= -600 and <= 600 && seconds != 0)
			{
			Extra ("SKIP:" + seconds.ToString (System.Globalization.CultureInfo.InvariantCulture));
			}
		}

	internal static string ScanCommand (bool forward, CommandFunction action) =>
		 "SCAN:" + (forward ? "Forward" : "Reverse") + (action switch
			 {
				 CommandFunction.Pulse => "Pulse",
				 CommandFunction.High => "Begin",
				 CommandFunction.Low => "End",
				 _ => throw new ArgumentOutOfRangeException (nameof (action))
				 });

	[EntityCommand (Id = "mediaPlayback:forwardScan")]
	public void NativeForwardScan ([EntityParameter] CommandFunction action) => Extra (ScanCommand (true, action));

	[EntityCommand (Id = "mediaPlayback:reverseScan")]
	public void NativeReverseScan ([EntityParameter] CommandFunction action) => Extra (ScanCommand (false, action));

	[EntityCommand (Id = "appleTvFastForward", FriendlyName = "Apple TV Fast Forward")]
	[EntityCommandMetadata (Programmable = true)]
	public void ExtraFastForward () => Extra ("SCAN:ForwardPulse");

	[EntityCommand (Id = "appleTvRewind", FriendlyName = "Apple TV Rewind")]
	[EntityCommandMetadata (Programmable = true)]
	public void ExtraRewind () => Extra ("SCAN:ReversePulse");

	[EntityCommand (Id = "appleTvBeginFastForward", FriendlyName = "Apple TV Begin Fast Forward")]
	[EntityCommandMetadata (Programmable = true)]
	public void ExtraBeginFastForward () => Extra ("SCAN:ForwardBegin");

	[EntityCommand (Id = "appleTvBeginRewind", FriendlyName = "Apple TV Begin Rewind")]
	[EntityCommandMetadata (Programmable = true)]
	public void ExtraBeginRewind () => Extra ("SCAN:ReverseBegin");

	[EntityCommand (Id = "appleTvEndScan", FriendlyName = "Apple TV End Scan")]
	[EntityCommandMetadata (Programmable = true)]
	public void ExtraEndScan () => Extra ("SCAN:Stop");

	[EntityCommand (Id = "appleTvSkipForward10", FriendlyName = "Apple TV Skip Forward 10")]
	[EntityCommandMetadata (Programmable = true)]
	public void ExtraSkipForward10 () => Extra ("SKIP:10");

	[EntityCommand (Id = "appleTvSkipBack10", FriendlyName = "Apple TV Skip Back 10")]
	[EntityCommandMetadata (Programmable = true)]
	public void ExtraSkipBack10 () => Extra ("SKIP:-10");

	[EntityCommand (Id = "appleTvControlCenter", FriendlyName = "Apple TV Control Center")]
	[EntityCommandMetadata (Programmable = true)]
	public void ExtraControlCenter () => Extra ("GESTURE:ControlCenter");

	[EntityCommand (Id = "appleTvAppSwitcher", FriendlyName = "Apple TV App Switcher")]
	[EntityCommandMetadata (Programmable = true)]
	public void ExtraAppSwitcher () => Extra ("GESTURE:AppSwitcher");

	[EntityCommand (Id = "appleTvHoldSelect", FriendlyName = "Apple TV Hold Select")]
	[EntityCommandMetadata (Programmable = true)]
	public void ExtraHoldSelect () => Extra ("GESTURE:HoldSelect");

	[EntityCommand (Id = "appleTvHoldMenu", FriendlyName = "Apple TV Hold Menu")]
	[EntityCommandMetadata (Programmable = true)]
	public void ExtraHoldMenu () => Extra ("GESTURE:HoldMenu");

	[EntityCommand (Id = "appleTvRefreshProfiles", FriendlyName = "Apple TV Refresh Profiles")]
	[EntityCommandMetadata (Programmable = true)]
	public void ExtraRefreshProfiles () => Extra ("ACCOUNT");

	[EntityCommand (Id = "appleTvScreensaver", FriendlyName = "Apple TV Screensaver")]
	[EntityCommandMetadata (Programmable = true)]
	public void ExtraScreensaver () => Extra ("HID:Screensaver");

	[EntityCommand (Id = "appleTvChannelIncrement", FriendlyName = "Apple TV Channel Increment")]
	[EntityCommandMetadata (Programmable = true)]
	public void ExtraChannelIncrement () => Extra ("HID:ChannelIncrement");

	[EntityCommand (Id = "appleTvChannelDecrement", FriendlyName = "Apple TV Channel Decrement")]
	[EntityCommandMetadata (Programmable = true)]
	public void ExtraChannelDecrement () => Extra ("HID:ChannelDecrement");

	[EntityCommand (Id = "appleTvPageUp", FriendlyName = "Apple TV Page Up")]
	[EntityCommandMetadata (Programmable = true)]
	public void ExtraPageUp () => Extra ("HID:PageUp");

	[EntityCommand (Id = "appleTvPageDown", FriendlyName = "Apple TV Page Down")]
	[EntityCommandMetadata (Programmable = true)]
	public void ExtraPageDown () => Extra ("HID:PageDown");

	[EntityCommand (Id = "appleTvGuide", FriendlyName = "Apple TV Guide")]
	[EntityCommandMetadata (Programmable = true)]
	public void ExtraGuide () => Extra ("HID:Guide");

	}