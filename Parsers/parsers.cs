using Antlr4.Runtime;
using Antlr4.Runtime.Tree;
using CodeTranspiler.AST;
using System.Text;

namespace CodeTranspiler;

public enum Lang { Java, Cpp, Python, Rust }

public static class ParserRunner
{
    public static string Parse(string code, Lang lang = Lang.Java)
    {
        var errors = new List<string>();
        var input = new AntlrInputStream(code);
        IParseTree tree;
        Parser parser;

        switch (lang)
        {
            case Lang.Java:
            {
                var lx = new Transpiler.Grammars.Java.Java20Lexer(input);
                var p = new Transpiler.Grammars.Java.Java20Parser(new CommonTokenStream(lx));
                Hook(lx, p, errors);
                tree = p.compilationUnit(); parser = p; break;
            }
            case Lang.Cpp:
            {
                var lx = new Transpiler.Grammars.Cpp.CPP14Lexer(input);
                var p = new Transpiler.Grammars.Cpp.CPP14Parser(new CommonTokenStream(lx));
                Hook(lx, p, errors);
                tree = p.translationUnit(); parser = p; break;
            }
            case Lang.Python:
            {
                var lx = new Transpiler.Grammars.Python.Python3Lexer(input);
                var p = new Transpiler.Grammars.Python.Python3Parser(new CommonTokenStream(lx));
                Hook(lx, p, errors);
                tree = p.file_input(); parser = p; break;
            }
            default:
            {
                var lx = new Transpiler.Grammars.Rust.RustLexer(input);
                var p = new Transpiler.Grammars.Rust.RustParser(new CommonTokenStream(lx));
                Hook(lx, p, errors);
                tree = p.crate(); parser = p; break;
            }
        }

        // parse tree -> наше AST (для будь-якої мови)
        string? astText = null;
        var build = Builder(lang);
        if (build != null)
        {
                var raw = build(tree);
                var result = new CodeTranspiler.Semantics.Analyzer(lang).Analyze(raw);
                astText = AstPrinter.Dump(result.Ast);
                if (result.Diagnostics.Count > 0)
                    astText += "\nWarnings:\n" + string.Join("\n", result.Diagnostics);
                // + "\n===== C# =====\n" + CodeTranspiler.Generators.CSharpGenerator.Generate(result.Ast);
        }

        var sb = new StringBuilder(astText ?? tree.ToStringTree(parser));
        if (errors.Count > 0)
        {
            sb.AppendLine().AppendLine().AppendLine("Errors:");
            errors.ForEach(e => sb.AppendLine(e));
        }
        return sb.ToString();
    }

    // Вибір Builder-а за мовою
    private static Func<IParseTree, Node>? Builder(Lang l) => l switch
    {
        Lang.Python => new PythonAstBuilder().Build,
        Lang.Java   => new JavaAstBuilder().Build,
        Lang.Cpp    => new CppAstBuilder().Build,
        Lang.Rust   => new RustAstBuilder().Build,
        _ => null
    };

    private static void Hook(Lexer lx, Parser p, List<string> errors)
    {
        lx.RemoveErrorListeners();
        p.RemoveErrorListeners();
        var l = new Collector(errors);
        lx.AddErrorListener(l);
        p.AddErrorListener(l);
    }

    private sealed class Collector : BaseErrorListener, IAntlrErrorListener<int>
    {
        private readonly List<string> _e;
        public Collector(List<string> e) => _e = e;

        public override void SyntaxError(TextWriter o, IRecognizer r, IToken t,
            int line, int col, string msg, RecognitionException ex)
            => _e.Add($"line {line}:{col} {msg}");

        public void SyntaxError(TextWriter o, IRecognizer r, int t,
            int line, int col, string msg, RecognitionException ex)
            => _e.Add($"line {line}:{col} {msg}");
    }
}