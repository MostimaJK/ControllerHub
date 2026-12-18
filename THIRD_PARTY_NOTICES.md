# Third-party notices

ControllerHub integration sources: GPL-3.0-or-later (COPYING). Keep corresponding sources, dependency revisions and integration patches with redistribution.

- DS4Windows: https://github.com/hbashton/DS4Windows — GPL-3.0-or-later. Credits in upstream/DS4Windows/NOTICE.txt and contributors.txt. Integration changes: input-only facade, isolated profile directory, report hook, output suppression and virtual-input admission filter.
- PRO2 Bridge: https://github.com/LeonChrome/XinHeLianSheng-Pro2-Bridge — Apache-2.0 application sources. Packet layouts inform PadPackets and feedback conversion. License: licenses/PRO2-Apache-2.0.txt.
- NS2ProCon artwork — ErenYaeger999, MIT. Preserve licenses/NS2ProCon-LICENSE.txt and docs/artwork.md.
- Transitive packages: see licenses/NUGET-PACKAGES.json for resolved versions and NuGet metadata links. Their license metadata and notices remain applicable.

This independent integration is not an official Nintendo, Sony or Microsoft application.

DualSense illustration: Al. Lopez / [Gamepad-Asset-Pack](https://github.com/AL2009man/Gamepad-Asset-Pack), MIT. See docs/artwork.md and licenses/Gamepad-Asset-Pack-LICENSE.txt for provenance and rights notes.

HidHide 1.5.230: https://github.com/nefarius/HidHide — MIT. Installer supplied separately for the compact edition; license: Backend/HidHide-LICENSE.txt. Installation is initiated only by the user; not required for offline checks.

Google Sans: Google Sans Project Authors / [google/fonts](https://github.com/google/fonts/tree/main/ofl/googlesans), SIL Open Font License 1.1. The application embeds static Regular and Bold instances generated from the pinned variable font for WPF compatibility; glyph outlines were not edited. License: licenses/GoogleSans-OFL.txt. Source revision and file hashes: DEPENDENCIES.lock.json.

Portable EXE: bundles Microsoft.NETCore.App and Microsoft.WindowsDesktop.App 10.0.14 (win-x64). Their runtime package LICENSE / THIRD-PARTY-NOTICES files are preserved under licenses/ in the extracted payload. The small launcher uses the .NET Framework already included with Windows 11; it does not install a runtime or driver.

Navigation and application icons are derived from [Lucide](https://lucide.dev/). The upstream license is included in `Web/icons/LICENSE.txt` in the application and `desktop/icons/LICENSE.txt` in the source.

## Additional components in 1.1.0

[HIDMaestro 2.4.2](https://github.com/hifihedgehog/HIDMaestro/releases/tag/v2.4.2) Core (MIT), notices in HIDMaestro/. Google Material icons, license and attribution in Web/material/.
