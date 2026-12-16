using System.Collections.Generic;
using UnityEngine;

public readonly struct ScentNode
{
    public readonly Vector3 Position;
    public readonly float Timestamp;
    public readonly float Intensity;

    public ScentNode(Vector3 position, float timestamp, float intensity)
    {
        Position = position;
        Timestamp = timestamp;
        Intensity = intensity;
    }
}

/// <summary>
/// Attach to the Player (or let MonsterBrain auto-attach it).
/// Leaves a decaying scent trail for the Smell phase, and amplifies scent intensity
/// if the player camps in one spot for too long (Cobb Can Smell anti-camping mechanic).
/// </summary>
public class ScentTrail : MonoBehaviour
{
    [Header("След запаха")]
    public float dropInterval = 0.85f;
    public float pointLifetime = 32f;
    public int maxPoints = 48;
    public float minMoveDistanceForNewPoint = 0.6f;

    [Header("Анти-кемпинг (Cobb Can Smell)")]
    [Tooltip("Если игрок остаётся в пределах этого радиуса, запах усиливается.")]
    public float campRadius = 2.5f;
    public float campBuildRate = 0.12f;
    public float maxCampIntensity = 2.5f;

    // Backward-compatible static list of positions
    public static readonly List<Vector3> Points = new List<Vector3>();

    private static readonly List<ScentNode> activeNodes = new List<ScentNode>();
    public static IReadOnlyList<ScentNode> ActiveNodes => activeNodes;

    public float CurrentCampIntensity { get; private set; } = 1f;

    private float dropTimer;
    private Vector3 campAnchor;

    private void OnEnable() => ResetTrail();

    public void ResetTrail()
    {
        Clear();
        campAnchor = transform.position;
        AddNode(transform.position, 1f);
    }

    private void OnDisable()
    {
        Clear();
    }

    public static void Clear()
    {
        activeNodes.Clear();
        Points.Clear();
    }

    private void Update()
    {
        PruneExpiredNodes();
        UpdateCampingIntensity();

        dropTimer += Time.deltaTime;
        if (dropTimer < dropInterval)
        {
            return;
        }

        dropTimer = 0f;

        if (activeNodes.Count == 0 ||
            Vector3.Distance(activeNodes[activeNodes.Count - 1].Position, transform.position) >= minMoveDistanceForNewPoint ||
            CurrentCampIntensity > 1.25f)
        {
            AddNode(transform.position, CurrentCampIntensity);
        }
    }

    private void UpdateCampingIntensity()
    {
        float distFromAnchor = Vector3.Distance(transform.position, campAnchor);
        if (distFromAnchor <= campRadius)
        {
            CurrentCampIntensity = Mathf.Min(maxCampIntensity, CurrentCampIntensity + campBuildRate * Time.deltaTime);
        }
        else
        {
            campAnchor = transform.position;
            CurrentCampIntensity = Mathf.Max(1f, CurrentCampIntensity - campBuildRate * 2.5f * Time.deltaTime);
        }
    }

    private void AddNode(Vector3 position, float intensity)
    {
        activeNodes.Add(new ScentNode(position, Time.time, intensity));
        Points.Add(position);

        while (activeNodes.Count > maxPoints)
        {
            activeNodes.RemoveAt(0);
            if (Points.Count > 0)
            {
                Points.RemoveAt(0);
            }
        }
    }

    private void PruneExpiredNodes()
    {
        float now = Time.time;
        while (activeNodes.Count > 0 && now - activeNodes[0].Timestamp > pointLifetime)
        {
            activeNodes.RemoveAt(0);
            if (Points.Count > 0)
            {
                Points.RemoveAt(0);
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        for (int i = 0; i < activeNodes.Count; i++)
        {
            float age01 = 1f - Mathf.Clamp01((Time.time - activeNodes[i].Timestamp) / Mathf.Max(0.1f, pointLifetime));
            Gizmos.color = Color.Lerp(new Color(0.2f, 0.7f, 1f, 0.25f), new Color(1f, 0.15f, 0.6f, 0.85f), age01);
            Gizmos.DrawSphere(activeNodes[i].Position + Vector3.up * 0.2f, 0.12f * activeNodes[i].Intensity);

            if (i > 0)
            {
                Gizmos.DrawLine(activeNodes[i - 1].Position + Vector3.up * 0.2f, activeNodes[i].Position + Vector3.up * 0.2f);
            }
        }
    }
}
