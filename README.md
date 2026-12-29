# Miu Desktop Pets

> [!IMPORTANT]
> **Development is ending.** I've decided to stop developing Miu Desktop Pets. I have no plans for further features, bug fixes, or compatibility updates. I'm leaving the source and build instructions here for anyone who wants to explore how Miu works.
>
> Thank you to everyone who tried Miu, reported bugs, or shared ideas. — [khanhskyLVT](https://github.com/khanhskyLVT)

Miu is a Windows desktop companion built with C#, WPF, and .NET 8. Pick one of five characters, drag your pet between monitors, or let it choose what to do while you work. The advanced characters can read, respond to your cursor, type alongside you in an IDE, and remind you to take breaks.

The app runs locally. Its behavior comes from timers, character needs, and desktop events. The character names refer to skins. You don't need an AI service, an account, or an API key.

[Install on Windows](#install-on-windows) · [Controls](#controls) · [Characters](#characters) · [Create a skin](#create-a-skin) · [Build from source](#build-from-source) · [Troubleshooting](#troubleshooting) · [License](#license) · [Disclaimer](#disclaimer)

![Miu on the Windows desktop alongside the dark settings window and character preview](images/demo.png)

*The screenshot shows the original Miu skin. Available controls vary by character. The app interface is in Vietnamese, so this guide includes the labels you'll see on screen.*

## Install on Windows

For Windows x64, the easiest way to get started is the installer.

1. Open [Releases](https://github.com/khanhskyLVT/Miu-Desktop-Pets/releases) and look for **Setup.exe** under **Assets**. If a release only offers source archives, follow [Build from source](#build-from-source).
2. Run the installer. **Start Miu when I sign in to Windows** is selected by default for a new installation. Clear it if you prefer to launch Miu manually. The desktop shortcut is optional.
3. Launch **Miu Desktop Pets**. The pet appears on the desktop. The settings window stays hidden until you open it.
4. Find the Miu icon in the Windows system tray. You may need to expand the hidden icons. **Double-click the icon to open Settings.**

The v1.0.0 installer includes the .NET runtime and installs for the current Windows user. Its default location is `%LOCALAPPDATA%\Programs\MiuDesktopPublic`. The download is about 1.36 GB and the installed files take about 1.9 GB, mostly for character art and animation data.

To change automatic startup later, open **Task Manager → Startup apps** and look for **Miu Desktop Pets**. To uninstall, open **Windows Settings → Apps → Installed apps**, select **Miu Desktop Pets**, and choose **Uninstall**. See [Local data](#local-data) before clearing saved progress.

## Controls

| What you want to do | How to do it |
| --- | --- |
| Move your pet | Hold the left mouse button and drag. You can cross between monitors. |
| Switch monitors without dragging | Open **Ngoại hình** (Appearance) and choose **Sang màn hình tiếp theo** (Next monitor). |
| Change character or size | In **Ngoại hình**, use the skin picker and **Kích thước** (Size) slider. |
| Choose an activity | Open **Hoạt động** (Activities) and select a supported action. |
| Configure mouse, keyboard, audio, or reminders | Open **Tương tác** (Interactions) on an advanced character. |
| Switch theme | Choose the sun, moon, or monitor icon for light, dark, or Windows system mode. |
| Pause or resume | Right-click the tray icon and choose **Tạm dừng** or **Chạy tiếp**. |
| Hide or show the pet | Choose **Ẩn pet** or **Hiện pet** from the tray menu. |
| Close the app completely | Right-click the tray icon and choose **Thoát** (Exit). Closing Settings leaves the pet running. |

## Characters

| Name in the app | Character | Size range | Rendering |
| --- | --- | --- | --- |
| Miu tóc xanh tím | Original Miu | 50–250% | 2D sprites |
| Gemini Chan | Gemini | 50–450% | 2D sprites or optional Live2D |
| GPT Chan · Pháp sư | Scholar mage | 50–450% | 2D sprites or optional Live2D |
| DeepSeek Chan | DeepSeek | 50–450% | 2D sprites or optional Live2D |
| Gemma Chan · Tech | Gemma | 50–450% | 2D sprites or optional Live2D |

**Original Miu** and imported PNG skins use a basic set of movement and daily activity animations. The **four advanced characters** share a behavior system with additional gestures, window interactions, hunger, thirst, and energy. Some actions depend on the character's design. For example, Gemini and Gemma can play with their tail ribbons.

### How activities work

- **Movement:** Pets can walk or run, jump, land, peek around the screen edge, and interact with suitable window edges. A window needs an accessible edge and enough space for the pet.
- **Reading:** An autonomous reading session lasts a randomly chosen 1–3 minutes. Repeated interruptions can make the pet put the book away.
- **Coding:** Bring a supported editor such as VS Code, Visual Studio, Android Studio, IntelliJ IDEA, Cursor, or Rider to the foreground. The pet can start coding without you typing. Meals, sleep, and manual interactions can take priority. You can also start coding from Activities.
- **Cursor play:** Move the pointer near an idle pet and keep moving it around. With pointer play enabled, the pet may chase or pounce on it.
- **Typing and music:** Enable **Phản ứng khi gõ nhanh** for short typing reactions or **Nhún theo nhịp âm thanh hệ thống** to react to system audio. Both are off by default.
- **Reminders:** When enabled, eye-rest reminders run every 80 minutes and water reminders every 50 minutes. A sleeping pet waits until it wakes to show a pending reminder.

### Food, water, and sleep

The following timings assume the pet starts rested, fed, and hydrated. Hunger and thirst accumulate at one quarter of their usual rate while the pet sleeps.

| Condition | What happens |
| --- | --- |
| About 15 minutes awake | The pet is thirsty enough to drink tea. |
| About 20 minutes awake | The pet is hungry enough to eat a snack. |
| Energy below 50% | The pet becomes less active. |
| Energy below 30% | The pet normally seeks a place to sleep. |
| Energy below 15% | Deep sleep begins. The wake button is unavailable below 15%. A pet in deep sleep ignores wake-up clicks until energy reaches 40%. |
| Sleeping | Energy recovers at 3 points every 2 minutes. The usual automatic sleep target is 85%. |

Choose **Ngủ** (Sleep) to request a specific amount of recovery. Enter the **number of points to add**, or leave it blank to recover to 100%. For example, entering 20 at 45% energy sets a target of 65% and takes about 13 minutes 20 seconds. The dialog estimates the duration, and Settings shows a countdown and expected wake time.

You can drag a sleeping pet without waking it. When waking is allowed, use **Đánh thức** (Wake up) or click the pet three times in quick succession. One or two clicks only make it stir. After a manual wake-up, the pet can stay awake past its usual 30% threshold until energy drops below 15%.

## Optional Live2D rendering

The five characters work in sprite mode out of the box. The repository includes the models, animation data, and C# integration for the four advanced characters. **The native Cubism Core DLL is distributed separately by Live2D.**

1. Review the terms and download the [Cubism SDK for Native](https://www.live2d.com/en/sdk/download/native/).
2. Locate the Windows x86_64 version of `Live2DCubismCore.dll`.
3. For an installed copy, exit Miu and place the DLL **next to `Miu.exe`**. For a source build, place it in `assets\gemma-live2d\` before running `build.bat`.
4. Restart Miu, choose an advanced character, and check **Tương tác → Live2D**.

Keep the `Live2D` directory beside the executable. Its `.cells` and `.detail.bin` files supply animation textures and additional image detail. If the DLL is missing or cannot load, the app falls back to sprites.

See the [Cubism Core notice](assets/gemma-live2d/Core-LICENSE.md) and [SDK notices](assets/gemma-live2d/LICENSE.md) for third-party licensing information.

## Create a skin

Open **Ngoại hình → Thêm skin…** (Add skin), give the skin a unique name, and select two transparent PNG sprite sheets. A sprite sheet is a grid of animation frames. Both sheets must use the same cell size.

| Cell size | Movement sheet, 8 columns | Activity sheet, 5 columns × 7 rows |
| --- | --- | --- |
| 192 × 208 px | 1536 × 1040 or 1536 × 2288 px | 960 × 1456 px |
| 384 × 416 px | 3072 × 2080 or 3072 × 4576 px | 1920 × 2912 px |

### Movement sheet

Use [Miu's movement PNG](assets/miu-spritesheet.png) as a template. Count rows from the top and place frames from left to right.

| Row | Motion | Frames used |
| --- | --- | --- |
| 1 | Idle | First 6 |
| 2 | Run right | All 8 |
| 3 | Run left | All 8 |
| 4 | Reserved | None |
| 5 | Jump | First 5 |

The importer accepts either 5 or 11 rows. The basic player uses the rows above. Keep unused cells transparent and align the feet to a consistent baseline to avoid visible jumps between frames.

### Activity sheet

Use [Miu's activity PNG](assets/miu-activities.png) as a template. Each row contains five frames. From top to bottom, the rows are **skincare, selfie, coding, tea, eating, sleeping, and reading**.

Importing two PNGs creates a basic 2D skin. Advanced behaviors and Live2D require additional animation clips, models, and code. The importer copies the selected images into the local skin library, so keep your original artwork separately for editing.

## Build from source

Install the [.NET 8 SDK for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/8.0). The SDK includes the tools needed to compile the WPF application. Allow several GB of free disk space for the source assets, generated textures, and build output.

From PowerShell, run the following commands.

```powershell
git clone https://github.com/khanhskyLVT/Miu-Desktop-Pets.git
cd Miu-Desktop-Pets
dotnet --list-sdks
.\build.bat
.\bin\publish\Miu.exe
```

If you downloaded the source ZIP, extract it first and run the last three commands from the directory containing `MiuDesktop.csproj`.

The first build runs [GemmaPack](tools/GemmaPack/Pack.cs) to convert the animation sheets and motion manifests into indexed texture files. Large assets make this step take longer than a typical C# build. Wait for the `Built` message.

**The repository's `build.bat` produces a framework-dependent Windows x64 app.** To run that build on another computer, copy the entire `bin\publish` folder and install the [.NET Desktop Runtime 8 x64](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) there. The release installer bundles the runtime separately.

## Local data

Press **Win + R**, enter `%LOCALAPPDATA%\MiuDesktopPublic`, and press Enter.

| Path | Contents |
| --- | --- |
| `settings.json` | Selected character, size, theme, interaction preferences, needs, and saved sleep progress |
| `skins\` | Imported PNG sheets and their skin manifests |

To transfer your pet to another Windows account or computer, exit Miu from the tray, copy this folder, and restore it to the same location on the destination before launching Miu. To reset preferences, exit Miu and rename `settings.json` to `settings.json.bak`. This keeps imported skins available.

The app checks the foreground process name to recognize editors. Cursor reactions use pointer position, typing reactions use the timing of keyboard events, and audio reactions analyze Windows playback audio. These behaviors run locally. You can turn off the optional typing and audio features in **Tương tác**.

## Repository guide

Start with [Program.cs](Program.cs) for the application lifecycle and [PetWindow.cs](PetWindow.cs) for the transparent desktop window. Several classes retain the name of the character they were first written for. For example, `GeminiBehavior` drives all four advanced characters.

| Area | Files to explore |
| --- | --- |
| Character registration and PNG import | [PetSkin.cs](PetSkin.cs), [ImportedSkinStore.cs](ImportedSkinStore.cs), [Sprites.cs](Sprites.cs) |
| Settings and persistence | [SettingsWindow.xaml](SettingsWindow.xaml), [SettingsWindow.xaml.cs](SettingsWindow.xaml.cs), [PetPreferences.cs](PetPreferences.cs) |
| Activity selection and interruptions | [GeminiBehavior.cs](GeminiBehavior.cs), [GeminiActivityPlanner.cs](GeminiActivityPlanner.cs) |
| Timings, needs, and reminders | [GeminiActivityTiming.cs](GeminiActivityTiming.cs), [GeminiNeeds.cs](GeminiNeeds.cs), [GeminiReminders.cs](GeminiReminders.cs) |
| Desktop and audio integration | [DesktopWindow.cs](DesktopWindow.cs), [PlaybackMeter.cs](PlaybackMeter.cs) |
| Sprite playback | [GeminiSprites.cs](GeminiSprites.cs), [GeminiClips.cs](GeminiClips.cs) |
| Live2D models and motion | [GemmaCubism.cs](GemmaCubism.cs), [GemmaCubism.Actions.cs](GemmaCubism.Actions.cs), [GemmaActionPose.cs](GemmaActionPose.cs) |
| Build inputs | [MiuDesktop.csproj](MiuDesktop.csproj), [assets](assets), [tools/GemmaPack](tools/GemmaPack) |

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| Miu opens without a settings window | Double-click the tray icon, including in the hidden icons menu. Launching Miu again also opens Settings. |
| The pet disappeared | Choose **Hiện pet** in the tray menu. If you changed monitors, use **Sang màn hình tiếp theo** in Appearance. |
| The pet ignores an action | Check whether it is paused, sleeping, or finishing an automatic meal. Some actions also require a suitable window edge. |
| Live2D is unavailable | Select an advanced skin. Check the x64 DLL beside the executable, the adjacent `Live2D` folder, and restart Miu. |
| A custom skin fails to import | Check the exact PNG dimensions, row order, and matching cell sizes against the tables above. |
| The build cannot find an SDK or reference pack | Run `dotnet --list-sdks`. Install the full .NET 8 SDK. [NuGet.Config](NuGet.Config) clears package sources, so the build relies on locally installed packs. |
| The build reports a locked file | Choose **Thoát** from the tray before rebuilding. Closing the settings window alone leaves Miu running. |
| A copied build fails on another PC | Copy all of `bin\publish` and check that the target PC has the x64 .NET 8 Desktop Runtime. |

## License

Copyright © 2026 [khanhskyLVT](https://github.com/khanhskyLVT).

The original Miu Desktop Pets code and documentation, including the GemmaPack build tool, are available under the [MIT License](LICENSE). You may use, modify, and distribute the software, including commercially. Keep the copyright and permission notices in all copies or substantial portions of the software.

Third-party artwork, character models, and SDK components remain subject to their own terms. See the [Cubism Core notice](assets/gemma-live2d/Core-LICENSE.md) and [Live2D SDK notices](assets/gemma-live2d/LICENSE.md).

### Skin artwork and credits

The MIT license above covers the original software and documentation. It does not grant rights to the character artwork, sprite sheets, or model adaptations. The [DeepSeek Chan archive](https://xn--pssy23gqgbz2d718b.com/en/about) lists each work separately. Its download links do not establish permission to adapt or redistribute an image.

| Skin | Reference artwork | Credit and reuse terms |
| --- | --- | --- |
| Gemma Chan | [Tech · Large full-body](https://xn--pssy23gqgbz2d718b.com/open-api/v1/works/sticker_92de2afc15c5a1ce0f4f41fb.json) | Design and artwork by [@甶丶](https://github.com/fuzhu-ai-chan/ai-chan-designs). Adapted into animation frames and a desktop pet rig. [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/) requires attribution, notice of changes, noncommercial use, and the same license for shared adaptations. |
| Gemini Chan | [Swimsuit Character Sheet](https://xn--pssy23gqgbz2d718b.com/open-api/v1/works/sticker_e74af949f92bac02de38e9cb.json) | The archive lists no creator or reuse license. |
| GPT Chan | [Silver-Haired Scholar Mage Character Sheet](https://xn--pssy23gqgbz2d718b.com/open-api/v1/works/sticker_9091f834c0b8f3bbbc273acb.json) | The archive credits Cirnumia. The creator and reuse license are unconfirmed. |
| DeepSeek Chan | [Navy Long Hair, Sailor Uniform and Whale Tail](https://xn--pssy23gqgbz2d718b.com/open-api/v1/works/sticker_223f2bf1c86e8ca71edf23c9.json) | The archive lists no creator or reuse license. |

These records cover four reference images. The original Miu artwork has a separate provenance and is not covered by this list. Where reuse rights are unclear, obtain permission from the rights holder before distributing the artwork or builds that include it.

## Disclaimer

**Independent fan project.** Miu Desktop Pets is an unofficial project. The use of character names, artwork, or trademarks does not imply affiliation with, sponsorship by, or endorsement from their respective owners.

**Artwork and permissions.** The [MIT License](LICENSE) covers the original code and documentation. It gives no additional rights to third-party artwork, character designs, models, or SDKs. A credit or source link alone does not establish permission to reuse an asset. Before sharing a modified skin or distributing a build, review the [artwork credits](#skin-artwork-and-credits) and obtain any permissions you need.

**Warranty and liability.** The software is provided “as is.” The authors make no guarantee that it will run without errors or remain compatible with future versions of Windows. To the extent permitted by applicable law, the authors and copyright holders disclaim liability for claims or damages arising from use of the software, as described in the [MIT License](LICENSE).

**Credit corrections and removal requests.** If you own rights to material included here and want to request a correction or removal, please [open a GitHub issue](https://github.com/khanhskyLVT/Miu-Desktop-Pets/issues) with the affected file or skin, a link to the original work, and the change you are requesting. Please keep private contact details and sensitive documents out of public issues.
