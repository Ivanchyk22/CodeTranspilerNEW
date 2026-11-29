#nullable disable
namespace CodeTranspiler.AST;

public abstract record Node;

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