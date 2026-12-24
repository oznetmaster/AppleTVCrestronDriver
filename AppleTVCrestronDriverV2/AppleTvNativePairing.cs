// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause; see LICENSE.
#if !NATIVE_VIDEO_SIMULATION && !NATIVE_VIDEO_PAIR_VERIFY
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

using AppleTvControlLibrary.Discovery.Companion;

using Crestron.DeviceDrivers.SDK.EntityModel;

namespace AppleTV.CrestronDriver.Extension;

public sealed partial class AppleTvExtensionDriver
	{
	private readonly AppleTvNativePairing _nativePairing = new ();
	}

internal sealed class AppleTvNativePairing : IDisposable
	{
	private const string NAME = "AppleTvName";
	private const string PIN = "PairingPin";
	// Synchronous SDK entry point. Each wizard owns an independent, cancellable attempt.
	private Attempt _current = new ();

	internal Attempt Current => Volatile.Read (ref _current);

	internal void Cancel ()
		{
		Attempt previous = Current;
		if (previous == null)
			{
			return;
			}

		var next = new Attempt ();
		if (ReferenceEquals (Interlocked.CompareExchange (ref _current, next, previous), previous))
			{
			previous.Retire ();
			}
		else
			{
			next.Dispose ();
			}
		}

	public void Dispose () => Interlocked.Exchange (ref _current, null)?.Dispose ();

	internal sealed class Attempt : IDisposable
		{
		private readonly CancellationTokenSource _stop = new ();
		private readonly CancellationToken _token;
		private int _busy;
		private int _closed;
		private int _cancelled;

		internal Attempt () => _token = _stop.Token;

		private AppleTvCompanionPairing _attempt;
		private CompanionDiscoveryResult _target;
		private AppleTvStoredDevice _unsaved;
		private Timer _expiry;

		internal bool Closed => Volatile.Read (ref _closed) != 0;

		internal ConfigurationItemErrors Apply (string name, string code, out AppleTvStoredDevice device)
			{
			device = null;
			if (Interlocked.CompareExchange (ref _busy, 1, 0) != 0)
				{
				return Error (PIN, "A pairing request is already in progress.");
				}

			try
				{
				if (Closed)
					{
					return Error (NAME, "The driver was reloaded. Reopen its configuration.");
					}

				var existing = AppleTvNativeLink.ReadPairing (name);
				if (AppleTvNativeLink.HasCompletePairing (existing))
					{
					device = existing;
					return null;
					}

				if (_unsaved is not null)
					{
					if (!string.Equals (_unsaved.Name, name, StringComparison.OrdinalIgnoreCase))
						{
						return Error (NAME, "Submit the name used for the last pairing to finish saving it.");
						}

					return Save (out device);
					}

				if (_target is not null && !string.Equals (_target.Name, name, StringComparison.OrdinalIgnoreCase))
					{
					CloseAttempt ();
					}

				if (string.IsNullOrWhiteSpace (code))
					{
					CloseAttempt ();
					return Begin (name);
					}

				if (_attempt is null)
					{
					return Error (PIN, "Clear the code and submit again to start a new pairing.");
					}

				code = code.Trim ();
				if (code.Length != 4 || code.Any (digit => digit is < '0' or > '9'))
					{
					return Error (PIN, "Enter the four digits displayed on the Apple TV.");
					}

				using var deadline = CancellationTokenSource.CreateLinkedTokenSource (_token);
				deadline.CancelAfter (TimeSpan.FromSeconds (12));
				try
					{
					int pin = int.Parse (code, CultureInfo.InvariantCulture);
					_unsaved = _attempt.CompleteAsync (pin, _target.Name, _target.Address.ToString (), _target.Port, deadline.Token)
						.GetAwaiter ().GetResult ();
					_unsaved.UniqueId = string.IsNullOrWhiteSpace (_target.UniqueId)
						? GetPairedIdentifier (_unsaved.AtvId)
						: _target.UniqueId;
					}
				catch (Exception)
					{
					return Error (PIN, "The Apple TV did not accept the pairing. Clear the code and submit to request a fresh one.");
					}
				finally
					{
					CloseAttempt ();
					}

				return Save (out device);
				}
			finally
				{
				Release ();
				}
			}

		private ConfigurationItemErrors Begin (string name)
			{
			using var deadline = CancellationTokenSource.CreateLinkedTokenSource (_token);
			deadline.CancelAfter (TimeSpan.FromSeconds (10));
			try
				{
				CompanionDiscoveryResult[] matches = FindTargetsAsync (name, deadline.Token).GetAwaiter ().GetResult ();
				if (matches.Length == 0)
					{
					return Error (NAME, "No Apple TV with that name answered on the local network.");
					}

				if (matches.Length != 1)
					{
					return Error (NAME, "More than one Apple TV uses that name. Give the intended Apple TV a unique name.");
					}

				var target = matches[0];
				var attempt = AppleTvCompanionPairing.BeginAsync (target.Address.ToString (), target.Port, deadline.Token)
					.GetAwaiter ().GetResult ();
				_target = target;
				_attempt = attempt;
				_expiry = new Timer (_ => Expire (attempt), null, TimeSpan.FromMinutes (2), Timeout.InfiniteTimeSpan);
				return Error (PIN, "Enter the four-digit code now displayed on the Apple TV.");
				}
			catch (Exception)
				{
				CloseAttempt ();
				return Error (NAME, "The Apple TV pairing prompt did not start. Confirm the Apple TV is awake and submit again.");
				}
			}

		private static async Task<CompanionDiscoveryResult[]> FindTargetsAsync (string name, CancellationToken token)
			{
			var devices = await new AppleTvMulticastDiscoveryAdapter ().ScanAsync (TimeSpan.FromSeconds (5), token).ConfigureAwait (false);
			return devices.Where (device => string.Equals (device.Name, name, StringComparison.OrdinalIgnoreCase)
				&& device.Address is not null && device.Port is > 0 and <= 65535)
				.GroupBy (device => string.IsNullOrWhiteSpace (device.UniqueId)
					? $"endpoint:{device.Address}/{device.Port}"
					: "identity:" + device.UniqueId, StringComparer.OrdinalIgnoreCase)
				.Select (group => group.First ())
				.ToArray ();
			}

		private static string GetPairedIdentifier (byte[] accessoryId)
			{
			using var sha256 = SHA256.Create ();
			return AppleTvNativeLink.PAIRED_ID_PREFIX + BitConverter.ToString (sha256.ComputeHash (accessoryId)).Replace ("-", "");
			}

		private ConfigurationItemErrors Save (out AppleTvStoredDevice device)
			{
			device = null;
			try
				{
				if (Closed)
					{
					return Error (NAME, "Pairing was cancelled.");
					}

				_token.ThrowIfCancellationRequested ();
				AppleTvStoredDevice.Save (_unsaved, AppleTvNativeLink.NATIVE_CREDENTIAL_SCOPE);
				device = _unsaved;
				_unsaved = null;
				return null;
				}
			catch (Exception)
				{
				return Error (NAME, "The Apple TV accepted pairing, but its credentials could not be saved. Submit again to retry saving.");
				}
			}

		private void Expire (AppleTvCompanionPairing expired)
			{
			if (Interlocked.CompareExchange (ref _busy, 1, 0) != 0)
				{
				return;
				}

			try
				{
				if (ReferenceEquals (_attempt, expired))
					{
					CloseAttempt ();
					}
				}
			finally
				{
				Release ();
				}
			}

		private void CloseAttempt ()
			{
			_expiry?.Dispose ();
			_expiry = null;
			_attempt?.Dispose ();
			_attempt = null;
			_target = null;
			}

		private void Release ()
			{
			Volatile.Write (ref _busy, 0);
			if (Volatile.Read (ref _cancelled) != 0)
				{
				CleanUp ();
				}
			}

		private void CleanUp ()
			{
			if (Interlocked.CompareExchange (ref _busy, 1, 0) != 0)
				{
				return;
				}

			CloseAttempt ();
			_unsaved = null;
			_stop.Dispose ();
			}

		internal void Retire ()
			{
			if (Interlocked.Exchange (ref _closed, 1) == 0)
				{
				_ = Task.Run (CancelAndCleanUp);
				}
			}

		public void Dispose ()
			{
			if (Interlocked.Exchange (ref _closed, 1) == 0)
				{
				CancelAndCleanUp ();
				}
			}

		private void CancelAndCleanUp ()
			{
			try
				{
				_stop.Cancel ();
				}
			finally
				{
				Volatile.Write (ref _cancelled, 1);
				CleanUp ();
				}
			}
		}

	private static ConfigurationItemErrors Error (string field, string message) =>
			new (new Dictionary<string, string> { { field, message } }, message);
	}
#endif