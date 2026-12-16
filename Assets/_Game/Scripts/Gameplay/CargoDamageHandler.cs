using System.Collections.Generic;
using UnityEngine;

namespace ItWillFit
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CargoHealth), typeof(Rigidbody))]
    public sealed class CargoDamageHandler : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float minimumNormalSpeed = 1.6f;

        private CargoHealth health;
        private Rigidbody body;
        private Dictionary<int, ImpactCandidate> incoming = new();
        private Dictionary<int, ImpactCandidate> previous = new();

        private readonly struct ImpactCandidate
        {
            public readonly int Hp;
            public readonly CargoImpact Impact;

            public ImpactCandidate(int hp, CargoImpact impact)
            {
                Hp = hp;
                Impact = impact;
            }
        }

        private void Awake()
        {
            health = GetComponent<CargoHealth>();
            body = GetComponent<Rigidbody>();
        }

        private void OnCollisionEnter(Collision collision) => Collect(collision);
        private void OnCollisionStay(Collision collision) => Collect(collision);

        private void Collect(Collision collision)
        {
            if (!isActiveAndEnabled || health.IsDestroyed || collision.collider == null || collision.contactCount == 0)
                return;

            Collider other = collision.collider;
            if (other is CharacterController)
            {
                if (other.TryGetComponent(out PlayerDamageHandler player))
                    player.ReportCargoContact(body, collision);
                return;
            }

            // 문 패널의 충격과 압박은 Phase 3C의 전용 사건으로 다룬다.
            if (other.GetComponentInParent<ElevatorDoor>() != null)
                return;

            Rigidbody otherBody = collision.rigidbody;
            float normalSpeed = 0f;
            Vector3 velocity = collision.relativeVelocity;
            Collider ownPart = collision.GetContact(0).thisCollider;
            for (int i = 0; i < collision.contactCount; i++)
            {
                ContactPoint contact = collision.GetContact(i);
                float speed = Mathf.Abs(Vector3.Dot(velocity, contact.normal));
                if (speed > normalSpeed)
                {
                    normalSpeed = speed;
                    ownPart = contact.thisCollider;
                }
            }

            float impulse = collision.impulse.magnitude;
            Queue(otherBody != null ? otherBody.GetInstanceID() : other.GetInstanceID(),
                new CargoImpact(other, impulse, normalSpeed));

            // 콜백 한쪽이 늦거나 생략되어도 같은 물리 샘플을 두 화물에 전달한다.
            // 양쪽 콜백과 복합 콜라이더는 각 수신자의 상대 Rigidbody ID로 합친다.
            if (otherBody != null && otherBody.TryGetComponent(out CargoDamageHandler counterpart))
                counterpart.Queue(body.GetInstanceID(), new CargoImpact(ownPart, impulse, normalSpeed));
        }

        internal void ApplyPlayerImpact(Collider player, float normalSpeed, float impulse)
        {
            var impact = new CargoImpact(player, impulse, normalSpeed);
            health.ApplyDamage(CalculateDamage(impact), impact);
        }

        private void Queue(int id, CargoImpact impact)
        {
            if (!isActiveAndEnabled || health.IsDestroyed)
                return;

            int hp = CalculateDamage(impact);
            if (!incoming.TryGetValue(id, out ImpactCandidate sample) || hp > sample.Hp ||
                (hp == sample.Hp && impact.Impulse > sample.Impact.Impulse))
                incoming[id] = new ImpactCandidate(hp, impact);
        }

        private int CalculateDamage(CargoImpact impact)
        {
            CargoDefinition definition = health.Definition;
            if (definition == null || impact.NormalSpeed < minimumNormalSpeed)
                return 0;

            // 속도는 접촉 판별에만 쓴다. 충격량에 이미 반영된 질량을 다시 곱하지 않는다.
            float score = Mathf.Max(0f, impact.Impulse - definition.MinimumImpulse)
                * definition.DamageMultiplier / definition.ImpactResistance;
            return Mathf.RoundToInt(Mathf.Min(score, health.MaxHp));
        }

        private void FixedUpdate()
        {
            // 상대별로 한 물리 스텝의 가장 강한 콜백만 적용한다. 조용한 스텝이나 분리 뒤에는 재충격을 받는다.
            foreach (var pair in incoming)
                if (pair.Value.Hp > 0 && (!previous.TryGetValue(pair.Key, out ImpactCandidate last) || last.Hp == 0))
                    health.ApplyDamage(pair.Value.Hp, pair.Value.Impact);

            var recycled = previous;
            previous = incoming;
            incoming = recycled;
            incoming.Clear();
        }

        private void OnDisable()
        {
            incoming.Clear();
            previous.Clear();
        }
    }
}
