#nullable disable
using System.Collections;
using System.Text;

namespace CodeTranspiler.AST;

public static class AstPrinter
{
    public static string Dump(object node)
    {
        var sb = new StringBuilder();
        Write(sb, node, 0);
        return sb.ToString();
    }

    private static void Write(StringBuilder sb, object node, int depth)
    {
        string pad = new(' ', depth * 2);
        if (node == null) { sb.AppendLine(pad + "null"); return; }

        if (node is string || node.GetType().IsPrimitive)
        { sb.AppendLine(pad + node); return; }

        if (node is IEnumerable list)
        {
            foreach (var item in list) Write(sb, item, depth);
            return;
        }

        sb.AppendLine(pad + node.GetType().Name);
        foreach (var p in node.GetType().GetProperties()
                     .Where(p => p.Name != "EqualityContract"))
        {
            var v = p.GetValue(node);
            if (v is string || v == null || v.GetType().IsPrimitive)
                sb.AppendLine($"{pad}  {p.Name}: {v}");
            else
            {
                sb.AppendLine($"{pad}  {p.Name}:");
                Write(sb, v, depth + 2);
            }
        }
    }
}