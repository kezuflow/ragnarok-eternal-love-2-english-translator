# Ragnarok M: Eternal Love 2 English Translator

A small Windows app that turns English on or off in the TapTap PC version of Ragnarok M: Eternal Love 2 (the China release).

The game already contains English text, but its language menu lists only Chinese. This app adds English to that menu and makes it the default, or removes it again.

## Download

Get `RagnarokEnglishPatcher.exe` from the [latest release](https://github.com/kezuflow/ragnarok-eternal-love-2-english-translator/releases/latest). There is nothing to install. It needs Windows with .NET Framework 4.x, which Windows 10 and 11 already include.

The app is not code-signed, so Windows may show a SmartScreen warning. You can read the source here and build it yourself instead.

## Turn English on

1. Close the game.
2. Open `RagnarokEnglishPatcher.exe`. It looks for the game in the usual TapTap folder on each drive. If it is not found, click **Browse...** and select `recat_Data\resources.assets` in the game folder.
3. Click **Turn English on**.
4. Start the game. It should open in English. If it does not, open 设置 (Settings) > 功能 (Function) > 语言 (Language) and choose **English**.

If you used version 1.0.0, open the new version and click **Make English the default**.

## Go back to Chinese

To change only the language, choose 简体中文 in the same menu in the game.

To undo the change to the game file, close the game and click **Turn English off (Chinese only)**.

## Good to know

- Some text stays in Chinese, because the game's own English translation is incomplete.
- A game update may remove English. Run the app again to turn it back on.
- The app changes only the language settings in `resources.assets`, after saving a backup beside that file. If the game has Chinese saved as your language in `Persistent\Prefs\global.json`, the app changes that to English too.
- If "access denied" appears, run the app as administrator.
- **Use it at your own risk.** Changing game files may break the game's terms of service or trigger its integrity checks.

## Build it yourself

Run `build.cmd`. It uses the C# compiler included with .NET Framework 4.x and creates `dist\RagnarokEnglishPatcher.exe`.

The app also works from a command line:

```
RagnarokEnglishPatcher.exe status|on|off "C:\TapTap\PC Games\737471"
```

## Disclaimer

This is an unofficial fan project. It is not affiliated with the game's developer or publisher, and it includes no game files.
