// A simple walk camera: eye 1.62 m above the generated ground. Touch: left half of the screen is a move stick,
// right half looks. Mouse: drag to look, WASD or arrows to walk. No collision with walls yet.
using UnityEngine;

public class TektonWalk : MonoBehaviour
{
    public TektonWorld world;
    public float eye = 1.62f, speed = 1.5f, lookSpeed = 0.18f;
    float yaw, pitch; Vector2 stickStart; int stickId = -1; float height; bool placed;

    void Update()
    {
        if (world == null || world.Town == null) return;
        if (!placed)
        {
            var c = world.Town.Cameras.Find(x => x.Name == "market") ?? world.Town.Cameras[0];
            transform.position = world.Local(c.At); var f = world.Local(c.Look) - transform.position;
            yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; pitch = 0; height = transform.position.y; placed = true;
        }
        Vector2 move = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), look = Vector2.zero;
        if (Input.touchCount > 0)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Began && t.position.x < Screen.width * 0.5f && stickId < 0) { stickId = t.fingerId; stickStart = t.position; }
                if (t.fingerId == stickId)
                {
                    if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) stickId = -1;
                    else move = Vector2.ClampMagnitude((t.position - stickStart) / (Screen.height * 0.15f), 1f);
                }
                else if (t.phase == TouchPhase.Moved) look += t.deltaPosition;
            }
        }
        else if (Input.GetMouseButton(0) || Input.GetMouseButton(1)) look = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 12f;
        yaw += look.x * lookSpeed; pitch = Mathf.Clamp(pitch - look.y * lookSpeed, -80f, 80f);
        var rot = Quaternion.Euler(0, yaw, 0);
        var p = transform.position + rot * new Vector3(move.x, 0, move.y) * (speed * Time.deltaTime);
        // ease the height so steps and kerbs do not jolt the eye
        height = Mathf.Lerp(height, world.GroundAt(p) + eye, 1 - Mathf.Exp(-12f * Time.deltaTime));
        transform.SetPositionAndRotation(new Vector3(p.x, height, p.z), Quaternion.Euler(pitch, yaw, 0));
    }
}
