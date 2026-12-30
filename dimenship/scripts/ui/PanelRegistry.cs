using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Shell;

namespace Dimenship.Ui;

/// <summary>Maps panel identifiers to the factories that build them.</summary>
public sealed class PanelRegistry
{
    private readonly Dictionary<PanelId, PanelDescriptor> _descriptors = new();
    private readonly Dictionary<PanelId, Func<PanelBase>> _factories = new();

    public IReadOnlyDictionary<PanelId, PanelDescriptor> Descriptors => _descriptors;

    public void Register(PanelId id, string title, ZoneKind zone, Func<PanelBase> factory)
    {
        _descriptors[id] = new PanelDescriptor(id, title, zone);
        _factories[id] = factory;
    }

    /// <summary>
    /// The panels of one kind by title, the order of the rail, of the accelerators and of a zone's picker. Sorted here, so
    /// the button a player counts to on the rail is the one Ctrl and its number opens.
    /// </summary>
    public IEnumerable<PanelDescriptor> OfKind(ZoneKind kind) =>
        _descriptors.Values.Where(d => d.Zone == kind).OrderBy(d => d.Title);

    /// <summary>
    /// The panel, under the title it is registered by, or null when the identifier is unknown. Callers render a fault surface rather
    /// than crashing.
    /// </summary>
    public PanelBase? Create(PanelId id)
    {
        if (!_factories.TryGetValue(id, out var factory))
        {
            return null;
        }

        var panel = factory();
        panel.Title = _descriptors[id].Title;
        return panel;
    }
}
