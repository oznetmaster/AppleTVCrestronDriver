// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause. See LICENSE.
#if !NATIVE_VIDEO_SIMULATION && !NATIVE_VIDEO_PAIR_VERIFY
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using AppleTvControlLibrary.Auth;
using AppleTvControlLibrary.Discovery.AirPlay;
using AppleTvControlLibrary.Mrp.AirPlay.Auth;
using AppleTvControlLibrary.Mrp.AirPlay.Http;
namespace AppleTV.CrestronDriver.Extension;

internal static class AirPlayEndpoint
	{
	internal static async Task<int> Port (string host, CancellationToken token)
		{
		try
			{
			var found = await new MulticastAirPlayDiscovery ().ScanAsync (TimeSpan.FromSeconds (3), token).ConfigureAwait (false);
			var service = found.FirstOrDefault (x => x.Address?.ToString () == host);
			if (service?.Port is > 0 and <= 65535)
				{
				return service.Port;
				}
			}
		catch (Exception)
			{
			token.ThrowIfCancellationRequested ();
			}

		return 7000;
		}
	}
#endif