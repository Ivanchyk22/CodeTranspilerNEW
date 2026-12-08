#nullable disable
using System.Text;
using CodeTranspiler.AST;

namespace CodeTranspiler.Generators;

public static class CSharpGenerator
{
    public static string Generate(Node root)
    {
        var body = ((ProgramNode)root).Body;
        var sb = new StringBuilder();
        sb.AppendLine("using System;");
        sb.AppendLine("using System.Linq;");
        sb.AppendLine();
        sb.AppendLine("public static class Program");
        sb.AppendLine("{");

        foreach (var f in body.OfType<FuncDeclNode>())
        {
            string pars = string.Join(", ", f.Params.Select(p => $"{T(p.Type)} {p.Name}"));
            sb.AppendLine($"    static {T(f.ReturnType)} {f.Name}({pars})");
            sb.AppendLine("    {");
            Block(sb, f.Body, 2);
            sb.AppendLine("    }");
            sb.AppendLine();
        }

        sb.AppendLine("    static void Main()");
        sb.AppendLine("    {");
        Block(sb, body.Where(n => n is not FuncDeclNode).ToList(), 2);
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    private static string T(string type) =>
        type is "int" or "double" or "string" or "bool" or "void" ? type : "dynamic";

    private static void Block(StringBuilder sb, List<Node> nodes, int d)
    {
        foreach (var n in nodes) Stmt(sb, n, d);
    }

    private static void Stmt(StringBuilder sb, Node n, int d)
    {
        string pad = new(' ', d * 4);
        switch (n)
        {
            case VarDeclNode v:
                sb.AppendLine($"{pad}{T(v.Type)} {v.Name} = {Expr(v.Value)};"); break;
            case AssignNode a:
                sb.AppendLine($"{pad}{a.Target} = {Expr(a.Value)};"); break;
            case ReturnNode r:
                sb.AppendLine(r.Value == null ? $"{pad}return;" : $"{pad}return {Expr(r.Value)};"); break;
            case ExprStmtNode e:
                sb.AppendLine($"{pad}{Expr(e.Expr)};"); break;

            case IfNode i:
                sb.AppendLine($"{pad}if ({Expr(i.Cond)})");
                Open(sb, pad); Block(sb, i.Then, d + 1); Close(sb, pad);
                Else(sb, i.Else, d);
                break;

            case WhileNode w:
                sb.AppendLine($"{pad}while ({Expr(w.Cond)})");
                Open(sb, pad); Block(sb, w.Body, d + 1); Close(sb, pad);
                break;

            case ForNode f:
                if (f.Iterable is RangeNode rg)
                    sb.AppendLine($"{pad}for (int {f.Var} = {Expr(rg.Start)}; {f.Var} < {Expr(rg.End)}; {f.Var}++)");
                else
                    sb.AppendLine($"{pad}foreach (var {f.Var} in {Expr(f.Iterable)})");
                Open(sb, pad); Block(sb, f.Body, d + 1); Close(sb, pad);
                break;

            default:
                sb.AppendLine($"{pad}// TODO: {n.GetType().Name}"); break;
        }
    }

    private static void Open(StringBuilder sb, string pad) => sb.AppendLine($"{pad}{{");
    private static void Close(StringBuilder sb, string pad) => sb.AppendLine($"{pad}}}");

    private static void Else(StringBuilder sb, List<Node> els, int d)
    {
        if (els == null || els.Count == 0) return;
        string pad = new(' ', d * 4);

        if (els.Count == 1 && els[0] is IfNode elif)
        {
            sb.AppendLine($"{pad}else if ({Expr(elif.Cond)})");
            Open(sb, pad); Block(sb, elif.Then, d + 1); Close(sb, pad);
            Else(sb, elif.Else, d);
            return;
        }
        sb.AppendLine($"{pad}else");
        Open(sb, pad); Block(sb, els, d + 1); Close(sb, pad);
    }

    private static string Expr(Node n)
    {
        switch (n)
        {
            case NumberNode x: return x.Value;
            case StringNode s: return s.Value;
            case BoolNode bl: return bl.Value ? "true" : "false";
            case NullNode: return "null";
            case NameNode nm: return nm.Name;
            case UnaryNode u: return u.Op == "!" ? $"!({Expr(u.Operand)})" : $"({u.Op}{Expr(u.Operand)})";
            case CastNode cs: return $"(({cs.To}){Expr(cs.Value)})";
            case LengthNode ln: return $"{Expr(ln.Target)}.Length";
            case AttrNode at: return $"{Expr(at.Target)}.{at.Name}";
            case RangeNode rg:
                return $"Enumerable.Range({Expr(rg.Start)}, {Expr(rg.End)} - {Expr(rg.Start)})";

            case BinaryNode b:
            {
                string l = Expr(b.Left), r = Expr(b.Right);
                return b.Op switch
                {
                    "**" => $"Math.Pow({l}, {r})",
                    "//" => b.Ty == "int" ? $"({l} / {r})" : $"Math.Floor({l} / {r})",
                    _ => $"({l} {b.Op} {r})"
                };
            }

            case PrintNode p:
                if (p.Args.Count == 0) return "Console.WriteLine()";
                if (p.Args.Count == 1) return $"Console.WriteLine({Expr(p.Args[0])})";
                return "Console.WriteLine(string.Join(\" \", new object[] { "
                       + string.Join(", ", p.Args.Select(Expr)) + " }))";

            case CallNode c:
                return $"{Expr(c.Callee)}({string.Join(", ", c.Args.Select(Expr))})";

            case RawNode raw: return $"/* {raw.Text} */ null";
            default: return $"/* {n?.GetType().Name} */ null";
        }
    }
}