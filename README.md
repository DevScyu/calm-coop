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


## About

![The Multiplayer screen in the pause menu while hosting](screenshots/multiplayer-hosting.jpg)

[SRMP](https://github.com/SatyPardus/SlimeRancherMods) by Saty adds online multiplayer to Slime Rancher 1. Upstream SRMP has had no release since v1584 in September 2025. calm-coop carries it on from version 1525: it fixes the bugs that hurt long co-op games most, then adds features. Each fix was reproduced first and retested with two copies of the game playing together.

Some of what's different from SRMP 1525:

* The host's world stays intact when a guest quits, and slimes make plorts when the other player feeds them.
* Both players see a slime eat, with the bite, the chomp face and the chomp and plort sounds.
* Both players see a slime's mood: the hungry face, a hunter's cloak with its sound, a rock slime rolling and the wiggle before a pounce. A feral slime has one aura.
* Boom explosions, rad auras and feral stomps happen once, at the same moment for both players, and hurt or push whoever is near.
* A tarr slime's tentacle and a tangle slime's vine reach for the same chicken or food on both screens. Dervish tornados and whirlwinds show for both players. Crystal spikes land in the same places and hurt whoever touches them.
* Slimes and other things the other player owns move at the speed they really moved, and a lag spike or late packet no longer makes them jump ahead.
* Slimes the other player owns make their jump sound when they hop, and leave a splat decal with its sound when they hit a wall or the ground hard, the same as for their owner. A very hard hit also makes the slime wince.
* Drones and water turrets the other player owns move at the speed they really moved, and when the player who owns an area walks away, the other player takes them over without a jump.
* The other player's character moves at the speed it really moved, and a lag spike or late packet no longer makes it jump ahead.
* Drones no longer stall or freeze.
* Guests keep their vacpack: the host's save remembers it, so it's there when they rejoin.
* The host's save is backed up when hosting starts and every 10 minutes.
* A Multiplayer screen in the game's own menus, usable with a controller.
* No port to type. Hosting asks the router to open the port through UPnP, so friends outside your home network can join.

The full list is on the wiki: [Changes from SRMP 1525](https://github.com/DevScyu/calm-coop/wiki/Changes-from-SRMP-1525).

## Quick start

1. Download the zip from the [latest release](https://github.com/DevScyu/calm-coop/releases/latest) and extract it into the game folder. [Installing](https://github.com/DevScyu/calm-coop/wiki/Installing) has the steps for Windows, Linux and Mac.
2. Start the game. The main menu has a **Multiplayer** button under **Load**.
3. The host opens **Multiplayer > Host a game** and picks a save.
4. The guest opens **Multiplayer** and picks the host's game, or joins with the host's IP address.

Both players need the same release. Progress is saved only on the host's computer.

Build 15251, the latest release, doesn't have the Multiplayer button yet. It shows a grey SRMP window on the main menu instead; [Hosting and joining](https://github.com/DevScyu/calm-coop/wiki/Hosting-and-joining) covers both.

calm-coop doesn't use a mod loader. Don't install it alongside SRML yet.

## Guides

* [Installing](https://github.com/DevScyu/calm-coop/wiki/Installing)
* [Hosting and joining](https://github.com/DevScyu/calm-coop/wiki/Hosting-and-joining)
* [Playing over the internet](https://github.com/DevScyu/calm-coop/wiki/Playing-over-the-internet)
* [Troubleshooting](https://github.com/DevScyu/calm-coop/wiki/Troubleshooting)
* [Compatibility](https://github.com/DevScyu/calm-coop/wiki/Compatibility): stores, operating systems and other mods
* [Building from source](https://github.com/DevScyu/calm-coop/wiki/Building-from-source), including the two-instance test harness

## Contributing

Bug reports, fixes and new features are all welcome. A bug report helps most when it says who was hosting and what each player did, with both players' `output_log.txt` attached if you can.

For code, fork the project, commit with [Conventional Commits](https://www.conventionalcommits.org/), and open a pull request against `calm-coop`. [Building from source](https://github.com/DevScyu/calm-coop/wiki/Building-from-source) explains the build and the test harness.


## License

Distributed under the GNU General Public License v3.0, the same as upstream SRMP. See `LICENSE` for details.


## Contact

Project Link: [https://github.com/DevScyu/calm-coop](https://github.com/DevScyu/calm-coop)

SRMP community: [Saty's Discord](https://discord.gg/Qp8SmuQ)


## Acknowledgments

* [Saty](https://github.com/SatyPardus) for creating SRMP
* Upstream contributors: [Twirlbug](https://github.com/Twirlbug), [Zervó](https://github.com/ZervoZadachin), [AureumApes](https://github.com/aureumapes), [Arturs Ziborovs](https://github.com/DrParanoia) and everyone in the SRMP Discord
* Zervó and the other authors of the SRMP manual, which the [wiki](https://github.com/DevScyu/calm-coop/wiki) is adapted from
* [Best-README-Template](https://github.com/othneildrew/Best-README-Template)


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
