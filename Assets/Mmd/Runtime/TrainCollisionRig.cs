using System;
using UnityEngine;

namespace MmdStudio
{
    // Boxes use the carriage root's local metres and inherit its configured stage scale.
    [DisallowMultipleComponent]
    public sealed class TrainCollisionRig : MonoBehaviour
    {
        [Serializable]
        public struct Box
        {
            public string name;
            public Vector3 center, size;
            public Box(string name, Vector3 center, Vector3 size)
            {
                this.name = name;
                this.center = center;
                this.size = size;
            }
        }

        public int collisionLayer;
        public Box[] boxes =
        {
            new Box("Floor", new Vector3(0, -0.1f, 0), new Vector3(14.5f, 0.2f, 52f)),
            new Box("Left wall", new Vector3(-7.3f, 1.5f, 0), new Vector3(0.2f, 3, 52)),
            new Box("Right wall", new Vector3(7.3f, 1.5f, 0), new Vector3(0.2f, 3, 52)),
            new Box("Rear boundary", new Vector3(0, 1.5f, -26), new Vector3(14.5f, 3, 0.2f)),
            new Box("Front boundary", new Vector3(0, 1.5f, 26), new Vector3(14.5f, 3, 0.2f)),
            new Box("Left seating", new Vector3(-5.8f, 0.65f, -4.2f), new Vector3(3, 1.3f, 9.5f)),
            new Box("Right seating", new Vector3(5.8f, 0.65f, -4.2f), new Vector3(3, 1.3f, 9.5f)),
            new Box("Left table", new Vector3(-3.7f, 0.65f, 2), new Vector3(1.8f, 1.3f, 1.6f)),
            new Box("Right table", new Vector3(3.7f, 0.65f, 2), new Vector3(1.8f, 1.3f, 1.6f))
        };

        void Awake() => Build();

        // Repeated setup reuses the owned hierarchy; no render mesh or MeshCollider is changed.
        public void Build()
        {
            var root = transform.Find("Interaction colliders");
            if (!root)
            {
                var go = new GameObject("Interaction colliders");
                root = go.transform;
                root.SetParent(transform, false);
            }
            foreach (var collider in root.GetComponentsInChildren<BoxCollider>(true)) collider.enabled = false;
            foreach (var box in boxes)
            {
                var child = root.Find(box.name);
                if (!child)
                {
                    child = new GameObject(box.name).transform;
                    child.SetParent(root, false);
                }
                child.gameObject.layer = collisionLayer;
                var collider = child.GetComponent<BoxCollider>();
                if (!collider) collider = child.gameObject.AddComponent<BoxCollider>();
                collider.enabled = true;
                collider.center = box.center;
                collider.size = box.size;
            }
        }
    }
}
