# Nvidia-Witcher-4-Forest-Demo-Installer

**[Download Forest.exe](https://github.com/Nicholas-Girard/Nvidia-Witcher-4-Forest-Demo-Installer/releases/latest/download/Forest.exe)** · [Build status](https://github.com/Nicholas-Girard/Nvidia-Witcher-4-Forest-Demo-Installer/actions/workflows/forest-release.yml) · [Releases and checksums](https://github.com/Nicholas-Girard/Nvidia-Witcher-4-Forest-Demo-Installer/releases)

The download becomes available after the first successful release.

An unofficial launcher for NVIDIA's [DirectX 12](https://github.com/nvpro-samples/dx12_forest_ray_tracing) and [Vulkan](https://github.com/nvpro-samples/vk_forest_ray_tracing) forest research samples. This package contains no Witcher game content and has no affiliation with CD Projekt.

## Run the demo

1. From [Releases](https://github.com/Nicholas-Girard/Nvidia-Witcher-4-Forest-Demo-Installer/releases), download **Forest.exe** when available. Keep it as your launcher. The installer is unsigned.
2. Select **DirectX 12** or **Vulkan** and click **Install and launch**. Approve the shared forest download from NVIDIA. Declining leaves the demo uninstalled.
3. Allow several minutes for the initial cache build. Close the demo to switch renderers or open **Options**. Vulkan is suggested when Windows Developer Mode is off. This checks a Windows setting only, so confirm your GPU and driver support below. Both programs are installed together and use the same scene.
4. **Options  Uninstall demo** asks for confirmation before removing both programs and everything inside the install folder, including any added files. Keep personal files elsewhere. Delete the standalone launcher separately if desired.

Windows 10/11 x64 with .NET Framework 4.8, a compatible NVIDIA RTX GPU and 32 GB recommended RAM. Allow roughly 12 GB free during setup. NVIDIA estimates about 4 GB of assets plus 1.4 GB of cache. Check each upstream project for exact capabilities. Vulkan requires driver 616.92+ and specific extensions. DirectX 12 requires 621.01+, Developer Mode and Resizable BAR. The launcher changes no system settings.

Files live under %LOCALAPPDATA%\NicholasGirard\ForestRTX-v1. Each program has its own runtime and license folder. The shared assets retain their own README and licenses. If setup is interrupted by a crash, check the adjacent .staging directory and temporary zip before retrying.

## Maintainers

Changes to the release workflow on main trigger a build. You can also run **Windows forest release** manually in Actions. A successful run publishes installer-v1.0.0 with Forest.exe and a SHA-256 file. Choose a new tag in the workflow before later releases.

The workflow builds the pinned upstream revisions with recursive submodules. The resulting program folders record the commit IDs in UPSTREAM.txt. Review upstream changes and SDK licensing before distribution. The Vulkan SDK is downloaded from LunarG at build time. The CI runner installs the LunarG SDK with license acceptance. Users of the finished launcher need no build SDK.

For a local build use each upstream project's Windows Release instructions and package.py with an empty output destination. Place the packaged executables directly in dist\dx12 and dist\vk with all of their companion files. Run .\installer\build.ps1 from this repository root in PowerShell. It compiles Forest.exe and runs --self-test using the embedded packages and a synthetic scene. This test does not download assets or exercise GPU rendering.

installer by nicholas-girard
