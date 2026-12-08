#nullable disable
using Antlr4.Runtime.Tree;

namespace CodeTranspiler.AST;

public class RustAstBuilder : AstBuilderBase
{
    public override Node Build(IParseTree t)
    {
        if (t is ITerminalNode) return null;

        switch (Rule(t))
        {
            // ---------- структура ----------
            case "crate":
                return new ProgramNode(Collect(t));

            case "innerAttribute":
            case "outerAttribute":
                return null;

            case "item":
            case "visItem":
            case "expressionWithBlock":
            case "expressionWithBlock_":
                return Build(Last(t));

            case "statement":
                return IsTerm(t.GetChild(0)) ? null : Build(t.GetChild(0));

            case "blockExpression":
            case "statements":
                return new BlockNode(Collect(t));

            case "function_":
            {
                string name = After(t, "fn").GetText();
                var ps = new List<IParseTree>();
                var fp = Child(t, "functionParameters");
                if (fp != null) FindAll(fp, "functionParam", ps);
                var names = ps.Select(p => Find(p, "identifier")?.GetText() ?? p.GetText()).ToList();
                var block = Child(t, "blockExpression");
                return new FunctionNode(name, names, block == null ? new List<Node>() : FnBody(block));
            }

            // ---------- оператори ----------
            case "letStatement":
            {
                var pat = After(t, "let");
                string name = Find(pat, "identifier")?.GetText() ?? pat.GetText();
                var value = After(t, "=");
                return value != null ? new AssignNode(name, Build(value)) : new RawNode("declare " + name);
            }

            case "expressionStatement":
                return Stmt(Build(t.GetChild(0)));

            case "assignmentExpression":
                return MakeAssign(t.GetChild(0).GetText(), "=", Build(t.GetChild(2)));

            case "compoundAssignmentExpression":
                return MakeAssign(t.GetChild(0).GetText(), t.GetChild(1).GetText(), Build(t.GetChild(2)));

            case "returnExpression":
                return new ReturnNode(t.ChildCount > 1 ? Build(t.GetChild(1)) : null);

            case "ifExpression":
                return new IfNode(Build(t.GetChild(1)), Body(t.GetChild(2)),
                                  t.ChildCount > 3 ? Body(t.GetChild(4)) : new List<Node>());

            case "predicateLoopExpression":
                return new WhileNode(Build(After(t, "while")), Body(Last(t)));

            case "infiniteLoopExpression":
                return new WhileNode(new NameNode("true"), Body(Last(t)));

            case "iteratorLoopExpression":
            {
                var pat = After(t, "for");
                string v = Find(pat, "identifier")?.GetText() ?? pat.GetText();
                return new ForNode(v, Build(After(t, "in")), Body(Last(t)));
            }

            // ---------- вирази ----------
            case "callExpression":
                return new CallNode(Build(t.GetChild(0)), Args(Child(t, "callParams")));

            case "methodCallExpression":
                return new CallNode(new AttrNode(Build(t.GetChild(0)), Child(t, "pathExprSegment").GetText()),
                                    Args(Child(t, "callParams")));

            case "fieldExpression":
                return new AttrNode(Build(t.GetChild(0)), Last(t).GetText());

            case "rangeExpression":                                // 0..10 -> range(0, 10)
                if (t.ChildCount == 3)
                {
                    string op = t.GetChild(1).GetText();
                    Node end = Build(t.GetChild(2));
                    if (op == "..=") end = new BinaryNode("+", end, new NumberNode("1"));
                    return new CallNode(new NameNode("range"), new List<Node> { Build(t.GetChild(0)), end });
                }
                return new RawNode(t.GetText());

            case "pathInExpression":
                return DottedName(t.GetText().Replace("::", "."));

            default:                                               // арифметика, порівняння, дужки, літерали
                return Generic(t);
        }
    }

    // тіло функції: останній вираз без `;` це неявний return
    private List<Node> FnBody(IParseTree block)
    {
        var res = new List<Node>();
        var st = Child(block, "statements");
        if (st == null) return res;

        for (int i = 0; i < st.ChildCount; i++)
        {
            var c = st.GetChild(i);
            var n = Build(c);
            bool tail = i == st.ChildCount - 1 && Rule(c) != "statement";
            if (tail && n is not (IfNode or WhileNode or ForNode or BlockNode or RawNode))
                res.Add(new ReturnNode(n));
            else
                AddStmt(res, n);
        }
        return res;
    }

    private List<Node> Args(IParseTree callParams)
    {
        var args = new List<Node>();
        if (callParams == null) return args;
        for (int i = 0; i < callParams.ChildCount; i++)
            if (!IsTerm(callParams.GetChild(i))) args.Add(Build(callParams.GetChild(i)));
        return args;
    }
}