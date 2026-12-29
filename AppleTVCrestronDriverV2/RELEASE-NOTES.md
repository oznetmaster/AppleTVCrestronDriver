# Apple TV V2 0.3.0-beta.1

Apple TV V2 0.3.0-beta.1 contains Crestron driver build `0.0.001.0050`. Requires Crestron Home with Crestron Drivers SDK 30 support (4.013.0179 Early Access or later).

- Adds the optional Touchpanel Direct app grid, off by default. Enable it for each participating player and configure its Home media source ID. Normal Home controls continue to work with the grid disabled.
- Enhances MRP playback position handling around pause transitions, while accepting fresh elapsed position and explicit backward seeks.
- Adds bounded Apple TV command history and MRP timing feedback for diagnosing command delivery and Now Playing state.
- Uses released Companion, Discovery and bundled HAP 2.2.9 binaries and the reviewed source-built MRP commit [eba7818](https://github.com/oznetmaster/AppleTVControlLibrary/tree/eba7818c63591e5ed01e04c9fba07d0dcd0cd008). The shared media helpers are pinned to [519d700](https://github.com/oznetmaster/CrestronHomeMediaCommon/tree/519d70073225cb004820168b0fee8cf4f8ca5ab5).

The earlier development build 0.0.001.0047 was tested in the lab. The new public build is rebuilt from those reviewed sources and checked offline. See the [installation and migration guide](HELP.md).

Release validation: 130 Apple V2 media cases; 92 MRP cases on each of .NET Framework 4.7.2 and .NET 10; shared app-grid loopback cases on both frameworks; 24 public packaging guard cases. The embedded notices match the exact compiled merger inputs.
