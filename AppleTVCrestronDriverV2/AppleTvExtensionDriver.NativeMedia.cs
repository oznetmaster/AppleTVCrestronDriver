// Copyright (c) 2026 Neil Colvin. MIT with Commons Clause; see LICENSE.

using System;
using System.Collections.Generic;
using System.Threading;

using Crestron.DeviceDrivers.EntityModel.Data;
using Crestron.DeviceDrivers.SDK.EntityModel.Attributes;

namespace AppleTV.CrestronDriver.Extension;

public sealed partial class AppleTvExtensionDriver
	{
	private const string APPLE_TV_SOURCE = "appleTv";
	private const string HDMI_OUTPUT = "hdmiOut";
	private DevicePower? _publishedNativePower;
	private static readonly MediaContent[] _mediaContent = [MediaContent.Audio, MediaContent.StereoAudio, MediaContent.Video];
	private static readonly Dictionary<string, MediaNode> _nativeNodes = new ()
		{
		[APPLE_TV_SOURCE] = new ("Apple TV", _mediaContent),
		[HDMI_OUTPUT] = new ("HDMI Output", _mediaContent),
		};
	private static readonly Dictionary<string, MediaConnector> _nativeConnectors = new ()
		{
		["hdmiOutConnector"] = new ("HDMI Output", HDMI_OUTPUT, _mediaContent, ConnectorType.Hdmi),
		};
	private static readonly Dictionary<string, AvailableRoute> _nativeAvailableRoutes = new ()
		{
		[HDMI_OUTPUT] = new ([APPLE_TV_SOURCE], [APPLE_TV_SOURCE], true),
		};
	private static readonly Dictionary<string, ActiveRoute> _nativeActiveRoutes = new ()
		{
		[HDMI_OUTPUT] = new (APPLE_TV_SOURCE, APPLE_TV_SOURCE),
		};

	[EntityProperty (Id = "mediaDevice:nodes")]
	public IDictionary<string, MediaNode> NativeNodes => _nativeNodes;

	[EntityProperty (Id = "mediaDevice:connectors")]
	public IDictionary<string, MediaConnector> NativeConnectors => _nativeConnectors;

	[EntityProperty (Id = "mediaDevice:availableRoutes")]
	public IDictionary<string, AvailableRoute> NativeAvailableRoutes => _nativeAvailableRoutes;

	[EntityProperty (Id = "mediaDevice:activeRoutes")]
	public IDictionary<string, ActiveRoute> NativeActiveRoutes => _nativeActiveRoutes;

	[EntityProperty (Id = "deviceInformation:uxCategory")]
	public string NativeDeviceCategory => "Video Server";

	[EntityProperty (Id = "devicePower:state")]
	public DevicePower? NativePower => !OnlineIndicatorIsOnline || PowerStatusLabel == "Unknown"
		? null : PowerIsOn ? DevicePower.On : DevicePower.Off;

	private void PublishNativePower ()
		{
		lock (_stateLock)
			{
			DevicePower? state = NativePower;
			if (state == _publishedNativePower)
				{
				return;
				}

			_publishedNativePower = state;
			FeedbackChanged (() => NotifyPropertyChanged ("devicePower:state", CreateValueForObject (state)));
			}
		}

	[EntityCommand (Id = "mediaDevice:route")]
	public void RouteNative ([EntityParameter] IDictionary<string, ActiveRoute> routes)
		{
		if (!ValidateVideoRoute (routes))
			{
			return;
			}
#if !NATIVE_VIDEO_SIMULATION && !NATIVE_VIDEO_PAIR_VERIFY
		Interlocked.Increment (ref _videoSelections);
		AppleTvControlLink link;
		lock (_stateLock)
			{
			link = _disposed || !ControlAvailable ? null : _bridgeClient;
			}

		if (link != null)
			{
			_ = RecoverSelectionAsync (link);
			}

		FeedbackChanged (() => NotifyPropertyChanged ("videoSelectionCount", new DriverEntityValue (VideoSelectionCount)));
#endif
		}

	private int _videoSelections;
	private int _selectionWakes;
	private int _nativePowerOnCalls;

	[EntityProperty (Id = "nativePowerOnCount")]
	public int NativePowerOnCount => Volatile.Read (ref _nativePowerOnCalls);

	[EntityProperty (Id = "videoSelectionCount")]
	public int VideoSelectionCount => Volatile.Read (ref _videoSelections);

	[EntityProperty (Id = "selectionWakeCount")]
	public int SelectionWakeCount => Volatile.Read (ref _selectionWakes);

#if !NATIVE_VIDEO_SIMULATION && !NATIVE_VIDEO_PAIR_VERIFY
	private async System.Threading.Tasks.Task RecoverSelectionAsync (AppleTvControlLink link)
		{
		try
			{
			if (!await link.WakeIfSelectedAsleepAsync ().ConfigureAwait (false))
				{
				return;
				}

			Interlocked.Increment (ref _selectionWakes);
			if (!_disposed && ReferenceEquals (_bridgeClient, link))
				{
				FeedbackChanged (() => NotifyPropertyChanged ("selectionWakeCount", new DriverEntityValue (SelectionWakeCount)));
				}
			}
		catch (Exception ex)
			{
			LogWarning ("Apple TV selection recovery failed: " + ex.GetType ().Name);
			}
		}
#endif

	internal static bool ValidateVideoRoute (IDictionary<string, ActiveRoute> routes)
		{
		// The installed Apple TV is permanently connected internally to its only HDMI output.
		if (routes is null || routes.Count != 1 || !routes.TryGetValue (HDMI_OUTPUT, out ActiveRoute route)
			|| route is null || (route.Audio is null && route.Video is null)
			|| (route.Audio is not null && route.Audio != APPLE_TV_SOURCE)
			|| (route.Video is not null && route.Video != APPLE_TV_SOURCE))
			{
			throw new ArgumentException ("The only available route is Apple TV to HDMI Output.", nameof (routes));
			}

		return route.Video == APPLE_TV_SOURCE;
		}

	[EntityCommand (Id = "devicePower:on")]
	public void NativePowerOn ()
		{
		Interlocked.Increment (ref _nativePowerOnCalls);
		SetPowerIsOn (true);
		FeedbackChanged (() => NotifyPropertyChanged ("nativePowerOnCount", new DriverEntityValue (NativePowerOnCount)));
		}

	[EntityCommand (Id = "devicePower:off")]
	public void NativePowerOff () => SetPowerIsOn (false);

	[EntityCommand (Id = "mediaPlayback:play")]
	public void NativePlay ([EntityParameter] CommandFunction action) => SendNativePlayback ("Play", action);

	[EntityCommand (Id = "mediaPlayback:pause")]
	public void NativePause ([EntityParameter] CommandFunction action) => SendNativePlayback ("Pause", action);

	[EntityCommand (Id = "mediaPlayback:playPause")]
	public void NativePlayPause ([EntityParameter] CommandFunction action) => SendNativeButton ("PlayPause", action);

	[EntityCommand (Id = "mediaPlayback:previous")]
	public void NativePrevious ([EntityParameter] CommandFunction action) => SendNativePlayback ("PreviousTrack", action);

	[EntityCommand (Id = "mediaPlayback:next")]
	public void NativeNext ([EntityParameter] CommandFunction action) => SendNativePlayback ("NextTrack", action);

	[EntityCommand (Id = "menuButton:up")]
	public void NativeUp ([EntityParameter] CommandFunction action) => SendNativeButton ("Up", action);

	[EntityCommand (Id = "menuButton:down")]
	public void NativeDown ([EntityParameter] CommandFunction action) => SendNativeButton ("Down", action);

	[EntityCommand (Id = "menuButton:left")]
	public void NativeLeft ([EntityParameter] CommandFunction action) => SendNativeButton ("Left", action);

	[EntityCommand (Id = "menuButton:right")]
	public void NativeRight ([EntityParameter] CommandFunction action) => SendNativeButton ("Right", action);

	[EntityCommand (Id = "menuButton:select")]
	public void NativeSelect ([EntityParameter] CommandFunction action) => SendNativeButton ("Select", action);

	[EntityCommand (Id = "menuButton:back")]
	public void NativeBack ([EntityParameter] CommandFunction action) => SendNativeButton ("Menu", action);

	[EntityCommand (Id = "menuButton:menu")]
	public void NativeMenu ([EntityParameter] CommandFunction action) => NativeBack (action);

	[EntityCommand (Id = "menuButton:home")]
	public void NativeHome ([EntityParameter] CommandFunction action) => SendNativeButton ("Home", action);

	private void SendNativePlayback (string command, CommandFunction action)
		{
		if (action != CommandFunction.Low)
			{
			_ = SendBridgeCommandAsync ("CMD:MEDIA:" + command, command);
			}
		}

	private void SendNativeButton (string button, CommandFunction action)
		{
		string operation = action switch
			{
				CommandFunction.Pulse => "HID",
				CommandFunction.High => "HIDDOWN",
				CommandFunction.Low => "HIDUP",
				_ => throw new ArgumentOutOfRangeException (nameof (action)),
				};
		_ = SendBridgeCommandAsync ($"CMD:{operation}:{button}", button);
		}

	[EntityDataType (Id = "mediaDevice:Node")]
	public sealed class MediaNode (string name, ICollection<MediaContent> content)
		{
		[EntityProperty]
		public string Name
			{
			get;
			} = name;

		[EntityProperty]
		public ICollection<MediaContent> ContentAttributes
			{
			get;
			} = content;
		}

	[EntityDataType (Id = "mediaDevice:Connector")]
	public sealed class MediaConnector (string name, string node, ICollection<MediaContent> content, ConnectorType type)
		{
		[EntityProperty]
		public string Name
			{
			get;
			} = name;

		[EntityProperty]
		public string Node
			{
			get;
			} = node;

		[EntityProperty]
		public string Group => "hdmiOutJack";

		[EntityProperty]
		public ICollection<MediaContent> ContentAttributes
			{
			get;
			} = content;

		[EntityProperty]
		public ConnectorType Type
			{
			get;
			} = type;
		}

	[EntityDataType (Id = "mediaDevice:AvailableRoute")]
	public sealed class AvailableRoute (ICollection<string> audioSources, ICollection<string> videoSources, bool permanentlyActive)
		{
		[EntityProperty]
		public ICollection<string> AudioSources
			{
			get;
			} = audioSources;

		[EntityProperty]
		public ICollection<string> VideoSources
			{
			get;
			} = videoSources;

		[EntityProperty]
		public bool PermanentlyActive
			{
			get;
			} = permanentlyActive;
		}

	[EntityDataType (Id = "mediaDevice:ActiveRoute")]
	public sealed class ActiveRoute (string audio, string video)
		{
		[EntityProperty]
		public string Audio
			{
			get;
			} = audio;

		[EntityProperty]
		public string Video
			{
			get;
			} = video;
		}

	[EntityDataType (Id = "mediaDevice:ContentAttribute")]
	public enum MediaContent
		{
		Audio, StereoAudio, Video
		}

	[EntityDataType (Id = "mediaDevice:ConnectorType")]
	public enum ConnectorType
		{
		Hdmi
		}

	[EntityDataType (Id = "crestron:CommandFunction")]
	public enum CommandFunction
		{
		Pulse, High, Low
		}

	[EntityDataType (Id = "devicePower:State")]
	public enum DevicePower
		{
		Off, PoweringOn, On, PoweringOff
		}
	}