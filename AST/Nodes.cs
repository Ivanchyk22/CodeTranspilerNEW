#nullable disable
using System.Text.Json.Serialization;

namespace CodeTranspiler.AST;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(ProgramNode), "Program")]
[JsonDerivedType(typeof(BlockNode), "Block")]
[JsonDerivedType(typeof(FunctionNode), "Function")]
[JsonDerivedType(typeof(FuncDeclNode), "FuncDecl")]
[JsonDerivedType(typeof(VarDeclNode), "VarDecl")]
[JsonDerivedType(typeof(AssignNode), "Assign")]
[JsonDerivedType(typeof(ReturnNode), "Return")]
[JsonDerivedType(typeof(IfNode), "If")]
[JsonDerivedType(typeof(WhileNode), "While")]
[JsonDerivedType(typeof(ForNode), "For")]
[JsonDerivedType(typeof(ExprStmtNode), "ExprStmt")]
[JsonDerivedType(typeof(BinaryNode), "Binary")]
[JsonDerivedType(typeof(UnaryNode), "Unary")]
[JsonDerivedType(typeof(CallNode), "Call")]
[JsonDerivedType(typeof(AttrNode), "Attr")]
[JsonDerivedType(typeof(NumberNode), "Number")]
[JsonDerivedType(typeof(StringNode), "String")]
[JsonDerivedType(typeof(NameNode), "Name")]
[JsonDerivedType(typeof(BoolNode), "Bool")]
[JsonDerivedType(typeof(NullNode), "Null")]
[JsonDerivedType(typeof(PrintNode), "Print")]
[JsonDerivedType(typeof(RangeNode), "Range")]
[JsonDerivedType(typeof(CastNode), "Cast")]
[JsonDerivedType(typeof(LengthNode), "Length")]
[JsonDerivedType(typeof(RawNode), "Raw")]
public abstract record Node
{
    public string Ty { get; init; }
}

// ---------- Основні вузли AST ----------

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

// ---------- Вузли чистого AST ----------

public record Param(string Name, string Type);
public record FuncDeclNode(string Name, List<Param> Params, string ReturnType, List<Node> Body) : Node;
public record VarDeclNode(string Name, string Type, Node Value) : Node;
public record BoolNode(bool Value) : Node;
public record NullNode : Node;
public record PrintNode(List<Node> Args) : Node;
public record RangeNode(Node Start, Node End) : Node;
public record CastNode(string To, Node Value) : Node;
public record LengthNode(Node Target) : Node;