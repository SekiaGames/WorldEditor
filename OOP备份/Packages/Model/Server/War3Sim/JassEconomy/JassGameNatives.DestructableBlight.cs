using System;
using System.Collections.Generic;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    TerrainGrid _treeBlightTerrain;
    TerrainGrid _treeBlightEventTerrain;
    int _treeBlightVersion = -1;
    readonly List<int> _blightTreeCandidates = new();

    void BindTreeBlightTerrain()
    {
        TerrainGrid terrain = World.Terrain;
        if (ReferenceEquals(terrain, _treeBlightEventTerrain)) return;
        if (_treeBlightEventTerrain != null) _treeBlightEventTerrain.BlightApplied -= OnBlightApplied;
        _treeBlightEventTerrain = terrain;
        if (terrain != null) terrain.BlightApplied += OnBlightApplied;
    }

    void OnBlightApplied(Vec2 center, float radius)
    {
        _blightTreeCandidates.Clear();
        CollectNearbyTrees(center, radius, _blightTreeCandidates);
        float radiusSquared = radius * radius;
        foreach (int id in _blightTreeCandidates)
        {
            DestructableRef tree = FindDestructable(id);
            if (tree == null || tree.Removed || tree.Blighted) continue;
            if ((tree.Position - center).LengthSquared > radiusSquared) continue;
            tree.Blighted = true;
        }
    }

    internal void RefreshDestructableBlight()
    {
        BindTreeBlightTerrain();
        TerrainGrid terrain = World.Terrain;
        if (terrain == null) return;
        bool replaced = !ReferenceEquals(terrain, _treeBlightTerrain);
        if (!replaced && _treeBlightVersion == terrain.BlightVersion) return;
        _blightTreeCandidates.Clear();
        if (!replaced && terrain.TryGetBlightDirtyRect(_treeBlightVersion,
                out int minX, out int minY, out int maxX, out int maxY))
        {
            Vec2 min = new(terrain.OriginX + minX * terrain.CellSize,
                terrain.OriginY + minY * terrain.CellSize);
            Vec2 max = new(terrain.OriginX + (maxX + 1) * terrain.CellSize,
                terrain.OriginY + (maxY + 1) * terrain.CellSize);
            Vec2 center = (min + max) * 0.5f;
            CollectNearbyTrees(center, Math.Max(max.X - min.X, max.Y - min.Y) * 0.5f, _blightTreeCandidates);
        }
        else _blightTreeCandidates.AddRange(_registeredTreeMembers.Keys);
        foreach (int id in _blightTreeCandidates) MarkTreeOnBlight(id);
        _treeBlightTerrain = terrain;
        _treeBlightVersion = terrain.BlightVersion;
    }

    void MarkTreeOnBlight(int id)
    {
        DestructableRef tree = FindDestructable(id);
        if (tree == null || tree.Blighted || tree.Removed) return;
        if (!IsTree(tree)) return;
        if ((World.Terrain.GetPathing(tree.Position.X, tree.Position.Y) & PathingFlags.Blighted) != 0)
            tree.Blighted = true;
    }
}
