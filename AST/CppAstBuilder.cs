#nullable disable
using Antlr4.Runtime.Tree;

namespace CodeTranspiler.AST;

public class CppAstBuilder : AstBuilderBase
{
    public override Node Build(IParseTree t)
    {
        if (t is ITerminalNode) return null;

        switch (Rule(t))
        {
            // ---------- структура ----------
            case "translationUnit":
                return new ProgramNode(Collect(t));

            case "declarationseq":
            case "statementSeq":
            case "compoundStatement":
                return new BlockNode(Collect(t));

            case "functionDefinition":
            {
                var decl = Child(t, "declarator");
                string name = Find(decl, "declaratorid")?.GetText() ?? "unknown";
                var pars = new List<string>();
                var pq = Find(decl, "parametersAndQualifiers");
                if (pq != null)
                {
                    var pd = new List<IParseTree>();
                    FindAll(pq, "parameterDeclaration", pd);
                    pars.AddRange(pd.Select(p => Find(p, "declaratorid")?.GetText() ?? p.GetText()));
                }
                var body = Find(t, "compoundStatement");
                return new FunctionNode(name, pars, body == null ? new List<Node>() : Body(body));
            }

            // ---------- оператори ----------
            case "statement":
                return Build(Last(t));

            case "simpleDeclaration":
            {
                var list = new List<IParseTree>();
                FindAll(t, "initDeclarator", list);
                if (list.Count == 0) return new RawNode(t.GetText());

                var res = new List<Node>();
                foreach (var d in list)
                {
                    string name = Find(Child(d, "declarator") ?? d, "declaratorid")?.GetText() ?? d.GetChild(0).GetText();
                    var ini = Child(d, "initializer");
                    var init = ini == null ? null : Find(ini, "initializerClause");
                    res.Add(init != null ? new AssignNode(name, Build(init)) : new RawNode("declare " + name));
                }
                return new BlockNode(res);
            }

            case "expressionStatement":
                return t.ChildCount == 1 ? null : Stmt(Build(t.GetChild(0)));

            case "assignmentExpression":
                if (t.ChildCount == 3)
                    return MakeAssign(t.GetChild(0).GetText(), t.GetChild(1).GetText(), Build(t.GetChild(2)));
                return Generic(t);

            case "selectionStatement":
                if (t.GetChild(0).GetText() != "if") return new RawNode(t.GetText());
                return new IfNode(Build(t.GetChild(2)), Body(t.GetChild(4)),
                                  t.ChildCount > 6 ? Body(t.GetChild(6)) : new List<Node>());

            case "iterationStatement":
                return BuildLoop(t);

            case "jumpStatement":
                if (t.GetChild(0).GetText() == "return")
                    return new ReturnNode(t.ChildCount > 2 ? Build(t.GetChild(1)) : null);
                return new RawNode(t.GetText());

            // ---------- вирази ----------
            case "postfixExpression":
            {
                if (t.ChildCount == 1) return Build(t.GetChild(0));
                string second = t.GetChild(1).GetText();

                if (second == "(")
                {
                    var args = new List<Node>();
                    var el = Child(t, "expressionList");
                    if (el != null)
                    {
                        var cl = new List<IParseTree>();
                        FindAll(el, "initializerClause", cl);
                        args.AddRange(cl.Select(Build));
                    }
                    return new CallNode(Build(t.GetChild(0)), args);
                }
                if (second is "." or "->")
                    return new AttrNode(Build(t.GetChild(0)), Last(t).GetText());
                if (second is "++" or "--")
                    return Increment(t.GetChild(0).GetText(), second[..1]);
                return new RawNode(t.GetText());                   // індексація [] поки не підтримана
            }

            case "unaryExpression":
                if (t.ChildCount == 2 && t.GetChild(0).GetText() is "++" or "--")
                    return Increment(t.GetChild(1).GetText(), t.GetChild(0).GetText()[..1]);
                return Generic(t);

            default:
                return Generic(t);
        }
    }

    private Node BuildLoop(IParseTree t)
    {
        string kw = t.GetChild(0).GetText();

        if (kw == "while")
            return new WhileNode(Build(t.GetChild(2)), Body(Last(t)));

        if (kw == "for")
        {
            var first = t.GetChild(2);
            if (Rule(first) == "forRangeDeclaration")              // for (auto x : items)
                return new ForNode(Find(first, "declaratorid")?.GetText() ?? first.GetText(),
                                   Build(t.GetChild(4)), Body(Last(t)));

            // for (init; cond; upd) body  ->  init; while (cond) { body; upd; }
            IParseTree cond = null, upd = null;
            for (int i = 3; i < t.ChildCount - 1; i++)
            {
                var c = t.GetChild(i);
                if (Rule(c) == "condition") cond = c;
                else if (Rule(c) == "expression") upd = c;
            }
            var body = Body(Last(t));
            body.AddRange(Body(upd));
            var res = new List<Node>();
            res.AddRange(Body(first));
            res.Add(new WhileNode(cond != null ? Build(cond) : new NameNode("true"), body));
            return new BlockNode(res);
        }
        return new RawNode(t.GetText());                           // do-while поки не підтримано
    }
}