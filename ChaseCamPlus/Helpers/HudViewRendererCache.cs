using System.Collections.Generic;
using UnityEngine;

namespace ArcadeCam.Helpers;

internal sealed class HudViewRendererCache
{
    private readonly Aircraft _aircraft;
    private readonly HashSet<UnitPart> _parts = new();
    private readonly HashSet<Renderer> _seen = new();
    private readonly List<Renderer> _scratch = new();
    private readonly List<Renderer> _renderers = new();
    private bool _dirty = true;
    private int _partCount;

    internal HudViewRendererCache(Aircraft aircraft)
    {
        _aircraft = aircraft;
        aircraft.onLoadoutChanged += Invalidate;
    }

    private void Invalidate() => _dirty = true;
    private void PartDetached(UnitPart part) => Invalidate();

    internal IReadOnlyList<Renderer> GetRenderers()
    {
        var registered = _aircraft.GetAllParts();
        if (!_dirty && registered.Count == _partCount) return _renderers;

        foreach (UnitPart oldPart in _parts)
        {
            if (!ReferenceEquals(oldPart, null))
            {
                oldPart.onPartDetached -= PartDetached;
                oldPart.onParentDetached -= PartDetached;
            }
        }
        _parts.Clear();
        _renderers.Clear();

        foreach (UnitPart part in registered)
        {
            if (part == null || part.IsDetached() || !_parts.Add(part)) continue;
            part.onPartDetached += PartDetached;
            part.onParentDetached += PartDetached;
        }

        Collect(_aircraft.transform);
        foreach (UnitPart part in _parts)
        {
            // CreateRB unparents attached parts without dropping their aircraft registration.
            if (!part.transform.IsChildOf(_aircraft.transform)) Collect(part.transform);
        }
        _seen.Clear();
        _partCount = registered.Count;
        _dirty = false;
        return _renderers;
    }

    private void Collect(Transform root)
    {
        root.GetComponentsInChildren(true, _scratch);
        foreach (Renderer renderer in _scratch)
            if (renderer != null && _seen.Add(renderer)) _renderers.Add(renderer);
        _scratch.Clear();
    }

    internal bool IsAttached(Transform node, Transform cameraPivot)
    {
        bool foundOwnedPart = false;
        for (; node != null; node = node.parent)
        {
            if (node == _aircraft.transform) return true;
            if (node == cameraPivot || node.TryGetComponent<Unit>(out _)) return false;
            if (!node.TryGetComponent(out UnitPart part)) continue;
            if (part.IsDetached()) return false;
            foundOwnedPart |= _parts.Contains(part);
        }
        return foundOwnedPart;
    }
}
