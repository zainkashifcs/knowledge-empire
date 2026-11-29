// The scholar: a pixel sprite on an upright quad that turns about Y to face the camera, with a
// two-frame walk and a two-frame idle taken from one sprite sheet.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class Scholar : MonoBehaviour
    {
        [SerializeField] private MeshRenderer sprite = null!;
        [Tooltip("Sheet columns, left to right: idle, idle (breath), walk A, walk B.")]
        [SerializeField] private int frames = 4;
        [SerializeField] private float walkSpeed = 1.6f;

        private MaterialPropertyBlock? _block;
        private int _frame = -1;

        public bool Walking { get; private set; }

        public void Place(Vector3 position)
        {
            StopAllCoroutines();
            Walking = false;
            transform.position = position;
        }

        /// <summary>Walks through `points` in order, calls `arrived`, then idles.</summary>
        public void Walk(IReadOnlyList<Vector3> points, Action arrived)
        {
            StopAllCoroutines();
            StartCoroutine(WalkThrough(points, arrived));
        }

        private IEnumerator WalkThrough(IReadOnlyList<Vector3> points, Action arrived)
        {
            Walking = true;
            var travelled = 0f;
            foreach (var target in points)
            {
                while ((Flat(target) - Flat(transform.position)).sqrMagnitude > 1e-4f)
                {
                    var step = walkSpeed * Time.deltaTime;
                    var next = Vector3.MoveTowards(Flat(transform.position), Flat(target), step);
                    travelled += step;
                    transform.position = new Vector3(next.x, Mathf.MoveTowards(transform.position.y, target.y, step * 3f), next.z);
                    ShowFrame(2 + (int)(travelled / 0.22f) % 2);
                    yield return null;
                }
                transform.position = target;
            }
            Walking = false;
            arrived();
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        private void Update()
        {
            var view = Camera.main;
            if (view != null)
            {
                var flat = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up);
                if (flat.sqrMagnitude > 1e-4f) sprite.transform.rotation = Quaternion.LookRotation(flat);
            }
            if (!Walking) ShowFrame((int)(Time.time / 0.6f) % 2);
        }

        private void ShowFrame(int frame)
        {
            if (frame == _frame) return;
            _frame = frame;
            _block ??= new MaterialPropertyBlock();
            sprite.GetPropertyBlock(_block);
            _block.SetVector("_BaseMap_ST", new Vector4(1f / frames, 1f, (float)frame / frames, 0f));
            sprite.SetPropertyBlock(_block);
        }
    }
}
