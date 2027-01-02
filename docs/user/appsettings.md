# Settings (appsettings.json)

`appsettings.json` tells the application where your games and saves are, and how to play them. In a downloaded release it is beside
the program.

## Example

```json
{
  "saves": {
    "directory": "saves"
  },
  "screenshots": {
    "directory": "screenshots"
  },
  "gameContent": {
    "champions-of-krynn": "games/champions-of-krynn",
    "death-knights-of-krynn": "games/death-knights-of-krynn",
    "pool-of-radiance": "games/pool-of-radiance"
  },
  "sound": {
    "device": "AdLib"
  },
  "developer": {
    "unlocked": false,
    "skipCopyProtection": false,
    "combatPresentationSlowdown": 1
  }
}
```

Write setting names exactly as shown. *Champions of Krynn* refuses to start if the file has a setting it does not know.

A relative path starts at the folder that holds `appsettings.json`. In a Windows path, write `/` or `\\`, not a single `\`.

## All settings

| Setting | Values | If left out | What it does |
|---|---|---|---|
| `saves.directory` | A folder | A `saves` folder where you start the program. *Champions of Krynn* requires this setting. | Where saved games are kept |
| `screenshots.directory` | A folder | A `screenshots` folder where you start the program | Where F12 saves screenshots |
| `gameContent.champions-of-krynn` | A folder | The game is not set up | The original *Champions of Krynn* files |
| `gameContent.death-knights-of-krynn` | A folder | The game is not set up | The original *Death Knights of Krynn* files |
| `gameContent.pool-of-radiance` | A folder | The game is not set up | The original *Pool of Radiance* files |
| `sound.device` | `AdLib`, `Cms`, `Tandy`, `PcSpeaker`, `Off` | `AdLib` | The [sound card](#sound-card) |
| `developer.unlocked` | `true`, `false` | `false` | Turns on [developer mode](../dev/developer.md): the console and cheats |
| `developer.skipCopyProtection` | `true`, `false` | `false` | Skips the rule book and journal questions of the Krynn games. Developer mode is not needed. |
| `developer.combatPresentationSlowdown` | 1 to 20 | 1 | *Champions of Krynn* only. A testing aid that runs combat messages and animations this many times slower. |

## Game folders

Each folder is the one that holds the game's files, such as `8X8D1.DAX`. The startup screen lists the games whose folder holds `.DAX`
files. If none does, the program shows where to put them.

## Sound card

| Value | Sound effects | Music |
|---|---|---|
| `AdLib` | PC speaker | AdLib |
| `Cms` | PC speaker | CMS (Game Blaster) |
| `Tandy` | Tandy | Tandy |
| `PcSpeaker` | PC speaker | PC speaker |
| `Off` | None | None |

Roland is not implemented yet. *Champions of Krynn* refuses `Roland`; the other games play on the PC speaker instead.

For *Pool of Radiance* the setting chooses the sound effects only: Tandy, PC speaker or none.

## Using another settings file

The program looks for `appsettings.json` in the folder you start it from, then beside the program.

| Command-line option | What it does |
|---|---|
| `--config <file>` | Uses that settings file |
| `--environment <name>` | Also reads `appsettings.<name>.json` beside the settings file; its settings replace those in the main file |

Without `--environment`, the name comes from `DOTNET_ENVIRONMENT` or `ASPNETCORE_ENVIRONMENT`. Without those it is `Production` for a
release and `Development` for a debug build from source.

## Command-line options that replace a setting

| Option | Replaces |
|---|---|
| `--save-directory <folder>` | `saves.directory` |
| `--screenshot-directory <folder>` | `screenshots.directory` |
| `--content <folder>` | `gameContent`, for *Death Knights of Krynn* and *Pool of Radiance* |
| `--sound-device <value>` | `sound.device` |
| `--developer` | Turns `developer.unlocked` on |
| `--skip-copy-protection` | Turns `developer.skipCopyProtection` on |
