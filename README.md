# WYSIWYG Calculation Pad

A Windows engineering scratchpad for placing equations, notes and 3D surfaces on a worksheet. Calculations run locally. Definitions are evaluated from top to bottom, then left to right at the same height.
Note1: Still under construction... trying to move on web version...
Note2:If you build on this project, I’d appreciate a link back to the original repository.

## Run on Windows

Download **Calculation-Pad-Windows** from a successful [Windows build](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/workflows/windows.yml), extract the whole ZIP and launch `Worksheet.Wpf.exe`. The app uses the .NET 10 Windows Desktop Runtime. The Windows .NET 10 SDK also includes the runtime.

To build from source with the Windows .NET 10 SDK, run these commands from the repository root. All application dependencies come from the installed SDK packs.

```powershell
dotnet restore WisywigMath.sln
dotnet build WisywigMath.sln -c Release --no-restore
dotnet run --project checks/Worksheet.Checks -c Release --no-build
dotnet run --project src/Worksheet.Wpf -c Release --no-build
```

## Try a calculation

1. Use **File → Open** and choose `Examples/Pressure.sm` from the extracted app, or [Pressure.sm](examples/Pressure.sm) from the source tree. The worksheet divides a load of 2 kN by an area of 20 cm².
2. Double-click the **20**, replace it with **40**, and press **Enter**. The pressure changes from **1 MPa** to **0.5 MPa**. A second result requests kN and shows **(500/m²) · kN**. Both results refer to the same physical pressure.
3. Use **File → Save As** to save an editable `.wmws` copy. Use **File → Print / PDF** and select **Microsoft Print to PDF** to print the worksheet.

## Edit a worksheet

| Action | Control |
|---|---|
| Add an expression | Click blank paper. Type a value, a definition such as `L := 1 m`, or a function such as `p(F,A) := F/A`. Enter applies the edit. |
| Select or replace a subexpression | Click a number, operator or fraction bar. Double-click or press F2 to edit the selection. Left selects its parent, Right its first child, and Up/Down an adjacent slot. |
| Change notation | Select a division, then choose **Math → Stacked fraction** or **Inline division**. The same menu inserts powers, square roots, logarithms, parentheses and braces. Use `?` for an empty slot. |
| Choose a unit or constant | Type its first letters. Move with Up/Down and choose with Tab or Enter. Esc keeps the typed name as a variable. In linear input, `@m` specifies meters and `$m` specifies a variable. |
| Choose output units | Select a formula and click **Result unit**. Enter a unit or product such as `N/mm²`. Clear the field to use the default SI display. |
| Apply symbolic algebra | Select an expression and use **Math → Simplify**, **Expand**, **Factor** or **Differentiate**. Differentiation asks for the variable. The input expression remains editable. |
| Add or move a note | Click **Note**, type text, and apply with Ctrl+Enter. Drag a region by the handle on its left. Copy, paste, delete, undo and redo are in **Edit**. |
| Plot a surface | Define a two-argument function above the plot. Click **3D Surface**, enter a call such as `p(x,y)`, set the ranges and select units for X, Y and Z. Use `1` for a dimensionless axis. Select **Result unit** on the surface to change the displayed axis units. Drag to rotate, Shift-drag to pan, scroll to zoom and double-click to fit. |
| Reopen or print | Ctrl+O opens native worksheets and SMath `.sm` / `.smz` files. Ctrl+S saves the worksheet and camera in native format. Print Preview and Ctrl+P use the worksheet layout and current graph view. |

The SMath importer recalculates supported scalar expressions. It keeps original region XML and marks unsupported content, including matrix operations and external plug-ins. Check any worksheets used for engineering work against their SMath reference results. The [development tracker](PROGRESS.md) records the tested files and remaining acceptance checks.
