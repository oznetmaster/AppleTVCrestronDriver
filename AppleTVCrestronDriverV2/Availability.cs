// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause. See LICENSE.
#if !NATIVE_VIDEO_SIMULATION && !NATIVE_VIDEO_PAIR_VERIFY
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Crestron.DeviceDrivers.SDK.EntityModel.Attributes;
using Crestron.DeviceDrivers.SDK.EntityModel;

namespace AppleTV.CrestronDriver.Extension;

internal sealed partial class AppleTvNativeLink
	{
	internal static bool SameDevice (string expected, string observed) =>
		 !string.IsNullOrWhiteSpace (expected) && string.Equals (expected, observed, StringComparison.OrdinalIgnoreCase);

	internal static async Task<bool> ConfirmPresenceAsync (string pairingId, CancellationToken token)
		{
		var binding = _discoveryIdentity.Read (pairingId);
		if (string.IsNullOrWhiteSpace (binding?.AdvertisedId))
			{
			return false;
			}

		var services = await new AppleTvMulticastDiscoveryAdapter ()
			 .ScanAsync (TimeSpan.FromSeconds (4), token).ConfigureAwait (false);
		token.ThrowIfCancellationRequested ();
		return services.Any (s => s.Address != null && s.Port is > 0 and <= 65535 &&
			 SameDevice (binding.AdvertisedId, s.UniqueId));
		}
	}

public sealed partial class AppleTvExtensionDriver
	{
	private readonly CompanionAvailability _availability;
	private bool _controlReady;

	[EntityProperty (Id = "appleTvControlReady")]
	[EntityPropertyMetadata (Programmable = true)]
	public bool AppleTvControlReady => _controlReady;

	private void PublishAvailability (bool available)
		{
		OnlineIndicatorIsOnline = available;
		ReadyIndicatorIsReady = available;
		if (!available)
			{
			PowerStatusLabel = "Unknown";
			PublishNativePower ();
			}
		}
	}
#endif