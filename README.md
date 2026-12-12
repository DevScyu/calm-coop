<a id="readme-top"></a>

[![Contributors][contributors-shield]][contributors-url]
[![Forks][forks-shield]][forks-url]
[![Stargazers][stars-shield]][stars-url]
[![Issues][issues-shield]][issues-url]
[![GPL-3.0 License][license-shield]][license-url]



<br />
<div align="center">
  <a href="https://github.com/DevScyu/calm-coop">
    <img src="assets/logo/calm-coop-lockup.svg" alt="calm-coop logo" width="420">
  </a>

  <h3 align="center">SRMP calm-coop</h3>

  <p align="center">
    A fork of SRMP, the Slime Rancher 1 multiplayer mod, picking up from version 1525.
    <br />
    <a href="https://github.com/DevScyu/calm-coop/releases/latest"><strong>Download the latest build »</strong></a>
    <br />
    <br />
    <a href="https://github.com/DevScyu/calm-coop/wiki">Wiki</a>
    &middot;
    <a href="https://github.com/DevScyu/calm-coop/issues/new?labels=bug">Report Bug</a>
    &middot;
    <a href="https://github.com/DevScyu/calm-coop/issues/new?labels=enhancement">Request Feature</a>
  </p>
</div>



<details>
  <summary>Table of Contents</summary>
  <ol>
    <li>
      <a href="#about-the-project">About the project</a>
      <ul>
        <li><a href="#changes-from-srmp-1525">Changes from SRMP 1525</a></li>
        <li><a href="#built-with">Built with</a></li>
      </ul>
    </li>
    <li>
      <a href="#getting-started">Getting started</a>
      <ul>
        <li><a href="#prerequisites">Prerequisites</a></li>
        <li><a href="#installation">Installation</a></li>
      </ul>
    </li>
    <li><a href="#usage">Usage</a></li>
    <li><a href="#building-from-source">Building from source</a></li>
    <li><a href="#roadmap">Roadmap</a></li>
    <li><a href="#contributing">Contributing</a></li>
    <li><a href="#license">License</a></li>
    <li><a href="#contact">Contact</a></li>
    <li><a href="#acknowledgments">Acknowledgments</a></li>
  </ol>
</details>



## About the project

![Hosting from the Multiplayer screen in the pause menu](screenshots/multiplayer-hosting.jpg)

[SRMP](https://github.com/SatyPardus/SlimeRancherMods) by Saty adds online multiplayer to Slime Rancher 1. Upstream SRMP has had no release since v1584 in September 2025.

calm-coop is a fork that carries SRMP on from version 1525. The first releases fix the bugs that hurt long co-op games most, and new features will follow. Each fix was reproduced first, then retested with two game instances playing against each other, some runs with 150 ms of simulated lag and 3% packet loss.

### Changes from SRMP 1525

* When the guest quits, the host's world stays intact. Before, the host deleted every slime and object.
* Slimes make plorts when the other player feeds them. Before, the food was eaten and nothing came out.
* Drones no longer get stuck or freeze in mid-air. Only the drone's owner runs it, and a watchdog restarts a drone that stalls.
* Personal and plot upgrades are re-sent every one to two minutes, so an upgrade lost to a dropped packet arrives later.
* Gordos eat food that nobody owns.
* The host's save is backed up when hosting starts and every 10 minutes, to `SRMP\Backups\<save name>\`. The last 30 copies are kept.
* The guest's throwaway copy of the host's world is never saved, so the guest's Continue button still opens their own game.
* Multiplayer has its own screen in the main and pause menus, built from the game's own UI and usable with a controller. Joined games are remembered under **Recent games**.
* There's no port to type. The host uses UDP 16500, or the next free port up to 16509, and asks the router to open it through UPnP. Guests join with an IP address alone.

The build number is **15251**. SRMP lets players connect only when their build numbers match, so unpatched 1525 players can't join a calm-coop game by mistake.

<p align="right">(<a href="#readme-top">back to top</a>)</p>



### Built with

* [![C#][CSharp-shield]][CSharp-url]
* [![.NET Framework][DotNet-shield]][DotNet-url]
* [Harmony](https://github.com/pardeike/Harmony) for runtime patching
* [Lidgren.Network](https://github.com/lidgren/lidgren-network-gen3) for UDP networking

<p align="right">(<a href="#readme-top">back to top</a>)</p>



## Getting started

### Prerequisites

* Slime Rancher 1 on Windows (tested on Steam)
* Both players on the same build. It shows as "SRMP v" and a number at the bottom of the main menu's Multiplayer screen (in build 15251, at the top of the grey SRMP window).

This is the **Standalone** build. Don't install it alongside SRML; it hasn't been tested as an SRML mod.

### Installation

1. Download `SRMP-coop-15251.zip` from the [latest release](https://github.com/DevScyu/calm-coop/releases/latest).
2. Close Slime Rancher.
3. In Steam, right-click Slime Rancher, then choose **Manage > Browse local files**. The folder that opens contains `SlimeRancher.exe`.
4. Copy the `Mods` and `SlimeRancher_Data` folders from the zip into that folder, and replace files when Windows asks.
5. Start the game. The main menu has a **Multiplayer** button under **Load**. You get a name like "Rancher1234"; to pick your own, open **Multiplayer > Change name**. (Build 15251 shows a small grey SRMP window instead, with **Change Username**.)

To uninstall, delete the `Mods` folder. Then, in Steam, open **Properties > Installed Files** and click **Verify integrity of game files** to restore the original game files.

<p align="right">(<a href="#readme-top">back to top</a>)</p>



## Usage

**Host** (it's your world):

1. On the main menu, open **Multiplayer > Host a game** and pick a save. Or, in a game you've loaded, press Esc and open **Multiplayer > Host this game**.
2. Allow Slime Rancher through the Windows firewall if asked.

**Guest:**

1. On the main menu, open **Multiplayer**.
2. Press the host's game under **Games on your network**.
3. If it isn't listed, open **Join by IP address**, enter the host's IP address and press **Join**. No port is needed.

The Multiplayer screen works with a controller, including the IP address and a keyboard for your name. The old SRMP window is hidden; F4 shows it.

Progress is saved only on the host's computer.

When the host's router allows UPnP, the mod opens a port on it, and friends outside the home network join with the host's public address (the pause menu's Multiplayer screen shows it). Otherwise, forward UDP ports 16500 to 16509 to the host, or use a virtual LAN such as Tailscale. Server codes don't work: they relied on Saty's server-code service, which is offline. The wiki page [Playing over the internet](https://github.com/DevScyu/calm-coop/wiki/Playing-over-the-internet) explains each option.

<p align="right">(<a href="#readme-top">back to top</a>)</p>



## Building from source

The project is SDK-style and targets .NET Framework 4.7.2, so it builds with the plain .NET SDK. You don't need Visual Studio.

1. Clone the repo
   ```sh
   git clone https://github.com/DevScyu/calm-coop.git
   ```
2. Point the build at your game folder if it isn't the default Steam path
   ```sh
   dotnet build SRMP/SRMP.csproj -c Release -p:GameDir="D:\Games\Slime Rancher"
   ```
3. Compile against an **unmodified** `UnityEngine.CoreModule.dll`, because the Standalone install replaces that file in the game. Copy the `Managed` folder from a clean install and pass it with `-p:PristineManaged="<that folder>"`.

The output is `SRMP.dll`; put it in the game's `Mods` folder.

### Testing with two game instances

Debug builds include a test harness (`SRMP/Debug/AutoTest.cs`) that lets one PC run a host and a guest. Command-line options:

| Option | Effect |
|---|---|
| `-srmp-user NAME` | Username for this run (not saved) |
| `-srmp-host PORT\|auto` / `-srmp-save GAME` | Load a save from the main menu and host it (`auto` picks the first free port from 16500) |
| `-srmp-join IP[:PORT]` | Join from the main menu (without a port, find the host on 16500–16509) |
| `-srmp-cmdfile PATH` | Poll a file for test commands (`spawn`, `feed`, `upgrade`, `drones`, `count`, `join`, `upnp`, `pause`, `ui`, `nav`, `submit`, `cancel`, `press`, `confirm`, `menu`, `quit` and more) |
| `-srmp-lag MS` / `-srmp-loss FRACTION` | Simulate an internet link |

Results are written to the game log with the prefix `[AUTOTEST]`.

<p align="right">(<a href="#readme-top">back to top</a>)</p>



## Roadmap

- [x] Host's world survives the guest leaving
- [x] Plorts produced when the other player feeds slimes
- [x] Drones no longer stall or freeze
- [x] Self-healing upgrade sync
- [x] Automatic host save backups
- [x] Fixed hosting port with automatic UPnP port mapping
- [x] Multiplayer screen in the game's own menus, with controller support
- [ ] Server codes, if players want them back (a replacement for the offline code service)
- [ ] Test as an SRML mod
- [ ] Bugs from the [original list](https://github.com/SatyPardus/srmp-public) that haven't been checked yet:
    - [ ] Nutcracker gives the wrong amount
    - [ ] Slimes look angry to the other player
    - [ ] Stutter when placing or removing gadgets
    - [ ] DLCs not loaded correctly after leaving and rejoining
    - [ ] Chat sometimes empty for remote players

See the [open issues](https://github.com/DevScyu/calm-coop/issues) for the full list.

<p align="right">(<a href="#readme-top">back to top</a>)</p>



## Contributing

Bug reports, fixes and new features are all welcome. A bug report helps most when it says who was hosting and what each player did, with both players' `output_log.txt` attached if you can.

1. Fork the project
2. Create a branch (`git checkout -b fix/drone-thing`)
3. Commit with [Conventional Commits](https://www.conventionalcommits.org/) (`git commit -m 'fix(drones): ...'`)
4. Push the branch (`git push origin fix/drone-thing`)
5. Open a pull request against `calm-coop`

<p align="right">(<a href="#readme-top">back to top</a>)</p>



## License

Distributed under the GNU General Public License v3.0, the same as upstream SRMP. See `LICENSE` for details.

<p align="right">(<a href="#readme-top">back to top</a>)</p>



## Contact

Project Link: [https://github.com/DevScyu/calm-coop](https://github.com/DevScyu/calm-coop)

SRMP community: [Saty's Discord](https://discord.gg/Qp8SmuQ)

<p align="right">(<a href="#readme-top">back to top</a>)</p>



## Acknowledgments

* [Saty](https://github.com/SatyPardus) for creating SRMP
* Upstream contributors: [Twirlbug](https://github.com/Twirlbug), [Zervó](https://github.com/ZervoZadachin), [AureumApes](https://github.com/aureumapes), [Arturs Ziborovs](https://github.com/DrParanoia) and everyone in the SRMP Discord
* Zervó and the other authors of the SRMP manual, which the [wiki](https://github.com/DevScyu/calm-coop/wiki) is adapted from
* [Best-README-Template](https://github.com/othneildrew/Best-README-Template)

<p align="right">(<a href="#readme-top">back to top</a>)</p>



[contributors-shield]: https://img.shields.io/github/contributors/DevScyu/calm-coop.svg?style=for-the-badge
[contributors-url]: https://github.com/DevScyu/calm-coop/graphs/contributors
[forks-shield]: https://img.shields.io/github/forks/DevScyu/calm-coop.svg?style=for-the-badge
[forks-url]: https://github.com/DevScyu/calm-coop/network/members
[stars-shield]: https://img.shields.io/github/stars/DevScyu/calm-coop.svg?style=for-the-badge
[stars-url]: https://github.com/DevScyu/calm-coop/stargazers
[issues-shield]: https://img.shields.io/github/issues/DevScyu/calm-coop.svg?style=for-the-badge
[issues-url]: https://github.com/DevScyu/calm-coop/issues
[license-shield]: https://img.shields.io/github/license/DevScyu/calm-coop.svg?style=for-the-badge
[license-url]: https://github.com/DevScyu/calm-coop/blob/calm-coop/LICENSE
[CSharp-shield]: https://img.shields.io/badge/C%23-512BD4?style=for-the-badge&logo=dotnet&logoColor=white
[CSharp-url]: https://learn.microsoft.com/dotnet/csharp/
[DotNet-shield]: https://img.shields.io/badge/.NET_Framework_4.7.2-512BD4?style=for-the-badge&logo=dotnet&logoColor=white
[DotNet-url]: https://dotnet.microsoft.com/download/dotnet-framework/net472
