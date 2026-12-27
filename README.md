# SCW Base

A weapon base for [s&box](https://sbox.game) Sandbox, made for modders. One script, one prefab and one spawn list make a gun. The base does the rest:

- Aiming with a pose per sight, red dots, zoomed and variable scopes, bipods, lasers, foregrips, grenade launchers
- Recoil, spread, flying bullets with drop, penetration and ricochets, suppression
- An attachment menu with presets, a HUD, player preferences and own key settings
- Ammo boxes, spare ammo, shell by shell reloads, grenades
- NPCs that can carry every gun
- Multiplayer with shots, ammo and damage checked by the host, server rules, and attachment locks for level systems and shops

## What is here

| Folder or file | What it is |
| --- | --- |
| `scw_base/` | The base. An addon without weapons |
| `scw_example/` | A complete pistol to copy from. It borrows models and sounds from CW 2.0 Weapons |
| [DOCUMENTATION.md](DOCUMENTATION.md) | Everything a modder needs, from the first gun to every setting |

## Use it

**Making weapons:** enable SCW Base in the s&box editor, then follow [Getting started](DOCUMENTATION.md#1-getting-started) and [the example pistol](DOCUMENTATION.md#2-the-example-pistol-step-by-step).

**From this repository:** clone it, and open `scw_base/scw_base.sbproj` and `scw_example/scw_example.sbproj` in the editor. It compiles the models and sounds on the first start.

Bug reports help most with the first `SCW:` line or script error from the console and the steps to repeat it.

## Credits

SCW Base follows the feel and many of the numbers of **Customizable Weaponry 2.0** for Garry's Mod, made by Spy, Snark and its contributors, with their permission.

## Licence

[MIT](LICENSE) for the code, the documentation and everything else made for SCW Base. It does not cover the files listed in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md): a shader based on the s&box engine, and three models of unknown origin.
