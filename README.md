# Nour RAM Widget

A Windows desktop widget that shows battery charge, upload and download speeds, and the percentage of physical RAM in use. It starts at sign-in and stays off the taskbar.

## Install

[Download Nour RAM Widget Setup.msi](https://github.com/nourarch-boop/nour-ram-widget/raw/refs/heads/main/installer/Nour%20RAM%20Widget%20Setup.msi) and run it. Open **Nour RAM Widget** from the Start menu for the first launch. The installer sets up automatic startup for your Windows account.

Drag the widget to move it. Right-click to change transparency, choose a color theme, set individual colors, or toggle **Always on top**. The widget remembers its position and appearance.

## Build on Windows

Use 64-bit Windows with the .NET Framework 4.x compiler and WPF assemblies. From the repository root, run the following in Windows PowerShell.

```powershell
.\src\BuildOrbit.ps1
.\src\BuildWidgetInstaller.ps1
```

The application is written to `src/Nour RAM Widget.exe`. The installer is written to `build/Nour RAM Widget Setup.msi`.

To run the included checks, use an interactive Windows desktop.

```powershell
.\src\BuildOrbit.ps1 -Checks
.\src\OrbitChecks.exe
```
