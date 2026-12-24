// Copyright © 2026 Neil Colvin.
// Licensed under the MIT License with Commons Clause. See LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.IO;

using Directory = Crestron.SimplSharp.CrestronIO.Directory;
using File = Crestron.SimplSharp.CrestronIO.File;

namespace AppleTV.CrestronDriver;

/// <summary>
/// Default <see cref="ICredentialFileStore"/> implementation backed by the real
/// credential directory on the Crestron control system's filesystem.
/// </summary>
internal sealed class CrestronCredentialFileStore (string baseModel, bool readOnly = false) : ICredentialFileStore
	{
	private string CredentialDirectory => SharedStorage.GetCredentialDirectory (baseModel, createIfMissing: !readOnly);

	public IEnumerable<string> EnumerateEntries ()
		{
		string directory = CredentialDirectory;
		if (readOnly && !Directory.Exists (directory))
			{
			yield break;
			}

		foreach (string path in Directory.GetFiles (directory, "*.json"))
			{
			yield return Path.GetFileName (path);
			}
		}

	public Stream OpenRead (string entryId) => new CrestronStreamAdapter (File.OpenRead (Path.Combine (CredentialDirectory, entryId)));

	public void WriteAtomically (string entryId, byte[] contents)
		{
		if (readOnly)
			{
			throw new NotSupportedException ("The existing pairing store is read-only.");
			}

		WriteFileAtomically (Path.Combine (CredentialDirectory, entryId), contents);
		}

	internal static void WriteFileAtomically (string path, byte[] contents)
		{
		string temporary = path + "." + Guid.NewGuid ().ToString ("N") + ".tmp";
		try
			{
			using (var stream = new System.IO.FileStream (temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
				{
				stream.Write (contents, 0, contents.Length);
				stream.Flush (true);
				}

			if (System.IO.File.Exists (path))
				{
				System.IO.File.Replace (temporary, path, null);
				}
			else
				{
				System.IO.File.Move (temporary, path);
				}
			}
		finally
			{
			if (System.IO.File.Exists (temporary))
				{
				System.IO.File.Delete (temporary);
				}
			}
		}

	/// <summary>
	/// Adapts a <see cref="Crestron.SimplSharp.CrestronIO.FileStream"/> to the BCL <see cref="Stream"/>
	/// type expected by <see cref="ICredentialFileStore"/>. On the real Crestron SDK, that type does
	/// not derive from <see cref="System.IO.Stream"/>; referencing it through <c>FileStream</c> rather
	/// than a shared base keeps this code compiling identically across alternate implementations of
	/// the SimplSharp APIs that may or may not define a standalone
	/// <c>Crestron.SimplSharp.CrestronIO.Stream</c> type.
	/// </summary>
	private sealed class CrestronStreamAdapter (Crestron.SimplSharp.CrestronIO.FileStream inner) : Stream
		{
		public override bool CanRead => inner.CanRead;

		public override bool CanSeek => inner.CanSeek;

		public override bool CanWrite => inner.CanWrite;

		public override long Length => inner.Length;

		public override long Position
			{
			get => inner.Position;
			set => inner.Position = value;
			}

		public override void Flush () => inner.Flush ();

		public override int Read (byte[] buffer, int offset, int count) => inner.Read (buffer, offset, count);

		public override long Seek (long offset, SeekOrigin origin) => inner.Seek (offset, (Crestron.SimplSharp.CrestronIO.SeekOrigin)(int)origin);

		public override void SetLength (long value) => inner.SetLength (value);

		public override void Write (byte[] buffer, int offset, int count) => inner.Write (buffer, offset, count);

		protected override void Dispose (bool disposing)
			{
			if (disposing)
				{
				inner.Dispose ();
				}

			base.Dispose (disposing);
			}
		}
	}