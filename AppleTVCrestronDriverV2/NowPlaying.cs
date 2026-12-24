// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause. See LICENSE.
using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Globalization;
using System.Text;

namespace MediaFeedback
	{
	// Versioned, read-only status. No credentials, URLs or commands on this channel.
	[DataContract]
	internal sealed class Playback
		{
		internal bool _confirmedOnDemand;
		internal const int PORT = 49485;
		internal const int MAX_BYTES = 4096;
		[DataMember (IsRequired = true)]
		public int Version = 1;
		[DataMember (IsRequired = true)]
		public string Source;
		[DataMember (IsRequired = true)]
		public string State;
		[DataMember]
		public string Title, Detail, App, Artist, Album;
		[DataMember]
		public int? Elapsed, Duration;

		internal static string Clean (string s, int max)
			{
			var b = new StringBuilder ();
			foreach (char c in (s ?? "").Trim ())
				{
				if (b.Length >= max)
					{
					break;
					}

				if (!char.IsControl (c))
					{
					b.Append (c);
					}
				else
					{
					b.Append (' ');
					}
				}

			if (b.Length > 0 && char.IsHighSurrogate (b[b.Length - 1]))
				{
				b.Length--;
				}

			return b.ToString ();
			}

		internal void Normalize ()
			{
			if (Version != 1 || string.IsNullOrWhiteSpace (Source) || Source.Length > 128 || Clean (Source, 128) != Source ||
				 !(State == "Playing" || State == "Paused" || State == "Seeking" || State == "Buffering" || State == "Idle" || State == "Offline"))
				{
				throw new InvalidDataException ("Invalid metadata");
				}

			Title = Clean (Title, 160);
			Detail = Clean (Detail, 120);
			App = Clean (App, 80);
			Artist = Clean (Artist, 80);
			Album = Clean (Album, 100);
			if (State == "Idle" || State == "Offline")
				{
				Title = Detail = App = Artist = Album = "";
				Elapsed = Duration = null;
				}

			if (Duration <= 0)
				{
				Duration = null;
				}

			if (Elapsed < 0)
				{
				Elapsed = 0;
				}

			if (Elapsed > Duration)
				{
				Elapsed = Duration;
				}
			}

		internal static string Clock (int? n)
			{
			if (!n.HasValue)
				{
				return "";
				}

			int s = n.Value;
			return (s >= 3600 ? (s / 3600).ToString (CultureInfo.InvariantCulture) + ":" : "") +
				 ((s / 60) % 60).ToString (s >= 3600 ? "00" : "0", CultureInfo.InvariantCulture) + ":" + (s % 60).ToString ("00", CultureInfo.InvariantCulture);
			}

		internal bool Timed
			{
			get
				{
				return Elapsed.HasValue && Duration > 0;
				}
			}

		internal int Percent
			{
			get
				{
				return Timed ? (int)(100L * Elapsed.Value / Duration.Value) : 0;
				}
			}

		internal string Time
			{
			get
				{
				return Clock (Elapsed) + (Timed ? " / " + Clock (Duration) : "");
				}
			}

		internal string Summary
			{
			get
				{
				return State == "Idle" || State == "Offline" ? "" : State + "   " + (Title.Length > 0 ? Title : App) + (Time.Length == 0 ? "" : "   " + Time);
				}
			}

		internal byte[] Encode ()
			{
			Normalize ();
			using (var m = new MemoryStream ())
				{
				new DataContractJsonSerializer (typeof (Playback)).WriteObject (m, this);
				if (m.Length > MAX_BYTES)
					{
					throw new InvalidDataException ();
					}

				return m.ToArray ();
				}
			}

		internal static Playback Decode (byte[] data)
			{
			if (data == null || data.Length == 0 || data.Length > MAX_BYTES)
				{
				throw new InvalidDataException ();
				}

			using (var m = new MemoryStream (data))
				{
				var p = (Playback)new DataContractJsonSerializer (typeof (Playback)).ReadObject (m);
				if (p == null)
					{
					throw new InvalidDataException ();
					}

				p.Normalize ();
				return p;
				}
			}
		}
	}