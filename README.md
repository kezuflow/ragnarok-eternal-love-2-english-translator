# Ragnarok M: Eternal Love 2 English Translator

A small Windows app that turns English on or off in the TapTap PC version of Ragnarok M: Eternal Love 2 (the China release).

The game already contains English text, but its language menu lists only Chinese, and about a third of the text was never translated. This app adds English to that menu, makes it the default, and translates the rest: quests, dialogue, items, skills, monsters and menus. It can also undo all of it.

## Download

Get `RagnarokEnglishPatcher.exe` from the [latest release](https://github.com/kezuflow/ragnarok-eternal-love-2-english-translator/releases/latest). There is nothing to install. It needs Windows with .NET Framework 4.x, which Windows 10 and 11 already include.

The app is not code-signed, so Windows may show a SmartScreen warning. You can read the source here and build it yourself instead.

## Turn English on

1. Close the game.
2. Open `RagnarokEnglishPatcher.exe`. It looks for the game in the usual TapTap folder on each drive. If it is not found, click **Browse...** and select `recat_Data\resources.assets` in the game folder.
3. Click **Turn English on**.
4. Start the game. It should open in English. If it does not, open 设置 (Settings) > 功能 (Function) > 语言 (Language) and choose **English**.

If you used an older version, open the new one and click **Add the full translation** (or **Make English the default**).

## Go back to Chinese

To change only the language, choose 简体中文 in the same menu in the game.

To undo the changes to the game files, close the game and click **Turn English off (Chinese only)**.

## Good to know

- Item, monster, skill and place names use the usual Ragnarok names. The new lines were checked by script, not all read one by one, so some may read oddly. Please open an issue if you find one.
- Text inside images stays in Chinese, and so does anything sent by the server. New text from a game update stays in Chinese until this app is updated.
- Market search still uses the game's Chinese shortcut words.
- A game update may remove English or the translation. Close the game and run the app again to put it back.
- On a new install, start the game once so it can download its text, close it, then run the app.
- The app changes the language settings in `resources.assets` and the English text in `0_english.bin` and `lang_english.bin`, after saving backups in `recat_Data`. If the game has Chinese saved as your language in `Persistent\Prefs\global.json`, the app changes that to English too.
- If "access denied" appears, run the app as administrator.
- **Use it at your own risk.** Changing game files may break the game's terms of service or trigger its integrity checks.

## Build it yourself

Run `build.cmd`. It uses the C# compiler included with .NET Framework 4.x and creates `dist\RagnarokEnglishPatcher.exe`.

The app also works from a command line:

```
RagnarokEnglishPatcher.exe status|on|off "C:\TapTap\PC Games\737471"
```

`data/english.tsv` holds the translation. Each line is a short fingerprint of the original line, a tab, and the English text (`⏎` marks a line break).

## Disclaimer

This is an unofficial fan project. It is not affiliated with the game's developer or publisher, and it includes no game files.
