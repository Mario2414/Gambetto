using UnityEngine;

public class SpriteFacingCamera : MonoBehaviour
{
    // keep the sprite turned towards the camera
    void LateUpdate()
    {
        transform.forward = Camera.main.transform.forward;
    }
}
