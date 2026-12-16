using UnityEngine;
using UnityEngine.AI;

public class DoorOpen : MonoBehaviour
{
    [SerializeField] private float openAngle = 90f;
    [SerializeField] private float speed = 4f;
    [SerializeField] private bool startsOpen;

    public static event System.Action<DoorOpen> Closing;
    public bool IsOpen { get; private set; }
    public Bounds ClosedBounds { get; private set; }
    private Quaternion closedRotation;
    private Quaternion openRotation;

    private void Awake()
    {
        IsOpen = startsOpen;
        Quaternion swing = Quaternion.Euler(0f, openAngle, 0f);
        closedRotation = startsOpen ? transform.localRotation * Quaternion.Inverse(swing) : transform.localRotation;
        openRotation = closedRotation * swing;
        if (startsOpen)
        {
            transform.localRotation = closedRotation;
            Physics.SyncTransforms();
        }

        // Use the leaf, not the hinge or the small handle, as the moving obstacle.
        foreach (Collider part in GetComponentsInChildren<Collider>())
        {
            if (!part.isTrigger && part.bounds.size.sqrMagnitude > ClosedBounds.size.sqrMagnitude)
                ClosedBounds = part.bounds;
        }
        if (ClosedBounds.size != Vector3.zero)
        {
            var leaf = new GameObject("Door navigation");
            leaf.transform.position = ClosedBounds.center;
            leaf.transform.SetParent(transform, true);
            var obstacle = leaf.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.size = ClosedBounds.size;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = false;
            obstacle.carvingMoveThreshold = .04f;
        }
        if (startsOpen) transform.localRotation = openRotation;
    }

    private void Update()
    {
        Quaternion target = IsOpen ? openRotation : closedRotation;
        transform.localRotation = Quaternion.Slerp(transform.localRotation, target, speed * Time.deltaTime);
    }

    public void ToggleDoor()
    {
        IsOpen = !IsOpen;
        if (!IsOpen) Closing?.Invoke(this);
    }
}
