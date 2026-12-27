# Meme Audio Tool

A Unity editor tool for making funny meme audio for avatars. Paste a TikTok, Instagram Reel or YouTube link, trim the sound, change how loud it is, and save it as an MP3 in your project.

## Features

- Downloads only the audio, and skips TikTok's watermarked copy (the one with the logo sound at the end)
- Trim by dragging on the waveform
- Volume from 0 to 1000%, with smooth or crunchy distortion
- Preview inside the editor, without entering Play mode
- Edits audio clips that are already in your project
- Sets Unity's audio import settings when you save, with separate Android / Quest and PC options

## Requirements

- Unity 2022.3 (other versions are not tested)
- Windows 10 or 11, or a Mac with [Homebrew](https://brew.sh)
- Internet for setup and downloads. Editing and saving work offline.

No other Unity packages are needed.

## Install

1. Open your Unity project.
2. Double-click `MemeAudioTool.unitypackage` and click **Import**.
3. Open **Tools > Meme Audio Tool**.
4. Click **Download tools**. This is about 280 MB, and only needed once per PC.

**Mac:** there is no download button. Run this in Terminal, then reopen the window:

```
brew install yt-dlp ffmpeg deno
```

## How to use

### 1. Get audio

- **From link:** paste a link and click **Download audio**. Videos can be up to 15 minutes long.
- **From project:** drop in an audio clip you already have.

### 2. Edit

| To do this | Do this |
|---|---|
| Move through the audio | Click or drag on the waveform |
| Trim | Drag the yellow edges, or type the start and end times |
| Listen | Click **Preview audio** |
| Go back to the start | Click **Start over** |
| Change the loudness | Use the **Volume %** slider or the buttons under it |
| Go as loud as possible without distortion | Click **Max clean** |

Red parts of the waveform are too loud and will distort. **Soften distortion** squashes them smoothly. Turn it off for a harsh, crunchy sound.

If you change the volume or trim during a preview, pause and play again to hear the change.

### 3. Save

1. Type a file name.
2. Choose a folder with **Browse**. It has to be inside `Assets`.
3. Open **Unity import settings** if you want to change them.
4. Click **Save MP3**.

If you loaded an MP3 from your project, you can tick **Replace the original file** instead. This cannot be undone, so keep a copy if you need the original.

## Import settings

These are the same options Unity shows in the Inspector. The tool remembers them for next time.

- **Load In Background** is on by default, because VRChat asks for it on avatar audio.
- **Force To Mono** makes the file smaller and works well for 3D sound.
- **Normalize** is off by default. It makes Unity change the loudness again, which can cancel out your volume setting.

## Problems and fixes

| Problem | Try this |
|---|---|
| Downloads stopped working | **More options > Update downloader** |
| The site wants you to log in | Log in with Firefox, close it, then set **More options > Use login from** to Firefox |
| "No copy without the watermark sound" | That video only has a watermarked copy. Try another upload of it. |
| The logo sound is still there | Someone reposted a watermarked video. Trim the end off. |
| No sound in the preview | Check that Unity is not muted in the Windows volume mixer, and that the right output device is selected |
| Two copies of the tool, or duplicate class errors | Delete the old version's files and keep only this folder |

## What it uses

| Program | What it does |
|---|---|
| [yt-dlp](https://github.com/yt-dlp/yt-dlp) | Downloads the audio |
| [ffmpeg](https://ffmpeg.org) | Reads audio and makes the MP3 |
| [deno](https://deno.com) | Helps yt-dlp with YouTube |

On Windows they are saved in `%LOCALAPPDATA%\MemeAudioTool`, outside your project. They are never part of your avatar.

## Uninstall

1. Delete the `Assets/! Jari/Tools/MemeAudioTool` folder. Your saved MP3s are not touched, unless you saved them in there.
2. On Windows, delete `%LOCALAPPDATA%\MemeAudioTool` to remove the downloaded programs. Other projects that use the tool share them.

## Files

Keep `MemeAudioTool.asmdef`. It tells Unity these scripts are for the editor only, and avatar uploads could fail without it.

| File | What it does |
|---|---|
| `MemeAudioTool.cs` | The window and its saved settings |
| `MemeAudioTool.UI.cs` | The layout |
| `MemeAudioTool.Actions.cs` | Download, load, save and update |
| `WaveformView.cs` | The waveform, trimming and moving the playhead |
| `AudioPreview.cs` | Plays the preview |
| `AudioProcessor.cs` | Trim, volume and distortion |
| `ImportSettings.cs` | Reads and applies Unity's import settings |
| `ImportSettingsUI.cs` | Draws the import settings |
| `SaveFolder.cs` | Checks the save folder |
| `VideoLink.cs` | Checks links and explains download errors |
| `ExternalTools.cs` | Installs yt-dlp, ffmpeg and deno, and sets the download options |
| `ProcessRunner.cs` | Runs those programs in the background |
| `UserError.cs` | Error messages shown in the window |

## Please note

Only use audio you are allowed to use. Creators own their sounds, and each site has its own rules about downloading.
