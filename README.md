# WYSIWYG Calculation Pad

An engineering worksheet for the browser and Windows. Write equations on the page, define quantities with units, and plot measured data or computed solutions. Both editors use the same C# engine on your device. The browser app runs on GitHub Pages and performs calculations and file operations locally.

**[Open Calculation Pad](https://hwlee03a.github.io/wysiwyg-calculation-pad/)** · **[User manual (English)](docs/USER_MANUAL.en.md)** · **[사용자 매뉴얼 (한국어)](docs/USER_MANUAL.ko.md)** · **[Windows app ZIP · 0.3.4](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/runs/46693213457/artifacts/15513515608)**

## What you can calculate

| Worksheet task | Example |
|---|---|
| Show a substitution or define a piecewise function | Define `load := 2 kN` and `area := 20 cm²`. Enter `load/area`, request `MPa` and enable **Show substitution** to see how the result reaches **1 MPa**. |
| Solve an equation | `solve(x**4 - 5*x**2 + 4, x)` returns **−2, −1, 1, 2**. Automatic solving uses analytic rules where available. Choose **Newton** for a nearby root or **Graph (bracketed)** to search an interval. |
| Solve a system, minimize an objective, integrate an ODE | Under **Insert**, enter the unknowns and their initial values. ODE results are a table with time in its first column. |
| Raise quantities to fractional powers | `(4 m²)**(3/2)` gives **8 m³**. `(4 m)**(3/2)` gives **8 m^(3/2)**, or **8000 cm^(3/2)** with that display unit selected. |
| Integrate and differentiate | **Insert → Integral** places the integral and its editable differential on the page. **Integral settings** offers automatic, analytic, numerical and indefinite methods. For example, `primitive(1/sqrt(1+x**2),x)` yields **asinh(x) + C**. `ndiff(x*x,x,3 m)` gives **6 m**. |
| Work with measured data | Paste a rectangular Excel range into the matrix grid or import a CSV. Plot X and Y from vectors or table columns, add Z for 3D and optionally map a fourth column to a color scale. |

The solvers work in the finite real domain. An equation system or optimization can return different local solutions for different starting points. The manuals include method selection, output interpretation and recovery from convergence errors.

## Run on Windows

Sign in to GitHub to download the Windows app ZIP. You can also find **Calculation-Pad-Windows** under **Artifacts** at the bottom of a successful run in [Windows builds](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/workflows/windows.yml), extract the whole ZIP and launch `Worksheet.Wpf.exe`. The app uses the .NET 10 Windows Desktop Runtime. The Windows .NET 10 SDK also includes the runtime.

### Build the WPF application from the source ZIP

1. Download the [main branch source ZIP](https://github.com/hwlee03a/wysiwyg-calculation-pad/archive/refs/heads/main.zip), or select **main → Code → Download ZIP** on GitHub.
2. Extract the whole archive. Open PowerShell in the extracted directory containing `WisywigMath.sln` and `NuGet.Config`.
3. With the **Windows .NET 10 SDK** installed, run each line below as a separate command. The solution restores the shared engine, WPF app and their checks from installed SDK packs.

```powershell
dotnet restore WisywigMath.sln
dotnet build WisywigMath.sln -c Release --no-restore
dotnet run --project checks/Worksheet.Checks -c Release --no-build
dotnet run --project src/windows/Worksheet.Wpf -c Release --no-build
```

The build produces `src/windows/Worksheet.Wpf/bin/Release/net10.0-windows/Worksheet.Wpf.exe`. Project references and bundled examples use paths relative to the source tree. Keep the extracted folders together.

## Source layout

| Project | Responsibility | Project reference |
|---|---|---|
| [Worksheet.Core](src/shared/Worksheet.Core) | Worksheet model, expression editing, numeric and symbolic evaluation, units, surface sampling and file formats | .NET 10 |
| [Worksheet.Wpf](src/windows/Worksheet.Wpf) | Windows editor, file dialogs, 3D viewport and printing | Worksheet.Core |
| [Worksheet.Web](src/web/Worksheet.Web) | Standalone Blazor WebAssembly worksheet editor, local file import/export, surface viewport and paginated printing | Worksheet.Core |
| [Checks](checks) | Shared engine, Windows UI/print and published browser checks | Respective project |

## Try the browser worksheet

Drag the divider beside the region editor to resize it. Use **Zoom → Custom…** for a percentage from 25 to 400. **Return to default layout** restores the sidebar width and 100% zoom.

Choose **Examples** in the toolbar to open a worksheet. The same seven worksheets are available under **Examples** in the Windows menu. Each opens as a fresh editable copy. Use **Save .wmws** to keep your changes before switching examples.

| Example | Try changing |
|---|---|
| [Pressure under load](examples/Pressure.sm) | Double the area from 20 to 40 cm². Pressure falls from 1 to 0.5 MPa. |
| [Unit conversions](examples/UnitConversions.wmws) | Raise the pump rate from 2 to 3 L/s. The 180 L tank fills in 1 minute. |
| [Equation solving](examples/EquationSolving.wmws) | Change the target area from 9 to 16. Read the equation on the left and its solutions after the arrow. Compare both algebraic roots with the positive root from Newton and bracketed searches. |
| [Integration and differentiation](examples/Calculus.wmws) | Change elapsed time from 2 to 3 s. Both integrals give 27 m of travel and the derivative gives 18 m/s². |
| [Piecewise functions](examples/PiecewiseFunctions.wmws) | Give the tension-only spring a negative extension. Its force drops to zero. |
| [Matrices and data plots](examples/MatrixDataPlots.wmws) | Edit the last survey temperature from 40 to 80. The mean rises to 35 and the XYZ plot updates its color scale. |
| [Oscillator dynamics](examples/Oscillator.wmws) | Release a 1 kg block on a 1 N/m spring. Double the release displacement from 1 to 2 m and compare the peaks and the time for one full cycle. |

- Click blank paper to place the red insertion cursor, then type an expression such as `load := 3 m`. Press **Enter** to start another expression below it. When the suggestions are open, **Enter** accepts the highlighted name first. Click a number or other part of an existing formula to edit it on the paper.
- With the red cursor on blank paper, press the arrow keys to move it in 8-pixel steps at 100% zoom. Type to start a formula at the new position.
- Click a numeric result on the paper to change its display unit. For example, enter `1 m`, click the result, type `cm` and press **Enter** to display **100 cm**. Clear the field and press **Enter** to restore automatic units.
- Both editors accept time units such as `2 hours + 30 min`. Choose `minutes` as the result unit to see **150 min**. A `year` or `yr` is 31,556,952 seconds. A `month` or `mo` is 2,629,746 seconds (one twelfth of a year).
- **Ctrl+click** toggles individual cells. Starting on blank paper, drag left to select every cell the box touches, or right to select cells fully inside it. Drag a selected cell by its handle to move the group together. **Undo** reverses the whole move.
- Use **Add note** or **Add surface** to place other elements on the worksheet.
- To fold part of a worksheet, select the first and last cells of the section with **Ctrl+click**, then choose **+ Area**. This groups the rows between them. Click the triangle beside the area title to hide or show its contents. In Windows, choose **Insert → Area…** and enter the start and end Y positions. Both editors keep hidden definitions active and save the fold state. Printing follows the visible layout.
- Warnings occupy one line below the cell description. Hover to read the complete message. In the browser, selecting the cell also shows the full warning in the right sidebar.
- In **Insert**, choose a power, scripted variable name, bracket pair or fraction style. A literal `5^3` is bitwise XOR (6). For a mathematical power (125), type **5 → ^ → Space → 3**. Existing worksheet powers reopen as powers. XOR takes signed 32-bit dimensionless integers.
- Use **Open worksheet** for local `.wmws`, `.sm` and `.smz` files, **Save .wmws** to download an editable copy, and **Print** for paginated printing or PDF. Use **Save .wmws** before closing the tab. Calculations and file contents stay on your device.

The [web workflow](https://github.com/hwlee03a/wysiwyg-calculation-pad/actions/workflows/web.yml) tests and publishes the browser app on web changes to `main`, then tests the public URL. You can also select **Run workflow** on `main` to publish the current build.

## Build the browser worksheet

From the same source root, use the .NET 10 SDK. The web project has a separate NuGet configuration for the WebAssembly build dependencies.

```sh
dotnet restore src/web/Worksheet.Web --configfile src/web/NuGet.Config
dotnet publish src/web/Worksheet.Web -c Release --no-restore -o out/web
```

Serve the generated `out/web/wwwroot` directory with a static HTTP server. For a local preview with Python:

```sh
python -m http.server 8000 --bind 127.0.0.1 --directory out/web/wwwroot
```

Open `http://127.0.0.1:8000/` and try changing the example area from 20 to 40 cm². The server delivers the app files. Expressions, units and answers stay in browser memory. The [web implementation plan](docs/WEB_IMPLEMENTATION_PLAN.md) specifies the interfaces, worksheet editor milestones, WPF compatibility checks and release checks.

## Try a calculation in the Windows editor

1. Choose **Examples → Pressure under load**. You can also use **File → Open** to open [Pressure.sm](examples/Pressure.sm). The worksheet divides a load of 2 kN by an area of 20 cm².
2. Double-click the **20**, replace it with **40**, and press **Enter**. The pressure changes from **1 MPa** to **0.5 MPa**. A second result requests kN and shows **(500/m²) · kN**. Both results refer to the same physical pressure.
3. Use **File → Save As** to save an editable `.wmws` copy. Use **File → Print / PDF** and select **Microsoft Print to PDF** to print the worksheet.

## Edit a worksheet

| Action | Control |
|---|---|
| Add an expression | Click blank paper. Type a value, a definition such as `L := 1 m`, or a function such as `p(F,A) := F/A`. Enter applies the edit. |
| Select or replace a subexpression | Click a number, operator or fraction bar. Double-click or press F2 to edit the selection. Left selects its parent, Right its first child, and Up/Down an adjacent slot. |
| Insert a power or scripted name | Choose **Insert → Power**, **Subscript (variable name)** or **Superscript and subscript (variable name)**. Their typing sequences are `^` then Space, `_` then Space, and `^_` then Space. Use Right at the end of a slot to return to the baseline. |
| Use a declared variable | Type the start of its name, move through matches with Up/Down and select with Tab or Enter. Declared names appear in brown italics. For a cube, insert **Power** after the name and type `3`. A literal `5^3` evaluates to XOR (6) and displays a yellow **BIT_OPERATION** frame. |
| Change brackets or fractions | Under **Insert → Brackets**, select parentheses, square brackets or braces. Under **Insert → Fraction**, select inline, skewed or stacked. The brackets fit their contents and the stacked bar fits the longer operand. **Math** also offers square roots and logarithms. |
| Choose a unit or constant | Type its first letters. Move with Up/Down and choose with Tab or Enter. Esc keeps the typed name as a variable. In linear input, `@m` specifies meters and `$m` specifies a variable. |
| Choose output units | Select a formula and click **Result unit**. Enter a unit or product such as `N/mm²`. Clear the field to use the default SI display. |
| Apply symbolic algebra | Select an expression and use **Math → Simplify**, **Expand**, **Factor** or **Differentiate**. Differentiation asks for the variable. The input expression remains editable. |
| Add or move a note | Click **Note**, type text, and apply with Ctrl+Enter. Drag a region by the handle on its left. Copy, paste, delete, undo and redo are in **Edit**. |
| Plot a surface | Define a two-argument function above the plot. Click **3D Surface**, enter a call such as `p(x,y)`, set the ranges and select units for X, Y and Z. Use `1` for a dimensionless axis. Select **Result unit** on the surface to change the displayed axis units. Drag to rotate, Shift-drag to pan, scroll to zoom and double-click to fit. |
| Reopen or print | Ctrl+O opens native worksheets and SMath `.sm` / `.smz` files. Ctrl+S saves the worksheet and camera in native format. Print Preview and Ctrl+P use the worksheet layout and current graph view. |

The SMath importer recalculates supported scalar expressions, including groups in formulas and requested units. A definition with no requested result or unit still supplies its value to later formulas. If an imported display unit cannot be used, the result appears in automatic units with a warning. You can choose a replacement result unit in either editor. It keeps original region XML and marks unsupported content, including matrix operations and external plug-ins. Check any worksheets used for engineering work against their SMath reference results. The [development tracker](PROGRESS.md) records the tested files and remaining acceptance checks.

## License and attribution

If you build on Calculation Pad, a link back to this repository is appreciated. [MIT License](LICENSE)
