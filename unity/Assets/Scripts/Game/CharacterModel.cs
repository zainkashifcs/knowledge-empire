// The 3D character on a Scholar prefab: it faces the camera when idle and its direction of travel when it
// walks, with a small procedural walk (hop, waddle, lean, swinging arms and legs). The models have no rig, so
// the limbs are separate meshes hinged at the shoulder and hip. With Motion.Reduced it only turns, at once.
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class CharacterModel : MonoBehaviour
    {
        [Tooltip("Turns about Y. Its forward is the character's front.")]
        [SerializeField] private Transform turn = null!;
        [Tooltip("Hops, waddles and leans.")]
        [SerializeField] private Transform bob = null!;
        [Tooltip("Hinged at the shoulder; they lie along local X and local Z is up.")]
        [SerializeField] private Transform armLeft = null!;
        [SerializeField] private Transform armRight = null!;
        [Tooltip("Hinged at the hip.")]
        [SerializeField] private Transform legLeft = null!;
        [SerializeField] private Transform legRight = null!;
        [Tooltip("Degrees the arms hang below straight out when still (negative raises them).")]
        [SerializeField] private float armRest = 65f;
        [SerializeField] private float stepsPerUnit = 8f;

        private Vector3 _last;
        private float _phase;
        private float _moving;

        private void OnEnable()
        {
            _last = transform.position;
            Pose(0f, 0f);
        }

        private void LateUpdate()
        {
            var step = Vector3.ProjectOnPlane(transform.position - _last, Vector3.up);
            _last = transform.position;
            var walking = step.sqrMagnitude > 1e-8f;
            var facing = walking ? step : TowardsCamera();
            if (facing.sqrMagnitude > 1e-8f)
            {
                var target = Quaternion.LookRotation(facing);
                turn.rotation = Motion.Reduced ? target : Quaternion.RotateTowards(turn.rotation, target, 720f * Time.deltaTime);
            }
            if (Motion.Reduced)
            {
                Pose(0f, 0f);
                return;
            }
            _moving = Mathf.MoveTowards(_moving, walking ? 1f : 0f, Time.deltaTime * 6f);
            _phase += step.magnitude * stepsPerUnit;
            Pose(Mathf.Sin(_phase) * _moving, Mathf.Sin(Time.time * 2.4f) * (1f - _moving));
        }

        private static Vector3 TowardsCamera()
        {
            var view = Camera.main;
            return view == null ? Vector3.zero : -Vector3.ProjectOnPlane(view.transform.forward, Vector3.up);
        }

        // `stride` is -1..1 through a walk cycle (0 when still); `breath` is the slow idle sway.
        private void Pose(float stride, float breath)
        {
            var scale = turn.lossyScale.y;
            bob.localPosition = new Vector3(0f, (Mathf.Abs(stride) * 0.07f + breath * 0.008f) / scale, 0f);
            bob.localRotation = Quaternion.Euler(Mathf.Abs(stride) * 7f, 0f, stride * 6f);
            var rest = armRest + breath * 3f;
            armRight.localRotation = Quaternion.AngleAxis(-stride * 40f, Vector3.right) * Quaternion.AngleAxis(rest, Vector3.up);
            armLeft.localRotation = Quaternion.AngleAxis(stride * 40f, Vector3.right) * Quaternion.AngleAxis(-rest, Vector3.up);
            legRight.localRotation = Quaternion.AngleAxis(stride * 32f, Vector3.right);
            legLeft.localRotation = Quaternion.AngleAxis(-stride * 32f, Vector3.right);
        }
    }
}
