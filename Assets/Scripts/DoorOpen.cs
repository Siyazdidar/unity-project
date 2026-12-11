using Unity.AI.Navigation;
using UnityEngine;

public class DoorOpen : MonoBehaviour
{
    [SerializeField] private float openAngle = 90f;
    [SerializeField] private float speed = 4f;

    private bool isOpen;
    private Quaternion closedRotation;
    private Quaternion openRotation;

    public bool IsOpen => isOpen;

    private void Reset()
    {
        EnsureNavMeshIgnore();
    }

    private void Awake()
    {
        closedRotation = transform.localRotation;
        openRotation = closedRotation * Quaternion.Euler(0f, openAngle, 0f);
        EnsureNavMeshIgnore();
    }

    private void Update()
    {
        Quaternion target = isOpen ? openRotation : closedRotation;
        transform.localRotation = Quaternion.Slerp(transform.localRotation, target, speed * Time.deltaTime);
    }

    public void ToggleDoor()
    {
        isOpen = !isOpen;
    }

    public void OpenDoor()
    {
        isOpen = true;
    }

    public void EnsureNavMeshIgnore()
    {
        NavMeshModifier modifier = GetComponent<NavMeshModifier>();
        if (modifier == null)
        {
            modifier = gameObject.AddComponent<NavMeshModifier>();
        }

        modifier.ignoreFromBuild = true;
        modifier.applyToChildren = true;
    }
}
