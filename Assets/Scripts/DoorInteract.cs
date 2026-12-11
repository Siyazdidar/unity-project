using UnityEngine;
using UnityEngine.InputSystem;

public class DoorInteract : MonoBehaviour
{
    [SerializeField] private float interactDistance = 3f;

    private void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.eKey.wasPressedThisFrame)
        {
            return;
        }

        Ray ray = new Ray(transform.position, transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance))
        {
            DoorOpen door = hit.collider.GetComponentInParent<DoorOpen>();
            if (door != null)
            {
                door.ToggleDoor();
            }
        }
    }
}