#nullable disable
using System.Text.RegularExpressions;
using CodeTranspiler.AST;

namespace CodeTranspiler.Semantics;

public record AnalysisResult(Node Ast, List<string> Diagnostics);

public class Analyzer
{
    private const string Unknown = "unknown";

    private sealed class VarSymbol { public string Type = Unknown; public bool Pending; }
    private sealed class FuncSymbol
    {
        public int ParamCount;
        public string[] ParamTypes;
        public string ReturnType = Unknown;
    }
    private sealed class Scope
    {
        public Scope Parent;
        public bool IsFunction;
        public readonly Dictionary<string, VarSymbol> Vars = new();
    }

    private readonly Lang _lang;
    private readonly Dictionary<string, FuncSymbol> _funcs = new();
    private List<string> _diag = new();
    private Scope _scope;
    private FuncSymbol _func;
    private bool _sawReturn;

    public Analyzer(Lang lang) => _lang = lang;
    private bool Py => _lang == Lang.Python;

    // ---------- вхід ----------
    public AnalysisResult Analyze(Node root)
    {
        var program = root as ProgramNode ?? new ProgramNode(new List<Node> { root });

        foreach (var f in program.Body.OfType<FunctionNode>())
            _funcs[f.Name] = new FuncSymbol
            {
                ParamCount = f.Params.Count,
                ParamTypes = Enumerable.Repeat(Unknown, f.Params.Count).ToArray()
            };

        // кілька проходів: типи параметрів і повернення "доточуються" з викликів
        Node result = null;
        for (int pass = 0; pass < 3; pass++)
        {
            _diag = new List<string>();
            _scope = new Scope();
            result = new ProgramNode(Stmts(program.Body));
        }
        return new AnalysisResult(result, _diag);
    }

    // ---------- допоміжне ----------
    private void Warn(string msg) => _diag.Add(msg);
    private static bool IsNum(string t) => t is "int" or "double";

    private static string Unify(string a, string b)
    {
        if (a == b) return a;
        if (a == Unknown) return b;
        if (b == Unknown) return a;
        if (IsNum(a) && IsNum(b)) return "double";
        return "object";
    }

    private static bool Compatible(string a, string b) =>
        a == Unknown || b == Unknown || a == b || (IsNum(a) && IsNum(b));

    private void PushBlock() { if (!Py) _scope = new Scope { Parent = _scope }; }   // у Python блоків-областей немає
    private void PopBlock() { if (!Py) _scope = _scope.Parent; }

    private VarSymbol Resolve(string name, bool forAssign)
    {
        for (var s = _scope; s != null; s = s.Parent)
        {
            if (s.Vars.TryGetValue(name, out var v)) return v;
            if (Py && forAssign && s.IsFunction) break;     // присвоєння у функції Python створює локальну змінну
        }
        return null;
    }

    // ---------- оператори ----------
    private List<Node> Stmts(List<Node> nodes)
    {
        var res = new List<Node>();
        if (nodes == null) return res;
        foreach (var n in nodes)
        {
            var r = Stmt(n);
            if (r is BlockNode b) res.AddRange(b.Body);
            else if (r != null) res.Add(r);
        }
        return res;
    }

    private Node Stmt(Node n)
    {
        switch (n)
        {
            case FunctionNode f: return Function(f);
            case AssignNode a: return Assign(a);

            case ReturnNode r:
            {
                var v = r.Value == null ? null : Expr(r.Value);
                if (_func == null) Warn("'return' поза функцією");
                else
                {
                    _sawReturn = true;
                    _func.ReturnType = Unify(_func.ReturnType, v?.Ty ?? "void");
                }
                return new ReturnNode(v) { Ty = v?.Ty ?? "void" };
            }

            case IfNode i:
            {
                var cond = Cond(i.Cond);
                PushBlock(); var th = Stmts(i.Then); PopBlock();
                PushBlock(); var el = Stmts(i.Else); PopBlock();
                return new IfNode(cond, th, el);
            }

            case WhileNode w:
            {
                var cond = Cond(w.Cond);
                PushBlock(); var body = Stmts(w.Body); PopBlock();
                return new WhileNode(cond, body);
            }

            case ForNode f:
            {
                var it = Expr(f.Iterable);
                string elem = it is RangeNode ? "int" : Unknown;
                PushBlock();
                var existing = Resolve(f.Var, true);
                if (existing != null && Py) existing.Type = Unify(existing.Type, elem);
                else _scope.Vars[f.Var] = new VarSymbol { Type = elem };
                var body = Stmts(f.Body);
                PopBlock();
                return new ForNode(f.Var, it, body) { Ty = elem };
            }

            case ExprStmtNode e: return new ExprStmtNode(Expr(e.Expr));
            case BlockNode b: return new BlockNode(Stmts(b.Body));

            case RawNode raw when raw.Text.StartsWith("declare "):
                // оголошення без значення: тип з'ясується з першого присвоєння
                _scope.Vars[raw.Text[8..]] = new VarSymbol { Pending = true };
                return null;

            case RawNode raw:
                Warn($"Не підтримується: {raw.Text}");
                return raw;

            default:
                return new ExprStmtNode(Expr(n));
        }
    }

    private Node Function(FunctionNode f)
    {
        if (!_funcs.TryGetValue(f.Name, out var fs))
        {
            fs = new FuncSymbol { ParamCount = f.Params.Count, ParamTypes = Enumerable.Repeat(Unknown, f.Params.Count).ToArray() };
            _funcs[f.Name] = fs;
        }

        var prevScope = _scope; var prevFunc = _func; var prevSaw = _sawReturn;
        _scope = new Scope { Parent = prevScope, IsFunction = true };
        _func = fs; _sawReturn = false;

        var ps = new List<Param>();
        for (int i = 0; i < f.Params.Count; i++)
        {
            _scope.Vars[f.Params[i]] = new VarSymbol { Type = fs.ParamTypes[i] };
            ps.Add(new Param(f.Params[i], fs.ParamTypes[i]));
        }

        var body = Stmts(f.Body);
        if (!_sawReturn && fs.ReturnType == Unknown) fs.ReturnType = "void";

        _scope = prevScope; _func = prevFunc; _sawReturn = prevSaw;
        return new FuncDeclNode(f.Name, ps, fs.ReturnType, body);
    }

    private Node Assign(AssignNode a)
    {
        var v = Expr(a.Value);
        var sym = Resolve(a.Target, true);

        if (sym == null || sym.Pending)                         // перше присвоєння = оголошення
        {
            if (sym != null) { sym.Pending = false; sym.Type = v.Ty; }
            else _scope.Vars[a.Target] = new VarSymbol { Type = v.Ty };
            return new VarDeclNode(a.Target, v.Ty, v) { Ty = v.Ty };
        }

        if (!Compatible(sym.Type, v.Ty))
        {
            if (Py) sym.Type = "object";                        // у Python змінна може змінити тип
            else Warn($"Не можна присвоїти {v.Ty} змінній '{a.Target}' типу {sym.Type}");
        }
        else sym.Type = Unify(sym.Type, v.Ty);

        return new AssignNode(a.Target, v) { Ty = sym.Type };
    }

    private Node Cond(Node c)
    {
        var e = Expr(c);
        if ((e.Ty is "int" or "double") && (Py || _lang == Lang.Cpp))   // truthiness -> явне порівняння
            return new BinaryNode("!=", e, new NumberNode("0") { Ty = "int" }) { Ty = "bool" };
        if (!Py && _lang != Lang.Cpp && e.Ty != "bool" && e.Ty != Unknown)
            Warn($"Умова має бути bool, а не {e.Ty}");
        return e;
    }

    // ---------- вирази ----------
    private Node Expr(Node n)
    {
        switch (n)
        {
            case NumberNode num: return Number(num);
            case StringNode s: return new StringNode(NormalizeString(s.Value)) { Ty = "string" };
            case NameNode nm: return Name(nm);
            case UnaryNode u: return Unary(u);
            case BinaryNode b: return Binary(b);
            case CallNode c: return Call(c);
            case AttrNode at: return new AttrNode(Expr(at.Target), at.Name) { Ty = Unknown };
            case RawNode raw:
                Warn($"Не підтримується: {raw.Text}");
                return raw with { Ty = Unknown };
            default:
                return n with { Ty = Unknown };
        }
    }

    private static string NormalizeString(string s) =>
        s.Length >= 2 && s[0] == '\'' && s[^1] == '\''
            ? "\"" + s[1..^1].Replace("\"", "\\\"") + "\""
            : s;

    private Node Number(NumberNode num)
    {
        string v = num.Value.Replace("_", "");
        bool hex = v.StartsWith("0x") || v.StartsWith("0X");
        string suf = "";
        if (!hex)
        {
            var m = Regex.Match(v, @"(?i)(f32|f64|isize|usize|i\d+|u\d+|[lufd]+)$");
            if (m.Success) { suf = m.Value.ToLower(); v = v[..^m.Length]; }
        }
        bool dbl = !hex && (v.Contains('.') || v.Contains('e') || v.Contains('E') || suf.StartsWith("f") || suf == "d");
        return new NumberNode(v) { Ty = dbl ? "double" : "int" };
    }

    private Node Name(NameNode nm)
    {
        switch (nm.Name)
        {
            case "True": case "true": return new BoolNode(true) { Ty = "bool" };
            case "False": case "false": return new BoolNode(false) { Ty = "bool" };
            case "None": case "null": case "nullptr": return new NullNode { Ty = "null" };
        }
        var sym = Resolve(nm.Name, false);
        if (sym == null)
        {
            if (!_funcs.ContainsKey(nm.Name)) Warn($"Невизначене ім'я '{nm.Name}'");
            return new NameNode(nm.Name) { Ty = Unknown };
        }
        return new NameNode(nm.Name) { Ty = sym.Type };
    }

    private Node Unary(UnaryNode u)
    {
        var o = Expr(u.Operand);
        string op = u.Op == "not" ? "!" : u.Op;
        string t = op switch { "!" => "bool", "~" => "int", _ => o.Ty };
        return new UnaryNode(op, o) { Ty = t };
    }

    private Node Binary(BinaryNode b)
    {
        var l = Expr(b.Left);
        var r = Expr(b.Right);
        string op = b.Op switch { "and" => "&&", "or" => "||", "is" => "==", "is not" => "!=", _ => b.Op };
        string t;

        switch (op)
        {
            case "&&": case "||":
                t = "bool"; break;

            case "==": case "!=": case "<": case ">": case "<=": case ">=":
                if (!Compatible(l.Ty, r.Ty)) Warn($"Порівняння '{op}' між {l.Ty} і {r.Ty}");
                t = "bool"; break;

            case "+":
                if (l.Ty == "string" || r.Ty == "string")
                {
                    if (Py && !Compatible(l.Ty, r.Ty)) Warn($"Не можна додати {l.Ty} і {r.Ty}");
                    t = "string";
                }
                else t = Numeric(op, l, r);
                break;

            case "/":
                t = Numeric(op, l, r);
                if (Py && l.Ty == "int" && r.Ty == "int")       // Python: int / int = double
                {
                    l = new CastNode("double", l) { Ty = "double" };
                    t = "double";
                }
                break;

            case "-": case "*": case "%": case "//":
                t = Numeric(op, l, r); break;

            case "**":
                t = (l.Ty == "int" && r.Ty == "int") ? "int" : (IsNum(l.Ty) && IsNum(r.Ty) ? "double" : Unknown);
                break;

            case "&": case "|": case "^": case "<<": case ">>": case ">>>":
                t = "int"; break;

            default:
                t = Unknown; break;
        }
        return new BinaryNode(op, l, r) { Ty = t };
    }

    private string Numeric(string op, Node l, Node r)
    {
        if (l.Ty == Unknown || r.Ty == Unknown) return Unknown;
        if (IsNum(l.Ty) && IsNum(r.Ty)) return Unify(l.Ty, r.Ty);
        Warn($"Оператор '{op}' не застосовується до {l.Ty} і {r.Ty}");
        return Unknown;
    }

    private Node Call(CallNode c)
    {
        var args = c.Args.Select(Expr).ToList();

        if (c.Callee is NameNode nm)
        {
            switch (nm.Name)
            {
                case "print": return new PrintNode(args) { Ty = "void" };
                case "len" when args.Count == 1: return new LengthNode(args[0]) { Ty = "int" };
                case "range" when args.Count is 1 or 2:
                    return args.Count == 1
                        ? new RangeNode(new NumberNode("0") { Ty = "int" }, args[0]) { Ty = "range" }
                        : new RangeNode(args[0], args[1]) { Ty = "range" };
            }

            if (_funcs.TryGetValue(nm.Name, out var fs))
            {
                if (args.Count != fs.ParamCount)
                    Warn($"Функція '{nm.Name}' очікує {fs.ParamCount} арг., передано {args.Count}");
                for (int i = 0; i < Math.Min(args.Count, fs.ParamCount); i++)
                    fs.ParamTypes[i] = Unify(fs.ParamTypes[i], args[i].Ty);
                return new CallNode(nm with { Ty = "function" }, args) { Ty = fs.ReturnType };
            }

            Warn($"Виклик невизначеної функції '{nm.Name}'");
            return new CallNode(nm with { Ty = Unknown }, args) { Ty = Unknown };
        }
        return new CallNode(Expr(c.Callee), args) { Ty = Unknown };
    }
}