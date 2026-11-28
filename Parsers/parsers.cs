using Antlr4.Runtime;
using System.Text;
using Transpiler.Grammars.Java;

namespace CodeTranspiler;

public static class ParserRunner
{
    public static string Parse(string code)
    {
        var sb = new StringBuilder();
        var errors = new List<string>();

        var lexer = new Java20Lexer(new AntlrInputStream(code));
        var parser = new Java20Parser(new CommonTokenStream(lexer));

        lexer.RemoveErrorListeners();
        parser.RemoveErrorListeners();
        var listener = new ErrorCollector(errors);
        lexer.AddErrorListener(listener);
        parser.AddErrorListener(listener);

        var tree = parser.compilationUnit();   // стартове правило граматики
        sb.AppendLine(tree.ToStringTree(parser));

        if (errors.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Errors:");
            errors.ForEach(e => sb.AppendLine(e));
        }
        return sb.ToString();
    }

    private class ErrorCollector : BaseErrorListener, IAntlrErrorListener<int>
    {
        private readonly List<string> _errors;
        public ErrorCollector(List<string> errors) => _errors = errors;

        public override void SyntaxError(TextWriter output, IRecognizer recognizer,
            IToken offendingSymbol, int line, int charPositionInLine,
            string msg, RecognitionException e)
            => _errors.Add($"line {line}:{charPositionInLine} {msg}");

        public void SyntaxError(TextWriter output, IRecognizer recognizer,
            int offendingSymbol, int line, int charPositionInLine,
            string msg, RecognitionException e)
            => _errors.Add($"line {line}:{charPositionInLine} {msg}");
    }
}