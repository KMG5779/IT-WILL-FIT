using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ItWillFit
{
    [DisallowMultipleComponent]
    public sealed class GameplayInput : MonoBehaviour
    {
        public event Action<Vector2> GrabPressed;
        public event Action GrabReleased;
        public event Action RestartPressed;
        public event Action DoorTogglePressed;
        public event Action<int> CarryQuarterTurn;

        [SerializeField] private Camera firstPersonCamera;

        public Vector2 PointerPosition { get; private set; }
        public Vector2 PointerDelta { get; private set; }
        public float ScrollDelta { get; private set; }
        public bool IsRotating { get; private set; }
        public float RollDirection { get; private set; }
        public bool HasPointer { get; private set; }
        public Vector2 MoveAxis { get; private set; }
        public bool IsSprinting { get; private set; }
        public bool IsCursorCaptured { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool AdjustCarryHeight { get; private set; }
        public bool IsPrecisionRotating => IsRotating && IsSprinting;

        private bool hasFocus;
        private bool isGrabbing;
        private bool acceptsGameplay = true;

        public void SetGameplayEnabled(bool enabled)
        {
            acceptsGameplay = enabled;
            if (!enabled)
                ClearInput();
        }

        private void OnEnable() => hasFocus = Application.isFocused;

        private void Update()
        {
            Mouse mouse = Mouse.current;
            Keyboard keyboard = Keyboard.current;
            if (hasFocus && keyboard != null && keyboard.rKey.wasPressedThisFrame)
            {
                RestartPressed?.Invoke();
                return;
            }
            if (!acceptsGameplay)
                return;
            if (firstPersonCamera != null && !ReadFirstPerson(mouse, keyboard))
                return;

            if (hasFocus && keyboard != null && firstPersonCamera == null && keyboard.spaceKey.wasPressedThisFrame)
                DoorTogglePressed?.Invoke();

            if (!hasFocus || mouse == null)
            {
                ResetInput();
                return;
            }

            HasPointer = true;
            PointerPosition = firstPersonCamera != null ? firstPersonCamera.pixelRect.center : mouse.position.ReadValue();
            PointerDelta = mouse.delta.ReadValue();
            ScrollDelta = mouse.scroll.ReadValue().y;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            // Windows 원시 모드에서만 휠 눈금 단위로 변환한다.
            if (InputSystem.settings.scrollDeltaBehavior ==
                InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange)
                ScrollDelta /= 120f;
#endif
            IsRotating = mouse.rightButton.isPressed;
            RollDirection = keyboard == null ? 0f :
                (keyboard.eKey.isPressed ? 1f : 0f) - (keyboard.qKey.isPressed ? 1f : 0f);

            ReadGrabAndDelivery(mouse, keyboard);

            if (firstPersonCamera != null && keyboard != null)
            {
                int turns = (keyboard.xKey.wasPressedThisFrame ? 1 : 0) -
                    (keyboard.zKey.wasPressedThisFrame ? 1 : 0);
                if (turns != 0)
                    CarryQuarterTurn?.Invoke(turns);
            }
        }

        private void ReadGrabAndDelivery(Mouse mouse, Keyboard keyboard)
        {
            if (mouse.leftButton.wasReleasedThisFrame || !mouse.leftButton.isPressed)
                ReleaseGrab();

            // 마지막 화물을 놓는 프레임에 F를 눌러도 빈손 상태로 배송을 검사한다.
            if (firstPersonCamera != null && keyboard != null && keyboard.fKey.wasPressedThisFrame)
                DoorTogglePressed?.Invoke();

            if (mouse.leftButton.wasPressedThisFrame && mouse.leftButton.isPressed)
            {
                isGrabbing = true;
                GrabPressed?.Invoke(PointerPosition);
            }
        }

        private bool ReadFirstPerson(Mouse mouse, Keyboard keyboard)
        {
            if (!hasFocus || mouse == null || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame))
            {
                SetCursorCaptured(false);
                return false;
            }

            if (!IsCursorCaptured || Cursor.lockState != CursorLockMode.Locked)
            {
                SetCursorCaptured(mouse.leftButton.wasPressedThisFrame);
                // 조준점으로 마우스를 다시 잠그는 클릭은 화물을 집지 않는다.
                return false;
            }

            if (keyboard == null)
            {
                MoveAxis = Vector2.zero;
                IsSprinting = false;
                IsCrouching = false;
                AdjustCarryHeight = false;
                return true;
            }

            MoveAxis = Vector2.ClampMagnitude(new Vector2(
                (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
                (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f)), 1f);
            IsSprinting = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            IsCrouching = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
            AdjustCarryHeight = keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed;
            return true;
        }

        private void SetCursorCaptured(bool captured)
        {
            IsCursorCaptured = captured;
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
            if (!captured)
                ResetInput();
        }

        private void OnApplicationFocus(bool focused)
        {
            hasFocus = focused;
            if (!focused)
                ClearInput();
        }

        private void OnDisable() => ClearInput();

        private void ClearInput()
        {
            if (firstPersonCamera != null)
                SetCursorCaptured(false);
            else
                ResetInput();
        }

        private void ResetInput()
        {
            HasPointer = false;
            PointerDelta = Vector2.zero;
            ScrollDelta = 0f;
            IsRotating = false;
            RollDirection = 0f;
            MoveAxis = Vector2.zero;
            IsSprinting = false;
            IsCrouching = false;
            AdjustCarryHeight = false;
            ReleaseGrab();
        }

        private void ReleaseGrab()
        {
            if (!isGrabbing)
                return;

            isGrabbing = false;
            GrabReleased?.Invoke();
        }
    }
}
