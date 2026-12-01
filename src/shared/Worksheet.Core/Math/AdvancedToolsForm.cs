namespace Worksheet.Core;

// The two worksheet editors generate ordinary expression nodes from identical fields.
public sealed class AdvancedToolsForm
{
    public sealed record Field(string Label, string Default, bool Vector = false);
    public sealed record Method(string Label, string Call, params Field[] Fields);
    public sealed record Tool(string Label, params Method[] Methods);
    public sealed class Branch(string condition, string value)
    {
        public string Condition { get; set; } = condition;
        public string Value { get; set; } = value;
    }
    public static readonly Tool[] Tools =
    [
        new("Integral",
            new("Automatic", "integral", new("Integrand", "x"), new("Variable", "x"), new("Lower limit", "0"), new("Upper limit", "1")),
            new("Numerical quadrature", "quad", new("Integrand", "x"), new("Variable", "x"), new("Lower limit", "0"), new("Upper limit", "1")),
            new("Analytic", "exactint", new("Integrand", "x"), new("Variable", "x"), new("Lower limit", "0"), new("Upper limit", "1")),
            new("Indefinite", "primitive", new("Integrand", "x"), new("Variable", "x"))),
        new("Piecewise", new Method("Cases", "piecewise", new Field("Otherwise", "0"))),
        new("Equation solver",
            new("Automatic", "solve", new("Residual or equation", "x*x-2"), new("Variable", "x"), new("Initial guess", "1")),
            new("Newton", "newton", new("Residual or equation", "x*x-2"), new("Variable", "x"), new("Initial guess", "1")),
            new("Graph (bracketed)", "bracket", new("Residual or equation", "x*x-2"), new("Variable", "x"), new("Lower bound", "0"), new("Upper bound", "2"))),
        new("Equation system", new Method("Linear or multivariate Newton", "system", new("Residuals", "x+y-3, x-y-1", true), new("Variables", "x, y", true), new("Initial values", "0, 0", true))),
        new("Constrained minimization", new Method("Constrained minimum", "minimize", new("Objective", "(x-2)**2"), new("Variables", "x", true), new("Initial values", "1", true), new("Lower bounds", "0", true), new("Upper bounds", "3", true), new("Inequalities (g ≥ 0)", "", true), new("Equality residuals", "", true))),
        new("ODE", new Method("Initial-value problem", "ode", new("Derivatives", "y", true), new("Independent variable", "t"), new("State variables", "y", true), new("Initial values", "1", true), new("Start", "0"), new("End", "1"), new("Steps", "100"))),
        new("Numeric derivative", new Method("Numerical differentiation", "ndiff", new("Expression to differentiate", "x*x"), new("Variable", "x"), new("Evaluation point", "2")))
    ];

    public Tool Operation { get; }
    public Method Selected { get; private set; }
    public Dictionary<string, string> Values { get; } = new();
    public List<Branch> Branches { get; } = [];
    public string FunctionDefinition { get; set; } = "";

    public static int[] FindTarget(Expr formula, int[] selection, Tool operation)
    {
        // Opening tool settings from a selected bound, case, or variable edits its containing call.
        for (int length = selection.Length; length >= 0; length--)
        {
            var target = selection[..length];
            var node = ExpressionEdit.At(formula, target);
            if (node.Op != "call" || !operation.Methods.Any(m => m.Call == node.Text)) continue;
            if (node.Text == "piecewise" && target.Length > 0 && target[^1] == 1 &&
                ExpressionEdit.At(formula, target[..^1]) is { Op: ":=", A.Op: "call" }) return target[..^1];
            return target;
        }
        return selection;
    }

    public AdvancedToolsForm(Tool operation, Expr selected)
    {
        Operation = operation;
        var target = selected;
        if (operation.Label == "Piecewise" && selected.Op == ":=" && selected.B.Op == "call" && selected.B.Text == "piecewise")
        {
            FunctionDefinition = selected.A.Source();
            target = selected.B;
        }
        Selected = operation.Methods.FirstOrDefault(m => target.Op == "call" && m.Call == target.Text) ?? operation.Methods[0];
        SetMethod(Selected);
        if (Selected.Call == "piecewise")
        {
            if (target.Op == "call" && target.Text == "piecewise" && target.Args.Length >= 3 && target.Args.Length % 2 == 1)
            {
                for (int i = 0; i + 1 < target.Args.Length; i += 2)
                    Branches.Add(new(target.Args[i].Source(), target.Args[i + 1].Source()));
                Values["Otherwise"] = target.Args[^1].Source();
            }
            else Branches.Add(new("x < 0", "-x"));
        }
        else if (target.Op == "call" && Selected.Call == target.Text)
        {
            for (int i = 0; i < Math.Min(Selected.Fields.Length, target.Args.Length); i++)
            {
                Field field = Selected.Fields[i];
                Expr value = target.Args[i];
                Values[field.Label] = field.Vector && value.Op == "call" && value.Text == "vec"
                    ? string.Join(", ", value.Args.Select(a => a.Source())) : value.Source();
            }
        }
        else if (target.Op != "hole" && !Selected.Fields[0].Vector) Values[Selected.Fields[0].Label] = target.Source();
    }

    public void SetMethod(Method method)
    {
        Selected = method;
        foreach (var field in method.Fields) Values.TryAdd(field.Label, field.Default);
    }

    public Expr Build()
    {
        Expr Read(string text) => FormulaParser.ParseInteractive(string.IsNullOrWhiteSpace(text) ? "?" : text);
        if (Selected.Call == "piecewise")
        {
            var parts = Branches.SelectMany(row => new[] { Read(row.Condition), Read(row.Value) }).Append(Read(Values["Otherwise"])).ToArray();
            var piece = new Expr("call", "piecewise", parts);
            if (string.IsNullOrWhiteSpace(FunctionDefinition)) return piece;
            Expr lhs = Read(FunctionDefinition);
            if (lhs.Op != "call" || lhs.Args.Any(a => a.Op is not ("variable" or "name")))
                throw new MathError("Enter a function name and parameter names, for example f(x).");
            return Expr.Bin(":=", lhs, piece);
        }
        var fields = Selected.Fields.AsEnumerable();
        if (Selected.Call == "solve" && string.IsNullOrWhiteSpace(Values["Initial guess"])) fields = fields.Take(2);
        return new Expr("call", Selected.Call, fields.Select(f => f.Vector
            ? FormulaParser.ParseInteractive("vec(" + Values[f.Label] + ")") : Read(Values[f.Label])).ToArray());
    }

    public static Expr IntegralTemplate(Expr integrand)
    {
        var hole = new Expr("hole", "?");
        return new("call", "integral", integrand, hole, hole, hole);
    }

    public static string? SolverHint(Expr node, string? error = null)
    {
        if (error is "No real solution." or "Every real value satisfies this equation.") return null;
        if (node.Op == "call")
        {
            if (node.Text is "solve" or "newton") return "Try a different initial guess, or choose Graph (bracketed) with lower and upper bounds.";
            if (node.Text == "bracket") return "Choose bounds that enclose a root, or switch to Newton and enter an initial guess.";
            if (node.Text == "system") return "Adjust the initial values and check that each unknown has an independent equation.";
            if (node.Text == "minimize") return "Check the bounds and constraints, then try a different initial point.";
            if (node.Text == "ode") return "Check the starting state and try a shorter interval or more steps.";
        }
        foreach (var child in node.Args)
            if (SolverHint(child) is { } hint) return hint;
        return null;
    }
}
