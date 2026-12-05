# Installer

From the repository root, run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\installer\prepare.ps1
```

The execution-policy override applies only to this PowerShell process. The
script publishes the x64, x86, and ARM64 builds and stages all installer
inputs under `installer\payload`.

Then compile it from the repository root with Inno Setup Compiler (ISCC):

```powershell
ISCC.exe .\installer\AmongUsModManager.iss
```

The setup executable is written to `installer\output`. The architecture
matching the current system is preselected, and the user can choose another
compatible build on the additional-tasks page.
