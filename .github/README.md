<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="images/logo-on-dark.svg">
    <img src="images/logo-on-light.svg" alt="Messages" width="400">
  </picture>
</p>

<p align="center">
  <b>Observer-style messages for Visual Script, the core of Game Creator 3.</b><br>
  One Event broadcasts a Message. Any number of other Events react to it.
</p>

<p align="center">
  <a href="#install">Install</a> ·
  <a href="#try-it">Try it</a> ·
  <a href="https://messages.bionic-productions.com/">Manual</a> ·
  <a href="https://discord.gg/kv2ru6esxe">Discord</a>
</p>

<p align="center">
  <img src="images/hero.webp" alt="The Spikes broadcast the Message Damaged. The Events of the Player, the Health Bar and the Camera receive it." width="780">
</p>

An Event announces that something happened, such as a hit or an opened door, with
values attached. Every Event that listens for that Message reacts in its own way.
The sender does not know who listens, so your objects stay independent of each
other.

Messages is free and adds these to Visual Script by Catsoft Works:

- **Message** assets. Each one defines a message and its parameters.
- **Broadcast Message**, an instruction that sends a Message.
- **On Receive Message**, a trigger that starts its Event when the Message arrives.
- **Wait for Message**, an instruction that holds its Event until the Message arrives.
- **Message Parameter**, which reads a value of the Message in any field.
- The **Messages** window. The Overview shows where each Message is broadcast and
  received, without Play Mode. The Monitor lists every broadcast while the game runs.

<p align="center">
  <img src="images/window-overview.webp" alt="The Overview of the Messages window lists each Message with the number of nodes that broadcast and receive it, and hints for Messages that are not used." width="780">
</p>

## Requirements

| Requirement | Version |
| --- | --- |
| Unity | 6000.6.4 or newer |
| [Visual Script](https://docs.visualscript.dev) by Catsoft Works | 1.0.4 or newer |

## Install

### From GitHub

1. Install Visual Script into your project and wait until Unity has compiled it.
2. Open **Window > Package Manager**, click **+** and choose **Install package
   from git URL**.
3. Enter this URL and click **Install**:

   ```text
   https://github.com/leissler/MessagesVS.git#1.0.0
   ```

The number after `#` is the version. Unity needs [Git](https://git-scm.com) on
your computer to download the package. Messages is then the package
`com.bionic-productions.messages` in your project's `Packages`.

To update, install it again with the newer version number after `#`. The
[changelog](/CHANGELOG.md) lists every version.

### From the Unity Asset Store

Coming soon, free as well. That version installs into the folder
`Assets/Plugins/bionic/MessagesVS`.

### With ActionFlow 3

[ActionFlow 3](https://actionflow3.bionic-productions.com/) comes with Messages,
so there is nothing else to install.

### One copy per project

The Asset Store version and ActionFlow 3 put Messages into the folder
`Assets/Plugins/bionic/MessagesVS`. The GitHub version is a package. A project
has one of them, never both:

- Before you import Messages or ActionFlow 3 from the Asset Store, remove the
  package in the Package Manager.
- Before you add the package, delete the folder.

All copies have the same files, so your Messages and Events keep working when you
switch.

## Try it

1. Choose **Assets > Create > Visual Script > Message** and name it `Damaged`.
2. In its Inspector, add a parameter: name `amount`, a Number.
3. On one game object, add an Event with any trigger and the instruction
   **Messages > Broadcast Message**. Choose `Damaged`, tick `amount` and enter a
   value.
4. On another game object, add an Event with the trigger **Messages > On Receive
   Message** and choose `Damaged`.
5. Give that Event a **Debug > Log Text** instruction. For its text choose
   **Parameters > Message Parameter**, then the parameter `amount`.
6. Open **Window > Visual Script > Messages**. The Overview lists `Damaged` with
   one node that broadcasts it and one that receives it.
7. Enter Play Mode and switch to the Monitor to see each broadcast.

## Scripts

```csharp
// Send. Parameters that are not named use their default.
message.Broadcast(gameObject, ("amount", 12));

// Listen. The values are valid only while the callback runs.
Guid id = message.Subscribe(received =>
{
    double amount = received.Get<double>("amount");
});

message.Unsubscribe(id);
```

## Documentation

- The [manual](https://messages.bionic-productions.com/), online.
- [README.md](/README.md) in the package: the whole manual in one file, with the
  exact order of delivery and what has not been tested.
- [CHANGELOG.md](/CHANGELOG.md): what changed in each version.

Questions and bug reports are welcome on [Discord](https://discord.gg/kv2ru6esxe).

## License

Messages is available under the [MIT License](/LICENSE.md). Visual Script is a
product of Catsoft Works and has its own license.

Made by [bionic productions](https://bionic-productions.com).
