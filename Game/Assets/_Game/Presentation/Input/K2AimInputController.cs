using System;

namespace Arena.Presentation
{
    // Experimental UX-004 K2 aim state machine:
    // - E / K2 button enters aim mode (second E / K2 or right-click cancels without casting).
    // - Blocks basic attack while aiming; movement remains enabled.
    // - PC: mouse points on arena (not over UI) + fresh left-click confirms cast; pre-held mouse never auto-casts.
    // - Touch: NGAM joystick drag sets direction + distance ratio; releasing after valid drag confirms cast.
    // - Auto-cancels on death, non-playing state, empty K2 chain, or cooldown.
    public sealed class K2AimInputController
    {
        private const float MinTouchDragThreshold = 0.25f;

        private bool _enteredThisFrame;
        private bool _mouseWasHeldOnEnter;
        private bool _hasValidTouchDrag;
        private bool _consumeMouseUntilRelease;

        public bool IsAiming { get; private set; }
        public bool ShouldSuppressBasicAttack => IsAiming || _consumeMouseUntilRelease;
        public float AimDirX { get; private set; } = 0f;
        public float AimDirZ { get; private set; } = 1f;
        public float TargetDistanceRatio { get; private set; } = 1f;

        public bool TryToggleAim(bool canAim, float currentAimX, float currentAimZ, bool isMouseLeftHeld)
        {
            if (IsAiming)
            {
                Cancel();
                return false;
            }

            if (!canAim)
            {
                return false;
            }

            NormalizeOrDefault(currentAimX, currentAimZ, out float nx, out float nz);
            IsAiming = true;
            AimDirX = nx;
            AimDirZ = nz;
            TargetDistanceRatio = 1f;
            _enteredThisFrame = true;
            _mouseWasHeldOnEnter = isMouseLeftHeld;
            _hasValidTouchDrag = false;
            return true;
        }

        public void Cancel()
        {
            IsAiming = false;
            _enteredThisFrame = false;
            _mouseWasHeldOnEnter = false;
            _hasValidTouchDrag = false;
        }

        public void SyncValidity(bool canAim)
        {
            if (IsAiming && !canAim)
            {
                Cancel();
            }
        }

        public void UpdateReleaseState(bool isMouseLeftHeld)
        {
            if (!isMouseLeftHeld)
            {
                _consumeMouseUntilRelease = false;
            }
        }

        public bool UpdateFrame(
            bool rightClickPressed,
            bool isMouseLeftHeld,
            bool mouseLeftPressedThisFrame,
            bool pointerOverUi,
            bool hasMouseArenaVector,
            float mouseDeltaX,
            float mouseDeltaZ,
            float maxPreviewRange,
            bool touchAimActive,
            bool touchAimReleasedThisFrame,
            float touchAimX,
            float touchAimZ,
            float touchAimMagnitude)
        {
            if (!IsAiming)
            {
                return false;
            }

            if (rightClickPressed)
            {
                Cancel();
                return false;
            }

            if (!isMouseLeftHeld)
            {
                _mouseWasHeldOnEnter = false;
            }

            float safeRange = Math.Max(0.5f, maxPreviewRange);

            if (touchAimActive)
            {
                if (touchAimMagnitude >= MinTouchDragThreshold)
                {
                    NormalizeOrDefault(touchAimX, touchAimZ, out float tx, out float tz);
                    AimDirX = tx;
                    AimDirZ = tz;
                    TargetDistanceRatio = Math.Clamp(touchAimMagnitude, 0f, 1f);
                    _hasValidTouchDrag = true;
                }
            }
            else if (touchAimReleasedThisFrame)
            {
                if (_hasValidTouchDrag)
                {
                    Cancel();
                    return true;
                }
            }
            else if (hasMouseArenaVector && !pointerOverUi)
            {
                float dist = MathF.Sqrt((mouseDeltaX * mouseDeltaX) + (mouseDeltaZ * mouseDeltaZ));
                if (dist > 0.05f)
                {
                    AimDirX = mouseDeltaX / dist;
                    AimDirZ = mouseDeltaZ / dist;
                    TargetDistanceRatio = Math.Clamp(dist / safeRange, 0f, 1f);
                }

                if (mouseLeftPressedThisFrame && !_enteredThisFrame && !_mouseWasHeldOnEnter)
                {
                    Cancel();
                    _consumeMouseUntilRelease = true;
                    return true;
                }
            }

            _enteredThisFrame = false;
            return false;
        }

        private static void NormalizeOrDefault(float x, float z, out float nx, out float nz)
        {
            float sq = (x * x) + (z * z);
            if (sq > 0.0001f)
            {
                float inv = 1f / MathF.Sqrt(sq);
                nx = x * inv;
                nz = z * inv;
                return;
            }

            nx = 0f;
            nz = 1f;
        }
    }
}
