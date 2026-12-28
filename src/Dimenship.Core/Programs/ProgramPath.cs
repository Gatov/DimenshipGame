using System.Globalization;

namespace Dimenship.Core.Programs;

/// <summary>
/// The place of a step or of a list of steps in a program's rules, as text: <c>rules[0].body[1].then[0]</c>
/// is a step and <c>rules[0].body[1].then</c> the list it stands in.
/// <para>
/// One spelling, read and written here alone, because three things name a place: a refusal in a content file
/// or a save, the line of the text that is marked, and the block the player dragged. Each with its own
/// spelling would one day mark a block that is not the one refused. They are the field names of the
/// program's JSON, so a refusal leads straight to the line of the file.
/// </para>
/// </summary>
public static class ProgramPath
{
    public const string Body = "body";
    public const string Then = "then";
    public const string Else = "else";

    /// <summary>
    /// A target's stages (target picker spec, Decision 1): <c>rules[1].body[0].then[0].stages[1]</c>. A list like the
    /// others, so a stage is refused, marked and dragged by the one spelling; it holds only stages and nothing nests in it.
    /// </summary>
    public const string Stages = "stages";

    /// <summary>A rule's name, the field a fault about it names (named rules spec, Decision 1).</summary>
    public const string Name = "name";

    private readonly record struct Part(string Name, int? Index);

    public static string Rule(int rule) => string.Create(CultureInfo.InvariantCulture, $"rules[{rule}]");

    /// <summary>The list of this name (<see cref="Body"/>, <see cref="Then"/>, <see cref="Else"/>, <see cref="Stages"/>) under a rule or a step.</summary>
    public static string List(string owner, string name) => $"{owner}.{name}";

    /// <summary>The step at an index of a list.</summary>
    public static string At(string list, int index) => string.Create(CultureInfo.InvariantCulture, $"{list}[{index}]");

    /// <summary>The index of the rule a path names or stands in, or null for text that is no path.</summary>
    public static int? RuleOf(string path) => Parse(path) is [{ Name: "rules", Index: { } rule }, ..] ? rule : null;

    /// <summary>Whether a place is somewhere inside another, and not that place itself.</summary>
    public static bool IsUnder(string path, string owner)
    {
        ArgumentNullException.ThrowIfNull(path);
        return path.StartsWith(owner + ".", StringComparison.Ordinal);
    }

    /// <summary>Whether a path names an <c>else</c>, the whole list and not a step of it.</summary>
    public static bool IsElse(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return path.EndsWith("." + Else, StringComparison.Ordinal);
    }

    /// <summary>The rule or the step a list hangs from.</summary>
    public static string OwnerOf(string list)
    {
        ArgumentNullException.ThrowIfNull(list);
        return list[..list.LastIndexOf('.')];
    }

    /// <summary>The steps of the list at <paramref name="path"/>, or null when there is no such list.</summary>
    public static IReadOnlyList<RuleStep>? Steps(IReadOnlyList<ProgramRule> rules, string path)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (Parse(path) is not { Count: >= 2 } parts || parts[^1].Index is not null
            || parts[0] is not { Name: "rules", Index: { } rule } || rule >= rules.Count || parts[1].Name != Body)
        {
            return null;
        }

        IReadOnlyList<RuleStep>? steps = rules[rule].Body;
        for (var i = 1; i < parts.Count - 1; i++)
        {
            if (steps is null || parts[i].Index is not { } index || index >= steps.Count)
            {
                return null;
            }

            steps = (steps[index], parts[i + 1].Name) switch
            {
                (Branch branch, Then) => branch.Then,
                (Branch branch, Else) => branch.Else,
                (SetTarget target, Stages) => target.Stages,
                _ => null,
            };
        }

        return steps;
    }

    /// <summary>The step at <paramref name="path"/>, or null when there is none.</summary>
    public static RuleStep? Step(IReadOnlyList<ProgramRule> rules, string path) =>
        Split(path) is { } at && Steps(rules, at.List) is { } steps && at.Index < steps.Count ? steps[at.Index] : null;

    /// <summary>The list a step stands in and its index there, or null for a path that names no step.</summary>
    public static (string List, int Index)? Split(string path) =>
        Parse(path) is { Count: >= 2 } parts && parts[^1].Index is { } index ? (path[..path.LastIndexOf('[')], index) : null;

    /// <summary>
    /// The rules with the list at <paramref name="path"/> replaced and everything else as it was. An
    /// <c>else</c> that is not there yet is put there, which is how the editor adds one. Throws for a list
    /// whose owner does not exist: a change to nowhere would be dropped in silence. A target's stages take stages
    /// only, and anything else throws, since the tree has no place to hold it.
    /// </summary>
    public static IReadOnlyList<ProgramRule> WithBody(IReadOnlyList<ProgramRule> rules, string path, IReadOnlyList<RuleStep> body)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(body);
        if (Parse(path) is not { Count: >= 2 } parts || parts[0] is not { Name: "rules", Index: { } rule } || rule >= rules.Count
            || parts[1].Name != Body)
        {
            throw new ArgumentException($"There is no list at '{path}'.", nameof(path));
        }

        return Replaced(rules, rule, rules[rule] with { Body = Rebuilt(rules[rule].Body, parts, 1, body, path) });
    }

    /// <summary>The rules with another step at <paramref name="path"/>, and everything else as it was. Throws where no step is.</summary>
    public static IReadOnlyList<ProgramRule> WithStep(IReadOnlyList<ProgramRule> rules, string path, RuleStep step)
    {
        ArgumentNullException.ThrowIfNull(step);
        return Split(path) is { } at && Steps(rules, at.List) is { } steps && at.Index < steps.Count
            ? WithBody(rules, at.List, Replaced(steps, at.Index, step))
            : throw new ArgumentException($"There is no step at '{path}'.", nameof(path));
    }

    /// <summary>
    /// Whether any step of the rules, under whatever <c>if</c>, is one <paramref name="found"/> accepts. Beside
    /// <see cref="All"/> because the kernel asks this of every facility while a room waits for material, each tick,
    /// and the paths written out for it were never read.
    /// </summary>
    public static bool Any(IReadOnlyList<ProgramRule> rules, Func<RuleStep, bool> found)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(found);
        foreach (var rule in rules)
        {
            if (AnyOf(rule.Body, found))
            {
                return true;
            }
        }

        return false;
    }

    private static bool AnyOf(IReadOnlyList<RuleStep> steps, Func<RuleStep, bool> found)
    {
        foreach (var step in steps)
        {
            if (found(step)
                || (step is Branch branch && (AnyOf(branch.Then, found) || (branch.Else is { } otherwise && AnyOf(otherwise, found))))
                || (step is SetTarget target && AnyOf(target.Stages, found)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// How long a program is: each condition and each action, once. A rule's name and an <c>else</c> are none, or the
    /// player would save on the computer by leaving rules unnamed
    /// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 3). A target is one action with whatever stages pick
    /// it. Counted without the paths <see cref="All"/> writes, because the kernel asks it of every facility each tick.
    /// </summary>
    public static int Steps(FacilityProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        var steps = 0;
        foreach (var rule in program.Rules)
        {
            steps += Count(rule.Body);
        }

        return steps;
    }

    private static int Count(IReadOnlyList<RuleStep> steps)
    {
        var count = steps.Count;
        foreach (var step in steps)
        {
            if (step is Branch branch)
            {
                count += Count(branch.Then) + (branch.Else is { } otherwise ? Count(otherwise) : 0);
            }
        }

        return count;
    }

    /// <summary>Every step of the rules with its path, in the order the text has them.</summary>
    public static IEnumerable<(string Path, RuleStep Step)> All(IReadOnlyList<ProgramRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return rules.SelectMany((rule, i) => Under(List(Rule(i), Body), rule.Body).Select(s => (s.Path, s.Step)));
    }

    private static IEnumerable<(string Path, RuleStep Step)> Under(string list, IReadOnlyList<RuleStep> steps)
    {
        for (var i = 0; i < steps.Count; i++)
        {
            var at = At(list, i);
            yield return (at, steps[i]);
            if (steps[i] is Branch branch)
            {
                foreach (var under in Under(List(at, Then), branch.Then).Concat(Under(List(at, Else), branch.Else ?? Array.Empty<RuleStep>())))
                {
                    yield return under;
                }
            }
            else if (steps[i] is SetTarget target)
            {
                foreach (var under in Under(List(at, Stages), target.Stages))
                {
                    yield return under;
                }
            }
        }
    }

    private static IReadOnlyList<RuleStep> Rebuilt(
        IReadOnlyList<RuleStep>? steps, IReadOnlyList<Part> parts, int at, IReadOnlyList<RuleStep> body, string path)
    {
        var last = at == parts.Count - 1;
        if (last && parts[at].Index is null)
        {
            return body;
        }

        if (last || steps is null || parts[at].Index is not { } index || index >= steps.Count)
        {
            throw new ArgumentException($"There is no list at '{path}'.", nameof(path));
        }

        return Replaced<RuleStep>(steps, index, (steps[index], parts[at + 1].Name) switch
        {
            (Branch branch, Then) => branch with { Then = Rebuilt(branch.Then, parts, at + 1, body, path) },
            (Branch branch, Else) => branch with { Else = Rebuilt(branch.Else, parts, at + 1, body, path) },
            (SetTarget target, Stages) when at + 1 == parts.Count - 1 && parts[at + 1].Index is null =>
                target with { Stages = body.Select(step => step as TargetStage
                    ?? throw new ArgumentException($"'{path}' holds a target's stages, and {step.GetType().Name} is none.", nameof(body))).ToList() },
            _ => throw new ArgumentException($"There is no list at '{path}'.", nameof(path)),
        });
    }

    private static IReadOnlyList<T> Replaced<T>(IReadOnlyList<T> items, int index, T item)
    {
        var copy = items.ToArray();
        copy[index] = item;
        return copy;
    }

    /// <summary>The path's parts, or null for text that is no path.</summary>
    private static List<Part>? Parse(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var parts = new List<Part>();
        foreach (var text in path.Split('.'))
        {
            var open = text.IndexOf('[');
            if (open < 0)
            {
                parts.Add(new Part(text, null));
                continue;
            }

            if (!text.EndsWith(']')
                || !int.TryParse(text.AsSpan(open + 1, text.Length - open - 2), NumberStyles.None, CultureInfo.InvariantCulture, out var index))
            {
                return null;
            }

            parts.Add(new Part(text[..open], index));
        }

        return parts;
    }
}
