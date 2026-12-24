// Copyright © 2026 Neil Colvin.
// Licensed under the MIT License with Commons Clause. See LICENSE file in the project root for full license information.

using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace AppleTV.CrestronDriver;

internal sealed class AppleTvStoredDevice
	{
	private static readonly object _saveLock = new ();
	// The Crestron video server driver's own manifest BaseModel (AppleTVCrestronDriver.json's
	// GeneralInformation.BaseModel). The video server is the sole owner of Companion Link
	// pairing/credentials and therefore the sole owner of each Apple TV's UniqueId - the value
	// the bridge (see AppleTvBridgePort/AppleTvBridgeServer) derives its loopback port from. The
	// extension driver (a distinct manifest BaseModel, "Apple TV Companion Media", with its own
	// isolated credential storage - see SharedStorage/CrestronCredentialFileStore) uses this
	// constant purely to look up the video server's UniqueId for a given Apple TV name so it can
	// compute the same bridge port candidates, never to read or reuse its pairing credentials.
	internal const string VIDEO_SERVER_BASE_MODEL = "Apple TV Companion";

	public string Address
		{
		get;
		set;
		} = string.Empty;

	public int Port
		{
		get;
		set;
		}

	public string Name
		{
		get;
		set;
		} = string.Empty;

	public string UniqueId
		{
		get;
		set;
		} = string.Empty;

	public string StableIdentifier
		{
		get;
		set;
		} = string.Empty;

	public byte[] Ltpk
		{
		get;
		set;
		} = [];

	public byte[] Ltsk
		{
		get;
		set;
		} = [];

	public byte[] AtvId
		{
		get;
		set;
		} = [];

	public byte[] ClientId
		{
		get;
		set;
		} = [];

	/// <summary>
	/// Gets a value indicating whether this record has full Companion Link pairing
	/// credentials, as opposed to being a discovery-only record (name/address/port/unique id
	/// persisted before pairing has ever completed).
	/// </summary>
	public bool IsPaired => Ltpk.Length > 0 && Ltsk.Length > 0 && AtvId.Length > 0 && ClientId.Length > 0;

	internal static AppleTvStoredDevice LoadForName (string name, string baseModel) => LoadForName (name, new CrestronCredentialFileStore (baseModel));

	internal static AppleTvStoredDevice LoadForName (string name, ICredentialFileStore store)
		{
		return string.IsNullOrWhiteSpace (name) ? null : Load (store,
			device => string.Equals (device.Name, name.Trim (), StringComparison.OrdinalIgnoreCase));
		}

	internal static AppleTvStoredDevice LoadForUniqueId (string uniqueId, ICredentialFileStore store) =>
		string.IsNullOrWhiteSpace (uniqueId) ? null : Load (store,
			device => string.Equals (device.UniqueId, uniqueId, StringComparison.Ordinal));

	private static AppleTvStoredDevice Load (ICredentialFileStore store, Func<AppleTvStoredDevice, bool> matches)
		{
		foreach (string entryId in store.EnumerateEntries ())
			{
			try
				{
				StoredDeviceFile deviceFile;
				using (Stream stream = store.OpenRead (entryId))
					{
					deviceFile = (StoredDeviceFile)new DataContractJsonSerializer (typeof (StoredDeviceFile)).ReadObject (stream);
					}

				AppleTvStoredDevice device = deviceFile?.ToStoredDevice ();
				if (device is not null && matches (device))
					{
					return device;
					}
				}
			catch (Exception)
				{
				// A malformed or unrelated file must not prevent lookup of other paired Apple TVs.
				}
			}

		return null;
		}

	internal static void Save (AppleTvStoredDevice device, string baseModel) => Save (device, new CrestronCredentialFileStore (baseModel));

	internal static void UpdateNameForPairing (AppleTvStoredDevice authenticated, string name, ICredentialFileStore store)
		{
		if (authenticated?.IsPaired != true || string.IsNullOrWhiteSpace (authenticated.UniqueId) || string.IsNullOrWhiteSpace (name))
			{
			return;
			}

		string entryId = GetPathKey (authenticated.UniqueId) + ".json";
		lock (_saveLock)
			{
			if (!store.EnumerateEntries ().Contains (entryId, StringComparer.Ordinal))
				{
				return;
				}

			var serializer = new DataContractJsonSerializer (typeof (StoredDeviceFile));
			StoredDeviceFile record;
			using (Stream input = store.OpenRead (entryId))
				{
				record = (StoredDeviceFile)serializer.ReadObject (input);
				}

			AppleTvStoredDevice current = record?.ToStoredDevice ();
			if (current?.IsPaired != true || current.Name == name || current.UniqueId != authenticated.UniqueId
				|| current.StableIdentifier != authenticated.StableIdentifier || !current.AtvId.SequenceEqual (authenticated.AtvId)
				|| !current.ClientId.SequenceEqual (authenticated.ClientId) || !current.Ltpk.SequenceEqual (authenticated.Ltpk)
				|| !current.Ltsk.SequenceEqual (authenticated.Ltsk))
				{
				return;
				}

			record.Name = name;
			using var buffer = new MemoryStream ();
			serializer.WriteObject (buffer, record);
			store.WriteAtomically (entryId, buffer.ToArray ());
			}
		}

	internal static void Save (AppleTvStoredDevice device, ICredentialFileStore store)
		{
		if (device is null)
			{
			throw new ArgumentNullException (nameof (device));
			}

		if (string.IsNullOrWhiteSpace (device.UniqueId))
			{
			throw new ArgumentException ("An Apple TV stable identifier is required.", nameof (device));
			}

		string entryId = GetPathKey (device.UniqueId) + ".json";
		lock (_saveLock)
			{
			StoredDeviceFile record = StoredDeviceFile.FromStoredDevice (device);
			if (store.EnumerateEntries ().Contains (entryId, StringComparer.OrdinalIgnoreCase))
				{
				using Stream existing = store.OpenRead (entryId);
				var previous = (StoredDeviceFile)new DataContractJsonSerializer (typeof (StoredDeviceFile)).ReadObject (existing);
				record.ExtensionData = previous?.ExtensionData;
				}

			using var buffer = new MemoryStream ();
			new DataContractJsonSerializer (typeof (StoredDeviceFile)).WriteObject (buffer, record);
			store.WriteAtomically (entryId, buffer.ToArray ());
			}
		}

	[DataContract]
	private sealed class StoredDeviceFile : IExtensibleDataObject
		{
		public ExtensionDataObject ExtensionData
			{
			get;
			set;
			}

		[DataMember (Name = "Address")]
		public string Address
			{
			get;
			set;
			}

		[DataMember (Name = "Port")]
		public int Port
			{
			get;
			set;
			}

		[DataMember (Name = "Name")]
		public string Name
			{
			get;
			set;
			}

		[DataMember (Name = "UniqueId")]
		public string UniqueId
			{
			get;
			set;
			}

		[DataMember (Name = "StableIdentifier")]
		public string StableIdentifier
			{
			get;
			set;
			}

		[DataMember (Name = "Ltpk")]
		public string Ltpk
			{
			get;
			set;
			}

		[DataMember (Name = "Ltsk")]
		public string Ltsk
			{
			get;
			set;
			}

		[DataMember (Name = "AtvId")]
		public string AtvId
			{
			get;
			set;
			}

		[DataMember (Name = "ClientId")]
		public string ClientId
			{
			get;
			set;
			}

		internal static StoredDeviceFile FromStoredDevice (AppleTvStoredDevice device) => new ()
			{
			Address = device.Address,
			Port = device.Port,
			Name = device.Name,
			UniqueId = device.UniqueId,
			StableIdentifier = device.StableIdentifier,
			Ltpk = Convert.ToBase64String (device.Ltpk),
			Ltsk = Convert.ToBase64String (device.Ltsk),
			AtvId = Convert.ToBase64String (device.AtvId),
			ClientId = Convert.ToBase64String (device.ClientId)
			};

		internal AppleTvStoredDevice ToStoredDevice () => new ()
			{
			Address = Address ?? string.Empty,
			Port = Port,
			Name = Name ?? string.Empty,
			UniqueId = UniqueId ?? string.Empty,
			StableIdentifier = StableIdentifier ?? string.Empty,
			Ltpk = Convert.FromBase64String (Ltpk ?? string.Empty),
			Ltsk = Convert.FromBase64String (Ltsk ?? string.Empty),
			AtvId = Convert.FromBase64String (AtvId ?? string.Empty),
			ClientId = Convert.FromBase64String (ClientId ?? string.Empty)
			};
		}

	private static string GetPathKey (string value)
		{
		char[] invalidCharacters = Path.GetInvalidFileNameChars ();
		char[] characters = value.Trim ().ToUpperInvariant ().ToCharArray ();
		for (int index = 0; index < characters.Length; index++)
			{
			if (Array.IndexOf (invalidCharacters, characters[index]) >= 0)
				{
				characters[index] = '_';
				}
			}

		return new string (characters);
		}
	}