#nullable disable
using Antlr4.Runtime;
using Antlr4.Runtime.Tree;

namespace CodeTranspiler.AST;

public class PythonAstBuilder
{
    // "File_inputContext" -> "file_input"
    private static string Rule(IParseTree t)
    {
        string n = t.GetType().Name;
        if (n.EndsWith("Context")) n = n[..^7];
        return n.Length == 0 ? n : char.ToLower(n[0]) + n[1..];
    }

    private static bool IsTerm(IParseTree t) => t is ITerminalNode;

    private List<Node> Collect(IParseTree ctx)
    {
        var list = new List<Node>();
        for (int i = 0; i < ctx.ChildCount; i++)
        {
            var n = Build(ctx.GetChild(i));
            if (n is BlockNode b) list.AddRange(b.Body);
            else if (n != null) list.Add(n);
        }
        return list;
    }

    private List<Node> Body(IParseTree blockCtx)
    {
        var n = Build(blockCtx);
        return n is BlockNode b ? b.Body : n != null ? new List<Node> { n } : new List<Node>();
    }

    public Node Build(IParseTree t)
    {
        if (t is ITerminalNode) return null;

        switch (Rule(t))
        {
            // ---------- структура ----------
            case "file_input":
                return new ProgramNode(Collect(t));

            case "stmt":
            case "compound_stmt":
            case "simple_stmt":
                return t.ChildCount == 1 ? Build(t.GetChild(0)) : new RawNode(t.GetText());

            case "simple_stmts":
            case "block":
                return new BlockNode(Collect(t));

            case "pass_stmt":
            case "break_stmt":
            case "continue_stmt":
                return new RawNode(t.GetText());

            // ---------- оператори ----------
            case "funcdef":
            {
                string name = t.GetChild(1).GetText();
                var pars = new List<string>();
                FindParams(t.GetChild(2), pars);
                return new FunctionNode(name, pars, Body(t.GetChild(t.ChildCount - 1)));
            }

            case "return_stmt":
                return new ReturnNode(t.ChildCount > 1 ? Build(t.GetChild(1)) : null);

            case "expr_stmt":
                return BuildExprStmt(t);

            case "if_stmt":
                return BuildIf(t);

            case "while_stmt":
                return new WhileNode(Build(t.GetChild(1)), Body(t.GetChild(3)));

            case "for_stmt":
                return new ForNode(t.GetChild(1).GetText(), Build(t.GetChild(3)), Body(t.GetChild(5)));

            // ---------- вирази ----------
            case "atom":
                return BuildAtom(t);

            case "atom_expr":
                return BuildAtomExpr(t);

            default:
                return BuildGeneric(t);
        }
    }

    // ---------- statements ----------
    private Node BuildExprStmt(IParseTree t)
    {
        if (t.ChildCount == 1) return new ExprStmtNode(Build(t.GetChild(0)));

        string target = t.GetChild(0).GetText();
        var second = t.GetChild(1);

        // x = value  (також x = y = value: беремо останнє значення)
        if (IsTerm(second) && second.GetText() == "=")
            return new AssignNode(target, Build(t.GetChild(t.ChildCount - 1)));

        // x += value
        if (Rule(second) == "augassign" && t.ChildCount == 3)
        {
            string op = second.GetText();
            return new AssignNode(target,
                new BinaryNode(op[..^1], new NameNode(target), Build(t.GetChild(2))));
        }

        // x: int = 5
        if (Rule(second) == "annassign")
        {
            for (int i = 0; i < second.ChildCount; i++)
                if (second.GetChild(i).GetText() == "=" && i + 1 < second.ChildCount)
                    return new AssignNode(target, Build(second.GetChild(i + 1)));
        }
        return new RawNode(t.GetText());
    }

    private Node BuildIf(IParseTree t)
    {
        var conds = new List<Node>();
        var blocks = new List<List<Node>>();
        var elseBody = new List<Node>();

        for (int i = 0; i < t.ChildCount; i++)
        {
            string w = t.GetChild(i).GetText();
            if (IsTerm(t.GetChild(i)) && (w == "if" || w == "elif"))
            {
                conds.Add(Build(t.GetChild(i + 1)));
                blocks.Add(Body(t.GetChild(i + 3)));
            }
            else if (IsTerm(t.GetChild(i)) && w == "else")
                elseBody = Body(t.GetChild(i + 2));
        }

        Node result = null;
        for (int i = conds.Count - 1; i >= 0; i--)
        {
            result = new IfNode(conds[i], blocks[i], elseBody);
            elseBody = new List<Node> { result };
        }
        return result;
    }

    private static void FindParams(IParseTree t, List<string> result)
    {
        if (Rule(t) == "tfpdef") { result.Add(t.GetChild(0).GetText()); return; }
        for (int i = 0; i < t.ChildCount; i++) FindParams(t.GetChild(i), result);
    }

    // ---------- expressions ----------
    private Node Leaf(string text)
    {
        if (text.Length == 0) return new RawNode(text);
        char c = text[0];
        if (char.IsDigit(c)) return new NumberNode(text);
        if (c == '"' || c == '\'') return new StringNode(text);
        if (char.IsLetter(c) || c == '_') return new NameNode(text);
        return new RawNode(text);
    }

    private Node BuildAtom(IParseTree t)
    {
        if (t.ChildCount == 1)
            return t.GetChild(0) is ITerminalNode ? Leaf(t.GetText()) : Build(t.GetChild(0)) ?? Leaf(t.GetText());

        // ( expr )
        if (t.ChildCount == 3 && t.GetChild(0).GetText() == "(" && !IsTerm(t.GetChild(1)))
            return Build(t.GetChild(1));

        return new RawNode(t.GetText());   // списки, словники, кілька рядків підряд тощо
    }

    private Node BuildAtomExpr(IParseTree t)
    {
        Node node = null;
        for (int i = 0; i < t.ChildCount; i++)
        {
            var ch = t.GetChild(i);
            if (IsTerm(ch)) continue;                     // await
            string r = Rule(ch);

            if (r == "trailer")
            {
                string first = ch.GetChild(0).GetText();
                if (first == "(")
                {
                    var args = new List<Node>();
                    if (ch.ChildCount == 3)
                    {
                        var arglist = ch.GetChild(1);
                        for (int k = 0; k < arglist.ChildCount; k++)
                            if (!IsTerm(arglist.GetChild(k))) args.Add(Build(arglist.GetChild(k)));
                    }
                    node = new CallNode(node, args);
                }
                else if (first == ".")
                    node = new AttrNode(node, ch.GetChild(1).GetText());
                else
                    node = new RawNode(t.GetText());      // індексація [] поки не підтримана
            }
            else node = Build(ch);
        }
        return node ?? new RawNode(t.GetText());
    }

    private Node BuildGeneric(IParseTree t)
    {
        if (t.ChildCount == 0) return new RawNode(t.GetText());
        if (t.ChildCount == 1)
            return t.GetChild(0) is ITerminalNode ? Leaf(t.GetText()) : Build(t.GetChild(0));

        // унарний: not x, -x, ~x
        if (t.ChildCount == 2 && IsTerm(t.GetChild(0)) && !IsTerm(t.GetChild(1)))
            return new UnaryNode(t.GetChild(0).GetText(), Build(t.GetChild(1)));

        // ланцюг бінарних: a op b op c
        if (t.ChildCount >= 3 && t.ChildCount % 2 == 1)
        {
            bool ok = true;
            for (int i = 1; i < t.ChildCount; i += 2)
            {
                string op = t.GetChild(i).GetText();
                if (op is "," or ":" or "=" or "if" or "else" or ";") { ok = false; break; }
            }
            if (ok)
            {
                Node left = Build(t.GetChild(0));
                for (int i = 1; i + 1 < t.ChildCount; i += 2)
                {
                    string op = t.GetChild(i).GetText()
                        .Replace("notin", "not in").Replace("isnot", "is not");
                    left = new BinaryNode(op, left, Build(t.GetChild(i + 1)));
                }
                return left;
            }
        }
        return new RawNode(t.GetText());
    }
}