using System;
using System.Collections.Generic;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    const float TreeGridCellSize = 256f;


    struct TreeMember
    {
        internal TreeMember(long order, (int X, int Y) cell)
        {
            Order = order;
            Cell = cell;
            Indexed = true;
        }
        internal readonly long Order;
        internal bool Indexed;
        internal (int X, int Y) Cell;
    }

    readonly Dictionary<int, TreeMember> _registeredTreeMembers = new();
    readonly Dictionary<(int X, int Y), List<int>> _treeMemberCells = new();
    long _nextTreeMemberOrder;
    int _treeMinX, _treeMinY, _treeMaxX, _treeMaxY;
    bool _treeBoundsDirty = true;
    int _treeMemberVersion = -1;
    internal int TreeCellUpdateCount { get; private set; }
    internal int TreeBoundsRebuildCount { get; private set; }

    static int TreeGridCell(float value) => (int)MathF.Floor(value / TreeGridCellSize);

    void EnsureTreeMembers()
    {
        if (_destructableVersion == _treeMemberVersion) return;
        _treeMemberVersion = _destructableVersion;
        _registeredTreeMembers.Clear();
        _treeMemberCells.Clear();
        _nextTreeMemberOrder = 0;
        _treeBoundsDirty = true;
        foreach (DestructableRef tree in War3DestructableOps.All(World))
            RegisterTreeMember(tree.CreationNumber);
    }

    void RegisterTreeMember(int id)
    {
        if (id < 0 || _registeredTreeMembers.ContainsKey(id)) return;
        Vec2 position = FindDestructable(id)?.Position ?? default;
        var cell = (TreeGridCell(position.X), TreeGridCell(position.Y));
        var member = new TreeMember(_nextTreeMemberOrder++, cell);
        _registeredTreeMembers.Add(id, member);
        if (!_treeMemberCells.TryGetValue(cell, out var bucket))
        {
            _treeMemberCells.Add(cell, bucket = new List<int>());
            if (!_treeBoundsDirty)
            {
                _treeMinX = Math.Min(_treeMinX, cell.Item1);
                _treeMaxX = Math.Max(_treeMaxX, cell.Item1);
                _treeMinY = Math.Min(_treeMinY, cell.Item2);
                _treeMaxY = Math.Max(_treeMaxY, cell.Item2);
            }
        }
        int lo = 0, hi = bucket.Count;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (_registeredTreeMembers[bucket[mid]].Order < member.Order) lo = mid + 1;
            else hi = mid;
        }
        bucket.Insert(lo, id);
        TreeCellUpdateCount++;
    }

    void EnsureTreeBounds()
    {
        if (!_treeBoundsDirty) return;
        TreeBoundsRebuildCount++;
        _treeBoundsDirty = false;
        _treeMinX = _treeMinY = int.MaxValue;
        _treeMaxX = _treeMaxY = int.MinValue;
        foreach (var cell in _treeMemberCells.Keys)
        {
            _treeMinX = Math.Min(_treeMinX, cell.X);
            _treeMaxX = Math.Max(_treeMaxX, cell.X);
            _treeMinY = Math.Min(_treeMinY, cell.Y);
            _treeMaxY = Math.Max(_treeMaxY, cell.Y);
        }
    }

    public void CollectNearbyTrees(Vec2 center, float radius, List<int> results)
    {
        EnsureTreeMembers();
        if (results == null || _treeMemberCells.Count == 0) return;
        EnsureTreeBounds();
        int minX = Math.Max(_treeMinX, TreeGridCell(center.X - radius));
        int maxX = Math.Min(_treeMaxX, TreeGridCell(center.X + radius));
        int minY = Math.Max(_treeMinY, TreeGridCell(center.Y - radius));
        int maxY = Math.Min(_treeMaxY, TreeGridCell(center.Y + radius));
        for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
                if (_treeMemberCells.TryGetValue((x, y), out var bucket))
                    results.AddRange(bucket);
    }
}