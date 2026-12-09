using UnityEngine;

/// <summary>
/// Reusable helper for doors, generators, breakers, or thrown props.
/// Call EmitNoise() from a UnityEvent or script to alert nearby monsters.
/// </summary>
public class NoiseEmitter : MonoBehaviour
{
    public float noiseRadius = 14f;
    public NoiseType noiseType = NoiseType.Interaction;
    public bool emitOnCollision = false;
    public float minImpactVelocity = 2.5f;

    public void EmitNoise()
    {
        NoiseSystem.Emit(transform.position, noiseRadius, noiseType, gameObject);
    }

    public void EmitCustomNoise(float customRadius)
    {
        NoiseSystem.Emit(transform.position, customRadius, noiseType, gameObject);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!emitOnCollision)
        {
            return;
        }

        if (collision.relativeVelocity.magnitude >= minImpactVelocity)
        {
            NoiseSystem.Emit(transform.position, noiseRadius, NoiseType.Distraction, gameObject);
        }
    }
}
