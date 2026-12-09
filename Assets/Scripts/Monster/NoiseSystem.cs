using System;
using System.Collections.Generic;
using UnityEngine;

public enum NoiseType
{
    Footstep,
    Sprint,
    Landing,
    Door,
    Interaction,
    Distraction,
    MonsterHowl
}

public readonly struct NoiseEvent
{
    public readonly Vector3 Position;
    public readonly float Radius;
    public readonly NoiseType Type;
    public readonly GameObject Source;
    public readonly float Time;

    public NoiseEvent(Vector3 position, float radius, NoiseType type, GameObject source, float time)
    {
        Position = position;
        Radius = radius;
        Type = type;
        Source = source;
        Time = time;
    }
}

/// <summary>
/// Global noise event bus. Any object (player footsteps, doors, breakers, thrown items)
/// can emit sound using NoiseSystem.Emit(position, radius).
/// </summary>
public static class NoiseSystem
{
    public static event Action<Vector3, float> OnNoise;
    public static event Action<NoiseEvent> OnNoiseDetailed;

    private static readonly List<NoiseEvent> recentNoises = new List<NoiseEvent>(16);
    public static IReadOnlyList<NoiseEvent> RecentNoises => recentNoises;

    public static void Emit(Vector3 position, float radius)
    {
        Emit(position, radius, NoiseType.Footstep, null);
    }

    public static void Emit(Vector3 position, float radius, NoiseType type, GameObject source = null)
    {
        if (radius <= 0f)
        {
            return;
        }

        float now = UnityEngine.Time.time;
        var noiseEvent = new NoiseEvent(position, radius, type, source, now);

        PruneOldNoises(now);
        recentNoises.Add(noiseEvent);
        if (recentNoises.Count > 24)
        {
            recentNoises.RemoveAt(0);
        }

        OnNoise?.Invoke(position, radius);
        OnNoiseDetailed?.Invoke(noiseEvent);
    }

    public static void ClearHistory()
    {
        recentNoises.Clear();
    }

    private static void PruneOldNoises(float now)
    {
        for (int i = recentNoises.Count - 1; i >= 0; i--)
        {
            if (now - recentNoises[i].Time > 3f)
            {
                recentNoises.RemoveAt(i);
            }
        }
    }
}
