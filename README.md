# Nvidia Forest Demo Installer

NVIDIA’s RTX forest tech demo uses real-time path tracing to render **60 million plants** swaying in the wind across 25 km² of terrain.

I created this **free Windows installer** so you can explore the forest without compiling NVIDIA’s samples yourself. Download one file, choose Vulkan or DirectX 12, and the installer downloads the forest assets directly from NVIDIA.

— [Nicholas Girard](https://github.com/Nicholas-Girard)

**[Download Forest.exe](https://github.com/Nicholas-Girard/Nvidia-Witcher-4-Forest-Demo-Installer/releases/latest/download/Forest.exe)** · [Build status](https://github.com/Nicholas-Girard/Nvidia-Witcher-4-Forest-Demo-Installer/actions/workflows/launcher-release.yml) · [Releases and checksums](https://github.com/Nicholas-Girard/Nvidia-Witcher-4-Forest-Demo-Installer/releases)

This is an independent project. NVIDIA provides the [DirectX 12](https://github.com/nvpro-samples/dx12_forest_ray_tracing) and [Vulkan](https://github.com/nvpro-samples/vk_forest_ray_tracing) demos and the forest assets.

**Vulkan is recommended.** DirectX 12 was also tested on an RTX 4090 with Windows Developer Mode enabled. Hold Shift at startup to switch renderers.

## Run the demo

1. From [Releases](https://github.com/Nicholas-Girard/Nvidia-Witcher-4-Forest-Demo-Installer/releases), download **Forest.exe**. Keep it as your launcher. The installer is unsigned.
2. On first run, approve the download from NVIDIA. Both samples use the same forest pack. The progress bar shows the download, followed by extraction.
3. Click **DirectX 12** or **Vulkan** while the download runs. You can change your selection until launch. If you haven't chosen yet, the launcher waits. When both the scene and your selection are ready, the corresponding NVIDIA executable opens with the extracted `.nvforest` file. Allow several minutes for the first cache build.
4. After a normal exit, choose **No** to keep both demos, or **Yes** to delete both programs, assets, cache and any files added inside the install directory. You can also use **Options → Uninstall demo**. The separate Forest.exe launcher stays available for reinstall.

**Next launch** — Forest.exe checks its installation marker, the saved renderer executable and a .nvforest scene. After a successful exit it remembers your renderer in launcher.ini. Double-click Forest.exe to jump back into the same demo. Hold **Shift** as the launcher opens to choose again or uninstall without starting the demo. You can also pick the other renderer after quitting. If files are missing, use Options to uninstall and reinstall. Both renderers are also available under **Options**.

**DirectX 12 (Requires Admin Approval for Windows Developer Mode)**

The launcher checks Developer Mode when you select DX12 or resume it. If it is already on, no prompt is needed. Otherwise Windows Settings opens directly. Turn on Developer Mode, approve any Windows prompt, then return to the launcher. It rechecks the setting on return. Developer Mode applies system-wide and remains on after uninstall. On managed PCs where this setting is blocked, return to the launcher and select Vulkan.

Windows 10/11 x64 with .NET Framework 4.8, a compatible NVIDIA RTX GPU and 32 GB recommended RAM. Allow roughly 12 GB free during setup. NVIDIA estimates about 4 GB of assets plus 1.4 GB of cache. Check each upstream project for exact capabilities. Vulkan requires driver 616.92+ and specific extensions. DirectX 12 requires 621.01+, Developer Mode and Resizable BAR. The launcher changes no system settings.

Files live under %LOCALAPPDATA%\NicholasGirard\ForestRTX-v1. Each program has its own runtime and license folder. The shared assets retain their own README and licenses. If setup is interrupted by a crash, check the adjacent .staging directory and temporary zip before retrying.

## DX12 startup diagnostics

Exit code 1 covers several startup failures. Check the diagnostics window and `%LOCALAPPDATA%\NicholasGirard\ForestRTX-v1\dx12\log_dx12_forest_ray_tracing.txt`. The launcher saves its latest failure report to `last-failure.txt` in the install folder. Reports stay local. Review paths and device information before sharing.

- **0x887E0003** means Windows rejected the Direct3D 12 SDK configuration. If the bundled runtime matches SDK 722, check [Windows Developer Mode](https://learn.microsoft.com/en-us/windows/advanced-settings/developer-mode) first. DX12 opens Settings automatically if Developer Mode is unavailable. Developer Mode is a system-wide choice. You can use Vulkan instead.
- **Missing or mismatched runtime** means the files in `dx12\D3D12` need repair. Use the packaged files, never a DLL from a third-party download site.
- **GPU upload heap unavailable** points to Resizable BAR. Check NVIDIA System Information before making firmware changes.

## Maintainers

The **Pinned renderer launcher release** workflow downloads the verified v1.2.3 installer, checks its SHA-256, verifies the renderer payload and rebuilds the launcher. To reproduce locally, run `.\installer\repack.ps1 -Baseline .\baseline.exe` with the verified v1.2.3 release saved as baseline.exe.

The original **Windows forest release** workflow builds both renderers from source. Both workflows run manually. Leave the tag blank for a build check or supply a fresh `installer-v` tag on main to publish.

The workflow builds the pinned upstream revisions with recursive submodules. The resulting program folders record the commit IDs in UPSTREAM.txt. Review upstream changes and SDK licensing before distribution. The Vulkan SDK is downloaded from LunarG at build time. The CI runner installs the LunarG SDK with license acceptance. Users of the finished launcher need no build SDK.

For a local build use each upstream project's Windows Release instructions and package.py with an empty output destination. Place the packaged executables directly in dist\dx12 and dist\vk with all of their companion files. Run .\installer\build.ps1 from this repository root in PowerShell. It compiles Forest.exe and runs --self-test using the embedded packages and a synthetic scene. This test does not download assets or exercise GPU rendering.

installer by nicholas-girard
