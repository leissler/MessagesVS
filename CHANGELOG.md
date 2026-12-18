# Changelog

## 1.0.0 - 2026-12-15

First public version. It comes with ActionFlow 3 and works without it.

### Changed

- From the Asset Store and with ActionFlow 3, Messages is the folder
  `Assets/Plugins/bionic/MessagesVS`. From GitHub, it is the package
  `com.bionic-productions.messages`. Both have the same files. The test
  versions were the package `community.visualscript-messages`.
- The assemblies and namespaces are `MessagesVS.Runtime` and
  `MessagesVS.Editor`; they were `VisualScript.Runtime.Messages` and
  `VisualScript.Editor.Messages`. Data saved with 0.2.0 names the old ones:
  see "Coming from 0.2.0" in the README.
- The icon of a Message asset follows the folder when it is moved.
- New icon: a paper plane, drawn for Messages, on the Message asset and on
  every Messages node. Before, the nodes used Visual Script's Signal icon.
- Requires Unity 6000.6.4 or newer.

## 0.2.0 - 2026-12-09

### Added

- **Wait for Message**, an instruction that holds its Event until the Message
  is broadcast and then runs the instructions inside it. It has a From filter
  and an optional Timeout, after which it fails so that an Else can react.
- **If Running** on On Receive Message, with Ignore, Queue and the new
  Restart.
- Protection against loops: an Event that its own broadcasts keep starting is
  stopped after 100 starts in one frame, and broadcasts made inside each other
  stop at 32. Each logs one warning.
- An **Overview** in the Messages window: every Message with the nodes that
  broadcast and receive it in scenes, prefabs and assets, and hints for a
  Message that is not used, not received or not broadcast.
- Message Parameter also offers the parameters of the Messages the object
  waits for.
- `MessageHub.CountReceivers`.

### Changed

- The Queue tick box of On Receive Message became If Running. Saved triggers
  are read as before.
- The Messages window has two tabs. The list of broadcasts is its Monitor,
  which also tells when a receiver restarted or went on after waiting, and
  marks a broadcast that was not delivered.
- `MessageRecord.Receiver.Owner` is a `UnityEngine.Object`.

### Fixed

- With Queue ticked, an Event that broadcast the Message it was handling froze
  the editor.
- An exception while a receiver was offered a broadcast, such as from its
  From field, kept the receivers after it from getting it.

## 0.1.0 - 2026-11-20

First version: Message asset, Broadcast Message, On Receive Message, Message
Parameter, script API and the Messages window.
