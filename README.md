# CordManager
[Download Cord Studio for Windows (English)](https://raw.githubusercontent.com/zhee-oh/CordManager/main/CordStudio-English.zip)

Install this build once for the English interface. Use Update for future skin packs.

## Cord Studio for R5 Reloaded

The desktop manager uses a signed data package. It does not download or run new executables.
The Update button downloads the complete release.cord file from the main branch.
A new package can change colors, collection names, captions and models. Layout or code changes require a new app build.

Extract the whole distribution to a writable folder. Keep Packages/release.cord next to the executable in its Packages directory. Close R5, check the LIVE folder, select your models and click Install / Apply. Miku Mic requires Kralstuff.

For updates, close R5 first and verify the selected game folder. Apply any pending checkbox changes first. Click Update. Enabled models are refreshed from the saved game configuration. New models are optional. If no game is selected, the update only refreshes the local package. Use Browse and Apply afterwards.
Clear all and Apply disables the managed models. Backups are under LIVE/CordBackups.

## Build and test on Windows

Run build.ps1 with the .NET Framework 4.x compiler installed. Create Packages and copy release.cord into it. Run verify.ps1 to exercise installation in temporary game folders. It creates local test files.
The package signature covers the catalog and mods.zip. It does not sign the Windows executable or guarantee safety. Earlier builds received unresolved antivirus detections. Do not bypass security warnings.

## Publishing data updates

On the original signing account, extract mods.zip from the ZIP payload after the 384-byte signature using the instructions in the local maintainer guide. Use the matching catalog.txt. Increment the first integer and preserve existing model IDs. The other header fields are accent, background, secondary accent and theme title. Each following line contains ID, display name, English and Russian descriptions separated by pipes. Use UTF-8. Each mod needs mod.vdf and paks/Win64 with preload.rson, rpak, starmap and starpak files.
Run publish.ps1 with PowerShell 7 from the original Windows account. The private key is held in the local Windows key store. Review and test before publishing release.cord and catalog.txt together on main. Never commit signing secrets.

