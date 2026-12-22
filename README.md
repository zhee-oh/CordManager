# CordManager
[Download Cord Studio for Windows (English)](https://raw.githubusercontent.com/zhee-oh/CordManager/main/CordStudio-English.zip)

Install this build once to enable interface updates. Earlier versions still receive skins.

## Cord Studio for R5 Reloaded

The desktop manager uses a signed data package. It does not download or run new executables.
The Update button downloads the complete release.cord file from the main branch.
Update refreshes the theme, labels, list or grid layout and skins together. Changes to program logic still require a new build.

Extract the whole distribution to a writable folder. Keep Packages/release.cord next to the executable in its Packages directory. Close R5, check the LIVE folder, select your models and click Apply selection. Miku Mic requires Kralstuff.

For updates, close R5 first and verify the selected game folder. Unsaved checkbox changes stay pending. Click Update. Enabled models are refreshed from the saved game configuration. New models are optional. If no game is selected, the update only refreshes the local package. Use Browse and Apply selection afterwards.
Clear all followed by Apply selection disables the managed models. Backups are under LIVE/CordBackups.

## Build and test on Windows

Run build.ps1 with the .NET Framework 4.x compiler installed. Create Packages and copy release.cord into it. Run verify.ps1 to exercise installation in temporary game folders. It creates local test files.
The package signature covers the catalog and mods.zip. It does not sign the Windows executable or guarantee safety. Earlier builds received unresolved antivirus detections. Do not bypass security warnings.

## Publishing data updates

On the original signing account, extract mods.zip from the ZIP payload after the 384-byte signature using the instructions in the local maintainer guide. Use the matching catalog.txt. Increment the first integer and preserve existing model IDs. The other header fields are accent, background, secondary accent and theme title. Each following line contains ID, display name, English and Russian descriptions separated by pipes. Use UTF-8. Each mod needs mod.vdf and paks/Win64 with preload.rson, rpak, starmap and starpak files.
Run publish.ps1 with PowerShell 7 from the original Windows account. The private key is held in the local Windows key store. Review and test before publishing release.cord and catalog.txt together on main. Never commit signing secrets.


## Interface updates

Edit interface.txt in the signing folder. Use one key=value per line, without duplicate keys. Text values must be nonempty and at most 96 characters. Keep button labels short. Layout accepts grid or list. RowHeight accepts 48 to 84 and Gap accepts 2 to 16. Background accepts solid or gradient. Font accepts Segoe UI, Arial or Tahoma. Card and Muted use six hexadecimal digits. The theme header in catalog.txt supplies the remaining colors.

For any change, including text only, increase the catalog version and run publish.ps1 with the current mods.zip, catalog.txt and interface.txt. The signed ZIP comment carries the interface settings. Keep the two original archive entries for older apps. Test the signed package before publishing. To add a skin, append a unique catalog row and its matching folder to mods.zip. Keep existing IDs stable. Never put executables or scripts in the update.
