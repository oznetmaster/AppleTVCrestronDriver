// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause; see LICENSE.
#if !NATIVE_VIDEO_SIMULATION && !NATIVE_VIDEO_PAIR_VERIFY
using System;
using System.Collections.Generic;

using Crestron.DeviceDrivers.EntityModel.Data;
using Crestron.DeviceDrivers.EntityModel.Data.DeviceConfiguration;
using Crestron.DeviceDrivers.SDK.EntityModel;

namespace AppleTV.CrestronDriver.Extension;

// The SDK-managed settings contain only the name. The PIN exists only in the wizard's next-step response.
internal sealed class AppleTvNativeConfigurationController : DelegateDataDrivenConfigurationController, IDriverConfigurationController
	{
	private const string NameStep = "AppleTvConfiguration";
	private const string PairingStep = "AppleTvPairing";
	private const string NameItem = "AppleTvName";
	private const string PinItem = "PairingPin";
	private readonly object _wizardLock = new ();
	private readonly AppleTvNativePairing _pairing;
	private string _pendingName;

	internal AppleTvNativeConfigurationController (DataDrivenConfigurationControllerArgs args,
		ApplyConfigurationItemValuesFunc apply, AppleTvNativePairing pairing)
		: base (args, apply, null, null)
		{
		_pairing = pairing;
		}

	ApplyConfigurationResult IDriverConfigurationController.ApplyConfiguration (IDictionary<string, string> values)
		{
		lock (_wizardLock)
			return base.ApplyConfiguration (values);
		}

	internal void ApplyAdvertisedName (string name, Func<bool> isCurrentConnection)
		{
		lock (_wizardLock)
			{
			if (_pendingName is null && isCurrentConnection ())
				base.ApplyConfiguration (new Dictionary<string, string> { { NameItem, name } });
			}
		}

	ConfigurationStep IDriverConfigurationController.GetFirstConfigurationStep ()
		{
		lock (_wizardLock)
			{
			_pendingName = null;
			_pairing.Cancel ();
			return base.GetFirstConfigurationStep ();
			}
		}

	ApplyConfigurationStepResult IDriverConfigurationController.ApplyConfigurationStep (string stepId, IDictionary<string, string> values)
		{
		lock (_wizardLock)
			{
			if (stepId == PairingStep)
				{
				if (_pendingName is null)
					return ApplyConfigurationStepResult.Create (base.GetFirstConfigurationStep (), null, null,
						"Enter the Apple TV name to restart pairing.");
				values.TryGetValue (PinItem, out string code);
				ConfigurationItemErrors errors = _pairing.Apply (_pendingName, code, out _);
				if (errors is not null)
					return PairingPrompt (errors);

				var confirmed = new Dictionary<string, string> { { NameItem, _pendingName } };
				_pendingName = null;
				return base.ApplyConfigurationStep (NameStep, confirmed);
				}

			if (stepId == NameStep)
				{
				_pendingName = null;
				_pairing.Cancel ();
				if (values.TryGetValue (NameItem, out string name) && !string.IsNullOrWhiteSpace (name)
					&& !AppleTvNativeLink.HasCompletePairing (AppleTvNativeLink.ReadPairing (name)))
					{
					_pendingName = name.Trim ();
					return PairingPrompt ();
					}
				}

			return base.ApplyConfigurationStep (stepId, values);
			}
		}

	private static ApplyConfigurationStepResult PairingPrompt (ConfigurationItemErrors errors = null)
		{
		var item = new ConfigurationItem
			{
			Id = PinItem,
			Title = new DriverEntityLocalizedString ("Apple TV Pairing Code", null),
			Description = new DriverEntityLocalizedString ("Submit this field blank to request a fresh code on the Apple TV. Enter the four-digit code and submit again.", null),
			Availability = ConfigurationItemAvailability.FirstTimeConfiguration,
			ValueType = ConfigurationItemValueType.String,
			Value = new ConfigurationItemValue ()
			};
		return ApplyConfigurationStepResult.Create (new ConfigurationStep (PairingStep, new[] { item }),
			null, errors?.ConfigurationErrorsByItemId, errors?.ErrorMessage);
		}
	}
#endif
