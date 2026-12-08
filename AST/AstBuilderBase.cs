#nullable disable
using Antlr4.Runtime.Tree;

namespace CodeTranspiler.AST;

public abstract class AstBuilderBase
{
    public abstract Node Build(IParseTree t);

    // ---------- пошук у дереві ----------
    protected static string Rule(IParseTree t)
    {
        string n = t.GetType().Name;
        if (n.EndsWith("Context")) n = n[..^7];
        return n.Length == 0 ? n : char.ToLower(n[0]) + n[1..];
    }

    protected static bool IsTerm(IParseTree t) => t is ITerminalNode;
    protected static IParseTree Last(IParseTree t) => t.GetChild(t.ChildCount - 1);

    protected static IParseTree Child(IParseTree t, string rule)      // прямий нащадок
    {
        for (int i = 0; i < t.ChildCount; i++)
            if (Rule(t.GetChild(i)) == rule) return t.GetChild(i);
        return null;
    }

    protected static IParseTree Find(IParseTree t, string rule)       // перший у глибину
    {
        if (t == null) return null;
        if (Rule(t) == rule) return t;
        for (int i = 0; i < t.ChildCount; i++)
        {
            var r = Find(t.GetChild(i), rule);
            if (r != null) return r;
        }
        return null;
    }

    protected static void FindAll(IParseTree t, string rule, List<IParseTree> acc)  // без вкладених
    {
        if (Rule(t) == rule) { acc.Add(t); return; }
        for (int i = 0; i < t.ChildCount; i++) FindAll(t.GetChild(i), rule, acc);
    }

    protected static IParseTree After(IParseTree t, string keyword)   // вузол одразу після ключового слова
    {
        for (int i = 0; i < t.ChildCount - 1; i++)
            if (IsTerm(t.GetChild(i)) && t.GetChild(i).GetText() == keyword) return t.GetChild(i + 1);
        return null;
    }

    // ---------- списки операторів ----------
    protected void AddStmt(List<Node> list, Node n)
    {
        if (n is BlockNode b) list.AddRange(b.Body);
        else if (n != null) list.Add(Stmt(n));
    }

    protected static Node Stmt(Node n) =>
        n is null or AssignNode or IfNode or WhileNode or ForNode or ReturnNode or BlockNode or RawNode
            ? n : new ExprStmtNode(n);

    protected List<Node> Collect(IParseTree ctx)
    {
        var list = new List<Node>();
        for (int i = 0; i < ctx.ChildCount; i++) AddStmt(list, Build(ctx.GetChild(i)));
        return list;
    }

    protected List<Node> Body(IParseTree t)
    {
        var list = new List<Node>();
        if (t != null) AddStmt(list, Build(t));
        return list;
    }

    // ---------- конструктори вузлів ----------
    protected static Node Leaf(string text)
    {
        if (text.Length == 0) return new RawNode(text);
        char c = text[0];
        if (char.IsDigit(c)) return new NumberNode(text);
        if (c == '"' || c == '\'') return new StringNode(text);
        if (char.IsLetter(c) || c == '_') return new NameNode(text);
        return new RawNode(text);
    }

    protected static Node DottedName(string text)                     // a.b.c -> AttrNode(AttrNode(a, b), c)
    {
        var parts = text.Split('.');
        Node n = Leaf(parts[0]);
        for (int i = 1; i < parts.Length; i++) n = new AttrNode(n, parts[i]);
        return n;
    }

    protected static Node MakeAssign(string target, string op, Node value) =>
        op == "=" ? new AssignNode(target, value)
                  : new AssignNode(target, new BinaryNode(op[..^1], new NameNode(target), value));

    protected static Node Increment(string target, string op) =>      // i++ -> i = i + 1
        new AssignNode(target, new BinaryNode(op, new NameNode(target), new NumberNode("1")));

    // ---------- універсальний розбір ----------
    private static readonly HashSet<string> BinOps = new()
    { "+","-","*","/","%","**","//","<<",">>",">>>","<",">","<=",">=","==","!=","===",
      "&","|","^","&&","||","and","or","is","in" };
    private static readonly HashSet<string> UnOps = new() { "-", "+", "!", "~", "not" };

    protected Node Generic(IParseTree t)
    {
        int n = t.ChildCount;
        if (n == 0) return new RawNode(t.GetText());
        if (n == 1) return IsTerm(t.GetChild(0)) ? Leaf(t.GetText()) : Build(t.GetChild(0));

        // ( вираз )
        if (n == 3 && t.GetChild(0).GetText() == "(" && t.GetChild(2).GetText() == ")")
            return Build(t.GetChild(1));

        // -x, !x
        if (n == 2 && UnOps.Contains(t.GetChild(0).GetText()) && !IsTerm(t.GetChild(1)))
            return new UnaryNode(t.GetChild(0).GetText(), Build(t.GetChild(1)));

        // a op b op c
        if (n >= 3 && n % 2 == 1)
        {
            bool ok = true;
            for (int i = 1; i < n; i += 2)
                if (!BinOps.Contains(t.GetChild(i).GetText())) { ok = false; break; }
            if (ok)
            {
                Node left = Build(t.GetChild(0));
                for (int i = 1; i + 1 < n; i += 2)
                    left = new BinaryNode(t.GetChild(i).GetText(), left, Build(t.GetChild(i + 1)));
                return left;
            }
        }
        return new RawNode(t.GetText());
    }
}