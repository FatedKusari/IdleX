# IdleX

A standalone [BepInEx](https://github.com/BepInEx/BepInEx) mod for **Idle Clans**: a set of quality-of-life tools that all live in one **IdleX** tab in the game's settings.

> **Everything is switched off the first time the mod loads.** Open **Settings > IdleX** and turn on only what you want.

## Features

| Feature | What it does |
|---|---|
| **Supplies** | One panel with your healing food, every potion you own (bag and chests) and your active potions with time left. Click an item to open the game's own item menu (drink, sell, send, withdraw...); the panel steps aside and comes back when you leave it. |
| **Inventory Layout** | Copy your inventory layout as an `ICLAYOUT:` code, paste someone else's, edit it in a grid, save layouts by name and save time. |
| **Loadouts** | View your gear or another player's, copy, share, import and equip combat and skill loadouts. |
| **Offline History** | A log of every offline-progress popup: XP and levels per skill, pet XP, loot, and what was used up, by day or session. |
| **Player Trades** | A "Trade history" tab in the Collection box: what you sent and received, with the other player, value and time. |
| **Character Worth** | A line on your profile with the total value of your gold, inventory and worn items (game sell price or player market price). |
| **Profile Search** | Open your own or any player's profile from the profile page. |
| **Last Item Warnings** | A warning when you are about to sell, send or sacrifice your last item or everything you have of it. |
| **Resource Packs** | Use your own icon and background packs (works with packs used for IdlePlus). |
| **Small extras** | Multi-select "Send to player" counter (`6/20`), slot numbers, "new items go after slot N", chat emoji (experimental). |

### Buttons
- **Inventory header:** a **Supplies** button and a **Layout** button next to "Space".
- **Loadouts** buttons: on the profile page next to *Offline History*, in the skill and combat loadouts windows next to their titles, and in a player's profile window next to *Add friend*.

## Install

1. Download BepInEx 6, you can find it [here](https://builds.bepinex.dev/projects/bepinex_be/788/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.788%2B5b766a3.zip). 
*(direct download, if you would rather download it yourself, then you can go [here](https://builds.bepinex.dev/projects/bepinex_be)
2. Open the game folder (right-click the game in steam > Manage > Browse local files).
3. Extract the contents of the BepInEx zip file directly into the game folder (`Idle Clans`).
4. Start the game by either running `Idle Clans.exe` or via Steam. BepInEx 6 will install automatically; it should only take a few seconds.
2. Put the contents of the zip into `BepInEx/plugins/`.
3. Start the game and open **Settings > IdleX**.

If you would like to build it yourself, download and extract IdleX into an area of your choice and use the following command in in a terminal of your choice `dotnet build -c Release -p:IdleClansDir="<ADD LOCATION OF IDLE CLANS DIRECTORY HERE>"`. You can find it by heading to Steam and right clicking on Idle Clans, click Browse Local Files and that is the location.
Once command is complete it will do its magic and throw the mod where it should be. Do note, Bepinex needs to be added beforehand to make sure everything goes smooth.


## Console output
Under `[Logging]` in `IdleX.cfg`:
- `DisableConsoleOutput` (default `true`): set it to `false` to see the mod's messages in the BepInEx console and `LogOutput.log`.
- `ShowErrorsWhenDisabled` (default `true`): real errors are still shown while output is disabled. Set it to `false` for complete silence.

If you come across a problem, set `DisableConsoleOutput = false`, reproduce it and send `LogOutput.log` to me on Discord. Nothing sensitive is there, but it will give a good starting point.

## Resource packs
1. Put a pack **folder or .zip** in `BepInEx/plugins/IdleX/resourcepacks/`.
2. In **Settings > IdleX > Resource Packs** pick the pack. The choice is remembered.

Majority should update as you go about the game, but a restart is advised. The **Asset list** button writes `asset-names.txt` listing every item, enemy, background and badge a pack can replace, and **Show internal item names** shows the file name of any item in tooltips, chat and shops.

## Credits
Resource Packs and Character Worth are inspired by **Idle Plus**, created by Uraxys.

<summary>Parts that never made it</summary>
Combat Loadout editor. Every attempt broke, so I gave up. Lucky for us all, Temsei threw it into game so everyone wins.
</details>
