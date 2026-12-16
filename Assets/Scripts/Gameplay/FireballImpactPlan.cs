using System;
using System.Collections.Generic;
using UnityEngine;

// 이 결과를 한 번 생성해서 비행의 도착점과 피해 판정에 똑같이 사용한다.
public sealed class FireballImpactPlan
{
    public IReadOnlyList<Vector3Int> Cells { get; }

    public FireballImpactPlan(Vector3Int center, int radius, int count, float centerHitChancePercent,
        Func<Vector3Int, bool> allowed, int seed)
    {
        if (!allowed(center)) throw new ArgumentException("Blocked fireball target.");
        var neighbors = new List<Vector3Int>();
        for (int y = -radius; y <= radius; y++)
            for (int x = -radius; x <= radius; x++)
            {
                var cell = center + new Vector3Int(x, y, 0);
                if (cell != center && allowed(cell)) neighbors.Add(cell);
            }
        var random = new System.Random(seed);
        var cells = new Vector3Int[count];
        float chance = Mathf.Clamp01(centerHitChancePercent / 100f);
        for (int i = 0; i < count; i++)
            cells[i] = neighbors.Count == 0 || random.NextDouble() < chance
                ? center : neighbors[random.Next(neighbors.Count)];
        Cells = Array.AsReadOnly(cells);
    }
}
