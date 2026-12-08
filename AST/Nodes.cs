#nullable disable
namespace CodeTranspiler.AST;

// Ty заповнює Analyzer (int, double, string, bool, void, unknown ...)
public abstract record Node { public string Ty { get; init; } }

public record ProgramNode(List<Node> Body) : Node;
public record BlockNode(List<Node> Body) : Node;
public record FunctionNode(string Name, List<string> Params, List<Node> Body) : Node;
public record AssignNode(string Target, Node Value) : Node;
public record ReturnNode(Node Value) : Node;
public record IfNode(Node Cond, List<Node> Then, List<Node> Else) : Node;
public record WhileNode(Node Cond, List<Node> Body) : Node;
public record ForNode(string Var, Node Iterable, List<Node> Body) : Node;
public record ExprStmtNode(Node Expr) : Node;

public record BinaryNode(string Op, Node Left, Node Right) : Node;
public record UnaryNode(string Op, Node Operand) : Node;
public record CallNode(Node Callee, List<Node> Args) : Node;
public record AttrNode(Node Target, string Name) : Node;
public record NumberNode(string Value) : Node;
public record StringNode(string Value) : Node;
public record NameNode(string Name) : Node;

public record RawNode(string Text) : Node;

// ---------- вузли "чистого" AST (їх створює Analyzer) ----------
public record Param(string Name, string Type);                       // параметр функції (не Node)
public record FuncDeclNode(string Name, List<Param> Params, string ReturnType, List<Node> Body) : Node;
public record VarDeclNode(string Name, string Type, Node Value) : Node;   // перше присвоєння = оголошення
public record BoolNode(bool Value) : Node;                           // True/False/true/false
public record NullNode : Node;                                       // None/null/nullptr
public record PrintNode(List<Node> Args) : Node;                     // print, println!, System.out.println
public record RangeNode(Node Start, Node End) : Node;               // range(...), 0..10
public record CastNode(string To, Node Value) : Node;               // явне приведення типу
public record LengthNode(Node Target) : Node;                        // len(x)