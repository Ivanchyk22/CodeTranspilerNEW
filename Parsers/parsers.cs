using Antlr4.Runtime;
using Antlr4.Runtime.Tree;
using CodeTranspiler.AST;
using CodeTranspiler.Generators;
using CodeTranspiler.Semantics;

namespace CodeTranspiler;

public enum Lang { Java, Cpp, Python, Rust }

public record TranslationResult(
    string Code,
    string Ast,
    List<string> Errors,
    List<string> Warnings
);

public record AnalysisOutput(
    Node? Ast,
    List<string> Errors,
    List<string> Warnings
);

public static class ParserRunner
{
    // Цільові мови.
    public static readonly string[] Targets = { "C#" };

    // ---------- Аналіз вхідного коду ----------
    public static AnalysisOutput Analyze(string code, Lang from)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        Node? ast = null;

        try
        {
            var tree = ParseTree(code, from, errors);

            if (errors.Count > 0)
                return new AnalysisOutput(null, errors, warnings);

            var raw = Builder(from)(tree);
            var analysis = new Analyzer(from).Analyze(raw);

            warnings.AddRange(analysis.Diagnostics);
            ast = analysis.Ast;
        }
        catch (Exception ex)
        {
            errors.Add($"Внутрішня помилка: {ex.Message}");
        }

        return new AnalysisOutput(ast, errors, warnings);
    }

    // ---------- Транспіляція ----------
    public static TranslationResult Translate(
        string code, Lang from, string target = "C#")
    {
        var r = Analyze(code, from);
        string ast = "", output = "";

        if (r.Ast != null && r.Errors.Count == 0)
        {
            try
            {
                ast = AstPrinter.Dump(r.Ast);
                output = Generate(r.Ast, target);
            }
            catch (Exception ex)
            {
                r.Errors.Add($"Внутрішня помилка: {ex.Message}");
            }
        }

        return new TranslationResult(
            output, ast, r.Errors, r.Warnings);
    }

    private static string Generate(Node ast, string target) => target switch
    {
        "C#" => CSharpGenerator.Generate(ast),
        _ => throw new NotSupportedException(
            $"Цільова мова '{target}' ще не підтримується")
    };

    private static Func<IParseTree, Node> Builder(Lang l) => l switch
    {
        Lang.Python => new PythonAstBuilder().Build,
        Lang.Java   => new JavaAstBuilder().Build,
        Lang.Cpp    => new CppAstBuilder().Build,
        Lang.Rust   => new RustAstBuilder().Build,
        _ => throw new NotSupportedException()
    };

    // ---------- ANTLR ----------
    private static IParseTree ParseTree(
        string code, Lang lang, List<string> errors)
    {
        var input = new AntlrInputStream(code);

        switch (lang)
        {
            case Lang.Java:
            {
                var lx = new Transpiler.Grammars.Java.Java20Lexer(input);
                var p = new Transpiler.Grammars.Java.Java20Parser(
                    new CommonTokenStream(lx));
                Hook(lx, p, errors);
                return p.compilationUnit();
            }

            case Lang.Cpp:
            {
                var lx = new Transpiler.Grammars.Cpp.CPP14Lexer(input);
                var p = new Transpiler.Grammars.Cpp.CPP14Parser(
                    new CommonTokenStream(lx));
                Hook(lx, p, errors);
                return p.translationUnit();
            }

            case Lang.Python:
            {
                var lx = new Transpiler.Grammars.Python.Python3Lexer(input);
                var p = new Transpiler.Grammars.Python.Python3Parser(
                    new CommonTokenStream(lx));
                Hook(lx, p, errors);
                return p.file_input();
            }

            case Lang.Rust:
            {
                var lx = new Transpiler.Grammars.Rust.RustLexer(input);
                var p = new Transpiler.Grammars.Rust.RustParser(
                    new CommonTokenStream(lx));
                Hook(lx, p, errors);
                return p.crate();
            }

            default:
                throw new NotSupportedException();
        }
    }

    private static void Hook(
        Lexer lx, Parser p, List<string> errors)
    {
        lx.RemoveErrorListeners();
        p.RemoveErrorListeners();

        var l = new Collector(errors);

        lx.AddErrorListener(l);
        p.AddErrorListener(l);
    }

    private sealed class Collector :
        BaseErrorListener, IAntlrErrorListener<int>
    {
        private readonly List<string> _e;

        public Collector(List<string> e) => _e = e;

        public override void SyntaxError(
            TextWriter o, IRecognizer r, IToken t,
            int line, int col, string msg, RecognitionException ex)
            => _e.Add($"рядок {line}:{col} {msg}");

        public void SyntaxError(
            TextWriter o, IRecognizer r, int t,
            int line, int col, string msg, RecognitionException ex)
            => _e.Add($"рядок {line}:{col} {msg}");
    }
}