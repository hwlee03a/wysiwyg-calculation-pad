# Calculation Pad user manual

Calculation Pad is a worksheet for engineering calculations. You place definitions, results, notes and graphs on paper. Changing an input recalculates the cells that depend on it. The browser and Windows app use the same calculation engine and native worksheet files.

[한국어 사용 설명서](USER_MANUAL.ko.md) · [Open the browser worksheet](https://hwlee03a.github.io/wysiwyg-calculation-pad/) · [Windows download and setup](../README.md#run-on-windows)

## 1. Change a pressure calculation

1. Open **Examples → Pressure under load**. In the browser, **Examples** is the dropdown beside **Open worksheet**. On Windows, launch `Worksheet.Wpf.exe` and use the **Examples** menu.
2. Find the definition containing **20 cm²**. Click **20** in the browser or double-click it on Windows. Replace it with **40** and press **Enter**.
3. The 2 kN load spread across 40 cm² produces **0.5 MPa**. Choose **Undo** to restore **1 MPa**. If another result uses a different display unit, the underlying physical pressure is the same.
4. Keep an editable copy using **Save .wmws** in the browser or **File → Save As** on Windows. Open the copy in either editor to continue working.

Use the same menu to try **Unit conversions**, **Equation solving**, **Integration and differentiation**, **Piecewise functions**, **Matrices and data plots**, or **Oscillator dynamics**. The notes on each sheet give an input to change and a result to look for. Save your current worksheet before switching. Reopening an example starts with its original values. [Example guide and files](../README.md#try-the-browser-worksheet)

In **Oscillator dynamics**, pull a 1 kg block 1 m to the right on a 1 N/m spring and release it from rest. With no damping, the displacement follows `x(t) = a cos(t)`. The table tracks time, displacement and velocity. After π seconds the block is on the opposite side, and after 2π seconds it returns to its release point. Doubling the release displacement doubles the peaks and leaves the period at 2π seconds.

## 2. Write, select and move cells

Drag the divider between the paper and the right sidebar, or focus it and use the arrow keys. On narrow browser screens the editor appears below the paper. Select **Zoom → Custom…**, enter 25–400% and press **Enter**. On Windows, enter the percentage in the **Zoom** box. **Return to default layout** restores the default sidebar width and 100% zoom.

In the browser, choose **New worksheet**, click blank paper and type at the red cursor. **Enter** finishes the expression and places the cursor below it. Arrow keys move a blank-paper cursor in 8-pixel steps at 100% zoom. On Windows, click blank paper and type, or choose **Insert → Math**. Press **Enter** to apply an edit.

| Task | How to do it |
|---|---|
| Edit part of a formula | Click a number, operator, fraction bar or script. In the browser, type the replacement on the paper. Choose **Whole expression** in the inspector to replace the entire formula. On Windows, double-click or press **F2** to edit the selected part. |
| Navigate a Windows formula | Outside text entry, **Left** selects the enclosing expression, **Right** enters its first child, and **Up/Down** moves between sibling slots. |
| Move several browser cells | **Ctrl+click** toggles individual cells. Drag from blank paper toward the left to select cells touched by the rectangle, or toward the right to select cells fully inside. Drag a selected cell’s handle to move the group. **Undo** reverses the move. |
| Add explanation or fold a section | Use **+ Note** or **Insert → Note**. On Windows, **Ctrl+Enter** applies note text. In the browser, Ctrl+click the first and last cells of a section, then choose **+ Area**. On Windows, **Insert → Area** takes the start and end Y positions. The triangle folds or expands the section. Hidden definitions continue to calculate. |

## 3. Define quantities and control their display

Enter each line below in a separate cell, from top to bottom. A function uses the definitions available where it was declared. At the same height the worksheet reads from left to right, so moving a cell can change its result.

```text
load := 2 kN
area := 40 cm²
pressure(F,A) := F/A
pressure(load, area)
```

Click the numeric result on the browser paper or use **Math → Result unit** on Windows. Request `MPa` to display **0.5 MPa**. Clear the field to restore automatic units. Other examples include `1 m` displayed as **100 cm**, and `2 hours + 30 min` displayed as **150 min**. Adding `1 m + 2 s` gives a dimension warning. Hover over a warning to read the full message. An incompatible display unit can leave a valid result available in its automatic unit. [Engineering unit reference](../ENGINEERING_UNITS.md)

A dimensionless fraction can be the exponent of a quantity with units. `(4 m²)**(3/2)` gives **8 m³**. For `(4 m)**(3/2)` the unit retains the fraction, giving **8 m^(3/2)**. Enter `cm^(3/2)` in **Result unit** to display **8000 cm^(3/2)**. Square roots use the same unit rules.

| Input or control | Meaning |
|---|---|
| `:=`, autocomplete | Define a name or function. Type a prefix, move with **↑/↓**, then press **Tab** or **Enter** to accept. Declared names appear in brown italics. In linear input, `$m` refers to a variable and `@m` refers to metres. |
| Power and XOR | `5**3` gives **125**. For a raised exponent type **5**, **^**, **Space**, **3**. Typing the literal `5^3` gives bitwise XOR, **6**, and a yellow **BIT_OPERATION** frame. XOR takes signed 32-bit integers without units. |
| Name scripts | **Insert → Subscript (variable name)** or **Superscript and subscript (variable name)** adds slots that belong to the name. The typing sequences are **_ → Space** and **^ → _ → Space**. **Right** at the end of a slot returns to the baseline. |
| Brackets and fractions | Choose parentheses, square brackets or braces. Choose inline `/`, skewed `///` or stacked `//` division. The stacked bar grows with its numerator and denominator. |
| Number format | Open **Result presentation** for the cell, under **Math** on Windows. Choose **General**, **Fixed**, **Scientific** or **Engineering** and set **Digits** (0–15). Engineering notation uses a power of ten divisible by three. With `v := 2` above `v/3`, **Fixed** with 3 digits displays **0.667**. **Show substitution** shows the values substituted into the calculation. |

## 4. Work with matrices and spreadsheet data

Choose **Insert matrix** in the browser or **Insert → Matrix** on Windows. Set **Rows** and **Columns**, choose **Resize matrix**, and edit the grid on the right. Resizing keeps the upper-left overlap and fills new cells with zero. **Undo** restores the previous grid. To use a matrix elsewhere, define it in an earlier math cell. Entries are in row order, and row and column numbers start at **1**.

```text
data := matrix(3,2, 0,0, 1,2, 2,4)
at(data,2,2)
average(column(data,2))
```

Both results are **2**. `vec(1,2,3)` creates a column vector. `dot(vec(1,2),vec(3,4))` gives **11**. Use `transpose(data)` to swap rows and columns, or `rows(data)` and `columns(data)` to inspect the shape. Matrix multiplication requires compatible shapes.

- **Paste from Excel.** Copy a rectangular numeric range, select its top-left destination cell and paste. Select decimal point or decimal comma to match the copied numbers. The grid grows to fit.
- **Import or export CSV.** A comma separates fields and each line is one row. Use a decimal point in CSV and quote fields containing commas, such as `"log(8,2)"`. Blank fields become zero. Export preserves cell expressions. CSV imports are limited to 2 MB and a matrix can contain up to 10,000 cells. Use a native worksheet to keep definitions, units, plots and layout together.

## 5. Plot data and surfaces

**Data plot** draws a curve or a point cloud. In the browser choose **+ Data plot**, fill in the right sidebar, and choose **Apply plot settings**. In Windows select the plot and choose **Properties** on the toolbar. The Windows source labels are **Sample**, **Vectors**, and **Columns**. Choose the source and provide X and Y. Add Z for a spatial plot, or **Color** for a separate value mapped to the color scale.

| Source | Example |
|---|---|
| **Sample expressions in t** | Use X = `t`, Y = `sin(t)`, limits `0` and `6.283185307`, and 65 samples for one cycle. The sample count can range from 2 to 4,096. |
| **Coordinate vectors** | Enter `vec(0,1,2)` for X and `vec(0,2,4)` for Y. All selected vectors, including optional Z and Color, must have equal length. |
| **Matrix columns** | Enter `data` from section 4 as **Data matrix**, choose X column `1` and Y column `2`. The plot joins (0,0), (1,2) and (2,4) with **Line** or **Both**. Choose **Points** for separate markers. |

Drag an XYZ data plot to rotate it. In the browser you can also focus the plot, rotate with the arrow keys and restore the initial view with **Home**. On Windows double-click it to reset.

**3D Surface** samples a height over an X–Y grid. Try `x*x+y*y` on both axes from −1 to 1, with X, Y and Z units set to `1`. At 65 samples per axis the complete surface has 8,192 triangles. For a dimensional formula, match its result to the Z sample unit. Each axis can have a separate compatible display unit. Drag a surface to rotate, **Shift+drag** to pan, scroll to zoom and double-click to fit.

## 6. Use calculus and equation tools

Select a math cell and open **Insert**. Choose a tool, fill in its fields, then apply it. List fields take comma-separated expressions in matching order. **Integral** inserts a typeset integral directly on the paper. **Integral settings** lets you choose the method. The result of each example below can be checked independently.

| Tool | Try this | Expected result or limit |
|---|---|---|
| **Integral** | Integrand `x`, variable `x`, lower `0`, upper `2`. | **2**. **Automatic** uses an available primitive or numerical quadrature. **Analytic** needs a supported primitive. **Indefinite** returns a primitive with an integration constant. Use finite, dimensionally compatible bounds and a valid integrand throughout. |
| **Numeric derivative** | Expression `x*x`, variable `x`, evaluation point `3`. | Approximately **6**. A corner such as `abs(x)` at zero has no ordinary derivative. For an expression in symbols, use **Differentiate**. **Simplify**, **Expand** and **Factor** are also available for supported expressions. |
| **Piecewise** | Name the function `clip(x)`. Set `x < 0` to `-x`, add `x < 5` with value `x`, then set **Otherwise** to `5`. | The first matching branch wins. You can also enter an interval such as `0 <= x < 5`. In a lower cell, `clip(-3)+clip(4)+clip(7)` gives **12**. |
| **Equation solver** | Use the residual `x*x-9` for `x`. Choose **Automatic**. | Real roots **−3, 3**. Automatic handles supported polynomials through degree four. **Newton** seeks one root near a guess. **Graph (bracketed)** searches a finite increasing interval. For a failed search, change the guess or narrow the interval around the crossing. |
| **Equation system** | Residuals `x+y-3, x-y-1`, variables `x, y`, initial values `0, 0`. | Solution **(2, 1)**. The system tool solves supported linear systems directly with pivoted elimination and uses damped Newton for nonlinear systems. Supply one independent equation per unknown. Nonlinear systems can have several solutions and the starting values matter. |
| **Constrained minimization** | Objective `x*x+y*y`, variables `x, y`, initial point `0, 0`, bounds `-5, -5` and `5, 5`, inequality `x+y-2`. | Minimizing point approximately **(1, 1)**. Inequalities mean expression ≥ 0 and equality residuals mean expression = 0. Leave unused constraint lists blank. This is a local search. |
| **ODE** | Derivatives `v, -x`, time variable `t`, state variables `x, v`, initial values `1, 0`, start `0`, end `3.141592653589793`, steps `12`. | A table of 13 rows with columns **t, x, v**. The last state is approximately **(−1, 0)**. Steps sets output intervals. Integration adapts its internal step size. |

On the paper, **Solve equation** shows the equation with the unknown and method underneath. A residual such as `x*x-9` is shown equal to zero. Follow the arrow to **Solution**. Several real roots appear together in braces. Click the starting guess or either end of the interval to edit it. [View the three solver layouts](images/equation-solver.png)

Large matrix results show a preview. To inspect the oscillator’s final state, enter the following definition in a math cell. In a cell below it, `at(trajectory,13,2)` gives approximately −1 and `at(trajectory,13,3)` approximately 0. You can also select `trajectory` as a **Matrix columns** plot source with X column 1 and Y column 2.

```text
trajectory := ode(vec(v,-x), t, vec(x,v), vec(1,0), 0, 3.141592653589793, 12)
```

The equation solver, system, minimizer and ODE tools use real, dimensionless inputs. For a dimensional model, choose reference units and express all coefficients and coordinates in those units before entering the problem. Systems accept up to 32 unknowns. ODE output also needs to fit the worksheet matrix limit. A failed convergence check, singular system or invalid domain appears as a diagnostic on the cell.

## 7. Save, reopen and print

- **Browser.** **Open worksheet** reads a local file. **Save .wmws** downloads the current sheet. Save before closing or reloading the tab. Once the app has loaded, you can continue calculating offline in that tab. **Print** opens the browser print dialog. Choose a printer or **Save as PDF**.
- **Windows.** Use **Ctrl+O** to open, **Ctrl+S** to save and **Ctrl+P** to print. **File → Page Setup** and **Print Preview** let you inspect the pages. Choose **Microsoft Print to PDF** for a PDF copy.
- **SMath exchange.** Open `.sm` or `.smz` files and save your changes as `.wmws`. The importer recalculates supported expressions. Inspect warning cells and compare important imported results with the original SMath worksheet, especially where plug-ins or unsupported regions were used. Both hosts print the visible layout, including the current surface view and expanded areas. Keep the `.wmws` alongside a PDF for further editing.

## Worked examples for ranges, solvers and integrals

Each line below is a complete math cell. Powers in linear input use `**`. **Insert → Greek letters** places a Greek symbol in an expression.

| Input | What to read from the result |
|---|---|
| `q := range(1,5,2)` | Column vector containing 1, 3, 5. Arguments are start, end and step. Use `map(f,q)` to evaluate a one-argument function at each point. |
| `solve(x**4 - 5*x**2 + 4, x)` | Four distinct real roots, −2, −1, 1, 2, in ascending order. A single root is a scalar. |
| `exactint(x**2,x,0,1)` | The analytic integral displays **1/3** in default General format. With `quad(x**2,x,0,1)` you get a numerical approximation. |
| `primitive(x*cos(x**2),x)` | Substitution gives a primitive equivalent to ½ sin(x²) + C. |
| `exactint(x*sin(x),x,0,π)` | Integration by parts gives π (approximately **3.14159**). |
| `primitive(1/sqrt(1+x**2),x)` | The result is **asinh(x) + C**, where asinh is the inverse hyperbolic sine. |
| `exactint(1/(x**2-1),x,2,3)` | On this interval the result is ½ ln(3/2), approximately **0.202733**. Integrating from 0 to 2 crosses a pole at 1 and gives a cell error. |
| `exactint(x**3*ln(1+x),x,0,1)` | Integration by parts gives 7/48, displayed as **≈ 0.145833**. |
| `integral(exp(-x**2),x,0,1)` | Automatic quadrature gives approximately **0.746824**. |

A minimizing cell displays the minimizing coordinates in variable order and the objective value at that point. For plots, select **Viridis**, **Heat** or **CoolWarm** under **Color scale**. The bar shows the minimum and maximum of the color data. To reuse a result in another program, select its matrix and use **Export values (SI CSV)**. Each field contains its numerical value in SI or base information units. **Export CSV** in the editable grid retains the cell expressions.

The analytic rules cover polynomial and exponential forms, affine substitutions, matched inner derivatives, inverse trigonometric kernels, trigonometric powers and repeated integration by parts for supported products. For a polynomial multiplied by ln(a·x+b), the shifted-log rule accepts polynomial degrees up to 12 and a nonzero slope a, on intervals where a·x+b is positive. Indefinite integration shows an error when the engine has no applicable rule. Numerical integration accepts finite intervals with finite integrand values, and checks convergence. [Substitution](https://openstax.org/books/calculus-volume-2/pages/1-5-substitution) · [Integration by parts](https://openstax.org/books/calculus-volume-2/pages/3-1-integration-by-parts) · [Gaussian integral reference](https://dlmf.nist.gov/7.2#E1)
