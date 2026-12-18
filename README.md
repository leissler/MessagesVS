# Messages for Visual Script

Observer-style messages for Visual Script. An Event announces that something
happened, with data attached, and any number of other Events react to it. The
sender does not know who listens.

Version 1.0.0. Requires Unity 6000.6.4 and Visual Script 1.0.4 or newer.
Developed and tested with Unity 6000.6.4f1 and Visual Script 1.0.7 on macOS.

## Install

Messages needs Visual Script by Catsoft Works in the project. There are three
ways to get it, all with the same files:

- **From the Asset Store.** Messages is the folder
  `Assets/Plugins/bionic/MessagesVS`. It needs nothing of ActionFlow 3: the
  folder alone is the whole product.
- **With ActionFlow 3.** Importing ActionFlow 3 installs the same folder.
  Broadcast Message, On Receive Message and Wait for Message are nodes in its
  graphs like every other instruction and trigger.
- **From GitHub.** In **Window > Package Manager**, click **+**, choose
  **Install package from git URL** and enter
  `https://github.com/leissler/MessagesVS.git#1.0.0`. The number after `#` is
  the version. Messages is then the package `com.bionic-productions.messages`
  in `Packages`. Unity needs Git on the computer for this.

The folder is the same from the Asset Store and from ActionFlow 3, so a project
never has it twice: importing it again updates the folder. Import the newer one
last, and untick the `MessagesVS` folder in Unity's import window to keep the
version you have.

The package and the folder cannot be in one project together. Remove the
package before you import the folder, or delete the folder before you add the
package. Your Messages and Events keep working, because both have the same
files.

## Try it

1. **Assets > Create > Visual Script > Message**. Name it `Damaged`.
2. In its Inspector, add a parameter: name `amount`, a Number.
3. On one game object, add an Event with any trigger and the instruction
   **Messages > Broadcast Message**. Choose `Damaged`, tick `amount` and enter
   a value.
4. On another game object, add an Event with the trigger **Messages > On
   Receive Message** and choose `Damaged`.
5. Give that Event a **Debug > Log Text** instruction. For its text choose
   **Parameters > Message Parameter**, then the parameter `amount`.
6. Open **Window > Visual Script > Messages**. The Overview lists `Damaged`
   with one node that broadcasts it and one that receives it.
7. Enter Play Mode and switch to the Monitor to see each broadcast.

## What is in it

| Piece | Where | What it does |
| --- | --- | --- |
| Message | Asset | Defines one message and its parameters: name, type and default value. |
| Broadcast Message | Instruction | Sends a Message. One row for each parameter; a row that is not ticked sends the default. |
| On Receive Message | Trigger | Starts its Event when the Message is broadcast. |
| Wait for Message | Instruction | Holds its Event until the Message is broadcast, then runs the instructions inside it. |
| Message Parameter | Value source, one per type | Reads a value of the Message that started the Event or ended the wait. |
| Messages | Window | Overview: where each Message is broadcast and received, without Play Mode. Monitor: every broadcast in Play Mode, with sender, values and what each receiver did. |

## How it behaves

- **Sender and Target.** The Sender is the Source of the broadcasting Event
  unless you choose another object. A receiver gets it as its Target and stays
  its own Source.
- **From.** A trigger with From set only starts for broadcasts from that
  object. From is read again on every broadcast, so it may be a variable. If it
  yields no object, the trigger does not start. "Anyone" and "None" mean no
  filter.
- **A running Event.** **If Running** on the trigger says what happens to a
  broadcast that arrives while its Event runs:

  | If Running | Result |
  | --- | --- |
  | Ignore | The broadcast is not taken, as with every other trigger. This is the default. |
  | Queue | The trigger keeps up to 32 broadcasts and starts the Event again for each when it finishes. |
  | Restart | The Event is stopped and starts again for the new broadcast, as soon as the instruction it is at lets go. Of several that arrive before that, the newest is taken. |

  What is kept is discarded when the trigger is disabled.
- **Order.** Receivers are offered a broadcast in the order they began to
  listen. Each receiver runs up to its first waiting instruction before the
  next one starts. The sender never waits for receivers.
- **Values.** They are read once per broadcast and each receiver has its own
  copy for its whole run, also after waiting.
- **No memory.** A broadcast that nobody listens for is gone, and a trigger
  enabled later, or a wait that begins later, does not receive it.

## Wait for Message

Put it where an Event should pause until something else has happened: open the
door, wait for `DoorOpened`, walk through.

- It listens from the moment it runs until the first broadcast that fits, and
  for no other. Its **From** works like the trigger's, but is read once, when
  the wait begins.
- The instructions inside it start in the frame after the broadcast. In them,
  Target is the sender and Message Parameter reads the values that were sent.
  Everything else of the run is still there, such as the values of the Message
  that started the Event.
- With a **Timeout**, the wait ends after that many seconds. The instructions
  inside are skipped and the instruction fails, so an **Else** placed after it
  runs.
- Stopping or disabling the Event ends the wait.

## Protection against loops

A receiver may broadcast, also the Message it is handling. Two things keep a
mistake from freezing the game, and each logs one warning that names the
Message or Event:

- An Event whose own broadcasts start it again and again, through Queue or
  Restart, is stopped after 100 starts in one frame. What it still kept is
  discarded.
- Receivers that answer each other in a circle are stopped when 32 broadcasts
  are under way inside each other. The next one is not delivered, and the
  Monitor marks it.

Waiting a frame before answering avoids both.

## The Overview

The Overview lists every Message of the project with the number of nodes that
broadcast it and that receive it. Select a Message to see the nodes; a click on
one selects its object, or points at its file if the scene is not open.

The Hint column points out a Message that is not used, that is broadcast but
never received, or that is received but never broadcast. **Hints only** shows
just those.

What it reads:

- Open scenes as they are in memory, saved or not.
- Prefabs and assets such as Functions in the `Assets` folder.
- Scenes that are not open, from their files. This needs the project's assets
  saved as text, which is Unity's default.

What it does not see:

- Scripts that broadcast or subscribe. A hint is therefore a hint, not an
  error.
- A change made only on a prefab instance, while its scene is not open.
- Files in `Packages`.

It reads a few milliseconds at a time and only the files that use a Message. It
keeps nothing on disk.

## Telling one object to do something

A Message goes to everyone who listens. To address one object, use what Visual
Script already has: **Run Event** for one Event, or a **Function**.

If the reaction has to stay a Message, put the addressee into it: a Game Object
parameter such as `door`, and a condition at the start of each receiver that
compares it with Self.

## Changing a Message that is in use

Parameters are referred to by a hidden id, not by name.

| Change | Result |
| --- | --- |
| Rename or reorder a parameter | Nothing breaks. |
| Add a parameter | Senders send its default until a value is ticked. |
| Remove a parameter, or change its type | Senders send the default. The Broadcast instruction shows a warning with a Remove button for the value that no longer fits. A Message Parameter that pointed at it shows "(missing parameter)" and returns the empty value. |

## Scripts

```csharp
// Send. Parameters that are not named use their default.
message.Broadcast(gameObject);
message.Broadcast(gameObject, ("amount", 12), ("critical", true));

// Listen. The values are valid only while the callback runs.
Guid id = message.Subscribe(received =>
{
    GameObject sender = received.Sender;
    double amount = received.Get<double>("amount");
});

message.Unsubscribe(id);
```

A script listener hears every broadcast, without From and without If Running.
An unknown parameter name or a value of the wrong type logs an error and the
default is sent. `Broadcast` returns how many triggers and waits took the
Message.

## Coming from 0.2.0

Versions 0.1.0 and 0.2.0 were test versions, installed as a package named
`community.visualscript-messages`. Version 1.0.0 is a folder in `Assets` or
the package `com.bionic-productions.messages`, and its assemblies and
namespaces have new names:

| 0.2.0 | 1.0.0 |
| --- | --- |
| `VisualScript.Runtime.Messages` | `MessagesVS.Runtime` |
| `VisualScript.Editor.Messages` | `MessagesVS.Editor` |

Remove the old package before importing this one. Scenes, prefabs and assets
saved with 0.2.0 name the old assembly and namespace, so their Messages nodes
show as missing. With the project's assets saved as text, replace
`VisualScript.Runtime.Messages` with `MessagesVS.Runtime` in those files, with
the editor closed. Message assets keep their file ids and are found again.
Scripts need the new namespace in their `using` lines.

## Tests

`Tests/Editor` has 18 Edit Mode tests and `Tests/Runtime` has 27 Play Mode
tests, in the assemblies `MessagesVS.Editor.Tests` and
`MessagesVS.Runtime.Tests`. The Asset Store package leaves the `Tests` folder
out. The package from GitHub has it, but Unity compiles the tests only when the
project's `Packages/manifest.json` lists `com.bionic-productions.messages` under
`testables`.

The Edit Mode tests leave the editor as they found it. `MessageTestRunFixture`
puts back the window places Unity notes in the editor's preferences, and a
Messages window you have open does not list the tests' broadcasts; it keeps
what it listed. Two tests save assets, in a folder `Assets/MessagesTests-…` of
their own that they delete again; one of them saves a copy of the open scene
there. The Play Mode tests enter Play Mode, so an open Messages window starts a
new list then, as it does whenever Play Mode starts.

## Not included

- Sending a Message to one chosen object. See "Telling one object to do
  something".
- Waiting for receivers to finish.
- Remembering a Message for those who listen later.
- Limiting a Message to one scene, and sending over the network.
- A sample scene.

## Not tested

- A player build. Messages was only run in the editor.
- Windows.
- The Overview in a large project, and with scenes saved as binary.
- Selecting several Events at once: the value rows then ask for a single
  selection.
- The **New** button next to an empty Message field, which opens a save dialog.
