using System.Reflection;
using System.Reflection.Emit;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// Which types a type names, in what it declares and in what its methods do, for a rule about which namespace may know which.
/// <para>
/// The bodies are read as well as the signatures, since a call to another namespace's static method shows in no signature. One thing
/// leaves no trace: <b>a constant is copied to where it is read</b>, so a rule about a namespace's constants is the reviewer's to
/// hold, and a name in a comment is no name here.
/// </para>
/// </summary>
internal static class NamesInCode
{
    private const BindingFlags Declared =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly IReadOnlyDictionary<short, OpCode> Codes = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (OpCode)f.GetValue(null)!).ToDictionary(c => c.Value);

    /// <summary>Each name of <paramref name="other"/> in the code of <paramref name="space"/>, as <c>who names what</c>. Both with the namespaces inside them.</summary>
    public static IReadOnlyList<string> From(Assembly assembly, string space, string other) => assembly.GetTypes()
        .Where(t => IsIn(t, space))
        .SelectMany(t => Of(t).Where(named => IsIn(named, other)).Select(named => $"{t.FullName} names {named.FullName}"))
        .Distinct().ToList();

    /// <summary>The types a method's body names: what it calls, reads, makes, casts to and keeps in a local.</summary>
    public static IEnumerable<Type> InBody(MethodBase method)
    {
        if (method.GetMethodBody() is not { } body)
        {
            return Array.Empty<Type>();
        }

        var ofType = method.DeclaringType is { IsGenericType: true } type ? type.GetGenericArguments() : null;
        var ofMethod = method.IsGenericMethod ? method.GetGenericArguments() : null;
        return body.LocalVariables.Select(l => l.LocalType)
            .Concat(Tokens(body.GetILAsByteArray()!).SelectMany(t => Of(method.Module.ResolveMember(t, ofType, ofMethod)!)))
            .SelectMany(Parts);
    }

    private static bool IsIn(Type type, string space) =>
        type.Namespace == space || type.Namespace?.StartsWith(space + ".", StringComparison.Ordinal) == true;

    private static IEnumerable<Type> Of(Type type) => type.GetInterfaces().Append(type.BaseType).OfType<Type>()
        .Concat(type.GetFields(Declared).Select(f => f.FieldType))
        .Concat(type.GetProperties(Declared).Select(p => p.PropertyType))
        .Concat(type.GetMethods(Declared).Cast<MethodBase>().Concat(type.GetConstructors(Declared))
            .SelectMany(m => Of(m).Concat(InBody(m))))
        .SelectMany(Parts);

    /// <summary>A member's own type and those it is declared with.</summary>
    private static IEnumerable<Type> Of(MemberInfo member) => member switch
    {
        Type type => new[] { type },
        FieldInfo field => new[] { field.DeclaringType!, field.FieldType },
        MethodBase method => method.GetParameters().Select(p => p.ParameterType)
            .Concat(method is MethodInfo { ReturnType: var returned } ? new[] { returned } : Array.Empty<Type>())
            .Concat(method.IsGenericMethod ? method.GetGenericArguments() : Array.Empty<Type>())
            .Append(method.DeclaringType!),
        _ => Array.Empty<Type>(),
    };

    /// <summary>A type taken apart: a list of rocks names the list and the rock.</summary>
    private static IEnumerable<Type> Parts(Type type) => type.HasElementType
        ? Parts(type.GetElementType()!)
        : type.IsGenericType ? type.GetGenericArguments().SelectMany(Parts).Append(type) : new[] { type };

    /// <summary>The members a body's instructions refer to. Every instruction is stepped over by its own length, or the next is read out of its middle.</summary>
    private static IEnumerable<int> Tokens(byte[] il)
    {
        for (var at = 0; at < il.Length;)
        {
            var code = Codes[il[at] == 0xFE ? (short)(0xFE00 | il[at + 1]) : il[at]];
            at += code.Size;
            switch (code.OperandType)
            {
                case OperandType.InlineField or OperandType.InlineMethod or OperandType.InlineTok or OperandType.InlineType:
                    yield return BitConverter.ToInt32(il, at);
                    at += 4;
                    break;
                case OperandType.InlineSwitch:
                    at += 4 + 4 * BitConverter.ToInt32(il, at);
                    break;
                case OperandType.InlineI8 or OperandType.InlineR:
                    at += 8;
                    break;
                case OperandType.InlineVar:
                    at += 2;
                    break;
                case OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar:
                    at += 1;
                    break;
                case OperandType.InlineNone:
                    break;
                default:
                    at += 4;
                    break;
            }
        }
    }
}
