// Turns a sprite quad about Y to face the camera, staying upright (trees and other flat props).
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class FaceCamera : MonoBehaviour
    {
        private void LateUpdate()
        {
            var view = Camera.main;
            if (view == null) return;
            var flat = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up);
            if (flat.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(flat);
        }
    }
}
