using System;
using UnityEngine;

namespace ItWillFit
{
    [DisallowMultipleComponent]
    public sealed class CargoPlacementIndicator : MonoBehaviour
    {
        [SerializeField] private CargoGrabber grabber;
        [SerializeField] private Renderer marker;
        [SerializeField] private LayerMask surfaceLayers = 1;
        [SerializeField, Min(0.1f)] private float rayDistance = 15f;
        [SerializeField, Min(0.001f)] private float surfaceOffset = 0.025f;
        [SerializeField] private bool showGizmos;

        private RaycastHit[] hits = new RaycastHit[16];
        private Vector3 rayOrigin;
        private Vector3 rayEnd;
        private bool hasProjection;

        private void OnEnable() => Hide();
        private void OnDisable() => Hide();

        private void LateUpdate()
        {
            CargoObject cargo = grabber != null ? grabber.HeldCargo : null;
            if (marker == null || cargo == null)
            {
                Hide();
                return;
            }

            // 표시 위치는 현재 무게중심의 수직 투영이며 미래 충돌을 예측하지 않는다.
            rayOrigin = cargo.Body.worldCenterOfMass;
            if (!TryFindSurface(cargo.Body, out RaycastHit hit))
            {
                Hide();
                return;
            }

            rayEnd = hit.point;
            hasProjection = true;
            marker.transform.SetPositionAndRotation(hit.point + hit.normal * surfaceOffset,
                Quaternion.FromToRotation(Vector3.up, hit.normal));
            marker.enabled = true;
        }

        private bool TryFindSurface(Rigidbody body, out RaycastHit surface)
        {
            int count;
            while (true)
            {
                count = Physics.RaycastNonAlloc(rayOrigin, Vector3.down, hits, rayDistance,
                    surfaceLayers, QueryTriggerInteraction.Ignore);
                if (count < hits.Length)
                    break;

                // 배열이 가득 차면 결과 순서를 보장할 수 없으므로 크기를 늘려 다시 검사한다.
                Array.Resize(ref hits, hits.Length * 2);
            }

            surface = default;
            float nearestDistance = float.PositiveInfinity;
            for (int index = 0; index < count; index++)
            {
                RaycastHit hit = hits[index];
                if (hit.rigidbody == body || hit.distance >= nearestDistance)
                    continue;

                nearestDistance = hit.distance;
                surface = hit;
            }

            return surface.collider != null;
        }

        private void Hide()
        {
            hasProjection = false;
            if (marker != null)
                marker.enabled = false;
        }

        private void OnDrawGizmosSelected()
        {
            if (!showGizmos || !hasProjection)
                return;

            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(rayOrigin, rayEnd);
        }
    }
}
