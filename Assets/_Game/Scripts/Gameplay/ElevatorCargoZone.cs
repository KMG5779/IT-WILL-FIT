using System;
using System.Collections.Generic;
using UnityEngine;

namespace ItWillFit
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class ElevatorCargoZone : MonoBehaviour
    {
        [SerializeField] private bool showGizmos = true;

        private readonly Dictionary<Collider, CargoObject> contacts = new();
        private readonly List<Collider> stale = new();
        private readonly HashSet<CargoObject> overlapping = new();

        public int OverlapCount { get; private set; }
        public event Action<int> OverlapCountChanged;

        private void OnTriggerEnter(Collider other) => Track(other);
        private void OnTriggerStay(Collider other) => Track(other);

        private void OnTriggerExit(Collider other) => contacts.Remove(other);

        private void Track(Collider other)
        {
            Rigidbody body = other.attachedRigidbody;
            if (isActiveAndEnabled && !other.isTrigger && body != null &&
                body.TryGetComponent(out CargoObject cargo))
                contacts[other] = cargo;
        }

        private void FixedUpdate()
        {
            overlapping.Clear();
            stale.Clear();
            foreach (var contact in contacts)
            {
                Collider collider = contact.Key;
                CargoObject cargo = contact.Value;
                if (collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy ||
                    cargo == null || cargo.Body == null || collider.attachedRigidbody != cargo.Body ||
                    !cargo.Body.detectCollisions)
                    stale.Add(collider);
                else if (cargo.isActiveAndEnabled)
                    overlapping.Add(cargo);
            }

            foreach (Collider collider in stale)
                contacts.Remove(collider);

            SetCount(overlapping.Count);
        }

        private void OnDisable()
        {
            contacts.Clear();
            stale.Clear();
            overlapping.Clear();
            SetCount(0);
        }

        private void SetCount(int count)
        {
            if (OverlapCount == count)
                return;

            OverlapCount = count;
            OverlapCountChanged?.Invoke(count);
        }

        private void OnDrawGizmosSelected()
        {
            if (!showGizmos || !TryGetComponent(out BoxCollider volume))
                return;

            Gizmos.color = Color.green;
            Matrix4x4 previous = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(volume.center, volume.size);
            Gizmos.matrix = previous;
        }
    }
}
