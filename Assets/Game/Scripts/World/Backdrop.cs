using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>Keeps the Blender skyline (authored as children in the scene) on the horizon as the camera advances.</summary>
    public sealed class Backdrop : MonoBehaviour
    {
        [SerializeField] Transform cameraTransform;

        void LateUpdate() => transform.position = new Vector3(0f, 0f, cameraTransform.position.z);
    }
}
