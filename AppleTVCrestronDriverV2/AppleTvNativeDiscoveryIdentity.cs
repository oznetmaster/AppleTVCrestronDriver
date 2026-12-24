// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause; see LICENSE.
#if !NATIVE_VIDEO_SIMULATION
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

using AppleTvControlLibrary.Discovery.Companion;

namespace AppleTV.CrestronDriver.Extension;

// Discovery metadata belongs to Native V2, including when it uses a read-only legacy pairing.
internal sealed class AppleTvNativeDiscoveryIdentity (ICredentialFileStore store)
	{
	private static readonly object _storeLock = new ();

	[DataContract]
	internal sealed class Binding
		{
		[DataMember]
		internal string PairingId
			{
			get;
			set;
			}

		[DataMember]
		internal string Address
			{
			get;
			set;
			}

		[DataMember]
		internal int Port
			{
			get;
			set;
			}

		[DataMember]
		internal string AdvertisedId
			{
			get;
			set;
			}

		[DataMember]
		internal string[] Names
			{
			get;
			set;
			}
		}

	internal Binding Read (string pairingId)
		{
		Binding binding = ReadEntry (Entry (pairingId));
		return string.Equals (binding?.PairingId, pairingId, StringComparison.Ordinal) ? binding : null;
		}

	internal string FindPairingId (string name)
		{
		return store.EnumerateEntries ()
			.Select (ReadEntry)
			.Where (binding => binding?.Names?.Any (known => SameName (known, name)) == true)
			.Select (binding => binding.PairingId)
			.Where (id => !string.IsNullOrWhiteSpace (id))
			.Distinct (StringComparer.Ordinal)
			.Take (2)
			.ToArray () is [string id] ? id : null;
		}

	internal void Remember (string pairingId, string configuredName, CompanionDiscoveryResult service)
		{
		// Only called for the address and port of an authenticated live Companion session.
		lock (_storeLock)
			{
			Binding previous = Read (pairingId);
			string address = service.Address.ToString ();
			string advertisedId = string.IsNullOrWhiteSpace (service.UniqueId) ? previous?.AdvertisedId : service.UniqueId;
			string[] names = new[] { service.Name, configuredName }.Concat (previous?.Names ?? [])
				.Where (name => !string.IsNullOrWhiteSpace (name))
				.Distinct (StringComparer.OrdinalIgnoreCase)
				.Take (16)
				.ToArray ();
			if (previous?.Address == address && previous.Port == service.Port && previous.AdvertisedId == advertisedId
				&& names.SequenceEqual (previous.Names ?? []))
				{
				return;
				}

			using var buffer = new MemoryStream ();
			new DataContractJsonSerializer (typeof (Binding)).WriteObject (buffer, new Binding
				{
				PairingId = pairingId,
				Address = address,
				Port = service.Port,
				AdvertisedId = advertisedId,
				Names = names
				});
			store.WriteAtomically (Entry (pairingId), buffer.ToArray ());
			}
		}

	internal static IEnumerable<CompanionDiscoveryResult> Candidates (
		AppleTvStoredDevice pairing, Binding binding, IEnumerable<CompanionDiscoveryResult> services)
		{
		string advertisedId = !string.IsNullOrWhiteSpace (binding?.AdvertisedId) ? binding.AdvertisedId
			: pairing.UniqueId.StartsWith (AppleTvNativeLink.PAIRED_ID_PREFIX, StringComparison.Ordinal) ? null : pairing.UniqueId;
		return services.Where (service => service.Address is not null && service.Port is > 0 and <= 65535)
			.Select (service => (Service: service, Priority: MatchPriority (service, pairing, binding, advertisedId)))
			.Where (match => match.Priority != 0)
			.OrderByDescending (match => match.Priority)
			.GroupBy (match => (match.Service.Address, match.Service.Port))
			.Select (matches => matches.First ().Service)
			.Take (4);
		}

	private static int MatchPriority (CompanionDiscoveryResult service, AppleTvStoredDevice pairing, Binding binding, string advertisedId)
		{
		if (!string.IsNullOrEmpty (advertisedId) && string.Equals (advertisedId, service.UniqueId, StringComparison.OrdinalIgnoreCase))
			{
			return 3;
			}

		string address = service.Address.ToString ();
		if (address == binding?.Address || address == pairing.Address)
			{
			return 2;
			}

		return SameName (service.Name, pairing.Name) || binding?.Names?.Any (name => SameName (name, service.Name)) == true ? 1 : 0;
		}

	internal static bool SameName (string left, string right) =>
		!string.IsNullOrWhiteSpace (left) && !string.IsNullOrWhiteSpace (right) &&
		string.Equals (left.Trim (), right.Trim (), StringComparison.OrdinalIgnoreCase);

	private Binding ReadEntry (string entry)
		{
		try
			{
			using Stream input = store.OpenRead (entry);
			return (Binding)new DataContractJsonSerializer (typeof (Binding)).ReadObject (input);
			}
		catch (Exception)
			{
			// A missing or damaged discovery hint must not block an existing pairing.
			return null;
			}
		}

	private static string Entry (string pairingId)
		{
		using var sha = SHA256.Create ();
		return BitConverter.ToString (sha.ComputeHash (Encoding.UTF8.GetBytes (pairingId))).Replace ("-", "") + ".json";
		}
	}
#endif