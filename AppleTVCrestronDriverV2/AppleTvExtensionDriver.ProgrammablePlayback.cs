// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause; see LICENSE.

using Crestron.DeviceDrivers.SDK.EntityModel.Attributes;

namespace AppleTV.CrestronDriver.Extension;

// Action sequences issue one pulse through the same handlers as native media commands.
public sealed partial class AppleTvExtensionDriver
	{
	[EntityCommand (Id = "appleTvPlay", FriendlyName = "Apple TV Play")]
	[EntityCommandMetadata (Programmable = true)]
	public void PerformPlay () => NativePlay (CommandFunction.Pulse);

	[EntityCommand (Id = "appleTvPause", FriendlyName = "Apple TV Pause")]
	[EntityCommandMetadata (Programmable = true)]
	public void PerformPause () => NativePause (CommandFunction.Pulse);

	[EntityCommand (Id = "appleTvPreviousTrack", FriendlyName = "Apple TV Previous Track")]
	[EntityCommandMetadata (Programmable = true)]
	public void PerformPreviousTrack () => NativePrevious (CommandFunction.Pulse);

	[EntityCommand (Id = "appleTvNextTrack", FriendlyName = "Apple TV Next Track")]
	[EntityCommandMetadata (Programmable = true)]
	public void PerformNextTrack () => NativeNext (CommandFunction.Pulse);
	}