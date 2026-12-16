using System;
using System.Collections.Generic;
using UnityEngine;

namespace ItWillFit
{
    [DisallowMultipleComponent]
    public sealed class ElevatorCondition : MonoBehaviour
    {
        [SerializeField] private ElevatorController elevator;
        [SerializeField] private BoxCollider doorway;
        [SerializeField, Min(1)] private int maxHp = 100;
        [SerializeField, Min(1)] private int damagePerIncident = 15;
        [SerializeField, Min(1)] private int cargoDamage = 12;
        [SerializeField, Min(0)] private int repairPerHp = 3;

        private readonly List<CargoHealth> pinched = new();
        private Collider[] doorwayHits = new Collider[16];
        private int cargoMask;
        public int MaxHp => maxHp;
        public int CurrentHp { get; private set; }
        public bool IsBroken => CurrentHp <= 0;
        public bool HasUnclearedPinch => pinched.Count != 0;
        public int RepairCost => (maxHp - CurrentHp) * repairPerHp;

        private void Awake()
        {
            CurrentHp = maxHp;
            cargoMask = LayerMask.GetMask("Cargo");
        }

        private void OnEnable() => elevator.CargoBlocked += OnBlocked;
        private void OnDisable() => elevator.CargoBlocked -= OnBlocked;

        private void OnBlocked(Collider left, Collider leftPanel, Collider right, Collider rightPanel)
        {
            bool newIncident = ApplyOnce(left, leftPanel);
            newIncident |= ApplyOnce(right, rightPanel);
            if (newIncident)
                CurrentHp = Mathf.Max(0, CurrentHp - damagePerIncident);
        }

        private bool ApplyOnce(Collider obstacle, Collider panel)
        {
            if (obstacle == null || obstacle.attachedRigidbody == null ||
                !obstacle.attachedRigidbody.TryGetComponent(out CargoHealth cargo) ||
                cargo.Definition == null || pinched.Contains(cargo))
                return false;

            pinched.Add(cargo);
            cargo.ApplyDamage(cargoDamage, new CargoImpact(panel, 0f, 0f));
            return true;
        }

        private void FixedUpdate()
        {
            if (pinched.Count == 0)
                return;

            Transform frame = doorway.transform;
            Vector3 half = Vector3.Scale(doorway.size * .5f, frame.lossyScale);
            int count;
            while ((count = Physics.OverlapBoxNonAlloc(frame.TransformPoint(doorway.center), half, doorwayHits,
                frame.rotation, cargoMask, QueryTriggerInteraction.Ignore)) == doorwayHits.Length)
                Array.Resize(ref doorwayHits, doorwayHits.Length * 2);

            // 같은 Rigidbody의 자식 콜라이더 중 하나라도 출입구에 남아 있으면 같은 사고다.
            for (int index = pinched.Count - 1; index >= 0; index--)
            {
                CargoHealth cargo = pinched[index];
                bool present = false;
                for (int i = 0; i < count; i++)
                {
                    Rigidbody body = doorwayHits[i].attachedRigidbody;
                    if (body != null && cargo != null && body.gameObject == cargo.gameObject)
                    {
                        present = true;
                        break;
                    }
                }
                if (!present)
                    pinched.RemoveAt(index);
            }
        }
    }
}
