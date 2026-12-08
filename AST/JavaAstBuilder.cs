#nullable disable
using Antlr4.Runtime.Tree;

namespace CodeTranspiler.AST;

public class JavaAstBuilder : AstBuilderBase
{
    public override Node Build(IParseTree t)
    {
        if (t is ITerminalNode) return null;

        switch (Rule(t))
        {
            // ---------- структура ----------
            case "importDeclaration":
            case "packageDeclaration":
                return null;

            case "compilationUnit":
                return new ProgramNode(Collect(t));

            case "ordinaryCompilationUnit":
            case "classBody":
            case "block":
            case "blockStatements":
                return new BlockNode(Collect(t));

            case "normalClassDeclaration":            // клас "прозорий": його методи стають функціями
                return Build(Child(t, "classBody"));

            case "methodDeclaration":
            {
                var decl = Find(t, "methodDeclarator");
                var ps = new List<IParseTree>();
                FindAll(decl, "formalParameter", ps);
                var names = ps.Select(p => Find(p, "variableDeclaratorId")?.GetText() ?? Last(p).GetText()).ToList();
                var block = Find(t, "block");
                return new FunctionNode(decl.GetChild(0).GetText(), names,
                                        block == null ? new List<Node>() : Body(block));
            }

            // ---------- оператори ----------
            case "localVariableDeclarationStatement":
                return Build(t.GetChild(0));

            case "localVariableDeclaration":
            {
                var list = new List<IParseTree>();
                FindAll(t, "variableDeclarator", list);
                var res = new List<Node>();
                foreach (var d in list)
                {
                    string name = d.GetChild(0).GetText();
                    var init = Find(d, "variableInitializer");
                    res.Add(init != null ? new AssignNode(name, Build(init)) : new RawNode("declare " + name));
                }
                return new BlockNode(res);
            }

            case "expressionStatement":
                return Stmt(Build(t.GetChild(0)));

            case "assignment":
                return MakeAssign(t.GetChild(0).GetText(), t.GetChild(1).GetText(), Build(t.GetChild(2)));

            case "postIncrementExpression":
            case "postDecrementExpression":
            case "preIncrementExpression":
            case "preDecrementExpression":
            {
                string target = IsTerm(t.GetChild(0)) ? t.GetChild(1).GetText() : t.GetChild(0).GetText();
                return Increment(target, Rule(t).Contains("Increment") ? "+" : "-");
            }

            case "ifThenStatement":
            case "ifThenElseStatement":
            case "ifThenElseStatementNoShortIf":
                return new IfNode(Build(t.GetChild(2)), Body(t.GetChild(4)),
                                  t.ChildCount > 6 ? Body(t.GetChild(6)) : new List<Node>());

            case "whileStatement":
            case "whileStatementNoShortIf":
                return new WhileNode(Build(t.GetChild(2)), Body(t.GetChild(4)));

            case "basicForStatement":
            case "basicForStatementNoShortIf":
            {
                IParseTree init = null, cond = null, upd = null;
                for (int i = 0; i < t.ChildCount; i++)
                {
                    var c = t.GetChild(i);
                    switch (Rule(c))
                    {
                        case "forInit": init = c; break;
                        case "expression": cond = c; break;
                        case "forUpdate": upd = c; break;
                    }
                }
                // for(init; cond; upd) body  ->  init; while(cond) { body; upd; }
                var body = Body(Last(t));
                body.AddRange(Body(upd));
                var res = new List<Node>();
                res.AddRange(Body(init));
                res.Add(new WhileNode(cond != null ? Build(cond) : new NameNode("true"), body));
                return new BlockNode(res);
            }

            case "enhancedForStatement":
            case "enhancedForStatementNoShortIf":
            {
                var decl = t.GetChild(2);
                string v = Find(decl, "variableDeclaratorId")?.GetText() ?? decl.GetText();
                return new ForNode(v, Build(t.GetChild(4)), Body(Last(t)));
            }

            case "returnStatement":
                return new ReturnNode(t.ChildCount > 2 ? Build(t.GetChild(1)) : null);

            // ---------- вирази ----------
            case "methodInvocation":
            {
                int open = -1;
                for (int i = 0; i < t.ChildCount; i++)
                    if (IsTerm(t.GetChild(i)) && t.GetChild(i).GetText() == "(") { open = i; break; }
                if (open < 0) return new RawNode(t.GetText());

                string callee = string.Concat(Enumerable.Range(0, open).Select(i => t.GetChild(i).GetText()));
                if (callee is "System.out.println" or "System.out.print") callee = "print";

                var args = new List<Node>();
                var al = Child(t, "argumentList");
                if (al != null)
                    for (int i = 0; i < al.ChildCount; i++)
                        if (!IsTerm(al.GetChild(i))) args.Add(Build(al.GetChild(i)));
                return new CallNode(DottedName(callee), args);
            }

            case "expressionName":
            case "ambiguousName":
            case "typeName":
            case "fieldAccess":
                return DottedName(t.GetText());

            default:
                return Generic(t);
        }
    }
}