/*
ALGORITHM: RatBillboard (keeps a flat sprite turned toward the camera, like the browser game's sprites)

1. Every frame, after everything has moved:
   1.1 Find the main camera. If there is none, do nothing.
   1.2 Turn this object so it faces the same way the camera faces, so the flat picture is always seen from the front.
*/
using UnityEngine;

public class RatBillboard : MonoBehaviour
{
    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            return;
        }
        transform.rotation = cam.transform.rotation;
    }
}
