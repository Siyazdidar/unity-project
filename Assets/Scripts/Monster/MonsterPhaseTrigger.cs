using UnityEngine;

/// <summary>
/// Place on a Trigger Collider on the map (e.g. picking up a key, entering a hospital wing,
/// or flipping a breaker) to escalate the monster to a new Cobb phase.
/// </summary>
[RequireComponent(typeof(Collider))]
public class MonsterPhaseTrigger : MonoBehaviour
{
    public MonsterPhase targetPhase = MonsterPhase.Sight;
    public bool onlyUpgrade = true;
    public bool triggerOnce = true;

    private bool triggered;

    private void Reset()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            col.isTrigger = true;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (triggerOnce && triggered)
        {
            return;
        }

        bool isPlayer = other.GetComponentInParent<PlayerController>() != null ||
                        other.CompareTag("Player") ||
                        other.GetComponentInParent<CharacterController>() != null;

        if (!isPlayer)
        {
            return;
        }

        triggered = true;

        MonsterPhaseManager manager = FindFirstObjectByType<MonsterPhaseManager>();
        if (manager != null)
        {
            if (!onlyUpgrade || targetPhase > manager.CurrentPhase)
            {
                manager.SetPhase(targetPhase);
            }
            return;
        }

        MonsterBrain[] monsters = FindObjectsByType<MonsterBrain>(FindObjectsSortMode.None);
        for (int i = 0; i < monsters.Length; i++)
        {
            if (monsters[i] != null && (!onlyUpgrade || targetPhase > monsters[i].phase))
            {
                monsters[i].SetPhase(targetPhase);
            }
        }
    }
}
