# AhBi_WimToolkit Windows Release Guide

## Platform and privacy scope

AhBi_WimToolkit is a Windows-only WinForms/.NET Framework application that relies on Windows DISM and deployment APIs. Android APK and iOS packages are not supported or built.

The official source and release target is `https://github.com/ahbiyout-all/AhBi_WimToolkit`. Push a version tag only after the matching source and patch notes are published to that repository.

The application checks the public GitHub Releases API for version metadata over outbound HTTPS only. It does not open a listening port, accept inbound connections, or require an inbound firewall exception. The installer intentionally creates no firewall rules; no inbound exception is needed for local image-management features or the outbound release check.

The update prompt links to the release page and does not download or execute an installer automatically. Users review and run the setup file themselves.

## Image Index selection

Single-index apply, convert/extract, and WIM mount operations require an Index queried from the current source file. The UI displays the Index number with its image name, invalidates the selection when the source path changes, and blocks execution after query failures or empty results. Convert/export can still explicitly select `all` where the underlying operation supports it. The generated WinPE apply helper displays the image list, requires a numeric Index, and verifies that Index with DISM before applying.

Single-file merge, convert/extract, and optimization outputs are built to a uniquely named temporary image beside the destination, then promoted only after DISM succeeds. If the destination changed during processing, the replacement is stopped; a failed or cancelled operation removes only its temporary output. Split and batch output sets are never pre-deleted: collisions use a unique new name, and split-set matching considers only the exact base name with numeric SWM suffixes. Checksum generation targets only that exact set and does not overwrite an existing checksum file. Before ISO-to-USB copy, the app lists same-path conflicts and confirms which existing files will be overwritten.

## USB install helper preflight and copy verification

The USB helper resolves the selected output folder to its volume and displays the drive root, volume label, removable-drive type, filesystem, capacity, and free space. It refuses fixed/internal (including USB media that Windows reports as fixed), network, non-ready, and unsupported filesystem targets, and also refuses the volume containing the running Windows installation. The app does not format or partition the USB. FAT32 and NTFS are accepted; FAT32 rejects any copied single file larger than 4 GiB, and NTFS requires a separate firmware compatibility confirmation because some UEFI firmware cannot boot NTFS directly.

ISO copy and one-stop creation first require `setup.exe`, `sources\boot.wim`, an `install.wim` or `install.esd`, `bootmgr`, and an EFI `.efi` bootloader under `efi\boot`. They calculate the files-to-copy size and check free space before writing. Same-path conflicts are listed before explicit overwrite confirmation; unrelated files are not removed. Immediately before copying, the drive type, filesystem, and free space are checked again to guard against a changed drive-letter target.

After copying, the app reports files present before, files copied, files present after, and the number of copied files whose SHA-256 matched the source. It checks the required setup/boot files are present and reports copy/hash failures as failures, not success. The one-stop flow then retains its existing split-output checksum generation and verification. A copy failure may leave already copied files on the target; unrelated files are preserved, and any same-path overwrite was shown and confirmed before the operation.

The WIM Apply dialog sizes itself to the current display work area and keeps overflow options vertically scrollable. Windows and boot-file targets are separate local-partition dropdowns showing drive letter, volume label, disk/partition numbers, filesystem, size, and UEFI ESP/MBR Active role where available. ApplyDir defaults to the selected volume root; a safe NTFS default avoids the running Windows volume and system disk where possible. Failed inventory queries, missing/stale selections, non-local or mismatched paths, and an unavailable image Index block Apply. Reload is available after query failure. Custom subdirectories, system/boot-disk partitions, and the running Windows volume require a confirmation naming the actual path and risk; overlap with the active Windows directory remains blocked. The target selectors resize their dropdown width with the dialog. The selected image's name/edition, description, Windows version, and architecture are shown when DISM provides them.

The partition dropdowns use blue for UEFI ESP, orange for compatible BIOS/MBR Active entries, and gray for ordinary or boot-mode-incompatible entries. A selected item receives a stronger theme-aware background and outline, with a Korean/English legend. Empty or failed partition inventory is shown with a high-contrast warning while the Reload action remains available. These are visual cues only; they do not change target validation or confirmation behavior.

Formatting the Windows Apply target is optional and unchecked by default. It requires explicitly selecting NTFS and a separate final confirmation that names the exact disk, partition, and volume and warns that all existing data will be permanently erased. The app refreshes and validates the target immediately before formatting, formats only that selected Windows data partition, and verifies NTFS before starting DISM Apply. EFI System, MBR Active, the running Windows volume, the current system/boot disk, unknown partition/filesystem types, and non-root paths are blocked; the separate boot target is never formatted. A format failure stops Apply, and an Apply failure or cancellation after successful formatting states that the old data is already erased. No real format or Apply operation was run during the fixture checks.

## Main-tab partition initialization

The main tab's destructive disk initializer replaces the older WIM Apply modal helper and has no default target selection. It inventories disk identity, bus, capacity, current layout, partition fingerprints, and volume drive letters/labels. Its compact disk row shows evidence-based partition roles in actual number order; selected details retain the numbers and classification evidence. It does not show the generated DiskPart script, but still builds and validates it immediately before execution after a final confirmation and fresh inventory check. The current Windows/system/boot disk, offline/read-only/clustered/dynamic disks, unknown identity or bus, unsupported sector sizes, and incomplete partition inventories are blocked. Per-disk partition query failures remain visible as blocked entries. Removable media is blocked when its external connection type is unknown. A recognized USB/SD/IEEE 1394 disk is selectable only after explicit external-disk opt-in and a stronger final warning.

Disk readiness parses all reported `OperationalStatus` values instead of requiring a one-element status array: recognized benign `Online`/`OK` combinations are accepted, while offline, error, and unknown states fail closed, and `HealthStatus` must independently be `Healthy`. The selector shows a concise disk number/model/capacity/bus/layout label; full status and the exact blocking reason wrap below it. On small viewports, the preset and disk selector remain near the top and the preview, confirmation, and result log are reachable through vertical scrolling.

The initializer has four presets. Standard UEFI/GPT creates a FAT32 ESP using Microsoft's 200 MB minimum for 512/512e or 300 MB for 4Kn, a separate unformatted 16 MB MSR, and a Windows NTFS partition using remaining space. Recommended UEFI/GPT uses a 500 MB ESP (tool recommendation, not a Microsoft minimum). Standard BIOS/MBR creates a 100 MB active NTFS system partition (Microsoft minimum); recommended BIOS/MBR uses the tool's 500 MB recommendation. Both create a separate Windows NTFS partition. See [UEFI/GPT guidance](https://learn.microsoft.com/ko-kr/windows-hardware/manufacture/desktop/configure-uefigpt-based-hard-drive-partitions?view=windows-11) and [BIOS/MBR guidance](https://learn.microsoft.com/ko-kr/windows-hardware/manufacture/desktop/configure-biosmbr-based-hard-drive-partitions?view=windows-11). No WinRE or recovery partition is created. The tool does not add drive letters.

The disk dropdown and a separate number dropdown are synchronized by actual disk number, not assumed list position; missing numbers cannot be selected. Before any DiskPart process starts, the app refreshes and compares the selected disk identity, partition fingerprint, and volume summary. A final modal OK/Cancel confirmation names the exact disk/model/capacity, current partition style and volumes, selected preset structure, and data-loss warning. Cancel starts no command. The inventory is checked again immediately before launch. After execution, the app re-queries the disk and verifies partition roles, filesystems, and sizes. It never automatically retries; if execution or verification fails, the disk may be partially changed and must be inspected manually. Fixture tests use synthetic inventory rows and generated command text only; no DiskPart or physical disk operation was performed.

The separate boot-target owner-drawn combo now uses a 28 px row/control height. The role legend, boot-summary, and boot-configuration notice below it wrap within measured heights and trigger a reflow of the remaining Image Index/options rows. Resize and narrow-window layouts extend the scroll range so the complete notice and lower controls remain reachable. Safety validation and boot confirmations are unchanged.

The advanced autounattend XML editor gives the product-key description enough width and height and keeps the plaintext-secret notice above the target/driver row. This prevents the description or notice from covering the driver-path field.

The main window can be resized/maximized within the display work area; its header controls move to a second row when narrow. Tab pages wrap fixed-height labels to the current language and expose scrollbars when their content exceeds the viewport. Custom dialogs use a shared work-area-aware resizable layout, expanding wrapped labels and moving following controls to keep text and actions reachable.

WIM Optimize queries the source image indexes, then exports each numeric index to one staged destination. `/Compress:max` is used only when creating the destination; later exports reuse the same WIM. The final output replaces an existing optimized image only after the full sequence succeeds, and failure/cancellation removes the temporary file. The Microsoft [DISM Export-Image reference](https://learn.microsoft.com/en-us/windows-hardware/manufacture/desktop/dism-image-management-command-line-options-s14?view=windows-11) documents the required image index/name and compression option behavior.

## Failed WIM unmounts

On `/Commit` or `/Discard` failure, the app records the DISM output and HRESULT, then makes one read-only `/Get-MountedWimInfo` query and captures mount-folder, elevation, configured `/ScratchDir`, and recent DISM log status. Exit code `-1052638953` is HRESULT `0xC1420117`; DISM describes it as the mount directory not being completely unmounted, usually because an application still has files open there. The code does not identify the process or confirm the final mount state. Close likely users of the mount (Explorer, terminals with that working directory, editors, sync/backup/indexing apps) normally, then inspect the status and log. It never retries the failed unmount or invokes `/Cleanup-Wim` automatically. Do not assume a failed `/Discard` removed the mount or discarded changes. Keep the mount directory intact; choose commit versus discard deliberately, since commit preserves changes and discard loses them. Controlled folder access is an additional possibility only when Windows Security records a `Dism.exe` block. Scratch-space/access and elevation are reported separately, not asserted as this HRESULT's cause.

## Mount status and VHDX safe test

The Mount tab's read-only status view queries `DISM /Get-MountedWimInfo` and shows mount directory, source WIM, Index, read/write mode, and state together with raw output. It does not retry commit/discard, run `/Cleanup-Wim`, or change a mounted image.

The VHDX test accepts only a new `.vhdx` path on a ready local fixed NTFS volume, requires an administrator token and the Hyper-V VHD PowerShell cmdlets, and checks that the attached disk is a file-backed virtual RAW disk before initializing it. It then creates GPT/NTFS, writes a marker file, and detaches the image. Existing files are never overwritten; the generated VHDX is preserved on success and failure. On a failure it attempts detach only after identifying the specific file-backed virtual disk and never deletes the file. The UI disables cancellation while disk operations are in progress to avoid abandoning an attached image.

## Operation preflight and installer checksum

Before supported image operations, the app checks destination path and volume information, free space, required NTFS targets, selected Index, and applicable firmware/partition choices. Unknown space estimates require explicit confirmation. Mounting requires an empty, unregistered mount directory. Applying into the active Windows directory is blocked; a non-empty apply target requires explicit confirmation. Split output may use FAT32 because it is divided into bounded files. When a source-based estimate reaches FAT32's 4 GiB single-file limit, the app warns and requires confirmation because compression can change the final size.

GitHub Actions computes and rechecks the setup installer's SHA-256, includes it in the Release description, and uploads only the installer. After downloading, verify it with:

```powershell
Get-FileHash .\AhBi_WimToolkit-Setup-v1.20.0.exe -Algorithm SHA256
```

Compare the result with the `Installer SHA-256` value in the Release description. No checksum sidecar is uploaded.

## Versioning and build

1. Add the new semantic version as the first versioned heading in `docs/patch_notes.md`; this is the single source of truth for the release version.
2. Run `build-v5-auto.bat`. It generates assembly version metadata and the output filename from that heading, builds `dist\AhBi_WimToolkit-vVERSION.exe`, and opens `dist` after a successful local build. UI labels and WinPE kit version text derive from the generated assembly version. CI sets `CI=true` to suppress Explorer.
3. Run `powershell -NoProfile -File .\build-v5-portable.ps1` to build `dist\AhBi_WimToolkit-Portable-vVERSION` and its ZIP. The portable package keeps the app beside the complete wimlib directory, including x86/x64 executables and DLLs, all upstream notices, and the matching source archive. The script refuses to overwrite an existing versioned bundle.
4. Build the installer with Inno Setup 6. The installer uses a multi-file layout and includes the app, its MIT `LICENSE`, the third-party notice index, required x86/x64 wimlib binaries, unchanged upstream license notices, and corresponding source archive. It excludes local settings/logs, general documentation, and portable/generated executables. GitHub Releases continue to upload only the installer.

The setup filename and `AppVersion` use the semantic version, and the installer executable's Windows file/product version resources are emitted as `MAJOR.MINOR.PATCH.0` and `MAJOR.MINOR.PATCH`.

For a local installer build after compiling the application:

```powershell
$version = "1.20.0" # Keep this equal to the latest patch-notes heading.
ISCC.exe "/DAppVersion=$version" "/Odist\release" ".\installer\WimSplitter.iss"
```

The installer asks before replacing an existing registered installation. `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-` supports unattended installation and silently replaces an existing registration. The uninstaller only removes files installed by setup; application-generated settings and logs are not included in the installer file list.

## Answer-file generator

The `autounattend.xml` editor validates XML structure and recognized Setup passes and reports XML line/column errors. Its embedded structural checks are not the complete Microsoft unattend schema; validate against the target Windows image and architecture with Windows System Image Manager (Windows SIM) from the Windows ADK before deployment.

The setup wizard uses five steps: installation type, basic setup, optional disk template, optional Windows 11 bypass, and summary/validation/save. Step 3 permanently shows bilingual guidance that `None` adds no automatic partition setup, the disk number is used only for an automatic template, and deleting existing partitions is not performed by XML creation but may erase data when the XML is used by later Windows Setup. Template selection and wipe are default off; wipe and LabConfig choices require separate confirmation.

UEFI/GPT and Legacy BIOS/MBR templates are optional. Including `WillWipeDisk=true` can erase existing partitions on the selected Setup disk; the app asks again when generating, saving, or restoring such a file. The app creates XML only and never runs Windows Setup or edits a disk. Windows version, architecture, and locale selections provide compatibility guidance, not a guarantee.

Answer-file profiles include Enterprise, Personal, Test, and user-managed profiles. Passwords and product keys in saved profiles use current-user DPAPI; Setup answer files themselves may contain plaintext secrets. Save and restore operations warn before writing such values. LabConfig options are separate and disabled by default; an explicit preset selects only the listed TPM, RAM, and Secure Boot entries, and the UI previews their `windowsPE` keys. Current XML conflicts require confirmation before regeneration, and generation/save/USB copy retain separate risk confirmations. CPU/storage keys are not generated because current evidence does not establish their efficacy; imported instances are detected and warned as unverified. LabConfig is unsupported by Microsoft and is never automatically applied to a registry or installation.

Existing answer files are backed up before replacement. The editor offers before/after XML and a text diff, identifies the Setup passes, and supports restoring a chosen backup after the same structural and destructive-setting checks.

The answer-file generator sizes its initial and minimum dimensions against the current display work area and remains resizable/maximizable. The options panel preserves the full control layout and exposes horizontal/vertical scrolling on narrow displays. XML editing, pass status, and action buttons occupy separate rows; the action row grows when buttons wrap, while long XML lines wrap in the editor.

## Local operations, profiles, and servicing

The app stores task history and capture profiles in `%LOCALAPPDATA%\WimSplitter\local-data.xml`. Source/target paths and exclusion text are protected with Windows DPAPI for the current user; visible history uses path hashes rather than filenames or absolute paths. If the Windows user profile/key changes, protected task inputs may no longer be restorable. Running tasks are marked interrupted on startup and are never resumed automatically. Restore only repopulates inputs; the user must re-query Indexes and explicitly start after fresh preflight/confirmation.

Capture profiles include built-in `Default` and `Deployment safe` entries, and can store the new index name and optional description along with capture options. Capture queue entries also preserve these metadata values without starting automatically. Built-ins cannot be overwritten or deleted. Deployment capture performs a limited read-only risk scan and stores only summary counts; it does not prove an image is safe to deploy and does not run Sysprep or change the source.

Driver/package servicing first validates `.inf`, `.cab`, and `.msu` inputs, then obtains the relevant read-only DISM inventory before asking for confirmation. Before/after inventory output is shown in the in-app operation log. The structured local record stores only sanitized driver/package identifier fields (no source paths or user names), protected with current-user DPAPI; the operation-history viewer can decrypt and display these lists. Servicing modifies only the mounted image; `/Commit` and `/Discard` remain separate, explicit user actions. No automatic retry or `/Cleanup-Wim` is used.

Structured operation history can be filtered by state and searched. It records operation status/timestamps, duration, selected Index/engine, hashed path tokens, and SHA-256 for successful single-file outputs. It does not record source/target absolute paths or user names.

## GitHub Actions release

The `Windows release` workflow runs only for `vMAJOR.MINOR.PATCH` tags. It verifies the tag against the first versioned patch-notes heading, builds the application and Inno Setup package on `windows-latest`, then creates a release with exactly one uploaded asset: `AhBi_WimToolkit-Setup-vVERSION.exe`. GitHub's automatically provided source archives are not uploaded assets. The workflow has no Android/iOS jobs and its JavaScript checkout action uses Node 24.

## Local batch publishing and file policy

`push-to-github.bat` and its required companion `push-helper-preflight.ps1` are intentionally excluded by `.gitignore` and are not part of the GitHub payload. Keep both files together in the project folder, then run `.\push-to-github.bat`. Before proceeding, make sure Git uses the existing Git Credential Manager or GitHub CLI sign-in for an account with write access to `ahbiyout-all/AhBi_WimToolkit`; check `gh auth status` and, when using `gh`, confirm `gh repo view ahbiyout-all/AhBi_WimToolkit --json viewerPermission` reports `ADMIN`, `MAINTAIN`, or `WRITE`. The helpers store no token or credential and do not configure an email address.

The helper verifies it is at the repository root, checks that `origin` is this exact HTTPS repository and the current branch is `main`, and refuses a remote `main` that is ahead/diverged or a non-empty remote without `main`. Before building or staging anything, the companion validates existing staged paths against the explicit source/documentation/license/workflow/installer/runtime allowlist and rejects sensitive filenames or staged text containing private email, local paths, or common token/private-key patterns. It never resets or unstages files. A rejection lists the exact paths and explains how to inspect or manually unstage an individual file while preserving its working-tree copy. After that check, it builds the application and stages only the allowlist; `tests`, generated output, and both helper files remain excluded. The current local `tests` folder may remain untracked; other unexpected untracked or unstaged paths stop publishing.

Before any commit or push, the helper displays status, staged and unstaged diffs separately, and commits to be published, then requires an explicit Y/N confirmation. It revalidates the final staged paths before proceeding. If there are no staged changes, it skips committing and pushes only existing local commits—so the prepared commit is not duplicated. When a commit is needed, it reuses the latest commit's GitHub noreply address without saving it to Git configuration.

The helper never force-pushes, creates or changes a tag, or creates a GitHub Release. It pushes `main` and pushes the current patch-notes version tag only when that local tag already exists, points at `HEAD`, and does not conflict with a remote tag. If a release is intended, first review the latest patch-notes version and current `HEAD`, create the matching annotated tag yourself (for example, `git tag -a vX.Y.Z -m "AhBi_WimToolkit vX.Y.Z"`), then run the helper and confirm its preview. Without that local tag, only `main` is pushed and the Actions release workflow does not start.

After a matching version tag is pushed, the `Windows release` GitHub Actions workflow builds the installer, verifies its SHA-256, and creates the GitHub Release with the installer as its only uploaded asset. Portable bundles are not release assets. The helper does not upload an installer or claim that a Release exists; verify the completed workflow and Release on GitHub.

The intended repository payload is the C# source, root application `LICENSE`, `THIRD-PARTY-NOTICES.md`, icon, build/installer/workflow definitions, README and official documentation, and required wimlib runtime, licenses, and source archive. Local settings (`WimSplitter.ini`), logs, generated images, executables, installers, secrets, and the push helper are excluded.

The publishing helper's staging allowlist does not include `tests`; local fixture scripts therefore are not published by that helper. `.gitignore` also explicitly excludes both local publish helpers and generated/local data. AhBi_WimToolkit application source is licensed under the MIT License in the root `LICENSE`, with `Copyright (c) 2026 AhBiYout`. This applies only to the application source. Bundled wimlib and other third-party components retain their own licenses and notices, including the files under `wimlib\licenses`; the app's MIT License does not replace them.
