// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause; see LICENSE.
#if !NATIVE_VIDEO_SIMULATION && !NATIVE_VIDEO_PAIR_VERIFY
using System;
using System.Collections.Generic;

using Crestron.DeviceDrivers.EntityModel.Data;
using Crestron.DeviceDrivers.EntityModel.Data.DeviceConfiguration;
using Crestron.DeviceDrivers.SDK.EntityModel;

namespace AppleTV.CrestronDriver.Extension;

// The SDK stores the name and availability preference. The PIN exists only in the wizard's next-step response.
internal sealed class AppleTvNativeConfigurationController : DelegateDataDrivenConfigurationController, IDriverConfigurationController
	{
	private const string NAME_STEP = "AppleTvConfiguration";
	private const string PAIRING_STEP = "AppleTvPairing";
	private const string NAME_ITEM = "AppleTvName";
	private const string PIN_ITEM = "PairingPin";
	private readonly object _wizardLock = new ();
	private readonly AppleTvNativePairing _pairing;
	private string _pendingName;
	private Dictionary<string, string> _pendingSettings;


	internal AppleTvNativeConfigurationController (DataDrivenConfigurationControllerArgs args,
		ApplyConfigurationItemValuesFunc apply, AppleTvNativePairing pairing)
		: base (args, apply, null, null)
		{
		_pairing = pairing;
		}

	ApplyConfigurationResult IDriverConfigurationController.ApplyConfiguration (IDictionary<string, string> values)
		{
		lock (_wizardLock)
			{
			return base.ApplyConfiguration (values);
			}
		}

	internal void ApplyAdvertisedName (string name, Func<bool> isCurrentConnection)
		{
		lock (_wizardLock)
			{
			if (_pendingName is null && isCurrentConnection ())
				{
				base.ApplyConfiguration (new Dictionary<string, string> { { NAME_ITEM, name } });
				}
			}
		}

	ConfigurationStep IDriverConfigurationController.GetFirstConfigurationStep ()
		{
		lock (_wizardLock)
			{
			_pendingSettings = null;
			_pendingName = null;
			_pairing.Cancel ();
			return base.GetFirstConfigurationStep ();
			}
		}

	ApplyConfigurationStepResult IDriverConfigurationController.ApplyConfigurationStep (string stepId, IDictionary<string, string> values)
		{
		if (stepId == PAIRING_STEP)
			{
			string name;
			AppleTvNativePairing.Attempt attempt;
			lock (_wizardLock)
				{
				name = _pendingName;
				attempt = _pairing.Current;
				}

			if (name == null || attempt == null)
				{
				return Restart ();
				}

			values.TryGetValue (PIN_ITEM, out string code);
			ConfigurationItemErrors errors = attempt.Apply (name, code, out _);
			lock (_wizardLock)
				{
				if (!ReferenceEquals (_pairing.Current, attempt) || attempt.Closed || _pendingName != name)
					{
					return Restart ();
					}

				if (errors is not null)
					{
					return PairingPrompt (errors);
					}

				var confirmed = new Dictionary<string, string> { { NAME_ITEM, _pendingName } };
				if (_pendingSettings != null)
					{
					foreach (var pair in _pendingSettings)
						{
						confirmed[pair.Key] = pair.Value;
						}
					}

				_pendingSettings = null;
				_pendingName = null;
				return base.ApplyConfigurationStep (NAME_STEP, confirmed);
				}

			}

		lock (_wizardLock)
			{
			if (stepId == NAME_STEP)
				{
				_pendingSettings = null;
				_pendingName = null;
				_pairing.Cancel ();
				if (values.TryGetValue (NAME_ITEM, out string name) && !string.IsNullOrWhiteSpace (name)
					&& !AppleTvNativeLink.HasCompletePairing (AppleTvNativeLink.ReadPairing (name)))
					{
					_pendingSettings = new Dictionary<string, string> (values);
					_pendingSettings.Remove (PIN_ITEM);
					_pendingSettings.Remove (NAME_ITEM);
					_pendingName = name.Trim ();
					return PairingPrompt ();
					}
				}

			return base.ApplyConfigurationStep (stepId, values);
			}
		}

	private ApplyConfigurationStepResult Restart () => ApplyConfigurationStepResult.Create (base.GetFirstConfigurationStep (), null, null,
"Enter the Apple TV name to restart pairing.");

	private static ApplyConfigurationStepResult PairingPrompt (ConfigurationItemErrors errors = null)
		{
		var item = new ConfigurationItem
			{
			Id = PIN_ITEM,
			Title = new DriverEntityLocalizedString ("Apple TV Pairing Code", null),
			Description = new DriverEntityLocalizedString ("Submit this field blank to request a fresh code on the Apple TV. Enter the four-digit code and submit again.", null),
			Availability = ConfigurationItemAvailability.FirstTimeConfiguration,
			ValueType = ConfigurationItemValueType.String,
			Value = new ConfigurationItemValue ()
			};
		return ApplyConfigurationStepResult.Create (new ConfigurationStep (PAIRING_STEP, new[] { item }),
			null, errors?.ConfigurationErrorsByItemId, errors?.ErrorMessage);
		}
	}
#endif